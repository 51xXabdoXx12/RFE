// ============================================================================================================
//  NetInterest.cs (v1, 03/12/2026) — each player gets the movement of the parties near him, not of the whole map.
//
//  Coop sends every party's movement (NetworkUpdatePartyBehavior, ~260 a second, about half of all the data a
//  player receives) to every player. A player only sees the parties around him. Now, per player:
//    - a party within "radius" (map units) of his party, or one that targets his party, is sent at once;
//    - any other party is sent at most once every "farSeconds" (its latest movement), so it keeps moving
//      roughly right on his map and in lists;
//    - when a held party comes within the radius, its latest movement is sent to him at once (checked every
//      second);
//    - movement that forces a position or resets a party (ForcePosition / ResetMovementToHold) always goes to
//      everybody at once, and replaces anything held for that party.
//  A player whose party is not known (joining, captured, no party) gets everything, as before.
//  Server only. Settings (net-slim.json): "interest": {"enabled": true, "radius": 70, "farSeconds": 20}
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class NetInterest
    {
        public static volatile bool Enabled = true;
        public static float Radius = 70; public static double FarSeconds = 20;

        static readonly object gate = new object();
        // the party a broadcast is about (same thread, synchronous: SendAll -> Send per peer)
        [ThreadStatic] static string curParty;
        [ThreadStatic] static bool curOn;
        [ThreadStatic] static bool bypass;

        class PartyInfo { public float X, Y; public object Party; public object LatestMsg; public string TargetId; }
        static readonly Dictionary<string, PartyInfo> parties = new Dictionary<string, PartyInfo>();

        class View { public float X, Y; public string PartyId; public bool All; public readonly Dictionary<string, DateTime> SentAt = new Dictionary<string, DateTime>(); public readonly HashSet<string> Held = new HashSet<string>(); }
        static Dictionary<object, View> views = new Dictionary<object, View>();
        static long sentNear, sentFar, held, caughtUp;

        static MethodInfo sendPeerMsg;           // CoopNetworkBase.Send(NetPeer, IMessage)
        static object net;
        static FieldInfo behField; static PropertyInfo pId, pForce, pReset; static Type behMsgT;
        static object om; static MethodInfo omGet, omGetH, omHandle; static Type mpT;
        // the network handle of a party (as a string, the way party movement messages name it)
        static string HandleOf(object party)
        {
            try { if (omHandle == null || party == null) return null; var a = new object[] { party, null }; return (bool)omHandle.Invoke(om, a) ? Convert.ToString(a[1], System.Globalization.CultureInfo.InvariantCulture) : null; }
            catch { return null; }
        }
        static PropertyInfo mpPos, mpTarget, mpShortTarget, mpActive, mpStringId; static FieldInfo vx, vy;
        static object players; static PropertyInfo playersList; static MethodInfo tryGetPeer; static FieldInfo plCid, plParty;

        // 1 = on, 0 = Coop not loaded yet, -1 = failed
        public static int TryPatch(Harmony h)
        {
            try
            {
                var nb = Battle.FindType("Coop.Core", "Coop.Core.Common.Network.CoopNetworkBase");
                var srv = Battle.FindType("Coop.Core", "Coop.Core.Server.CoopServer");
                var msgT = Battle.FindType("Common", "Common.Messaging.IMessage");
                var pkT = Battle.FindType("Common", "Common.PacketHandlers.IPacket");
                if (nb == null || srv == null || msgT == null || pkT == null) return 0;
                var sendAll = nb.GetMethod("SendAll", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { msgT }, null);
                var peerT = Battle.FindType("LiteNetLib", "LiteNetLib.NetPeer");
                var send = peerT == null ? null : srv.GetMethod("Send", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { peerT, pkT }, null);
                sendPeerMsg = peerT == null ? null : nb.GetMethod("Send", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { peerT, msgT }, null);
                if (sendAll == null || send == null || sendPeerMsg == null) { Log.W("NetInterest: Coop's send methods not found, party movement by distance OFF"); return -1; }
                var st = BindingFlags.Static | BindingFlags.Public;
                h.Patch(sendAll, new HarmonyMethod(typeof(NetInterest).GetMethod("SendAllPrefix", st)), null, null, new HarmonyMethod(typeof(NetInterest).GetMethod("SendAllFinalizer", st)));
                h.Patch(send, new HarmonyMethod(typeof(NetInterest).GetMethod("SendPrefix", st)));
                Log.W("NetInterest v3: party movement by distance ready (server)");
                return 1;
            }
            catch (Exception e) { Log.W("NetInterest setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static volatile bool server;

        public static void SendAllPrefix(object __instance, object message)
        {
            curParty = null; curOn = false;
            if (!server || !Enabled || bypass || message == null) return;
            try
            {
                var t = message.GetType();
                if (t.Name != "NetworkUpdatePartyBehavior") return;
                if (net == null) net = __instance;
                if (behField == null)
                {
                    behMsgT = t; behField = t.GetField("BehaviorUpdateData");
                    if (behField == null) return;
                    var bt = behField.FieldType; pId = bt.GetProperty("MobilePartyId"); pForce = bt.GetProperty("ForcePosition"); pReset = bt.GetProperty("ResetMovementToHold");
                }
                if (pId == null || pForce == null || pReset == null) return;
                var b = behField.GetValue(message);
                var id = Convert.ToString(pId.GetValue(b, null));
                if (string.IsNullOrEmpty(id)) return;
                var force = (bool)pForce.GetValue(b, null) || (bool)pReset.GetValue(b, null);
                lock (gate)
                {
                    PartyInfo pi;
                    if (!parties.TryGetValue(id, out pi)) { pi = new PartyInfo(); parties[id] = pi; }
                    if (pi.Party == null) pi.Party = Resolve(id);
                    if (pi.Party != null) ReadParty(pi);
                    if (force) { pi.LatestMsg = null; return; }   // goes to everybody, as Coop sends it
                    pi.LatestMsg = message;
                }
                curParty = id; curOn = true;
            }
            catch { curParty = null; curOn = false; }
        }
        public static Exception SendAllFinalizer(Exception __exception) { curParty = null; curOn = false; return __exception; }

        // per player: false = not now (held)
        public static bool SendPrefix(object netPeer, object packet)
        {
            if (!curOn || bypass || netPeer == null) return true;
            try
            {
                var id = curParty;
                lock (gate)
                {
                    View v;
                    if (!views.TryGetValue(netPeer, out v) || v.All) return true;
                    PartyInfo pi;
                    if (!parties.TryGetValue(id, out pi)) return true;
                    var now = DateTime.UtcNow;
                    if (Near(pi, v)) { v.SentAt[id] = now; v.Held.Remove(id); sentNear++; return true; }
                    DateTime at;
                    if (!v.SentAt.TryGetValue(id, out at) || (now - at).TotalSeconds >= FarSeconds) { v.SentAt[id] = now; v.Held.Remove(id); sentFar++; return true; }
                    v.Held.Add(id); held++;
                    return false;
                }
            }
            catch { return true; }
        }

        // v2 (08/12): why "near" — on 08/12 every movement counted as near (0 held), so the reasons are counted
        static long whyNull, whyTarget, whyDist; static string sample;
        static bool Near(PartyInfo pi, View v)
        {
            if (pi.Party == null) { whyNull++; return true; }
            if (v.PartyId != null && pi.TargetId == v.PartyId) { whyTarget++; return true; }
            float dx = pi.X - v.X, dy = pi.Y - v.Y;
            bool near = dx * dx + dy * dy <= Radius * Radius;
            if (near) whyDist++;
            else if (sample == null) sample = "far sample: party at " + pi.X.ToString("0") + "," + pi.Y.ToString("0") + ", player at " + v.X.ToString("0") + "," + v.Y.ToString("0");
            return near;
        }

        static void ReadParty(PartyInfo pi)
        {
            var p = pi.Party;
            if (mpPos == null)
            {
                var t = p.GetType();
                mpPos = t.GetProperty("GetPosition2D"); mpTarget = t.GetProperty("TargetParty"); mpShortTarget = t.GetProperty("ShortTermTargetParty"); mpActive = t.GetProperty("IsActive"); mpStringId = t.GetProperty("StringId");
            }
            var pos = mpPos.GetValue(p, null);
            if (vx == null) { vx = pos.GetType().GetField("x") ?? pos.GetType().GetField("X"); vy = pos.GetType().GetField("y") ?? pos.GetType().GetField("Y"); }
            pi.X = Convert.ToSingle(vx.GetValue(pos)); pi.Y = Convert.ToSingle(vy.GetValue(pos));
            var tp = mpTarget.GetValue(p, null) ?? (mpShortTarget != null ? mpShortTarget.GetValue(p, null) : null);
            pi.TargetId = tp == null ? null : PartyId(tp);
        }

        static readonly Dictionary<object, string> idOf = new Dictionary<object, string>();
        static MethodInfo omTryGetId;
        static string PartyId(object party)
        {
            string s;
            if (idOf.TryGetValue(party, out s)) return s;
            if (om == null) return null;
            if (omTryGetId == null) omTryGetId = om.GetType().GetInterfaces().First(i => i.FullName == "GameInterface.Services.ObjectManager.IObjectManager").GetMethods().First(m => m.Name == "TryGetId" && !m.IsGenericMethod);
            var a = new object[] { party, null };
            s = (bool)omTryGetId.Invoke(om, a) ? (string)a[1] : null;
            if (idOf.Count > 5000) idOf.Clear();
            idOf[party] = s;
            return s;
        }

        static object Resolve(string id)
        {
            if (om == null)
            {
                om = AdminHost.Resolve("GameInterface.Services.ObjectManager.IObjectManager");
                if (om == null) return null;
            }
            if (omGet == null)
            {
                mpT = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Party.MobileParty");
                var it = om.GetType().GetInterfaces().First(i => i.FullName == "GameInterface.Services.ObjectManager.IObjectManager");
                omGet = it.GetMethods().First(m => m.Name == "TryGetObject" && m.IsGenericMethodDefinition && m.GetParameters()[0].ParameterType == typeof(string)).MakeGenericMethod(mpT);
            }
            // v3 (09/12): Coop sends parties by their network handle (a number), not by the string id: on 08/12 every
            // movement message was "party unknown" and nothing was ever held.
            uint h;
            if (uint.TryParse(id, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out h))
            {
                if (omGetH == null)
                {
                    var it2 = om.GetType().GetInterfaces().First(i => i.FullName == "GameInterface.Services.ObjectManager.IObjectManager");
                    omGetH = it2.GetMethods().First(m => m.Name == "TryGetObject" && m.IsGenericMethodDefinition && m.GetParameters()[0].ParameterType == typeof(uint)).MakeGenericMethod(mpT);
                    omHandle = it2.GetMethods().First(m => m.Name == "TryGetHandle" && !m.IsGenericMethod && m.GetParameters().Length == 2);
                }
                var ah = new object[] { h, null };
                if ((bool)omGetH.Invoke(om, ah) && ah[1] != null) return ah[1];
            }
            var a = new object[] { id, null };
            if ((bool)omGet.Invoke(om, a) && a[1] != null) return a[1];
            // v2: by the game's own id ("MobileParty_<StringId>")
            try
            {
                var sid = id.StartsWith("MobileParty_", StringComparison.Ordinal) ? id.Substring(12) : id;
                var mp = TaleWorlds.CampaignSystem.Party.MobileParty.All.FirstOrDefault(x => x != null && x.StringId == sid);
                if (mp != null) return mp;
            }
            catch { }
            if (unresolvedSample == null) unresolvedSample = id;
            return null;
        }
        static string unresolvedSample;

        // every second on the server (game thread): where each player is, and catch up held parties that came near
        static DateTime next = DateTime.MinValue, nextStats = DateTime.MinValue;
        public static void Tick()
        {
            server = true;
            var now = DateTime.UtcNow;
            if (now < next) return;
            next = now.AddSeconds(1);
            if (!Enabled) { lock (gate) { if (views.Count > 0) views = new Dictionary<object, View>(); } return; }
            try
            {
                if (players == null) players = AdminHost.Resolve("GameInterface.Services.Players.IPlayerManager");
                if (players == null) return;
                if (playersList == null)
                {
                    var it = players.GetType().GetInterfaces().First(i => i.FullName == "GameInterface.Services.Players.IPlayerManager");
                    playersList = it.GetProperty("Players");
                    tryGetPeer = it.GetMethods().First(m => m.Name == "TryGetPeer" && m.GetParameters()[0].ParameterType == typeof(string));
                }
                var list = playersList.GetValue(players, null) as IEnumerable;
                if (list == null) return;
                var nv = new Dictionary<object, View>();
                lock (gate)
                {
                    foreach (var pl in list)
                    {
                        if (pl == null) continue;
                        if (plCid == null) { plCid = pl.GetType().GetField("ControllerId"); plParty = pl.GetType().GetField("MobilePartyId"); }
                        var a = new object[] { Convert.ToString(plCid.GetValue(pl)), null };
                        if (!(bool)tryGetPeer.Invoke(players, a) || a[1] == null) continue;
                        var peer = a[1];
                        View v; if (!views.TryGetValue(peer, out v)) v = new View();
                        var pid = Convert.ToString(plParty.GetValue(pl));
                        object party = string.IsNullOrEmpty(pid) ? null : Resolve(pid);
                        bool ok = false;
                        if (party != null && (mpActive == null || (bool)mpActive.GetValue(party, null)))
                        {
                            var pi = new PartyInfo { Party = party };
                            try { ReadParty(pi); ok = true; v.X = pi.X; v.Y = pi.Y; v.PartyId = pid; } catch { }
                        }
                        v.All = !ok;
                        nv[peer] = v;
                    }
                    views = nv;
                }
                // held parties that came near, or waited long enough
                var due = new List<KeyValuePair<object, object>>();
                lock (gate)
                {
                    foreach (var kv in views)
                    {
                        var v = kv.Value; if (v.All || v.Held.Count == 0) continue;
                        foreach (var id in v.Held.ToList())
                        {
                            PartyInfo pi;
                            if (!parties.TryGetValue(id, out pi) || pi.LatestMsg == null) { v.Held.Remove(id); continue; }
                            if (pi.Party != null) { try { ReadParty(pi); } catch { } }
                            DateTime at; v.SentAt.TryGetValue(id, out at);
                            if (Near(pi, v) || (now - at).TotalSeconds >= FarSeconds)
                            {
                                due.Add(new KeyValuePair<object, object>(kv.Key, pi.LatestMsg));
                                v.Held.Remove(id); v.SentAt[id] = now;
                            }
                        }
                    }
                }
                if (due.Count > 0 && net != null)
                {
                    bypass = true;
                    try { foreach (var d in due) { try { sendPeerMsg.Invoke(net, new[] { d.Key, d.Value }); caughtUp++; } catch { } } }
                    finally { bypass = false; }
                }
                // forget parties that are gone
                if (parties.Count > 4000) lock (gate) { foreach (var k in parties.Where(x => x.Value.Party == null || (mpActive != null && !(bool)mpActive.GetValue(x.Value.Party, null))).Select(x => x.Key).ToList()) parties.Remove(k); }
            }
            catch (Exception e) { Log.W("NetInterest: " + (e.InnerException ?? e).Message); next = now.AddSeconds(30); }
            if (now >= nextStats)
            {
                nextStats = now.AddSeconds(60);
                long total = sentNear + sentFar + held;
                if (total > 0)
                    Log.W("NetInterest last 60 s: party movement to players " + total + " -> " + (sentNear + sentFar + caughtUp) + " sent (" + sentNear + " near, " + sentFar + " far every " + FarSeconds + " s, "
                        + caughtUp + " caught up when near), " + held + " held (-" + (100.0 * (held - caughtUp) / total).ToString("0") + "%), " + views.Count + " player(s), radius " + Radius
                        + "; near because: party unknown " + whyNull + ", targets the player " + whyTarget + ", distance " + whyDist + (sample != null ? "; " + sample : "") + (unresolvedSample != null ? "; unknown e.g. " + unresolvedSample : ""));
                sentNear = sentFar = held = caughtUp = 0; whyNull = whyTarget = whyDist = 0; sample = null; unresolvedSample = null;
            }
        }
    }
}

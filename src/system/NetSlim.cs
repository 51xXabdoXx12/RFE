// ============================================================================================================
//  NetSlim.cs (v2, 08/12/2026: every auto-sync Set/Upsert is compacted in a joiner's queue, and positive item-roster
//  changes of the same item merge even when not adjacent)
//  (v1, 02/12/2026) — fewer network messages from the server, and a shorter catch-up for joiners.
//  Server only. Everything is reached by reflection + Harmony (no Coop types in signatures), and every hook
//  falls back to Coop's own behaviour on any error.
//
//  A. Slow state channels. Coop sends some absolute values every time they change (every server frame):
//       HeroDeveloper._skillXps upserts (~125/s), HeroDeveloper._totalXp sets (~80/s),
//       TownMarketData._itemDict upserts (~55/s), Settlement.NearbyLand*Intensity sets (~75/s).
//     These are "latest value wins" messages: only the last value per object (and key) matters. They are held
//     at CoopNetworkBase.SendAll(IMessage) and sent once per period (1 s, intensities 5 s), the last value only.
//     Order is kept: any other message of the same member (a whole-dictionary set, a clear, a remove, ...)
//     first sends what is held for that member.
//
//  B. Join catch-up compaction. While a player loads, Coop queues every broadcast for him (~1,000 a second,
//     ~10,000 per join) and replays them all. For latest-wins messages only the last one per object is needed:
//     when a new one is queued, the older queued one of the same object is removed. Covered:
//       - the slow channels above (per object + key);
//       - NetworkUpdatePartyBehavior (per party), except updates that force a position or reset movement,
//         which are never removed.
//     Events (create, destroy, battle, ownership, ...) are never touched, and the order of everything that stays
//     is unchanged.
//
//  C. World census: every 30 minutes the server logs how many parties of each kind exist (and ClanReport writes
//     Admin\state\clans.json: every clan, its lords and war parties).
//
//  Settings: C:\ProgramData\Aurelion\Admin\net-slim.json (written with the defaults if missing, re-read every 30 s)
//    {"enabled": true, "joinCompaction": true, "rules": [{"match": "HeroDeveloper__skillXps_Upsert", "ms": 1000}, ...]}
//  "enabled": false sends everything at once again (held messages go out at the next tick).
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class NetSlim
    {
        public const int Version = 2;

        // ---------------------------------------------------------------------------------------- settings
        class Rule { public string Match; public int Ms; public string Member; public DateTime Next; public long In, Out; }
        static List<Rule> rules = new List<Rule>();
        static volatile bool enabled = true, joinCompaction = true, joinRosterMerge = true;
        // v2: latest-value message kinds compacted in a joiner's queue, by the END of the message type name.
        // Coop's auto-sync sends "<Type>__<field>_SetNetworkMessage" / "_UpsertNetworkMessage" with the absolute value:
        // only the newest one per object (and key) is needed. Measured 07/12 (6-minute load, 150,031 queued): these
        // were ~45 % of the queue and were not compacted at all (only the throttled ones were).
        static volatile string[] joinLatest = new[] { "_SetNetworkMessage", "_UpsertNetworkMessage" };
        static volatile string[] joinLatestSkip = new string[0];
        static int disconnectMs = 25000;   // how long the server waits for a silent player before it counts him as gone (Coop: 60 s)
        static DateTime cfgStamp = DateTime.MinValue;
        const string Defaults =
            "{\r\n" +
            "  \"enabled\": true,\r\n" +
            "  \"joinCompaction\": true,\r\n" +
            "  \"joinRosterMerge\": true,\r\n" +
            "  \"joinLatest\": [\"_SetNetworkMessage\", \"_UpsertNetworkMessage\"],\r\n" +
            "  \"joinLatestSkip\": [],\r\n" +
            "  \"rules\": [],\r\n" +
            "  \"disconnectTimeoutSeconds\": 25,\r\n" +
            "  \"interest\": {\"enabled\": true, \"radius\": 70, \"farSeconds\": 20},\r\n" +
            "  \"help\": \"match = start of a Coop message type name (latest-value messages only). ms = how often the last value is sent. joinCompaction = keep only the last latest-value message per object in a joining player's catch-up queue.\"\r\n" +
            "}\r\n";

        public static void LoadCfg(string dir)
        {
            try
            {
                var f = Path.Combine(dir, "net-slim.json");
                if (!File.Exists(f)) { Directory.CreateDirectory(dir); File.WriteAllText(f, Defaults, new UTF8Encoding(false)); }
                var t = File.GetLastWriteTimeUtc(f);
                if (t == cfgStamp) return;
                var d = Mj.Parse(File.ReadAllText(f)) as Dictionary<string, object>;
                if (d == null) { Log.W("net-slim.json: not valid JSON, keeping the current values"); return; }
                var list = new List<Rule>();
                object ro;
                if (d.TryGetValue("rules", out ro) && ro is IEnumerable && !(ro is string))
                    foreach (var x in (IEnumerable)ro)
                    {
                        var r = x as Dictionary<string, object>;
                        if (r == null) continue;
                        var m = Mj.S(r, "match", "").Trim();
                        var ms = (int)Math.Round(Mj.N(r, "ms", 1000));
                        if (m.Length < 6 || ms < 100 || ms > 60000) continue;
                        list.Add(new Rule { Match = m, Ms = ms, Member = MemberOf(m) });
                    }
                List<Held> old = null;
                lock (gate)
                {
                    if (held.Count > 0 && sendAll != null && coopNet != null) { old = held.Values.ToList(); held.Clear(); }   // nothing held under the old rules stays behind
                    rules = list;
                    ruleOf.Clear();
                }
                if (old != null) SendHeld(old);  // outside our lock (SendAll takes Coop's own locks)
                enabled = Mj.B(d, "enabled", true);
                object io;
                var ie = d.TryGetValue("interest", out io) ? io as Dictionary<string, object> : null;
                NetInterest.Enabled = ie == null || Mj.B(ie, "enabled", true);
                NetInterest.Radius = ie == null ? 70f : (float)Math.Max(10, Math.Min(1000, Mj.N(ie, "radius", 70)));
                NetInterest.FarSeconds = ie == null ? 20 : Math.Max(5, Math.Min(120, Mj.N(ie, "farSeconds", 20)));
                disconnectMs = (int)Math.Round(Math.Max(10, Math.Min(120, Mj.N(d, "disconnectTimeoutSeconds", 25))) * 1000);
                joinCompaction = Mj.B(d, "joinCompaction", true);
                joinRosterMerge = Mj.B(d, "joinRosterMerge", true);
                object jl;
                if (d.TryGetValue("joinLatest", out jl) && jl is IEnumerable && !(jl is string))
                    joinLatest = ((IEnumerable)jl).Cast<object>().Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)).Where(x => x != null && x.Length >= 4).ToArray();
                if (d.TryGetValue("joinLatestSkip", out jl) && jl is IEnumerable && !(jl is string))
                    joinLatestSkip = ((IEnumerable)jl).Cast<object>().Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)).Where(x => x != null && x.Length >= 3).ToArray();
                lock (gate) latestOf.Clear();
                cfgStamp = t;
                Log.W("net-slim.json: " + (enabled ? "on" : "OFF") + ", join compaction " + (joinCompaction ? "on (" + string.Join(" ", joinLatest) + (joinRosterMerge ? " + item rosters" : "") + ")" : "OFF")
                    + ", party movement by distance " + (NetInterest.Enabled ? "on (radius " + NetInterest.Radius + ", far every " + NetInterest.FarSeconds + " s)" : "OFF") + ", " + list.Count + " slow channel(s): "
                    + string.Join(", ", list.Select(r => r.Match + " " + r.Ms + " ms").ToArray()));
            }
            catch (Exception e) { Log.W("net-slim.json: " + e.Message); }
        }

        // "HeroDeveloper__skillXps_Upsert" -> "HeroDeveloper__skillXps_" (any message of this member contains it)
        static string MemberOf(string match)
        {
            foreach (var tail in new[] { "_Upsert", "_Set", "_Remove", "_Add", "_Change" })
            {
                var i = match.LastIndexOf(tail, StringComparison.Ordinal);
                if (i > 0 && i + tail.Length == match.Length) return match.Substring(0, i + 1);
            }
            return match;   // a prefix like "Settlement_NearbyLand": only its own messages are held, so nothing to order against
        }

        // ---------------------------------------------------------------------------------------- patches
        static MethodInfo sendAll;                 // CoopNetworkBase.SendAll(IMessage), called with bypass=true for held messages
        static FieldInfo chChannels, chGate, chPending, chMerge, chCount, chBytes, chPhase;
        static object queueInst;                                       // Coop's ConnectionMessageQueue (taken from its first call)
        static volatile HashSet<object> joining = new HashSet<object>(); // peers whose catch-up queue is open (Queueing / Open), rebuilt every frame
        static MethodInfo replaySize;
        static bool patchedSend, patchedQueue;

        // 1 = all on, 0 = Coop not loaded yet, -1 = failed for good
        public static int TryPatch(Harmony h)
        {
            try
            {
                var nb = Battle.FindType("Coop.Core", "Coop.Core.Common.Network.CoopNetworkBase");
                var msgT = Battle.FindType("Common", "Common.Messaging.IMessage");
                var cmq = Battle.FindType("Coop.Core", "Coop.Core.Server.Connections.ConnectionMessageQueue");
                if (nb == null || msgT == null || cmq == null) return 0;
                var st = BindingFlags.Static | BindingFlags.Public;
                if (!patchedSend)
                {
                    patchedSend = true;
                    sendAll = nb.GetMethod("SendAll", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { msgT }, null);
                    if (sendAll == null) Log.W("NetSlim: CoopNetworkBase.SendAll(IMessage) not found, slow channels OFF");
                    else h.Patch(sendAll, new HarmonyMethod(typeof(NetSlim).GetMethod("SendAllPrefix", st)), null, null, new HarmonyMethod(typeof(NetSlim).GetMethod("SendAllFinalizer", st)));
                }
                if (!patchedQueue)
                {
                    patchedQueue = true;
                    var thb = AccessTools.Method(cmq, "TryHandleBroadcast");
                    var pc = cmq.GetNestedType("PeerChannel", BindingFlags.NonPublic | BindingFlags.Public);
                    chChannels = AccessTools.Field(cmq, "channels");
                    replaySize = AccessTools.Method(cmq, "GetReplayPacketSize");
                    if (pc != null)
                    {
                        chGate = AccessTools.Field(pc, "Gate"); chPending = AccessTools.Field(pc, "Pending"); chMerge = AccessTools.Field(pc, "PendingMerge");
                        chCount = AccessTools.Field(pc, "PendingCount"); chBytes = AccessTools.Field(pc, "PendingBytes"); chPhase = AccessTools.Field(pc, "Phase");
                    }
                    if (thb == null || chChannels == null || chGate == null || chPending == null || chMerge == null || chCount == null || chBytes == null || replaySize == null
                        || chPhase == null || chCount.FieldType != typeof(int) || chBytes.FieldType != typeof(long))
                        Log.W("NetSlim: Coop's join queue is not what this code expects, join compaction OFF");
                    else
                    {
                        h.Patch(thb, new HarmonyMethod(typeof(NetSlim).GetMethod("QueuePrefix", st)), new HarmonyMethod(typeof(NetSlim).GetMethod("QueuePostfix", st)));
                        queueOk = true;
                    }
                }
                Log.W("NetSlim v" + Version + ": slow channels " + (sendAll != null ? "ready" : "OFF") + ", join compaction " + (queueOk ? "ready" : "OFF") + " (active on the server only)");
                return 1;
            }
            catch (Exception e) { Log.W("NetSlim setup: " + (e.InnerException ?? e).Message); return -1; }
        }
        static bool queueOk;

        // ---------------------------------------------------------------------------------------- A. slow channels
        class Held { public object Msg; public long Seq; }
        static readonly object gate = new object();
        static readonly Dictionary<string, Held> held = new Dictionary<string, Held>();
        static readonly Dictionary<Type, Rule> ruleOf = new Dictionary<Type, Rule>();
        static readonly Rule NoRule = new Rule();
        static long seq;
        [ThreadStatic] static bool bypass;
        [ThreadStatic] static string curKey;     // join-compaction key of the message being sent right now (same thread, synchronous)
        static volatile bool server;
        static long compacted;

        static Rule RuleFor(Type t)
        {
            Rule r;
            if (ruleOf.TryGetValue(t, out r)) return r;
            r = NoRule;
            var n = t.Name;
            foreach (var x in rules) if (n.StartsWith(x.Match, StringComparison.Ordinal)) { r = x; break; }
            ruleOf[t] = r;
            return r;
        }

        static readonly Dictionary<Type, bool> latestOf = new Dictionary<Type, bool>();
        static bool JoinLatest(Type t)
        {
            bool v;
            if (latestOf.TryGetValue(t, out v)) return v;
            var n = t.Name; v = false;
            foreach (var x in joinLatest) if (n.EndsWith(x, StringComparison.Ordinal)) { v = true; break; }
            if (v) foreach (var x in joinLatestSkip) if (n.IndexOf(x, StringComparison.Ordinal) >= 0) { v = false; break; }
            latestOf[t] = v;
            return v;
        }

        // reflection on message types, cached per type
        class MsgInfo { public PropertyInfo Inst, Key; public FieldInfo Beh; public PropertyInfo PartyId, Force, Reset; public bool Party; }
        static readonly Dictionary<Type, MsgInfo> infoOf = new Dictionary<Type, MsgInfo>();
        static MsgInfo InfoFor(Type t)
        {
            MsgInfo i;
            if (infoOf.TryGetValue(t, out i)) return i;
            i = new MsgInfo();
            if (t.Name == "NetworkUpdatePartyBehavior")
            {
                i.Beh = t.GetField("BehaviorUpdateData");
                if (i.Beh != null)
                {
                    var bt = i.Beh.FieldType;
                    i.PartyId = bt.GetProperty("MobilePartyId"); i.Force = bt.GetProperty("ForcePosition"); i.Reset = bt.GetProperty("ResetMovementToHold");
                    i.Party = i.PartyId != null && i.Force != null && i.Reset != null;
                }
            }
            else
            {
                i.Inst = t.GetProperty("InstanceId");
                i.Key = t.GetProperty("Key");
            }
            infoOf[t] = i;
            return i;
        }
        static string KeyPart(object v)
        {
            if (v == null) return "";
            var b = v as byte[];
            return b != null ? Convert.ToBase64String(b) : Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public static bool SendAllPrefix(object __instance, object message)
        {
            curKey = null;
            if (!server || message == null) return true;
            if (coopNet == null && __instance != null) coopNet = __instance;
            try
            {
                Type t = message.GetType();
                Rule r; MsgInfo info; bool latest;
                lock (gate) { r = RuleFor(t); info = InfoFor(t); latest = JoinLatest(t); }
                // join-compaction key (also for messages sent from the held list)
                if (joinCompaction && queueOk && joining.Count > 0)
                {
                    if (info.Party)
                    {
                        var b = info.Beh.GetValue(message);
                        if (!(bool)info.Force.GetValue(b, null) && !(bool)info.Reset.GetValue(b, null))
                            curKey = "P|" + KeyPart(info.PartyId.GetValue(b, null));
                    }
                    else if ((r != NoRule || latest) && info.Inst != null)
                        curKey = t.Name + "|" + KeyPart(info.Inst.GetValue(message, null)) + (info.Key != null ? "|" + KeyPart(info.Key.GetValue(message, null)) : "");
                }
                if (bypass || !enabled) return true;
                if (r != NoRule && info.Inst != null)
                {
                    var k = t.Name + "|" + KeyPart(info.Inst.GetValue(message, null)) + (info.Key != null ? "|" + KeyPart(info.Key.GetValue(message, null)) : "");
                    lock (gate)
                    {
                        Held hv;
                        if (held.TryGetValue(k, out hv)) hv.Msg = message;            // latest value wins, keeps its first place in the order
                        else held[k] = new Held { Msg = message, Seq = ++seq };
                        r.In++;
                    }
                    curKey = null;
                    return false;
                }
                // any other message of a held member: what is held for that member goes first
                List<Held> before = null;
                lock (gate)
                {
                    if (held.Count > 0)
                    {
                        var n = t.Name;
                        foreach (var x in rules)
                        {
                            if (x.Member.Length == 0 || x.Member == x.Match || n.IndexOf(x.Member, StringComparison.Ordinal) < 0) continue;
                            if (before == null) before = new List<Held>();
                            before.AddRange(TakeLocked(x));
                        }
                    }
                }
                if (before != null && before.Count > 0)
                {
                    var keep = curKey;
                    SendHeld(before);
                    curKey = keep;
                }
            }
            catch (Exception e) { Quiet("NetSlim send: " + e.Message); }
            return true;
        }
        // runs even when SendAll throws, so a key can never stay behind for another packet
        public static Exception SendAllFinalizer(Exception __exception) { curKey = null; return __exception; }

        static List<Held> TakeLocked(Rule r)
        {
            var list = new List<Held>();
            foreach (var kv in held.ToList())
            {
                var rr = RuleFor(kv.Value.Msg.GetType());
                if (rr != r) continue;
                list.Add(kv.Value); held.Remove(kv.Key);
            }
            return list;
        }
        static void SendHeld(List<Held> list)
        {
            if (sendAll == null || coopNet == null) return;
            list.Sort((a, b) => a.Seq.CompareTo(b.Seq));
            var was = bypass; bypass = true;
            try
            {
                foreach (var h in list)
                {
                    try
                    {
                        sendAll.Invoke(coopNet, new[] { h.Msg });
                        lock (gate) { var r = RuleFor(h.Msg.GetType()); if (r != NoRule) r.Out++; }   // (never called while holding the gate)
                    }
                    catch (Exception e) { Quiet("NetSlim flush: " + (e.InnerException ?? e).Message); }
                }
            }
            finally { bypass = was; }
        }

        // the server's network object, taken from the first SendAll call (nothing is held before that call)
        static object coopNet;

        // every server frame (game thread)
        static DateTime nextStats = DateTime.MinValue, nextCensus = DateTime.MinValue, nextCfg = DateTime.MinValue;
        public static void ServerTick(string dir)
        {
            server = true;
            var now = DateTime.UtcNow;
            if (now >= nextCfg) { nextCfg = now.AddSeconds(30); LoadCfg(dir); }
            List<Held> due = null;
            lock (gate)
            {
                foreach (var r in rules)
                {
                    if (now < r.Next && enabled) continue;
                    r.Next = now.AddMilliseconds(r.Ms);
                    var l = TakeLocked(r);
                    if (l.Count > 0) { if (due == null) due = new List<Held>(); due.AddRange(l); }
                }
            }
            if (due != null) SendHeld(due);
            Joiners();
            DisconnectTimeout();
            if (now >= nextStats) { nextStats = now.AddSeconds(60); Stats(); }
            if (nextCensus == DateTime.MinValue) nextCensus = now.AddMinutes(2);
            if (now >= nextCensus) { nextCensus = now.AddMinutes(30); Census(); }
        }

        // A player whose game crashed or lost its connection stays "online" until the server has heard nothing from
        // him for this long. Coop uses 60 s; meanwhile a player talking to him keeps a dead conversation screen and
        // a battle keeps waiting for him. The network library pings on its own thread, so a frozen game screen
        // (loading, long frames) does not count as silence; only a dead game or a dead connection does.
        static FieldInfo nmField; static FieldInfo dtField; static int dtApplied = -1;
        static void DisconnectTimeout()
        {
            if (coopNet == null || dtApplied == disconnectMs) return;
            try
            {
                if (nmField == null) nmField = AccessTools.Field(coopNet.GetType(), "netManager");
                var nm = nmField == null ? null : nmField.GetValue(coopNet);
                if (nm == null) return;
                if (dtField == null) dtField = AccessTools.Field(nm.GetType(), "DisconnectTimeout");
                if (dtField == null || dtField.FieldType != typeof(int)) { dtApplied = disconnectMs; return; }
                var old = (int)dtField.GetValue(nm);
                dtField.SetValue(nm, disconnectMs);
                dtApplied = disconnectMs;
                Log.W("NetSlim: a silent player now counts as gone after " + (disconnectMs / 1000) + " s (was " + (old / 1000) + " s)");
            }
            catch (Exception e) { dtApplied = disconnectMs; Log.W("NetSlim: disconnect timeout: " + (e.InnerException ?? e).Message); }
        }

        // which peers have an open catch-up queue right now (Coop phases: 0 Dropping, 1 Queueing, 2 Open, 3 Live, 4 Stopped)
        static void Joiners()
        {
            if (!queueOk || queueInst == null) return;
            try
            {
                var d = chChannels.GetValue(queueInst) as IDictionary;
                if (d == null) return;
                HashSet<object> now = null;
                foreach (DictionaryEntry e in d)
                {
                    var ph = Convert.ToInt32(chPhase.GetValue(e.Value));
                    if (ph == 1 || ph == 2) { if (now == null) now = new HashSet<object>(); now.Add(e.Key); }
                    else
                    {
                        nodes.Remove(e.Value);   // done joining: forget its queued nodes
                        Dictionary<string, int> tc;
                        if (typeCounts.TryGetValue(e.Value, out tc))
                        {
                            typeCounts.Remove(e.Value);
                            int all = tc.Values.Sum();
                            if (all > 0) Log.W("NetSlim: a joining player's catch-up queue received " + all + " message(s) while loading; by type: "
                                + string.Join(", ", tc.OrderByDescending(x => x.Value).Take(12).Select(x => x.Key + " " + x.Value).ToArray()));
                        }
                    }
                }
                if (now == null) { if (joining.Count > 0) joining = new HashSet<object>(); }
                else joining = now;
            }
            catch (Exception e) { Quiet("NetSlim joiners: " + (e.InnerException ?? e).Message); }
        }

        static void Stats()
        {
            var sb = new StringBuilder();
            lock (gate)
            {
                foreach (var r in rules)
                {
                    if (r.In == 0) continue;
                    if (sb.Length > 0) sb.Append(", ");
                    var saved = r.In > 0 ? Math.Max(0, 100.0 * (r.In - r.Out) / r.In) : 0;
                    sb.Append(r.Match).Append(" ").Append(r.In).Append(" -> ").Append(r.Out).Append(" (-").Append(saved.ToString("0", CultureInfo.InvariantCulture)).Append("%)");
                    r.In = 0; r.Out = 0;
                }
            }
            if (sb.Length > 0) Log.W("NetSlim last 60 s: " + sb);
            if (compacted > 0) { Log.W("NetSlim: join catch-up, " + compacted + " older queued update(s) removed or merged (" + rosterMerged + " item-roster merges) because a newer one of the same thing was queued"); compacted = 0; rosterMerged = 0; }
        }

        // ---------------------------------------------------------------------------------------- B. join queue
        // per peer channel: compaction key -> the queued node (LinkedListNode<IPacket>)
        // per peer channel, while joining: how many broadcasts of each message type reached the queue (logged when he is in)
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, Dictionary<string, int>> typeCounts = new System.Runtime.CompilerServices.ConditionalWeakTable<object, Dictionary<string, int>>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, Dictionary<string, object>> nodes = new System.Runtime.CompilerServices.ConditionalWeakTable<object, Dictionary<string, object>>();
        static PropertyInfo nodeList, nodeValue, listLast; static MethodInfo listRemove; static FieldInfo packetData, packetType; static Type msgPacket;

        static bool IsMsgPacket(Type t)
        {
            if (msgPacket != null) return t == msgPacket;
            if (t.FullName != "Common.PacketHandlers.MessagePacket") return false;
            var d = t.GetField("Data"); var m = t.GetField("MessageType");
            if (d == null || m == null || d.FieldType != typeof(byte[]) || m.FieldType != typeof(Type)) return false;
            packetData = d; packetType = m; msgPacket = t;
            return true;
        }

        static object ChannelOf(object queue, object peer)
        {
            var d = chChannels.GetValue(queue) as IDictionary;
            if (d == null || peer == null || !d.Contains(peer)) return null;
            return d[peer];
        }

        // v2: a positive item-roster change (NetworkItemRosterUpdate, +N of one item in one roster) is added to the
        // last queued positive change of the same item and roster, even when other messages came in between (Coop
        // merges only neighbours). Adding earlier only makes the count higher in between, so no removal can run
        // short; removals (negative) are never merged or moved. Uses Coop's own MessagePacket.TryMergeForJoinCatchUp.
        static FieldInfo fMergeKey, fOverflowed, fSerializer; static MethodInfo mTryMerge; static long rosterMerged;
        static bool RosterMerge(object queue, object peer, object packet, ref object __state)
        {
            if (!joinRosterMerge || !joinCompaction || !queueOk || !server || peer == null || packet == null || !joining.Contains(peer)) return false;
            if (!IsMsgPacket(packet.GetType())) return false;
            var mt = packetType.GetValue(packet) as Type;
            if (mt == null || mt.Name != "NetworkItemRosterUpdate") return false;
            var pt = packet.GetType();
            if (fMergeKey == null) fMergeKey = pt.GetField("JoinCatchUpMergeKey");
            if (mTryMerge == null) mTryMerge = pt.GetMethod("TryMergeForJoinCatchUp");
            if (fSerializer == null) fSerializer = AccessTools.Field(queue.GetType(), "serializer");
            if (fMergeKey == null || mTryMerge == null || fSerializer == null) { joinRosterMerge = false; Log.W("NetSlim: item-roster merge NOT AVAILABLE (Coop's MessagePacket changed)"); return false; }
            var mk = fMergeKey.GetValue(packet) as string;
            if (string.IsNullOrEmpty(mk)) return false;
            var ch = ChannelOf(queue, peer);
            if (ch == null) return false;
            if (fOverflowed == null) fOverflowed = AccessTools.Field(ch.GetType(), "Overflowed");
            var key = "R|" + mk;
            lock (chGate.GetValue(ch))
            {
                var ph = chPhase.GetValue(ch);
                if (ph == null || ph.ToString() != "Queueing") return false;
                if (fOverflowed != null && (bool)fOverflowed.GetValue(ch)) return false;
                var map = nodes.GetValue(ch, x => new Dictionary<string, object>());
                object node;
                if (map.TryGetValue(key, out node))
                {
                    var pending = chPending.GetValue(ch);
                    if (nodeList == null) { var nt = node.GetType(); nodeList = nt.GetProperty("List"); nodeValue = nt.GetProperty("Value"); }
                    if (pending != null && ReferenceEquals(nodeList.GetValue(node, null), pending) && !ReferenceEquals(chMerge.GetValue(ch), node))
                    {
                        var old = nodeValue.GetValue(node, null);
                        var args = new object[] { packet, fSerializer.GetValue(queue), null };
                        if (old != null && old.GetType() == pt && (bool)mTryMerge.Invoke(old, args) && args[2] != null)
                        {
                            var oldSize = Convert.ToInt64(replaySize.Invoke(queue, new[] { old }));
                            var newSize = Convert.ToInt64(replaySize.Invoke(queue, new[] { args[2] }));
                            nodeValue.SetValue(node, args[2], null);
                            chBytes.SetValue(ch, Math.Max(0L, (long)chBytes.GetValue(ch) + newSize - oldSize));
                            rosterMerged++; compacted++;
                            return true;   // handled: nothing new is queued
                        }
                    }
                    else map.Remove(key);
                }
            }
            __state = new object[] { ch, key };   // the postfix remembers the node if this packet gets queued
            return false;
        }

        public static bool QueuePrefix(object __instance, object peer, object packet, ref object __state, ref bool __result)
        {
            __state = null;
            try { if (RosterMerge(__instance, peer, packet, ref __state)) { __result = true; return false; } }
            catch (Exception e) { __state = null; Quiet("NetSlim roster merge: " + (e.InnerException ?? e).Message); }
            if (queueInst == null) queueInst = __instance;
            if (server && queueOk && peer != null && packet != null && joining.Contains(peer))
            {
                try
                {
                    var ch0 = ChannelOf(__instance, peer);
                    if (ch0 != null && IsMsgPacket(packet.GetType()))
                    {
                        var mt0 = packetType.GetValue(packet) as Type;
                        var tn = mt0 == null ? "?" : mt0.Name;
                        lock (chGate.GetValue(ch0)) { var tc = typeCounts.GetValue(ch0, x => new Dictionary<string, int>()); int n; tc.TryGetValue(tn, out n); tc[tn] = n + 1; }
                    }
                }
                catch { }
            }
            if (__state != null) return true;   // an item-roster change: its node is remembered by the postfix
            var key = curKey;
            if (key == null || !joinCompaction || !queueOk || !server || peer == null || !joining.Contains(peer)) return true;
            try
            {
                // only Coop's MessagePacket, and the key must belong to this very message type (safety net)
                if (packet == null || !IsMsgPacket(packet.GetType())) return true;
                var mt = packetType.GetValue(packet) as Type;
                if (mt == null || !key.StartsWith(mt.Name == "NetworkUpdatePartyBehavior" ? "P|" : mt.Name + "|", StringComparison.Ordinal)) return true;
                var ch = ChannelOf(__instance, peer);
                if (ch == null) return true;
                var g = chGate.GetValue(ch);
                lock (g)
                {
                    var map = nodes.GetValue(ch, x => new Dictionary<string, object>());
                    object node;
                    if (map.TryGetValue(key, out node))
                    {
                        map.Remove(key);
                        var pending = chPending.GetValue(ch);
                        if (nodeList == null) { var nt = node.GetType(); nodeList = nt.GetProperty("List"); nodeValue = nt.GetProperty("Value"); }
                        if (pending != null && ReferenceEquals(nodeList.GetValue(node, null), pending) && !ReferenceEquals(chMerge.GetValue(ch), node))
                        {
                            if (listRemove == null) listRemove = pending.GetType().GetMethod("Remove", new[] { node.GetType() });
                            var old = nodeValue.GetValue(node, null);
                            var size = Convert.ToInt64(replaySize.Invoke(__instance, new[] { old }));
                            listRemove.Invoke(pending, new[] { node });
                            chCount.SetValue(ch, Math.Max(0, (int)chCount.GetValue(ch) - 1));
                            chBytes.SetValue(ch, Math.Max(0L, (long)chBytes.GetValue(ch) - size));
                            compacted++;
                        }
                    }
                }
                __state = new object[] { ch, key };
            }
            catch (Exception e) { Quiet("NetSlim queue: " + (e.InnerException ?? e).Message); __state = null; }
            return true;
        }

        public static void QueuePostfix(object packet, object __state)
        {
            var st = __state as object[];
            if (st == null) return;
            try
            {
                var ch = st[0]; var key = (string)st[1];
                var g = chGate.GetValue(ch);
                lock (g)
                {
                    var pending = chPending.GetValue(ch);
                    if (pending == null) return;
                    if (listLast == null) listLast = pending.GetType().GetProperty("Last");
                    var last = listLast.GetValue(pending, null);
                    if (last == null) return;
                    if (nodeList == null) { var nt = last.GetType(); nodeList = nt.GetProperty("List"); nodeValue = nt.GetProperty("Value"); }
                    var v = nodeValue.GetValue(last, null);
                    if (packet == null || v == null || !IsMsgPacket(packet.GetType()) || v.GetType() != packet.GetType()) return;
                    if (!ReferenceEquals(packetData.GetValue(v), packetData.GetValue(packet))) return;   // not queued (sent live, or merged)
                    nodes.GetValue(ch, x => new Dictionary<string, object>())[key] = last;
                }
            }
            catch (Exception e) { Quiet("NetSlim queue: " + (e.InnerException ?? e).Message); }
        }

        // ---------------------------------------------------------------------------------------- C. census
        static void Census()
        {
            try
            {
                var campT = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Campaign");
                var camp = campT == null ? null : campT.GetProperty("Current", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
                var parties = camp == null ? null : campT.GetProperty("MobileParties").GetValue(camp, null) as IEnumerable;
                if (parties == null) return;
                var kinds = new[] { "IsLordParty", "IsBandit", "IsCaravan", "IsVillager", "IsMilitia", "IsGarrison", "IsPatrolParty" };
                var counts = new Dictionary<string, int>(); int total = 0, other = 0, inactive = 0, moving = 0;
                var banditBy = new Dictionary<string, int>(); var lordBy = new Dictionary<string, int>(); var militiaAt = new Dictionary<string, int>();
                var otherNames = new Dictionary<string, int>();
                long troops = 0;
                PropertyInfo[] ps = null; PropertyInfo active = null, faction = null, home = null, inSettle = null, memberRoster = null, totalMen = null, compProp = null;
                foreach (var p in parties)
                {
                    if (p == null) continue;
                    var pt = p.GetType();
                    if (ps == null)
                    {
                        ps = kinds.Select(k => pt.GetProperty(k)).ToArray(); active = pt.GetProperty("IsActive"); faction = pt.GetProperty("MapFaction");
                        home = pt.GetProperty("HomeSettlement"); inSettle = pt.GetProperty("CurrentSettlement"); memberRoster = pt.GetProperty("MemberRoster"); compProp = pt.GetProperty("PartyComponent");
                    }
                    total++;
                    if (active != null && !(bool)active.GetValue(p, null)) inactive++;
                    if (inSettle != null && inSettle.GetValue(p, null) == null) moving++;
                    try
                    {
                        var mr = memberRoster == null ? null : memberRoster.GetValue(p, null);
                        if (mr != null) { if (totalMen == null) totalMen = mr.GetType().GetProperty("TotalManCount"); troops += Convert.ToInt64(totalMen.GetValue(mr, null)); }
                    }
                    catch { }
                    string kind = null;
                    for (int i = 0; i < ps.Length; i++) if (ps[i] != null && (bool)ps[i].GetValue(p, null)) { kind = kinds[i].Substring(2); break; }
                    if (kind == null)
                    {
                        other++;
                        var c = compProp == null ? null : compProp.GetValue(p, null);
                        Bump(otherNames, c == null ? "no component" : c.GetType().Name);
                        continue;
                    }
                    Bump(counts, kind);
                    if (kind == "Bandit") Bump(banditBy, NameOf(faction == null ? null : faction.GetValue(p, null)));
                    else if (kind == "LordParty") Bump(lordBy, NameOf(faction == null ? null : faction.GetValue(p, null)));
                    else if (kind == "Militia")
                    {
                        var hs = home == null ? null : home.GetValue(p, null);
                        string st = "?";
                        if (hs != null) { var ht = hs.GetType(); st = (bool)ht.GetProperty("IsTown").GetValue(hs, null) ? "town" : (bool)ht.GetProperty("IsCastle").GetValue(hs, null) ? "castle" : (bool)ht.GetProperty("IsVillage").GetValue(hs, null) ? "village" : "other"; }
                        Bump(militiaAt, st);
                    }
                }
                Log.W("World census: " + total + " parties, " + troops + " troops (" + string.Join(", ", counts.OrderByDescending(x => x.Value).Select(x => x.Key + " " + x.Value).ToArray())
                    + ", other " + other + "; inactive " + inactive + "; on the map (not in a settlement) " + moving + ")");
                Log.W("   bandits by group: " + Top(banditBy, 12));
                Log.W("   lord parties by kingdom/faction: " + Top(lordBy, 20));
                // what makes the save (and the 5-minute autosave freeze) bigger over time
                string logs = "?", save = "?";
                try
                {
                    var leh = campT.GetProperty("LogEntryHistory") == null ? null : campT.GetProperty("LogEntryHistory").GetValue(camp, null);
                    var gal = leh == null ? null : leh.GetType().GetProperty("GameActionLogs");
                    var lst = gal == null ? null : gal.GetValue(leh, null) as ICollection;
                    if (lst != null) logs = lst.Count.ToString(CultureInfo.InvariantCulture);
                }
                catch { }
                try
                {
                    var sd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "CoopData", "DedicatedServer", "Game Saves");
                    var newest = Directory.Exists(sd) ? new DirectoryInfo(sd).GetFiles("*.sav").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault() : null;
                    if (newest != null) save = newest.Name + " " + (newest.Length / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
                }
                catch { }
                Log.W("   save: " + save + ", game log entries " + logs);
                Log.W("   militia by home: " + Top(militiaAt, 5) + (otherNames.Count > 0 ? "   | other parties: " + Top(otherNames, 8) : ""));
            }
            catch (Exception e) { Quiet("World census: " + (e.InnerException ?? e).Message); }
            try { ClanReport.Write(); } catch (Exception e) { Quiet("Clan report: " + (e.InnerException ?? e).Message); }   // clans, lords, war parties -> Admin\state\clans.json
        }
        static void Bump(Dictionary<string, int> d, string k) { int n; d.TryGetValue(k ?? "?", out n); d[k ?? "?"] = n + 1; }
        static string Top(Dictionary<string, int> d, int n) { return string.Join(", ", d.OrderByDescending(x => x.Value).Take(n).Select(x => x.Key + " " + x.Value).ToArray()); }
        static string NameOf(object f)
        {
            if (f == null) return "none";
            try { var n = f.GetType().GetProperty("Name"); var v = n == null ? null : n.GetValue(f, null); return v == null ? "?" : v.ToString(); }
            catch { return "?"; }
        }

        static DateTime quietUntil = DateTime.MinValue;
        static void Quiet(string s)
        {
            if (DateTime.UtcNow < quietUntil) return;
            quietUntil = DateTime.UtcNow.AddMinutes(2);
            Log.W(s);
        }
    }
}

// ============================================================================================================
//  CrashRescue.cs (v1, 10/12/2026) — server: a player whose game CRASHED in a battle, and who comes back to find
//  his party still stuck in that same battle, is taken out of THAT battle by the server (only the battle, see LeaveBattle).
//
//  Why: 09/12 محمد الفاتح crashed again and again entering one battle; every time he came back his party was still
//  in that map event, the battle started again, and he was stuck until the owner freed him by hand.
//
//  ALL of these must hold, otherwise nothing happens (Ahmed: only right after a crash, only when really stuck):
//   1. the player was IN A BATTLE (his game's report said "mission") within 40 s before he dropped from the server,
//      and his party was in a map event at that moment;
//   2. his game then sent a CRASH report with Bannerlord's own crash folder (a game that was closed, killed or froze
//      leaves no such folder and never counts — so killing the game to escape a battle frees nothing), and that crash
//      happened within 3 minutes of the drop;
//   3. he is back online, his party is still in THAT SAME map event (not a new battle), and no other online player
//      is in that battle (if others are still fighting it, it is alive and he can rejoin it: not stuck);
//   4. for 60 s in a row his game is not in a battle (on the map / in a menu: he cannot get on with it);
//   5. it is within 30 minutes of the drop, and only once per crash.
//  A player who re-enters the battle and plays it on is left alone (rule 4 restarts while he is in the battle;
//  when the battle ends his party leaves the map event and the case is closed).
//  Every step is written to aurelion.log as "CrashRescue: ...", and the player gets a chat line when he is freed.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;

namespace Aurelion.Core
{
    public static class CrashRescue
    {
        public const string Version = "1";

        class Seen { public WeakReference MapEvent; public DateTime LastOnline; public string Where = ""; public DateTime WhereAt = DateTime.MinValue; public DateTime LastMission = DateTime.MinValue; }
        class Case { public string Cid; public WeakReference MapEvent; public DateTime DroppedAt; public bool CrashConfirmed; public DateTime NotInBattleSince = DateTime.MinValue; public bool Done, OthersNoted; }

        static readonly object gate = new object();
        static readonly Dictionary<string, Seen> seen = new Dictionary<string, Seen>();
        static readonly Dictionary<string, Case> cases = new Dictionary<string, Case>();
        static DateTime nextTick = DateTime.MinValue;
        class Pending { public string Cid, Where; public object MapEvent; }
        static bool announced;

        // the player's game report (gateway thread, every 10 s): where his game is ("mission ...", "MapState", ...)
        public static void Where(string cid, string where)
        {
            if (string.IsNullOrEmpty(cid)) return;
            lock (gate)
            {
                Seen s;
                if (!seen.TryGetValue(cid, out s)) { s = new Seen(); seen[cid] = s; }
                s.Where = where ?? ""; s.WhereAt = DateTime.UtcNow;
                if (s.Where.StartsWith("mission", StringComparison.Ordinal)) s.LastMission = DateTime.UtcNow;
            }
        }

        // a crash report arrived (gateway thread). ageSec: how long ago, on the player's own clock, the game died.
        public static void OnCrash(string cid, double ageSec, string folder)
        {
            if (string.IsNullOrEmpty(cid)) return;
            lock (gate)
            {
                Case c;
                if (!cases.TryGetValue(cid, out c) || c.Done || c.CrashConfirmed) return;
                // only a real crash (Bannerlord wrote a crash folder). A game that was closed or killed leaves no folder,
                // so killing the game to get out of a battle never frees a party.
                if (string.IsNullOrWhiteSpace(folder) || folder.StartsWith("abrupt-exit", StringComparison.OrdinalIgnoreCase)) return;
                if (ageSec < 0 || double.IsNaN(ageSec) || double.IsInfinity(ageSec)) { Log.W("CrashRescue: crash report from " + AdminHost.NameOf(cid) + " has no valid time; not used"); return; }
                // Compare durations without subtracting an untrusted age from DateTime.
                var gap = Math.Abs((DateTime.UtcNow - c.DroppedAt).TotalSeconds - ageSec);
                if (gap > 180) { Log.W("CrashRescue: crash report from " + AdminHost.NameOf(cid) + " (" + folder + ") is " + Math.Round(gap) + " s away from his drop out of the battle; not this one"); return; }
                c.CrashConfirmed = true;
                Log.W("CrashRescue: " + AdminHost.NameOf(cid) + "'s game crashed in a battle (" + folder + "); if his party is still stuck in that battle once he is back, it will be freed");
            }
        }

        // server game thread, from AdminHost.Tick
        public static void Tick()
        {
            var now = DateTime.UtcNow;
            if (now < nextTick) return;
            nextTick = now.AddSeconds(5);
            if (!announced) { announced = true; Log.W("CrashRescue v" + Version + ": on (frees a party stuck in a battle only after its player's game crashed in it)"); }
            if (GameRules.Off("crashRescue")) return;
            var online = AdminHost.OnlineParties();   // cid -> party id (connected players)
            List<Pending> free = null;
            lock (gate)
            {
                // 1. who is online, in which map event; who dropped while in a battle
                foreach (var kv in online)
                {
                    Seen s;
                    if (!seen.TryGetValue(kv.Key, out s)) { s = new Seen(); seen[kv.Key] = s; }
                    s.LastOnline = now;
                    var me = MapEventOf(kv.Value);
                    s.MapEvent = me == null ? null : new WeakReference(me);
                }
                foreach (var kv in seen)
                {
                    if (online.ContainsKey(kv.Key)) continue;
                    var s = kv.Value;
                    if (s.LastOnline == DateTime.MinValue || (now - s.LastOnline).TotalSeconds > 15) continue;   // dropped just now (last seen within 15 s)
                    if (cases.ContainsKey(kv.Key) && !cases[kv.Key].Done && (now - cases[kv.Key].DroppedAt).TotalMinutes < 30) continue;
                    var me = s.MapEvent == null ? null : s.MapEvent.Target;
                    if (me == null) continue;
                    if ((s.LastOnline - s.LastMission).TotalSeconds > 40) continue;   // he was not in a battle when he dropped
                    cases[kv.Key] = new Case { Cid = kv.Key, MapEvent = new WeakReference(me), DroppedAt = s.LastOnline };
                    s.LastOnline = DateTime.MinValue;
                    Log.W("CrashRescue: " + AdminHost.NameOf(kv.Key) + " dropped out of the server while in a battle; waiting for his crash report");
                }
                // 2. open cases
                var drop = new List<string>();
                foreach (var kv in cases)
                {
                    var c = kv.Value;
                    if (c.Done || (now - c.DroppedAt).TotalMinutes > 30) { drop.Add(kv.Key); continue; }
                    if (!c.CrashConfirmed) continue;
                    string pid;
                    if (!online.TryGetValue(c.Cid, out pid)) { c.NotInBattleSince = DateTime.MinValue; continue; }
                    var stuckIn = c.MapEvent.Target;
                    var playerParty = PartyOf(pid);
                    if (playerParty == null || playerParty.Party == null) { c.NotInBattleSince = DateTime.MinValue; continue; }
                    var me = playerParty.Party.MapEvent;
                    if (stuckIn == null || me == null || !ReferenceEquals(me, stuckIn))
                    {
                        c.Done = true; drop.Add(kv.Key);
                        Log.W("CrashRescue: " + AdminHost.NameOf(c.Cid) + " is back and not in that battle any more; nothing to do");
                        continue;
                    }
                    // other players still in that battle: it is alive and he can go back in -> not stuck, leave it
                    string other = null; bool unknown = false;
                    foreach (var o in online)
                    {
                        if (o.Key == c.Cid) continue;
                        var otherParty = PartyOf(o.Value);
                        if (otherParty == null || otherParty.Party == null) { unknown = true; break; }
                        if (ReferenceEquals(otherParty.Party.MapEvent, stuckIn)) { other = o.Key; break; }
                    }
                    if (unknown) { c.NotInBattleSince = DateTime.MinValue; continue; }
                    if (other != null)
                    {
                        c.NotInBattleSince = DateTime.MinValue;
                        if (!c.OthersNoted) { c.OthersNoted = true; Log.W("CrashRescue: " + AdminHost.NameOf(c.Cid) + " is back, but " + AdminHost.NameOf(other) + " is still in that battle (it goes on, he can rejoin it); waiting"); }
                        continue;
                    }
                    Seen s; seen.TryGetValue(c.Cid, out s);
                    bool reported = s != null && (now - s.WhereAt).TotalSeconds <= 25;
                    bool inBattle = s != null && s.Where.StartsWith("mission", StringComparison.Ordinal);
                    if (!reported || inBattle) { c.NotInBattleSince = DateTime.MinValue; continue; }
                    if (c.NotInBattleSince == DateTime.MinValue) { c.NotInBattleSince = now; continue; }
                    if ((now - c.NotInBattleSince).TotalSeconds < 60) continue;
                    c.Done = true;
                    if (free == null) free = new List<Pending>();
                    free.Add(new Pending { Cid = c.Cid, Where = s.Where, MapEvent = stuckIn });
                }
                foreach (var k in drop) cases.Remove(k);
                // forget players gone for over an hour
                var old = new List<string>();
                foreach (var kv in seen) if (!online.ContainsKey(kv.Key) && (kv.Value.WhereAt == DateTime.MinValue || (now - kv.Value.WhereAt).TotalHours > 1) && !cases.ContainsKey(kv.Key)) old.Add(kv.Key);
                foreach (var k in old) seen.Remove(k);
            }
            // 3. a party taken out of its battle last time: check it really left, then tell the player
            if (checks.Count > 0)
            {
                var keep = new List<Check>();
                foreach (var k in checks)
                {
                    string pid; online.TryGetValue(k.Cid, out pid);
                    var party = PartyOf(pid ?? k.PartyId);
                    if (party == null || party.Party == null)
                    {
                        if ((now - k.At).TotalSeconds < 30) keep.Add(k);
                        else Log.W("CrashRescue: could not verify the party left the battle; no success reported");
                        continue;
                    }
                    var me = party.Party.MapEvent;
                    if (me == null || !ReferenceEquals(me, k.MapEvent.Target))
                    {
                        Log.W("CrashRescue: " + AdminHost.NameOf(k.Cid) + "'s party is out of that battle now");
                        if (pid != null) AdminHost.SayTo(k.Cid, "السيرفر فك جيشك من المعركة اللي اللعبة وقعت فيها. تقدر تكمّل عادي.");
                    }
                    else if ((now - k.At).TotalSeconds < 30) keep.Add(k);
                    else Log.W("CrashRescue: " + AdminHost.NameOf(k.Cid) + "'s party is STILL in that battle 30 s after the leave; left as it is (the owner can use unstuck)");
                }
                checks = keep;
            }
            if (free == null) return;
            foreach (var f in free)
            {
                // Recheck against a fresh online snapshot just before sending Coop's leave message.
                var current = AdminHost.OnlineParties();
                string pid;
                if (!current.TryGetValue(f.Cid, out pid)) continue;
                var playerParty = PartyOf(pid);
                if (playerParty == null || playerParty.Party == null || !ReferenceEquals(playerParty.Party.MapEvent, f.MapEvent)) continue;
                bool unsafeToLeave = false;
                foreach (var o in current)
                {
                    if (o.Key == f.Cid) continue;
                    var otherParty = PartyOf(o.Value);
                    if (otherParty == null || otherParty.Party == null || ReferenceEquals(otherParty.Party.MapEvent, f.MapEvent)) { unsafeToLeave = true; break; }
                }
                if (unsafeToLeave) { Log.W("CrashRescue: battle ownership changed or could not be verified; leave cancelled"); continue; }
                string why = "";
                if (LeaveBattle(pid, out why))
                {
                    checks.Add(new Check { Cid = f.Cid, PartyId = pid, MapEvent = new WeakReference(f.MapEvent), At = now });
                    Log.W("CrashRescue: taking " + AdminHost.NameOf(f.Cid) + "'s party out of the battle his game crashed in (back for 60 s in " + f.Where + ", still stuck in it, nobody else in it)");
                }
                else Log.W("CrashRescue: " + AdminHost.NameOf(f.Cid) + " is stuck in the battle his game crashed in, but was not freed: " + why);
            }
        }

        class Check { public string Cid, PartyId; public WeakReference MapEvent; public DateTime At; }
        static List<Check> checks = new List<Check>();

        // ONLY the battle: the same "leave the battle" Coop itself runs when a player leaves one (BattleJoinLeaveHandler).
        // Not Coop's full unstuck, which would also take him out of someone's army, his siege camp, a settlement or
        // captivity. A party in another lord's army is left alone (it moves with that army; the owner decides).
        // (Leaving a siege ASSAULT as the attacker ends that party's siege camp too: that is how Bannerlord's leave works.)
        internal static bool LeaveBattle(string partyId, out string why) { return LeaveBattle(partyId, false, out why); }
        internal static bool LeaveBattle(string partyId, bool breakSiege, out string why)   // 12/12: also used by Maintenance.cs (auto-free); 13/12: breakSiege
        {
            why = "";
            try
            {
                var mp = PartyOf(partyId);
                if (mp == null) { why = "party not found"; return false; }
                if (mp.Party == null || mp.Party.MapEvent == null) { why = "not in a battle any more"; return false; }
                if (mp.Army != null && mp.Army.LeaderParty != mp) { why = "his party is in the army of " + (mp.Army.LeaderParty == null ? "?" : mp.Army.LeaderParty.Name.ToString()) + " (the owner can use unstuck)"; return false; }
                var msgT = HarmonyLib.AccessTools.TypeByName("GameInterface.Services.MapEvents.Messages.Leave.PlayerLeaveBattleAttempted");
                var brokerT = HarmonyLib.AccessTools.TypeByName("Common.Messaging.MessageBroker");
                if (msgT == null || brokerT == null) { why = "Coop's leave-battle message not found"; return false; }
                var ctor = msgT.GetConstructors().FirstOrDefault(c => c.GetParameters().Length == 3 && c.GetParameters()[0].ParameterType.IsInstanceOfType(mp.Party));
                var instP = brokerT.GetProperty("Instance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
                var pub = brokerT.GetMethods().FirstOrDefault(m => m.Name == "Publish" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2);
                if (ctor == null || instP == null || pub == null) { why = "Coop's leave-battle message changed"; return false; }
                var msg = ctor.Invoke(new object[] { mp.Party, true, breakSiege });   // finish the player's battle menus; siege break only when asked
                pub.MakeGenericMethod(msgT).Invoke(instP.GetValue(null, null), new object[] { mp, msg });
                return true;
            }
            catch (Exception e) { why = (e.InnerException ?? e).Message; return false; }
        }

        static TaleWorlds.CampaignSystem.Party.MobileParty PartyOf(string partyId)
        {
            if (string.IsNullOrEmpty(partyId)) return null;
            if (partyId.StartsWith("MobileParty_", StringComparison.Ordinal)) partyId = partyId.Substring(12);   // Coop's id for the party
            try
            {
                foreach (var mp in TaleWorlds.CampaignSystem.Party.MobileParty.All)
                    if (mp != null && mp.StringId == partyId) return mp;
            }
            catch { }
            return null;
        }

        static object MapEventOf(string partyId)
        {
            var mp = PartyOf(partyId);
            return mp == null || mp.Party == null ? null : mp.Party.MapEvent;
        }
    }
}

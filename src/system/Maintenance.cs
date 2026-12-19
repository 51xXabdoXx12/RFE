// =====================================================================================================================
//  system/Maintenance.cs  v1 (12/12/2026) — the server's own housekeeping, every part switched from the Studio
//  (قواعد اللعب ← السيرفر والصيانة). Server only (the players' games only send what they see in their 10 s report).
//
//  1. "restart"   restart / save every N hours with a countdown in the middle of every player's screen, also inside
//                 battles (30, 20, 15, 10, 5, 4, 3, 2, 1 minutes, then "now"). Two ways:
//                   dsm  : Dedicated Server Manager restarts the server on its own schedule (same hours, counted from the
//                          server start); we warn and save the world 2 minutes before.
//                   self : we save and shut the server down ourselves at the time (DSM must start it again).
//  2. "afkKick"   a player who does not touch his game (no key, no mouse, or the game not in front) for N minutes AND
//                 whose party has not moved is kicked (warned one minute before). Battles never count.
//  3. "autoFree"  a player stuck with nobody able to free him:
//                   - his party still in a battle while his game has been on the map for N seconds and nobody is fighting
//                     that battle (the battle only, the same "leave" Coop runs; CrashRescue.LeaveBattle);
//                   - his game looping on a battle that cannot open (MissionCombatantsLogic "Number of teams is not 0",
//                     reported by PlayerWatch): taken out of that battle at once;
//                   - in an army whose leader is gone (dead, or a real player who is offline) for N minutes: Coop's unstuck.
//                 And the player's own chat command  !فك  (or !unstuck) for the same cases (any army, not captivity).
//  4. Coop registry counts: how many Coop objects were created and destroyed (LogWatch counts the Coop log lines),
//     written every 30 min, so a leak shows as a growing number (12/12 audit: TroopRoster 34,503 made / 5,394 removed
//     in 50 minutes). With "coopLog" rule option quietRegistry those lines are counted but not written to Coop's log.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CHero = TaleWorlds.CampaignSystem.Hero;
using CParty = TaleWorlds.CampaignSystem.Party.MobileParty;

namespace Aurelion.Core
{
    public static class Maintenance
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------------ what each player's game told us (10 s report)
        sealed class P
        {
            public string Cid = "";
            public string Where = ""; public DateTime WhereSince = DateTime.UtcNow;
            public double IdleS = -1; public DateTime At = DateTime.MinValue;
            public double X = double.NaN, Y = double.NaN; public DateTime MovedAt = DateTime.UtcNow;
            public bool AfkWarned; public DateTime AfkWarnAt = DateTime.MinValue;
            public int LoopN; public DateTime LoopAt = DateTime.MinValue; public DateTime AbortAt = DateTime.MinValue, LoopFreedAt = DateTime.MinValue;   // 13/12: battle closed on his game; last loop free
            public DateTime BattleMapSince = DateTime.MinValue, BattleObservedAt = DateTime.MinValue; public WeakReference BattleMapEvent, LoopFreedEvent, BattleObserved;   // track the actual battle, not just time
            public DateTime ArmyStuckSince = DateTime.MinValue;   // in an army whose leader is gone
            public DateTime LastFree = DateTime.MinValue;
        }
        static readonly Dictionary<string, P> ps = new Dictionary<string, P>(StringComparer.Ordinal);
        static readonly object lk = new object();

        static P Get(string cid)
        {
            P p;
            if (!ps.TryGetValue(cid, out p)) { p = new P(); p.Cid = cid; ps[cid] = p; }
            return p;
        }

        // gateway thread: the 10 s report of one player's game (Battle.GatewayPerf, after the address check)
        public static void Report(string cid, Dictionary<string, object> b, string where)
        {
            if (string.IsNullOrEmpty(cid) || b == null) return;
            var now = DateTime.UtcNow;
            string stuck = "", exitLine = "", loopLine = "", failLine = "", abortLine = "", siegeLine = "";
            lock (lk)
            {
                var p = Get(cid);
                if (where != p.Where) { p.Where = where ?? ""; p.WhereSince = now; }
                p.At = now;
                p.IdleS = Mj.N(b, "idleS", -1);
                var loops = Mj.N(b, "missionLoop", 0);
                if (loops > 0) { p.LoopN += (int)loops; p.LoopAt = now; loopLine = Mj.S(b, "missionLoopWhat", ""); }
                stuck = Mj.S(b, "stuckScreen", "");
                exitLine = Mj.S(b, "exitFreeze", "");
                failLine = Mj.S(b, "missionFail", "");
                abortLine = Mj.S(b, "missionAbort", "");
                siegeLine = Mj.S(b, "siegeFix", "");
                if (abortLine.Length > 0 && abortLine.StartsWith("battle", StringComparison.Ordinal)) p.AbortAt = now;
            }
            var who = AdminHost.NameOf(cid);
            if (stuck.Length > 0) Log.W("Stuck screen[" + who + "]: " + (stuck.Length > 900 ? stuck.Substring(0, 900) : stuck));
            if (exitLine.Length > 0) Log.W("Battle exit[" + who + "]: " + (exitLine.Length > 300 ? exitLine.Substring(0, 300) : exitLine));
            if (loopLine.Length > 0) Log.W("Battle loop[" + who + "]: " + (loopLine.Length > 300 ? loopLine.Substring(0, 300) : loopLine));
            if (failLine.Length > 0) Log.W("Battle start failed[" + who + "]: " + (failLine.Length > 700 ? failLine.Substring(0, 700) : failLine));
            if (abortLine.Length > 0) Log.W("Battle closed on the player's game[" + who + "]: " + abortLine);
            if (siegeLine.Length > 0) Log.W("Siege fix[" + who + "]: " + siegeLine);
            var clean = Mj.S(b, "coopClean", "");
            if (clean.Length > 0) Log.W("CoopClean[" + who + "]: " + (clean.Length > 200 ? clean.Substring(0, 200) : clean));
        }

        // ------------------------------------------------------------------ server tick (game thread, every frame)
        static DateTime next1 = DateTime.MinValue, next15 = DateTime.MinValue, nextCoop = DateTime.MinValue, nextClean = DateTime.UtcNow.AddMinutes(2);
        static bool announced;

        public static void Tick()
        {
            if (!Life.Server) return;
            var now = DateTime.UtcNow;
            if (!announced) { announced = true; Log.W("Maintenance v" + Version + ": restart countdown, AFK kick, auto-free, Coop registry counts (each one from its Studio rule)"); }
            if (now >= next1) { next1 = now.AddSeconds(1); try { RestartTick(now); } catch (Exception e) { Err("restart", e); } }
            if (now >= next15)
            {
                next15 = now.AddSeconds(15);
                try { PlayersTick(now); } catch (Exception e) { Err("players", e); }
            }
            try { CoopClean.Tick(null); } catch { }   // 12/12: battle leftovers out of Coop's object list (CoopClean.cs)
            if (now >= nextClean) { nextClean = now.AddMinutes(10); try { WorldClean(); } catch (Exception e) { Err("clean", e); } }
            if (now >= nextCoop) { if (nextCoop != DateTime.MinValue) { try { LogWatch.RegistryReport(); } catch { } } nextCoop = now.AddMinutes(30); }
        }

        static readonly Dictionary<string, DateTime> errQuiet = new Dictionary<string, DateTime>();
        static void Err(string part, Exception e)
        {
            DateTime t;
            if (errQuiet.TryGetValue(part, out t) && DateTime.UtcNow < t) return;
            errQuiet[part] = DateTime.UtcNow.AddMinutes(10);
            Log.W("Maintenance " + part + ": " + (e.InnerException ?? e).Message);
        }

        // ================================================================== 1. restart / save countdown
        static DateTime target = DateTime.MinValue;                 // the restart we are counting down to (UTC)
        static readonly HashSet<int> said = new HashSet<int>();    // minutes already announced for that target
        static bool savedForTarget, stoppedForTarget;
        static DateTime processStart = DateTime.MinValue;
        static string lastPlan = "";

        static int[] Plan(string id)
        {
            if (id == "short") return new[] { 15, 10, 5, 3, 2, 1 };
            if (id == "tiny") return new[] { 5, 2, 1 };
            return new[] { 30, 20, 15, 10, 5, 4, 3, 2, 1 };
        }

        // when is the next restart? (UTC)  firstHour < 0: every N hours from the server start (like DSM);
        // firstHour 0..23: at that hour Cairo time and every N hours after it.
        internal static DateTime NextRestart(DateTime nowUtc, double everyHours, int firstHour, DateTime startUtc)
        {
            if (everyHours < 1) everyHours = 1;
            var step = TimeSpan.FromHours(everyHours);
            if (firstHour < 0)
            {
                var k = Math.Floor((nowUtc - startUtc).TotalHours / everyHours) + 1;
                return startUtc.AddHours(k * everyHours);
            }
            var cairoNow = nowUtc.AddHours(CairoOffsetHours(nowUtc));
            var baseLocal = new DateTime(cairoNow.Year, cairoNow.Month, cairoNow.Day, Math.Min(23, firstHour), 0, 0).AddDays(-1);
            var t = baseLocal;
            while (t <= cairoNow) t = t.Add(step);
            return t.AddHours(-CairoOffsetHours(nowUtc));
        }
        static double CairoOffsetHours(DateTime utc)
        {
            try { var tz = TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time"); return tz.GetUtcOffset(utc).TotalHours; } catch { return 2; }
        }

        static void RestartTick(DateTime now)
        {
            var r = GameRules.Active("restart");
            if (r == null) { if (target != DateTime.MinValue) { target = DateTime.MinValue; said.Clear(); } return; }
            if (processStart == DateTime.MinValue) { try { processStart = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime(); } catch { processStart = now; } }
            double every = Math.Max(1, Math.Min(72, Mj.N(r, "everyHours", 8)));
            int first = (int)Math.Max(-1, Math.Min(23, Mj.N(r, "firstHour", -1)));
            var mode = "dsm";   // 12/12: Ahmed — the control panel (DSM) restarts; we only warn and save. "self" (we shut down) is off for good.
            var planId = Mj.S(r, "plan", "full");
            bool saveBefore = Life.Bo(r, "saveBefore", true);
            var key = every.ToString(IC) + "|" + first + "|" + mode + "|" + planId;
            // keep counting down to the same restart until 2 minutes after it (so "now" is said), then take the next one
            var t = (target != DateTime.MinValue && key == lastPlan && now <= target.AddMinutes(2)) ? target : NextRestart(now, every, first, processStart);
            if (t != target || key != lastPlan)
            {
                if (target != DateTime.MinValue && now < target && t != target) Log.W("Restart: plan changed, next restart " + Local(t));
                target = t; lastPlan = key; said.Clear(); savedForTarget = false; stoppedForTarget = false;
                Log.W("Restart v" + Version + ": next " + (mode == "self" ? "restart (we shut down)" : "restart (DSM)") + " at " + Local(t) + " Cairo, every " + every.ToString("0.#", IC) + " h, warnings " + string.Join(",", Plan(planId).Select(x => x.ToString(IC)).ToArray()) + " min");
            }
            var left = (target - now).TotalMinutes;
            foreach (var m in Plan(planId))
            {
                if (said.Contains(m)) continue;
                if (left <= m && left > m - 1.0)
                {
                    said.Add(m);
                    Announce(m == 1 ? "⚠ ريستارت للسيرفر بعد دقيقة واحدة! خلّص اللي في إيدك دلوقتي، والعالم هيتحفظ."
                                    : "⚠ ريستارت للسيرفر بعد " + m + " دقيقة. لو انت داخل معركة كبيرة خلّصها قبل الوقت. العالم هيتحفظ قبل الريستارت.");
                }
                else if (left <= m - 1.0) said.Add(m);   // already past (server started late in the window): stay quiet
            }
            if (saveBefore && !savedForTarget && left <= 2.0 && left > -1.0)
            {
                savedForTarget = true;
                bool ok; var o = AdminHost.RunCoop("coop.debug.save.force_autosave", new List<string>(), out ok);
                Log.W("Restart: world saved before the restart: " + (ok ? "ok" : o));
            }
            if (!said.Contains(0) && left <= 0)
            {
                said.Add(0);
                Announce("🔄 الريستارت دلوقتي. ادخلوا تاني بعد 3 دقايق. شكراً لصبركم.");
                if (mode == "self" && !stoppedForTarget)
                {
                    stoppedForTarget = true;
                    bool ok; var o = AdminHost.RunCoop("coop.server.shutdown", new List<string> { "15" }, out ok);
                    Log.W("Restart: server shutdown asked (15 s): " + o);
                    AdminHost.AuditSystem("restart", "", "", "ريستارت تلقائي كل " + every.ToString("0.#", IC) + " ساعة", ok, o);
                }
                else AdminHost.AuditSystem("restart", "", "", "وقت ريستارت DSM (كل " + every.ToString("0.#", IC) + " ساعة)", true, "تحذيرات وحفظ");
            }
        }

        static void Announce(string text)
        {
            var n = AdminHost.BannerToAll(text, "السيرفر");
            Log.W("Restart notice to " + n + " player(s): " + text);
        }

        static string Local(DateTime utc) { return utc.AddHours(CairoOffsetHours(utc)).ToString("dd/MM HH:mm", IC); }

        // the Studio and the twin read this: when is the next restart
        public static string NextRestartText() { return target == DateTime.MinValue ? "" : Local(target); }

        // ================================================================== 2 + 3. AFK kick and auto-free (every 15 s)
        static void PlayersTick(DateTime now)
        {
            var afk = GameRules.Active("afkKick");
            var free = GameRules.Active("autoFree");
            List<P> list;
            lock (lk)
            {
                foreach (var k in ps.Where(x => (now - x.Value.At).TotalMinutes > 10).Select(x => x.Key).ToList()) ps.Remove(k);
                list = ps.Values.Where(x => (now - x.At).TotalSeconds < 40).ToList();
            }
            if (afk == null && free == null) return;
            foreach (var p in list)
            {
                CParty party = null; CHero hero = null;
                try { hero = AdminHost.HeroOfController(p.Cid) as CHero; party = hero == null ? null : hero.PartyBelongedTo; } catch { }
                if (hero == null || party == null) continue;
                // moved?
                double x = double.NaN, y = double.NaN;
                try { x = party.Position.X; y = party.Position.Y; } catch { }
                if (!double.IsNaN(x))
                {
                    if (double.IsNaN(p.X) || Math.Abs(x - p.X) + Math.Abs(y - p.Y) > 0.3) { p.MovedAt = now; p.AfkWarned = false; }
                    p.X = x; p.Y = y;
                }
                bool inMission = p.Where.StartsWith("mission", StringComparison.Ordinal);
                bool onMap = p.Where.StartsWith("MapState", StringComparison.Ordinal);
                if (afk != null) { try { AfkCheck(afk, p, now, inMission); } catch (Exception e) { Err("afk", e); } }
                if (free != null) { try { FreeCheck(free, p, hero, party, now, inMission, onMap); } catch (Exception e) { Err("free", e); } }
            }
        }

        static void AfkCheck(Dictionary<string, object> r, P p, DateTime now, bool inMission)
        {
            double minutes = Math.Max(2, Math.Min(240, Mj.N(r, "minutes", 10)));
            bool needStill = Life.Bo(r, "partyStill", true);
            bool spareAdmins = Life.Bo(r, "spareAdmins", true);
            if (inMission || p.IdleS < 0) { p.AfkWarned = false; return; }      // fighting, or an old game that does not say
            if (spareAdmins && AdminHost.IsAdmin(p.Cid)) return;
            double idleMin = p.IdleS / 60.0;
            double stillMin = (now - p.MovedAt).TotalMinutes;
            double afkMin = needStill ? Math.Min(idleMin, stillMin) : idleMin;
            if (afkMin < minutes - 1) { p.AfkWarned = false; return; }
            if (!p.AfkWarned)
            {   // always one warning first, at least ~50 s before the kick
                p.AfkWarned = true; p.AfkWarnAt = now;
                AdminHost.BannerTo(p.Cid, "⚠ انت واقف من غير حركة من " + Math.Floor(afkMin).ToString("0", IC) + " دقيقة. حرّك جيشك أو المس اللعبة، وإلا هتتطرد بعد دقيقة (AFK).");
                Log.W("AFK: warned " + AdminHost.NameOf(p.Cid) + " (" + afkMin.ToString("0.0", IC) + " min without input" + (needStill ? " and without moving" : "") + ")");
                return;
            }
            if (afkMin >= minutes && (now - p.AfkWarnAt).TotalSeconds >= 50)
            {
                bool ok; var o = AdminHost.KickPlayer(p.Cid, "اتطردت لأنك فضلت واقف من غير حركة " + minutes.ToString("0", IC) + " دقيقة (AFK). تقدر تدخل تاني في أي وقت.", out ok);
                Log.W("AFK: kicked " + AdminHost.NameOf(p.Cid) + " after " + afkMin.ToString("0.0", IC) + " min: " + o);
                AdminHost.AuditSystem("afk-kick", p.Cid, AdminHost.NameOf(p.Cid), "واقف " + afkMin.ToString("0", IC) + " دقيقة من غير حركة", ok, o);
                p.AfkWarned = false; p.MovedAt = now;
            }
        }

        static void FreeCheck(Dictionary<string, object> r, P p, CHero hero, CParty party, DateTime now, bool inMission, bool onMap)
        {
            double battleSec = Math.Max(30, Math.Min(1800, Mj.N(r, "battleSeconds", 180)));
            double armyMin = Math.Max(1, Math.Min(120, Mj.N(r, "armyMinutes", 5)));
            bool loops = Life.Bo(r, "battleLoop", true);
            bool armies = Life.Bo(r, "armies", true);
            object me = null;
            try { me = party.MapEvent; } catch { }
            if (me == null) { p.BattleObserved = null; p.BattleObservedAt = DateTime.MinValue; }
            else if (p.BattleObserved == null || !ReferenceEquals(p.BattleObserved.Target, me))
            {
                p.BattleObserved = new WeakReference(me); p.BattleObservedAt = now;
                p.LoopN = 0; p.LoopAt = DateTime.MinValue; p.AbortAt = DateTime.MinValue;
            }
            // A client report cannot identify a server MapEvent; do not use one older than the observed event.
            bool aborted = p.AbortAt >= p.BattleObservedAt && (now - p.AbortAt).TotalSeconds < 60;
            bool loopObserved = p.LoopAt >= p.BattleObservedAt && p.LoopN >= 3 && (now - p.LoopAt).TotalSeconds < 40;
            if (loops && me != null && (loopObserved || aborted))
            {
                p.LoopN = 0; p.AbortAt = DateTime.MinValue;
                // the same battle again within 20 min (his army goes back to the same siege): this time his siege is ended too
                bool again = (now - p.LoopFreedAt).TotalMinutes < 20 && p.LoopFreedEvent != null && ReferenceEquals(p.LoopFreedEvent.Target, me);
                string why; var ok = CrashRescue.LeaveBattle(party.StringId, again, out why);
                if (ok) { p.LoopFreedAt = now; p.LoopFreedEvent = new WeakReference(me); }
                Log.W("AutoFree: " + AdminHost.NameOf(p.Cid) + "'s game could not open his battle (" + (aborted ? "closed on his game" : "looping") + (again ? ", again: his siege is ended too" : "") + "); taken out of it: " + (ok ? "ok" : why));
                if (ok) { AdminHost.BannerTo(p.Cid, "المعركة دي ماكانتش بتفتح عندك، فالسيرفر طلّعك منها. تقدر تدخل معركة جديدة عادي."); AdminHost.AuditSystem("auto-free", p.Cid, AdminHost.NameOf(p.Cid), "معركة مش بتفتح عنده", true, "خرج من المعركة"); }
                return;
            }
            if ((now - p.LoopAt).TotalSeconds > 60) p.LoopN = 0;
            // b. a dead battle: his party is in it, his game is on the map, and nobody plays it
            if (me != null && onMap && !inMission)
            {
                if (p.BattleMapSince == DateTime.MinValue || p.BattleMapEvent == null || !ReferenceEquals(p.BattleMapEvent.Target, me))
                { p.BattleMapSince = now; p.BattleMapEvent = new WeakReference(me); }
                if ((now - p.BattleMapSince).TotalSeconds >= battleSec && !SomeoneFights(me, p.Cid))
                {
                    p.BattleMapSince = DateTime.MinValue;
                    string why; var ok = CrashRescue.LeaveBattle(party.StringId, out why);
                    Log.W("AutoFree: " + AdminHost.NameOf(p.Cid) + " was in a battle nobody plays for " + battleSec.ToString("0", IC) + " s: " + (ok ? "taken out of it" : "not freed: " + why));
                    if (ok) { AdminHost.BannerTo(p.Cid, "كنت معلق في معركة محدش بيلعبها، فالسيرفر طلّعك منها."); AdminHost.AuditSystem("auto-free", p.Cid, AdminHost.NameOf(p.Cid), "معركة متعلقة " + battleSec.ToString("0", IC) + " ثانية", true, "خرج من المعركة"); }
                }
            }
            else { p.BattleMapSince = DateTime.MinValue; p.BattleMapEvent = null; }
            // c. an army whose leader is gone
            if (armies && !inMission)
            {
                string gone = ArmyLeaderGone(party);
                if (gone.Length > 0)
                {
                    if (p.ArmyStuckSince == DateTime.MinValue) p.ArmyStuckSince = now;
                    if ((now - p.ArmyStuckSince).TotalMinutes >= armyMin)
                    {
                        p.ArmyStuckSince = DateTime.MinValue;
                        bool ok; var o = AdminHost.RunCoop("coop.unstuck", new List<string> { p.Cid }, out ok);
                        Log.W("AutoFree: " + AdminHost.NameOf(p.Cid) + " was in an army whose leader " + gone + " for " + armyMin.ToString("0", IC) + " min: " + o);
                        if (ok) { AdminHost.BannerTo(p.Cid, "قائد الجيش اللي كنت فيه " + (gone.StartsWith("is offline", StringComparison.Ordinal) ? "خرج من اللعبة" : "مش موجود") + "، فالسيرفر فكّك من الجيش."); AdminHost.AuditSystem("auto-free", p.Cid, AdminHost.NameOf(p.Cid), "جيش قائده " + gone, true, o); }
                    }
                }
                else p.ArmyStuckSince = DateTime.MinValue;
            }
        }

        // is any OTHER online player inside a battle mission of this map event?
        static bool SomeoneFights(object mapEvent, string exceptCid)
        {
            // A missing or stale client report is not proof that another connected player is absent.
            // Be conservative: any connected party in this event, or one we cannot identify, blocks auto-free.
            try
            {
                foreach (var o in AdminHost.OnlineParties())
                {
                    if (o.Key == exceptCid) continue;
                    var h = AdminHost.HeroOfController(o.Key) as CHero;
                    var mp = h == null ? null : h.PartyBelongedTo;
                    if (mp == null || ReferenceEquals(mp.MapEvent, mapEvent)) return true;
                }
                return false;
            }
            catch { return true; }
        }

        // "" = the army is fine (or no army); otherwise why its leader is gone
        static string ArmyLeaderGone(CParty party)
        {
            try
            {
                var army = party.Army;
                if (army == null) return "";
                var lp = army.LeaderParty;
                if (lp == party) return "";
                if (lp == null) return "has no leader party";
                var lh = lp.LeaderHero;
                if (lh == null) return "has no leader";
                if (lh.IsDead) return "is dead";
                if (GameRules.IsPlayer(lh))
                {
                    var online = AdminHost.OnlinePlayerHeroes();
                    if (!online.Any(o => ReferenceEquals(o, lh))) return "is offline (" + lh.Name + ")";
                }
            }
            catch { }
            return "";
        }

        // ================================================================== 5. world clean-up (every 10 min, Studio "worldClean")
        //   crafting: heroes that died stay in the smithy's records (CraftingCampaignBehavior._heroCraftingRecords); Coop's
        //   hourly stamina sync looks each one up: "Failed to get id for Hero Created_4365" 2,062 times in 3 hours (12/12).
        static int cleanedTotal;
        static void WorldClean()
        {
            var r = GameRules.Active("worldClean");
            if (r == null || TaleWorlds.CampaignSystem.Campaign.Current == null) return;
            if (Life.Bo(r, "crafting", true))
            {
                var beh = TaleWorlds.CampaignSystem.Campaign.Current.GetCampaignBehavior<TaleWorlds.CampaignSystem.CampaignBehaviors.CraftingCampaignBehavior>();
                var f = beh == null ? null : typeof(TaleWorlds.CampaignSystem.CampaignBehaviors.CraftingCampaignBehavior).GetField("_heroCraftingRecords", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var dict = f == null ? null : f.GetValue(beh) as System.Collections.IDictionary;
                if (dict != null)
                {
                    var dead = new List<object>();
                    foreach (var k in dict.Keys) { var h = k as CHero; if (h == null || h.IsDead) dead.Add(k); }
                    foreach (var k in dead) dict.Remove(k);
                    if (dead.Count > 0) { cleanedTotal += dead.Count; Log.W("WorldClean: " + dead.Count + " dead hero(es) taken out of the smithy records (" + cleanedTotal + " since the start)"); }
                }
            }
        }

        // ================================================================== the player's own command:  !فك  /  !unstuck
        // AdminHost.ChatPrefix calls this for players who are not admins. true = handled (the line is not chat).
        public static bool PlayerCommand(string cid, string text)
        {
            var t = (text ?? "").Trim();
            if (t.Length < 2) return false;
            var w = t.Substring(1).Trim().ToLowerInvariant();
            if (w != "فك" && w != "unstuck" && w != "stuck" && w != "معلق") return false;
            var r = GameRules.Active("autoFree");
            if (r == null || !Life.Bo(r, "selfCommand", true)) { AdminHost.SayTo(cid, "[السيرفر]  الأمر ده مقفول دلوقتي. كلم الإدارة."); return true; }
            var cid0 = cid;
            AdminHost.OnMainThread(() => SelfFree(cid0, r));
            return true;
        }

        static void SelfFree(string cid, Dictionary<string, object> r)
        {
            var now = DateTime.UtcNow;
            double cool = Math.Max(1, Math.Min(120, Mj.N(r, "selfCooldown", 10)));
            P p; lock (lk) p = Get(cid);
            if ((now - p.LastFree).TotalMinutes < cool) { AdminHost.SayTo(cid, "[السيرفر]  استخدمت الأمر من شوية. استنى " + Math.Ceiling(cool - (now - p.LastFree).TotalMinutes) + " دقيقة."); return; }
            var hero = AdminHost.HeroOfController(cid) as CHero;
            var party = hero == null ? null : hero.PartyBelongedTo;
            if (hero == null || party == null) { AdminHost.SayTo(cid, "[السيرفر]  مش لاقي جيشك."); return; }
            if (hero.IsPrisoner) { AdminHost.SayTo(cid, "[السيرفر]  انت أسير. الأمر ده مش بيفك الأسر."); return; }
            if (p.At == DateTime.MinValue || (now - p.At).TotalSeconds > 40 || string.IsNullOrEmpty(p.Where))
            { AdminHost.SayTo(cid, "[السيرفر]  مش قادر أتأكد من مكانك دلوقتي. استنى شوية أو كلم الإدارة."); return; }
            if (p.Where.StartsWith("mission", StringComparison.Ordinal)) { AdminHost.SayTo(cid, "[السيرفر]  انت جوه معركة دلوقتي. اخرج منها الأول."); return; }
            string done = "";
            if (party.MapEvent != null)
            {
                if (SomeoneFights(party.MapEvent, cid)) { AdminHost.SayTo(cid, "[السيرفر]  فيه لاعيبة بيحاربوا في المعركة دي دلوقتي. ادخلها أو استنى تخلص."); return; }
                string why; if (CrashRescue.LeaveBattle(party.StringId, out why)) done = "طلعت من المعركة"; else done = "";
                if (done.Length == 0) { bool ok0; var o0 = AdminHost.RunCoop("coop.unstuck", new List<string> { cid }, out ok0); if (ok0) done = "اتفكيت (المعركة)"; else Log.W("AutoFree self: " + AdminHost.NameOf(cid) + " battle: " + why + " / " + o0); }
            }
            else if (party.Army != null && party.Army.LeaderParty != party)
            {
                bool ok; var o = AdminHost.RunCoop("coop.unstuck", new List<string> { cid }, out ok);
                if (ok) done = "طلعت من الجيش"; else Log.W("AutoFree self: " + AdminHost.NameOf(cid) + " army: " + o);
            }
            else { AdminHost.SayTo(cid, "[السيرفر]  مش لاقي حاجة معلقاك (مش في معركة ولا في جيش حد). لو الشاشة نفسها معلقة اكتب للإدارة."); return; }
            p.LastFree = now;
            AdminHost.SayTo(cid, done.Length > 0 ? "[السيرفر]  ✓ " + done + "." : "[السيرفر]  مقدرتش أفكك. الإدارة اتبلّغت.");
            Log.W("AutoFree self: " + AdminHost.NameOf(cid) + " asked !فك: " + (done.Length > 0 ? done : "failed"));
            AdminHost.AuditSystem("self-free", cid, AdminHost.NameOf(cid), "!فك", done.Length > 0, done.Length > 0 ? done : "فشل");
        }
    }
}

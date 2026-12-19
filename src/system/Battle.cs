// =====================================================================================
//  Battle.cs (v4, 30/11/2026)  —  battles and performance
//  C# 5 (the Studio compiles with /langversion:5): no ?. , no $"" , no nameof.
//  Game and Coop objects are reached by reflection only (like the rest of our code), so a game or Coop
//  version difference can never stop Coop's own methods: a failure ends in a catch and Coop's answer stays.
//
//  1. Performance report (players' games)
//     Every 10 s the game sends to the server gateway (POST :4201/perf): frames per second, slowest frame,
//     memory, agents in the scene and where the player is (map / battle / town ...). A watchdog thread
//     writes to aurelion.log when the game stops answering for 3 s or more; the next report carries it.
//     The server keeps the latest numbers in C:\ProgramData\Aurelion\Admin\devices.json.
//  2. Device score (server)
//     From those reports: the frames per second the PC keeps (battle frames count more), halved for
//     10 minutes after a freeze. Unknown PCs count as an average one (30).
//     a. Battle host: Coop picks the host by PreferredBattleHosts.RankOf (the list in mod-config is
//        empty here). Unlisted players get a rank from their score, so the strongest PC in the battle
//        hosts it (Coop waits up to 5 s for a higher-ranked player who is still loading).
//     b. AI armies: Coop gives every AI party with no player owner to the host
//        (BattleTroopReserveBuilder: owner ?? army leader ?? host). Now an AI party goes to the player on
//        ITS side whose PC has the most room (score against the troops he already runs) — the same path
//        Coop uses for the AI parties of a player's army. A side with no player keeps its AI on the host.
//  3. Commander down (players' games)
//     When the local player's hero falls in a Coop battle, his formations go to the team AI, which picks
//     a real tactic, instead of keeping orders like "follow me" with nobody to follow.
//     (The v11 order lock is removed in v14: Bannerlord already handles a fallen commander.) On the map he is wounded (Coop keeps
//     a fallen hero at 1 HP or more), captured if his side lost, healing if it won; HeroGuard (v3) stops any final
//     death (hero-guard.json "protect": "all" = every hero, "players" = heroes of real players' clans).
//
//  4. Join refused (players' games): the reason Coop shows gets one more line, in the player's language:
//     start the game from the Aurelion launcher.
//  5. Coop's log (server and players), one hook on Serilog's Logger.Write:
//     - "Failed to get peer for instance": packets still on their way to a player who has just left a
//       battle. Coop drops them (correctly); the line is no longer written, a count goes to aurelion.log
//       every 10 minutes instead.
//     - ObjectManager "Failed to get id / network handle / object": a change the server could not send
//       because the object is not registered. aurelion.log gets WHO asked (the calling methods), so each
//       one can be fixed at its source. The Coop line itself stays.
//
//  6. Siege ladders (players' games): the battle host hands a ladder to the PC whose troops stand at it, like
//     Coop already does for towers, rams and siege engines (EvaluateProximityCrewGrants).
//  7. Hits (players' games): a hit Coop would drop because its victim moved to another PC goes to that PC.
//  Server settings (no build needed, read every 30 s):
//    battle-balance.json      device score and how AI armies are shared (weak PCs get a small part)
//    (v16, 05/12: the automatic restart warnings are gone — restarts are manual now, with the admin's own message.)
//  Hooked from TryPatches as well (own files): 8 NetSlim, 9 BattleMix, 10 NetInterest, 11 Tactics, 12 HeroGuard,
//  13 WorldLimits (v12: fewer AI lord parties / hideout bandits / AI caravans on the campaign map),
//  14 KingdomRules (v13: offline shield, AI vs players, first-week rules, player clan cap).
//
//  v15 (04/12/2026): every Coop error on players' PCs (with or without an exception) and every item-pickup / mercenary
//  warning goes to the server in the 10 s report ("Battle diag[...]"); MyControllerId/AddDiag for KingdomRules v3.
//  v14 (04/12/2026): battles / hideouts / tournaments stuck on the loading screen. The order lock hooks (OrderController)
//  were patched on the campaign map; that ran MovementOrder's type initializer with no Mission -> it failed for the whole game
//  session, so Mission.AfterStart failed in every mission. The order lock is removed (Bannerlord already handles a fallen
//  commander); a check per mission reports a broken MovementOrder; Coop errors with an exception on players' PCs go to the
//  server (diag).
//  Switches (files in C:\ProgramData\Aurelion\Admin, read by the server):
//    battle-balance-off.txt   AI parties all go to the host again (Coop's rule)
//    battle-hostrank-off.txt  the host is picked the Coop way (first ready)
// =====================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class Battle
    {
        public const int Version = 30;   // v30 (12/12): slot 25 PlayerWatch (idle time, stuck screens, battle loop, exit freezes) into the report; Maintenance.Report; a freeze right after a battle no longer lowers the host score; stuck troops nudged (Studio "battleGuard"); LogWatch counts Coop registry lines (Studio "coopLog"); v29 (10/12): report "fairHits" (FairHits.cs, tournaments); v28 (10/12): "Battle still" — troops standing still while they should move, with what they are stuck on; v27 (10/12): report "moduleCheck" (ModuleCheck.cs); v26 (10/12): join refusal hint names the real cause when a needed mod did not load (Steam Workshop); v25 (10/12): slot 24 SafetyNet (engine doors guarded, players), report "safetyNet" + "spawnFix" (SpawnFix.cs, set up by SafetyNet), COOP_DISABLE_SEQ, CrashRescue fed with the players' place; v24 (09/12): no commander take-over in hideouts; v23 (09/12): slot 23 BattleAi (Studio battle/siege AI levels), fallen army marked; v22 (09/12): slot 22 PartyHold, report "partyHold", LogWatch: DebugMapEvent misses counted, callers of client roster notes; v21 (09/12): slot 21 Looters; v20: slot 20 MissionGuard; v19: slot 19 Succession (elections rule)
        static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin");

        // Coop's assemblies (Missions, GameInterface, Coop.Core, Serilog) load AFTER our module starts, so the patches
        // are applied one by one as their type appears: Setup() tries once, Tick() retries every 5 s for 15 minutes.
        static Harmony harm;
        static readonly bool[] patched = new bool[27];
        static DateTime nextTry = DateTime.MinValue, giveUpAt = DateTime.MaxValue;
        static bool allPatched, reportedMissing;
        static readonly string[] patchNames = { "", "", "host by device score", "commander succession", "join refusal hint", "log watch", "ladder hand-over", "hit forwarding", "net slim (fewer messages, shorter join catch-up)", "troop mix (45/35/20)", "party movement by distance", "smarter AI formations", "hero guard (no hero dies)", "world limits", "kingdom rules", "life", "world flow", "quiet", "hero birth sync", "succession", "mission guard", "looters", "party hold", "battle ai levels", "safety net", "player watch", "field battle depletion guard" };

        public static void Setup(Harmony h)
        {
            harm = h;
            giveUpAt = DateTime.UtcNow.AddMinutes(15);
            NoSeq();
            Log.W("Battle v" + Version + ": waiting for Coop to load, patches are applied as soon as their code is there");
            TryPatches();
        }

        // v25: Coop also sends every log line to a "Seq" log server at localhost:5341 that nobody runs here: each batch
        // fails (connection refused) and fills the logs and the black box with network errors. Coop skips Seq when
        // COOP_DISABLE_SEQ=1: set it for this game (works if Coop has not logged yet) and in the Windows user settings
        // so every later start of the game (or the server) has it from the first line. The normal log files are not touched.
        static void NoSeq()
        {
            try
            {
                if (Environment.GetEnvironmentVariable("COOP_DISABLE_SEQ") == "1") return;
                Environment.SetEnvironmentVariable("COOP_DISABLE_SEQ", "1");
                var t = new System.Threading.Thread(() =>
                {
                    try
                    {
                        var u = Environment.GetEnvironmentVariable("COOP_DISABLE_SEQ", EnvironmentVariableTarget.User);
                        if (string.IsNullOrEmpty(u)) { Environment.SetEnvironmentVariable("COOP_DISABLE_SEQ", "1", EnvironmentVariableTarget.User); Log.W("Battle: Coop's Seq log sending switched off (from the next start on)"); }
                    }
                    catch (Exception e) { Log.W("Battle: could not switch off Coop's Seq log sending: " + e.Message); }
                });
                t.IsBackground = true; t.Start();
            }
            catch { }
        }

        // a type from an assembly that is already loaded (no full scan of every assembly)
        internal static Type FindType(string asm, string name)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { if (a.GetName().Name == asm) { var t = a.GetType(name, false); if (t != null) return t; } } catch { }
            }
            return null;
        }

        static void TryPatches()
        {
            try { CrashReport.BlackBox(); } catch { }   // v20b: once; the last errors before a crash (CrashReport.cs v4)
            if (allPatched || harm == null) return;
            var st = BindingFlags.Static | BindingFlags.Public;
            // 2a. battle host rank + 2b. AI parties shared (server; slot 2 = both)
            if (!patched[2])
                try
                {
                    var ph = FindType("Missions", "Missions.Battles.PreferredBattleHosts");
                    var rb = FindType("GameInterface", "GameInterface.Services.MapEvents.TroopSupply.BattleTroopReserveBuilder");
                    if (ph != null && rb != null)
                    {
                        patched[2] = true;
                        var rank = AccessTools.Method(ph, "RankOf");
                        if (rank != null) harm.Patch(rank, null, new HarmonyMethod(typeof(Battle).GetMethod("RankPostfix", st))); else Log.W("Battle: PreferredBattleHosts.RankOf not found");
                        var al = AccessTools.Method(rb, "TryGetArmyLeaderPlayer");
                        if (al != null) harm.Patch(al, null, new HarmonyMethod(typeof(Battle).GetMethod("ArmyLeaderPostfix", st))); else Log.W("Battle: TryGetArmyLeaderPlayer not found");
                        Log.W("Battle: host by device score + AI armies shared by device score " + (rank != null && al != null ? "ON" : "PARTLY ON"));
                    }
                }
                catch (Exception e) { patched[2] = true; Log.W("Battle: host/AI sharing failed: " + (e.InnerException ?? e).Message); }
            // 3. commander down
            if (!patched[3])
                try
                {
                    var bc = FindType("Missions", "Missions.Battles.CoopBattleController");
                    if (bc != null)
                    {
                        patched[3] = true;
                        var rem = AccessTools.Method(bc, "OnAgentRemoved");
                        if (rem != null) { harm.Patch(rem, null, new HarmonyMethod(typeof(Battle).GetMethod("AgentRemovedPostfix", st))); Log.W("Battle: commander succession ON"); }
                        else Log.W("Battle: CoopBattleController.OnAgentRemoved not found");
                        // v14: the "fallen commander order lock" (9 OrderController hooks, v11) is REMOVED. Bannerlord already
                        // handles a fallen commander. Patching those hooks on the campaign map ran MovementOrder's type
                        // initializer with no Mission -> it failed for the whole game session and every battle / hideout /
                        // tournament stayed on the loading screen (Mission.AfterStart -> Team.Initialize -> Formation.Reset).
                    }
                }
                catch (Exception e) { patched[3] = true; Log.W("Battle: commander succession failed: " + (e.InnerException ?? e).Message); }
            // 4. refused join
            if (!patched[4])
                try
                {
                    var vm = FindType("Coop.Core", "Coop.Core.Client.States.ValidateModuleState");
                    if (vm != null)
                    {
                        patched[4] = true;
                        var rj = AccessTools.Method(vm, "RejectModuleValidation");
                        if (rj != null) { harm.Patch(rj, new HarmonyMethod(typeof(Battle).GetMethod("RejectPrefix", st))); Log.W("Battle: join refusal hint ON"); }
                        else Log.W("Battle: RejectModuleValidation not found");
                    }
                }
                catch (Exception e) { patched[4] = true; Log.W("Battle: join refusal hint failed: " + (e.InnerException ?? e).Message); }
            // 5. Coop's log
            if (!patched[5])
            {
                var r = LogWatch.Setup(harm);
                if (r != 0) patched[5] = true;
            }
            // 6. siege ladders
            if (!patched[6])
                try
                {
                    var smr = FindType("Missions", "Missions.Battles.SiegeMachineStateReplicator");
                    var lt = FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.SiegeLadder");
                    if (smr != null && lt != null)
                    {
                        patched[6] = true;
                        ladderT = lt;
                        crewGrantable = AccessTools.Method(smr, "IsCrewGrantableMachine");
                        var epg = AccessTools.Method(smr, "EvaluateProximityCrewGrants");
                        if (epg != null && crewGrantable != null)
                        {
                            harm.Patch(epg, null, null, new HarmonyMethod(typeof(Battle).GetMethod("CrewGrantTranspiler", st)));
                            Log.W(crewCalls == 1 ? "Battle: ladder hand-over ON" : "Battle: ladder hand-over NOT ON (" + crewCalls + " IsCrewGrantableMachine calls, expected 1)");
                        }
                        else Log.W("Battle: EvaluateProximityCrewGrants / IsCrewGrantableMachine not found");
                    }
                }
                catch (Exception e) { patched[6] = true; Log.W("Battle: ladder hand-over failed: " + (e.InnerException ?? e).Message); }
            // 7. hits forwarded
            if (!patched[7])
                try
                {
                    var bdr = FindType("Missions", "Missions.Battles.BattleDamageRouter");
                    if (bdr != null)
                    {
                        patched[7] = true;
                        var anb = AccessTools.Method(bdr, "ApplyNetworkDamage");
                        if (anb != null && anb.GetParameters().Length == 2) { harm.Patch(anb, new HarmonyMethod(typeof(Battle).GetMethod("ApplyDamagePrefix", st))); Log.W("Battle: hit forwarding ON"); }
                        else Log.W("Battle: BattleDamageRouter.ApplyNetworkDamage not found");
                    }
                }
                catch (Exception e) { patched[7] = true; Log.W("Battle: hit forwarding failed: " + (e.InnerException ?? e).Message); }
            // 8. fewer network messages + join catch-up compaction (NetSlim.cs, server)
            if (!patched[8])
            {
                var r8 = NetSlim.TryPatch(harm);
                if (r8 != 0) patched[8] = true;
            }
            // 9. troop mix in battle lines (BattleMix.cs, server)
            if (!patched[9])
            {
                var r9 = BattleMix.TryPatch(harm);
                if (r9 != 0) patched[9] = true;
            }
            // 10. party movement by distance (NetInterest.cs, server)
            if (!patched[10])
            {
                var r10 = NetInterest.TryPatch(harm);
                if (r10 != 0) patched[10] = true;
            }
            // 11. smarter AI formations (Tactics.cs, every PC)
            if (!patched[11])
            {
                var r11 = Tactics.TryPatch(harm);
                if (r11 != 0) patched[11] = true;
            }
            // 12. no hero dies (HeroGuard.cs, server)
            if (!patched[12])
            {
                var r12 = HeroGuard.TryPatch(harm);
                if (r12 != 0) patched[12] = true;
            }
            // 13. lighter campaign map: fewer AI lord parties, hideout bandits, AI caravans (WorldLimits.cs, server)
            if (!patched[13])
            {
                var r13 = WorldLimits.TryPatch(harm);
                if (r13 != 0) patched[13] = true;
            }
            // 14. kingdoms control: offline shield, AI vs players, first-week rules, player clan cap (KingdomRules.cs, server + players)
            if (!patched[14])
            {
                var r14 = KingdomRules.TryPatch(harm);
                if (r14 != 0) patched[14] = true;
            }
            // 15. life: deaths, executions, lord cap, world time, newborn sex (Life.cs, server + players)
            if (!patched[15])
            {
                var r15 = Life.TryPatch(harm);
                if (r15 != 0) patched[15] = true;
            }
            // 16. world flow: a joining game does not pause the world for everybody (WorldFlow.cs, server)
            if (!patched[16])
            {
                var r16 = WorldFlow.TryPatch(harm);
                if (r16 != 0) patched[16] = true;
            }
            // 17. noise: errors Coop logs for messages that cannot be sent (Quiet.cs)
            if (!patched[17])
            {
                var r17 = Quiet.TryPatch(harm);
                if (r17 != 0) patched[17] = true;
            }
            // 18. new heroes get their CharacterObject on the players' games at once (HeroBirthSync.cs, server)
            if (!patched[18])
            {
                var r18 = HeroBirthSync.TryPatch(harm);
                if (r18 != 0) patched[18] = true;
            }
            // 19. who may be elected ruler: player clans only if the Studio allows it (Succession.cs, server)
            if (!patched[19])
            {
                var r19 = Succession.TryPatch(harm);
                if (r19 != 0) patched[19] = true;
            }
            // 20. battles that never leave deployment, lord parties half-removed on the players' games (MissionGuard.cs)
            if (!patched[20])
            {
                var r20 = MissionGuard.TryPatch(harm);
                if (r20 != 0) patched[20] = true;
            }
            // 21. looters: number, spawn speed, size of new parties from the Studio rule "looters" (Looters.cs, server)
            if (!patched[21])
            {
                var r21 = Looters.TryPatch(harm);
                if (r21 != 0) patched[21] = true;
            }
            // 22. the party screen keeps the player's edits while server changes wait (PartyHold.cs, players)
            if (!patched[22])
            {
                var r22 = PartyHold.TryPatch(harm);
                if (r22 != 0) patched[22] = true;
            }
            // 23. battle / siege AI levels from the Studio: plan styles, soldier skill, morale, plan keeping, siege choices (BattleAi.cs, players)
            if (!patched[23])
            {
                var r23 = BattleAi.TryPatch(harm);
                if (r23 != 0) patched[23] = true;
            }
            // 24. an error that would close a player's game is held at the engine's door and reported (SafetyNet.cs)
            if (!patched[24])
            {
                var r24 = SafetyNet.TryPatch(harm);
                if (r24 != 0) patched[24] = true;
            }
            // 25. what the player's game sees: battle that cannot open (PlayerWatch.cs, players; the rest needs no patch)
            if (!patched[25])
            {
                var r25 = PlayerWatch.TryPatch(harm);
                if (r25 != 0) patched[25] = true;
            }
            // 26. In a Coop field battle, a local spawn count can say depleted while active allies remain.
            if (!patched[26])
            {
                var r26 = FieldDepletionGuard.TryPatch(harm);
                if (r26 != 0) patched[26] = true;
            }
            allPatched = patched[2] && patched[3] && patched[4] && patched[5] && patched[6] && patched[7] && patched[8] && patched[9] && patched[10] && patched[11] && patched[12] && patched[13] && patched[14] && patched[15] && patched[16] && patched[17] && patched[18] && patched[19] && patched[20] && patched[21] && patched[22] && patched[23] && patched[24] && patched[25] && patched[26];
            if (allPatched) Log.W("Battle v" + Version + ": all patches applied");
        }

        // the server refused this game (missing or wrong mods, old Coop): add how to fix it, in the player's language
        public static void RejectPrefix(ref string reason)
        {
            try
            {
                Log.W("Join refused by the server: " + (reason ?? ""));
                var r = reason ?? "";
                // v26: a mod the server needs did not load in this game (10/12: Shyizer Arabic from the Steam Workshop was
                // not loaded at all although the launcher passed it — Steam had not finished the Workshop item). Say that,
                // not the old Harmony/ButterLib text (players' games do not need those).
                if (r.IndexOf("module '", StringComparison.OrdinalIgnoreCase) >= 0 && r.IndexOf("required", StringComparison.OrdinalIgnoreCase) >= 0)
                    reason = r + "\n\n" + UiText.L(
                        "That mod did not load in your game. If it comes from the Steam Workshop: open Steam, check in Downloads that nothing is still downloading or updating, make sure you are subscribed to it, then close the game and start it again from the Bannerlord Aurelion launcher.",
                        "المود ده ما اتحمّلش في لعبتك. لو هو من ورشة ستيم: افتح ستيم، وشوف في التنزيلات إن مفيش حاجة لسه بتتنزل أو بتتحدّث، واتأكد إنك مشترك فيه، وبعدين اقفل اللعبة وافتحها تاني من لانشر بانرلورد أوريليون.");
                else
                    reason = r + "\n\n" + UiText.L(
                        "Start the game from the Bannerlord Aurelion launcher: it installs the server's version of the game files and mods and starts them for you.",
                        "افتح اللعبة من لانشر بانرلورد أوريليون: هو اللي بينزّل نسخة السيرفر من ملفات اللعبة والمودات ويشغّلها لك.");
            }
            catch { }
        }

        // every frame, from AdminHost.Tick (server and players)
        static volatile bool serverMode;
        internal static bool ServerMode { get { return serverMode; } }
        public static void Tick(bool isServer)
        {
            try
            {
                if (!allPatched && harm != null)
                {
                    var t = DateTime.UtcNow;
                    if (t >= nextTry) { nextTry = t.AddSeconds(5); TryPatches(); }
                    if (!allPatched && t >= giveUpAt && !reportedMissing)
                    {
                        reportedMissing = true;
                        var miss = new List<string>();
                        for (int i = 2; i < patched.Length; i++) if (!patched[i]) miss.Add(patchNames[i]);
                        Log.W("Battle: after 15 minutes Coop's code for these was still not loaded: " + string.Join(", ", miss.ToArray()));
                        allPatched = true;
                    }
                }
                if (isServer) serverMode = true;
                if (isServer) ServerTick(); else ClientTick();
            }
            catch (Exception e)
            {
                if (DateTime.UtcNow >= tickErrQuiet) { tickErrQuiet = DateTime.UtcNow.AddMinutes(5); Log.W("Battle tick: " + (e.InnerException ?? e).Message); }
            }
        }
        static DateTime tickErrQuiet = DateTime.MinValue;

        // ============================================================== 1. performance report (players)
        static readonly System.Diagnostics.Stopwatch frameSw = new System.Diagnostics.Stopwatch();
        static long beatTicks;                  // Stopwatch timestamp of the last frame (read by the watchdog)
        static volatile string place = "start";
        static Thread watchdog;
        static readonly object stallLock = new object();
        static readonly List<string> stalls = new List<string>();
        static int frames; static double worstMs, sumMs;
        static DateTime nextReport = DateTime.MinValue, nextWhere = DateTime.MinValue;
        static volatile bool sending;
        static string cid = "";
        static Type missionT, campaignT, gsmT;

        // ---- battle diagnostics sent with the report, so nobody has to fetch logs from the players' PCs
        //  diag:   Coop's battle warnings/errors on this PC, counted by kind (last 10 s)
        //  jitter: troops that keep moving but get nowhere (the "turning in place" seen in sieges)
        //  frozen: sent by the watchdog thread itself while the game is not answering
        static readonly object diagLock = new object();
        static readonly Dictionary<string, int> diag = new Dictionary<string, int>();
        static volatile string reportUrl;
        static readonly Dictionary<string, string> diagSample = new Dictionary<string, string>();
        public static void CountDiag(object level, string t, object[] pv) { CountDiag(level, t, pv, null); }
        public static void CountDiag(object level, string t, object[] pv, Exception ex)
        {
            try
            {
                var lv = level == null ? "" : level.ToString();
                bool bad = lv == "Warning" || lv == "Error" || lv == "Fatal";
                // v14: every Coop error with an exception on this PC (any kind, not only battle lines) goes to the server too,
                //      with the exception, e.g. "Failed to run Game.OnTick {TypeInitializationException: ... MovementOrder ...}"
                if ((lv == "Error" || lv == "Fatal") && ex != null && !serverMode)
                {
                    var inner = ex; while (inner.InnerException != null) inner = inner.InnerException;
                    var what = ex.GetType().Name + ": " + ex.Message + (ReferenceEquals(inner, ex) ? "" : " <- " + inner.GetType().Name + ": " + inner.Message);
                    if (what.Length > 200) what = what.Substring(0, 200);
                    // v17: where it happened (first frames of the innermost stack), so the server sees the code line
                    try
                    {
                        var st = inner.StackTrace ?? ex.StackTrace ?? "";
                        var fr = st.Split('\n').Select(x => x.Trim()).Where(x => x.StartsWith("at ", StringComparison.Ordinal)).Take(4).Select(x => { var i = x.IndexOf(" in ", StringComparison.Ordinal); return i > 0 ? x.Substring(0, i) : x; }).ToArray();
                        if (fr.Length > 0) what += " @ " + string.Join(" | ", fr);
                        if (what.Length > 600) what = what.Substring(0, 600);
                    }
                    catch { }
                    var k = "ERR " + (t.Length > 100 ? t.Substring(0, 100) : t) + " | " + (what.Length > 90 ? what.Substring(0, 90) : what);
                    PlayerWatch.NoteError(what);
                    lock (diagLock)
                    {
                        int n0; diag.TryGetValue(k, out n0);
                        if (n0 > 0 || diag.Count < 60) { diag[k] = n0 + 1; if (n0 == 0) diagSample[k] = what; }
                    }
                    return;
                }
                // v15: on players' PCs every Coop error (also the ones without an exception, e.g. "Failed to get id ...") and
                //      every warning about item pickup or mercenary service goes to the server too, with its values.
                bool pickupOrMerc = t.IndexOf("ickup", StringComparison.Ordinal) >= 0 || t.IndexOf("WorldItem", StringComparison.Ordinal) >= 0
                    || t.IndexOf("world item", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("ercenar", StringComparison.Ordinal) >= 0;
                if (!serverMode && ((lv == "Error" || lv == "Fatal") || (lv == "Warning" && pickupOrMerc) || (pickupOrMerc && (t.IndexOf("Reject", StringComparison.Ordinal) >= 0 || t.IndexOf("Ignored", StringComparison.Ordinal) >= 0 || t.IndexOf("Discarded", StringComparison.Ordinal) >= 0 || t.IndexOf("lost", StringComparison.OrdinalIgnoreCase) >= 0))))
                {
                    var k2 = (lv == "Warning" ? "WRN " : lv == "Error" || lv == "Fatal" ? "ERR " : "INF ") + (t.Length > 110 ? t.Substring(0, 110) : t);
                    lock (diagLock)
                    {
                        int n2; diag.TryGetValue(k2, out n2); if (n2 == 0 && diag.Count >= 60) return; diag[k2] = n2 + 1;
                        if (n2 == 0 && pv != null && pv.Length > 0)
                        {
                            var sb2 = new StringBuilder();
                            for (int i = 0; i < pv.Length && sb2.Length < 160; i++)
                            {
                                if (i > 0) sb2.Append(", ");
                                var sv = pv[i] == null ? "null" : Convert.ToString(pv[i], CultureInfo.InvariantCulture);
                                // v18: a value that is a stack trace (Coop's "Client created managed ...; caller=") is cut to the first
                                // game/mod frames, so the server sees WHO did it, not "System.Environment.GetStackTrace"
                                if (sv.IndexOf("   at ", StringComparison.Ordinal) >= 0)
                                {
                                    var fr = sv.Split('\n').Select(x => x.Trim()).Where(x => x.StartsWith("at ", StringComparison.Ordinal)
                                        && x.IndexOf("System.Environment", StringComparison.Ordinal) < 0 && x.IndexOf("Serilog", StringComparison.Ordinal) < 0
                                        && x.IndexOf("LifetimePatches", StringComparison.Ordinal) < 0 && x.IndexOf("CallSiteLogLimiter", StringComparison.Ordinal) < 0
                                        && x.IndexOf("Common.Logging", StringComparison.Ordinal) < 0 && x.IndexOf("_Patch", StringComparison.Ordinal) < 0)
                                        .Take(5).Select(x => { var j = x.IndexOf(" in ", StringComparison.Ordinal); return j > 0 ? x.Substring(0, j) : x; }).ToArray();
                                    sv = "@ " + string.Join(" | ", fr);
                                    if (sv.Length > 420) sv = sv.Substring(0, 420);
                                }
                                sb2.Append(sv);
                            }
                            diagSample[k2] = sb2.Length > 520 ? sb2.ToString(0, 520) : sb2.ToString();
                        }
                    }
                    return;
                }
                bool battle = t.StartsWith("[Battle", StringComparison.Ordinal) || t.StartsWith("[Siege", StringComparison.Ordinal) || t.StartsWith("[Agent", StringComparison.Ordinal)
                    || t.StartsWith("[Formation", StringComparison.Ordinal) || t.StartsWith("[Deploy", StringComparison.Ordinal) || t.StartsWith("[Mission", StringComparison.Ordinal)
                    || t.StartsWith("[TroopSupply", StringComparison.Ordinal) || t.IndexOf("Siege", StringComparison.Ordinal) >= 0 || t.IndexOf("puppet", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!battle) return;
                bool handover = t.IndexOf("grant", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("claim", StringComparison.OrdinalIgnoreCase) >= 0
                    || t.IndexOf("authority", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("Elected", StringComparison.Ordinal) >= 0
                    || t.IndexOf("Promot", StringComparison.Ordinal) >= 0 || t.IndexOf("migrat", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!bad && !handover && t.IndexOf("Drop", StringComparison.Ordinal) < 0 && t.IndexOf("Reject", StringComparison.Ordinal) < 0 && t.IndexOf("ailed", StringComparison.Ordinal) < 0
                    && t.IndexOf("could not", StringComparison.OrdinalIgnoreCase) < 0 && t.IndexOf("stale", StringComparison.OrdinalIgnoreCase) < 0) return;
                var key = t.Length > 110 ? t.Substring(0, 110) : t;
                lock (diagLock)
                {
                    int n; diag.TryGetValue(key, out n); if (n == 0 && diag.Count >= 60) return; diag[key] = n + 1;
                    if (n == 0 && pv != null && pv.Length > 0)
                    {
                        var sb = new StringBuilder();
                        for (int i = 0; i < pv.Length && sb.Length < 160; i++) { if (i > 0) sb.Append(", "); sb.Append(pv[i] == null ? "null" : Convert.ToString(pv[i], CultureInfo.InvariantCulture)); }
                        diagSample[key] = sb.Length > 160 ? sb.ToString(0, 160) : sb.ToString();
                    }
                }
            }
            catch { }
        }
        static readonly Dictionary<string, DateTime> diagSeen = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        // v22: one extra line for the next report (LogWatch: who on this game changes a synced troop roster)
        public static void DiagNote(string key, string sample)
        {
            lock (diagLock)
            {
                int n; diag.TryGetValue(key, out n);
                if (n == 0 && diag.Count >= 60) return;
                diag[key] = n + 1;
                if (n == 0 && !string.IsNullOrEmpty(sample)) diagSample[key] = sample.Length > 520 ? sample.Substring(0, 520) : sample;
            }
        }

        static List<object> TakeDiag()
        {
            lock (diagLock)
            {
                var l = diag.OrderByDescending(x => x.Key.StartsWith("MERC", StringComparison.Ordinal) || x.Key.IndexOf("ickup", StringComparison.Ordinal) >= 0 ? 1 : 0).ThenByDescending(x => x.Value).Take(15).Select(x => { string smp; diagSample.TryGetValue(x.Key, out smp); return (object)(x.Value + "x " + x.Key + (string.IsNullOrEmpty(smp) ? "" : "  {" + smp + "}")); }).ToList();
                diag.Clear(); diagSample.Clear();
                return l;
            }
        }

        // jitter: every 3 s, the humans of the battle; one that moved at > 1 m/s in all of its last 3 samples
        // but is less than 2 m from where it was 6 s ago is "moving without getting anywhere"
        class Track { public float X, Y; public float X1, Y1, X2, Y2; public int Fast; public int Seen; public int Still; public bool Noted; public int Nudges; }
        static readonly Dictionary<int, Track> tracks = new Dictionary<int, Track>();
        static DateTime nextJitter = DateTime.MinValue;
        static object lastMission;
        static int jitterNow, jitterHumans; static string jitterWhere = "";
        // v28: troops that STAND still while the place they should go to is more than 5 m away (10/12: "some troops
        // stand frozen and do not move, even when ordered" — يوليوس). 5 samples in a row (15 s), not fighting, not on a
        // ladder/engine. What they are stuck on is recorded so we know if it is the game, Coop or our code.
        static int stillNow; static string stillWhere = ""; static readonly List<string> stillSamples = new List<string>();
        static MethodInfo agTargetM, agNavM, agWorldPosM; static PropertyInfo agPausedP, agLockedP, agDetachedP, agAiCtlP, agAiFlagsP, agNameP, agMountP;
        static PropertyInfo agIndexP, agHumanP, agHealthP, agPosP, agTeamP, agFormP, teamSideP, formClassP, agEnemyP, agUsingP, agDetP, agCtlP; static MethodInfo agVelM, agActiveM; static FieldInfo formClassF;   // Formation.FormationIndex is a field (the old property lookup gave "?")
        static int stillCount; static readonly Dictionary<string, int> stillBy = new Dictionary<string, int>();
        static void SampleJitter(DateTime now)
        {
            if (now < nextJitter) return;
            nextJitter = now.AddSeconds(3);
            try
            {
                var m = CurrentMission();
                if (m == null) { if (tracks.Count > 0) tracks.Clear(); lastMission = null; jitterNow = 0; jitterHumans = 0; return; }
                if (!ReferenceEquals(m, lastMission)) { tracks.Clear(); lastMission = m; }
                var agents = G(m, "Agents") as IEnumerable;
                if (agents == null) return;
                var seen = new HashSet<int>();
                int humans = 0, jitter = 0; var by = new Dictionary<string, int>();
                stillCount = 0; stillBy.Clear();
                // v30: Studio "battleGuard": a troop of THIS PC that stands still while its order says go is woken up
                var bg = GameRules.Active("battleGuard");
                bool nudgeOn = bg != null && Life.Bo(bg, "nudge", true);
                int nudgeAt = bg == null ? 999 : (int)Math.Max(3, Math.Min(40, Math.Round(Mj.N(bg, "nudgeSeconds", 21) / 3.0)));
                foreach (var a in agents)
                {
                    if (a == null) continue;
                    if (agIndexP == null)
                    {
                        var t = a.GetType();
                        agIndexP = t.GetProperty("Index"); agHumanP = t.GetProperty("IsHuman"); agHealthP = t.GetProperty("Health"); agPosP = t.GetProperty("Position");
                        agTeamP = t.GetProperty("Team"); agFormP = t.GetProperty("Formation");
                        agEnemyP = t.GetProperty("ImmediateEnemy"); agUsingP = t.GetProperty("CurrentlyUsedGameObject");
                        agDetP = t.GetProperty("Detachment"); agCtlP = t.GetProperty("Controller");
                        agVelM = t.GetMethod("GetCurrentVelocity", Type.EmptyTypes); agActiveM = t.GetMethod("IsActive", Type.EmptyTypes);
                    }
                    if (agIndexP == null || agPosP == null || agVelM == null) return;
                    if (agHumanP != null && !(bool)agHumanP.GetValue(a, null)) continue;
                    if (agActiveM != null && !(bool)agActiveM.Invoke(a, null)) continue;
                    if (agHealthP != null && Convert.ToSingle(agHealthP.GetValue(a, null)) <= 0) continue;
                    humans++;
                    var idx = (int)agIndexP.GetValue(a, null); seen.Add(idx);
                    var pos = agPosP.GetValue(a, null); var vel = agVelM.Invoke(a, null);
                    float px = F(pos, "x"), py = F(pos, "y"), vx = F(vel, "x"), vy = F(vel, "y");
                    var speed = Math.Sqrt(vx * vx + vy * vy);
                    Track tr;
                    if (!tracks.TryGetValue(idx, out tr)) { tr = new Track { X = px, Y = py, X1 = px, Y1 = py, X2 = px, Y2 = py }; tracks[idx] = tr; }
                    tr.X2 = tr.X1; tr.Y2 = tr.Y1; tr.X1 = tr.X; tr.Y1 = tr.Y; tr.X = px; tr.Y = py; tr.Seen++;
                    tr.Fast = speed > 1.0 ? Math.Min(tr.Fast + 1, 9) : 0;
                    var dx = px - tr.X2; var dy = py - tr.Y2;
                    bool busyAgent = false, busyKnown = agEnemyP != null && agUsingP != null;   // do not interfere if combat / siege activity cannot be checked
                    try { if (busyKnown) busyAgent = agEnemyP.GetValue(a, null) != null || agUsingP.GetValue(a, null) != null; } catch { busyKnown = false; }
                    if (busyAgent) tr.Fast = 0;
                    // v28: standing still while it should be going somewhere
                    try
                    {
                        if (agTargetM == null)
                        {
                            var t = a.GetType();
                            agTargetM = t.GetMethod("GetTargetPosition", Type.EmptyTypes); agNavM = t.GetMethod("GetCurrentNavigationFaceId", Type.EmptyTypes);
                            agPausedP = t.GetProperty("IsPaused"); agLockedP = t.GetProperty("MovementLockedState"); agDetachedP = t.GetProperty("IsDetachedFromFormation");
                            agAiCtlP = t.GetProperty("IsAIControlled"); agAiFlagsP = t.GetProperty("AIStateFlags"); agNameP = t.GetProperty("Name"); agMountP = t.GetProperty("MountAgent");
                        }
                        float far = 0;
                        if (!busyAgent && speed < 0.3 && agTargetM != null)
                        {
                            var tp = agTargetM.Invoke(a, null);
                            float tx = F(tp, "x"), ty = F(tp, "y");
                            if (tx != 0 || ty != 0) far = (float)Math.Sqrt((tx - px) * (tx - px) + (ty - py) * (ty - py));
                        }
                        tr.Still = far > 5f ? Math.Min(tr.Still + 1, 999) : 0;
                        if (nudgeOn && busyKnown && tr.Still >= nudgeAt && tr.Still % nudgeAt == 0 && tr.Nudges < 3 && Nudge(a, tr.Nudges)) { tr.Nudges++; nudged++; }
                        if (tr.Still >= 5)
                        {
                            stillCount++;
                            string side = "?", cls = "?", ctl = "?";
                            try { var team = agTeamP == null ? null : agTeamP.GetValue(a, null); if (team != null) { if (teamSideP == null) teamSideP = team.GetType().GetProperty("Side"); side = Convert.ToString(teamSideP.GetValue(team, null)); } } catch { }
                            try { var f = agFormP == null ? null : agFormP.GetValue(a, null); if (f != null) { if (formClassF == null) formClassF = f.GetType().GetField("FormationIndex"); cls = Convert.ToString(formClassF.GetValue(f)); } else cls = "none"; } catch { }
                            try { if (agCtlP != null) ctl = Convert.ToString(agCtlP.GetValue(a, null)); } catch { }
                            int nav = -9; bool paused = false, detached = false, aiCtl = false; string locked = "?", flags = "?", name = "?"; bool mounted = false;
                            try { if (agNavM != null) nav = Convert.ToInt32(agNavM.Invoke(a, null)); } catch { }
                            try { if (agPausedP != null) paused = (bool)agPausedP.GetValue(a, null); } catch { }
                            try { if (agDetachedP != null) detached = (bool)agDetachedP.GetValue(a, null); } catch { }
                            try { if (agAiCtlP != null) aiCtl = (bool)agAiCtlP.GetValue(a, null); } catch { }
                            try { if (agLockedP != null) locked = Convert.ToString(agLockedP.GetValue(a, null)); } catch { }
                            try { if (agAiFlagsP != null) flags = Convert.ToString(agAiFlagsP.GetValue(a, null)); } catch { }
                            try { if (agNameP != null) name = Convert.ToString(agNameP.GetValue(a, null)); } catch { }
                            try { if (agMountP != null) mounted = agMountP.GetValue(a, null) != null; } catch { }
                            var k = side + "/" + cls + "/" + ctl + (paused ? "/PAUSED" : "") + (nav < 0 ? "/NO-GROUND" : "") + (locked != "None" && locked != "?" ? "/locked-" + locked : "") + (detached ? "/detached" : "");
                            int n; stillBy.TryGetValue(k, out n); stillBy[k] = n + 1;
                            if (!tr.Noted && stillSamples.Count < 4)
                            {
                                tr.Noted = true;
                                stillSamples.Add(name + " [" + side + "/" + cls + "/" + ctl + (mounted ? "/mounted" : "") + "] still " + (tr.Still * 3) + " s, " + Math.Round(far, 0) + " m from where it should go"
                                    + ", ground " + nav + ", paused " + paused + ", locked " + locked + ", detached " + detached + ", ai " + aiCtl + ", flags " + flags + " @ " + Math.Round(px, 0) + "," + Math.Round(py, 0));
                            }
                        }
                    }
                    catch { }
                    if (!busyAgent && tr.Seen >= 3 && tr.Fast >= 3 && dx * dx + dy * dy < 4f)
                    {
                        jitter++;
                        string side = "?", cls = "?";
                        try { var team = agTeamP == null ? null : agTeamP.GetValue(a, null); if (team != null) { if (teamSideP == null) teamSideP = team.GetType().GetProperty("Side"); side = Convert.ToString(teamSideP.GetValue(team, null)); } } catch { }
                        try { var f = agFormP == null ? null : agFormP.GetValue(a, null); if (f != null) { if (formClassF == null) formClassF = f.GetType().GetField("FormationIndex"); cls = Convert.ToString(formClassF.GetValue(f)); } else cls = "none"; } catch { }
                        string det = "-", ctl = "?";
                        try { var dt = agDetP == null ? null : agDetP.GetValue(a, null); if (dt != null) det = dt.GetType().Name; } catch { }
                        try { if (agCtlP != null) ctl = Convert.ToString(agCtlP.GetValue(a, null)); } catch { }
                        var k = side + "/" + cls + "/" + ctl + (det != "-" ? "/" + det : ""); int n; by.TryGetValue(k, out n); by[k] = n + 1;
                    }
                }
                foreach (var k in tracks.Keys.Where(x => !seen.Contains(x)).ToList()) tracks.Remove(k);
                jitterNow = Math.Max(jitterNow, jitter); jitterHumans = humans;
                if (stillCount > stillNow) { stillNow = stillCount; stillWhere = string.Join(" ", stillBy.OrderByDescending(x => x.Value).Take(8).Select(x => x.Key + ":" + x.Value).ToArray()); }
                if (jitter > 0) jitterWhere = string.Join(" ", by.OrderByDescending(x => x.Value).Take(8).Select(x => x.Key + ":" + x.Value).ToArray());
            }
            catch { }
        }
        // v30: wake up one stuck troop (only troops this PC's AI runs; others belong to another PC's game)
        //   1st: forget the scripted spot and the target, choose behaviour again
        //   2nd: if it left its formation, join it again (TryAttachToFormation)
        //   3rd: same as 1st (and that's it: 3 tries per troop per battle)
        static int nudged, nudgedReported; static DateTime nudgeReportAt = DateTime.MinValue;
        static MethodInfo nAiM, nDisM, nInvM, nAttM; static PropertyInfo nAiP, nDetP, nCtlP;
        static bool Nudge(object a, int nth)
        {
            try
            {
                var t = a.GetType();
                if (nAiP == null)
                {
                    nAiP = t.GetProperty("IsAIControlled"); nDetP = t.GetProperty("IsDetachedFromFormation");
                    nAiM = t.GetMethod("ForceAiBehaviorSelection", Type.EmptyTypes); nDisM = t.GetMethod("DisableScriptedMovement", Type.EmptyTypes);
                    nInvM = t.GetMethod("InvalidateTargetAgent", Type.EmptyTypes); nAttM = t.GetMethod("TryAttachToFormation", Type.EmptyTypes);
                }
                if (nAiP == null || !(bool)nAiP.GetValue(a, null)) return false;
                if (nCtlP == null) nCtlP = t.GetProperty("Controller");
                if (nCtlP == null || Convert.ToString(nCtlP.GetValue(a, null)) != "AI") return false;   // "None" = run by another PC (BattleProbe)
                if (nth == 1 && nDetP != null && nAttM != null && (bool)nDetP.GetValue(a, null))
                {
                    var result = nAttM.Invoke(a, null);
                    return !(result is bool) || (bool)result;
                }
                if (nDisM == null && nInvM == null && nAiM == null) return false;
                if (nDisM != null) nDisM.Invoke(a, null);
                if (nInvM != null) nInvM.Invoke(a, null);
                if (nAiM != null) nAiM.Invoke(a, null);
                return true;
            }
            catch { return false; }
        }

        static float F(object v, string field)
        {
            if (v == null) return 0;
            var f = v.GetType().GetField(field) ?? v.GetType().GetField(field.ToUpperInvariant());
            if (f != null) return Convert.ToSingle(f.GetValue(v));
            var p = v.GetType().GetProperty(field.ToUpperInvariant());
            return p == null ? 0 : Convert.ToSingle(p.GetValue(v, null));
        }

        static void PostFromThread(string url, string body)
        {
            try
            {
                var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                req.Method = "POST"; req.ServicePoint.Expect100Continue = false; req.KeepAlive = false; req.Timeout = 3000; req.ReadWriteTimeout = 3000; req.ContentType = "application/json";
                var b = Encoding.UTF8.GetBytes(body); req.ContentLength = b.Length;
                using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
                using (var resp = req.GetResponse()) { }
            }
            catch { }
        }

        static DateTime probeNext = DateTime.MinValue;
        static void ClientTick()
        {
            var now = DateTime.UtcNow;
            double lastMs = 0;
            if (frameSw.IsRunning)
            {
                var ms = frameSw.Elapsed.TotalMilliseconds; lastMs = ms;
                frames++; sumMs += ms; if (ms > worstMs) worstMs = ms;
                BattleProbe.Frame(ms, place != null && place.StartsWith("mission", StringComparison.Ordinal));
            }
            frameSw.Reset(); frameSw.Start();
            Interlocked.Exchange(ref beatTicks, System.Diagnostics.Stopwatch.GetTimestamp());
            if (watchdog == null && !serverMode && !string.IsNullOrEmpty(Slots.LastHost)) StartWatchdog();
            if (now >= nextWhere) { nextWhere = now.AddSeconds(1); place = Place(); }
            MovementOrderCheck(place);
            SampleJitter(now);
            if (now >= probeNext) { probeNext = now.AddMilliseconds(250); try { BattleProbe.Sample(now, place != null && place.StartsWith("mission", StringComparison.Ordinal) ? CurrentMission() : null); } catch { } }
            BattleMix.HardAI();
            Tactics.ClientTick();
            try { BattleAi.Tick(); } catch { }
            try { PartyHold.Tick(); } catch { }
            try { PlayerWatch.Tick(now, place, lastMs, !string.IsNullOrEmpty(Slots.LastHost)); } catch { }
            try { CoopClean.Tick(place); } catch { }
            try { RealmCommands.Client.Tick(place); } catch { }   // 13/12: kingdoms channel (views, notices, order results)
            ShowNotices();
            if (now < nextReport) return;
            nextReport = now.AddSeconds(10);
            var host = Slots.LastHost;
            if (campaignT == null) campaignT = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Campaign");
            var inCampaign = campaignT != null && Traverse.Create(campaignT).Property("Current").GetValue() != null;
            if (string.IsNullOrEmpty(host) || !inCampaign) { frames = 0; sumMs = 0; worstMs = 0; return; }   // not in a Coop campaign
            if (string.IsNullOrEmpty(cid)) cid = ControllerId();
            CrashReport.ClientTry(host, cid);   // once per game start: the last crash, if any, goes to the server
            var d = new Dictionary<string, object>();
            d["cid"] = cid;
            d["v"] = Version;
            d["fps"] = frames > 0 && sumMs > 0 ? Math.Round(frames * 1000.0 / sumMs, 1) : 0;
            d["worstMs"] = Math.Round(worstMs);
            d["where"] = place;
            d["agents"] = Agents();
            d["memMb"] = MemMb();
            d["cores"] = Environment.ProcessorCount;
            if (benchMs > 0) d["bench"] = Math.Round(benchMs, 1);
            if (cpuName == null) { cpuName = CpuName(); ramGb = RamGb(); }
            d["cpu"] = cpuName; d["ramGb"] = ramGb;
            MaybeBench(now);
            var inMis = place != null && place.StartsWith("mission", StringComparison.Ordinal);
            var inBat = place != null && (place.StartsWith("mission Battle", StringComparison.Ordinal) || place.StartsWith("mission Deployment", StringComparison.Ordinal));
            BattleProbe.Fill(d, inMis);
            if (inMis && Tactics.SiegeReport != null) { d["siegeAi"] = Tactics.SiegeReport; Tactics.SiegeReport = null; }
            if (inMis && Tactics.ArmyReport != null) { d["armyAi"] = Tactics.ArmyReport; Tactics.ArmyReport = null; }
            if (PartyHold.Report != null) { d["partyHold"] = PartyHold.Report; PartyHold.Report = null; }
            { var sn = SafetyNet.Report; if (sn != null) { d["safetyNet"] = sn.Length > 1800 ? sn.Substring(0, 1800) : sn; SafetyNet.Report = null; } }
            { var sf = SpawnFix.Report; if (sf != null) { d["spawnFix"] = sf.Length > 400 ? sf.Substring(0, 400) : sf; SpawnFix.Report = null; } }
            { var mc = ModuleCheck.Report; if (mc != null) { d["moduleCheck"] = mc.Length > 400 ? mc.Substring(0, 400) : mc; ModuleCheck.Report = null; } }
            { var fh = FairHits.Report; if (fh != null) { d["fairHits"] = fh.Length > 400 ? fh.Substring(0, 400) : fh; FairHits.Report = null; } }
            try { BattleProbe.Bench(now, inMis ? CurrentMission() : null, inBat, host, cid); } catch { }
            lock (stallLock) { d["stalls"] = stalls.Cast<object>().ToList(); stalls.Clear(); }
            var dg = TakeDiag(); if (dg.Count > 0) d["diag"] = dg;
            PlayerWatch.Fill(d);
            if (jitterNow > 0) { d["jitter"] = jitterNow; d["humans"] = jitterHumans; d["jitterWhere"] = jitterWhere; }
            jitterNow = 0;
            if (nudged > nudgedReported) { d["nudged"] = nudged - nudgedReported; nudgedReported = nudged; }
            if (stillNow > 0) { d["still"] = stillNow; d["stillWhere"] = stillWhere; if (stillSamples.Count > 0) d["stillSamples"] = string.Join(" || ", stillSamples.ToArray()); d["humans"] = jitterHumans; }
            stillNow = 0; stillSamples.Clear();
            frames = 0; sumMs = 0; worstMs = 0;
            if (sending) return;
            sending = true;
            var body = Jw.Write(d);
            var url = "http://" + host + ":4201/perf";
            reportUrl = url;
            var th = new Thread(() =>
            {
                try
                {
                    var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                    req.Method = "POST"; req.ServicePoint.Expect100Continue = false; req.KeepAlive = false; req.Timeout = 3000; req.ReadWriteTimeout = 3000; req.ContentType = "application/json";
                    var b = Encoding.UTF8.GetBytes(body); req.ContentLength = b.Length;
                    using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
                    using (var resp = req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) TakeAnswer(sr.ReadToEnd());
                }
                catch { }
                finally { sending = false; }
            });
            th.IsBackground = true; th.Start();
        }

        static void StartWatchdog()
        {
            Interlocked.Exchange(ref beatTicks, System.Diagnostics.Stopwatch.GetTimestamp());
            watchdog = new Thread(() =>
            {
                bool frozen = false; double longest = 0; string at = ""; DateTime lastLog = DateTime.MinValue;
                while (!serverMode)
                {
                    try
                    {
                        Thread.Sleep(500);
                        var last = Interlocked.Read(ref beatTicks);
                        var secs = (System.Diagnostics.Stopwatch.GetTimestamp() - last) / (double)System.Diagnostics.Stopwatch.Frequency;
                        if (secs >= 3)
                        {
                            bool tell = false;
                            if (!frozen) { frozen = true; at = place; Log.W("Perf: the game stopped answering (" + at + ")"); lastLog = DateTime.UtcNow; tell = true; }
                            longest = secs;
                            if ((DateTime.UtcNow - lastLog).TotalSeconds >= 15) { lastLog = DateTime.UtcNow; tell = true; Log.W("Perf: still frozen after " + secs.ToString("0", CultureInfo.InvariantCulture) + " s (" + at + ")"); }
                            var u = reportUrl;
                            if (tell && !string.IsNullOrEmpty(u) && !string.IsNullOrEmpty(cid))
                            {
                                var fb = new Dictionary<string, object>(); fb["cid"] = cid; fb["v"] = Version; fb["frozen"] = Math.Round(secs); fb["where"] = at; fb["memMb"] = MemMb();
                                PostFromThread(u, Jw.Write(fb));   // this thread is not the frozen game thread
                            }
                        }
                        else if (frozen)
                        {
                            frozen = false;
                            var line = longest.ToString("0.0", CultureInfo.InvariantCulture) + " s in " + at + PlayerWatch.StallTag(longest, at);
                            Log.W("Perf: the game answered again after " + line);
                            lock (stallLock) { if (stalls.Count < 20) stalls.Add(line); }
                            longest = 0;
                        }
                    }
                    catch { }
                }
            });
            watchdog.IsBackground = true; watchdog.Name = "AurelionWatchdog";
            watchdog.Start();
        }

        static object CurrentMission()
        {
            if (missionT == null) missionT = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Mission");
            return missionT == null ? null : Traverse.Create(missionT).Property("Current").GetValue();
        }

        static string Place()
        {
            try
            {
                var m = CurrentMission();
                if (m != null)
                {
                    var name = Convert.ToString(G(m, "SceneName"));
                    return "mission " + Convert.ToString(G(m, "Mode")) + (name.Length > 0 ? " " + name : "");
                }
                if (gsmT == null) gsmT = AccessTools.TypeByName("TaleWorlds.Core.GameStateManager");
                var gsm = gsmT == null ? null : Traverse.Create(gsmT).Property("Current").GetValue();
                var st = G(gsm, "ActiveState");
                return st == null ? "menu" : st.GetType().Name;
            }
            catch { return "?"; }
        }

        static int Agents()
        {
            try { var a = G(CurrentMission(), "Agents") as ICollection; return a == null ? 0 : a.Count; }
            catch { return 0; }
        }
        // ---- device strength (client): a short CPU test, the CPU name and the total RAM
        //  Battle AI is CPU work and the host PC runs it, so the host is chosen mostly by this test, not by FPS
        //  (FPS depends on each player's graphics settings). The test runs on its own thread, on the campaign map,
        //  up to 5 times; the best (lowest) time counts.
        static volatile bool benchBusy; static double benchMs = -1; static int benchRuns; static DateTime nextBench = DateTime.MinValue;
        static string cpuName; static double ramGb;
        static void MaybeBench(DateTime now)
        {
            if (benchBusy || benchRuns >= 5 || now < nextBench || place == null || !place.StartsWith("MapState", StringComparison.Ordinal)) return;
            nextBench = now.AddSeconds(benchRuns == 0 ? 20 : 120);
            benchBusy = true; benchRuns++;
            var th = new Thread(() =>
            {
                try { var ms = Bench(); if (ms > 0 && (benchMs < 0 || ms < benchMs)) benchMs = ms; }
                catch { }
                finally { benchBusy = false; }
            });
            th.IsBackground = true; th.Priority = ThreadPriority.Normal; th.Start();
        }
        static double Bench()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var arr = new int[4096]; uint h = 2166136261; double x = 0;
            for (int r = 0; r < 200; r++)
            {
                for (int i = 0; i < arr.Length; i++) { h = (h ^ (uint)(i + r)) * 16777619; arr[i] = (int)(h >> 8); x += Math.Sqrt(i + r) * 0.5; }
                Array.Sort(arr);
            }
            sw.Stop();
            if (x < 0) Log.W("bench");   // keeps the math from being optimised away
            return sw.Elapsed.TotalMilliseconds;
        }
        static string CpuName()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    var v = k == null ? null : k.GetValue("ProcessorNameString") as string;
                    return v == null ? "" : v.Trim();
                }
            }
            catch { return ""; }
        }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        class MemStatus { public uint Length = 64; public uint Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] MemStatus m);
        static double RamGb()
        {
            try { var m = new MemStatus(); return GlobalMemoryStatusEx(m) ? Math.Round(m.TotalPhys / 1073741824.0, 1) : 0; }
            catch { return 0; }
        }

        static long MemMb() { try { return System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024); } catch { return 0; } }

        // v15: KingdomRules (mercenary requests) needs this PC's Coop controller id, and can add a line to the next report
        public static string MyControllerId() { try { if (string.IsNullOrEmpty(cid)) cid = ControllerId(); } catch { } return cid ?? ""; }
        public static void AddDiag(string key, string sample)
        {
            try
            {
                if (serverMode || string.IsNullOrEmpty(key)) return;
                if (key.Length > 140) key = key.Substring(0, 140);
                lock (diagLock) { int n; diag.TryGetValue(key, out n); if (n == 0 && diag.Count >= 60) return; diag[key] = n + 1; if (n == 0 && sample != null) diagSample[key] = sample.Length > 160 ? sample.Substring(0, 160) : sample; }
            }
            catch { }
        }
        static string ControllerId()
        {
            try
            {
                var p = AdminHost.Resolve("GameInterface.Services.Entity.IControllerIdProvider");
                return p == null ? "" : Convert.ToString(G(p, "ControllerId"));
            }
            catch { return ""; }
        }

        // ============================================================== 2. device score (server)
        class Dev { public string Cid = "", Name = ""; public DateTime At; public double Fps = -1, BattleFps = -1, Worst; public int Stalls; public DateTime StallAt = DateTime.MinValue; public string Where = ""; public int Agents; public long Mem; public int Cores;
            public double Bench = -1, RamGb; public string Cpu = "";
            public readonly List<KeyValuePair<DateTime, double>> Frozen = new List<KeyValuePair<DateTime, double>>(); }   // finished freezes: time, seconds (loading screens weigh less)
        static readonly Dictionary<string, Dev> devs = new Dictionary<string, Dev>();
        static readonly object devLock = new object();
        static volatile bool balanceOff, rankOff;
        static DateTime nextSwitch = DateTime.MinValue, nextWrite = DateTime.MinValue, rejectQuiet = DateTime.MinValue;

        static void ServerTick()
        {
            var now = DateTime.UtcNow;
            if (now >= nextSwitch)
            {
                nextSwitch = now.AddSeconds(3);
                balanceOff = File.Exists(Path.Combine(Dir, "battle-balance-off.txt"));
                rankOff = File.Exists(Path.Combine(Dir, "battle-hostrank-off.txt"));
            }
            if (now >= nextWrite) { nextWrite = now.AddSeconds(30); WriteDevices(); BalanceCfg.Load(Dir); }
            LogKeep(now);
            try { HeroAges.Tick(); } catch (Exception e) { if (DateTime.UtcNow >= tickErrQuiet) { tickErrQuiet = DateTime.UtcNow.AddMinutes(5); Log.W("Ages tick: " + (e.InnerException ?? e).Message); } }
            try { HeroGuard.Tick(Dir); } catch { }
            try { Life.Tick(); } catch (Exception e) { if (DateTime.UtcNow >= tickErrQuiet) { tickErrQuiet = DateTime.UtcNow.AddMinutes(5); Log.W("Life tick: " + (e.InnerException ?? e).Message); } }
            try { Realm.Tick(); } catch (Exception e) { Log.W("Realm tick: " + (e.InnerException ?? e).Message); }
            try { KingdomRules.Tick(Dir); } catch (Exception e) { if (DateTime.UtcNow >= tickErrQuiet) { tickErrQuiet = DateTime.UtcNow.AddMinutes(5); Log.W("KingdomRules tick: " + (e.InnerException ?? e).Message); } }
            try { WorldLimits.Tick(Dir); } catch (Exception e) { if (DateTime.UtcNow >= tickErrQuiet) { tickErrQuiet = DateTime.UtcNow.AddMinutes(5); Log.W("WorldLimits tick: " + (e.InnerException ?? e).Message); } }
            try { OmCheck.Tick(); } catch { }
            try { NetInterest.Tick(); } catch { }
            try { BattleMix.Tick(Dir); } catch (Exception e) { if (DateTime.UtcNow >= tickErrQuiet) { tickErrQuiet = DateTime.UtcNow.AddMinutes(5); Log.W("BattleMix tick: " + (e.InnerException ?? e).Message); } }
            try { NetSlim.ServerTick(Dir); } catch (Exception e) { if (DateTime.UtcNow >= tickErrQuiet) { tickErrQuiet = DateTime.UtcNow.AddMinutes(5); Log.W("NetSlim tick: " + (e.InnerException ?? e).Message); } }
        }

        // v16 (05/12): aurelion.log was deleted at a server start once it passed 1 MB, so the history of a campaign was
        // lost (the 05/12 audit only had the log from 03:03). Now, before it gets there, it is moved to
        // aurelion-<time>.log next to it; the last 20 are kept.
        static DateTime logKeepNext = DateTime.MinValue;
        static void LogKeep(DateTime now)
        {
            if (now < logKeepNext) return;
            logKeepNext = now.AddMinutes(5);
            try
            {
                var dir = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "..", "..", "aurelion"));
                var f = Path.Combine(dir, "aurelion.log");
                if (!File.Exists(f) || new FileInfo(f).Length < 800 * 1024) return;
                File.Move(f, Path.Combine(dir, "aurelion-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".log"));
                var old = new DirectoryInfo(dir).GetFiles("aurelion-*.log").OrderByDescending(x => x.LastWriteTimeUtc).Skip(20).ToList();
                foreach (var o in old) { try { o.Delete(); } catch { } }
                Log.W("aurelion.log: the previous part was kept as aurelion-<time>.log");
            }
            catch { }
        }

        // POST /perf from a player's game (runs on a gateway thread)
        public static object GatewayBench(string body, string ip)
        {
            try { return BattleProbe.Receive(body, ip, Dir); }
            catch (Exception e) { Log.W("Battle benchmark: " + e.Message); var r = new Dictionary<string, object>(); r["ok"] = false; return r; }
        }

        public static object GatewayCrash(string body, string ip)
        {
            try { return CrashReport.Receive(body, ip, Dir); }
            catch (Exception e) { Log.W("Crash report: " + e.Message); var r = new Dictionary<string, object>(); r["ok"] = false; return r; }
        }

        public static object GatewayPerf(string body, string ip)
        {
            var r = new Dictionary<string, object>();
            var b = Mj.Parse(body ?? "") as Dictionary<string, object>;
            if (b == null) { r["ok"] = false; return r; }
            var id = Mj.S(b, "cid", "").Trim();
            if (id.Length == 0 || id.Length > 40) { r["ok"] = false; return r; }
            // only the machine the player is connected from may report for him
            var known = AdminHost.OnlineIp(id);
            if (known.Length == 0 || known != ip)
            {
                if (DateTime.UtcNow >= rejectQuiet) { rejectQuiet = DateTime.UtcNow.AddMinutes(2); Log.W("Perf: report for " + id + " from " + ip + " ignored (player online from " + (known.Length > 0 ? known : "nowhere") + ")"); }
                r["ok"] = false; r["note"] = "not online from this address"; return r;
            }
            var wh = Mj.S(b, "where", "");
            if (wh.Length > 80) wh = wh.Substring(0, 80);
            try { CrashRescue.Where(id, wh); } catch { }   // v25: CrashRescue.cs
            try { Maintenance.Report(id, b, wh); } catch { }   // v30: AFK, auto-free, stuck screens (Maintenance.cs)
            var who = AdminHost.NameOf(id);
            var frozenS = Mj.N(b, "frozen", -1);
            if (frozenS > 0)
            {
                Log.W("Perf[" + who + "]: GAME FROZEN for " + frozenS.ToString("0", CultureInfo.InvariantCulture) + " s so far in " + wh + " (memory " + Mj.N(b, "memMb", 0).ToString("0", CultureInfo.InvariantCulture) + " MB)");
                lock (devLock) { Dev fd; if (devs.TryGetValue(id, out fd)) fd.StallAt = DateTime.UtcNow; }
                r["ok"] = true; return r;
            }
            object dgo;
            if (b.TryGetValue("diag", out dgo) && dgo is IEnumerable && !(dgo is string))
            {
                var lines = new List<string>();
                var nowD = DateTime.UtcNow;
                foreach (var dx in (IEnumerable)dgo)
                {
                    var sx = Convert.ToString(dx, CultureInfo.InvariantCulture); if (sx.Length > 720) sx = sx.Substring(0, 720);
                    // v15: the same line from the same player is written at most once per 10 min (100 players, every 10 s)
                    var dsp = sx.IndexOf("x ", StringComparison.Ordinal); var kk = id + "|" + (dsp > 0 && dsp < 8 ? sx.Substring(dsp + 2) : sx);
                    var dbr = kk.IndexOf("  {", StringComparison.Ordinal); if (dbr > 0) kk = kk.Substring(0, dbr);
                    lock (diagSeen)
                    {
                        DateTime dlast;
                        if (diagSeen.TryGetValue(kk, out dlast) && (nowD - dlast).TotalMinutes < 10 && !kk.Contains("|MERC")) continue;
                        diagSeen[kk] = nowD;
                        if (diagSeen.Count > 5000) diagSeen.Clear();
                    }
                    lines.Add(sx); if (lines.Count >= 15) break;
                }
                if (lines.Count > 0) Log.W("Battle diag[" + who + "] " + wh + ":\n   " + string.Join("\n   ", lines.ToArray()));
            }
            var jit = Mj.N(b, "jitter", 0);
            if (jit >= 3)
                Log.W("Battle jitter[" + who + "] " + wh + ": " + jit.ToString("0", CultureInfo.InvariantCulture) + " of " + Mj.N(b, "humans", 0).ToString("0", CultureInfo.InvariantCulture)
                    + " troops moving without getting anywhere (side/formation: " + Mj.S(b, "jitterWhere", "") + ")");
            var still = Mj.N(b, "still", 0);
            if (still >= 1)
                Log.W("Battle still[" + who + "] " + wh + ": " + still.ToString("0", CultureInfo.InvariantCulture) + " of " + Mj.N(b, "humans", 0).ToString("0", CultureInfo.InvariantCulture)
                    + " troops standing still for 15 s+ while they should move (side/formation/controller: " + Mj.S(b, "stillWhere", "") + ")"
                    + (Mj.S(b, "stillSamples", "").Length > 0 ? "\n   " + Mj.S(b, "stillSamples", "").Replace(" || ", "\n   ") : ""));
            var nudgedN = Mj.N(b, "nudged", 0);
            if (nudgedN >= 1) Log.W("Battle guard[" + who + "] " + wh + ": " + nudgedN.ToString("0", CultureInfo.InvariantCulture) + " stuck troop(s) woken up (behaviour chosen again / back to their formation)");
            var armyAi = Mj.S(b, "armyAi", "");
            if (armyAi.Length > 0) Log.W("Battle AI[" + who + "] " + wh + ": " + (armyAi.Length > 500 ? armyAi.Substring(0, 500) : armyAi));
            var safety = Mj.S(b, "safetyNet", "");
            if (safety.Length > 0) Log.W("SafetyNet[" + who + "]: " + (safety.Length > 1800 ? safety.Substring(0, 1800) : safety));
            var fairHits = Mj.S(b, "fairHits", "");
            if (fairHits.Length > 0) Log.W("FairHits[" + who + "] " + wh + ": " + (fairHits.Length > 400 ? fairHits.Substring(0, 400) : fairHits));
            var moduleCheck = Mj.S(b, "moduleCheck", "");
            if (moduleCheck.Length > 0) Log.W("ModuleCheck[" + who + "]: " + (moduleCheck.Length > 400 ? moduleCheck.Substring(0, 400) : moduleCheck));
            var spawnFix = Mj.S(b, "spawnFix", "");
            if (spawnFix.Length > 0) Log.W("SpawnFix[" + who + "] " + wh + ": " + (spawnFix.Length > 400 ? spawnFix.Substring(0, 400) : spawnFix));
            var partyHold = Mj.S(b, "partyHold", "");
            if (partyHold.Length > 0) Log.W("Party screen[" + who + "]: " + (partyHold.Length > 300 ? partyHold.Substring(0, 300) : partyHold));
            var siegeAi = Mj.S(b, "siegeAi", "");
            if (siegeAi.Length > 0) Log.W("Battle siege AI[" + who + "] " + wh + ": " + (siegeAi.Length > 600 ? siegeAi.Substring(0, 600) : siegeAi));
            var hitchN = Mj.N(b, "hitches", -1);
            if (hitchN >= 0)
            {
                var so2 = Mj.N(b, "snapsOwn", 0); var sr2 = Mj.N(b, "snapsRemote", 0);
                if (so2 + sr2 > 0 || hitchN > 0)
                    Log.W("Battle sync[" + who + "] " + wh + ": " + (so2 + sr2).ToString("0", CultureInfo.InvariantCulture) + " troop jump(s) in 10 s (" + sr2.ToString("0", CultureInfo.InvariantCulture)
                        + " of troops run by other PCs, " + so2.ToString("0", CultureInfo.InvariantCulture) + " own; longest " + Mj.N(b, "snapMax", 0).ToString("0.0", CultureInfo.InvariantCulture) + " m"
                        + (Mj.S(b, "snapWhere", "").Length > 0 ? "; " + Mj.S(b, "snapWhere", "") : "") + "), " + hitchN.ToString("0", CultureInfo.InvariantCulture) + " frame(s) over 100 ms, worst "
                        + Mj.N(b, "worstMission", 0).ToString("0", CultureInfo.InvariantCulture) + " ms");
            }
            var fps = Mj.N(b, "fps", -1);
            var inBattle = wh.StartsWith("mission Battle", StringComparison.Ordinal) || wh.StartsWith("mission Deployment", StringComparison.Ordinal);
            var name = AdminHost.NameOf(id);
            int stallCount = 0;
            var frozenHere = new List<KeyValuePair<DateTime, double>>();
            object so;
            if (b.TryGetValue("stalls", out so) && so is IEnumerable && !(so is string))
                foreach (var s in (IEnumerable)so)
                {
                    stallCount++;
                    var line = Convert.ToString(s, CultureInfo.InvariantCulture);
                    if (stallCount <= 5) Log.W("Perf[" + name + "]: froze " + line);
                    double secs; var sp = line.IndexOf(' ');
                    if (sp > 0 && double.TryParse(line.Substring(0, sp), NumberStyles.Float, CultureInfo.InvariantCulture, out secs) && secs > 0)
                    {
                        var loading = line.IndexOf("InitialState", StringComparison.Ordinal) >= 0 || line.IndexOf("LoadingState", StringComparison.Ordinal) >= 0
                            || line.IndexOf("StartUp", StringComparison.Ordinal) >= 0;
                        // v30: the freeze on the map right after a battle grows with the session on every PC (12/12 audit);
                        // it says nothing about how well this PC runs a battle, so it does not lower its host score
                        var afterBattle = line.IndexOf("(after battle)", StringComparison.Ordinal) >= 0;
                        if (!afterBattle) frozenHere.Add(new KeyValuePair<DateTime, double>(DateTime.UtcNow, loading ? secs * BalanceCfg.LoadingFreezeWeight : secs));
                    }
                }
            lock (devLock)
            {
                Dev d;
                if (!devs.TryGetValue(id, out d)) { d = new Dev(); d.Cid = id; devs[id] = d; }
                d.Name = name; d.At = DateTime.UtcNow; d.Where = wh;
                d.Frozen.AddRange(frozenHere);
                var bm = Mj.N(b, "bench", -1); if (bm > 0) d.Bench = bm;
                var cpu = Mj.S(b, "cpu", ""); if (cpu.Length > 0) d.Cpu = cpu.Length > 60 ? cpu.Substring(0, 60) : cpu;
                var rg = Mj.N(b, "ramGb", 0); if (rg > 0) d.RamGb = rg;
                d.Worst = Mj.N(b, "worstMs", 0); d.Agents = (int)Mj.N(b, "agents", 0); d.Mem = (long)Mj.N(b, "memMb", 0); d.Cores = (int)Mj.N(b, "cores", 0);
                if (fps > 0 && fps < 1000)
                {
                    d.Fps = d.Fps < 0 ? fps : d.Fps * 0.7 + fps * 0.3;
                    if (inBattle) d.BattleFps = d.BattleFps < 0 ? fps : d.BattleFps * 0.6 + fps * 0.4;
                }
                if (stallCount > 0) { d.Stalls += stallCount; d.StallAt = DateTime.UtcNow; }
            }
            try { var ns = NoticesFor(id); if (ns != null) r["notices"] = ns; } catch { }
            r["ok"] = true;
            return r;
        }

        // ---- v16: admin announcements that reach players INSIDE a battle too. The chat path (AdminHost.BannerAll) is
        // the fast one on the map; every player's game also asks the server every 10 s (this report) and gets the
        // announcements of the last 3 minutes it has not had yet. The game shows each one once (same id).
        sealed class NoticeItem { public long Id; public string Text, By; public DateTime At; public bool MissionOnly; }
        static readonly List<NoticeItem> notices = new List<NoticeItem>();
        static readonly Dictionary<string, long> noticeSeen = new Dictionary<string, long>(StringComparer.Ordinal);
        static long noticeId = DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond * 100;
        public static long Notice(string text, string by) { return Notice(text, by, false); }
        // missionOnly: the text already went to the chat (seen on the map), so the game shows it only inside a mission
        public static long Notice(string text, string by, bool missionOnly)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            lock (notices)
            {
                var n = new NoticeItem { Id = ++noticeId, Text = text.Trim(), By = by ?? "", At = DateTime.UtcNow, MissionOnly = missionOnly };
                notices.Add(n);
                notices.RemoveAll(x => (n.At - x.At).TotalMinutes > 3);
                return n.Id;
            }
        }
        static List<object> NoticesFor(string cid)
        {
            lock (notices)
            {
                if (notices.Count == 0) return null;
                long last; noticeSeen.TryGetValue(cid, out last);
                var now = DateTime.UtcNow;
                var l = new List<object>();
                foreach (var n in notices)
                {
                    if (n.Id <= last || (now - n.At).TotalMinutes > 3) continue;
                    var d = new Dictionary<string, object>(); d["id"] = n.Id; d["text"] = n.Text; d["by"] = n.By; if (n.MissionOnly) d["mission"] = true; l.Add(d);
                    if (n.Id > last) last = n.Id;
                }
                noticeSeen[cid] = last;
                return l.Count > 0 ? l : null;
            }
        }
        // client: what the report answer brought (filled on the report thread, shown on the game thread)
        static readonly Queue<Dictionary<string, object>> noticeIn = new Queue<Dictionary<string, object>>();
        static void TakeAnswer(string text)
        {
            var d = Mj.Parse(text ?? "") as Dictionary<string, object>;
            object o;
            if (d == null || !d.TryGetValue("notices", out o) || !(o is IEnumerable) || o is string) return;
            lock (noticeIn) foreach (var x in (IEnumerable)o) { var nd = x as Dictionary<string, object>; if (nd != null && noticeIn.Count < 20) noticeIn.Enqueue(nd); }
        }
        static void ShowNotices()
        {
            if (noticeIn.Count == 0) return;
            List<Dictionary<string, object>> l;
            lock (noticeIn) { l = noticeIn.ToList(); noticeIn.Clear(); }
            var inMission = place != null && place.StartsWith("mission", StringComparison.Ordinal);
            foreach (var nd in l)
            {
                if (Mj.B(nd, "mission", false) && !inMission) continue;   // already in the chat on the map
                try { AdminClient.ShowBanner(Mj.S(nd, "text", ""), Mj.S(nd, "by", ""), (long)Mj.N(nd, "id", 0)); } catch { }
            }
        }


        // the device score (v2, 03/12); -1 = unknown (no report in the last 90 s)
        //   cpu  = 60 x benchRefMs / the PC's CPU test time (60 = a PC that does the test in benchRefMs)
        //   fps  = battle FPS (weight battleWeight) and map FPS
        //   base = cpuWeight x cpu + (1 - cpuWeight) x fps        (fps alone until the CPU test has a result)
        //   x cores: 0.85 + cores / 64, between 0.9 and 1.2
        //   / (1 + seconds frozen in the last freezeMinutes / freezeHalfSeconds)   (loading-screen freezes weigh loadingFreezeWeight)
        //   an "override" in battle-balance.json (by name or Steam id) replaces all of it
        public static double Score(string id) { string why; return Score(id, out why); }
        public static double Score(string id, out string why)
        {
            why = "";
            if (string.IsNullOrEmpty(id)) return -1;
            lock (devLock)
            {
                Dev d;
                double ov;
                if (devs.TryGetValue(id, out d) && BalanceCfg.TryOverride(id, d.Name, out ov)) { why = "set by hand"; return ov; }
                if (d == null || (DateTime.UtcNow - d.At).TotalSeconds > 90 || d.Fps < 0) return -1;
                var w = BalanceCfg.BattleWeight;
                var fps = d.BattleFps > 0 ? d.BattleFps * w + d.Fps * (1 - w) : d.Fps;
                var cpu = d.Bench > 0 ? Clamp2(60.0 * BalanceCfg.BenchRefMs / d.Bench, 5, 200) : -1;
                var s = cpu > 0 ? BalanceCfg.CpuWeight * cpu + (1 - BalanceCfg.CpuWeight) * fps : fps;
                var cores = Clamp2(0.85 + d.Cores / 64.0, 0.9, 1.2);
                s *= cores;
                var cut = DateTime.UtcNow.AddMinutes(-BalanceCfg.FreezeMinutes);
                d.Frozen.RemoveAll(x => x.Key < cut);
                double fz = 0; foreach (var x in d.Frozen) fz += x.Value;
                var ff = 1.0 / (1.0 + fz / BalanceCfg.FreezeHalfSeconds);
                s *= ff;
                why = "cpu " + (cpu > 0 ? cpu.ToString("0", CultureInfo.InvariantCulture) + " (test " + d.Bench.ToString("0", CultureInfo.InvariantCulture) + " ms)" : "not tested yet")
                    + ", fps " + fps.ToString("0", CultureInfo.InvariantCulture) + ", cores " + d.Cores + " (x" + cores.ToString("0.00", CultureInfo.InvariantCulture) + ")"
                    + ", frozen " + fz.ToString("0", CultureInfo.InvariantCulture) + " s in " + BalanceCfg.FreezeMinutes.ToString("0", CultureInfo.InvariantCulture) + " min (x" + ff.ToString("0.00", CultureInfo.InvariantCulture) + ")"
                    + (d.RamGb > 0 ? ", RAM " + d.RamGb.ToString("0", CultureInfo.InvariantCulture) + " GB" : "") + (d.Cpu.Length > 0 ? ", " + d.Cpu : "");
                return Math.Max(1, s);
            }
        }
        static double Clamp2(double v, double lo, double hi) { return Math.Max(lo, Math.Min(hi, v)); }

        static void WriteDevices()
        {
            try
            {
                var list = new List<object>();
                lock (devLock)
                    foreach (var d in devs.Values.OrderByDescending(dv => dv.At))
                    {
                        var x = new Dictionary<string, object>();
                        x["cid"] = d.Cid; x["name"] = d.Name; x["last"] = d.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                        x["fps"] = Math.Round(d.Fps, 1); x["battleFps"] = Math.Round(d.BattleFps, 1); x["worstMs"] = d.Worst; x["stalls"] = d.Stalls;
                        x["where"] = d.Where; x["agents"] = d.Agents; x["memMb"] = d.Mem; x["cores"] = d.Cores; x["bench"] = Math.Round(d.Bench, 1); x["cpu"] = d.Cpu; x["ramGb"] = d.RamGb;
                        list.Add(x);
                    }
                foreach (Dictionary<string, object> x in list) { string why; x["score"] = Math.Round(Score((string)x["cid"], out why), 1); x["why"] = why; }
                if (list.Count == 0) return;
                var o = new Dictionary<string, object>(); o["updated"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); o["players"] = list;
                Directory.CreateDirectory(Dir);
                File.WriteAllText(Path.Combine(Dir, "devices.json"), Jw.Write(o), Encoding.UTF8);
            }
            catch { }
        }

        // 2a. host rank: an unlisted player (Coop gives int.MaxValue) gets 1000 + the number of reporting players with a better score
        public static void RankPostfix(string controllerId, ref int __result)
        {
            try
            {
                if (rankOff || __result != int.MaxValue) return;
                var mine = Score(controllerId);
                if (mine < 0) return;
                List<string> ids; lock (devLock) ids = devs.Keys.ToList();
                int better = 0;
                foreach (var other in ids) if (other != controllerId && Score(other) > mine) better++;
                __result = 1000 + better;
                DateTime q;
                lock (rankLogLock)
                {
                    if (rankLogAt.TryGetValue(controllerId, out q) && DateTime.UtcNow < q) return;
                    rankLogAt[controllerId] = DateTime.UtcNow.AddSeconds(60);
                }
                string why; Score(controllerId, out why);
                Log.W("Battle host rank: " + AdminHost.NameOf(controllerId) + " score " + mine.ToString("0", CultureInfo.InvariantCulture) + " -> place " + (better + 1) + " of " + ids.Count + " reporting PCs  [" + why + "]");
            }
            catch { }
        }
        static readonly object rankLogLock = new object();
        static readonly Dictionary<string, DateTime> rankLogAt = new Dictionary<string, DateTime>();

        // 2b. AI parties to the players on their side.
        //  Game objects are reached by reflection (like the rest of our code), so a game-version difference
        //  can never stop Coop's own method: every failure ends in the catch below and Coop's answer stays.
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, Dictionary<string, string>> shares = new System.Runtime.CompilerServices.ConditionalWeakTable<object, Dictionary<string, string>>();
        static DateTime shareErrQuiet = DateTime.MinValue;

        public static void ArmyLeaderPostfix(object __instance, object party, object absentControllers, object presentControllers, ref string controllerId, ref bool __result)
        {
            try
            {
                if (__result || balanceOff || party == null || __instance == null) return;
                var pb = G(party, "Party");
                var mp = G(pb, "MobileParty");
                var me = G(pb, "MapEvent");
                if (mp == null || me == null) return;
                var objMgr = Traverse.Create(__instance).Field("objectManager").GetValue();
                var plMgr = Traverse.Create(__instance).Field("playerManager").GetValue();
                if (objMgr == null || plMgr == null) return;
                var players = G(plMgr, "Players") as IEnumerable;
                if (players == null) return;
                var absent = new HashSet<string>(Strings(absentControllers));
                var present = new HashSet<string>(Strings(presentControllers));
                var byParty = new Dictionary<string, string>();          // Coop party id -> controller id
                foreach (var p in players)
                {
                    var pid = Convert.ToString(G(p, "MobilePartyId")); var c = Convert.ToString(G(p, "ControllerId"));
                    if (!string.IsNullOrEmpty(pid) && !string.IsNullOrEmpty(c)) byParty[pid] = c;
                }
                var myId = CoopId(objMgr, mp);
                if (myId == null || byParty.ContainsKey(myId)) return;      // unknown, or a player's own party: Coop's rule

                var attacker = Convert.ToString(G(pb, "Side")) == "Attacker";
                var side = G(me, attacker ? "AttackerSide" : "DefenderSide");
                var parties = G(side, "Parties") as IEnumerable;
                if (parties == null) return;
                var troops = new Dictionary<string, int>();                // Coop party id -> healthy troops (this side)
                var load = new Dictionary<string, double>();               // candidate controller -> troops it runs
                foreach (var x in parties)
                {
                    var xp = G(x, "Party"); var xm = G(xp, "MobileParty");
                    if (xm == null) continue;
                    var xid = CoopId(objMgr, xm); if (xid == null) continue;
                    var n = Convert.ToInt32(G(xp, "NumberOfHealthyMembers") ?? 0);
                    troops[xid] = n;
                    string c;
                    if (!byParty.TryGetValue(xid, out c)) continue;
                    if (absent.Contains(c)) continue;
                    if (present.Count > 0 && !present.Contains(c)) continue;
                    double l; load.TryGetValue(c, out l); load[c] = l + n;
                }
                if (load.Count == 0) return;                                  // no player on this side: the host keeps it
                int mine; troops.TryGetValue(myId, out mine);

                lock (shares)
                {
                    var map = shares.GetValue(me, k => new Dictionary<string, string>());
                    string had;
                    if (map.TryGetValue(myId, out had) && load.ContainsKey(had)) { controllerId = had; __result = true; return; }
                    // the AI troops already handed out count as load too
                    foreach (var kv in map)
                    {
                        int t;
                        if (kv.Key != myId && load.ContainsKey(kv.Value) && troops.TryGetValue(kv.Key, out t)) load[kv.Value] += t;
                    }
                    // cost = troops the PC would run / its score; a weak PC (score under WeakScore) counts its troops
                    // WeakFactor times, so it only gets AI troops when the stronger PCs already carry much more
                    string best = null; double bestCost = double.MaxValue;
                    var why = new StringBuilder();
                    foreach (var kv in load)
                    {
                        var s = Score(kv.Key); if (s <= 0) s = BalanceCfg.UnknownScore;
                        var cost = (kv.Value + mine) / s;
                        if (s < BalanceCfg.WeakScore) cost *= BalanceCfg.WeakFactor;
                        if (why.Length > 0) why.Append(", ");
                        why.Append(AdminHost.NameOf(kv.Key)).Append(" ").Append(kv.Value.ToString("0", CultureInfo.InvariantCulture)).Append(" troops/score ").Append(s.ToString("0", CultureInfo.InvariantCulture));
                        if (best == null || cost < bestCost - 1e-9 || (Math.Abs(cost - bestCost) <= 1e-9 && string.CompareOrdinal(kv.Key, best) < 0)) { bestCost = cost; best = kv.Key; }
                    }
                    if (best == null) return;
                    map[myId] = best;
                    controllerId = best; __result = true;
                    Log.W("Battle: AI party " + Convert.ToString(G(mp, "Name")) + " (" + mine + ") runs on " + AdminHost.NameOf(best) + "'s PC  [" + why + "]");
                }
            }
            catch (Exception e)
            {
                if (DateTime.UtcNow >= shareErrQuiet) { shareErrQuiet = DateTime.UtcNow.AddMinutes(5); Log.W("Battle share: " + (e.InnerException ?? e).Message); }
            }
        }

        static IEnumerable<string> Strings(object o)
        {
            var e = o as IEnumerable;
            if (e == null || o is string) yield break;
            foreach (var x in e) if (x != null) yield return Convert.ToString(x);
        }

        // property or field by name; null when missing
        static object G(object o, string name)
        {
            if (o == null) return null;
            try
            {
                var t = Traverse.Create(o);
                var p = t.Property(name);
                if (p.PropertyExists()) return p.GetValue();
                var f = t.Field(name);
                return f.FieldExists() ? f.GetValue() : null;
            }
            catch { return null; }
        }

        static MethodInfo tryGetId;
        static string CoopId(object objMgr, object obj)
        {
            try
            {
                if (tryGetId == null)
                {
                    var it = AccessTools.TypeByName("GameInterface.Services.ObjectManager.IObjectManager");
                    tryGetId = it == null ? null : it.GetMethods().FirstOrDefault(m => m.Name == "TryGetId" && !m.IsGenericMethodDefinition && m.GetParameters().Length == 2);
                    if (tryGetId == null) return null;
                }
                var args = new object[] { obj, null };
                var ok = tryGetId.Invoke(objMgr, args);
                return ok is bool && (bool)ok ? args[1] as string : null;
            }
            catch { return null; }
        }

        // ============================================================== 6. siege ladders (players' games)
        //  Coop's battle host simulates every siege machine and hands one to another PC only when that PC's troops
        //  crew it ("proximity crew grant"): towers, rams and ranged weapons. Ladders were left out, so on every
        //  other PC the ladders stay disabled for the AI and those troops wait at the wall. Here the host's check
        //  also counts ladders: the PC with the most troops of the ladder's side within 40 m gets it after three
        //  checks in a row (0.75 s), the same rule Coop uses for towers.
        static MethodInfo crewGrantable;
        static Type ladderT;
        static int crewCalls;
        public static IEnumerable<CodeInstruction> CrewGrantTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var mine = typeof(Battle).GetMethod("CrewGrantable", BindingFlags.Static | BindingFlags.Public);
            crewCalls = 0;
            foreach (var ci in instructions)
            {
                if ((ci.opcode == System.Reflection.Emit.OpCodes.Call || ci.opcode == System.Reflection.Emit.OpCodes.Callvirt) && ci.operand is MethodInfo && ((MethodInfo)ci.operand).Name == crewGrantable.Name && ((MethodInfo)ci.operand).DeclaringType == crewGrantable.DeclaringType)
                {
                    crewCalls++;
                    ci.opcode = System.Reflection.Emit.OpCodes.Call; ci.operand = mine;
                }
                yield return ci;
            }
        }
        public static bool CrewGrantable(object machine)
        {
            bool coop = false;
            try { coop = (bool)crewGrantable.Invoke(null, new[] { machine }); } catch { }
            if (coop || machine == null) return coop;
            try { return ladderT != null && ladderT.IsInstanceOfType(machine); } catch { return false; }
        }

        // ============================================================== 7. hits forwarded (players' games)
        //  Coop sends a hit to every PC; only the PC that runs the victim applies it. A hit that was accepted here
        //  and waited (an arrow in flight) is dropped by Coop when the victim moved to another PC meanwhile
        //  ("authority-changed-after-accept"): the other PC had skipped it, so it was lost. It now goes to the PC
        //  that runs the victim, once.
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> forwarded = new System.Runtime.CompilerServices.ConditionalWeakTable<object, object>();
        // reflection handles, taken once from the declared (interface) types, so explicit interface members work too
        static bool hitReady, hitBroken;
        static FieldInfo cmcF, networkF, sessionF;
        static PropertyInfo registryP, ownIdP, victimP, authorityP;
        static MethodInfo tryGetAgentInfo, sendTo;
        static int hitsForwarded; static DateTime hitLog = DateTime.MinValue;

        static bool HitReady(Type router, Type damageT)
        {
            if (hitReady || hitBroken) return hitReady;
            try
            {
                cmcF = AccessTools.Field(router, "coopMissionComponent"); networkF = AccessTools.Field(router, "network"); sessionF = AccessTools.Field(router, "session");
                registryP = cmcF == null ? null : AccessTools.Property(cmcF.FieldType, "AgentRegistry");
                ownIdP = sessionF == null ? null : AccessTools.Property(sessionF.FieldType, "OwnControllerId");
                victimP = AccessTools.Property(damageT, "VictimAgentId");
                tryGetAgentInfo = null;   // the (Guid, out CoopAgentInfo) overload
                if (registryP != null)
                    foreach (var m in registryP.PropertyType.GetMethods())
                    {
                        var ps = m.GetParameters();
                        if (m.Name == "TryGetAgentInfo" && ps.Length == 2 && ps[0].ParameterType == typeof(Guid) && ps[1].ParameterType.IsByRef) { tryGetAgentInfo = m; break; }
                    }
                var infoT = tryGetAgentInfo == null || tryGetAgentInfo.GetParameters().Length != 2 ? null : tryGetAgentInfo.GetParameters()[1].ParameterType.GetElementType();
                authorityP = infoT == null ? null : AccessTools.Property(infoT, "CurrentAuthority");
                var msgT = AccessTools.TypeByName("Common.Messaging.IMessage");
                if (networkF != null && msgT != null)
                    foreach (var m in networkF.FieldType.GetMethods())
                    {
                        var ps = m.GetParameters();
                        if (m.Name == "Send" && ps.Length == 2 && ps[0].ParameterType == typeof(string) && ps[1].ParameterType == msgT) { sendTo = m; break; }
                    }
                hitReady = cmcF != null && networkF != null && sessionF != null && registryP != null && ownIdP != null && victimP != null && tryGetAgentInfo != null && authorityP != null && sendTo != null && msgT.IsAssignableFrom(damageT);
                if (!hitReady) { hitBroken = true; Log.W("Battle: hit forwarding off (Coop's damage types differ from what this code expects)"); }
            }
            catch (Exception e) { hitBroken = true; Log.W("Battle: hit forwarding off: " + (e.InnerException ?? e).Message); }
            return hitReady;
        }

        public static bool ApplyDamagePrefix(object __instance, object damage, bool authorityWasVerified)
        {
            try
            {
                if (!authorityWasVerified || damage == null || __instance == null) return true;
                if (!HitReady(__instance.GetType(), damage.GetType())) return true;
                var registry = registryP.GetValue(cmcF.GetValue(__instance), null);
                var own = ownIdP.GetValue(sessionF.GetValue(__instance), null) as string;
                var network = networkF.GetValue(__instance);
                if (registry == null || network == null || string.IsNullOrEmpty(own)) return true;
                var args = new object[] { victimP.GetValue(damage, null), null };
                if (!(bool)tryGetAgentInfo.Invoke(registry, args) || args[1] == null) return true;   // victim gone: Coop's rule
                var now = authorityP.GetValue(args[1], null) as string;
                if (string.IsNullOrEmpty(now) || now == own) return true;                             // still ours: Coop applies it
                object seen;
                if (forwarded.TryGetValue(damage, out seen)) return true;                             // forwarded once already: Coop's rule
                forwarded.Add(damage, true);
                sendTo.Invoke(network, new object[] { now, damage });
                hitsForwarded++;
                if (DateTime.UtcNow >= hitLog) { hitLog = DateTime.UtcNow.AddMinutes(1); Log.W("Battle: " + hitsForwarded + " hit(s) forwarded to the PC that now runs their victim (instead of being lost)"); }
                return false;
            }
            catch (Exception e)
            {
                if (DateTime.UtcNow >= hitLog) { hitLog = DateTime.UtcNow.AddMinutes(1); Log.W("Battle hit forward: " + (e.InnerException ?? e).Message); }
                return true;
            }
        }

        // ============================================================== 3. commander down (players)
        static object succeeded;
        // v14: safety net. If Bannerlord's MovementOrder type failed to initialise in this game session (it happens when its
        //      static orders are first touched with no Mission running), no battle, hideout or tournament can start until the
        //      game is restarted. Checked once per mission: the server gets it in the report (diag) and the player is told.
        static object moCheckedFor; static Type moType;
        static void MovementOrderCheck(string where)
        {
            if (where == null || !where.StartsWith("mission", StringComparison.Ordinal)) return;
            object m = null;
            try { m = CurrentMission(); } catch { }
            if (m == null || ReferenceEquals(m, moCheckedFor)) return;
            moCheckedFor = m;
            try
            {
                if (moType == null) moType = FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.MovementOrder");
                if (moType == null) return;
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(moType.TypeHandle);
            }
            catch (Exception e)
            {
                var inner = e; while (inner.InnerException != null) inner = inner.InnerException;
                var k = "ERR MovementOrder is broken in this game session: battles cannot start until the game is restarted";
                lock (diagLock) { int n; diag.TryGetValue(k, out n); diag[k] = n + 1; diagSample[k] = inner.GetType().Name + ": " + inner.Message; }
                Log.W("Battle: " + k + " (" + inner.GetType().Name + ": " + inner.Message + ")");
                try { Say(UiText.L("A game error stops battles from starting. Please close the game and start it again from the Aurelion launcher.", "\u0641\u064a \u062e\u0637\u0623 \u0641\u064a \u0627\u0644\u0644\u0639\u0628\u0629 \u0628\u064a\u0645\u0646\u0639 \u0627\u0644\u0645\u0639\u0627\u0631\u0643 \u0645\u0646 \u0627\u0644\u0628\u062f\u0627\u064a\u0629. \u0627\u0642\u0641\u0644 \u0627\u0644\u0644\u0639\u0628\u0629 \u0648\u0627\u0641\u062a\u062d\u0647\u0627 \u062a\u0627\u0646\u064a \u0645\u0646 \u0644\u0627\u0646\u0634\u0631 \u0623\u0648\u0631\u064a\u0644\u064a\u0648\u0646.")); } catch { }
            }
        }


        static object hideoutNoted;
        public static void AgentRemovedPostfix(object affectedAgent, object[] __args)
        {
            try
            {
                if (affectedAgent == null) return;
                try { Tactics.OnAgentRemoved(affectedAgent); } catch { }   // v17: a general / captain down -> his army decides at once
                if (!(G(affectedAgent, "IsHuman") is bool) || !(bool)G(affectedAgent, "IsHuman")) return;
                var pc = G(affectedAgent, "IsPlayerControlled");
                if (!(pc is bool) || !(bool)pc) return;
                var mt = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Mission");
                var m = mt == null ? null : Traverse.Create(mt).Property("Current").GetValue();
                // v24: a hideout is Coop's own mission (it decides what happens when the player's hero falls). Giving his
                // team a battle team AI there is the likely cause of the crashes right after a hero fell in the boss fight.
                if (Tactics.Hideout(m))
                {
                    if (!ReferenceEquals(hideoutNoted, m)) { hideoutNoted = m; Log.W("Battle: the local player's hero fell in a hideout; left to Coop's hideout rules (no take-over)"); }
                    return;
                }
                var team = G(m, "PlayerTeam");
                if (team == null || !ReferenceEquals(G(affectedAgent, "Team"), team)) return;
                var state = __args != null && __args.Length > 2 ? Convert.ToString(__args[2]) : "";
                if (state == "Unconscious" || state == "Killed") { Log.W("Battle: the local player's hero fell (" + state + ") in this battle"); }
                if (ReferenceEquals(succeeded, m)) return;
                succeeded = m;
                var forms = G(team, "FormationsIncludingSpecialAndEmpty") as IEnumerable;
                if (forms == null) return;
                var live = new List<object>();
                foreach (var f in forms) { var c = G(f, "CountOfUnits"); if (c is int && (int)c > 0) live.Add(f); }
                if (live.Count == 0) return;
                foreach (var f in live)
                {
                    var setAi = AccessTools.Method(f.GetType(), "SetControlledByAI");
                    if (setAi == null) continue;
                    var ps = setAi.GetParameters();
                    var args = new object[ps.Length]; args[0] = true; for (int i = 1; i < ps.Length; i++) args[i] = ps[i].ParameterType == typeof(bool) ? (object)false : (ps[i].HasDefaultValue ? ps[i].DefaultValue : null);
                    setAi.Invoke(f, args);
                }
                var qs = G(team, "QuerySystem"); var exp = qs == null ? null : AccessTools.Method(qs.GetType(), "Expire");
                if (exp != null) exp.Invoke(qs, null);
                // v16: the army gets a team AI if it had none, and the full set of battle plans (Tactics v6), so it fights as one
                // v23: marked first, so the Studio's "after the player falls" style (BattleAi) applies to its plans
                BattleAi.MarkFallen(team);
                var hasAi = Tactics.TakeOverArmy(team, m);
                if (!hasAi)
                {
                    hasAi = false;
                    var charge = Traverse.Create(AccessTools.TypeByName("TaleWorlds.MountAndBlade.MovementOrder")).Field("MovementOrderCharge").GetValue();
                    foreach (var f in live) { var mo = AccessTools.Method(f.GetType(), "SetMovementOrder"); if (mo != null && charge != null) mo.Invoke(f, new[] { charge }); }
                }
                Say(UiText.L("Your commander has fallen. Your troops fight on under the AI's command.", "قائدكم سقط. جيشك بيكمّل القتال بقيادة الذكاء الاصطناعي."));
                Log.W("Battle: commander down, " + live.Count + " formation(s) handed to " + (hasAi ? "the team AI with the full battle plans" : "a charge (no team AI)"));
            }
            catch (Exception e) { Log.W("Battle succession: " + (e.InnerException ?? e).Message); }
        }

        internal static void Say(string text)
        {
            try
            {
                var im = AccessTools.TypeByName("TaleWorlds.Library.InformationManager");
                var it = AccessTools.TypeByName("TaleWorlds.Library.InformationMessage");
                var msg = it == null ? null : Activator.CreateInstance(it, new object[] { text });
                var show = im == null ? null : im.GetMethods(BindingFlags.Static | BindingFlags.Public).FirstOrDefault(x => x.Name == "DisplayMessage" && x.GetParameters().Length == 1);
                if (show != null && msg != null) show.Invoke(null, new[] { msg });
            }
            catch { }
        }
    }

    // ============================================================== 5. Coop's log
    public static class LogWatch
    {
        static readonly object gate = new object();
        static readonly Dictionary<string, int> sites = new Dictionary<string, int>();
        static int relayDropped, relayDroppedTotal, mainHeroDropped, uiNotesDropped, debugMapEventMisses;
        static readonly HashSet<string> callerSeen = new HashSet<string>();
        static readonly Dictionary<string, int> whatSeen = new Dictionary<string, int>();
        static DateTime nextSummary = DateTime.UtcNow.AddMinutes(10);
        [ThreadStatic] static bool busy;

        // 1 = on, -1 = failed for good, 0 = Serilog not loaded yet (try again later)
        public static int Setup(Harmony h)
        {
            try
            {
                var lg = Battle.FindType("Serilog", "Serilog.Core.Logger");
                var lv = Battle.FindType("Serilog", "Serilog.Events.LogEventLevel");
                if (lg == null || lv == null) return 0;
                var w = AccessTools.Method(lg, "Write", new[] { lv, typeof(Exception), typeof(string), typeof(object[]) });
                if (w == null) { Log.W("LogWatch: NOT AVAILABLE (Serilog Logger.Write not found)"); return -1; }
                h.Patch(w, new HarmonyMethod(typeof(LogWatch).GetMethod("WritePrefix", BindingFlags.Static | BindingFlags.Public)));
                Log.W("LogWatch: on (relay noise counted, not written; ObjectManager misses traced to their callers; battle problems counted)");
                return 1;
            }
            catch (Exception e) { Log.W("LogWatch setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        // runs for every Coop log line (before Serilog's level check): cheap string tests only
        public static bool WritePrefix(object level, Exception exception, string messageTemplate, object[] propertyValues)
        {
            if (busy) return true;
            busy = true;
            try
            {
                var t = messageTemplate;
                if (t != null && t.Length > 12)
                {
                    // v30: Coop's registry lines (an object made / removed): counted per type for Maintenance's 30-min line;
                    // with the Studio rule "coopLog" (quietRegistry) they are not written (~50,000 lines an hour on 12/12)
                    if (t.IndexOf("instance of", StringComparison.Ordinal) >= 0 && (t.IndexOf("Created new instance", StringComparison.Ordinal) >= 0 || t.IndexOf("Destroyed instance", StringComparison.Ordinal) >= 0))
                    {
                        RegCount(t.IndexOf("Created new", StringComparison.Ordinal) >= 0, propertyValues);
                        if (QuietRegistry()) return false;
                        return true;
                    }
                    // v30: main_hero misses are dropped before any other work (13,000 at a time while a player joins)
                    if (t.StartsWith("[{ClassName}] Failed to get id for object of type", StringComparison.Ordinal) && propertyValues != null && propertyValues.Length >= 3
                        && propertyValues[2] != null && propertyValues[2].ToString() == "main_hero")
                    {
                        lock (gate) { mainHeroDropped++; }
                        return false;
                    }
                    Battle.CountDiag(level, t, propertyValues, exception);
                    if (t.StartsWith("Failed to get peer for instance", StringComparison.Ordinal))
                    {
                        lock (gate) { relayDropped++; relayDroppedTotal++; }
                        Summary();
                        return false;
                    }
                    // v20 (09/12): a new player's own hero during character creation has no Coop id yet; Coop logs it
                    // thousands of times (9678 in one go for ويز at 09:29, a 6 s freeze with the stack traces below).
                    // Counted, not written, no stack trace.
                    if (t.StartsWith("[{ClassName}] Failed to get id for object of type", StringComparison.Ordinal) && propertyValues != null && propertyValues.Length >= 3
                        && propertyValues[2] != null && propertyValues[2].ToString() == "main_hero")
                    {
                        lock (gate) { mainHeroDropped++; }
                        Summary();
                        return false;
                    }
                    // v20b: Coop's notes that a player's game changed a synced troop roster / made a UI equipment copy:
                    // Coop sends that change to the server right after the note (TroopRosterPatches publish
                    // CountsAtIndexAdded / ElementXpSet ...), so nothing is lost. Counted (battle diag), not written.
                    if (t.StartsWith("Client attempted to {methodName} on a managed", StringComparison.Ordinal)
                        || t.StartsWith("Client created managed {name}", StringComparison.Ordinal))
                    {
                        lock (gate) { uiNotesDropped++; }
                        // v22: the first time per kind (per game start), where it came from goes with the report, so the
                        // party-screen / UI code behind these changes can be named
                        if (propertyValues != null && propertyValues.Length > 0 && t.StartsWith("Client attempted", StringComparison.Ordinal)) CallerOnce(Convert.ToString(propertyValues[0]));
                        Summary();
                        return false;
                    }
                    if (t.IndexOf("Failed to get", StringComparison.Ordinal) >= 0
                        && (t.StartsWith("[{ClassName}]", StringComparison.Ordinal) || t.StartsWith("Failed to get {", StringComparison.Ordinal)))
                        Trace(propertyValues);
                }
                Summary();
            }
            catch { }
            finally { busy = false; }
            return true;
        }

        // ---- v30: Coop registry counts (server)
        static readonly Dictionary<string, long[]> reg = new Dictionary<string, long[]>(StringComparer.Ordinal);      // last 30 min: made, removed
        static readonly Dictionary<string, long[]> regAll = new Dictionary<string, long[]>(StringComparer.Ordinal);   // since start
        static bool quietReg; static DateTime quietRegAt = DateTime.MinValue;
        static bool QuietRegistry()
        {
            var now = DateTime.UtcNow;
            if (now >= quietRegAt)
            {
                quietRegAt = now.AddSeconds(10);
                try { var r = GameRules.Active("coopLog"); quietReg = r != null && Life.Server && Life.Bo(r, "quietRegistry", true); } catch { quietReg = false; }
            }
            return quietReg;
        }
        static void RegCount(bool made, object[] pv)
        {
            string type = "?";
            if (pv != null)
                foreach (var o in pv)
                {
                    var sv = o == null ? "" : o.ToString().Trim('"');
                    if (sv.Length < 3 || sv.Length > 40 || sv.StartsWith("Created_", StringComparison.Ordinal)) continue;
                    bool ok = char.IsLetter(sv[0]);
                    for (int i = 0; i < sv.Length && ok; i++) if (!char.IsLetterOrDigit(sv[i]) && sv[i] != '`') ok = false;
                    if (ok) { type = sv; break; }
                }
            lock (reg)
            {
                long[] a; if (!reg.TryGetValue(type, out a)) { a = new long[2]; reg[type] = a; } a[made ? 0 : 1]++;
                long[] b; if (!regAll.TryGetValue(type, out b)) { b = new long[2]; regAll[type] = b; } b[made ? 0 : 1]++;
            }
        }
        // Maintenance.cs, every 30 min
        public static void RegistryReport()
        {
            string last, all;
            lock (reg)
            {
                if (reg.Count == 0) return;
                last = string.Join(", ", reg.OrderByDescending(x => x.Value[0]).Take(8).Select(x => x.Key + " " + x.Value[0] + "/" + x.Value[1]).ToArray());
                all = string.Join(", ", regAll.OrderByDescending(x => x.Value[0] - x.Value[1]).Take(6).Select(x => x.Key + " " + (x.Value[0] - x.Value[1] >= 0 ? "+" : "") + (x.Value[0] - x.Value[1])).ToArray());
                reg.Clear();
            }
            Log.W("Coop registry: last 30 min made/removed: " + last + "; still there since the start: " + all + (quietReg ? " (these lines are not written to Coop's log)" : ""));
        }

        static void Trace(object[] pv)
        {
            var what = new StringBuilder();
            if (pv != null) for (int i = 0; i < pv.Length; i++) { if (i == 0 && pv.Length > 1) continue; if (what.Length > 0) what.Append(", "); what.Append(pv[i] == null ? "null" : pv[i].ToString()); }
            // v20: a stack trace costs; after 20 of the same miss only count it
            var w0 = what.ToString(); int seen;
            lock (gate) { whatSeen.TryGetValue(w0, out seen); seen++; whatSeen[w0] = seen; if (whatSeen.Count > 5000) whatSeen.Clear(); }
            if (seen > 20) return;
            var callers = new List<string>();
            var st = new System.Diagnostics.StackTrace(2, false);
            foreach (var f in st.GetFrames() ?? new System.Diagnostics.StackFrame[0])
            {
                var m = f.GetMethod(); if (m == null) continue;
                var dt = m.DeclaringType; var ns = dt == null ? "" : (dt.FullName ?? dt.Name);
                if (ns.StartsWith("Serilog", StringComparison.Ordinal) || ns.StartsWith("HarmonyLib", StringComparison.Ordinal)
                    || ns.StartsWith("Aurelion.Core.LogWatch", StringComparison.Ordinal)
                    || ns.StartsWith("GameInterface.Services.ObjectManager", StringComparison.Ordinal)) continue;
                var name = (dt == null ? "" : dt.Name) + "." + m.Name;
                if (name.StartsWith("<", StringComparison.Ordinal) || name.IndexOf("DMD<", StringComparison.Ordinal) >= 0) name = (dt == null ? "" : dt.FullName) + "." + m.Name;
                callers.Add(name);
                if (callers.Count >= 5) break;
            }
            var key = what + " <- " + string.Join(" <- ", callers);
            // v22: Coop's battle debug log looks up map events that already ended (a new id each time, 70 lines an hour,
            // nothing is wrong): counted only
            if (key.IndexOf("MapEventLogger.DebugMapEvent", StringComparison.Ordinal) >= 0) { lock (gate) { debugMapEventMisses++; } return; }
            int n;
            lock (gate) { sites.TryGetValue(key, out n); n++; sites[key] = n; }
            if (n <= 3 || n % 100 == 0)
                Log.W("ObjectManager miss #" + n + ": " + key);
        }

        static void CallerOnce(string method)
        {
            if (string.IsNullOrEmpty(method)) return;
            lock (gate) { if (callerSeen.Contains(method) || callerSeen.Count > 50) return; callerSeen.Add(method); }
            var callers = new List<string>();
            var st = new System.Diagnostics.StackTrace(2, false);
            foreach (var f in st.GetFrames() ?? new System.Diagnostics.StackFrame[0])
            {
                var m = f.GetMethod(); if (m == null) continue;
                var dt = m.DeclaringType; var ns = dt == null ? "" : (dt.FullName ?? dt.Name);
                if (ns.StartsWith("Serilog", StringComparison.Ordinal) || ns.StartsWith("HarmonyLib", StringComparison.Ordinal)
                    || ns.StartsWith("Aurelion.Core", StringComparison.Ordinal) || ns.IndexOf("TroopRosterPatches", StringComparison.Ordinal) >= 0) continue;
                var name = (dt == null ? "" : dt.Name) + "." + m.Name;
                if (name.StartsWith("<", StringComparison.Ordinal) || name.IndexOf("DMD<", StringComparison.Ordinal) >= 0) name = (dt == null ? "" : dt.FullName) + "." + m.Name;
                callers.Add(name);
                if (callers.Count >= 7) break;
            }
            Battle.DiagNote("INF where Client attempted " + method + " came from", string.Join(" <- ", callers.ToArray()));
        }

        static void Summary()
        {
            if (DateTime.UtcNow < nextSummary) return;
            int r, rt, mh, ui, dm; List<KeyValuePair<string, int>> top;
            lock (gate)
            {
                if (DateTime.UtcNow < nextSummary) return;
                nextSummary = DateTime.UtcNow.AddMinutes(10);
                r = relayDropped; rt = relayDroppedTotal; relayDropped = 0; mh = mainHeroDropped; mainHeroDropped = 0; ui = uiNotesDropped; uiNotesDropped = 0;
                dm = debugMapEventMisses; debugMapEventMisses = 0;
                top = sites.OrderByDescending(x => x.Value).Take(8).ToList();
            }
            if (ui > 0) Log.W("LogWatch: " + ui + " Coop notes about troop-roster/equipment changes made on this game (sent to the server by Coop) not written in the last 10 min");
            if (dm > 0) Log.W("LogWatch: " + dm + " lookups of ended map events by Coop's battle debug log not written in the last 10 min");
            if (mh > 0) Log.W("LogWatch: " + mh + " 'no id for main_hero' lines from Coop (a new player's hero during character creation) not written in the last 10 min");
            if (r > 0) Log.W("LogWatch: " + r + " battle packets for players who had just left the battle were dropped by Coop in the last 10 min (normal, " + rt + " since start)");
            if (top.Count > 0)
            {
                var sb = new StringBuilder("LogWatch: ObjectManager misses since start:");
                foreach (var kv in top) sb.Append("\n   ").Append(kv.Value).Append("x  ").Append(kv.Key);
                Log.W(sb.ToString());
            }
        }
    }

    // ============================================================== settings: C:\ProgramData\Aurelion\Admin\battle-balance.json
    //  Read by the server every 30 s (no build needed). A missing file is written with the defaults below.
    public static class BalanceCfg
    {
        public static double UnknownScore = 30, BattleWeight = 0.7, FreezeFactor = 0.5, FreezeMinutes = 30, WeakScore = 20, WeakFactor = 3;
        public static double CpuWeight = 0.6, BenchRefMs = 60, FreezeHalfSeconds = 20, LoadingFreezeWeight = 0.3;
        static Dictionary<string, double> overrides = new Dictionary<string, double>();
        public static bool TryOverride(string cid, string name, out double v)
        {
            var o = overrides;
            if (o.TryGetValue(cid ?? "", out v)) return true;
            return !string.IsNullOrEmpty(name) && o.TryGetValue(name, out v);
        }
        static DateTime stamp = DateTime.MinValue;
        const string Defaults =
            "{\r\n" +
            "  \"unknownScore\": 30,\r\n" +
            "  \"battleWeight\": 0.7,\r\n" +
            "  \"cpuWeight\": 0.6,\r\n" +
            "  \"benchRefMs\": 60,\r\n" +
            "  \"freezeMinutes\": 30,\r\n" +
            "  \"freezeHalfSeconds\": 20,\r\n" +
            "  \"loadingFreezeWeight\": 0.3,\r\n" +
            "  \"override\": {},\r\n" +
            "  \"weakScore\": 20,\r\n" +
            "  \"weakFactor\": 3,\r\n" +
            "  \"help\": \"score (v2) = cpuWeight x CPU test (60 = a PC that does the test in benchRefMs) + the rest x FPS (battle FPS weighs battleWeight), x cores, divided by (1 + seconds frozen in the last freezeMinutes / freezeHalfSeconds; loading-screen freezes weigh loadingFreezeWeight). override: {\\\"name or Steam id\\\": score} sets a PC by hand. unknownScore: a PC that has not reported. A PC under weakScore counts its troops weakFactor times when AI armies are shared, so it gets only a small part. The strongest PC hosts the battle and its siege machines.\"\r\n" +
            "}\r\n";
        public static void Load(string dir)
        {
            try
            {
                var f = Path.Combine(dir, "battle-balance.json");
                if (!File.Exists(f)) { Directory.CreateDirectory(dir); File.WriteAllText(f, Defaults, new UTF8Encoding(false)); }
                var t = File.GetLastWriteTimeUtc(f);
                if (t == stamp) return;
                stamp = t;
                var d = Mj.Parse(File.ReadAllText(f)) as Dictionary<string, object>;
                if (d == null) { Log.W("battle-balance.json: not valid JSON, keeping the current values"); return; }
                UnknownScore = Clamp(Mj.N(d, "unknownScore", 30), 1, 500);
                BattleWeight = Clamp(Mj.N(d, "battleWeight", 0.7), 0, 1);
                FreezeFactor = Clamp(Mj.N(d, "freezeFactor", 0.5), 0.05, 1);
                FreezeMinutes = Clamp(Mj.N(d, "freezeMinutes", 30), 1, 240);
                CpuWeight = Clamp(Mj.N(d, "cpuWeight", 0.6), 0, 1);
                BenchRefMs = Clamp(Mj.N(d, "benchRefMs", 60), 5, 1000);
                FreezeHalfSeconds = Clamp(Mj.N(d, "freezeHalfSeconds", 20), 1, 600);
                LoadingFreezeWeight = Clamp(Mj.N(d, "loadingFreezeWeight", 0.3), 0, 1);
                var ovs = new Dictionary<string, double>();
                object oo;
                if (d.TryGetValue("override", out oo) && oo is Dictionary<string, object>)
                    foreach (var kv in (Dictionary<string, object>)oo)
                    {
                        double ov;
                        if (double.TryParse(Convert.ToString(kv.Value, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out ov) && ov > 0) ovs[kv.Key.Trim()] = ov;
                    }
                overrides = ovs;
                WeakScore = Clamp(Mj.N(d, "weakScore", 20), 0, 500);
                WeakFactor = Clamp(Mj.N(d, "weakFactor", 3), 1, 50);
                Log.W("battle-balance.json: unknownScore " + UnknownScore + ", battleWeight " + BattleWeight + ", freezeFactor " + FreezeFactor + ", freezeMinutes " + FreezeMinutes + ", weakScore " + WeakScore + ", weakFactor " + WeakFactor
                    + ", cpuWeight " + CpuWeight + ", benchRefMs " + BenchRefMs + ", freezeHalfSeconds " + FreezeHalfSeconds + ", loadingFreezeWeight " + LoadingFreezeWeight + ", " + ovs.Count + " set by hand");
            }
            catch (Exception e) { Log.W("battle-balance.json: " + e.Message); }
        }
        static double Clamp(double v, double lo, double hi) { return double.IsNaN(v) ? lo : Math.Max(lo, Math.Min(hi, v)); }
    }

}

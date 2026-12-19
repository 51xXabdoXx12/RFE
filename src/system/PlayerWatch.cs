// =====================================================================================================================
//  system/PlayerWatch.cs  v2 (13/12/2026: a battle that cannot start is closed on the player's game and he is back on
//  the map, no restart needed; the FIRST error of the failed start goes to the server) — v1 (12/12/2026) — what a player's game sees that the server cannot, sent with the 10 s report
//  (Battle.ClientTick). Players' games only; nothing here changes the game.
//
//   idleS        seconds since the player last touched his game (keyboard / mouse; the game not in front counts as
//                not touched). The server's AFK rule (Maintenance.cs, Studio "afkKick") decides with it.
//   stuckScreen  the player keeps clicking (or pressing Esc) on the same screen and nothing changes: the screen, its
//                top layer, how many clicks/Esc, how long it has been open, the frame time and the last errors the
//                game logged. So we learn WHICH screen hangs and why (Studio rule "playerWatch"). Not in battles and
//                not on the open map (clicking there is normal); menus, party, inventory, clan, kingdom, ... yes.
//   missionLoop  the battle could not open and the game tries again and again ("Number of teams is not 0" in
//                MissionCombatantsLogic.OnBehaviorInitialize, 12/12 حزم: 40 times in 4 s, game stuck). Counted by a
//                Harmony finalizer (the error is NOT hidden); the server takes his party out of that battle
//                (Maintenance "autoFree").
//   exitFreeze   the first freeze right after leaving a battle: how long, how long this game has been connected and
//                how many battles it had, so the "freeze after every battle grows" problem can be measured.
//   Screen names go to the player's own aurelion-client.log when they change, so a crash report shows the last screen.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using TaleWorlds.InputSystem;

namespace Aurelion.Core
{
    public static class PlayerWatch
    {
        public const string Version = "2";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------------ battle that cannot open
        static int loops; static string loopWhat = "";
        static readonly object loopLock = new object();

        public static int TryPatch(Harmony h)
        {
            try
            {
                var t = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.MissionCombatantsLogic");
                if (t == null) return 0;
                var m = AccessTools.Method(t, "OnBehaviorInitialize");
                if (m == null) { Log.W("PlayerWatch: MissionCombatantsLogic.OnBehaviorInitialize not found, battle-loop watch off"); return -1; }
                h.Patch(m, finalizer: new HarmonyMethod(typeof(PlayerWatch).GetMethod("TeamsFinalizer", BindingFlags.Static | BindingFlags.Public)));
                // v2: Mission.AfterStart. When it fails once, the game calls it again every frame and the second call always
                // stops at "Number of teams is not 0" (the teams of the first call are still there): the endless loading.
                var mt = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                var af = mt == null ? null : AccessTools.Method(mt, "AfterStart");
                if (af != null) h.Patch(af, finalizer: new HarmonyMethod(typeof(PlayerWatch).GetMethod("AfterStartFinalizer", BindingFlags.Static | BindingFlags.Public)));
                else Log.W("PlayerWatch: Mission.AfterStart not found, a battle that cannot start is not closed");
                Log.W("PlayerWatch v" + Version + ": battle-loop watch on");
                return 1;
            }
            catch (Exception e) { Log.W("PlayerWatch setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        // the error goes on exactly as before (returned unchanged): only counted
        public static Exception TeamsFinalizer(Exception __exception)
        {
            try
            {
                if (__exception != null && !Life.Server)
                {
                    var cause = __exception.InnerException ?? __exception;
                    var msg = cause.Message ?? "";
                    // Only this documented loop should inform the server's battle recovery.
                    if (msg.IndexOf("Number of teams is not 0", StringComparison.OrdinalIgnoreCase) >= 0)
                        lock (loopLock) { loops++; loopWhat = (msg.Length > 120 ? msg.Substring(0, 120) : msg) + " @ " + (lastPlace ?? ""); }
                }
            }
            catch { }
            return __exception;
        }

        // ------------------------------------------------------------------ v2: a battle that cannot start
        // 13/12 live (لورد القرمزي 3 times in 40 min, الفاتح, حزم: castle sieges empire_castle_f / battania_castle_b): the
        // loading screen never ends, the game has to be killed. Now: the first failed start is written down (type, message,
        // where) and sent to the server; at the second failed start of the same battle the battle is closed on this game on
        // the next frame (the battle's game state is popped, like leaving it) and the player is back on the map. The
        // server takes his party out of that battle (Maintenance autoFree). Studio: playerWatch.abortLoop (on).
        static object failMission, abortMission; static int failCount; static bool abortPending; static string failOut = "", abortOut = "";
        static bool PlayerHasBattle()
        {
            try
            {
                var hero = TaleWorlds.CampaignSystem.Hero.MainHero;
                var party = hero == null ? null : hero.PartyBelongedTo;
                return party != null && party.MapEvent != null;
            }
            catch { return false; }
        }
        public static Exception AfterStartFinalizer(Exception __exception, object __instance)
        {
            if (__exception == null || Life.Server) return __exception;
            if (__exception is OutOfMemoryException || __exception is StackOverflowException || __exception is System.Threading.ThreadAbortException || __exception is AccessViolationException) return __exception;
            try
            {
                if (!ReferenceEquals(__instance, failMission)) { failMission = __instance; failCount = 0; }
                failCount++;
                if (failCount == 1)
                {
                    var e = __exception.InnerException ?? __exception;
                    var st = (e.StackTrace ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Take(6).ToArray();
                    var msg = e.Message ?? "";
                    failOut = e.GetType().Name + ": " + (msg.Length > 160 ? msg.Substring(0, 160) : msg) + " @ " + string.Join(" <- ", st).Replace("at ", "") + " [" + (lastPlace ?? "") + "]";
                    if (failOut.Length > 700) failOut = failOut.Substring(0, 700);
                    Log.W("PlayerWatch: the battle could not start: " + failOut);
                }
                var r = GameRules.Active("playerWatch");
                if (failCount >= 2 && !abortPending && r != null && Mj.B(r, "abortLoop", true) && PlayerHasBattle()) { abortMission = __instance; abortPending = true; }
            }
            catch { }
            return __exception;
        }

        static void AbortMission(object expected)
        {
            try
            {
                var gsm = TaleWorlds.Core.GameStateManager.Current;
                var st = gsm == null ? null : gsm.ActiveState;
                if (expected == null || st == null || st.GetType().Name != "MissionState" || !PlayerHasBattle()) return;
                var mt = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                var current = mt == null ? null : mt.GetProperty("Current", BindingFlags.Static | BindingFlags.Public);
                if (current == null || !ReferenceEquals(current.GetValue(null, null), expected))
                { Log.W("PlayerWatch: failed mission is no longer current; not closing another mission"); return; }
                var n = ReferenceEquals(failMission, expected) ? failCount : 0;
                gsm.PopState(0);
                if (ReferenceEquals(gsm.ActiveState, st)) { Log.W("PlayerWatch: could not verify mission closed; not reporting abort"); return; }
                if (ReferenceEquals(failMission, expected)) { failMission = null; failCount = 0; }
                abortOut = "battle that could not start closed after " + n + " tries";
                Log.W("PlayerWatch: " + abortOut);
                try { TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage("المعركة دي مافتحتش على جهازك واتقفلت. لو لسه معلق كلم الإدارة.")); } catch { }
            }
            catch (Exception e) { abortOut = "could not close the battle: " + (e.InnerException ?? e).Message; Log.W("PlayerWatch: " + abortOut); }
        }

        // ------------------------------------------------------------------ idle time (Windows: last input + the game in front)
        [StructLayout(LayoutKind.Sequential)]
        struct LastInput { public uint Size; public uint Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput li);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        static uint myPid; static DateTime lostFocusAt = DateTime.MinValue; static double idleS = -1; static bool nativeOff;

        static void Idle(DateTime now)
        {
            if (nativeOff) return;
            try
            {
                if (myPid == 0) myPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
                uint fpid; GetWindowThreadProcessId(GetForegroundWindow(), out fpid);
                bool front = fpid == myPid;
                if (front) lostFocusAt = DateTime.MinValue; else if (lostFocusAt == DateTime.MinValue) lostFocusAt = now;
                var li = new LastInput(); li.Size = (uint)Marshal.SizeOf(typeof(LastInput));
                double sys = 0;
                if (GetLastInputInfo(ref li)) sys = Math.Max(0, unchecked((uint)Environment.TickCount - li.Time) / 1000.0);
                idleS = front ? sys : Math.Max(sys, (now - lostFocusAt).TotalSeconds);
            }
            catch (Exception e) { nativeOff = true; idleS = -1; Log.W("PlayerWatch idle: " + e.Message); }
        }

        // ------------------------------------------------------------------ screens and clicks
        static string screen = "", layer = ""; static DateTime screenSince = DateTime.UtcNow;
        static readonly Queue<DateTime> clicks = new Queue<DateTime>(), escs = new Queue<DateTime>();
        static readonly Dictionary<string, DateTime> stuckSent = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        static string stuckOut = ""; static int screenLogs; static DateTime screenLogHour = DateTime.MinValue;
        static double frameMs; static string lastPlace;
        static readonly Queue<string> lastErrors = new Queue<string>();
        static readonly Queue<DateTime> lastErrorAt = new Queue<DateTime>();   // 12/12: only errors of the last 2 minutes go with a report

        // Battle.CountDiag / SafetyNet can drop a short line here: the last game errors go with a stuck-screen report
        public static void NoteError(string line)
        {
            if (string.IsNullOrEmpty(line) || Life.Server) return;
            lock (lastErrors) { lastErrors.Enqueue(DateTime.UtcNow.ToString("HH:mm:ss", IC) + " " + (line.Length > 140 ? line.Substring(0, 140) : line)); lastErrorAt.Enqueue(DateTime.UtcNow); while (lastErrors.Count > 5) { lastErrors.Dequeue(); lastErrorAt.Dequeue(); } }
        }

        static void Screens(DateTime now, string place)
        {
            string s = "", l = "";
            try
            {
                var top = TaleWorlds.ScreenSystem.ScreenManager.TopScreen;
                s = top == null ? "" : top.GetType().Name;
                var fl = TaleWorlds.ScreenSystem.ScreenManager.FocusedLayer;
                if (fl != null) { l = fl.Name ?? ""; if (l.Length == 0) l = fl.GetType().Name; }
            }
            catch { }
            if (s != screen || l != layer)
            {
                if (now >= screenLogHour) { screenLogHour = now.AddHours(1); screenLogs = 0; }
                if (++screenLogs <= 200) Log.W("Screen: " + (s.Length > 0 ? s : "-") + (l.Length > 0 ? " / " + l : "") + "  (" + place + ")");
                screen = s; layer = l; screenSince = now; clicks.Clear(); escs.Clear();
            }
        }

        static void Clicks(DateTime now)
        {
            try
            {
                if (lostFocusAt != DateTime.MinValue) return;
                if (Input.IsKeyPressed(InputKey.LeftMouseButton)) clicks.Enqueue(now);
                if (Input.IsKeyPressed(InputKey.Escape)) escs.Enqueue(now);
            }
            catch { }
            while (clicks.Count > 0 && (now - clicks.Peek()).TotalSeconds > 6) clicks.Dequeue();
            while (escs.Count > 0 && (now - escs.Peek()).TotalSeconds > 6) escs.Dequeue();
        }

        static void StuckCheck(DateTime now, string place)
        {
            var r = GameRules.Active("playerWatch");
            if (r == null) return;
            if (place.StartsWith("mission", StringComparison.Ordinal)) return;              // clicking is fighting
            bool openMap = place.StartsWith("MapState", StringComparison.Ordinal) && (layer.Length == 0 || layer.IndexOf("Map", StringComparison.OrdinalIgnoreCase) >= 0
                || layer == "SceneLayer" || screen.IndexOf("MapScreen", StringComparison.Ordinal) >= 0);
            if (openMap) return;                                                             // clicking is moving (12/12: MapScreen / SceneLayer too)
            // 12/12 live: party, inventory, crafting, clan... screens are clicked a lot on purpose; there only Esc that does nothing counts
            bool clickScreen = Regex.IsMatch(screen + " " + layer, "Party|Inventory|Crafting|Clan|Encyclopedia|Kingdom|Character|Quest|Barter|Trade|Smith", RegexOptions.IgnoreCase);
            int needClicks = (int)Math.Max(3, Math.Min(50, Mj.N(r, "clicks", 8)));
            int needEsc = (int)Math.Max(2, Math.Min(20, Mj.N(r, "escs", 4)));
            if ((clickScreen || clicks.Count < needClicks) && escs.Count < needEsc) return;
            if ((now - screenSince).TotalSeconds < 8) return;
            var key = screen + "/" + layer;
            DateTime last;
            if (stuckSent.TryGetValue(key, out last) && (now - last).TotalMinutes < 2) return;
            stuckSent[key] = now;
            string errs;
            lock (lastErrors)
            {
                var keep = new List<string>(); var ls = lastErrors.ToArray(); var ts = lastErrorAt.ToArray();
                for (int i = 0; i < ls.Length && i < ts.Length; i++) if ((DateTime.UtcNow - ts[i]).TotalMinutes <= 2) keep.Add(ls[i]);
                errs = string.Join(" | ", keep.ToArray());
            }
            stuckOut = (screen.Length > 0 ? screen : "?") + (layer.Length > 0 ? " / " + layer : "") + " in " + place + ": " + clicks.Count + " clicks + " + escs.Count + " Esc in 6 s, open "
                + (now - screenSince).TotalSeconds.ToString("0", IC) + " s, frame " + frameMs.ToString("0", IC) + " ms" + (errs.Length > 0 ? "; last errors: " + errs : "; no game errors");
            Log.W("PlayerWatch: stuck screen? " + stuckOut);
            clicks.Clear(); escs.Clear();
        }

        // ------------------------------------------------------------------ after a battle
        static DateTime missionEndAt = DateTime.MinValue, connectedAt = DateTime.MinValue; static string lastMission = ""; static int battles;
        static string exitOut = ""; static bool exitPending;
        public static double SecondsSinceMission { get { return missionEndAt == DateTime.MinValue ? 1e9 : (DateTime.UtcNow - missionEndAt).TotalSeconds; } }

        // Battle's watchdog: a freeze just ended (secs, where it was); returns the tag for the stall line
        public static string StallTag(double secs, string at)
        {
            try
            {
                if (at == null || !at.StartsWith("MapState", StringComparison.Ordinal) || SecondsSinceMission > 90) return "";
                if (exitPending)
                {
                    exitPending = false;
                    var mins = connectedAt == DateTime.MinValue ? 0 : (DateTime.UtcNow - connectedAt).TotalMinutes;
                    exitOut = secs.ToString("0.0", IC) + " s frozen on the map " + SecondsSinceMission.ToString("0", IC) + " s after leaving " + lastMission
                        + "; connected " + mins.ToString("0", IC) + " min, " + battles + " battle(s) this session, memory " + Mem() + " MB";
                }
                return " (after battle)";
            }
            catch { return ""; }
        }
        static long Mem() { try { return System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024); } catch { return 0; } }

        // ------------------------------------------------------------------ every frame (Battle.ClientTick)
        static DateTime next1 = DateTime.MinValue, nextScreen = DateTime.MinValue;
        public static void Tick(DateTime now, string place, double lastFrameMs, bool inCampaign)
        {
            if (Life.Server) return;
            if (abortPending) { var expected = abortMission; abortMission = null; abortPending = false; AbortMission(expected); }
            try
            {
                place = place ?? "";
                frameMs = frameMs * 0.9 + lastFrameMs * 0.1;
                if (inCampaign && connectedAt == DateTime.MinValue) connectedAt = now;
                if (!inCampaign) connectedAt = DateTime.MinValue;
                var wasMission = lastPlace != null && lastPlace.StartsWith("mission", StringComparison.Ordinal);
                var isMission = place.StartsWith("mission", StringComparison.Ordinal);
                if (wasMission && !isMission) { missionEndAt = now; lastMission = lastPlace; battles++; exitPending = true; }
                lastPlace = place;
                Clicks(now);
                if (now >= nextScreen) { nextScreen = now.AddMilliseconds(500); Screens(now, place); StuckCheck(now, place); }
                if (now >= next1) { next1 = now.AddSeconds(1); Idle(now); }
            }
            catch { }
        }

        // CoopClean.cs on this game: how many battle leftovers it removed (goes with the next report)
        static string cleanOut = "";
        public static void NoteClean(int parts, int rosters, int listCount) { cleanOut = parts + " finished-battle part(ies) and " + rosters + " troop list(s) removed on this game (" + listCount + " objects in its list)"; }

        // ------------------------------------------------------------------ into the 10 s report
        public static void Fill(Dictionary<string, object> d)
        {
            try
            {
                if (idleS >= 0) d["idleS"] = Math.Round(idleS);
                if (screen.Length > 0) d["screen"] = screen + (layer.Length > 0 ? "/" + layer : "");
                if (stuckOut.Length > 0) { d["stuckScreen"] = stuckOut; stuckOut = ""; }
                if (exitOut.Length > 0) { d["exitFreeze"] = exitOut; exitOut = ""; }
                if (cleanOut.Length > 0) { d["coopClean"] = cleanOut; cleanOut = ""; }
                if (failOut.Length > 0) { d["missionFail"] = failOut; failOut = ""; }
                if (MissionGuard.breachOut.Length > 0) { d["siegeFix"] = MissionGuard.breachOut; MissionGuard.breachOut = ""; }
                if (abortOut.Length > 0) { d["missionAbort"] = abortOut; abortOut = ""; }
                lock (loopLock) { if (loops > 0) { d["missionLoop"] = loops; d["missionLoopWhat"] = loopWhat; loops = 0; } }
            }
            catch { }
        }
    }
}

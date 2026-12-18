// =====================================================================================================================
//  system/PlayerWatch.cs  v1 (12/12/2026) — what a player's game sees that the server cannot, sent with the 10 s report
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
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using TaleWorlds.InputSystem;

namespace Aurelion.Core
{
    public static class PlayerWatch
    {
        public const string Version = "1";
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
                    var msg = __exception.Message ?? "";
                    lock (loopLock) { loops++; loopWhat = (msg.Length > 120 ? msg.Substring(0, 120) : msg) + " @ " + (lastPlace ?? ""); }
                }
            }
            catch { }
            return __exception;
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

        // Battle.CountDiag / SafetyNet can drop a short line here: the last game errors go with a stuck-screen report
        public static void NoteError(string line)
        {
            if (string.IsNullOrEmpty(line) || Life.Server) return;
            lock (lastErrors) { lastErrors.Enqueue(DateTime.UtcNow.ToString("HH:mm:ss", IC) + " " + (line.Length > 140 ? line.Substring(0, 140) : line)); while (lastErrors.Count > 5) lastErrors.Dequeue(); }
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
            bool openMap = place.StartsWith("MapState", StringComparison.Ordinal) && (layer.Length == 0 || layer.IndexOf("Map", StringComparison.OrdinalIgnoreCase) >= 0);
            if (openMap) return;                                                             // clicking is moving
            int needClicks = (int)Math.Max(3, Math.Min(50, Mj.N(r, "clicks", 8)));
            int needEsc = (int)Math.Max(2, Math.Min(20, Mj.N(r, "escs", 4)));
            if (clicks.Count < needClicks && escs.Count < needEsc) return;
            if ((now - screenSince).TotalSeconds < 8) return;
            var key = screen + "/" + layer;
            DateTime last;
            if (stuckSent.TryGetValue(key, out last) && (now - last).TotalMinutes < 2) return;
            stuckSent[key] = now;
            string errs;
            lock (lastErrors) errs = string.Join(" | ", lastErrors.ToArray());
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
                lock (loopLock) { if (loops > 0) { d["missionLoop"] = loops; d["missionLoopWhat"] = loopWhat; loops = 0; } }
            }
            catch { }
        }
    }
}

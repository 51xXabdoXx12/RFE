// ============================================================================================================
//  SafetyNet.cs (v1, 10/12/2026) — players' games: a .NET error no longer closes the game.
//
//  How Bannerlord crashes on a .NET error: the engine (native code) calls the game's .NET code through a fixed set
//  of "doors" — the generated callback classes (ManagedCallbacks.*CallbacksGenerated: every mission tick, every hit,
//  every agent removed, the screens' ticks...) and TaleWorlds.DotNet.Managed.ApplicationTick (the whole game frame).
//  An error that is not caught inside comes out of such a door into the engine, and the engine ends the game
//  (exit code 0xE0434352 — the hideout crashes of 09/12 were exactly this).
//
//  What this does: a Harmony finalizer on every one of those doors. The error is caught AT THE DOOR: that one
//  callback is cut short (a hit may be lost, one frame of a tick skipped) and the game goes on. Each different error
//  is written once in full (the player's aurelion.log + the black box) and sent to the server with his next report:
//  "SafetyNet[player]: ..." in the server's aurelion.log, with how many times it was caught. So we learn the cause
//  of every one and fix it at the source.
//  Not touched: the doors the game uses to end itself on purpose (Module_MBThrowException, the crash dump ones) and
//  start-up ones. Out of memory / stack overflow / thread abort are never held back, and the same error 600+ times in a
//  minute (the game stuck in it) is let through as before.
//  Only on players' games (the server keeps its own behaviour). Studio rule "safetyNet" (العالم) switched off ->
//  errors pass through as before (the hooks stay, they just let go).
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class SafetyNet
    {
        public const string Version = "2";

        static readonly HashSet<string> skip = new HashSet<string>(StringComparer.Ordinal)
        {
            "Module_MBThrowException", "Module_OnDumpCreated", "Module_OnDumpCreationStarted", "CrashInformationCollector_CollectInformation",
            "Initialize", "get_Delegates", "set_Delegates", "Module_Initialize", "EngineController_Initialize",
                    };

        static readonly object gate = new object();
        static readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        static readonly List<string> fresh = new List<string>();
        static int total;
        public static string Report;   // taken by Battle.ClientTick into the 10 s report

        static bool PlayersGame()
        {
            try
            {
                var loc = typeof(SafetyNet).Assembly.Location ?? "";
                if (loc.IndexOf("_Server", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                if (loc.IndexOf("_Client", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                var pn = System.Diagnostics.Process.GetCurrentProcess().ProcessName ?? "";
                return pn.StartsWith("Bannerlord", StringComparison.OrdinalIgnoreCase) && pn.IndexOf("Server", StringComparison.OrdinalIgnoreCase) < 0;
            }
            catch { return false; }
        }

        public static int TryPatch(Harmony h)
        {
            if (!PlayersGame()) { Log.W("SafetyNet v" + Version + ": not on the server (players' games only)"); return 1; }
            try { SpawnFix.TryPatch(h); } catch (Exception e) { Log.W("SpawnFix: " + e.Message); }   // players' games only, too
            try { ModuleCheck.Run(); } catch (Exception e) { Log.W("ModuleCheck: " + e.Message); }   // did the game load every mod (read only)
            try { FairHits.TryPatch(h); } catch (Exception e) { Log.W("FairHits: " + e.Message); }   // tournaments: hits from afar (FairHits.cs)
            // v2 (13/12): joining crashed 3 times today in the loading screen: MobileParty.CheckAiForMapChangeAndUpdateIfNeeded
            // threw for ONE party of the save (a party whose AI target is missing on this PC) on every frame, so the load never
            // finished and the flood guard let the game die. Now that one party is caught, told to hold where it is (the
            // server moves it again a moment later) and the load goes on to the next party.
            try
            {
                var mpT = typeof(TaleWorlds.CampaignSystem.Party.MobileParty);
                var mc = mpT.GetMethod("CheckAiForMapChangeAndUpdateIfNeeded", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (mc != null) { h.Patch(mc, null, null, null, new HarmonyMethod(typeof(SafetyNet).GetMethod("MapCheckFin", BindingFlags.Static | BindingFlags.Public))); Log.W("SafetyNet: party map check guarded (joins no longer die on one broken party)"); }
            }
            catch (Exception e) { Log.W("SafetyNet map check: " + (e.InnerException ?? e).Message); }
            try
            {
                var fin = new HarmonyMethod(typeof(SafetyNet).GetMethod("Fin", BindingFlags.Static | BindingFlags.Public));
                int n = 0, failed = 0; var doors = new List<string>();
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var an = asm.GetName().Name ?? "";
                    if (!an.StartsWith("TaleWorlds", StringComparison.Ordinal) && !an.StartsWith("SandBox", StringComparison.Ordinal) && !an.StartsWith("StoryMode", StringComparison.Ordinal) && !an.StartsWith("NavalDLC", StringComparison.Ordinal)) continue;
                    var types = new List<Type>();
                    if (an == "TaleWorlds.DotNet") { var mt = asm.GetType("TaleWorlds.DotNet.Managed"); if (mt != null) types.Add(mt); }
                    if (an.EndsWith(".AutoGenerated", StringComparison.Ordinal))
                    {
                        Type[] all;
                        try { all = asm.GetTypes(); } catch (ReflectionTypeLoadException le) { all = le.Types; }
                        foreach (var t in all) if (t != null && t.Namespace == "ManagedCallbacks" && t.Name.EndsWith("CallbacksGenerated", StringComparison.Ordinal)) types.Add(t);
                    }
                    foreach (var t in types)
                    {
                        int here = 0;
                        foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        {
                            if (m.IsAbstract || m.IsGenericMethodDefinition || m.ContainsGenericParameters || m.IsSpecialName || skip.Contains(m.Name)) continue;
                            // start-up / shutdown doors (ran before we load, or the game is closing anyway)
                            if (m.Name.StartsWith("CoreManaged_", StringComparison.Ordinal) || m.Name.StartsWith("EngineManaged_", StringComparison.Ordinal) || (m.Name.StartsWith("Module_Create", StringComparison.Ordinal) && m.Name.EndsWith("ForNative", StringComparison.Ordinal)) || m.Name == "Module_LoadSingleModule") continue;
                            if (t.Name == "Managed" && m.Name != "ApplicationTick" && m.Name != "ApplicationTickLight") continue;
                            try { h.Patch(m, null, null, null, fin); n++; here++; }
                            catch (Exception e) { failed++; if (failed <= 3) Log.W("SafetyNet: could not guard " + t.Name + "." + m.Name + ": " + (e.InnerException ?? e).Message); }
                        }
                        if (here > 0) doors.Add(t.Name + " x" + here);
                    }
                }
                if (n == 0) { Log.W("SafetyNet: found no engine callbacks to guard (game files changed?), OFF"); return -1; }
                Log.W("SafetyNet v" + Version + ": " + n + " engine doors guarded (" + string.Join(", ", doors.ToArray()) + ")" + (failed > 0 ? ", " + failed + " could not be" : ""));
                return 1;
            }
            catch (Exception e) { Log.W("SafetyNet setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static readonly HashSet<string> mapCheckSeen = new HashSet<string>(StringComparer.Ordinal);
        public static Exception MapCheckFin(Exception __exception, TaleWorlds.CampaignSystem.Party.MobileParty __instance)
        {
            if (__exception == null) return null;
            if (Battle.ServerMode) return __exception;
            if (__exception is OutOfMemoryException || __exception is StackOverflowException || __exception is System.Threading.ThreadAbortException) return __exception;
            try { if (GameRules.Off("safetyNet")) return __exception; } catch { }
            // Do not issue an AI hold to the local or a known Coop player, or when the party's identity is unknown.
            // Use the normal flood-limited safety net for those cases instead.
            try
            {
                if (__instance == null || __instance.IsMainParty || __instance.LeaderHero == null ||
                    HeroGuard.IsRealPlayer(__instance.LeaderHero) || GameRules.IsPlayer(__instance.LeaderHero)) return Fin(__exception);
            }
            catch { return Fin(__exception); }
            string id = "?";
            try { id = __instance.StringId; } catch { }
            try { __instance.SetMoveModeHold(); } catch { return Fin(__exception); }
            bool first; lock (gate) first = mapCheckSeen.Add(id);
            if (first)
            {
                Log.W("SafetyNet: party " + id + " broke the map check (" + __exception.GetType().Name + "): held in place, the game goes on");
                try { CrashReport.Note("SafetyNet held map check for party " + id + ": " + __exception.GetType().Name + " @ " + FirstFrame(__exception)); } catch { }
                lock (gate) if (Report == null) Report = "v2: map check broke for party " + id + " (" + __exception.GetType().Name + " @ " + FirstFrame(__exception) + "), held";
            }
            return null;
        }

        // Harmony finalizer on every door
        // (no __originalMethod: Harmony would look it up on EVERY call, and some doors are called thousands of times a
        //  frame; the door's name is read from the error's stack, only when there is an error)
        public static Exception Fin(Exception __exception)
        {
            if (__exception == null) return null;
            if (__exception is OutOfMemoryException || __exception is StackOverflowException || __exception is System.Threading.ThreadAbortException) return __exception;
            if (Battle.ServerMode) return __exception;   // second guard: never on the server
            try { if (GameRules.Off("safetyNet")) return __exception; } catch { }
            try { if (!Note(Door(__exception), __exception)) return __exception; } catch { }
            return null;   // held at the door: the game goes on
        }

        // the same error on and on (more than 600 times in one minute = the game is stuck in it, not passing a
        // one-off): let it through as before — a game frozen in a loop of errors is worse than the old crash
        const int FloodPerMinute = 600;
        static readonly Dictionary<string, DateTime> windowStart = new Dictionary<string, DateTime>();
        static readonly Dictionary<string, int> windowCount = new Dictionary<string, int>();

        static bool Note(string door, Exception e)
        {
            var inner = e;
            while (inner is TargetInvocationException && inner.InnerException != null) inner = inner.InnerException;
            var where = FirstFrame(inner);
            var key = door + "|" + inner.GetType().Name + "|" + where;
            bool first, flood = false;
            lock (gate)
            {
                var now = DateTime.UtcNow; DateTime ws;
                if (!windowStart.TryGetValue(key, out ws) || (now - ws).TotalSeconds > 60) { windowStart[key] = now; windowCount[key] = 0; }
                int wc; windowCount.TryGetValue(key, out wc); windowCount[key] = ++wc;
                if (wc > FloodPerMinute) flood = true;
            }
            if (flood)
            {
                Log.W("SafetyNet: the same error " + FloodPerMinute + "+ times in a minute (door " + door + ", " + inner.GetType().Name + " @ " + where + "), letting it through as before");
                try { CrashReport.Note("SafetyNet let through (same error " + FloodPerMinute + "+ times/min, door " + door + "): " + inner.GetType().Name + ": " + inner.Message); } catch { }
                return false;
            }
            lock (gate)
            {
                int c; counts.TryGetValue(key, out c);
                first = c == 0;
                counts[key] = c + 1; total++;
                if (first && fresh.Count < 10)
                {
                    var msg = inner.Message ?? ""; if (msg.Length > 200) msg = msg.Substring(0, 200);
                    fresh.Add(inner.GetType().Name + ": " + msg.Replace("\r", " ").Replace("\n", " ") + " | door " + door + " | " + Frames(inner, 8));
                }
                if (Report == null && (fresh.Count > 0))
                {
                    Report = "v" + Version + ": " + string.Join(" || ", fresh.ToArray());
                    fresh.Clear();
                }
            }
            if (first)
            {
                var text = inner.ToString(); if (text.Length > 3000) text = text.Substring(0, 3000);
                Log.W("SafetyNet: held an error that would have closed the game (door " + door + "):\n" + text);
                try { CrashReport.Note("SafetyNet held (door " + door + "): " + inner.GetType().Name + ": " + inner.Message + " @ " + Frames(inner, 8)); } catch { }
            }
            else
            {
                int c; lock (gate) counts.TryGetValue(key, out c);
                if (c == 10 || c == 100 || c == 1000 || c % 10000 == 0)
                    lock (gate) if (Report == null) Report = "v" + Version + ": again x" + c + ": " + inner.GetType().Name + " | door " + door + " | " + where;
            }
            return true;
        }

        // the engine door the error came out of: the outermost "CallbacksGenerated." / "Managed.ApplicationTick" frame
        static string Door(Exception e)
        {
            string door = "?";
            foreach (var line in (e.StackTrace ?? "").Split('\n'))
            {
                var l = line.Trim();
                int i = l.IndexOf("CallbacksGenerated.", StringComparison.Ordinal), skip = 19;
                if (i < 0) { i = l.IndexOf("Managed.ApplicationTick", StringComparison.Ordinal); skip = 8; }
                if (i < 0) continue;
                var n = l.Substring(i + skip); var p = n.IndexOf('('); if (p > 0) n = n.Substring(0, p);
                var q = n.IndexOf("_Patch", StringComparison.Ordinal); if (q > 0) n = n.Substring(0, q);
                door = n.Trim();
            }
            return door;
        }

        static string FirstFrame(Exception e)
        {
            var st = e.StackTrace ?? "";
            foreach (var line in st.Split('\n'))
            {
                var l = line.Trim();
                if (l.StartsWith("at ", StringComparison.Ordinal)) { l = l.Substring(3); var p = l.IndexOf('('); if (p > 0) l = l.Substring(0, p); return l.Length > 160 ? l.Substring(0, 160) : l; }
            }
            return "?";
        }
        static string Frames(Exception e, int max)
        {
            var sb = new StringBuilder(); int n = 0;
            foreach (var line in (e.StackTrace ?? "").Split('\n'))
            {
                var l = line.Trim();
                if (!l.StartsWith("at ", StringComparison.Ordinal)) continue;
                l = l.Substring(3); var p = l.IndexOf('('); if (p > 0) l = l.Substring(0, p);
                if (sb.Length > 0) sb.Append(" <- ");
                sb.Append(l);
                if (++n >= max) break;
            }
            return sb.ToString();
        }
    }
}

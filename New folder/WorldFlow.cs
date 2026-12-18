// ============================================================================================================
//  WorldFlow.cs (v1, 08/12/2026) — a player joining must not stop the world for everybody.
//
//  Coop's server pauses the campaign clock for ALL players while one joining (or slow) game is catching up
//  ("N clients are catching up. Pausing..."), until that game's queue drops below Coop's resume line. With the rule
//  "joinNoPause" on (Studio: قواعد اللعب ← العالم), that pause is limited:
//    maxPauseSeconds = 0   → the world never pauses for catching-up; the joining game catches up while time runs
//    maxPauseSeconds = N   → at most N seconds of pause, then time runs again, and no new catch-up pause for
//                            cooldownSeconds (default 120 s)
//  Coop's own safety limits for a joining game (queue size, bytes, timeouts) are not touched.
//  Server only; one Harmony prefix on Coop.Core OverloadedPeerManager.PauseTime and one postfix on
//  CheckForOverloadedPeers. Logs every skipped/ended pause (at most once per 10 s).
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class WorldFlow
    {
        public const string Version = "1";
        static FieldInfo fCached, fLease, fStarted;
        static MethodInfo mResume;
        static DateTime noPauseUntil = DateTime.MinValue, lastLog = DateTime.MinValue;
        static int skipped, cut;

        public static int TryPatch(Harmony h)
        {
            try
            {
                var t = Battle.FindType("Coop.Core", "Coop.Core.Server.Services.Time.OverloadedPeerManager");
                if (t == null) return 0;   // not loaded yet (or a player's game): try again later
                var pause = AccessTools.Method(t, "PauseTime");
                var check = AccessTools.Method(t, "CheckForOverloadedPeers", new[] { typeof(DateTime) });
                fCached = AccessTools.Field(t, "cachedOverloadedPeers");
                fLease = AccessTools.Field(t, "automaticPauseLease");
                fStarted = AccessTools.Field(t, "pauseStartedUtc");
                mResume = AccessTools.Method(t, "ResumeTime", new[] { typeof(DateTime) });
                if (pause == null || check == null || fCached == null || fLease == null || fStarted == null || mResume == null)
                { Log.W("WorldFlow: Coop's catch-up pause code was not found, joinNoPause OFF"); return -1; }
                h.Patch(pause, new HarmonyMethod(typeof(WorldFlow).GetMethod("PausePre", BindingFlags.Static | BindingFlags.Public)));
                h.Patch(check, null, new HarmonyMethod(typeof(WorldFlow).GetMethod("CheckPost", BindingFlags.Static | BindingFlags.Public)));
                Log.W("WorldFlow v" + Version + ": ready (catch-up pause limited by the rule joinNoPause)");
                return 2;
            }
            catch (Exception e) { Log.W("WorldFlow setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static void Note(string what)
        {
            if ((DateTime.UtcNow - lastLog).TotalSeconds < 10) return;
            lastLog = DateTime.UtcNow;
            Log.W("WorldFlow: " + what + " (skipped " + skipped + ", cut short " + cut + " so far)");
        }

        // true = Coop pauses as before; false = no pause
        public static bool PausePre(object __instance, object __0)
        {
            try
            {
                var r = GameRules.Active("joinNoPause");
                if (r == null) return true;
                var max = Mj.N(r, "maxPauseSeconds", 0);
                if (max > 0 && DateTime.UtcNow >= noPauseUntil) return true;
                // no pause: forget the slow peers so Coop does not refuse time changes because of them
                fCached.SetValue(__instance, Array.CreateInstance(fCached.FieldType.GetElementType(), 0));
                skipped++;
                var peers = __0 as Array;
                Note("world kept running while " + (peers == null ? "?" : peers.Length.ToString()) + " game(s) catch up");
                return false;
            }
            catch (Exception e) { Log.W("WorldFlow pause: " + e.Message); return true; }
        }

        public static void CheckPost(object __instance, DateTime __0)
        {
            try
            {
                if (fLease.GetValue(__instance) == null) return;
                var r = GameRules.Active("joinNoPause");
                if (r == null) return;
                var max = Mj.N(r, "maxPauseSeconds", 0);
                var started = (DateTime)fStarted.GetValue(__instance);
                if ((__0 - started).TotalSeconds < Math.Max(0, max)) return;
                fCached.SetValue(__instance, Array.CreateInstance(fCached.FieldType.GetElementType(), 0));
                mResume.Invoke(__instance, new object[] { __0 });
                if (fLease.GetValue(__instance) != null) return;   // Coop could not release it (another pause holds time)
                var cool = Mj.N(r, "cooldownSeconds", 120);
                noPauseUntil = DateTime.UtcNow.AddSeconds(Math.Max(0, cool));
                cut++;
                Note("catch-up pause ended after " + Math.Round((__0 - started).TotalSeconds) + " s, the world runs again");
            }
            catch (Exception e) { Log.W("WorldFlow check: " + (e.InnerException ?? e).Message); }
        }
    }
}

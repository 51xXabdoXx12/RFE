// ============================================================================================================
//  SaveWatch.cs (v1, 17/12/2026) — server: what every server stall is, and saves that do not stack.
//
//  Measured 17/12: the server stops 3.3-4.8 s on every join and on every save. A join is not paused for the world any
//  more (JoinSync / WorldFlow), but Coop still takes a FULL save of the world in memory for the joining game
//  (TransferSaveState -> SaveInterface.SaveCurrentGame()): Bannerlord can only load a complete world, so that save
//  cannot be "only what is near the player". The 10-minute autosave (DedicatedServer, server-config autosaveMinutes)
//  and the "save after event" console saves cost the same. Two of them a minute apart = two stalls a minute apart.
//
//  What it does:
//  1. Times every join save (SaveCurrentGame(), in memory) and every save to disk (DedicatedServer's save, used by
//     the autosave and by the console "save"), and tells PerfFrame what a stall was ("join save", "save to disk").
//  2. Saves do not stack: after a save to disk, the next autosave is counted from it (a fresh save exists, the
//     world is no less safe); after a join save, an autosave due within "gapMinutes" (default 3) waits until
//     gapMinutes after the join save. The autosave still comes at most autosaveMinutes + gapMinutes apart.
//  Studio rule "saveSpacing" (السيرفر والصيانة): gapMinutes. Off -> timing only, the autosave is not moved.
//  Server only. If DedicatedServer's autosave clock is not found (another build), only the timing works.
// ============================================================================================================
using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class SaveWatch
    {
        public const string Version = "1";
        static bool patched;
        static FieldInfo fNext, fEvery;   // DedicatedServer.CoopServerHost: next autosave time (DateTime), interval (TimeSpan)
        static DateTime lastJoinEnd = DateTime.MinValue, lastDiskEnd = DateTime.MinValue;
        static double lastJoinMs, lastDiskMs;
        static int joins, disks, moved; static double joinMsSum, joinMsMax, diskMsSum, diskMsMax;

        public static void ServerPatch(Harmony h)
        {
            if (patched) return; patched = true;
            int n = 0;
            try
            {
                var si = AccessTools.TypeByName("GameInterface.Services.Heroes.Interfaces.SaveInterface");
                var m = si == null ? null : AccessTools.Method(si, "SaveCurrentGame", Type.EmptyTypes);
                if (m != null) { h.Patch(m, new HarmonyMethod(typeof(SaveWatch).GetMethod("Pre")), new HarmonyMethod(typeof(SaveWatch).GetMethod("JoinPost"))); n++; }
            }
            catch (Exception e) { Log.W("SaveWatch join: " + (e.InnerException ?? e).Message); }
            try
            {
                var host = AccessTools.TypeByName("DedicatedServer.CoopServerHost");
                if (host != null)
                {
                    const BindingFlags sf = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
                    var save = host.GetMethods(sf).FirstOrDefault(x => x.ReturnType == typeof(bool) && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == typeof(string)
                        && x.GetMethodBody() != null && x.GetMethodBody().LocalVariables.Any(v => v.LocalType.Name == "SaveHandler"));
                    if (save != null) { h.Patch(save, new HarmonyMethod(typeof(SaveWatch).GetMethod("Pre")), new HarmonyMethod(typeof(SaveWatch).GetMethod("DiskPost"))); n++; }
                    var dts = host.GetFields(sf).Where(x => x.FieldType == typeof(DateTime) && !x.IsLiteral && !x.IsInitOnly).ToList();
                    var tss = host.GetFields(sf).Where(x => x.FieldType == typeof(TimeSpan) && !x.IsLiteral && !x.IsInitOnly).ToList();
                    if (dts.Count == 1 && tss.Count == 1) { fNext = dts[0]; fEvery = tss[0]; }
                }
            }
            catch (Exception e) { Log.W("SaveWatch disk: " + (e.InnerException ?? e).Message); }
            Log.W("SaveWatch v" + Version + ": " + n + " of 2 save points timed" + (fNext != null ? ", autosave clock found (saves do not stack)" : ", autosave clock NOT found (timing only)"));
        }

        public static void Pre(out long __state) { __state = System.Diagnostics.Stopwatch.GetTimestamp(); }
        static double Ms(long t0) { return (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }

        public static void JoinPost(long __state)
        {
            try
            {
                var ms = Ms(__state);
                lastJoinEnd = DateTime.UtcNow; lastJoinMs = ms; joins++; joinMsSum += ms; if (ms > joinMsMax) joinMsMax = ms;
                Log.W("SaveWatch: save for a joining player took " + ms.ToString("0", CultureInfo.InvariantCulture) + " ms");
                var r = GameRules.Active("saveSpacing");
                if (r == null || fNext == null) return;
                double gap = Math.Max(0, Math.Min(15, Mj.N(r, "gapMinutes", 3)));
                var next = (DateTime)fNext.GetValue(null);
                var earliest = DateTime.UtcNow.AddMinutes(gap);
                if (next < earliest && next > DateTime.UtcNow.AddSeconds(-30))
                {
                    fNext.SetValue(null, earliest); moved++;
                    Log.W("SaveWatch: the autosave due in " + Math.Max(0, (next - DateTime.UtcNow).TotalSeconds).ToString("0", CultureInfo.InvariantCulture) + " s waits " + gap.ToString("0.#", CultureInfo.InvariantCulture) + " min after this join (no second stall right after it)");
                }
            }
            catch { }
        }

        public static void DiskPost(long __state, bool __result)
        {
            try
            {
                var ms = Ms(__state);
                lastDiskEnd = DateTime.UtcNow; lastDiskMs = ms; disks++; diskMsSum += ms; if (ms > diskMsMax) diskMsMax = ms;
                Log.W("SaveWatch: save to disk " + (__result ? "done" : "FAILED") + " in " + ms.ToString("0", CultureInfo.InvariantCulture) + " ms");
                if (!__result || GameRules.Active("saveSpacing") == null || fNext == null || fEvery == null) return;
                var every = (TimeSpan)fEvery.GetValue(null);
                if (every.TotalMinutes < 1) return;
                var next = (DateTime)fNext.GetValue(null);
                var want = DateTime.UtcNow + every;
                if (next < want) fNext.SetValue(null, want);   // a fresh save exists: the next autosave counts from it
            }
            catch { }
        }

        // what a server stall that just ended was (for PerfFrame)
        public static string Cause()
        {
            var now = DateTime.UtcNow;
            if ((now - lastJoinEnd).TotalSeconds < 2) return " (join save " + lastJoinMs.ToString("0", CultureInfo.InvariantCulture) + " ms)";
            if ((now - lastDiskEnd).TotalSeconds < 2) return " (save to disk " + lastDiskMs.ToString("0", CultureInfo.InvariantCulture) + " ms)";
            return "";
        }

        public static string Summary()
        {
            if (joins + disks == 0) return "";
            return "join saves " + joins + (joins > 0 ? " (avg " + (joinMsSum / joins).ToString("0", CultureInfo.InvariantCulture) + " ms, max " + joinMsMax.ToString("0", CultureInfo.InvariantCulture) + " ms)" : "")
                + ", saves to disk " + disks + (disks > 0 ? " (avg " + (diskMsSum / disks).ToString("0", CultureInfo.InvariantCulture) + " ms, max " + diskMsMax.ToString("0", CultureInfo.InvariantCulture) + " ms)" : "")
                + ", autosaves moved after a join " + moved;
        }
    }
}

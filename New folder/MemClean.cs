// ============================================================================================================
//  MemClean.cs (v1, 17/12/2026) — players' games: what the memory is, and the last battle's leftovers freed at once.
//
//  Measured 17/12: games reach 5-7.8 GB (Windows "working set") on PCs with 31 GB, 2-2.8 GB on a PC with 8 GB, and the
//  freeze on the map right after a battle grows with the session (12/12 audit). The one number did not say how much is
//  the game's code (C#) and how much the engine (textures, models, the battle scene).
//  Bannerlord frees the last battle's engine resources only when the NEXT battle loads (Utilities.
//  ClearOldResourcesAndObjects, called by MissionState before every mission), so a whole battle scene can stay in
//  memory for as long as the player is on the map.
//
//  What it does (players' games only):
//  1. Every 10-second report says: the game's memory, the code heap, the engine's estimate of the graphics memory,
//     and the number of full code cleanups (GC gen 2) so far.
//  2. When a battle (or any mission) closes — inside the loading screen back to the map — it calls the game's own
//     cleanup (the same function the game calls before every battle), and one full compacting cleanup of the code
//     heap. Nothing the game still uses is touched (the engine frees only resources nobody holds any more; the code
//     cleanup frees only objects nothing points to). Measured: before/after, how long it took. The server logs one
//     line per battle ("Memory[player]: ..."), with the code heap after each battle of this session, so a real leak
//     (a code heap that grows battle after battle and never comes back) shows itself.
//  Studio rule "memoryClean" (السيرفر والصيانة): engine (the game's cleanup), compact (the code heap). Off -> report
//  only.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class MemClean
    {
        public const string Version = "1";
        static bool patched;
        static MethodInfo mClear, mGpu;
        static readonly List<long> heapAfter = new List<long>();
        public static string Report;
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public static void TryPatch(Harmony h)
        {
            if (patched) return; patched = true;
            try
            {
                var u = AccessTools.TypeByName("TaleWorlds.Engine.Utilities");
                if (u != null)
                {
                    mClear = AccessTools.Method(u, "ClearOldResourcesAndObjects", Type.EmptyTypes);
                    mGpu = AccessTools.Method(u, "GetCurrentEstimatedGPUMemoryCostMB", Type.EmptyTypes);
                }
                var ms = AccessTools.TypeByName("TaleWorlds.MountAndBlade.MissionState");
                var fin = ms == null ? null : AccessTools.Method(ms, "OnFinalize");
                if (fin == null) { Log.W("MemClean v" + Version + ": the mission's end was not found — report only"); return; }
                h.Patch(fin, null, new HarmonyMethod(typeof(MemClean).GetMethod("FinPost")));
                Log.W("MemClean v" + Version + ": on (the last battle's leftovers are freed in the loading screen back to the map" + (mClear == null ? "; the game's cleanup NOT found, code heap only" : "") + ")");
            }
            catch (Exception e) { Log.W("MemClean: " + (e.InnerException ?? e).Message); }
        }

        static long Mb(long b) { return b / (1024 * 1024); }
        static long Ws() { try { return Mb(System.Diagnostics.Process.GetCurrentProcess().WorkingSet64); } catch { return 0; } }
        static long Gpu() { try { return mGpu == null ? -1 : Convert.ToInt64(mGpu.Invoke(null, null)); } catch { return -1; } }

        // the mission's state is closing (loading screen back to the map): free what the battle left
        public static void FinPost()
        {
            try
            {
                var r = GameRules.Active("memoryClean");
                long ws0 = Ws(), heap0 = Mb(GC.GetTotalMemory(false));
                var t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                bool engine = false, compact = false;
                if (r != null)
                {
                    if (Mj.B(r, "engine", true) && mClear != null) { try { mClear.Invoke(null, null); engine = true; } catch { } }
                    if (Mj.B(r, "compact", true))
                    {
                        try { GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce; } catch { }
                        GC.Collect(2, GCCollectionMode.Forced, true, true);
                        compact = true;
                    }
                }
                var ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                long ws1 = Ws(), heap1 = Mb(GC.GetTotalMemory(false));
                lock (heapAfter) { heapAfter.Add(heap1); if (heapAfter.Count > 12) heapAfter.RemoveAt(0); }
                string trail; lock (heapAfter) trail = string.Join(", ", heapAfter.Select(x => (x / 1024.0).ToString("0.00", IC)).ToArray());
                Report = "mission closed: game " + (ws0 / 1024.0).ToString("0.0", IC) + " -> " + (ws1 / 1024.0).ToString("0.0", IC) + " GB, code heap "
                    + (heap0 / 1024.0).ToString("0.00", IC) + " -> " + (heap1 / 1024.0).ToString("0.00", IC) + " GB"
                    + (engine || compact ? ", cleanup " + (engine ? "game+" : "") + (compact ? "heap " : "") + ms.ToString("0", IC) + " ms" : ", cleanup off")
                    + "; code heap after each mission: " + trail + " GB";
            }
            catch { }
        }

        // every 10-second report (Battle.ClientTick, main thread)
        public static void Fill(Dictionary<string, object> d)
        {
            try
            {
                d["heapMb"] = Mb(GC.GetTotalMemory(false));
                d["gc2"] = GC.CollectionCount(2);
                var g = Gpu(); if (g >= 0) d["gpuMb"] = g;
                var rep = Report; if (rep != null) { d["memClean"] = rep; Report = null; }
            }
            catch { }
        }
    }
}

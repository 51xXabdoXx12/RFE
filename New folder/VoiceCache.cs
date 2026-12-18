// ============================================================================================================
//  VoiceCache.cs (v1, 17/12/2026) — players' games: Coop's battle order voices are made once, not at every battle.
//
//  Measured 17/12 (freeze stacks, Battle.FreezeStack): 25 of the freezes on every player's PC were inside Coop's
//  VanillaOrderVoiceService.LoadVoiceClips (Fmod5Sharp rebuilding every order voice of the game's sound bank to Ogg):
//  4 to 17 s at the start of every battle. Coop makes a new service for every battle (CoopBattleController's
//  constructor -> AgentVoiceHandler.WarmUp) and its Dispose empties the three tables, so the whole bank is decoded
//  again every battle.
//
//  What it does: after the first battle of the session has loaded the voices, a copy of its three tables (voice ->
//  mapping, sample -> mappings, sample -> audio bytes) is kept. Every later battle's service gets them filled from
//  that copy and Coop's loader is skipped. The audio bytes are only read; the tables of each battle are its own (its
//  Dispose clears its tables, not the kept copy). If anything does not match (another Coop build), Coop loads as
//  before.
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class VoiceCache
    {
        public const string Version = "1";
        static bool patched; static int tries; static DateTime nextTry = DateTime.MinValue; static Harmony harm;
        // players' games: called from SafetyNet and then from the client tick until Coop's Missions is loaded
        public static void Retry()
        {
            if (patched || harm == null || tries > 30 || DateTime.UtcNow < nextTry) return;
            nextTry = DateTime.UtcNow.AddSeconds(10); tries++;
            TryPatch(harm);
        }
        static FieldInfo fVoice, fSample, fAudio;
        static readonly object gate = new object();
        static List<DictionaryEntry> keptVoice, keptSample, keptAudio;
        public static int Reused, Loaded;
        public static double FirstLoadMs;

        public static void TryPatch(Harmony h)
        {
            if (patched) return;
            harm = h;
            var t = AccessTools.TypeByName("Missions.Agents.Voice.VanillaOrderVoiceService");
            if (t == null) return;   // Coop's Missions not loaded yet: try again later
            patched = true;
            try
            {
                fVoice = AccessTools.Field(t, "entriesByVoice");
                fSample = AccessTools.Field(t, "entriesBySample");
                fAudio = AccessTools.Field(t, "audioBySample");
                var m = AccessTools.Method(t, "LoadVoiceClips");
                if (m == null || fVoice == null || fSample == null || fAudio == null) { Log.W("VoiceCache v" + Version + ": Coop's voice loader not as expected — Coop loads as before"); return; }
                h.Patch(m, new HarmonyMethod(typeof(VoiceCache).GetMethod("Pre")), new HarmonyMethod(typeof(VoiceCache).GetMethod("Post")));
                Log.W("VoiceCache v" + Version + ": on (battle order voices made once a session, not at every battle)");
            }
            catch (Exception e) { Log.W("VoiceCache: " + (e.InnerException ?? e).Message); }
        }

        static List<DictionaryEntry> Copy(object dict)
        {
            var d = dict as IDictionary; if (d == null) return null;
            var l = new List<DictionaryEntry>(d.Count);
            foreach (DictionaryEntry e in d) l.Add(e);
            return l;
        }
        static bool Fill(object dict, List<DictionaryEntry> from)
        {
            var d = dict as IDictionary; if (d == null || from == null) return false;
            d.Clear();
            foreach (var e in from) d[e.Key] = e.Value;
            return true;
        }

        public static bool Pre(object __instance, out long __state)
        {
            __state = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                lock (gate)
                {
                    if (keptAudio == null || keptAudio.Count == 0) return true;
                    // the sample lists are shared read-only between battles; each battle's own tables are new dictionaries
                    if (Fill(fVoice.GetValue(__instance), keptVoice) && Fill(fSample.GetValue(__instance), keptSample) && Fill(fAudio.GetValue(__instance), keptAudio))
                    {
                        Reused++; __state = 0;
                        return false;
                    }
                }
            }
            catch { }
            return true;
        }

        public static void Post(object __instance, long __state)
        {
            if (__state == 0) return;   // filled from the kept copy
            try
            {
                var ms = (System.Diagnostics.Stopwatch.GetTimestamp() - __state) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                var a = Copy(fAudio.GetValue(__instance));
                if (a == null || a.Count == 0) return;   // Coop's load failed: nothing kept, the next battle tries again
                lock (gate)
                {
                    keptVoice = Copy(fVoice.GetValue(__instance));
                    keptSample = Copy(fSample.GetValue(__instance));
                    keptAudio = a;
                }
                Loaded++; FirstLoadMs = ms;
                Log.W("VoiceCache: Coop made " + a.Count + " order voices in " + ms.ToString("0") + " ms; the next battles reuse them");
            }
            catch { }
        }

        public static string Status() { return "VoiceCache: made " + Loaded + "x (" + FirstLoadMs.ToString("0") + " ms), reused in " + Reused + " battle(s)"; }
    }
}

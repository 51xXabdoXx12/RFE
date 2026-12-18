// ============================================================================================================
//  LogGuard.cs (v1, 17/12/2026) — no single message can flood aurelion.log again.
//
//  Why: 17/12 a mistake in OwnerSync threw on every server frame and Log.W wrote it every time: 11,240 lines in 5
//  minutes, the server writing to disk dozens of times a second, the log rotated every 5 minutes, and the first
//  2 hours of the day's log were rotated away. Whatever the bug, the log must not do that.
//
//  What it does (server and players' games): a prefix on Log.W. Lines are grouped by their text with the numbers
//  taken out; each group may write 20 lines a minute. Past that its lines are counted, not written, and once a
//  minute one line says "LogGuard: N similar lines held back in the last minute: <one of them>". HealthWatch reads
//  the count (a flood is an alert of its own).
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class LogGuard
    {
        public const string Version = "1";
        const int PerMinute = 20;
        static bool done;
        [ThreadStatic] static bool inside;
        static readonly object gate = new object();
        static readonly Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
        static readonly Dictionary<string, int> held = new Dictionary<string, int>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> sample = new Dictionary<string, string>(StringComparer.Ordinal);
        static DateTime windowEnd = DateTime.UtcNow.AddMinutes(1);
        public static int HeldLastMinute, HeldTotal;
        public static string WorstLastMinute = "";

        public static void Install()
        {
            if (done) return; done = true;
            try
            {
                var m = AccessTools.Method(typeof(Log), "W", new[] { typeof(string) });
                if (m == null) return;
                new Harmony("aurelion.logguard").Patch(m, new HarmonyMethod(typeof(LogGuard).GetMethod("Pre")));
                Log.W("LogGuard v" + Version + ": on (a message repeated more than " + PerMinute + " times a minute is counted, not written)");
            }
            catch (Exception e) { try { Log.W("LogGuard: " + (e.InnerException ?? e).Message); } catch { } }
        }

        static string Key(string m)
        {
            int n = Math.Min(m.Length, 90);
            var sb = new StringBuilder(n);
            for (int i = 0; i < n; i++) { char c = m[i]; if (c < '0' || c > '9') sb.Append(c); }
            return sb.ToString();
        }

        public static bool Pre(string m)
        {
            if (inside || m == null) return true;
            try { HealthWatch.See(m); } catch { }   // the watch sees every line, also the ones held back
            List<string> flush = null;
            bool write = true;
            lock (gate)
            {
                var now = DateTime.UtcNow;
                if (now >= windowEnd)
                {
                    int total = 0; string worst = ""; int worstN = 0;
                    foreach (var kv in held)
                    {
                        if (kv.Value <= 0) continue;
                        total += kv.Value;
                        if (flush == null) flush = new List<string>();
                        string s; sample.TryGetValue(kv.Key, out s);
                        flush.Add("LogGuard: " + kv.Value + " similar lines held back in the last minute: " + (s != null && s.Length > 200 ? s.Substring(0, 200) : s));
                        if (kv.Value > worstN) { worstN = kv.Value; worst = s ?? ""; }
                    }
                    HeldLastMinute = total; WorstLastMinute = worst.Length > 200 ? worst.Substring(0, 200) : worst;
                    counts.Clear(); held.Clear(); sample.Clear();
                    windowEnd = now.AddMinutes(1);
                }
                var k = Key(m);
                int c; counts.TryGetValue(k, out c); counts[k] = ++c;
                if (c > PerMinute)
                {
                    int h; held.TryGetValue(k, out h); held[k] = h + 1;
                    if (!sample.ContainsKey(k)) sample[k] = m;
                    HeldTotal++;
                    write = false;
                }
                if (counts.Count > 5000) counts.Clear();   // memory bound
            }
            if (flush != null)
            {
                inside = true;
                try { foreach (var l in flush) { try { HealthWatch.See(l); } catch { } Log.W(l); } } catch { }
                finally { inside = false; }
            }
            return write;
        }
    }
}

// ============================================================================================================
//  HealthWatch.cs (v1, 17/12/2026) — "Aurelion Watch": the server watches itself and every player's game, all the
//  time, and says at once what is wrong, why, and what fixes it.
//
//  Ahmed 17/12: "can we put something that watches the server from every side — battles and everything — so we
//  catch these problems fast and know their root cause and root fix?"
//
//  How: everything the server and the players' games report already ends in aurelion.log through Log.W (server
//  stalls, crash reports, freezes and their stacks, stuck screens, frozen soldiers, stragglers, jitter, Coop object
//  misses, our own errors, memory after each battle, saves, floods). LogGuard sees every line before it is written
//  (even the ones it holds back), and hands it here. Each line is sorted into a kind (a small table of prefixes);
//  freeze stacks are matched against a table of KNOWN CAUSES, each with its root cause and its fix.
//  Nothing in the game is touched: it only reads lines and writes two files.
//
//  Output (server, C:\ProgramData\Aurelion\Admin):
//  - state\health.json, every minute: per kind the count in the last 10 and 60 minutes and the last example; server
//    stalls with their causes; crashes by player and cause; freezes by known cause; frozen soldiers by PC; memory
//    trail per player; the alerts of the last 6 hours.
//  - health-alerts.log: one block per alert — what, how much, the evidence (log lines), the known cause and fix.
//    Alerts repeat at most every 15 minutes per key. Also one line in aurelion.log: "HealthWatch ALERT ...".
//  Alerts (thresholds in the Studio rule "healthWatch", السيرفر والصيانة):
//   server stall >= 5 s that is not a save | log flood | each crash (with the player's last freeze and cause) |
//   3+ crashes in 30 min | soldiers of one PC frozen (that PC froze or dropped) | a battle that could not end |
//   the same known freeze cause 5+ times in 30 min | an UNKNOWN freeze place 3+ times (new signature to study) |
//   stuck screens 3+ in 30 min | Coop object misses 200+ in 10 min | our code's errors 5+ of one kind in 10 min |
//   a player's code heap growing battle after battle (a leak) | troops jittering 20+ times in 10 min in one battle.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Aurelion.Core
{
    public static class HealthWatch
    {
        public const string Version = "1";
        public static volatile bool Enabled;   // server only (AdminHost sets it)
        static readonly object gate = new object();
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        // ---- known causes: a piece of the freeze stack -> what it is and what fixes it --------------------------
        class Known { public string Key, Match, Cause, Fix; }
        static readonly Known[] known =
        {
            new Known { Key = "coop-voices", Match = "VanillaOrderVoiceService|Fmod5Sharp|OggVorbisEncoder", Cause = "Coop rebuilds every battle order voice from the sound bank at the start of each battle", Fix = "VoiceCache (17/12) keeps them after the first battle; if this still shows, VoiceCache is not on in that game (old build or Coop changed)" },
            new Known { Key = "battle-start-wait", Match = "BattleStartCoordinator.RequestBlocking", Cause = "the game waits for the server to start the battle (the server was busy: a save, a join, or a stall)", Fix = "look at the server stalls at the same minute; saves are spaced by saveSpacing" },
            new Known { Key = "preload-characters", Match = "PreloadHelper.PreloadCharacters|PreloadMeshesAndPhysics", Cause = "the game loads the models of every soldier of the battle (Bannerlord's own loading)", Fix = "normal, longer on weak PCs / big battles; a smaller battle size shortens it" },
            new Known { Key = "map-scene", Match = "MapScreen.HandleIfSceneIsReady", Cause = "the map scene loads again after a battle (Bannerlord)", Fix = "PC with little RAM (8 GB): normal; nothing on the server side" },
            new Known { Key = "item-models", Match = "GetMultiMeshCopy|MetaMesh.CreateCopyFromName|ItemObjectViewExtensions", Cause = "item models loaded for the inventory / trade screen (Bannerlord)", Fix = "normal the first time; if it repeats, the PC is short of memory" },
            new Known { Key = "save-load", Match = "SaveManager|MBSaveLoad|LoadGame", Cause = "loading or saving the world", Fix = "a join: normal; elsewhere: look at the save size (SaveStats)" },
            new Known { Key = "gc", Match = "GC.Collect|GCHeap|MemoryCleanupGC", Cause = "memory cleanup (garbage collection)", Fix = "if often: the code heap grows; see the Memory trail" },
            new Known { Key = "coop-wait", Match = "GameThread.WaitWhilePumping", Cause = "Coop waits on the game thread for an answer", Fix = "look at the server at the same minute" },
            new Known { Key = "file-io", Match = "Win32Native.CreateFile|FileStream.Init", Cause = "the game waits for the disk", Fix = "slow or full disk on that PC" },
        };

        // ---- line kinds ----------------------------------------------------------------------------------------
        class Ev { public DateTime T; public string Line; }
        static readonly Dictionary<string, List<Ev>> kinds = new Dictionary<string, List<Ev>>(StringComparer.Ordinal);
        static readonly Dictionary<string, int> knownCount60 = new Dictionary<string, int>();
        static readonly Dictionary<string, DateTime> alerted = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        static readonly List<string> alertsRecent = new List<string>();
        static readonly Dictionary<string, string> lastFreezeOf = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, List<double>> heapOf = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        static DateTime nextWrite = DateTime.UtcNow.AddMinutes(1);
        static readonly Regex rxStall = new Regex(@"frame stall (\d+) ms", RegexOptions.Compiled);
        static readonly Regex rxWho = new Regex(@"\[([^\]]{1,40})\]", RegexOptions.Compiled);
        static readonly Regex rxFrozenN = new Regex(@"(\d+) soldiers of other PCs frozen", RegexOptions.Compiled);
        static readonly Regex rxFrozenPc = new Regex(@"PC (?:of (?<n>[^:;]{1,40})|\[(?<n>[^\]]{1,60})\]): (?<f>\d+) frozen, (?<m>\d+) moving", RegexOptions.Compiled);
        static readonly Regex rxHeapTrail = new Regex(@"code heap after each mission: ([0-9., ]+) GB", RegexOptions.Compiled);

        static void Add(string kind, string line)
        {
            List<Ev> l; if (!kinds.TryGetValue(kind, out l)) kinds[kind] = l = new List<Ev>();
            l.Add(new Ev { T = DateTime.UtcNow, Line = line.Length > 400 ? line.Substring(0, 400) : line });
            if (l.Count > 3000) l.RemoveRange(0, 1000);
        }
        static int Count(string kind, double minutes)
        {
            List<Ev> l; if (!kinds.TryGetValue(kind, out l)) return 0;
            var cut = DateTime.UtcNow.AddMinutes(-minutes); int n = 0;
            for (int i = l.Count - 1; i >= 0 && l[i].T >= cut; i--) n++;
            return n;
        }
        static List<string> Last(string kind, int n, double minutes)
        {
            var r = new List<string>(); List<Ev> l; if (!kinds.TryGetValue(kind, out l)) return r;
            var cut = DateTime.UtcNow.AddMinutes(-minutes);
            for (int i = l.Count - 1; i >= 0 && r.Count < n && l[i].T >= cut; i--) r.Add(l[i].Line);
            return r;
        }
        static string Who(string m) { var x = rxWho.Match(m); return x.Success ? x.Groups[1].Value : "?"; }
        static Known Match(string stack)
        {
            foreach (var k in known) foreach (var p in k.Match.Split('|')) if (stack.IndexOf(p, StringComparison.Ordinal) >= 0) return k;
            return null;
        }
        static Dictionary<string, object> Cfg() { return GameRules.Active("healthWatch"); }

        // ---- every log line (from LogGuard, before it decides to write it) ---------------------------------------
        public static void See(string m)
        {
            if (!Enabled || m == null || m.StartsWith("HealthWatch", StringComparison.Ordinal)) return;
            try
            {
                lock (gate)
                {
                    if (m.StartsWith("Perf: frame stall", StringComparison.Ordinal))
                    {
                        var x = rxStall.Match(m); int ms = x.Success ? int.Parse(x.Groups[1].Value, CI) : 0;
                        bool save = m.IndexOf("save", StringComparison.Ordinal) >= 0;
                        Add(save ? "server-stall-save" : "server-stall", m);
                        if (!save && ms >= Mj.N(Cfg(), "stallMs", 5000)) Alert("stall|" + (ms / 5000), "HIGH", "The server stopped for " + (ms / 1000.0).ToString("0.0", CI) + " s (not a save)", new[] { m }, "unknown (not a join save nor a world save): look at what ran at that minute in aurelion.log", "if it repeats at the same minute of the hour: a timer; send me the time");
                    }
                    else if (m.StartsWith("LogGuard: ", StringComparison.Ordinal) && m.IndexOf("held back", StringComparison.Ordinal) > 0)
                    {
                        Add("log-flood", m);
                        Alert("flood|" + m.Substring(0, Math.Min(m.Length, 120)), "HIGH", "One message floods the log (held back by LogGuard)", new[] { m }, "a piece of code logs the same thing many times a minute (usually an error repeating every frame)", "the line says which: that code must be fixed");
                    }
                    else if (m.StartsWith("Crash report from ", StringComparison.Ordinal))
                    {
                        Add("crash", m);
                        var who = m.Substring(18, Math.Max(0, Math.Min(40, m.IndexOf(':') - 18)));
                        string lf; lastFreezeOf.TryGetValue(who, out lf);
                        var k = lf == null ? null : Match(lf);
                        Alert("crash|" + who + "|" + DateTime.UtcNow.ToString("HHmm", CI), "MID", "Game of " + who + " ended abnormally", lf == null ? new[] { m } : new[] { m, "its last freeze stack: " + lf },
                            k != null ? "last freeze: " + k.Cause : (m.IndexOf("Windows: crash", StringComparison.Ordinal) >= 0 ? "an engine crash recorded by Windows (code and module in the line)" : "no error saved (closed while frozen, or quit)"), k != null ? k.Fix : "see the crash folder");
                        if (Count("crash", 30) >= Mj.N(Cfg(), "crashes30", 3))
                            Alert("crashes30", "HIGH", Count("crash", 30) + " games ended abnormally in 30 minutes", Last("crash", 6, 30).ToArray(), "see the causes of each one above; if they share a cause, that is the root", "-");
                    }
                    else if (m.StartsWith("Perf[", StringComparison.Ordinal) && m.IndexOf("]: frozen at: ", StringComparison.Ordinal) > 0)
                    {
                        var who = Who(m); var stack = m.Substring(m.IndexOf("frozen at: ", StringComparison.Ordinal) + 11);
                        lastFreezeOf[who] = stack.Length > 300 ? stack.Substring(0, 300) : stack;
                        var k = Match(stack);
                        if (k != null)
                        {
                            Add("freeze-known|" + k.Key, m);
                            if (Count("freeze-known|" + k.Key, 30) >= Mj.N(Cfg(), "sameCause30", 5))
                                Alert("freeze|" + k.Key, "MID", Count("freeze-known|" + k.Key, 30) + " freezes in 30 min from one known cause: " + k.Key, Last("freeze-known|" + k.Key, 3, 30).ToArray(), k.Cause, k.Fix);
                        }
                        else
                        {
                            var top = stack.Length > 140 ? stack.Substring(0, 140) : stack;
                            Add("freeze-unknown", m);
                            Add("freeze-unknown|" + top, m);
                            if (Count("freeze-unknown|" + top, 60) >= 3)
                                Alert("unknown|" + top, "MID", "A freeze place NOT in the known-causes table, 3+ times in an hour", new[] { m }, "new — to study (send me the time)", "-");
                        }
                    }
                    else if (m.StartsWith("Perf[", StringComparison.Ordinal) && (m.IndexOf("]: froze ", StringComparison.Ordinal) > 0 || m.IndexOf("GAME FROZEN", StringComparison.Ordinal) > 0)) Add("freeze", m);
                    else if (m.StartsWith("Stuck screen[", StringComparison.Ordinal))
                    {
                        Add("stuck-screen", m);
                        if (Count("stuck-screen", 30) >= 3) Alert("stuck", "MID", Count("stuck-screen", 30) + " stuck screens in 30 min", Last("stuck-screen", 3, 30).ToArray(), "a menu or screen that does not answer clicks (often a menu option that is OFF, or the server busy)", "the lines name the menu and its options");
                    }
                    else if (m.StartsWith("Guards[", StringComparison.Ordinal) && m.IndexOf("soldiers of other PCs frozen", StringComparison.Ordinal) > 0)
                    {
                        Add("frozen-soldiers", m);
                        var x = rxFrozenN.Match(m); int n = x.Success ? int.Parse(x.Groups[1].Value, CI) : 0;
                        string dead = null;
                        foreach (Match p in rxFrozenPc.Matches(m))
                        {
                            string pc = p.Groups["n"].Value;
                            int fr = int.Parse(p.Groups["f"].Value, CI);
                            int mv = int.Parse(p.Groups["m"].Value, CI);
                            if (fr >= 20 && mv <= fr / 10) dead = pc;
                        }
                        if (n >= Mj.N(Cfg(), "frozenSoldiers", 50))
                            Alert("frozen|" + Who(m) + "|" + (dead ?? ""), "HIGH", n + " soldiers stand frozen in a battle (seen by " + Who(m) + ")", new[] { m },
                                dead != null ? "the PC of " + dead + " that runs them stopped (froze, crashed or dropped): its soldiers stay as statues for everyone"
                                    : (m.IndexOf(" moving", StringComparison.Ordinal) > 0 ? "soldiers of another PC that do not move while that PC's others do: stuck in place" : "which PC runs them is not in this report (game on an older build)"),
                                dead != null ? "hand them to a working PC (to decide) / check that player's game" : "look at that battle's sync and jitter lines");
                    }
                    else if (m.StartsWith("Guards[", StringComparison.Ordinal) && m.IndexOf("battle could not end", StringComparison.Ordinal) > 0) { Add("straggler", m); }
                    else if (m.StartsWith("Battle jitter[", StringComparison.Ordinal))
                    {
                        Add("jitter", m);
                        var key = "jitter|" + Who(m) + "|" + (m.IndexOf("mission ", StringComparison.Ordinal) > 0 ? m.Substring(m.IndexOf("mission ", StringComparison.Ordinal), Math.Min(50, m.Length - m.IndexOf("mission ", StringComparison.Ordinal))) : "");
                        Add(key, m);
                        if (Count(key, 10) >= Mj.N(Cfg(), "jitter10", 20)) Alert(key, "LOW", "Troops moving without getting anywhere for 10 minutes in one battle", Last(key, 2, 10).ToArray(), "formations re-forming again and again (AI plan changes, or troops pushed back and forth)", "the line says which side/formation; send me the time to study the AI there");
                    }
                    else if (m.StartsWith("ObjectManager miss", StringComparison.Ordinal))
                    {
                        Add("object-miss", m);
                        if (Count("object-miss", 10) >= Mj.N(Cfg(), "misses10", 200)) Alert("misses", "MID", Count("object-miss", 10) + " Coop object misses in 10 min", Last("object-miss", 2, 10).ToArray(), "Coop on a game does not know an object the server made (a battle, a party): that game is out of step", "the lines name the object kind and the code that asked");
                    }
                    else if (m.StartsWith("SafetyNet[", StringComparison.Ordinal) || m.IndexOf(" tick: ", StringComparison.Ordinal) > 0 || m.IndexOf("Exception", StringComparison.Ordinal) > 0)
                    {
                        var key = "error|" + Regex.Replace(m.Length > 70 ? m.Substring(0, 70) : m, @"\[[^\]]*\]|\d+", "");
                        Add("error", m); Add(key, m);
                        if (Count(key, 10) >= Mj.N(Cfg(), "errors10", 5)) Alert(key, "MID", "The same error " + Count(key, 10) + " times in 10 min", Last(key, 2, 10).ToArray(), "our code or Coop failing in one place again and again", "the line names the place: to fix");
                    }
                    else if (m.StartsWith("Memory[", StringComparison.Ordinal))
                    {
                        Add("memory", m);
                        var x = rxHeapTrail.Match(m);
                        if (x.Success)
                        {
                            var v = x.Groups[1].Value.Split(',').Select(s => { double d; return double.TryParse(s.Trim(), NumberStyles.Float, CI, out d) ? d : -1; }).Where(d => d >= 0).ToList();
                            heapOf[Who(m)] = v;
                            if (v.Count >= 6 && v[v.Count - 1] - v.Min() >= 0.4 && v.Skip(v.Count - 4).Zip(v.Skip(v.Count - 3), (a, b) => b >= a - 0.01).All(t => t))
                                Alert("leak|" + Who(m), "MID", "Code heap of " + Who(m) + " grows battle after battle (" + x.Groups[1].Value + " GB)", new[] { m }, "something keeps every battle's objects (a leak)", "send me the time: find what holds them");
                        }
                    }
                    else if (m.StartsWith("SaveWatch: ", StringComparison.Ordinal)) Add("save", m);
                    else if (m.StartsWith("OwnerSync", StringComparison.Ordinal) || m.StartsWith("Guards[", StringComparison.Ordinal) && m.IndexOf("owner", StringComparison.Ordinal) > 0) Add("owners", m);
                    else if (m.StartsWith("Battle sync[", StringComparison.Ordinal)) Add("battle-sync", m);
                }
            }
            catch { }
        }

        static void Alert(string key, string level, string what, string[] evidence, string cause, string fix)
        {
            DateTime last;
            if (alerted.TryGetValue(key, out last) && (DateTime.UtcNow - last).TotalMinutes < 15) return;
            alerted[key] = DateTime.UtcNow;
            if (alerted.Count > 2000) alerted.Clear();
            var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CI);
            var sb = new StringBuilder();
            sb.Append("[").Append(now).Append("] ").Append(level).Append(" — ").Append(what).Append("\r\n");
            foreach (var e in evidence.Take(4)) sb.Append("    evidence: ").Append(e.Length > 400 ? e.Substring(0, 400) : e).Append("\r\n");
            sb.Append("    cause: ").Append(cause).Append("\r\n").Append("    fix: ").Append(fix).Append("\r\n");
            var block = sb.ToString();
            alertsRecent.Add(block); if (alertsRecent.Count > 200) alertsRecent.RemoveAt(0);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { File.AppendAllText(Path.Combine(AdminDir(), "health-alerts.log"), block, new UTF8Encoding(false)); } catch { }
                try { Log.W("HealthWatch ALERT " + level + ": " + what + " — cause: " + cause); } catch { }
            });
        }

        static string AdminDir() { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin"); }

        // ---- server tick: health.json once a minute ---------------------------------------------------------------
        public static void Tick()
        {
            if (!Enabled || DateTime.UtcNow < nextWrite) return;
            nextWrite = DateTime.UtcNow.AddMinutes(1);
            string text;
            try
            {
                lock (gate)
                {
                    var d = new Dictionary<string, object>();
                    d["version"] = Version;
                    d["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CI);
                    var counts = new Dictionary<string, object>();
                    foreach (var k in new[] { "server-stall", "server-stall-save", "log-flood", "crash", "freeze", "freeze-unknown", "stuck-screen", "frozen-soldiers", "straggler", "jitter", "object-miss", "error", "save", "owners", "memory", "battle-sync" })
                    {
                        var c = new Dictionary<string, object>(); c["10min"] = Count(k, 10); c["60min"] = Count(k, 60);
                        var l = Last(k, 1, 600); if (l.Count > 0) c["last"] = l[0];
                        counts[k] = c;
                    }
                    d["counts"] = counts;
                    var kc = new Dictionary<string, object>();
                    foreach (var k in known) { int n = Count("freeze-known|" + k.Key, 60); if (n > 0) { var c = new Dictionary<string, object>(); c["60min"] = n; c["cause"] = k.Cause; c["fix"] = k.Fix; kc[k.Key] = c; } }
                    d["freezesByKnownCause"] = kc;
                    d["heapTrail"] = heapOf.ToDictionary(x => x.Key, x => (object)string.Join(", ", x.Value.Select(v => v.ToString("0.00", CI)).ToArray()));
                    d["logGuard"] = "held last minute " + LogGuard.HeldLastMinute + ", total " + LogGuard.HeldTotal;
                    d["alerts"] = alertsRecent.Skip(Math.Max(0, alertsRecent.Count - 30)).Cast<object>().ToList();
                    text = Jw.Write(d);
                }
            }
            catch (Exception e) { text = null; Log.W("HealthWatch: " + e.Message); }
            if (text == null) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var f = Path.Combine(AdminDir(), "state", "health.json");
                    Directory.CreateDirectory(Path.GetDirectoryName(f));
                    File.WriteAllText(f + ".tmp", text, new UTF8Encoding(false));
                    if (File.Exists(f)) File.Delete(f);
                    File.Move(f + ".tmp", f);
                }
                catch { }
            });
        }

        public static void Start()
        {
            if (Enabled) return;
            Enabled = true;
            Log.W("HealthWatch v" + Version + ": on (state\\health.json every minute, alerts in health-alerts.log; " + known.Length + " known freeze causes)");
        }
    }
}

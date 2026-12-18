// ============================================================================================================
//  v5 (09/12/2026, the hideout crashes): the box kept only network noise — Coop's log sender tries a log server on
//  the player's own PC (127.0.0.1:5341) and fails dozens of times a second — so the 40 slots were full of it, and the
//  box was written every 10 s while the game died within seconds of the real error. Now: that noise (and Discord, the
//  voice device, Coop's known MapEventRegistry miss) is only counted, and the file is written the moment a real
//  error is kept (at most 10 a second), so the last error before a crash is always in it.
//  CrashReport.cs (v4, 09/12/2026: a "black box" on every game — the last 40 errors (.NET exceptions, even caught
//  ones, with where they came from) are kept in %LocalAppData%\Aurelion\blackbox.txt every 10 s, and an error that
//  kills the game is written at once to last-crash.txt; both go with the next crash report, so we learn why a game
//  crashed even when the player cancels Bannerlord's dump. v2, 08/12/2026: also Coop's own crash reports, and sessions that ended without closing normally)
//  (v1, 03/12/2026) — crash reports reach the server by themselves.
//
//  Player's PC: once per game start, after the player is in a Coop campaign, the newest Bannerlord crash folder
//  (C:\ProgramData\Mount and Blade II Bannerlord\crashes\...) from the last 3 days that was not sent yet is read:
//  its text files (logs, crash tags, module list; no memory dumps), each cut to its last 48 KB, plus the end of the
//  Coop log of the game session that crashed. It goes to the server (http://server:4201/crash, max 256 KB).
//  Sent folders are remembered in %LocalAppData%\Aurelion\crash-sent.txt.
//
//  Server: saved under C:\ProgramData\Aurelion\Admin\crashes\<time>_<player>\ and one line in aurelion.log with the
//  first exception line found.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Aurelion.Core
{
    public static class CrashReport
    {
        // ------------------------------------------------------------------ v4: black box (player's PC and server)
        static readonly object bbGate = new object();
        static readonly string[] ring = new string[40];
        static int ringNext, ringCount, bbThisSecond, bbDropped, bbNoise;
        static string bbStarted; static readonly object bbWrite = new object();
        static long bbSecond;
        static bool bbOn, bbDirty;
        [ThreadStatic] static bool inFirst;
        static Timer bbTimer;
        static string BbDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aurelion"); } }
        static string BbFile { get { return Path.Combine(BbDir, "blackbox.txt"); } }
        static string LastCrashFile { get { return Path.Combine(BbDir, "last-crash.txt"); } }
        public static void BlackBox()
        {
            if (bbOn) return;
            bbOn = true;
            try
            {
                Directory.CreateDirectory(BbDir);
                try { if (File.Exists(BbFile)) { var prev = BbFile + ".prev"; if (File.Exists(prev)) File.Delete(prev); File.Move(BbFile, prev); } } catch { }
                AppDomain.CurrentDomain.FirstChanceException += OnFirstChance;
                AppDomain.CurrentDomain.UnhandledException += OnUnhandled;
                bbTimer = new Timer(_ => Flush(false), null, 10000, 10000);
                Log.W("CrashReport v5: black box on (last 40 real errors kept and written at once, network noise only counted)");
            }
            catch (Exception e) { Log.W("CrashReport black box: " + e.Message); }
        }
        static void OnFirstChance(object sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
        {
            if (inFirst || e == null || e.Exception == null) return;
            inFirst = true;
            try
            {
                var ex0 = e.Exception;
                var tn = ex0.GetType().Name;
                // v5: noise that is not a game error: the log sender, sockets, the voice device
                if (tn == "SocketException" || tn == "WebException" || tn == "HttpRequestException" || tn == "MmException" || tn == "TaskCanceledException"
                    || (tn == "ObjectDisposedException" && (ex0.Message ?? "").IndexOf("NetworkStream", StringComparison.Ordinal) >= 0)
                    || (tn == "IOException" && (ex0.Message ?? "").IndexOf("transport connection", StringComparison.OrdinalIgnoreCase) >= 0))
                { lock (bbGate) { bbNoise++; } return; }
                long sec = DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond;
                lock (bbGate)
                {
                    if (sec != bbSecond) { bbSecond = sec; bbThisSecond = 0; }
                    if (++bbThisSecond > 10) { bbDropped++; return; }   // a loop of errors: the first 10 a second are enough
                }
                var ex = e.Exception;
                var msg = ex.Message ?? ""; if (msg.Length > 160) msg = msg.Substring(0, 160);
                var frames = Frames(new System.Diagnostics.StackTrace(1, false), 7);
                // v5: more noise, known by where it comes from (Discord status, the log sender, Coop's map event lookup miss)
                if (frames.IndexOf("RichPresence", StringComparison.Ordinal) >= 0 || frames.IndexOf("DiscordRpc", StringComparison.Ordinal) >= 0
                    || frames.IndexOf("EmitBatch", StringComparison.Ordinal) >= 0 || frames.IndexOf("MapEventRegistry.OnClientDestroyed", StringComparison.Ordinal) >= 0)
                { lock (bbGate) { bbNoise++; bbThisSecond--; } return; }
                var line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + ex.GetType().Name + ": " + msg.Replace("\r", " ").Replace("\n", " ") + "  @ " + frames;
                lock (bbGate) { ring[ringNext] = line; ringNext = (ringNext + 1) % ring.Length; if (ringCount < ring.Length) ringCount++; bbDirty = true; }
                Flush(false);   // v5: on disk at once — a crash may follow within a second
            }
            catch { }
            finally { inFirst = false; }
        }
        // v5: a line from another part of the mod (SafetyNet: an error held at an engine door), kept and written at once
        public static void Note(string text)
        {
            if (!bbOn || string.IsNullOrEmpty(text)) return;
            var line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + (text.Length > 600 ? text.Substring(0, 600) : text).Replace("\r", " ").Replace("\n", " ");
            lock (bbGate) { ring[ringNext] = line; ringNext = (ringNext + 1) % ring.Length; if (ringCount < ring.Length) ringCount++; bbDirty = true; }
            Flush(false);
        }
        static string Frames(System.Diagnostics.StackTrace st, int max)
        {
            var sb = new StringBuilder(); int n = 0;
            foreach (var f in st.GetFrames() ?? new System.Diagnostics.StackFrame[0])
            {
                var m = f.GetMethod(); if (m == null) continue;
                var dt = m.DeclaringType; var ns = dt == null ? "" : (dt.FullName ?? dt.Name);
                if (ns.StartsWith("Aurelion.Core.CrashReport", StringComparison.Ordinal) || ns.StartsWith("System.Runtime.ExceptionServices", StringComparison.Ordinal)) continue;
                if (sb.Length > 0) sb.Append(" <- ");
                sb.Append(dt == null ? "" : dt.Name).Append('.').Append(m.Name);
                if (++n >= max) break;
            }
            return sb.ToString();
        }
        static string RingText()
        {
            var sb = new StringBuilder();
            lock (bbGate)
            {
                int start = (ringNext - ringCount + ring.Length) % ring.Length;
                for (int i = 0; i < ringCount; i++) sb.Append(ring[(start + i) % ring.Length]).Append("\r\n");
                if (bbDropped > 0) sb.Append("(" + bbDropped + " more errors not kept: more than 10 a second)\r\n");
                if (bbNoise > 0) sb.Append("(" + bbNoise + " network / Discord / voice / known Coop lookup errors only counted)\r\n");
            }
            return sb.ToString();
        }
        static void Flush(bool force)
        {
            try
            {
                lock (bbGate) { if (!bbDirty && !force) return; bbDirty = false; }
                if (bbStarted == null) bbStarted = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                lock (bbWrite) File.WriteAllText(BbFile, "Last errors of the game started " + bbStarted + " (written " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "):\r\n" + RingText(), Encoding.UTF8);
            }
            catch { }
        }
        static void OnUnhandled(object sender, UnhandledExceptionEventArgs e)
        {
            try
            {
                var txt = "The game crashed at " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " with an error nobody caught:\r\n"
                        + (e.ExceptionObject == null ? "(no exception object)" : e.ExceptionObject.ToString()) + "\r\n\r\nThe errors just before it:\r\n" + RingText();
                File.WriteAllText(LastCrashFile, txt, Encoding.UTF8);
                Flush(true);
                Log.W("CRASH: " + (e.ExceptionObject == null ? "?" : e.ExceptionObject.GetType().Name + ": " + ((Exception)e.ExceptionObject).Message));
            }
            catch { }
        }
        // the black box files of the crashed session: blackbox.txt.prev (moved aside when this game started) and last-crash.txt
        static void AddBlackBox(Dictionary<string, object> files, DateTime since, ref int total)
        {
            foreach (var f in new[] { BbFile + ".prev", LastCrashFile })
            {
                try
                {
                    if (!File.Exists(f) || total > 230 * 1024) continue;
                    var fi = new FileInfo(f);
                    if (fi.LastWriteTimeUtc < since) continue;
                    var t = Tail(f, 16 * 1024);
                    files[Path.GetFileName(f) == "last-crash.txt" ? "blackbox-last-crash.txt" : "blackbox-last-errors.txt"] = t; total += t.Length;
                    if (Path.GetFileName(f) == "last-crash.txt") { try { File.Move(f, f + ".sent-" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)); } catch { } }
                }
                catch { }
            }
        }

        // ------------------------------------------------------------------ player's PC
        static bool tried;
        public static void ClientTry(string host, string cid)
        {
            if (tried || string.IsNullOrEmpty(host)) return;
            tried = true;
            var th = new Thread(() =>
            {
                try { Send(host, cid); }
                catch (Exception e) { Log.W("CrashReport: " + e.Message); }
                try { Abrupt(host, cid); }
                catch (Exception e) { Log.W("CrashReport (last session): " + e.Message); }
            });
            th.IsBackground = true; th.Priority = ThreadPriority.BelowNormal; th.Start();
        }

        static void Send(string host, string cid)
        {
            var roots = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Mount and Blade II Bannerlord", "crashes"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "crashes"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "Coop Crash Reports"),   // v2: Coop's own crash reporter
            };
            var sentFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aurelion", "crash-sent.txt");
            var sent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try { if (File.Exists(sentFile)) foreach (var l in File.ReadAllLines(sentFile)) if (l.Trim().Length > 0) sent.Add(l.Trim()); } catch { }
            DirectoryInfo newest = null;
            foreach (var r in roots)
            {
                try
                {
                    if (!Directory.Exists(r)) continue;
                    foreach (var d in new DirectoryInfo(r).GetDirectories())
                        if (d.LastWriteTimeUtc > DateTime.UtcNow.AddDays(-3) && !sent.Contains(d.FullName) && (newest == null || d.LastWriteTimeUtc > newest.LastWriteTimeUtc)) newest = d;
                }
                catch { }
            }
            if (newest == null) return;
            // v3: Coop's reporter also writes a folder when the game ends with exit code 0/1 and no dump (the server
            // restarted, the player closed it): not a crash. Marked as seen, not sent (08/12: Ahmed Hafez at 12:40).
            try
            {
                var rep = Path.Combine(newest.FullName, "report.txt");
                if (File.Exists(rep))
                {
                    var txt = File.ReadAllText(rep);
                    if ((txt.Contains("Exit code: 0") || txt.Contains("Exit code: 1\r") || txt.Contains("Exit code: 1\n")) && txt.Contains("Dump captured: no")
                        && newest.GetFiles("*.dmp", SearchOption.AllDirectories).Length == 0)
                    {
                        try { Directory.CreateDirectory(Path.GetDirectoryName(sentFile)); File.AppendAllText(sentFile, newest.FullName + "\r\n"); } catch { }
                        Log.W("CrashReport: " + newest.Name + " ended with a normal exit code and no dump: not a crash, not sent");
                        return;
                    }
                }
            }
            catch { }
            var files = new Dictionary<string, object>();
            int total = 0;
            foreach (var f in newest.GetFiles("*", SearchOption.AllDirectories).OrderBy(x => x.Length))
            {
                var ext = f.Extension.ToLowerInvariant();
                if (ext != ".txt" && ext != ".log" && ext != ".xml" && ext != ".json") continue;
                var t = f.Name.StartsWith("watchdog", StringComparison.OrdinalIgnoreCase) ? HeadTail(f.FullName, 24 * 1024, 8 * 1024) : Tail(f.FullName, 48 * 1024);   // v3: the watchdog's exception and stack are at its START
                if (total + t.Length > 190 * 1024) break;
                files[f.Name] = t; total += t.Length;
            }
            // v3: the crash dump stays on the player's PC (hundreds of MB); its exception code and the module it happened in go
            try
            {
                var dmp = newest.GetFiles("*.dmp", SearchOption.AllDirectories).OrderByDescending(x => x.Length).FirstOrDefault();
                if (dmp != null) { var di = DumpInfo(dmp.FullName); files["dump-exception.txt"] = di; total += di.Length; }
            }
            catch (Exception e) { files["dump-exception.txt"] = "(dump: " + e.Message + ")"; }
            // the Coop log of the session that crashed: the newest one written before this game started
            try
            {
                var started = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime();
                var cd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "CoopData");
                if (Directory.Exists(cd))
                {
                    var prev = new DirectoryInfo(cd).GetFiles("*.log", SearchOption.AllDirectories)
                        .Where(x => x.LastWriteTimeUtc < started && x.LastWriteTimeUtc > newest.LastWriteTimeUtc.AddMinutes(-30))
                        .OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault();
                    if (prev != null && total < 200 * 1024) { var t = Tail(prev.FullName, Math.Min(56 * 1024, 240 * 1024 - total)); files["coop-" + prev.Name] = t; total += t.Length; }
                }
            }
            catch { }
            AddBlackBox(files, newest.LastWriteTimeUtc.AddHours(-6), ref total);   // v4
            var body = new Dictionary<string, object>();
            body["cid"] = cid ?? ""; body["folder"] = newest.Name; body["time"] = newest.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            body["ageSec"] = Math.Round((DateTime.UtcNow - newest.LastWriteTimeUtc).TotalSeconds);   // v5: for the server's CrashRescue
            body["files"] = files;
            Post(host, body);
            try { Directory.CreateDirectory(Path.GetDirectoryName(sentFile)); File.AppendAllText(sentFile, newest.FullName + "\r\n"); } catch { }
            Log.W("CrashReport: sent the crash of " + body["time"] + " (" + files.Count + " files) to the server");
        }

        static void Post(string host, Dictionary<string, object> body)
        {
            var json = Jw.Write(body);
            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://" + host + ":4201/crash");
            req.Method = "POST"; req.ServicePoint.Expect100Continue = false; req.KeepAlive = false; req.Timeout = 15000; req.ReadWriteTimeout = 15000; req.ContentType = "application/json";
            var b = Encoding.UTF8.GetBytes(json);
            if (b.Length > 262000) return;
            req.ContentLength = b.Length;
            using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
            using (var resp = req.GetResponse()) { }
        }

        // v2 (08/12): a game that ended without closing normally (killed while frozen, crashed without a crash folder,
        // power cut...). This session writes a marker; a normal exit removes it. If the marker of an older session is
        // still there at the next start, that session ended abruptly: its Coop log, its rgl/watchdog logs and the end of
        // our own log (with the freeze lines) go to the server as "abrupt-exit".
        static string MarkerFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aurelion", "session.txt"); } }
        static void Abrupt(string host, string cid)
        {
            var mf = MarkerFile;
            Directory.CreateDirectory(Path.GetDirectoryName(mf));
            string[] old = null;
            try { if (File.Exists(mf)) old = File.ReadAllLines(mf); } catch { }
            var me = System.Diagnostics.Process.GetCurrentProcess();
            File.WriteAllLines(mf, new[] { me.Id.ToString(CultureInfo.InvariantCulture), me.StartTime.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture) });
            AppDomain.CurrentDomain.ProcessExit += (a, b) => { try { File.Delete(mf); } catch { } };
            if (old == null || old.Length < 2 || old[0] == me.Id.ToString(CultureInfo.InvariantCulture)) return;
            DateTime started; if (!DateTime.TryParse(old[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out started)) return;
            if (started < DateTime.UtcNow.AddDays(-3)) return;
            var files = new Dictionary<string, object>(); int total = 0;
            var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Mount and Blade II Bannerlord", "logs");
            foreach (var n in new[] { "rgl_log_errors_" + old[0] + ".txt", "watchdog_log_" + old[0] + ".txt", "rgl_log_" + old[0] + ".txt" })
            {
                var f = Path.Combine(data, n);
                if (!File.Exists(f) || total > 150 * 1024) continue;
                var t = Tail(f, 40 * 1024); files[n] = t; total += t.Length;
            }
            try
            {
                var cd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "CoopData");
                if (Directory.Exists(cd))
                {
                    var prev = new DirectoryInfo(cd).GetFiles("*.log", SearchOption.AllDirectories)
                        .Where(x => x.LastWriteTimeUtc >= started && x.LastWriteTimeUtc < me.StartTime.ToUniversalTime())
                        .OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault();
                    if (prev != null) { var t = Tail(prev.FullName, Math.Min(64 * 1024, 230 * 1024 - total)); files["coop-" + prev.Name] = t; total += t.Length; }
                }
            }
            catch { }
            try
            {
                var al = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(CrashReport).Assembly.Location), "..", "..", "aurelion", "aurelion.log"));
                if (File.Exists(al) && total < 220 * 1024) { var t = Tail(al, 16 * 1024); files["aurelion-client.log"] = t; total += t.Length; }
            }
            catch { }
            // v4: Bannerlord's own clean shutdown ends its log with "Managed Interface deleted" (and often skips .NET's
            // ProcessExit, so the marker stayed): that was a normal quit, not a crash
            object rgl;
            if (files.TryGetValue("rgl_log_" + old[0] + ".txt", out rgl) && rgl is string && ((string)rgl).IndexOf("Managed Interface deleted", StringComparison.Ordinal) >= 0)
            { Log.W("CrashReport: the last game session closed normally (its log ends with the game's own shutdown)"); return; }
            AddBlackBox(files, started, ref total);   // v4
            if (files.Count == 0) return;
            var body = new Dictionary<string, object>();
            body["cid"] = cid ?? ""; body["folder"] = "abrupt-exit-" + old[0]; body["time"] = started.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            // v5: when that session ended = the last write of its own Bannerlord log (for the server's CrashRescue)
            try { var rl = new FileInfo(Path.Combine(data, "rgl_log_" + old[0] + ".txt")); if (rl.Exists) body["ageSec"] = Math.Round((DateTime.UtcNow - rl.LastWriteTimeUtc).TotalSeconds); } catch { }
            body["files"] = files;
            Post(host, body);
            Log.W("CrashReport: the last game session (started " + body["time"] + ") did not close normally; its logs went to the server");
        }

        // v3: start + end of a file (the watchdog log writes the exception code and the call stack first, then
        // thousands of memory-region lines: the end alone never showed why the game crashed)
        static string HeadTail(string path, int head, int tail)
        {
            try
            {
                long len = new FileInfo(path).Length;
                if (len <= head + tail) return Tail(path, head + tail);
                string h;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var buf = new byte[head]; int got = 0;
                    while (got < head) { var r = fs.Read(buf, got, head - got); if (r <= 0) break; got += r; }
                    h = Encoding.UTF8.GetString(buf, 0, got);
                }
                return h + "\r\n...\r\n" + Tail(path, tail);
            }
            catch (Exception e) { return "(could not read: " + e.Message + ")"; }
        }

        // minimal minidump reader: exception stream (code, address, thread) + module list (which DLL holds the address)
        static string DumpInfo(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var br = new BinaryReader(fs))
            {
                if (br.ReadUInt32() != 0x504D444D) return "not a minidump";
                br.ReadUInt32(); var nStreams = br.ReadUInt32(); var dirRva = br.ReadUInt32();
                uint excRva = 0, modRva = 0;
                for (uint i = 0; i < nStreams && i < 64; i++)
                {
                    fs.Seek(dirRva + i * 12, SeekOrigin.Begin);
                    var type = br.ReadUInt32(); br.ReadUInt32(); var rva = br.ReadUInt32();
                    if (type == 6) excRva = rva; else if (type == 4) modRva = rva;
                }
                if (excRva == 0) return "no exception stream (the game was closed or hung, not crashed)";
                fs.Seek(excRva, SeekOrigin.Begin);
                var thread = br.ReadUInt32(); br.ReadUInt32();
                var code = br.ReadUInt32(); br.ReadUInt32(); br.ReadUInt64(); var addr = br.ReadUInt64();
                var nParams = br.ReadUInt32(); br.ReadUInt32();
                var info = new List<ulong>(); for (int k = 0; k < 15; k++) info.Add(br.ReadUInt64());
                string where = "?";
                if (modRva != 0)
                {
                    fs.Seek(modRva, SeekOrigin.Begin);
                    var nMods = br.ReadUInt32();
                    for (uint m = 0; m < nMods && m < 2000; m++)
                    {
                        fs.Seek(modRva + 4 + m * 108, SeekOrigin.Begin);
                        var bas = br.ReadUInt64(); var size = br.ReadUInt32(); br.ReadUInt32(); br.ReadUInt32(); var nameRva = br.ReadUInt32();
                        if (addr >= bas && addr < bas + size)
                        {
                            fs.Seek(nameRva, SeekOrigin.Begin);
                            var len = br.ReadUInt32();
                            var name = Encoding.Unicode.GetString(br.ReadBytes((int)Math.Min(len, 1024)));
                            where = Path.GetFileName(name) + "+0x" + (addr - bas).ToString("X");
                            break;
                        }
                    }
                }
                var sb = new StringBuilder();
                sb.AppendLine("exception 0x" + code.ToString("X8") + (code == 0xC0000005 ? " (access violation" + (nParams >= 2 ? (info[0] == 0 ? ", reading 0x" : info[0] == 1 ? ", writing 0x" : ", executing 0x") + info[1].ToString("X") : "") + ")" : code == 0xC00000FD ? " (stack overflow)" : code == 0xE0434352 ? " (.NET exception)" : code == 0xC0000409 ? " (stack buffer overrun / fail-fast)" : ""));
                sb.AppendLine("at 0x" + addr.ToString("X") + " = " + where + ", thread " + thread);
                sb.AppendLine("dump: " + path + " (" + (new FileInfo(path).Length / (1024 * 1024)) + " MB, stays on the player's PC)");
                return sb.ToString();
            }
        }

        static string Tail(string path, int max)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var n = (int)Math.Min(fs.Length, max);
                    fs.Seek(-n, SeekOrigin.End);
                    var buf = new byte[n]; int got = 0;
                    while (got < n) { var r = fs.Read(buf, got, n - got); if (r <= 0) break; got += r; }
                    var s = Encoding.UTF8.GetString(buf, 0, got);
                    return new string(s.Where(ch => ch == '\n' || ch == '\r' || ch == '\t' || !char.IsControl(ch)).ToArray());
                }
            }
            catch (Exception e) { return "(could not read: " + e.Message + ")"; }
        }

        // ------------------------------------------------------------------ server
        static DateTime lastAt = DateTime.MinValue; static int burst;
        public static object Receive(string body, string ip, string adminDir)
        {
            var r = new Dictionary<string, object>();
            // at most 20 reports a minute (all players together)
            if ((DateTime.UtcNow - lastAt).TotalSeconds > 60) { lastAt = DateTime.UtcNow; burst = 0; }
            if (++burst > 20) { r["ok"] = false; return r; }
            var b = Mj.Parse(body ?? "") as Dictionary<string, object>;
            if (b == null) { r["ok"] = false; return r; }
            var cid = Safe(Mj.S(b, "cid", ""), 20);
            var who = cid.Length > 0 ? AdminHost.NameOf(cid) : "";
            if (string.IsNullOrEmpty(who)) who = cid.Length > 0 ? cid : ip;
            var dir = Path.Combine(adminDir, "crashes", DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "_" + Safe(who, 30) + "_" + Safe(Mj.S(b, "folder", ""), 40));
            Directory.CreateDirectory(dir);
            object fo; int n = 0; string first = "";
            if (b.TryGetValue("files", out fo) && fo is Dictionary<string, object>)
                foreach (var kv in (Dictionary<string, object>)fo)
                {
                    var text = Convert.ToString(kv.Value, CultureInfo.InvariantCulture) ?? "";
                    File.WriteAllText(Path.Combine(dir, Safe(kv.Key, 80)), text, new UTF8Encoding(false));
                    n++;
                    if (first.Length == 0)
                    {
                        var line = text.Split('\n').FirstOrDefault(x => x.IndexOf("Exception", StringComparison.Ordinal) >= 0 || x.IndexOf("CRASH", StringComparison.Ordinal) >= 0);
                        if (line != null) first = line.Trim().Length > 220 ? line.Trim().Substring(0, 220) : line.Trim();
                    }
                }
            Log.W("Crash report from " + who + ": game crashed at " + Safe(Mj.S(b, "time", "?"), 20) + ", " + n + " file(s) saved in " + dir + (first.Length > 0 ? "\n   " + first : ""));
            try { CrashRescue.OnCrash(cid, Mj.N(b, "ageSec", -1), Safe(Mj.S(b, "folder", ""), 60)); } catch { }   // v5
            r["ok"] = true;
            return r;
        }
        static string Safe(string s, int max)
        {
            s = new string((s ?? "").Where(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == '.').ToArray());
            if (s.Length > max) s = s.Substring(0, max);
            return s.Length == 0 ? "x" : s;
        }
    }
}

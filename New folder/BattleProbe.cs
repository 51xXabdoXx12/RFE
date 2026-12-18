// ============================================================================================================
//  BattleProbe.cs (v1, 03/12/2026) — measures what players feel in a battle, on every player's PC, and sends it
//  to the server with the regular 10 s report (Battle.cs) and, for the deep part, as Coop's own benchmark files.
//
//  1. Snaps: 4 times a second every living human agent's position is compared with the last one. A move that
//     is much longer than its own speed allows (more than 1.5 m and more than twice speed x time + 1 m) is a
//     "snap" (the soldier jumped). Counted apart for troops this PC runs (Controller AI/Player) and troops
//     another PC runs (Controller None: their position arrives over the network).
//  2. Hitches: frames longer than 100 ms while in a mission, and the longest frame.
//  3. Coop's battle benchmark (Common.BattleBenchmark, the same recorder as Coop's "start benchmark" command):
//     started on this PC when a battle begins, for 120 s, again after that while the battle lasts (at most 5
//     reports per battle). Each report (frame times, movement send/apply cost, network traffic by route,
//     garbage collections) goes to the server's /bench and is kept in C:\ProgramData\Aurelion\Admin\bench\.
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class BattleProbe
    {
        // ------------------------------------------------------------------ 2. hitches (called every frame from Battle.ClientTick)
        static int hitches; static double worstMission;
        public static void Frame(double ms, bool inMission)
        {
            if (!inMission) return;
            if (ms > 100) hitches++;
            if (ms > worstMission) worstMission = ms;
        }

        // ------------------------------------------------------------------ 1. snaps
        class P { public float X, Y; public DateTime At; public double Speed; }
        static readonly Dictionary<int, P> last = new Dictionary<int, P>();
        static object lastMission; static DateTime nextSample = DateTime.MinValue;
        static int snapsOwn, snapsRemote, maxSnapM; static double snapMaxDist;
        static readonly Dictionary<string, int> snapWhere = new Dictionary<string, int>();
        static PropertyInfo pIndex, pHuman, pHealth, pPos, pCtl, pTeam, pSide; static MethodInfo mVel, mActive;

        public static void Sample(DateTime now, object mission)
        {
            if (mission == null) { if (last.Count > 0) last.Clear(); lastMission = null; return; }
            if (now < nextSample) return;
            nextSample = now.AddMilliseconds(250);
            if (!ReferenceEquals(mission, lastMission)) { last.Clear(); lastMission = mission; }
            try
            {
                var agents = Traverse.Create(mission).Property("Agents").GetValue() as IEnumerable;
                if (agents == null) return;
                var seen = new HashSet<int>();
                foreach (var a in agents)
                {
                    if (a == null) continue;
                    if (pIndex == null)
                    {
                        var t = a.GetType();
                        pIndex = t.GetProperty("Index"); pHuman = t.GetProperty("IsHuman"); pHealth = t.GetProperty("Health"); pPos = t.GetProperty("Position");
                        pCtl = t.GetProperty("Controller"); pTeam = t.GetProperty("Team");
                        mVel = t.GetMethod("GetCurrentVelocity", Type.EmptyTypes); mActive = t.GetMethod("IsActive", Type.EmptyTypes);
                    }
                    if (pIndex == null || pPos == null || mVel == null) return;
                    if (pHuman != null && !(bool)pHuman.GetValue(a, null)) continue;
                    if (mActive != null && !(bool)mActive.Invoke(a, null)) continue;
                    if (pHealth != null && Convert.ToSingle(pHealth.GetValue(a, null)) <= 0) continue;
                    var idx = (int)pIndex.GetValue(a, null); seen.Add(idx);
                    var pos = pPos.GetValue(a, null); var vel = mVel.Invoke(a, null);
                    float x = F(pos, "x"), y = F(pos, "y"), vx = F(vel, "x"), vy = F(vel, "y");
                    var speed = Math.Sqrt(vx * vx + vy * vy);
                    P p;
                    if (last.TryGetValue(idx, out p))
                    {
                        var dt = (now - p.At).TotalSeconds;
                        if (dt > 0 && dt < 1.0)
                        {
                            double dx = x - p.X, dy = y - p.Y; var dist = Math.Sqrt(dx * dx + dy * dy);
                            var allowed = Math.Max(speed, p.Speed) * dt * 2 + 1.0;
                            if (dist > 1.5 && dist > allowed)
                            {
                                string ctl = "?"; try { ctl = Convert.ToString(pCtl.GetValue(a, null)); } catch { }
                                if (ctl == "None") snapsRemote++; else snapsOwn++;
                                if (dist > snapMaxDist) snapMaxDist = dist;
                                string side = "?";
                                try { var team = pTeam == null ? null : pTeam.GetValue(a, null); if (team != null) { if (pSide == null) pSide = team.GetType().GetProperty("Side"); side = Convert.ToString(pSide.GetValue(team, null)); } } catch { }
                                var k = side + "/" + ctl; int n; snapWhere.TryGetValue(k, out n); snapWhere[k] = n + 1;
                            }
                        }
                        p.X = x; p.Y = y; p.At = now; p.Speed = speed;
                    }
                    else last[idx] = new P { X = x, Y = y, At = now, Speed = speed };
                }
                if (last.Count > seen.Count) foreach (var k in last.Keys.Where(k => !seen.Contains(k)).ToList()) last.Remove(k);
            }
            catch { }
        }
        static float F(object v, string field)
        {
            if (v == null) return 0;
            var f = v.GetType().GetField(field) ?? v.GetType().GetField(field.ToUpperInvariant());
            if (f != null) return Convert.ToSingle(f.GetValue(v));
            var p = v.GetType().GetProperty(field.ToUpperInvariant());
            return p == null ? 0 : Convert.ToSingle(p.GetValue(v, null));
        }

        // into the 10 s report
        public static void Fill(Dictionary<string, object> d, bool inMission)
        {
            if (inMission)
            {
                d["snapsOwn"] = snapsOwn; d["snapsRemote"] = snapsRemote; d["snapMax"] = Math.Round(snapMaxDist, 1);
                if (snapWhere.Count > 0) d["snapWhere"] = string.Join(" ", snapWhere.OrderByDescending(x => x.Value).Take(6).Select(x => x.Key + ":" + x.Value).ToArray());
                d["hitches"] = hitches; d["worstMission"] = Math.Round(worstMission);
            }
            snapsOwn = 0; snapsRemote = 0; snapMaxDist = 0; snapWhere.Clear(); hitches = 0; worstMission = 0;
        }

        // ------------------------------------------------------------------ 3. Coop's battle benchmark
        static object recorder; static MethodInfo tryStart; static PropertyInfo isRec;
        static bool recorderTried; static int benchThisBattle; static object benchMission;
        static DateTime nextBenchCheck = DateTime.MinValue;
        static readonly string benchDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aurelion", "bench");
        static readonly HashSet<string> sentFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static volatile bool sending;

        public static void Bench(DateTime now, object mission, bool inBattle, string host, string cid)
        {
            if (now < nextBenchCheck) return;
            nextBenchCheck = now.AddSeconds(5);
            try
            {
                SendReports(host, cid);
                if (mission == null || !inBattle) { benchMission = null; return; }
                if (!ReferenceEquals(mission, benchMission)) { benchMission = mission; benchThisBattle = 0; }
                if (benchThisBattle >= 5) return;
                if (!recorderTried)
                {
                    recorderTried = true;
                    recorder = AdminHost.Resolve("Common.BattleBenchmark.IBattleBenchmarkRecorder");
                    if (recorder != null)
                    {
                        var it = recorder.GetType().GetInterfaces().FirstOrDefault(i => i.FullName == "Common.BattleBenchmark.IBattleBenchmarkRecorder");
                        tryStart = it == null ? null : it.GetMethod("TryStart");
                        isRec = it == null ? null : it.GetProperty("IsRecording");
                    }
                    Log.W("BattleProbe: Coop battle benchmark " + (tryStart != null ? "available" : "not found"));
                }
                if (recorder == null || tryStart == null || isRec == null) return;
                if ((bool)isRec.GetValue(recorder, null)) return;
                Directory.CreateDirectory(benchDir);
                var run = "aur-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                var args = new object[] { run, "aurelion auto", TimeSpan.FromSeconds(120), benchDir, null };
                var ok = (bool)tryStart.Invoke(recorder, args);
                if (ok) benchThisBattle++;
                else if (benchThisBattle == 0) Log.W("BattleProbe: benchmark did not start: " + args[4]);
            }
            catch (Exception e) { Log.W("BattleProbe: " + (e.InnerException ?? e).Message); nextBenchCheck = now.AddMinutes(2); }
        }

        static void SendReports(string host, string cid)
        {
            if (sending || string.IsNullOrEmpty(host) || !Directory.Exists(benchDir)) return;
            var files = new DirectoryInfo(benchDir).GetFiles("aur-*.json").Where(f => !sentFiles.Contains(f.FullName) && f.LastWriteTimeUtc < DateTime.UtcNow.AddSeconds(-3)).OrderBy(f => f.LastWriteTimeUtc).Take(2).ToList();
            if (files.Count == 0) return;
            sending = true;
            var th = new Thread(() =>
            {
                try
                {
                    foreach (var f in files)
                    {
                        sentFiles.Add(f.FullName);
                        if (f.Length > 240 * 1024) { Log.W("BattleProbe: report " + f.Name + " is too big to send (" + f.Length + " bytes)"); continue; }
                        var body = new Dictionary<string, object>();
                        body["cid"] = cid ?? ""; body["name"] = f.Name; body["report"] = File.ReadAllText(f.FullName, Encoding.UTF8);
                        var json = Jw.Write(body);
                        var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://" + host + ":4201/bench");
                        req.Method = "POST"; req.ServicePoint.Expect100Continue = false; req.KeepAlive = false; req.Timeout = 15000; req.ReadWriteTimeout = 15000; req.ContentType = "application/json";
                        var b = Encoding.UTF8.GetBytes(json);
                        if (b.Length > 262000) continue;
                        req.ContentLength = b.Length;
                        using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
                        using (var resp = req.GetResponse()) { }
                        try { File.Delete(f.FullName); } catch { }
                    }
                }
                catch (Exception e) { Log.W("BattleProbe: sending a report: " + e.Message); }
                finally { sending = false; }
            });
            th.IsBackground = true; th.Priority = ThreadPriority.BelowNormal; th.Start();
        }

        // ------------------------------------------------------------------ server: a benchmark report arrives
        static DateTime lastAt = DateTime.MinValue; static int burst;
        public static object Receive(string body, string ip, string adminDir)
        {
            var r = new Dictionary<string, object>();
            if ((DateTime.UtcNow - lastAt).TotalSeconds > 60) { lastAt = DateTime.UtcNow; burst = 0; }
            if (++burst > 60) { r["ok"] = false; return r; }
            var b = Mj.Parse(body ?? "") as Dictionary<string, object>;
            if (b == null) { r["ok"] = false; return r; }
            var cid = new string(Mj.S(b, "cid", "").Where(char.IsDigit).ToArray());
            if (cid.Length > 20) cid = cid.Substring(0, 20);
            var who = cid.Length > 0 ? AdminHost.NameOf(cid) : ""; if (string.IsNullOrEmpty(who)) who = cid.Length > 0 ? cid : ip;
            var report = Mj.S(b, "report", "");
            var dir = Path.Combine(adminDir, "bench");
            Directory.CreateDirectory(dir);
            var safeWho = new string(who.Where(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_').ToArray()); if (safeWho.Length == 0) safeWho = "x";
            var file = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "_" + safeWho + ".json");
            File.WriteAllText(file, report, new UTF8Encoding(false));
            Log.W("Battle benchmark from " + who + ": " + Summary(report) + "  -> " + Path.GetFileName(file));
            r["ok"] = true;
            return r;
        }

        // a short line from Coop's report (field names looked up loosely, so a changed report still gives something)
        static string Summary(string json)
        {
            try
            {
                var d = Mj.Parse(json) as Dictionary<string, object>;
                if (d == null) return json.Length + " bytes";
                var parts = new List<string>();
                foreach (var key in new[] { "Role", "role", "EndReason", "endReason" }) { var v = Find(d, key); if (v != null) parts.Add(key + " " + v); }
                var frames = Find(d, "Frames") ?? Find(d, "frames");
                var fd = frames as Dictionary<string, object>;
                if (fd != null) parts.Add("frames: " + string.Join(", ", fd.Where(kv => !(kv.Value is Dictionary<string, object>) && !(kv.Value is IList)).Take(8).Select(kv => kv.Key + " " + Convert.ToString(kv.Value, CultureInfo.InvariantCulture)).ToArray()));
                var gc = Find(d, "Garbage") ?? Find(d, "garbage");
                var gd = gc as Dictionary<string, object>;
                if (gd != null) parts.Add("gc: " + string.Join(", ", gd.Where(kv => !(kv.Value is Dictionary<string, object>) && !(kv.Value is IList)).Take(4).Select(kv => kv.Key + " " + Convert.ToString(kv.Value, CultureInfo.InvariantCulture)).ToArray()));
                return parts.Count > 0 ? string.Join(" | ", parts.ToArray()) : json.Length + " bytes";
            }
            catch { return json.Length + " bytes"; }
        }
        static object Find(Dictionary<string, object> d, string key)
        {
            object v;
            if (d.TryGetValue(key, out v)) return v;
            foreach (var kv in d) if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            return null;
        }
    }
}

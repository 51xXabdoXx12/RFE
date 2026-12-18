// ============================================================================================================
//  TwinFeed.cs (v1, 10/12/2026) - the live feed of the campaign world for "Aurelion Twin" (the simulator).
//  Server only. READ-ONLY: nothing in the game is changed by this file.
//
//  What it does (all on the game thread, inside AdminHost.Tick, server only):
//    every 2 s   compares cheap state with the last pass and records EVENTS:
//                fort owner changed, siege started/ended, battle started/ended, war/peace/alliance changed,
//                kingdom eliminated/back, clan changed kingdom or mercenary state, army formed/dispersed,
//                village state changed (raided / looted / normal), player online/offline
//    every 1 s   (only while someone is watching: a /twin/live request in the last 30 s)
//                a LIVE frame: campaign time + position and size of every moving party
//    on demand   a full SNAPSHOT (time, versions + loaded modules + active Studio rules, kingdoms, clans, settlements,
//                parties, online players); rebuilt when asked for and older than 10 s, and every 10 min written to disk
//    once        TERRAIN: terrain type + height on a grid over the whole map (2 min after start, in 3 ms slices per frame,
//                only points on a valid navigation-mesh face); redone only when the game version or the map size changes
//
//  Files (C:\ProgramData\Aurelion\Admin):
//    twin-key.txt                      the access key (made on first start; the gateway refuses requests without it)
//    state\twin\world-snapshot.json    the last full snapshot (every 10 min)
//    state\twin\events-YYYYMMDD.jsonl  every event, one JSON per line (server's local date)
//    state\twin\terrain.json           the terrain grid (+ terrain-info.json: what it was made from)
//
//  Gateway (port 4201, every request needs ?key=<twin-key.txt>):
//    /twin/meta                 versions + feed state
//    /twin/snapshot             full snapshot
//    /twin/live                 latest live frame (also turns live frames on for 30 s)
//    /twin/events?since=N       events with seq > N (at most 1000)
//    /twin/terrain              the terrain grid
//
//  Settings: Admin\admin-config.json  "twin": { "enabled": true }   (default on)
//  Cost guard: each pass is timed; if a live frame takes long, frames slow down (1 s -> 2 s -> 4 s).
//  Every 10 min one log line: "TwinFeed: ...".
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CHero = TaleWorlds.CampaignSystem.Hero;
using CClan = TaleWorlds.CampaignSystem.Clan;
using CKingdom = TaleWorlds.CampaignSystem.Kingdom;
using CSettlement = TaleWorlds.CampaignSystem.Settlements.Settlement;
using CParty = TaleWorlds.CampaignSystem.Party.MobileParty;
using CArmy = TaleWorlds.CampaignSystem.Army;
using CMapEvent = TaleWorlds.CampaignSystem.MapEvents.MapEvent;

namespace Aurelion.Core
{
    public static class TwinFeed
    {
        public const string Version = "1";

        // a gateway answer that is already JSON text (AdminHost.GatewayServe sends it as it is)
        // Type: the HTTP Content-Type when the answer is not JSON (the mirror page); null = JSON
        public sealed class Raw { public string Text, Type; public Raw(string t) { Text = t; } public Raw(string t, string type) { Text = t; Type = type; } }

        static readonly object lk = new object();
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static string AdminDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin"); } }
        static string TwinDir { get { return Path.Combine(AdminDir, "state", "twin"); } }

        static bool started, enabled = true, off;
        static string key = "";
        static DateTime nextDiff = DateTime.MinValue, nextLive = DateTime.MinValue, nextFile = DateTime.MinValue, nextStats = DateTime.MinValue,
                        nextCfg = DateTime.MinValue, nextSlow = DateTime.MinValue, nextPlayers = DateTime.MinValue, nextFlush = DateTime.MinValue;
        static DateTime watchedUntil = DateTime.MinValue;
        static volatile bool wantSnap;
        static int liveSeconds = 1, errors;

        // shared with the gateway thread (under lk)
        static string snapJson = "", liveJson = "", metaJson = "";
        static DateTime snapAt = DateTime.MinValue;
        static long seq;
        static readonly List<KeyValuePair<long, string>> events = new List<KeyValuePair<long, string>>();   // newest 5000
        static readonly List<string> pendingLines = new List<string>();                                    // not yet on disk

        // cost (ms) of the last passes
        static double msDiff, msLive, msSnap; static int nDiff, nLive, nSnap; static double sumDiff, sumLive, sumSnap;

        // ------------------------------------------------------------------ called by AdminHost.Tick (server only)
        public static void Tick()
        {
            if (off) return;
            var now = DateTime.UtcNow;
            try
            {
                if (!started) { Start(); started = true; }
                if (now >= nextCfg) { nextCfg = now.AddSeconds(30); LoadCfg(); }
                if (!enabled) return;
                if (TaleWorlds.CampaignSystem.Campaign.Current == null) return;
                var sw = new Stopwatch();
                if (now >= nextDiff)
                {
                    nextDiff = now.AddSeconds(2);
                    sw.Restart(); Diff(now); sw.Stop(); msDiff = sw.Elapsed.TotalMilliseconds; sumDiff += msDiff; nDiff++;
                }
                if (now < watchedUntil && now >= nextLive)
                {
                    nextLive = now.AddSeconds(liveSeconds);
                    sw.Restart(); var lj = BuildLive(); sw.Stop(); msLive = sw.Elapsed.TotalMilliseconds; sumLive += msLive; nLive++;
                    lock (lk) liveJson = lj;
                    // cost guard: a frame must stay small next to a game frame
                    liveSeconds = msLive > 16 ? 4 : msLive > 8 ? 2 : 1;
                }
                bool fileDue = now >= nextFile;
                if (wantSnap || fileDue)
                {
                    wantSnap = false;
                    // the game thread only collects plain values; turning them into text happens on a pool thread
                    sw.Restart(); var data = BuildSnapshot(); sw.Stop(); msSnap = sw.Elapsed.TotalMilliseconds; sumSnap += msSnap; nSnap++;
                    var at = now; var toFile = fileDue;
                    if (fileDue) nextFile = now.AddMinutes(10);
                    System.Threading.ThreadPool.QueueUserWorkItem(o =>
                    {
                        try
                        {
                            var sj = Jw.Write(data);
                            lock (lk) { snapJson = sj; snapAt = at; }
                            if (toFile) WriteLater(Path.Combine(TwinDir, "world-snapshot.json"), sj);
                        }
                        catch (Exception e) { Log.W("TwinFeed snapshot text: " + e.Message); }
                    });
                }
                if (now >= nextFlush) { nextFlush = now.AddSeconds(10); FlushEvents(); }
                if (!terrainDone && now >= terrainStartAt) TerrainStep();
                if (now >= nextStats)
                {
                    nextStats = now.AddMinutes(10);
                    Log.W("TwinFeed v" + Version + ": events " + seq + ", diff avg " + Avg(sumDiff, nDiff) + " ms, live avg " + Avg(sumLive, nLive) + " ms (every " + liveSeconds + " s), snapshot avg " + Avg(sumSnap, nSnap) + " ms");
                    sumDiff = sumLive = sumSnap = 0; nDiff = nLive = nSnap = 0;
                }
                errors = 0;
            }
            catch (Exception e)
            {
                if (++errors <= 10) Log.W("TwinFeed: " + (e.InnerException ?? e));
                if (errors > 100) { off = true; Log.W("TwinFeed stopped after repeated errors (the game is not affected)"); }
            }
        }

        static string Avg(double sum, int n) { return n == 0 ? "-" : (sum / n).ToString("0.0", IC); }

        static void Start()
        {
            Directory.CreateDirectory(TwinDir);
            var kf = Path.Combine(AdminDir, "twin-key.txt");
            try { if (File.Exists(kf)) key = File.ReadAllText(kf).Trim(); } catch { }
            if (key.Length < 16)
            {
                var b = new byte[16];
                using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(b);
                key = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
                try { File.WriteAllText(kf, key, new UTF8Encoding(false)); } catch (Exception e) { Log.W("TwinFeed: can't write twin-key.txt: " + e.Message); }
            }
            nextFile = DateTime.UtcNow.AddSeconds(60);   // first file a minute after start
            terrainStartAt = DateTime.UtcNow.AddMinutes(2);   // terrain export starts 2 min after start (after the busy start)
            lock (lk) metaJson = BuildMeta();
            Log.W("TwinFeed v" + Version + ": ready (read-only; gateway /twin/* needs the key in Admin\\twin-key.txt)");
        }

        static void LoadCfg()
        {
            try
            {
                var f = Path.Combine(AdminDir, "admin-config.json");
                if (!File.Exists(f)) { enabled = true; return; }
                var d = Mj.Parse(File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object>;
                var t = Mj.D(d, "twin");
                var was = enabled;
                enabled = Mj.B(t, "enabled", true);
                if (was != enabled) Log.W("TwinFeed: " + (enabled ? "on" : "off") + " (admin-config.json)");
            }
            catch (Exception e) { Log.W("TwinFeed config: " + e.Message); }
        }

        // ------------------------------------------------------------------ gateway (runs on the gateway thread: only cached text is read here)
        public static object Gateway(string path, Dictionary<string, string> q, string ip)
        {
            string k; q.TryGetValue("key", out k);
            if (!started || key.Length == 0 || k == null || !SameKey(k.Trim(), key)) { var d = new Dictionary<string, object>(); d["error"] = "forbidden"; return d; }
            if (!enabled) { var d = new Dictionary<string, object>(); d["error"] = "twin feed is off"; return d; }
            if (path == "/twin/state")   // Aurelion's own state files, read-only, a fixed list
            {
                string f; q.TryGetValue("f", out f); f = (f ?? "").Trim().ToLowerInvariant();
                var okNames = new[] { "heroes.json", "clans.json", "realm.json", "world.json", "kingdom-shield.json", "ages.json", "rules-status.json", "save-stats.json", "server.json" };
                if (Array.IndexOf(okNames, f) < 0) { var d = new Dictionary<string, object>(); d["error"] = "not allowed"; return d; }
                return TextFile(Path.Combine(Path.Combine(AdminDir, "state"), f), f);
            }
            if (path == "/twin/rules") return TextFile(Path.Combine(AdminDir, "rules-live.json"), "rules-live.json");   // the Studio rules as they are now
            if (path == "/twin/log") { string n; int lines = 200; if (q.TryGetValue("lines", out n)) int.TryParse(n, NumberStyles.Integer, IC, out lines); return LogTail(Math.Max(10, Math.Min(1000, lines))); }
            if (path == "/twin/history")
            {
                string day; q.TryGetValue("day", out day); day = (day ?? "").Trim();
                if (!System.Text.RegularExpressions.Regex.IsMatch(day, "^[0-9]{8}$")) { var d = new Dictionary<string, object>(); d["error"] = "day must be YYYYMMDD"; return d; }
                return JsonLines(Path.Combine(TwinDir, "events-" + day + ".jsonl"));
            }
            if (path == "/twin/view") return WebFile("index.html");   // the 3D mirror page, from Admin\twin-web (changes there need no build)
            if (path == "/twin/web") { string f; q.TryGetValue("f", out f); return WebFile(f); }
            if (path == "/twin/meta") { lock (lk) return new Raw(metaJson.Length > 0 ? metaJson : "{}"); }
            if (path == "/twin/snapshot")
            {
                bool fresh; lock (lk) fresh = snapJson.Length > 0 && (DateTime.UtcNow - snapAt).TotalSeconds <= 10;
                if (!fresh)
                {
                    wantSnap = true;
                    for (int i = 0; i < 30 && wantSnap; i++) System.Threading.Thread.Sleep(100);   // up to 3 s for the game thread
                    for (int i = 0; i < 30; i++) { lock (lk) if ((DateTime.UtcNow - snapAt).TotalSeconds <= 10) break; System.Threading.Thread.Sleep(100); }   // + up to 3 s for the text
                }
                lock (lk) return new Raw(snapJson.Length > 0 ? snapJson : "{\"error\":\"not ready\"}");
            }
            if (path == "/twin/live")
            {
                watchedUntil = DateTime.UtcNow.AddSeconds(30);
                lock (lk) return new Raw(liveJson.Length > 0 ? liveJson : "{\"seq\":" + seq.ToString(IC) + ",\"parties\":[]}");
            }
            if (path == "/twin/events")
            {
                string s; long since = 0; if (q.TryGetValue("since", out s)) long.TryParse(s, NumberStyles.Integer, IC, out since);
                var sb = new StringBuilder();
                lock (lk)
                {
                    sb.Append("{\"seq\":").Append(seq.ToString(IC)).Append(",\"events\":[");
                    int n = 0; bool first = true;
                    foreach (var e in events)
                    {
                        if (e.Key <= since) continue;
                        if (++n > 1000) break;
                        if (!first) sb.Append(','); first = false; sb.Append(e.Value);
                    }
                    sb.Append("]}");
                }
                return new Raw(sb.ToString());
            }
            if (path == "/twin/terrain")
            {
                var tf = Path.Combine(TwinDir, "terrain.json");
                try { lock (fileLock) if (File.Exists(tf)) return new Raw(File.ReadAllText(tf, Encoding.UTF8)); } catch { }
                var d = new Dictionary<string, object>(); d["error"] = terrainDone ? "no terrain file" : "terrain export not finished"; return d;
            }
            var nf = new Dictionary<string, object>(); nf["error"] = "not found"; return nf;
        }

        // ------------------------------------------------------------------ terrain: one export of the map's terrain type and height on a grid
        //  Game thread, in slices of at most 3 ms per frame. Skipped when terrain-info.json already matches the game version and the map size.
        //  terrain.json: { game, minX, minY, step, w, h, names: { code: name }, heightsOk, types: base64 bytes (row by row, y then x),
        //                  heights: base64 little-endian int16 (height x 10; -32768 = unknown) }
        static bool terrainDone, terrainBusy;
        static DateTime terrainStartAt = DateTime.MaxValue;
        static int tW, tH, tIndex, tHeightsOk; static double tMinX, tMinY, tStep;
        static byte[] tTypes; static short[] tHeights;
        static readonly Dictionary<int, string> tNames = new Dictionary<int, string>();
        static readonly Stopwatch tClock = new Stopwatch();
        static string tGame = "";
        static System.Reflection.MethodInfo tFaceM, tHeightM;
        static readonly object[] tArg1 = new object[1], tArg2 = new object[2];
        static int tCellErrors, tHeightMiss, tHeightHits, tFaceZ; static bool tHeightOff;

        // map bounds: Campaign's static MapMinimumPosition / MapMaximumPosition, else IMapScene.GetMapBorders, else the settlements plus a margin
        static bool MapBounds(object ms, out double x0, out double y0, out double x1, out double y1, out string from)
        {
            x0 = y0 = x1 = y1 = 0; from = "";
            try
            {
                var a = TaleWorlds.CampaignSystem.Campaign.MapMinimumPosition; var b = TaleWorlds.CampaignSystem.Campaign.MapMaximumPosition;
                if (b.x > a.x && b.y > a.y) { x0 = a.x; y0 = a.y; x1 = b.x; y1 = b.y; from = "campaign"; return true; }
            }
            catch { }
            try
            {
                var m = ms == null ? null : FindMapMethod(ms, "GetMapBorders", 3);
                if (m != null)
                {
                    var args = new object[] { new TaleWorlds.Library.Vec2(0f, 0f), new TaleWorlds.Library.Vec2(0f, 0f), 0f };
                    m.Invoke(ms, args);
                    var a = (TaleWorlds.Library.Vec2)args[0]; var b = (TaleWorlds.Library.Vec2)args[1];
                    if (b.x > a.x && b.y > a.y) { x0 = a.x; y0 = a.y; x1 = b.x; y1 = b.y; from = "map scene"; return true; }
                }
            }
            catch { }
            try
            {
                double lx = double.MaxValue, ly = double.MaxValue, hx = double.MinValue, hy = double.MinValue; int n = 0;
                foreach (var st in CSettlement.All)
                {
                    double x, y; if (st == null || !Pos(G(st, "Position"), out x, out y)) continue;
                    if (x < lx) lx = x; if (y < ly) ly = y; if (x > hx) hx = x; if (y > hy) hy = y; n++;
                }
                if (n > 10 && hx > lx && hy > ly) { x0 = lx - 25; y0 = ly - 25; x1 = hx + 25; y1 = hy + 25; from = "settlements"; return true; }
            }
            catch { }
            return false;
        }

        // a text file of the mirror page from Admin\twin-web: plain names only, a few text kinds
        static object WebFile(string f)
        {
            f = (f ?? "").Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(f, "^[A-Za-z0-9_-]{1,40}\\.(html|js|css|json)$"))
            { var d = new Dictionary<string, object>(); d["error"] = "bad file name"; return d; }
            var path = Path.Combine(Path.Combine(AdminDir, "twin-web"), f);
            string text;
            try { if (!File.Exists(path)) { var d = new Dictionary<string, object>(); d["error"] = "no " + f + " in Admin\\twin-web"; return d; } text = File.ReadAllText(path, Encoding.UTF8); }
            catch (Exception e) { var d = new Dictionary<string, object>(); d["error"] = e.Message; return d; }
            var ext = f.Substring(f.LastIndexOf('.') + 1).ToLowerInvariant();
            var type = ext == "html" ? "text/html; charset=utf-8" : ext == "js" ? "text/javascript; charset=utf-8" : ext == "css" ? "text/css; charset=utf-8" : "application/json; charset=utf-8";
            return new Raw(text, type);
        }

        // a JSON file as it is on disk (read shared: the game may be writing it)
        static object TextFile(string path, string label)
        {
            try { if (File.Exists(path)) return new Raw(ReadShared(path, 4 * 1024 * 1024)); } catch (Exception e) { var d0 = new Dictionary<string, object>(); d0["error"] = e.Message; return d0; }
            var d = new Dictionary<string, object>(); d["error"] = "no " + label; return d;
        }

        // a .jsonl file as one JSON array (bad lines skipped by the reader, not here)
        static object JsonLines(string path)
        {
            try
            {
                if (!File.Exists(path)) { var d = new Dictionary<string, object>(); d["error"] = "no events for that day"; return d; }
                string text; lock (fileLock) text = ReadShared(path, 32 * 1024 * 1024);   // the writer appends under the same lock: no half lines
                var sb = new StringBuilder("[");
                bool first = true;
                foreach (var line in text.Split('\n'))
                {
                    var t = line.Trim(); if (t.Length < 2 || t[0] != '{') continue;
                    if (!first) sb.Append(','); first = false; sb.Append(t);
                }
                return new Raw(sb.Append(']').ToString());
            }
            catch (Exception e) { var d = new Dictionary<string, object>(); d["error"] = e.Message; return d; }
        }

        // the last lines of aurelion.log (same place Log.Start uses: <Aurelion.Core.dll>\..\..\aurelion)
        static object LogTail(int lines)
        {
            try
            {
                var dll = typeof(TwinFeed).Assembly.Location;
                var file = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(dll), "..", "..", "aurelion", "aurelion.log"));
                var all = File.Exists(file) ? ReadShared(file, 512 * 1024).Split('\n') : new string[0];
                var list = new List<object>();
                for (int i = Math.Max(0, all.Length - lines - 1); i < all.Length; i++) { var t = all[i].TrimEnd('\r'); if (t.Length > 0) list.Add(t.Length > 600 ? t.Substring(0, 600) : t); }
                var d = new Dictionary<string, object>(); d["lines"] = list; return d;
            }
            catch (Exception e) { var d = new Dictionary<string, object>(); d["error"] = e.Message; return d; }
        }

        // reads at most the last 'max' bytes of a file that another writer may hold open
        static string ReadShared(string path, int max)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long start = Math.Max(0, fs.Length - max); fs.Seek(start, SeekOrigin.Begin);
                var buf = new byte[fs.Length - start]; int got = 0, n;
                while (got < buf.Length && (n = fs.Read(buf, got, buf.Length - got)) > 0) got += n;
                var text = Encoding.UTF8.GetString(buf, 0, got);
                if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
                if (start > 0) { var nl = text.IndexOf('\n'); if (nl >= 0) text = text.Substring(nl + 1); }   // drop the cut first line
                return text;
            }
        }

        // ARGB colour as #rrggbb
        static string Hex(uint c) { return "#" + ((c >> 16) & 0xff).ToString("x2", IC) + ((c >> 8) & 0xff).ToString("x2", IC) + (c & 0xff).ToString("x2", IC); }

        // finds a method of the map scene on its class or on any interface it implements
        static System.Reflection.MethodInfo FindMapMethod(object ms, string name, int args)
        {
            var types = new List<Type>(); types.Add(ms.GetType()); types.AddRange(ms.GetType().GetInterfaces());
            foreach (var t in types)
                foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                    if (m.Name == name && m.GetParameters().Length == args) return m;
            return null;
        }

        static void TerrainStep()
        {
            try
            {
                var ms = TaleWorlds.CampaignSystem.Campaign.Current.MapSceneWrapper;
                if (ms == null) return;
                if (!terrainBusy)
                {
                    double x0, y0, x1, y1; string from;
                    if (!MapBounds(ms, out x0, out y0, out x1, out y1, out from))
                    { terrainDone = true; Log.W("TwinFeed: terrain skipped (map size not known)"); return; }
                    Log.W("TwinFeed: map bounds " + R1(x0) + "," + R1(y0) + " to " + R1(x1) + "," + R1(y1) + " (from " + from + ")");
                    object gv; Versions().TryGetValue("game", out gv); tGame = Convert.ToString(gv, IC) ?? "";
                    // grid of at most ~250,000 cells, step rounded to 0.1
                    tStep = Math.Max(0.5, Math.Ceiling(Math.Sqrt((x1 - x0) * (y1 - y0) / 250000.0) * 10) / 10);
                    tMinX = x0; tMinY = y0;
                    tW = (int)Math.Ceiling((x1 - x0) / tStep); tH = (int)Math.Ceiling((y1 - y0) / tStep);
                    var sig = tGame + "|" + R1(x0) + "|" + R1(y0) + "|" + R1(x1) + "|" + R1(y1) + "|" + tStep.ToString(IC) + "|" + Version + "|h2";
                    var info = Path.Combine(TwinDir, "terrain-info.json");
                    try
                    {
                        if (File.Exists(info) && File.Exists(Path.Combine(TwinDir, "terrain.json")))
                        {
                            var old = Mj.Parse(File.ReadAllText(info, Encoding.UTF8)) as Dictionary<string, object>;
                            if (Mj.S(old, "sig", "") == sig) { terrainDone = true; Log.W("TwinFeed: terrain file is up to date (" + tW + "x" + tH + ", step " + tStep.ToString(IC) + ")"); return; }
                        }
                    }
                    catch { }
                    tFaceM = FindMapMethod(ms, "GetFaceIndex", 1); tHeightM = FindMapMethod(ms, "GetHeightAtPoint", 2);
                    if (tFaceM == null) { terrainDone = true; Log.W("TwinFeed: terrain skipped (GetFaceIndex not found)"); return; }
                    if (tHeightM == null) Log.W("TwinFeed: GetHeightAtPoint not found, terrain kinds only");
                    tCellErrors = 0; tHeightMiss = 0; tHeightHits = 0; tFaceZ = 0; tHeightOff = false;
                    tTypes = new byte[tW * tH]; tHeights = new short[tW * tH]; tIndex = 0; tHeightsOk = 0; tNames.Clear();
                    tSig = sig; terrainBusy = true; tClock.Restart();
                    Log.W("TwinFeed: terrain export started (" + tW + "x" + tH + ", step " + tStep.ToString(IC) + ")");
                    return;
                }
                var sw = Stopwatch.StartNew();
                int total = tW * tH;
                while (tIndex < total && sw.Elapsed.TotalMilliseconds < 3.0)
                {
                    int ix = tIndex % tW, iy = tIndex / tW;
                    var p = new TaleWorlds.CampaignSystem.CampaignVec2(new TaleWorlds.Library.Vec2((float)(tMinX + (ix + 0.5) * tStep), (float)(tMinY + (iy + 0.5) * tStep)), true);
                    // only points on a valid navigation-mesh face are asked (a null face is what the engine warns or fails on)
                    int code = 255; short hv = short.MinValue;
                    try
                    {
                        // called through reflection: in 1.5.7 these take the point as an 'in' parameter, which C# 5 cannot call directly
                        tArg1[0] = p;
                        var face = (TaleWorlds.Library.PathFaceRecord)tFaceM.Invoke(ms, tArg1);
                        if (face.IsValid())
                        {
                            var tt = ms.GetFaceTerrainType(face);
                            code = Convert.ToInt32(tt, IC);
                            if (code < 0 || code > 254) code = 254;
                            if (!tNames.ContainsKey(code)) { string nm; try { nm = ms.GetTerrainTypeName(tt); } catch { nm = null; } tNames[code] = string.IsNullOrEmpty(nm) ? Convert.ToString(tt, IC) : nm; }
                            bool gotH = false;
                            if (tHeightM != null && !tHeightOff)
                            {
                                tArg2[0] = p; tArg2[1] = 0f;
                                if ((bool)tHeightM.Invoke(ms, tArg2))
                                {
                                    float h = (float)tArg2[1];
                                    if (!float.IsNaN(h) && Math.Abs(h) < 3000f && h != 0f) { hv = (short)Math.Round(h * 10f); tHeightsOk++; gotH = true; tHeightHits++; }
                                }
                                // the dedicated server has no terrain mesh: after 5000 misses in a row, stop asking
                                if (!gotH && ++tHeightMiss >= 5000 && tHeightHits == 0) tHeightOff = true;
                            }
                            if (!gotH)
                            {
                                // height of the navigation-mesh face (loaded on the dedicated server too)
                                float z = ms.GetFaceVertexZ(face);
                                if (!float.IsNaN(z) && !float.IsInfinity(z) && Math.Abs(z) < 3000f) { hv = (short)Math.Round(z * 10f); tHeightsOk++; tFaceZ++; }
                            }
                        }
                    }
                    catch (Exception e) { if (tCellErrors++ == 0) Log.W("TwinFeed: terrain cell error: " + (e.InnerException ?? e).Message); }
                    tTypes[tIndex] = (byte)code;
                    tHeights[tIndex] = hv;
                    tIndex++;
                }
                if (tIndex < total) return;

                // finished: text and files on a pool thread
                terrainBusy = false; terrainDone = true; tClock.Stop();
                var root = new Dictionary<string, object>();
                root["feed"] = Version; root["game"] = tGame; root["minX"] = tMinX; root["minY"] = tMinY; root["step"] = tStep; root["w"] = tW; root["h"] = tH;
                var names = new Dictionary<string, object>(); foreach (var kv in tNames) names[kv.Key.ToString(IC)] = kv.Value; root["names"] = names;
                root["heightsOk"] = tHeightsOk;
                var types = tTypes; var heights = tHeights; var sig2 = tSig; var secs = tClock.Elapsed.TotalSeconds; int ok = tHeightsOk, hHits = tHeightHits, hFace = tFaceZ;
                tTypes = null; tHeights = null;
                System.Threading.ThreadPool.QueueUserWorkItem(o =>
                {
                    try
                    {
                        root["types"] = Convert.ToBase64String(types);
                        var hb = new byte[heights.Length * 2];
                        for (int i = 0; i < heights.Length; i++) { hb[2 * i] = (byte)(heights[i] & 0xff); hb[2 * i + 1] = (byte)((heights[i] >> 8) & 0xff); }
                        root["heights"] = Convert.ToBase64String(hb);
                        WriteLater(Path.Combine(TwinDir, "terrain.json"), Jw.Write(root));
                        var info = new Dictionary<string, object>(); info["sig"] = sig2; info["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", IC);
                        WriteLater(Path.Combine(TwinDir, "terrain-info.json"), Jw.Write(info));
                        Log.W("TwinFeed: terrain exported " + tW + "x" + tH + " in " + secs.ToString("0", IC) + " s, terrain kinds " + names.Count + ", heights known " + (100.0 * ok / Math.Max(1, heights.Length)).ToString("0", IC) + "% (terrain " + hHits + ", nav mesh faces " + hFace + ")");
                    }
                    catch (Exception e) { Log.W("TwinFeed terrain file: " + e.Message); }
                });
            }
            catch (Exception e)
            {
                terrainDone = true; terrainBusy = false; tTypes = null; tHeights = null;
                Log.W("TwinFeed: terrain export stopped: " + (e.InnerException ?? e).Message + " (the feed goes on)");
            }
        }
        static string tSig = "";

        static bool SameKey(string a, string b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0; for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        // ------------------------------------------------------------------ events
        static void Event(string type, Dictionary<string, object> d)
        {
            d["type"] = type;
            d["h"] = Math.Round(NowHours(), 2);
            d["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", IC);
            lock (lk)
            {
                seq++; d["seq"] = seq;
                var line = Jw.Write(d);
                events.Add(new KeyValuePair<long, string>(seq, line));
                if (events.Count > 5000) events.RemoveRange(0, events.Count - 5000);
                pendingLines.Add(line);
            }
        }

        static void FlushEvents()
        {
            List<string> lines;
            lock (lk) { if (pendingLines.Count == 0) return; lines = new List<string>(pendingLines); pendingLines.Clear(); }
            var path = Path.Combine(TwinDir, "events-" + DateTime.Now.ToString("yyyyMMdd", IC) + ".jsonl");
            System.Threading.ThreadPool.QueueUserWorkItem(o =>
            {
                try { lock (fileLock) File.AppendAllText(path, string.Join("\n", lines.ToArray()) + "\n", new UTF8Encoding(false)); }
                catch (Exception e) { Log.W("TwinFeed events file: " + e.Message); }
            });
        }

        static readonly object fileLock = new object();
        static void WriteLater(string path, string text)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(o =>
            {
                try
                {
                    lock (fileLock)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        var tmp = path + ".tmp";
                        File.WriteAllText(tmp, text, new UTF8Encoding(false));
                        if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
                    }
                }
                catch (Exception e) { Log.W("TwinFeed file: " + e.Message); }
            });
        }

        // last known state (game thread only)
        static readonly Dictionary<string, string> fortOwner = new Dictionary<string, string>();
        static readonly Dictionary<string, string> fortSiege = new Dictionary<string, string>();
        static readonly Dictionary<string, string> villageState = new Dictionary<string, string>();
        static readonly Dictionary<string, string> clanState = new Dictionary<string, string>();
        static readonly HashSet<string> wars = new HashSet<string>(), allies = new HashSet<string>(), deadKingdoms = new HashSet<string>();
        static readonly Dictionary<CMapEvent, Dictionary<string, object>> battles = new Dictionary<CMapEvent, Dictionary<string, object>>();
        static readonly Dictionary<CArmy, string> armies = new Dictionary<CArmy, string>();
        static readonly Dictionary<string, string> playersOn = new Dictionary<string, string>();
        static bool primed;
        static int battleIds, armyIds;

        static void Diff(DateTime now)
        {
            bool slow = now >= nextSlow;   // the bigger lists every 10 s
            if (slow) nextSlow = now.AddSeconds(10);

            // forts: owner and siege
            foreach (var s in CSettlement.All)
            {
                if (s == null) continue;
                if (s.IsTown || s.IsCastle)
                {
                    var owner = s.OwnerClan == null ? "" : s.OwnerClan.StringId;
                    var kg = FactionId(s.MapFaction);
                    var ov = owner + "|" + kg; string was;
                    if (fortOwner.TryGetValue(s.StringId, out was) && was != ov && primed)
                    {
                        var p = was.Split('|'); var d = new Dictionary<string, object>();
                        d["s"] = s.StringId; d["name"] = Nm(s.Name); d["fromClan"] = p[0]; d["fromKingdom"] = p.Length > 1 ? p[1] : ""; d["toClan"] = owner; d["toKingdom"] = kg;
                        Event("owner", d);
                    }
                    fortOwner[s.StringId] = ov;
                    string sg = "";
                    try { var se = s.SiegeEvent; if (se != null) { var camp = se.BesiegerCamp; sg = camp == null ? "?" : PartyId(G(camp, "LeaderParty")); if (sg.Length == 0) sg = "?"; } } catch { }
                    string wasS; fortSiege.TryGetValue(s.StringId, out wasS); wasS = wasS ?? "";
                    if (primed && (wasS.Length == 0) != (sg.Length == 0))
                    {
                        var d = new Dictionary<string, object>(); d["s"] = s.StringId; d["name"] = Nm(s.Name);
                        if (sg.Length > 0) { d["besieger"] = sg; try { d["kingdom"] = FactionId(G(s.SiegeEvent.BesiegerCamp, "MapFaction")); } catch { } Event("siege-start", d); }
                        else { d["owner"] = owner; d["kingdom"] = kg; Event("siege-end", d); }
                    }
                    fortSiege[s.StringId] = sg;
                }
                else if (slow && s.IsVillage && s.Village != null)
                {
                    string vs = ""; try { vs = Convert.ToString(s.Village.VillageState, IC); } catch { }
                    string was; if (villageState.TryGetValue(s.StringId, out was) && was != vs && primed)
                    { var d = new Dictionary<string, object>(); d["s"] = s.StringId; d["name"] = Nm(s.Name); d["from"] = was; d["to"] = vs; Event("village", d); }
                    villageState[s.StringId] = vs;
                }
            }

            // battles (every map event: field battle, siege assault, raid, hideout, ...)
            var seen = new HashSet<CMapEvent>();
            try
            {
                var mgr = TaleWorlds.CampaignSystem.Campaign.Current.MapEventManager;
                if (mgr != null)
                    foreach (CMapEvent me in mgr.MapEvents)
                    {
                        if (me == null) continue;
                        seen.Add(me);
                        if (battles.ContainsKey(me)) continue;
                        var d = new Dictionary<string, object>();
                        d["id"] = ++battleIds;
                        d["kind"] = BattleKind(me);
                        double x, y; if (Pos(G(me, "Position"), out x, out y)) { d["x"] = R1(x); d["y"] = R1(y); }
                        var st = me.MapEventSettlement; d["s"] = st == null ? "" : st.StringId;
                        d["att"] = Side(G(me, "AttackerSide")); d["def"] = Side(G(me, "DefenderSide"));
                        battles[me] = d;
                        if (primed) Event("battle-start", new Dictionary<string, object>(d));
                    }
            }
            catch (Exception e) { if (errors < 3) Log.W("TwinFeed battles: " + e.Message); }
            if (battles.Count > 0)
            {
                var gone = battles.Keys.Where(b => !seen.Contains(b)).ToList();
                foreach (var me in gone)
                {
                    var d0 = battles[me]; battles.Remove(me);
                    var d = new Dictionary<string, object>(); d["id"] = d0["id"]; d["kind"] = d0["kind"]; d["s"] = d0["s"];
                    string w = "none";
                    try { if (me.HasWinner) w = Convert.ToString(G(me, "WinningSide"), IC).ToLowerInvariant(); } catch { }
                    d["winner"] = w;
                    Event("battle-end", d);
                }
            }

            if (slow)
            {
                // kingdoms: wars, alliances, eliminated
                var ks = CKingdom.All.Where(k => k != null).ToList();
                var nowWars = new HashSet<string>(); var nowAllies = new HashSet<string>();
                foreach (var a in ks)
                {
                    bool dead = a.IsEliminated;
                    if (primed && dead != deadKingdoms.Contains(a.StringId))
                    { var d = new Dictionary<string, object>(); d["k"] = a.StringId; d["name"] = Nm(a.Name); Event(dead ? "kingdom-eliminated" : "kingdom-back", d); }
                    if (dead) deadKingdoms.Add(a.StringId); else deadKingdoms.Remove(a.StringId);
                    if (dead) continue;
                    foreach (var b in ks)
                    {
                        if (b == a || b.IsEliminated || string.CompareOrdinal(a.StringId, b.StringId) >= 0) continue;
                        try { if (a.IsAtWarWith(b)) nowWars.Add(a.StringId + "|" + b.StringId); } catch { }
                    }
                    try
                    {
                        var al = G(a, "AlliedKingdoms") as IEnumerable;
                        if (al != null) foreach (var o in al) { var ok = o as CKingdom; if (ok == null) continue; nowAllies.Add(string.CompareOrdinal(a.StringId, ok.StringId) < 0 ? a.StringId + "|" + ok.StringId : ok.StringId + "|" + a.StringId); }
                    }
                    catch { }
                }
                Pairs(nowWars, wars, "war", "peace");
                Pairs(nowAllies, allies, "alliance", "alliance-end");

                // armies
                var seenA = new HashSet<CArmy>();
                foreach (var k in ks)
                {
                    if (k.IsEliminated) continue;
                    try
                    {
                        foreach (CArmy a in k.Armies)
                        {
                            if (a == null) continue;
                            seenA.Add(a);
                            if (armies.ContainsKey(a)) continue;
                            var id = "a" + (++armyIds).ToString(IC); armies[a] = id;
                            if (primed)
                            {
                                var d = new Dictionary<string, object>(); d["id"] = id; d["k"] = k.StringId;
                                d["leader"] = a.LeaderParty == null ? "" : a.LeaderParty.StringId; d["parties"] = Count(G(a, "Parties"));
                                Event("army", d);
                            }
                        }
                    }
                    catch { }
                }
                foreach (var a in armies.Keys.Where(x => !seenA.Contains(x)).ToList())
                { var d = new Dictionary<string, object>(); d["id"] = armies[a]; armies.Remove(a); Event("army-end", d); }

                // clans: kingdom and mercenary state
                foreach (var c in CClan.All)
                {
                    if (c == null || c.IsBanditFaction) continue;
                    var cs = (c.Kingdom == null ? "" : c.Kingdom.StringId) + "|" + (c.IsUnderMercenaryService ? "merc" : "") + "|" + (c.IsEliminated ? "dead" : "");
                    string was;
                    if (clanState.TryGetValue(c.StringId, out was) && was != cs && primed)
                    {
                        var p = was.Split('|'); var d = new Dictionary<string, object>();
                        d["c"] = c.StringId; d["name"] = Nm(c.Name); d["fromKingdom"] = p[0]; d["toKingdom"] = c.Kingdom == null ? "" : c.Kingdom.StringId;
                        d["merc"] = c.IsUnderMercenaryService; d["eliminated"] = c.IsEliminated; d["player"] = IsPlayerClan(c);
                        Event("clan", d);
                    }
                    clanState[c.StringId] = cs;
                }
            }

            // players online / offline (every 5 s)
            if (now >= nextPlayers)
            {
                nextPlayers = now.AddSeconds(5);
                var cur = new Dictionary<string, string>();
                try { foreach (var o in AdminHost.OnlinePlayerHeroes()) { var h = o as CHero; if (h != null) cur[h.StringId] = Nm(h.Name); } } catch { }
                if (primed)
                {
                    foreach (var kv in cur) if (!playersOn.ContainsKey(kv.Key)) { var d = new Dictionary<string, object>(); d["hero"] = kv.Key; d["name"] = kv.Value; Event("player-on", d); }
                    foreach (var kv in playersOn) if (!cur.ContainsKey(kv.Key)) { var d = new Dictionary<string, object>(); d["hero"] = kv.Key; d["name"] = kv.Value; Event("player-off", d); }
                }
                playersOn.Clear(); foreach (var kv in cur) playersOn[kv.Key] = kv.Value;
            }

            if (!primed && slow) { primed = true; var d = new Dictionary<string, object>(); d["note"] = "feed started"; Event("start", d); }
        }

        static void Pairs(HashSet<string> now, HashSet<string> was, string onType, string offType)
        {
            if (primed)
            {
                foreach (var p in now) if (!was.Contains(p)) { var s = p.Split('|'); var d = new Dictionary<string, object>(); d["a"] = s[0]; d["b"] = s[1]; Event(onType, d); }
                foreach (var p in was) if (!now.Contains(p)) { var s = p.Split('|'); var d = new Dictionary<string, object>(); d["a"] = s[0]; d["b"] = s[1]; Event(offType, d); }
            }
            was.Clear(); foreach (var p in now) was.Add(p);
        }

        static string BattleKind(CMapEvent me)
        {
            try
            {
                if (me.IsSiegeAssault) return "assault";
                if (me.IsRaid) return "raid";
                if (me.IsHideoutBattle) return "hideout";
                if (me.IsSallyOut) return "sally";
                if (me.IsSiegeOutside) return "siege-outside";
                if (me.IsFieldBattle) return "field";
            }
            catch { }
            return "other";
        }

        static Dictionary<string, object> Side(object side)
        {
            var d = new Dictionary<string, object>();
            if (side == null) return d;
            d["faction"] = FactionId(G(side, "MapFaction"));
            var lp = G(side, "LeaderParty"); d["leader"] = PartyId(lp);
            d["troops"] = (int)Num(G(side, "TroopCount"));
            return d;
        }

        // ------------------------------------------------------------------ live frame: time + every moving party
        static string BuildLive()
        {
            var sb = new StringBuilder(64 * 1024);
            sb.Append("{\"seq\":").Append(seq.ToString(IC)).Append(",\"h\":").Append(R2(NowHours()).ToString(IC)).Append(",\"night\":").Append(IsNight() ? "true" : "false").Append(",\"parties\":[");
            bool first = true;
            foreach (var p in CParty.All)
            {
                if (p == null || !p.IsActive || p.IsGarrison || p.IsMilitia) continue;
                double x, y; if (!Pos(G(p, "Position"), out x, out y)) continue;
                if (!first) sb.Append(','); first = false;
                sb.Append("[\"").Append(Esc(p.StringId)).Append("\",").Append(R1(x).ToString(IC)).Append(',').Append(R1(y).ToString(IC)).Append(',').Append(Men(p).ToString(IC)).Append(",\"").Append(Esc(p.CurrentSettlement == null ? "" : p.CurrentSettlement.StringId)).Append("\"]");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ full snapshot
        static Dictionary<string, object> BuildSnapshot()
        {
            var root = new Dictionary<string, object>();
            root["feed"] = Version; root["seq"] = seq; root["h"] = R2(NowHours()); root["night"] = IsNight();
            root["date"] = DateText(); root["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", IC);
            root["versions"] = Versions();
            try
            {
                var cmp = TaleWorlds.CampaignSystem.Campaign.Current;
                { double bx0, by0, bx1, by1; string bfrom; if (MapBounds(cmp.MapSceneWrapper, out bx0, out by0, out bx1, out by1, out bfrom)) { root["mapMinX"] = R1(bx0); root["mapMinY"] = R1(by0); root["mapMaxX"] = R1(bx1); root["mapMaxY"] = R1(by1); root["mapFrom"] = bfrom; } }
            }
            catch { }

            var ks = new List<object>();
            foreach (var k in CKingdom.All)
            {
                if (k == null) continue;
                var d = new Dictionary<string, object>();
                d["id"] = k.StringId; d["name"] = Nm(k.Name); d["culture"] = k.Culture == null ? "" : k.Culture.StringId; d["eliminated"] = k.IsEliminated;
                d["rulerClan"] = k.RulingClan == null ? "" : k.RulingClan.StringId; d["ruler"] = k.Leader == null ? "" : k.Leader.StringId;
                d["strength"] = Math.Round(Num(G(k, "CurrentTotalStrength")));
                try { d["color"] = Hex(k.Color); d["color2"] = Hex(k.Color2); } catch { }
                d["budget"] = Math.Round(Num(G(k, "KingdomBudgetWallet"))); d["tribute"] = Math.Round(Num(G(k, "TributeWallet")));
                var wl = new List<object>(); var al = new List<object>();
                foreach (var o in CKingdom.All) { if (o == null || o == k || o.IsEliminated) continue; try { if (k.IsAtWarWith(o)) wl.Add(o.StringId); } catch { } }
                try { var ae = G(k, "AlliedKingdoms") as IEnumerable; if (ae != null) foreach (var o in ae) { var ok = o as CKingdom; if (ok != null) al.Add(ok.StringId); } } catch { }
                d["wars"] = wl; d["allies"] = al;
                var arm = new List<object>();
                try
                {
                    foreach (CArmy a in k.Armies)
                    {
                        if (a == null) continue;
                        var ad = new Dictionary<string, object>(); string aid; armies.TryGetValue(a, out aid);
                        ad["id"] = aid ?? ""; ad["leader"] = a.LeaderParty == null ? "" : a.LeaderParty.StringId;
                        ad["men"] = (int)Num(G(a, "TotalManCount")); ad["cohesion"] = Math.Round(Num(G(a, "Cohesion")), 1);
                        var ps = new List<object>(); var pe = G(a, "Parties") as IEnumerable; if (pe != null) foreach (var o in pe) { var mp = o as CParty; if (mp != null) ps.Add(mp.StringId); }
                        ad["parties"] = ps; arm.Add(ad);
                    }
                }
                catch { }
                d["armies"] = arm;
                ks.Add(d);
            }
            root["kingdoms"] = ks;

            var cl = new List<object>();
            foreach (var c in CClan.All)
            {
                if (c == null || c.IsBanditFaction) continue;
                var d = new Dictionary<string, object>();
                d["id"] = c.StringId; d["name"] = Nm(c.Name); d["kingdom"] = c.Kingdom == null ? "" : c.Kingdom.StringId;
                d["culture"] = c.Culture == null ? "" : c.Culture.StringId; d["tier"] = c.Tier; d["eliminated"] = c.IsEliminated;
                d["merc"] = c.IsUnderMercenaryService; d["minor"] = Bool(G(c, "IsMinorFaction")); d["player"] = IsPlayerClan(c);
                d["leader"] = c.Leader == null ? "" : c.Leader.StringId; d["leaderName"] = c.Leader == null ? "" : Nm(c.Leader.Name);
                d["gold"] = Math.Round(Num(G(c, "Gold"))); d["influence"] = Math.Round(Num(G(c, "Influence")), 1); d["renown"] = Math.Round(Num(G(c, "Renown")));
                d["lords"] = Count(G(c, "AliveLords"));
                try { d["color"] = Hex(c.Color); d["color2"] = Hex(c.Color2); } catch { }
                if (c.Kingdom == null)   // clans outside kingdoms (minor factions, independent clans): who they are at war with
                {
                    var cw = new List<object>();
                    try { foreach (var f in c.FactionsAtWarWith) if (f != null && f.StringId != c.StringId) cw.Add(f.StringId); } catch { }
                    d["wars"] = cw;
                }
                cl.Add(d);
            }
            root["clans"] = cl;

            var st = new List<object>();
            foreach (var s in CSettlement.All)
            {
                if (s == null || !(s.IsTown || s.IsCastle || s.IsVillage || s.IsHideout)) continue;
                var d = new Dictionary<string, object>();
                d["id"] = s.StringId; d["name"] = Nm(s.Name);
                d["type"] = s.IsTown ? "town" : s.IsCastle ? "castle" : s.IsVillage ? "village" : "hideout";
                double x, y;
                if (Pos(G(s, "Position"), out x, out y)) { d["x"] = R1(x); d["y"] = R1(y); }
                if (Pos(G(s, "GatePosition"), out x, out y)) { d["gx"] = R1(x); d["gy"] = R1(y); }
                d["owner"] = s.OwnerClan == null ? "" : s.OwnerClan.StringId; d["kingdom"] = FactionId(s.MapFaction);
                d["culture"] = s.Culture == null ? "" : s.Culture.StringId;
                if (s.IsTown || s.IsCastle)
                {
                    var t = s.Town;
                    if (t != null)
                    {
                        d["prosperity"] = Math.Round(Num(G(t, "Prosperity"))); d["loyalty"] = Math.Round(Num(G(t, "Loyalty")), 1); d["security"] = Math.Round(Num(G(t, "Security")), 1);
                        d["food"] = Math.Round(Num(G(t, "FoodStocks"))); try { d["wall"] = t.GetWallLevel(); } catch { }
                        int men = 0; try { var gp = t.GarrisonParty; if (gp != null) men = gp.MemberRoster.TotalManCount; } catch { }
                        d["garrison"] = men;
                        var gov = G(t, "Governor") as CHero; d["governor"] = gov == null ? "" : gov.StringId;
                    }
                    d["militia"] = Math.Round(Num(G(s, "Militia")));
                    string sg; fortSiege.TryGetValue(s.StringId, out sg); d["siege"] = sg ?? "";
                }
                else if (s.IsVillage && s.Village != null)
                {
                    var v = s.Village;
                    d["bound"] = v.Bound == null ? "" : v.Bound.StringId; d["hearth"] = Math.Round(Num(G(v, "Hearth")));
                    try { d["state"] = Convert.ToString(v.VillageState, IC); } catch { }
                    d["militia"] = Math.Round(Num(G(s, "Militia")));
                }
                st.Add(d);
            }
            root["settlements"] = st;

            var ps2 = new List<object>();
            foreach (var p in CParty.All)
            {
                if (p == null || !p.IsActive || p.IsGarrison || p.IsMilitia) continue;
                var d = new Dictionary<string, object>();
                d["id"] = p.StringId; d["name"] = Nm(p.Name); d["kind"] = Kind(p);
                double x, y; if (Pos(G(p, "Position"), out x, out y)) { d["x"] = R1(x); d["y"] = R1(y); }
                d["men"] = Men(p);
                d["faction"] = FactionId(p.MapFaction);
                var lh = p.LeaderHero; d["leader"] = lh == null ? "" : lh.StringId;
                var clan = lh != null ? lh.Clan : G(p, "ActualClan") as CClan; d["clan"] = clan == null ? "" : clan.StringId;
                d["player"] = lh != null && clan != null && IsPlayerClan(clan) && Bool(G(lh, "IsHumanPlayerCharacter"));
                d["army"] = p.Army == null || p.Army.LeaderParty == null ? "" : p.Army.LeaderParty.StringId;
                d["in"] = p.CurrentSettlement == null ? "" : p.CurrentSettlement.StringId;
                d["besieging"] = p.BesiegedSettlement == null ? "" : p.BesiegedSettlement.StringId;
                var ts = G(p, "TargetSettlement") as CSettlement; d["target"] = ts == null ? "" : ts.StringId;
                d["behavior"] = Convert.ToString(G(p, "DefaultBehavior"), IC);
                PartyDetails(p, d);
                ps2.Add(d);
            }
            root["parties"] = ps2;

            root["heroes"] = BuildHeroes();

            var on = new List<object>();
            foreach (var kv in playersOn) { var d = new Dictionary<string, object>(); d["hero"] = kv.Key; d["name"] = kv.Value; on.Add(d); }
            root["online"] = on;
            return root;
        }

        static string BuildMeta()
        {
            var d = new Dictionary<string, object>();
            d["feed"] = Version; d["versions"] = Versions(); d["startedAt"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", IC);
            return Jw.Write(d);
        }

        // game, Coop, every loaded module (with version when the game says it), Aurelion build, rules-live stamp
        static Dictionary<string, object> Versions()
        {
            var d = new Dictionary<string, object>();
            d["aurelion"] = Rules.BuildVersion;
            try
            {
                var av = FindType("TaleWorlds.Library.ApplicationVersion");
                var fp = av == null ? null : av.GetMethod("FromParametersFile", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (fp != null) d["game"] = Convert.ToString(fp.Invoke(null, null), IC);
            }
            catch { }
            var mods = new List<object>();
            try
            {
                var u = FindType("TaleWorlds.Engine.Utilities");
                var gm = u == null ? null : u.GetMethod("GetModulesNames", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
                var names = gm == null ? null : gm.Invoke(null, null) as string[];
                var mh = FindType("TaleWorlds.ModuleManager.ModuleHelper");
                var gi = mh == null ? null : mh.GetMethod("GetModuleInfo", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(string) }, null);
                if (names != null)
                    foreach (var n in names)
                    {
                        var m = new Dictionary<string, object>(); m["id"] = n; string ver = "";
                        try { var info = gi == null ? null : gi.Invoke(null, new object[] { n }); if (info != null) ver = Convert.ToString(G(info, "Version"), IC); } catch { }
                        m["version"] = ver ?? "";
                        if (string.Equals(n, "Coop", StringComparison.OrdinalIgnoreCase)) d["coop"] = ver ?? "";
                        mods.Add(m);
                    }
            }
            catch { }
            d["modules"] = mods;
            object gvv; if (!d.TryGetValue("game", out gvv) || string.IsNullOrEmpty(Convert.ToString(gvv, IC)))
                foreach (Dictionary<string, object> m in mods) if (string.Equals(Convert.ToString(m["id"], IC), "Native", StringComparison.OrdinalIgnoreCase)) { d["game"] = m["version"]; break; }
            try
            {
                var f = Path.Combine(AdminDir, "rules-live.json");
                if (File.Exists(f))
                {
                    d["rulesLive"] = File.GetLastWriteTime(f).ToString("yyyy-MM-dd HH:mm:ss", IC);
                    var rl = Mj.Parse(File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object>;
                    d["rulesMaster"] = Mj.B(rl, "enabled", false);
                    var active = new List<object>(); var rs = Mj.D(rl, "rules");
                    foreach (var kv in rs) { var r = kv.Value as Dictionary<string, object>; if (r != null && Mj.B(r, "on", false)) active.Add(kv.Key); }
                    d["rulesActive"] = active; d["rulesCount"] = rs.Count;
                }
            }
            catch { }
            return d;
        }

        // ------------------------------------------------------------------ small helpers
        static Type FindType(string name) { return HarmonyLib.AccessTools.TypeByName(name); }

        static double NowHours() { try { return TaleWorlds.CampaignSystem.CampaignTime.Now.ToHours; } catch { return 0; } }
        static bool IsNight() { try { return TaleWorlds.CampaignSystem.CampaignTime.Now.IsNightTime; } catch { return false; } }
        static string DateText() { try { return Convert.ToString(TaleWorlds.CampaignSystem.CampaignTime.Now, IC); } catch { return ""; } }

        static string Kind(CParty p)
        {
            if (p.IsLordParty) return "lord";
            if (p.IsBandit) return "bandit";
            if (p.IsCaravan) return "caravan";
            if (p.IsVillager) return "villager";
            if (p.IsPatrolParty) return "patrol";
            if (p.IsCustomParty) return "custom";
            return "other";
        }

        // living lords: where they are, their traits and the two battle skills (for the twin's AI)
        static System.Reflection.MethodInfo skillM; static object skTactics, skLeadership; static bool skillTried;
        static List<object> BuildHeroes()
        {
            var list = new List<object>();
            if (!skillTried)
            {
                skillTried = true;
                try
                {
                    var ds = FindType("TaleWorlds.Core.DefaultSkills");
                    if (ds != null)
                    {
                        var pt = ds.GetProperty("Tactics", BindingFlags.Static | BindingFlags.Public); var pl = ds.GetProperty("Leadership", BindingFlags.Static | BindingFlags.Public);
                        skTactics = pt == null ? null : pt.GetValue(null, null); skLeadership = pl == null ? null : pl.GetValue(null, null);
                    }
                    skillM = typeof(CHero).GetMethod("GetSkillValue", BindingFlags.Instance | BindingFlags.Public);
                }
                catch { skillM = null; }
            }
            try
            {
                foreach (var h in CHero.AllAliveHeroes)
                {
                    if (h == null || !h.IsLord || h.Clan == null) continue;
                    var d = new Dictionary<string, object>();
                    d["id"] = h.StringId; d["name"] = Nm(h.Name); d["clan"] = h.Clan.StringId; d["age"] = Math.Round(h.Age, 1); d["female"] = h.IsFemale;
                    d["prisoner"] = h.IsPrisoner; d["wounded"] = h.IsWounded;
                    d["party"] = h.PartyBelongedTo == null ? "" : h.PartyBelongedTo.StringId;
                    d["at"] = h.CurrentSettlement == null ? "" : h.CurrentSettlement.StringId;
                    try { var gov = h.GovernorOf; d["governs"] = gov == null || gov.Settlement == null ? "" : gov.Settlement.StringId; } catch { }
                    try
                    {
                        d["honor"] = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Honor);
                        d["valor"] = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Valor);
                        d["mercy"] = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Mercy);
                        d["generosity"] = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Generosity);
                        d["calculating"] = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Calculating);
                    }
                    catch { }
                    if (skillM != null)
                    {
                        try { if (skTactics != null) d["tactics"] = skillM.Invoke(h, new[] { skTactics }); } catch { }
                        try { if (skLeadership != null) d["leadership"] = skillM.Invoke(h, new[] { skLeadership }); } catch { }
                    }
                    list.Add(d);
                }
            }
            catch (Exception e) { Log.W("TwinFeed heroes: " + e.Message); }
            return list;
        }

        // speed, strength, morale, food, where it is heading, and the troop mix (for the twin's movement and auto-resolve)
        static void PartyDetails(CParty p, Dictionary<string, object> d)
        {
            if (p.IsLordParty)   // speed and food are worked out by the game's models on each read: lord parties only (the twin measures the rest from the live frames)
            {
                try { d["speed"] = Math.Round(Num(G(p, "Speed")), 2); } catch { }
                try { d["food"] = Math.Round(Num(G(p, "Food")), 1); } catch { }
            }
            try { d["morale"] = Math.Round(Num(G(p, "Morale")), 1); } catch { }
            try { d["short"] = Convert.ToString(G(p, "ShortTermBehavior"), IC); } catch { }
            try { d["sea"] = Bool(G(p, "IsCurrentlyAtSea")); } catch { }
            try { double x, y; if (Pos(G(p, "TargetPosition"), out x, out y)) { d["tx"] = R1(x); d["ty"] = R1(y); } } catch { }
            try { var pb = G(p, "Party"); if (pb != null) d["strength"] = Math.Round(Num(G(pb, "EstimatedStrength")), 1); } catch { }
            try
            {
                var mr = p.MemberRoster; if (mr == null) return;
                int inf = 0, rng = 0, cav = 0, hx = 0, wounded = 0, tierSum = 0, n = 0;
                foreach (var e in mr.GetTroopRoster())
                {
                    var ch = e.Character; if (ch == null) continue;
                    int k = e.Number; if (k <= 0) continue;
                    wounded += e.WoundedNumber;
                    if (ch.IsHero) { hx += k; continue; }
                    if (ch.IsMounted) cav += k; else if (ch.IsRanged) rng += k; else inf += k;
                    tierSum += ch.Tier * k; n += k;
                }
                d["inf"] = inf; d["rng"] = rng; d["cav"] = cav; d["heroes"] = hx; d["wounded"] = wounded; d["tier"] = n > 0 ? Math.Round((double)tierSum / n, 2) : 0.0;
            }
            catch { }
        }

        static int Men(CParty p) { try { return p.MemberRoster == null ? 0 : p.MemberRoster.TotalManCount; } catch { return 0; } }

        static bool IsPlayerClan(CClan c) { try { return KingdomRules.IsPlayerClanPublic(c); } catch { return false; } }

        static string FactionId(object f)
        {
            var k = f as CKingdom; if (k != null) return k.StringId;
            var c = f as CClan; if (c != null) return c.StringId;
            return f == null ? "" : Convert.ToString(G(f, "StringId"), IC) ?? "";
        }

        static string PartyId(object p)
        {
            if (p == null) return "";
            var mp = p as CParty; if (mp != null) return mp.StringId;
            var inner = G(p, "MobileParty") as CParty; if (inner != null) return inner.StringId;
            var st = G(p, "Settlement") as CSettlement; if (st != null) return st.StringId;
            return Convert.ToString(G(p, "Id") ?? G(p, "StringId"), IC) ?? "";
        }

        static int Count(object o) { var e = o as IEnumerable; if (e == null) return 0; int n = 0; foreach (var x in e) n++; return n; }
        static string Nm(object o) { try { return o == null ? "" : o.ToString(); } catch { return ""; } }
        static bool Bool(object o) { return o is bool && (bool)o; }
        static double Num(object o) { try { return o == null ? 0 : Convert.ToDouble(o, IC); } catch { return 0; } }
        static double R1(double v) { return Math.Round(v, 1); }
        static double R2(double v) { return Math.Round(v, 2); }
        static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\""); }

        // position: CampaignVec2 (X, Y) or Vec2 (x, y)
        static bool Pos(object v, out double x, out double y)
        {
            x = y = 0;
            if (v == null) return false;
            var ox = G(v, "X") ?? G(v, "x"); var oy = G(v, "Y") ?? G(v, "y");
            if (ox == null || oy == null) return false;
            x = Num(ox); y = Num(oy);
            return !(double.IsNaN(x) || double.IsNaN(y));
        }

        // reflection read with a cache (property first, then field), never throws
        static readonly Dictionary<string, MemberInfo> members = new Dictionary<string, MemberInfo>();
        static object G(object o, string name)
        {
            if (o == null) return null;
            var t = o.GetType(); var ck = t.FullName + "|" + name;
            MemberInfo m;
            lock (members)
            {
                if (!members.TryGetValue(ck, out m))
                {
                    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                    for (var x = t; x != null && m == null; x = x.BaseType)
                    {
                        var p = x.GetProperty(name, F | BindingFlags.DeclaredOnly);
                        if (p != null && p.GetIndexParameters().Length == 0) { m = p; break; }
                        var f = x.GetField(name, F | BindingFlags.DeclaredOnly);
                        if (f != null) m = f;
                    }
                    members[ck] = m;
                }
            }
            try
            {
                var pi = m as PropertyInfo; if (pi != null) return pi.GetValue(o, null);
                var fi = m as FieldInfo; if (fi != null) return fi.GetValue(o);
            }
            catch { }
            return null;
        }
    }
}

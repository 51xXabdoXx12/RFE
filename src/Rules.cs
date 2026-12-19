// =====================================================================================
//  Rules.cs — بيقرا ملفات الإعدادات اللي Aurelion Studio بيكتبها:
//    aurelion/rules.json   : قواعد اللعب (حد المهارة، سرعة الخبرة، سرعة الشهرة)
//    aurelion/prices.json  : أسعار السوق (نسبة مئوية لكل نوع أو لكل حاجة)
//  متعدّلش الملفات دي بإيدك؛ عدّلها من Studio.
// =====================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace Aurelion.Core
{
    public static class Rules
    {
        public static string ModuleDir;
        public static string BuildVersion = "?";

        // Skill cap
        public static bool SkillCapEnabled;
        public static int SkillCapMax = 100;
        public static DateTime SkillCapFromUtc = DateTime.MinValue;
        public static DateTime SkillCapToUtc = DateTime.MinValue;

        // Multipliers (1.0 = بدون تغيير)
        public static float XpMultiplier = 1f;
        public static float RenownMultiplier = 1f;

        // Prices: percent (100 = بدون تغيير)
        public static Dictionary<string, double> TypePercent = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public static Dictionary<string, double> ItemPercent = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        public static bool SkillCapActiveNow
        {
            get
            {
                if (!SkillCapEnabled) return false;
                var now = DateTime.UtcNow;
                return now >= SkillCapFromUtc && now < SkillCapToUtc;
            }
        }

        public static void Load()
        {
            // <Module>\bin\Win64_Shipping_Client\Aurelion.Core.dll  ->  <Module>
            var dll = Assembly.GetExecutingAssembly().Location;
            ModuleDir = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(dll), "..", ".."));
            var dir = Path.Combine(ModuleDir, "aurelion");

            var r = ReadJson(Path.Combine(dir, "rules.json"));
            var b = ReadJson(Path.Combine(dir, "build.json"));
            BuildVersion = Mj.S(b, "version", "?");

            var sc = Mj.D(r, "skillCap");
            SkillCapEnabled = Mj.B(sc, "enabled", false);
            SkillCapMax = (int)Mj.N(sc, "max", 100);
            DateTime start;
            if (DateTime.TryParseExact(Mj.S(sc, "start", ""), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out start))
            {
                // التاريخ بيتكتب بتوقيت القاهرة (UTC+2) في Studio
                SkillCapFromUtc = start.AddHours(-2);
                SkillCapToUtc = SkillCapFromUtc.AddDays(Math.Max(0, Mj.N(sc, "days", 7)));
            }
            XpMultiplier = (float)Mj.N(r, "xpMultiplier", 1);
            RenownMultiplier = (float)Mj.N(r, "renownMultiplier", 1);

            var p = ReadJson(Path.Combine(dir, "prices.json"));
            foreach (var kv in Mj.D(p, "types")) TypePercent[kv.Key] = Mj.ToD(kv.Value, 100);
            foreach (var kv in Mj.D(p, "items")) ItemPercent[kv.Key] = Mj.ToD(kv.Value, 100);

            Log.W("Rules: skillCap=" + SkillCapEnabled + " max=" + SkillCapMax + " " + SkillCapFromUtc.ToString("u") + " -> " + SkillCapToUtc.ToString("u")
                + " xp=" + XpMultiplier + " renown=" + RenownMultiplier + " priceTypes=" + TypePercent.Count + " priceItems=" + ItemPercent.Count);
        }

        static Dictionary<string, object> ReadJson(string path)
        {
            try { if (File.Exists(path)) return Mj.Parse(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
            catch (Exception e) { Log.W("Could not read " + path + ": " + e.Message); }
            return new Dictionary<string, object>();
        }
    }

    // ---------------------------------------------------------------- tiny JSON reader
    public static class Mj
    {
        public static object Parse(string s) { int i = 0; var v = Val(s, ref i); return v; }

        // Used by live rules: reject trailing data without changing existing consumers of Parse.
        public static object ParseSingle(string s)
        {
            if (s == null) throw new FormatException("null JSON input");
            int i = 0; var value = Val(s, ref i); Ws(s, ref i);
            if (i != s.Length) throw new FormatException("trailing or incomplete JSON");
            return value;
        }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Val(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase); i++;
                while (true)
                {
                    Ws(s, ref i); if (i < s.Length && s[i] == '}') { i++; break; }
                    var k = Str(s, ref i); Ws(s, ref i); i++; // :
                    d[k] = Val(s, ref i); Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; break; }
                    throw new FormatException("bad object");
                }
                return d;
            }
            if (c == '[')
            {
                var l = new List<object>(); i++;
                while (true)
                {
                    Ws(s, ref i); if (i < s.Length && s[i] == ']') { i++; break; }
                    l.Add(Val(s, ref i)); Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; break; }
                    throw new FormatException("bad array");
                }
                return l;
            }
            if (c == '"') return Str(s, ref i);
            if (s.Length - i >= 4 && s.Substring(i, 4) == "true") { i += 4; return true; }
            if (s.Length - i >= 5 && s.Substring(i, 5) == "false") { i += 5; return false; }
            if (s.Length - i >= 4 && s.Substring(i, 4) == "null") { i += 4; return null; }
            int st = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }
        static string Str(string s, ref int i)
        {
            var sb = new StringBuilder(); i++;
            while (i < s.Length && s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    i++; char e = s[i];
                    if (e == 'n') sb.Append('\n'); else if (e == 't') sb.Append('\t'); else if (e == 'r') sb.Append('\r');
                    else if (e == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
                    else sb.Append(e);
                }
                else sb.Append(s[i]);
                i++;
            }
            i++; return sb.ToString();
        }

        public static Dictionary<string, object> D(Dictionary<string, object> d, string k)
        {
            object v; if (d != null && d.TryGetValue(k, out v) && v is Dictionary<string, object>) return (Dictionary<string, object>)v;
            return new Dictionary<string, object>();
        }
        public static string S(Dictionary<string, object> d, string k, string def) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : def; }
        public static double N(Dictionary<string, object> d, string k, double def) { object v; return d != null && d.TryGetValue(k, out v) ? ToD(v, def) : def; }
        public static bool B(Dictionary<string, object> d, string k, bool def) { object v; return d != null && d.TryGetValue(k, out v) && v is bool ? (bool)v : def; }
        public static double ToD(object v, double def) { try { return v == null ? def : Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return def; } }
    }

    // ---------------------------------------------------------------- log file: <Module>\aurelion\aurelion.log
    public static class Log
    {
        static string file;
        static readonly object lk = new object();
        public static void Start()
        {
            try
            {
                var dll = Assembly.GetExecutingAssembly().Location;
                var dir = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(dll), "..", "..", "aurelion"));
                Directory.CreateDirectory(dir);
                file = Path.Combine(dir, "aurelion.log");
                // Preserve previous logs; server-side LogKeep handles rotation during operation.
            }
            catch { }
        }
        public static void W(string m)
        {
            try { lock (lk) if (file != null) File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + m + Environment.NewLine); } catch { }
        }
    }
}

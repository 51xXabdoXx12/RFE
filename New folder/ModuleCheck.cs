// ============================================================================================================
//  ModuleCheck.cs (v1, 10/12/2026) — players' games: did the game really load every mod it was started with?
//
//  Why: 10/12 Ahmed's game was started by the launcher with ShyizerArabic (from the Steam Workshop) and the files were
//  on the disk, but the game loaded only Native and Coop — it takes Workshop mods from Steam itself, and Steam did not
//  give it that one. The server then refused the join ("module ShyizerArabic required") and nothing on the player's
//  side said why.
//
//  What this does, once at start: the mods named on the game's command line (what the launcher asked for) and the
//  mods the server needs (aurelion/server.json, "steamMods") are compared with the mods the game actually loaded.
//  Anything missing is written to the player's aurelion log AND to the game's own log (rgl_log) as
//  "Aurelion ModuleCheck: MISSING ..." — the launcher sends that log to the server when the game closes, so the owner
//  sees it in launcher-diag. Read-only: nothing is changed, nothing can stop the game.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class ModuleCheck
    {
        public const string Version = "1";
        public static string Report;   // short text for the server (sent with the first report, if the player gets in)

        public static void Run()
        {
            try
            {
                var u = AccessTools.TypeByName("TaleWorlds.Engine.Utilities");
                if (u == null) return;
                var loadedM = u.GetMethod("GetModulesNames", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
                var cmdM = u.GetMethod("GetCommandLineModuleNames", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (loadedM == null) return;
                var loaded = new HashSet<string>((loadedM.Invoke(null, null) as string[]) ?? new string[0], StringComparer.OrdinalIgnoreCase);
                if (loaded.Count == 0) return;   // too early: nothing to compare with
                var asked = new List<string>();
                if (cmdM != null) { var c = cmdM.Invoke(null, null) as string[]; if (c != null) asked.AddRange(c.Where(x => !string.IsNullOrEmpty(x))); }
                var needed = ServerMods();

                var missing = new List<string>();
                foreach (var id in asked) if (!loaded.Contains(id) && !missing.Contains(id, StringComparer.OrdinalIgnoreCase)) missing.Add(id);
                foreach (var kv in needed) if (!loaded.Contains(kv.Key) && !missing.Contains(kv.Key, StringComparer.OrdinalIgnoreCase)) missing.Add(kv.Key);

                if (missing.Count == 0)
                {
                    Log.W("ModuleCheck v" + Version + ": all " + asked.Count + " mods the game was started with are loaded" + (needed.Count > 0 ? ", and the server's mods (" + string.Join(", ", needed.Keys.ToArray()) + ")" : ""));
                    return;
                }
                var parts = missing.Select(id =>
                {
                    string why;
                    if (needed.ContainsKey(id) && !asked.Contains(id, StringComparer.OrdinalIgnoreCase)) why = "the server needs it, the game was not started with it";
                    else why = "the game was started with it but did not load it (a Steam Workshop mod Steam did not give the game?)";
                    return id + (needed.ContainsKey(id) && needed[id].Length > 0 ? " (" + needed[id] + ")" : "") + ": " + why;
                }).ToArray();
                var text = "Aurelion ModuleCheck: MISSING " + string.Join(" | ", parts) + " — loaded: " + string.Join(", ", loaded.ToArray());
                Log.W(text);
                try { TaleWorlds.Library.Debug.Print(text); } catch { }
                Report = "missing " + string.Join(", ", missing.ToArray());
            }
            catch (Exception e) { Log.W("ModuleCheck: " + e.Message); }
        }

        // aurelion/server.json (written by the Studio): "steamMods": [{ "id": ..., "name": ..., "version": ... }]
        static Dictionary<string, string> ServerMods()
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var f = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(ModuleCheck).Assembly.Location), "..", "..", "aurelion", "server.json"));
                if (!File.Exists(f)) return r;
                var d = Mj.Parse(File.ReadAllText(f)) as Dictionary<string, object>;
                object l;
                if (d == null || !d.TryGetValue("steamMods", out l) || !(l is List<object>)) return r;
                foreach (var o in (List<object>)l)
                {
                    var m = o as Dictionary<string, object>; if (m == null) continue;
                    var id = Mj.S(m, "id", "");
                    if (id.Length > 0 && !r.ContainsKey(id)) r[id] = Mj.S(m, "name", "") + (Mj.S(m, "version", "").Length > 0 ? " " + Mj.S(m, "version", "") : "");
                }
            }
            catch { }
            return r;
        }
    }
}

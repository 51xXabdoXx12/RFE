// ============================================================================================================
//  SaveStats.cs (v1, 10/12/2026) — what the world save is made of, before anything is removed from it.
//  Server only, READ ONLY: counts things, changes nothing.
//
//  The save is 59 MB (7.6 MB compressed) and every join downloads it. Before deciding what could go (old log entries,
//  dead heroes...) we need the numbers. Counted: heroes (alive / dead / children), CharacterObjects (and how many
//  were created during play), items (and crafted ones), parties by kind, the campaign's log entries, issues,
//  quests, map events, settlements' workshops; plus the size of the save files on this PC.
//  Run: Studio "التشخيص" → «قيس الحفظ» (order realm/save-stats), and once 3 min after the server starts.
//  Result: Admin\state\save-stats.json and one line in aurelion.log ("SaveStats: ...").
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class SaveStats
    {
        public const string Version = "1";
        static DateTime autoAt = DateTime.UtcNow.AddMinutes(3); static bool autoDone;

        public static void Tick()
        {
            if (autoDone || DateTime.UtcNow < autoAt) return;
            autoDone = true;
            bool ok; try { Run(out ok); } catch (Exception e) { Log.W("SaveStats: " + e.Message); }
        }

        public static string Run(out bool ok)
        {
            ok = false;
            var cmp = TaleWorlds.CampaignSystem.Campaign.Current;
            if (cmp == null) return "الحملة مش شغالة";
            var d = new Dictionary<string, object>();
            d["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            int alive = 0, dead = 0, kids = 0;
            try { foreach (var h in cmp.AliveHeroes) { alive++; if (h != null && h.IsChild) kids++; } } catch { }
            try { foreach (var h in cmp.DeadOrDisabledHeroes) dead++; } catch { }
            d["heroesAlive"] = alive; d["heroesDeadOrDisabled"] = dead; d["children"] = kids;

            int coAll, coCreated; Objects("TaleWorlds.CampaignSystem.CharacterObject", out coAll, out coCreated);
            d["characterObjects"] = coAll; d["characterObjectsCreatedInPlay"] = coCreated;
            int itAll, itCreated; Objects("TaleWorlds.Core.ItemObject", out itAll, out itCreated);
            d["items"] = itAll; d["itemsCreatedInPlay"] = itCreated;

            var kinds = new Dictionary<string, int>();
            int parties = 0;
            try
            {
                foreach (var p in TaleWorlds.CampaignSystem.Party.MobileParty.All)
                {
                    if (p == null) continue; parties++;
                    string k = p.IsLordParty ? "lords" : p.IsBandit ? "bandits" : p.IsCaravan ? "caravans" : p.IsVillager ? "villagers" : p.IsGarrison ? "garrisons" : p.IsMilitia ? "militia" : "other";
                    int n; kinds.TryGetValue(k, out n); kinds[k] = n + 1;
                }
            }
            catch { }
            d["parties"] = parties; d["partiesByKind"] = kinds.ToDictionary(x => x.Key, x => (object)x.Value);

            d["logEntries"] = CountPath(cmp, "LogEntryHistory", "GameActionLogs");
            d["issues"] = CountPath(cmp, "IssueManager", "Issues");
            d["quests"] = CountPath(cmp, "QuestManager", "Quests");
            d["mapEvents"] = CountPath(cmp, "MapEventManager", "MapEvents");
            int workshops = 0;
            try { foreach (var s in TaleWorlds.CampaignSystem.Settlements.Settlement.All) if (s != null && s.Town != null && s.Town.Workshops != null) workshops += s.Town.Workshops.Length; } catch { }
            d["workshops"] = workshops;

            var files = new List<object>();
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "Game Saves");
                if (Directory.Exists(dir))
                    foreach (var f in new DirectoryInfo(dir).GetFiles("*.sav", SearchOption.AllDirectories).OrderByDescending(x => x.LastWriteTimeUtc).Take(5))
                    {
                        var fd = new Dictionary<string, object>(); fd["name"] = f.Name; fd["mb"] = Math.Round(f.Length / 1048576.0, 1); fd["time"] = f.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                        files.Add(fd);
                    }
            }
            catch { }
            d["saveFiles"] = files;

            var line = "heroes " + alive + " alive (" + kids + " children) + " + dead + " dead/disabled; CharacterObjects " + coAll + " (" + coCreated + " made in play); items " + itAll + " (" + itCreated + " made in play); parties " + parties
                + " (" + string.Join(", ", kinds.OrderByDescending(x => x.Value).Select(x => x.Key + " " + x.Value).ToArray()) + "); log entries " + d["logEntries"] + "; issues " + d["issues"] + "; quests " + d["quests"] + "; map events " + d["mapEvents"] + "; workshops " + workshops
                + (files.Count > 0 ? "; save " + ((Dictionary<string, object>)files[0])["name"] + " " + ((Dictionary<string, object>)files[0])["mb"] + " MB" : "");
            Log.W("SaveStats v" + Version + ": " + line);
            try
            {
                var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "save-stats.json");
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                File.WriteAllText(f, Jw.Write(d), new UTF8Encoding(false));
            }
            catch { }
            ok = true;
            return "✓ " + line;
        }

        // every object of a type in the game's object manager; "made in play" = ids the game or Coop give to new
        // objects (…_Created_…, crafted_…)
        static void Objects(string typeName, out int all, out int created)
        {
            all = 0; created = 0;
            try
            {
                var t = AccessTools.TypeByName(typeName);
                var om = TaleWorlds.ObjectSystem.MBObjectManager.Instance;
                if (t == null || om == null) return;
                var m = om.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(x => x.Name == "GetObjectTypeList" && x.IsGenericMethodDefinition && x.GetParameters().Length == 0);
                if (m == null) return;
                var list = m.MakeGenericMethod(t).Invoke(om, null) as IEnumerable;
                if (list == null) return;
                PropertyInfo sid = null;
                foreach (var o in list)
                {
                    if (o == null) continue; all++;
                    if (sid == null) sid = o.GetType().GetProperty("StringId");
                    var id = sid == null ? "" : Convert.ToString(sid.GetValue(o, null)) ?? "";
                    if (id.IndexOf("_Created_", StringComparison.Ordinal) >= 0 || id.StartsWith("crafted", StringComparison.OrdinalIgnoreCase)) created++;
                }
            }
            catch { }
        }

        static int CountPath(object root, string a, string b)
        {
            try
            {
                var x = Get(root, a); if (x == null) return -1;
                var y = Get(x, b); if (y == null) return -1;
                var c = y as ICollection; if (c != null) return c.Count;
                var cp = y.GetType().GetProperty("Count"); if (cp != null) return Convert.ToInt32(cp.GetValue(y, null));
                int n = 0; var e = y as IEnumerable; if (e != null) foreach (var _ in e) n++;
                return n;
            }
            catch { return -1; }
        }
        static object Get(object o, string name)
        {
            var t = o.GetType();
            var p = AccessTools.Property(t, name); if (p != null) return p.GetValue(o, null);
            var f = AccessTools.Field(t, name); if (f != null) return f.GetValue(o);
            f = AccessTools.Field(t, "_" + char.ToLowerInvariant(name[0]) + name.Substring(1)); if (f != null) return f.GetValue(o);
            return null;
        }
    }
}

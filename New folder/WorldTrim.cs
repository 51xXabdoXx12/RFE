// ============================================================================================================
//  WorldTrim.cs (v1, 18/12/2026) — server: a lighter world (smaller save, faster joins, less memory) without taking
//  anything a player or the game still uses. Studio rules (الخريطة والتوازن): craftedTrim, deadLords, wanderers,
//  notables. The two removals start as DRY RUNS (they only count and report); Ahmed switches "run" on after seeing the
//  report.
//
//  1. craftedTrim — crafted weapons. Every weapon made at a smithy (a player's free smithing, or a smithing order)
//     becomes its own item in the world, and Bannerlord never deletes it, even after it was sold and the market used it
//     up. 18/12: 8,319 crafted items, 8,233 held by nobody (+~100 every 6 hours). Smithing itself is not touched: a new
//     weapon is still made the same way, and every crafted weapon somebody HAS (a hero's equipment, any party's bag, a
//     town's market or stash, a tournament prize, a smithing order, the smithing history) stays. Only the ones that exist
//     nowhere are removed: from CraftingCampaignBehavior's own list (_craftedItemDictionary, saved with the world) and
//     from the game's object list. Who makes them is counted (free smithing / orders, player / AI) — "WorldTrim: crafted
//     in the last hour".
//  2. deadLords — dead lords. Bannerlord removes dead notables and wanderers every week but keeps dead lords forever.
//     18/12: 2,143 dead lords, 1,995 dead for 5+ game years. Each one dead for minYears+ game years, not in a player's
//     clan, with no living child and no living spouse, is first written to Admin\state\dead-lords-archive.jsonl (name,
//     clan, kingdom, culture, birth, death, parents, spouse, children) and then removed with Bannerlord's own
//     CampaignObjectManager.UnregisterDeadHero (the one it uses for dead notables). Runs only while no player is online.
//  3. wanderers — free wanderers (companions waiting in taverns, no clan). New ones are not created above "maxFree";
//     with "trim" on, the excess free ones leave the world a few a day (the hired companions of players and lords are
//     never touched).
//  4. notables — the target number of notables of each kind in each town/village is "percent" of Bannerlord's
//     (100 = unchanged). Lower: fewer new notables are made; NOTE: notables give the volunteers of villages and towns —
//     fewer notables = fewer recruits there.
//  Reports: 5 minutes after start and every 6 hours ("WorldTrim: ..."), plus a line for every real removal batch.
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
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Aurelion.Core
{
    public static class WorldTrim
    {
        public const string Version = "1";
        static bool patched;
        static DateTime nextReport = DateTime.UtcNow.AddMinutes(5), nextWanderTrim = DateTime.MinValue;
        static int madeFreePlayer, madeFreeAi, madeOrderPlayer, madeOrderAi, wanderBlocked;
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state"); } }

        public static void ServerPatch()
        {
            if (patched) return; patched = true;
            try
            {
                var h = new Harmony("aurelion.worldtrim");
                var cb = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignBehaviors.CraftingCampaignBehavior");
                var free = cb == null ? null : AccessTools.Method(cb, "CreateCraftedWeaponInFreeBuildMode");
                var order = cb == null ? null : AccessTools.Method(cb, "CreateCraftedWeaponInCraftingOrderMode");
                if (free != null) h.Patch(free, null, new HarmonyMethod(typeof(WorldTrim).GetMethod("FreePost")));
                if (order != null) h.Patch(order, null, new HarmonyMethod(typeof(WorldTrim).GetMethod("OrderPost")));
                var comp = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignBehaviors.CompanionsCampaignBehavior");
                var spawn = comp == null ? null : AccessTools.Method(comp, "TrySpawnNewCompanion");
                if (spawn != null) h.Patch(spawn, new HarmonyMethod(typeof(WorldTrim).GetMethod("SpawnWandererPre")));
                var nm = AccessTools.TypeByName("TaleWorlds.CampaignSystem.GameComponents.DefaultNotableSpawnModel");
                var tgt = nm == null ? null : AccessTools.Method(nm, "GetTargetNotableCountForSettlement");
                if (tgt != null) h.Patch(tgt, null, new HarmonyMethod(typeof(WorldTrim).GetMethod("NotableTargetPost")));
                Log.W("WorldTrim v" + Version + ": on (crafted weapons, dead lords, free wanderers, notables — removals start as dry runs)");
            }
            catch (Exception e) { Log.W("WorldTrim patch: " + (e.InnerException ?? e).Message); }
        }

        static Dictionary<string, object> R(string k) { return GameRules.Active(k); }
        static bool PlayerHero(Hero h) { try { return h != null && GameRules.IsPlayer(h); } catch { return false; } }

        public static void FreePost(Hero hero) { if (PlayerHero(hero)) madeFreePlayer++; else madeFreeAi++; }
        public static void OrderPost(Hero crafterHero) { if (PlayerHero(crafterHero)) madeOrderPlayer++; else madeOrderAi++; }

        // ---- wanderers -------------------------------------------------------------------------------------
        static List<Hero> FreeWanderers()
        {
            var l = new List<Hero>();
            try
            {
                foreach (var h in Hero.AllAliveHeroes)
                    if (h != null && h.IsWanderer && h.Clan == null && h.CompanionOf == null && h.PartyBelongedTo == null && !PlayerHero(h)) l.Add(h);
            }
            catch { }
            return l;
        }
        public static bool SpawnWandererPre()
        {
            try
            {
                var r = R("wanderers"); if (r == null) return true;
                int max = (int)Mj.N(r, "maxFree", 150);
                if (FreeWanderers().Count >= max) { wanderBlocked++; return false; }
            }
            catch { }
            return true;
        }
        static void TrimWanderers()
        {
            var r = R("wanderers");
            if (r == null || !Mj.B(r, "trim", false) || DateTime.UtcNow < nextWanderTrim) return;
            nextWanderTrim = DateTime.UtcNow.AddMinutes(Math.Max(1, Mj.N(r, "everyMinutes", 10)));
            try
            {
                var free = FreeWanderers(); int max = (int)Mj.N(r, "maxFree", 150);
                int over = free.Count - max; if (over <= 0) return;
                int n = 0, batch = (int)Math.Max(1, Mj.N(r, "perBatch", 3));
                foreach (var h in free.OrderByDescending(x => x.Age).Take(Math.Min(over, batch)))
                {
                    try { TaleWorlds.CampaignSystem.Actions.KillCharacterAction.ApplyByRemove(h, false, true); n++; } catch { }
                }
                if (n > 0) Log.W("WorldTrim: " + n + " free wanderer(s) left the world (" + (free.Count - n) + " free, max " + max + ")");
            }
            catch (Exception e) { Log.W("WorldTrim wanderers: " + e.Message); }
        }

        // ---- notables ---------------------------------------------------------------------------------------
        public static void NotableTargetPost(ref int __result)
        {
            try
            {
                var r = R("notables"); if (r == null || __result <= 0) return;
                double pct = Math.Max(20, Math.Min(100, Mj.N(r, "percent", 100)));
                if (pct >= 100) return;
                __result = Math.Max(1, (int)Math.Round(__result * pct / 100.0));
            }
            catch { }
        }

        // ---- crafted weapons --------------------------------------------------------------------------------
        static object Behaviour(string typeName)
        {
            try
            {
                var c = Campaign.Current; if (c == null) return null;
                var t = AccessTools.TypeByName(typeName);
                var m = typeof(Campaign).GetMethods().FirstOrDefault(x => x.Name == "GetCampaignBehavior" && x.IsGenericMethodDefinition);
                return t == null || m == null ? null : m.MakeGenericMethod(t).Invoke(c, null);
            }
            catch { return null; }
        }
        static void Eq(Equipment e, HashSet<ItemObject> into)
        {
            if (e == null) return;
            for (int i = 0; i < 12; i++) { try { var it = e[i].Item; if (it != null) into.Add(it); } catch { } }
        }
        static void Roster(TaleWorlds.CampaignSystem.Roster.ItemRoster r, HashSet<ItemObject> into)
        {
            if (r == null) return;
            for (int i = 0; i < r.Count; i++) { try { var it = r.GetElementCopyAtIndex(i).EquipmentElement.Item; if (it != null) into.Add(it); } catch { } }
        }
        static void Items(object o, HashSet<ItemObject> into, int depth)
        {
            // any ItemObject reachable from a smithing order / history entry (fields, up to 5 levels)
            if (o == null || depth > 5) return;
            var it = o as ItemObject; if (it != null) { into.Add(it); return; }
            var en = o as IEnumerable; if (en != null && !(o is string)) { foreach (var x in en) Items(x, into, depth + 1); return; }
            var t = o.GetType(); if (t.IsPrimitive || t.IsEnum) return;
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (f.FieldType == typeof(ItemObject) || typeof(IEnumerable).IsAssignableFrom(f.FieldType) || f.FieldType.Namespace != null && f.FieldType.Namespace.StartsWith("TaleWorlds.CampaignSystem.CraftingSystem", StringComparison.Ordinal))
                    try { Items(f.GetValue(o), into, depth + 1); } catch { }
        }
        static HashSet<ItemObject> Held(object crafting)
        {
            var held = new HashSet<ItemObject>();
            try { foreach (var h in Hero.AllAliveHeroes) if (h != null) { Eq(h.BattleEquipment, held); Eq(h.CivilianEquipment, held); } } catch { }
            try { foreach (var h in Hero.DeadOrDisabledHeroes) if (h != null) { Eq(h.BattleEquipment, held); Eq(h.CivilianEquipment, held); } } catch { }
            try { foreach (var p in MobileParty.All) if (p != null) Roster(p.ItemRoster, held); } catch { }
            try { foreach (var s in Settlement.All) if (s != null) { try { Roster(s.ItemRoster, held); } catch { } try { Roster(s.Stash, held); } catch { } } } catch { }
            try { foreach (var co in CharacterObject.All) if (co != null && !co.IsHero) { try { foreach (var e in co.BattleEquipments) Eq(e, held); } catch { } try { foreach (var e in co.CivilianEquipments) Eq(e, held); } catch { } } } catch { }
            try
            {
                var tm = Campaign.Current.TournamentManager;
                foreach (var t in Town.AllTowns) { try { var g = tm.GetTournamentGame(t); if (g != null && g.Prize != null) held.Add(g.Prize); } catch { } }
            }
            catch { }
            try
            {
                if (crafting != null)
                {
                    var orders = AccessTools.Field(crafting.GetType(), "_craftingOrders"); if (orders != null) Items(orders.GetValue(crafting), held, 0);
                    var hist = AccessTools.Field(crafting.GetType(), "_cratingItemsHistory"); if (hist != null) Items(hist.GetValue(crafting), held, 0);
                }
            }
            catch { }
            return held;
        }
        static void Crafted(List<string> lines)
        {
            var r = R("craftedTrim");
            var crafting = Behaviour("TaleWorlds.CampaignSystem.CampaignBehaviors.CraftingCampaignBehavior");
            var df = crafting == null ? null : AccessTools.Field(crafting.GetType(), "_craftedItemDictionary");
            var dict = df == null ? null : df.GetValue(crafting) as IDictionary;
            if (dict == null) { lines.Add("crafted: the smithing list not found"); return; }
            var held = Held(crafting);
            var gone = new List<ItemObject>();
            foreach (var k in dict.Keys) { var it = k as ItemObject; if (it != null && !held.Contains(it)) gone.Add(it); }
            bool run = r != null && Mj.B(r, "run", false) && AdminHost.OnlinePlayerHeroes().Count == 0;
            int removed = 0;
            if (run)
            {
                int max = (int)Math.Max(1, Mj.N(r, "perRun", 2000));
                foreach (var it in gone.Take(max))
                {
                    try { dict.Remove(it); TaleWorlds.ObjectSystem.MBObjectManager.Instance.UnregisterObject(it); removed++; } catch { }
                }
            }
            lines.Add("crafted weapons " + dict.Count + " (+" + removed + " removed now), held by nobody " + (gone.Count - removed) + (r == null ? " (rule off)" : run ? "" : " (dry run — would remove them)")
                + "; made in the last period: free smithing player " + madeFreePlayer + " / AI " + madeFreeAi + ", smithing orders player " + madeOrderPlayer + " / AI " + madeOrderAi);
            madeFreePlayer = madeFreeAi = madeOrderPlayer = madeOrderAi = 0;
        }

        // ---- dead lords -------------------------------------------------------------------------------------
        static void DeadLords(List<string> lines)
        {
            var r = R("deadLords");
            double years = r == null ? 5 : Math.Max(1, Mj.N(r, "minYears", 5));
            var now = CampaignTime.Now;
            var pick = new List<Hero>(); int all = 0, kids = 0, spouse = 0, players = 0, young = 0;
            foreach (var h in Hero.DeadOrDisabledHeroes.ToList())
            {
                if (h == null || !h.IsDead || !h.IsLord) continue;
                all++;
                try { if ((now - h.DeathDay).ToYears < years) { young++; continue; } } catch { young++; continue; }
                if (h.Clan != null && KingdomRules.IsPlayerClanPublic(h.Clan)) { players++; continue; }
                if (h.Children != null && h.Children.Any(c => c != null && c.IsAlive)) { kids++; continue; }
                if (h.Spouse != null && h.Spouse.IsAlive) { spouse++; continue; }
                pick.Add(h);
            }
            bool run = r != null && Mj.B(r, "run", false) && AdminHost.OnlinePlayerHeroes().Count == 0;
            int removed = 0;
            if (run)
            {
                int max = (int)Math.Max(1, Mj.N(r, "perRun", 300));
                var com = Campaign.Current.CampaignObjectManager;
                var un = com == null ? null : AccessTools.Method(com.GetType(), "UnregisterDeadHero");
                if (un != null)
                {
                    var sb = new StringBuilder();
                    var batch = pick.Take(max).ToList();
                    foreach (var h in batch) sb.Append(Archive(h)).Append('\n');
                    try { Directory.CreateDirectory(Dir); File.AppendAllText(Path.Combine(Dir, "dead-lords-archive.jsonl"), sb.ToString(), new UTF8Encoding(false)); }
                    catch (Exception e) { Log.W("WorldTrim dead lords: archive failed, nothing removed: " + e.Message); batch.Clear(); }
                    foreach (var h in batch) { try { un.Invoke(com, new object[] { h }); removed++; } catch { } }
                }
            }
            lines.Add("dead lords " + all + ": dead under " + years.ToString("0", IC) + " years " + young + ", in players' clans " + players + ", with a living child " + kids + ", with a living spouse " + spouse
                + " -> can go " + (pick.Count - removed) + (removed > 0 ? " (" + removed + " archived and removed now)" : r == null ? " (rule off)" : run ? "" : " (dry run)"));
        }
        static string Archive(Hero h)
        {
            Func<Hero, string> id = x => x == null ? "" : x.StringId;
            var d = new Dictionary<string, object>();
            try
            {
                d["id"] = h.StringId; d["name"] = h.Name.ToString(); d["clan"] = h.Clan == null ? "" : h.Clan.Name.ToString(); d["clanId"] = h.Clan == null ? "" : h.Clan.StringId;
                d["kingdom"] = h.MapFaction == null ? "" : h.MapFaction.Name.ToString(); d["culture"] = h.Culture == null ? "" : h.Culture.StringId; d["female"] = h.IsFemale;
                d["born"] = h.BirthDay.ToString(); d["died"] = h.DeathDay.ToString(); d["age"] = (int)h.Age;
                d["father"] = id(h.Father); d["mother"] = id(h.Mother); d["spouse"] = id(h.Spouse);
                d["children"] = h.Children == null ? new List<object>() : h.Children.Where(c => c != null).Select(c => (object)c.StringId).ToList();
                d["archivedAt"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", IC);
            }
            catch { }
            return Jw.Write(d);
        }

        // ---- server tick --------------------------------------------------------------------------------------
        public static void ServerTick()
        {
            if (!patched || Campaign.Current == null) return;
            TrimWanderers();
            if (DateTime.UtcNow < nextReport) return;
            bool running = Mj.B(R("craftedTrim"), "run", false) || Mj.B(R("deadLords"), "run", false);
            nextReport = DateTime.UtcNow.AddMinutes(running ? 15 : 360);   // removals on: look again every 15 min (they act only when nobody is online)
            var lines = new List<string>();
            try { Crafted(lines); } catch (Exception e) { lines.Add("crafted: " + e.Message); }
            try { DeadLords(lines); } catch (Exception e) { lines.Add("dead lords: " + e.Message); }
            try
            {
                var w = FreeWanderers().Count; int hired = 0; foreach (var h in Hero.AllAliveHeroes) if (h != null && h.IsWanderer && (h.Clan != null || h.CompanionOf != null)) hired++;
                int notables = Hero.AllAliveHeroes.Count(h => h != null && h.IsNotable);
                lines.Add("wanderers free " + w + " (max " + Mj.N(R("wanderers"), "maxFree", 150).ToString("0", IC) + ", new ones held back " + wanderBlocked + "), hired " + hired
                    + "; notables " + notables + " (target " + Mj.N(R("notables"), "percent", 100).ToString("0", IC) + "% of Bannerlord's)");
                wanderBlocked = 0;
            }
            catch { }
            foreach (var l in lines) Log.W("WorldTrim: " + l);
        }
    }
}

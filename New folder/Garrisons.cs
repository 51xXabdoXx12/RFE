// =====================================================================================================================
//  system/Garrisons.cs  v1 (13/12/2026) — strong garrisons for the kingdoms era. Studio rule "garrisons" (الخريطة والتوازن).
//  Server decides; the size limit hook runs on players' games too (the same limit is shown there).
//
//  Every castle keeps at least castleMin men and every town at least townMin (Ahmed: castles 700, towns 1500), of good
//  tiers. The AI governor of each fief recruits and trains them — whoever owns it, AI or player kingdom:
//    - every game day (RealmCore event bus "day"), a fief under its minimum gets up to perDay new soldiers of its own
//      culture's troop trees (basic and noble lines), between minTier and maxTier, the higher tiers more often;
//    - every day upgradePercent of the garrison's soldiers under minTier are trained one step (the troop's upgrade line);
//    - the garrison size limit grows to fit (at least minimum x limitPercent / 100);
//    - garrison wages are wagePercent of normal, so kingdoms are not ruined by thousands of men (the treasury layer
//      will pay them later);
//    - a fief under siege or in a battle is skipped that day (no men appear inside a siege);
//    - food: the big garrison eats only foodPercent of what it normally would (the realm feeds it), except during a
//      siege, when the town lives on its own stock as before — so towns do not starve in peace, and sieges still bite.
//  All changes go through the game's own roster (TroopRoster.AddToCounts), which Coop sends to every player.
//  Report every 30 min: fiefs under minimum, men added, men trained.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using EN = TaleWorlds.CampaignSystem.ExplainedNumber;

namespace Aurelion.Core
{
    public static class Garrisons
    {
        public const string Version = "1";
        static readonly TaleWorlds.Localization.TextObject Tag = new TaleWorlds.Localization.TextObject("Aurelion");
        static object patchedCampaign; static Harmony harmony; static bool subscribed;
        static int added, trained, under, skipped;
        static readonly Random rnd = new Random();

        static Dictionary<string, object> R() { return GameRules.Active("garrisons"); }
        static double P(Dictionary<string, object> r, string k, double d) { return Mj.N(r, k, d); }

        // ------------------------------------------------------------ hooks (server and players' games)
        public static void Patch()
        {
            var camp = Campaign.Current;
            if (camp == null || ReferenceEquals(camp, patchedCampaign)) return;
            var models = camp.Models; if (models == null) return;
            patchedCampaign = camp;
            if (harmony == null) harmony = new Harmony("aurelion.garrisons");
            int ok = 0;
            ok += Hook(models, "PartySizeLimitModel", "CalculateGarrisonPartySizeLimit", 2, "LimitPost");
            ok += Hook(models, "PartyWageModel", "GetTotalWage", 3, "WagePost");
            ok += Hook(models, "SettlementFoodModel", "CalculateTownFoodStocksChange", 3, "FoodPost");
            Log.W("Garrisons v" + Version + ": " + ok + "/3 game models hooked");
        }
        static readonly HashSet<MethodBase> done = new HashSet<MethodBase>();
        static int Hook(object models, string model, string method, int n, string fix)
        {
            try
            {
                var prop = models.GetType().GetProperty(model, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var inst = prop == null ? null : prop.GetValue(models, null);
                MethodInfo m = null;
                for (var ty = inst == null ? null : inst.GetType(); ty != null && m == null; ty = ty.BaseType)
                    m = ty.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).FirstOrDefault(x => x.Name == method && x.GetParameters().Length == n && !x.IsAbstract);
                if (m == null) { Log.W("Garrisons: " + model + "." + method + " not found"); return 0; }
                if (!done.Contains(m))
                {
                    var hm = new HarmonyMethod(typeof(Garrisons).GetMethod(fix, BindingFlags.Static | BindingFlags.Public)); hm.priority = Priority.Last;
                    harmony.Patch(m, null, hm); done.Add(m);
                }
                return 1;
            }
            catch (Exception e) { Log.W("Garrisons hook " + method + ": " + (e.InnerException ?? e).Message); return 0; }
        }

        static int MinFor(Settlement s, Dictionary<string, object> r)
        {
            if (s == null || s.Town == null) return 0;
            return (int)(s.IsCastle ? P(r, "castleMin", 700) : P(r, "townMin", 1500));
        }

        public static void LimitPost(Settlement __0, ref EN __result)
        {
            try
            {
                var r = R(); if (r == null || __0 == null) return;
                int want = (int)(MinFor(__0, r) * P(r, "limitPercent", 150) / 100.0);
                float cur = __result.ResultNumber;
                if (want <= cur) return;
                float f = 1f + __result.SumOfFactors;
                __result.Add(f > 0.05f ? (want - cur) / f : want - cur, Tag, null);
            }
            catch { }
        }

        public static void WagePost(MobileParty __0, ref EN __result)
        {
            try
            {
                var r = R(); if (r == null || __0 == null || !__0.IsGarrison) return;
                double pct = P(r, "wagePercent", 5);
                float cur = __result.ResultNumber; if (cur <= 0 || Math.Abs(pct - 100) < 0.01) return;
                float delta = (float)(cur * pct / 100.0 - cur);
                float f = 1f + __result.SumOfFactors;
                __result.Add(f > 0.05f ? delta / f : delta, Tag, null);
            }
            catch { }
        }

        public static void FoodPost(Town __0, ref EN __result)
        {
            try
            {
                var r = R(); if (r == null || __0 == null || __0.Settlement == null || __0.Settlement.IsUnderSiege) return;
                var g = __0.GarrisonParty; if (g == null || g.MemberRoster == null) return;
                double pct = P(r, "foodPercent", 25); if (pct >= 100) return;
                int per = 20;
                try { per = Math.Max(1, Campaign.Current.Models.SettlementFoodModel.NumberOfMenOnGarrisonToEatOneFood); } catch { }
                float back = (float)(g.MemberRoster.TotalManCount / (double)per * (100 - pct) / 100.0);
                if (back <= 0) return;
                float f = 1f + __result.SumOfFactors;
                __result.Add(f > 0.05f ? back / f : back, Tag, null);
            }
            catch { }
        }

        // ------------------------------------------------------------ daily recruiting and training (server, game thread)
        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            if (!subscribed) { subscribed = true; RealmCore.On("day", e => Daily()); }
            Report();
        }

        static readonly Dictionary<CultureObject, List<CharacterObject>> trees = new Dictionary<CultureObject, List<CharacterObject>>();
        static List<CharacterObject> TreeOf(CultureObject c)
        {
            List<CharacterObject> l;
            if (c == null) return new List<CharacterObject>();
            if (trees.TryGetValue(c, out l)) return l;
            l = new List<CharacterObject>(); var seen = new HashSet<CharacterObject>();
            var q = new Queue<CharacterObject>();
            if (c.BasicTroop != null) q.Enqueue(c.BasicTroop);
            if (c.EliteBasicTroop != null) q.Enqueue(c.EliteBasicTroop);
            while (q.Count > 0)
            {
                var t = q.Dequeue();
                if (t == null || !seen.Add(t) || t.IsHero) continue;
                l.Add(t);
                if (t.UpgradeTargets != null) foreach (var u in t.UpgradeTargets) q.Enqueue(u);
            }
            trees[c] = l; return l;
        }

        static CharacterObject Pick(List<CharacterObject> tree, int minTier, int maxTier)
        {
            var pool = tree.Where(t => t.Tier >= minTier && t.Tier <= maxTier).ToList();
            if (pool.Count == 0) pool = tree.Where(t => t.Tier >= minTier).ToList();
            if (pool.Count == 0) pool = tree;
            if (pool.Count == 0) return null;
            int total = pool.Sum(t => 1 + t.Tier);   // higher tiers a bit more often
            int x = rnd.Next(total);
            foreach (var t in pool) { x -= 1 + t.Tier; if (x < 0) return t; }
            return pool[pool.Count - 1];
        }

        static void Daily()
        {
            var r = R(); if (r == null) return;
            int perDay = (int)P(r, "perDay", 60), minTier = (int)P(r, "minTier", 3), maxTier = (int)P(r, "maxTier", 5);
            double upPct = P(r, "upgradePercent", 5);
            foreach (var s in Settlement.All)
            {
                if (s == null || !s.IsFortification || s.Town == null) continue;
                try
                {
                    var g = s.Town.GarrisonParty;
                    if (g == null || g.MemberRoster == null) continue;
                    if (s.IsUnderSiege || g.MapEvent != null || s.Party.MapEvent != null) { skipped++; continue; }
                    var tree = TreeOf(s.Culture ?? s.Town.Culture);
                    if (tree.Count == 0) continue;
                    int min = MinFor(s, r), have = g.MemberRoster.TotalManCount;
                    if (have < min)
                    {
                        under++;
                        int add = Math.Min(perDay, min - have);
                        for (int i = 0; i < add; )
                        {
                            var t = Pick(tree, minTier, maxTier); if (t == null) break;
                            int n = Math.Min(add - i, 5 + rnd.Next(10));
                            g.MemberRoster.AddToCounts(t, n, false, 0, 0, true, -1);
                            i += n; added += n;
                        }
                    }
                    if (upPct > 0)
                    {
                        foreach (var el in g.MemberRoster.GetTroopRoster().ToList())
                        {
                            var t = el.Character;
                            if (t == null || t.IsHero || t.Tier >= minTier || t.UpgradeTargets == null || t.UpgradeTargets.Length == 0) continue;
                            int n = (int)Math.Floor((el.Number - el.WoundedNumber) * upPct / 100.0);
                            if (n <= 0) continue;
                            var to = t.UpgradeTargets[rnd.Next(t.UpgradeTargets.Length)];
                            g.MemberRoster.AddToCounts(t, -n, false, 0, 0, true, -1);
                            g.MemberRoster.AddToCounts(to, n, false, 0, 0, true, -1);
                            trained += n;
                        }
                    }
                }
                catch (Exception e) { Log.W("Garrisons: " + s.Name + ": " + (e.InnerException ?? e).Message); }
            }
        }

        static DateTime nextReport = DateTime.UtcNow.AddMinutes(30);
        static void Report()
        {
            var now = DateTime.UtcNow; if (now < nextReport) return;
            nextReport = now.AddMinutes(30);
            if (R() == null) return;
            Log.W("Garrisons: last 30 min: " + added + " soldier(s) recruited into " + under + " fief garrison(s) under their minimum, " + trained + " trained, " + skipped + " fief-day(s) skipped (siege/battle)");
            added = trained = under = skipped = 0;
        }
    }
}

// ============================================================================================================
//  Looters.cs (v4, 14/12/2026: "minParties" = a floor under the game's limit, so the count stays between minParties and
//  maxParties (Ahmed: 150-200). v3: the remover's whole call chain in the 30-min report. v2, 12/12/2026: new looter parties are not put down next to a lord's party. The 12/12 audit: lords
//  attacked looters the second they appeared, 28 battles a minute, 15,466 in 9 hours, one lord fought 149 looter
//  parties; each battle left objects in Coop's registry. "awayFromLords" = the spawn spot is tried again (up to 6
//  times) until no active lord party is within that distance; if none is clear, the farthest spot is used.
//  "awayAll": the same for the other bandits' parties. The 30-min line says how many spots were moved.
//  v1.2, 10/12/2026: the 30-min report also says WHO removed the looter parties (caller on the stack); v1.1, 09/12/2026 12:40: the 30-min report also counts looter parties removed and how long they lived,
//  to explain 1357 spawned in 33 min while the map only went from 133 to 141; v1, 09/12/2026) — how many looters on the map and how big their parties are, from the Studio.
//  Server only (the server spawns the parties; Coop sends them and their troops to the players).
//
//  Studio rule "looters" (قواعد اللعب ← العالم):
//    countPercent  the game's looter limit x this % (100 = as the game). The game's limit is
//                  min(infested hideouts x 7, the bandit model's maximum); WorldLimits caps that maximum at its
//                  maxLooterParties (190) — this rule's maxParties replaces that cap while the rule is on.
//    maxParties    never more looter parties than this on the map (0 = no cap of ours).
//    spawnPercent  how fast the missing parties come back (the game fills a share of the gap every hour) x this %.
//    sizePercent   every NEW looter party gets its troops x this % (existing parties stay as they are).
//    bandits       sizePercent also for the other bandits' new parties (desert, forest, mountain, sea, steppe).
//  The Coop panel's own multipliers (maximumLootersMultiplier / looterPartySizeMultiplier in mod-config.json) still
//  work on top of this when they reach the server; this rule does not need them.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using CClan = TaleWorlds.CampaignSystem.Clan;
using CParty = TaleWorlds.CampaignSystem.Party.MobileParty;

namespace Aurelion.Core
{
    public static class Looters
    {
        public const string Version = "4";
        static int spotsClear, spotsMoved, spotsFar, townsClear, townsMoved, townsFar; static bool inRetry, inTownRetry; static MethodInfo spawnPos, spawnTown;
        static int bigger, extraTroops, spawnedL, removedL, removedInBattle, lifeN;
        static double lifeMinutes;
        static readonly Dictionary<object, DateTime> born = new Dictionary<object, DateTime>();
        static readonly Dictionary<string, int> removedBy = new Dictionary<string, int>();
        static DateTime nextReport = DateTime.MinValue;

        public static int TryPatch(Harmony h)
        {
            try
            {
                var b = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.CampaignBehaviors.BanditSpawnCampaignBehavior");
                if (b == null) { Log.W("Looters: BanditSpawnCampaignBehavior not found, rule OFF"); return -1; }
                int n = 0;
                var lim = AccessTools.Method(b, "GetCurrentLimitForLooters", new[] { typeof(CClan) });
                if (lim != null && lim.ReturnType == typeof(int)) { h.Patch(lim, null, new HarmonyMethod(typeof(Looters).GetMethod("LimitPost", BindingFlags.Static | BindingFlags.Public)) { priority = Priority.Last }); n++; }
                var sp = AccessTools.Method(b, "SpawnLooters");
                if (sp != null) { h.Patch(sp, new HarmonyMethod(typeof(Looters).GetMethod("SpawnPre", BindingFlags.Static | BindingFlags.Public))); n++; }
                var init = AccessTools.Method(b, "InitializeBanditParty");
                if (init != null) { h.Patch(init, null, new HarmonyMethod(typeof(Looters).GetMethod("InitPost", BindingFlags.Static | BindingFlags.Public))); n++; }
                // v2: where a new bandit party is put down (around a settlement / hideout)
                spawnTown = AccessTools.Method(b, "SelectARandomSettlementForLooterParty");
                if (spawnTown != null) h.Patch(spawnTown, null, new HarmonyMethod(typeof(Looters).GetMethod("SpawnTownPost", BindingFlags.Static | BindingFlags.Public)));
                spawnPos = AccessTools.Method(b, "GetSpawnPositionAroundSettlement");
                if (spawnPos != null) { h.Patch(spawnPos, null, new HarmonyMethod(typeof(Looters).GetMethod("SpawnPosPost", BindingFlags.Static | BindingFlags.Public))); n++; }
                var rp = AccessTools.Method(typeof(CParty), "RemoveParty");
                if (rp != null) h.Patch(rp, new HarmonyMethod(typeof(Looters).GetMethod("RemovePre", BindingFlags.Static | BindingFlags.Public)));
                Log.W("Looters v" + Version + ": " + n + "/4 hooks (looter limit, spawn speed, size of new parties, spawn spot away from lords)");
                return n == 0 ? -1 : n;
            }
            catch (Exception e) { Log.W("Looters setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static Dictionary<string, object> Rule() { return Life.Server ? GameRules.Active("looters") : null; }
        static double Pct(Dictionary<string, object> r, string k, double def, double min, double max)
        {
            double v = Mj.N(r, k, def);
            if (double.IsNaN(v)) v = def;
            return Math.Max(min, Math.Min(max, v)) / 100.0;
        }

        // the game's limit for the looters clan
        public static void LimitPost(CClan __0, ref int __result)
        {
            try
            {
                var r = Rule();
                if (r == null) return;
                double f = Pct(r, "countPercent", 100, 10, 500);
                int v = (int)Math.Round(__result * f);
                int cap = (int)Mj.N(r, "maxParties", 250);
                // v4 (14/12 05:30, Ahmed: "150 to 200 on the whole map, no more, no less"): the game's limit is also
                // min(hideouts x 7, ...), and we cut the hideouts: the floor lifts it back to minParties
                int floor = (int)Mj.N(r, "minParties", 0);
                if (floor > 0 && v < floor) v = floor;
                if (cap > 0 && v > cap) v = cap;
                if (v < 0) v = 0;
                __result = v;
            }
            catch { }
        }

        // the share of the gap filled this hour
        public static void SpawnPre(ref float __1)
        {
            try
            {
                var r = Rule();
                if (r == null) return;
                double f = Pct(r, "spawnPercent", 100, 10, 1000);
                __1 = (float)Math.Min(1.0, __1 * f);
            }
            catch { }
        }

        // v2: the spot a new bandit party gets; moved away from lord parties (Studio "awayFromLords", 0 = off)
        public static void SpawnPosPost(object __instance, CClan __0, object __1, ref TaleWorlds.CampaignSystem.CampaignVec2 __result)
        {
            if (inRetry) return;
            try
            {
                var r = Rule();
                if (r == null || __0 == null || spawnPos == null) return;
                double away = Math.Max(0, Math.Min(60, Mj.N(r, "awayFromLords", 12)));
                if (away <= 0) return;
                bool looters = __0.StringId == "looters";
                if (!looters && !Life.Bo(r, "awayAll", false)) return;
                double d0 = NearestLord(__result);
                if (d0 > away) { spotsClear++; return; }
                var best = __result; double bestD = d0;
                inRetry = true;
                try
                {
                    for (int i = 0; i < 6; i++)
                    {
                        var v = (TaleWorlds.CampaignSystem.CampaignVec2)spawnPos.Invoke(__instance, new object[] { __0, __1 });
                        double d = NearestLord(v);
                        if (d > away) { __result = v; spotsMoved++; return; }
                        if (d > bestD) { best = v; bestD = d; }
                    }
                }
                finally { inRetry = false; }
                __result = best; spotsFar++;
            }
            catch { inRetry = false; }
        }
        // v2: the settlement new looters appear around: not one with a lord's party in it or next to it (lords in a
        // town come out and attack them at once); up to 6 other picks, else the one farthest from lords
        public static void SpawnTownPost(object __instance, object[] __args, ref TaleWorlds.CampaignSystem.Settlements.Settlement __result)
        {
            if (inTownRetry || __result == null) return;
            try
            {
                var r = Rule();
                if (r == null || spawnTown == null) return;
                double away = Math.Max(0, Math.Min(60, Mj.N(r, "awayFromLords", 12)));
                if (away <= 0) return;
                double d0 = NearestLord(__result.Position, true);
                if (d0 > away) { townsClear++; return; }
                var best = __result; double bestD = d0;
                inTownRetry = true;
                try
                {
                    for (int i = 0; i < 6; i++)
                    {
                        var st = spawnTown.Invoke(__instance, __args) as TaleWorlds.CampaignSystem.Settlements.Settlement;
                        if (st == null) continue;
                        double d = NearestLord(st.Position, true);
                        if (d > away) { __result = st; townsMoved++; return; }
                        if (d > bestD) { best = st; bestD = d; }
                    }
                }
                finally { inTownRetry = false; }
                __result = best; townsFar++;
            }
            catch { inTownRetry = false; }
        }

        static double NearestLord(TaleWorlds.CampaignSystem.CampaignVec2 v) { return NearestLord(v, false); }
        static double NearestLord(TaleWorlds.CampaignSystem.CampaignVec2 v, bool alsoInside)
        {
            double best = 1e9;
            try
            {
                foreach (var mp in CParty.AllLordParties)
                {
                    if (mp == null || !mp.IsActive || (!alsoInside && mp.CurrentSettlement != null)) continue;
                    var d = mp.Position.Distance(v);
                    if (d < best) best = d;
                }
            }
            catch { }
            return best;
        }

        static void Report()
        {
            int alive = 0; long men = 0;
            try { foreach (var p in CParty.AllBanditParties) if (p != null && p.ActualClan != null && p.ActualClan.StringId == "looters") { alive++; men += p.MemberRoster == null ? 0 : p.MemberRoster.TotalManCount; } } catch { }
            Log.W("Looters: last 30 min: " + spawnedL + " looter parties spawned, " + removedL + " removed (" + removedInBattle + " in a battle"
                + (lifeN > 0 ? ", the new ones lived " + (lifeMinutes / lifeN).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " min on average" : "") + "); "
                + bigger + " resized (" + (extraTroops >= 0 ? "+" : "") + extraTroops + " troops); on the map now " + alive + " looter parties, " + men + " men (" + (alive > 0 ? (men / (double)alive).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "0") + " each)");
            string by;
            lock (born) { by = string.Join(", ", removedBy.OrderByDescending(x => x.Value).Take(6).Select(x => x.Key + " " + x.Value).ToArray()); removedBy.Clear(); }
            if (by.Length > 0) Log.W("Looters: removed by: " + by);
            if (spotsClear + spotsMoved + spotsFar + townsClear + townsMoved + townsFar > 0)
                Log.W("Looters: spawn places: settlements " + townsClear + " clear / " + townsMoved + " changed / " + townsFar + " none clear; spots " + spotsClear + " clear / " + spotsMoved + " moved away from a lord / " + spotsFar + " none clear (the farthest used)");
            spotsClear = 0; spotsMoved = 0; spotsFar = 0; townsClear = 0; townsMoved = 0; townsFar = 0;
            bigger = 0; extraTroops = 0; spawnedL = 0; removedL = 0; removedInBattle = 0; lifeMinutes = 0; lifeN = 0;
        }

        // any party leaving the game: count the looters (how long they lived, in a battle or not)
        public static void RemovePre(CParty __instance)
        {
            try
            {
                if (!Life.Server || __instance == null || __instance.ActualClan == null || __instance.ActualClan.StringId != "looters") return;
                removedL++;
                try { if (__instance.MapEvent != null) removedInBattle++; } catch { }
                // v1.2 (10/12): WHO removes them (864 spawned and 864 removed in 30 min, ~2 min of life, "0 in a battle"):
                // the first game method on the stack that is not the removal itself, counted per caller
                try
                {
                    var st = new System.Diagnostics.StackTrace(1, false);
                    // v3 (14/12): the whole chain (up to 5 frames, lambdas included with their outer type): "GameThread.Run" alone
                    // did not say whose job it was
                    var chain = new List<string>();
                    for (int i = 0; i < st.FrameCount && i < 24 && chain.Count < 5; i++)
                    {
                        var m = st.GetFrame(i).GetMethod(); if (m == null) continue;
                        var t = m.DeclaringType; if (t == null) continue; var tn = t.Name;
                        if (tn == "Looters" || m.Name.StartsWith("DMD") || (t.Namespace != null && t.Namespace.StartsWith("HarmonyLib"))) continue;
                        var outer = t.DeclaringType != null ? t.DeclaringType.Name + "/" : "";
                        chain.Add(outer + tn + "." + m.Name);
                    }
                    string who = chain.Count == 0 ? "?" : string.Join(" < ", chain.ToArray());
                    lock (born) { int n; removedBy.TryGetValue(who, out n); removedBy[who] = n + 1; }
                }
                catch { }
                DateTime b;
                lock (born) { if (born.TryGetValue(__instance, out b)) { lifeMinutes += (DateTime.UtcNow - b).TotalMinutes; lifeN++; born.Remove(__instance); } }
            }
            catch { }
        }

        // a new bandit party was just filled from its template: more troops of the same kinds
        public static void InitPost(CParty __0, CClan __1)
        {
            try
            {
                var r = Rule();
                if (r == null || __0 == null || __1 == null) return;
                bool looters = __1.StringId == "looters";
                if (looters) { spawnedL++; lock (born) { born[__0] = DateTime.UtcNow; if (born.Count > 20000) born.Clear(); } }
                if (!looters && !Life.Bo(r, "bandits", false)) return;
                double f = Pct(r, "sizePercent", 100, 50, 400);
                if (Math.Abs(f - 1.0) < 0.01) return;
                var roster = __0.MemberRoster;
                if (roster == null) return;
                int added = 0;
                var list = roster.GetTroopRoster().ToList();   // a copy: the roster changes below
                foreach (var e in list)
                {
                    if (e.Character == null || e.Character.IsHero || e.Number <= 0) continue;
                    int want = (int)Math.Round(e.Number * f);
                    int diff = want - e.Number;
                    if (diff == 0) continue;
                    if (diff < 0 && e.Number + diff < 1) diff = 1 - e.Number;   // never empty a troop line
                    roster.AddToCounts(e.Character, diff);
                    added += diff;
                }
                if (added != 0) { bigger++; extraTroops += added; }
                if (DateTime.UtcNow >= nextReport)
                {
                    if (nextReport != DateTime.MinValue) Report();
                    nextReport = DateTime.UtcNow.AddMinutes(30);
                }
            }
            catch (Exception e) { Log.W("Looters size: " + e.Message); }
        }
    }
}

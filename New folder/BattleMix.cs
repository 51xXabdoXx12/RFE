// ============================================================================================================
//  BattleMix.cs (v1, 03/12/2026) — the troops a party brings into a battle follow a fixed mix.
//
//  Coop lines up each party's troops for a battle in roster order (BattleTroopReserveBuilder.FlattenParty)
//  and hands them out one by one from the front: the first wave and every reinforcement come from that line.
//  So a party whose roster starts with 300 archers entered with 300 archers.
//
//  This reorders that line, on the server, before Coop sends it to the players' PCs (everyone gets the same
//  line): heroes stay first, in their order; the troops after them are interleaved so that any first part of
//  the line keeps about 45 % archers, 35 % infantry, 20 % cavalry (horse archers count as cavalry). When a
//  kind runs out, the others fill its place. Inside a kind the roster order is kept (best troops first as before).
//  Lines Coop built in a special order (ambush supply orders) are left alone.
//
//  Settings: C:\ProgramData\Aurelion\Admin\battle-mix.json (written with the defaults if missing, re-read every 30 s)
//    {"enabled": true, "archers": 45, "infantry": 35, "cavalry": 20}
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
    public static class BattleMix
    {
        public const int Version = 1;
        static volatile bool enabled = true;
        static double wArch = 45, wInf = 35, wCav = 20;
        static DateTime stamp = DateTime.MinValue, nextLoad = DateTime.MinValue;
        const string Defaults =
            "{\r\n" +
            "  \"enabled\": true,\r\n" +
            "  \"archers\": 45,\r\n" +
            "  \"infantry\": 35,\r\n" +
            "  \"cavalry\": 20,\r\n" +
            "  \"help\": \"Share of each kind in the troops a party brings into a battle (first wave and every reinforcement). Horse archers count as cavalry. Heroes always come first. A kind the party does not have is filled by the others.\"\r\n" +
            "}\r\n";

        public static void Load(string dir)
        {
            var now = DateTime.UtcNow;
            if (now < nextLoad) return;
            nextLoad = now.AddSeconds(30);
            try
            {
                var f = Path.Combine(dir, "battle-mix.json");
                if (!File.Exists(f)) { Directory.CreateDirectory(dir); File.WriteAllText(f, Defaults, new UTF8Encoding(false)); }
                var t = File.GetLastWriteTimeUtc(f);
                if (t == stamp) return;
                stamp = t;
                var d = Mj.Parse(File.ReadAllText(f)) as Dictionary<string, object>;
                if (d == null) { Log.W("battle-mix.json: not valid JSON, keeping the current values"); return; }
                var a = Math.Max(0, Mj.N(d, "archers", 45)); var i = Math.Max(0, Mj.N(d, "infantry", 35)); var c = Math.Max(0, Mj.N(d, "cavalry", 20));
                if (a + i + c <= 0) { a = 45; i = 35; c = 20; }
                wArch = a; wInf = i; wCav = c;
                enabled = Mj.B(d, "enabled", true);
                Log.W("battle-mix.json: " + (enabled ? "on" : "OFF") + ", archers " + a.ToString("0", CultureInfo.InvariantCulture) + " / infantry " + i.ToString("0", CultureInfo.InvariantCulture)
                    + " / cavalry " + c.ToString("0", CultureInfo.InvariantCulture));
            }
            catch (Exception e) { Log.W("battle-mix.json: " + e.Message); }
        }

        // 1 = on, 0 = Coop not loaded yet, -1 = failed for good
        public static int TryPatch(Harmony h)
        {
            try
            {
                var b = Battle.FindType("GameInterface", "GameInterface.Services.MapEvents.TroopSupply.BattleTroopReserveBuilder");
                if (b == null) return 0;
                var m = AccessTools.Method(b, "FlattenParty");
                var et = Battle.FindType("GameInterface", "GameInterface.Services.MapEvents.TroopSupply.TroopReserveEntry");
                if (m == null || et == null) { Log.W("BattleMix: Coop's troop line builder not found, troop mix OFF"); return -1; }
                entSeed = et.GetProperty("Seed"); entClass = et.GetProperty("FormationClass"); entOrder = et.GetProperty("SupplyOrder");
                if (entSeed == null || entClass == null || m.ReturnType.GetGenericArguments().FirstOrDefault() != et)
                { Log.W("BattleMix: Coop's troop line is not what this code expects, troop mix OFF"); return -1; }
                h.Patch(m, null, new HarmonyMethod(typeof(BattleMix).GetMethod("FlattenPostfix", BindingFlags.Static | BindingFlags.Public)));
                Log.W("BattleMix v" + Version + ": troop mix ready (server)");
                return 1;
            }
            catch (Exception e) { Log.W("BattleMix setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static PropertyInfo entSeed, entClass, entOrder;
        static FieldInfo rosterField; static PropertyInfo elTroop, elDesc, descSeed, troopIsHero, partyName;
        static DateTime quietUntil = DateTime.MinValue;

        // FormationClass: 0 Infantry, 1 Ranged, 2 Cavalry, 3 HorseArcher, 4 NumberOfDefaultFormations/Skirmisher, 5 HeavyInfantry, 6 LightCavalry, 7 HeavyCavalry
        static int Kind(int fc)
        {
            switch (fc)
            {
                case 1: return 0;                       // archers
                case 2: case 3: case 6: case 7: return 2; // cavalry (and horse archers)
                default: return 1;                      // infantry (incl. skirmishers, heavy infantry)
            }
        }

        // __0 = MapEventParty, __1 = supplyOrders (null unless Coop builds an ambush order), __result = List<TroopReserveEntry>
        public static void FlattenPostfix(object __0, object __1, object __result)
        {
            if (!enabled || __1 != null || __result == null || __0 == null) return;
            try
            {
                var list = __result as IList;
                if (list == null || list.Count < 3) return;
                // hero seeds from the party's flattened roster
                var heroes = new HashSet<int>();
                if (rosterField == null) rosterField = AccessTools.Field(__0.GetType(), "_roster");
                var roster = rosterField == null ? null : rosterField.GetValue(__0) as IEnumerable;
                if (roster != null)
                    foreach (var el in roster)
                    {
                        if (elTroop == null) { var t = el.GetType(); elTroop = t.GetProperty("Troop"); elDesc = t.GetProperty("Descriptor"); }
                        var troop = elTroop.GetValue(el, null);
                        if (troop == null) continue;
                        if (troopIsHero == null) troopIsHero = troop.GetType().GetProperty("IsHero");
                        if (!(bool)troopIsHero.GetValue(troop, null)) continue;
                        var desc = elDesc.GetValue(el, null);
                        if (descSeed == null) descSeed = desc.GetType().GetProperty("UniqueSeed");
                        heroes.Add((int)descSeed.GetValue(desc, null));
                    }
                var head = new List<object>();
                var q = new[] { new List<object>(), new List<object>(), new List<object>() };
                foreach (var e in list)
                {
                    if (entOrder != null && (int)entOrder.GetValue(e, null) != 0) return;   // an ordered line: leave it
                    if (heroes.Contains((int)entSeed.GetValue(e, null))) head.Add(e);
                    else q[Kind((int)entClass.GetValue(e, null))].Add(e);
                }
                int kinds = q.Count(x => x.Count > 0);
                if (kinds < 2) return;                   // one kind only: nothing to mix
                var w = new[] { wArch, wInf, wCav };
                var taken = new int[3]; var pos = new int[3];
                var outList = new List<object>(list.Count);
                outList.AddRange(head);
                int n = 0, total = q[0].Count + q[1].Count + q[2].Count;
                while (n < total)
                {
                    // the kind furthest behind its share (among kinds that still have troops); ties: archers, infantry, cavalry
                    double wsum = 0; for (int k = 0; k < 3; k++) if (pos[k] < q[k].Count) wsum += w[k];
                    int best = -1; double bestGap = double.MinValue;
                    for (int k = 0; k < 3; k++)
                    {
                        if (pos[k] >= q[k].Count) continue;
                        var share = wsum > 0 ? w[k] / wsum : 1.0 / 3;
                        var gap = share * (n + 1) - taken[k];
                        if (gap > bestGap + 1e-9) { bestGap = gap; best = k; }
                    }
                    outList.Add(q[best][pos[best]++]); taken[best]++; n++;
                }
                if (outList.Count != list.Count) return;  // safety: never lose or add a troop
                for (int i = 0; i < outList.Count; i++) list[i] = outList[i];
                mixed++;
            }
            catch (Exception e)
            {
                if (DateTime.UtcNow >= quietUntil) { quietUntil = DateTime.UtcNow.AddMinutes(2); Log.W("BattleMix: " + (e.InnerException ?? e).Message + " (this party keeps Coop's order)"); }
            }
        }
        // ---- the hardest Combat AI ("Realistic") on every PC and on the server (the server's value goes into the save
        //      every joining player loads; each PC also sets it for itself, because the PC that hosts a battle runs the AI)
        static DateTime nextHard = DateTime.MinValue; static PropertyInfo combatAi; static Type campT; static object realistic; static bool hardLogged;
        public static void HardAI()
        {
            var now = DateTime.UtcNow;
            if (now < nextHard) return;
            nextHard = now.AddSeconds(10);
            try
            {
                if (campT == null) campT = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Campaign");
                if (campT == null) return;
                var cur = campT.GetProperty("Current", BindingFlags.Static | BindingFlags.Public);
                if (cur == null || cur.GetValue(null, null) == null) return;
                if (combatAi == null)
                {
                    var ot = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.CampaignOptions");
                    combatAi = ot == null ? null : ot.GetProperty("CombatAIDifficulty", BindingFlags.Static | BindingFlags.Public);
                    if (combatAi == null) { nextHard = now.AddHours(24); return; }
                    realistic = Enum.Parse(combatAi.PropertyType, "Realistic");
                }
                var v = combatAi.GetValue(null, null);
                if (Equals(v, realistic)) return;
                combatAi.SetValue(null, realistic, null);
                if (!hardLogged) { hardLogged = true; Log.W("BattleMix: Combat AI difficulty " + v + " -> Realistic (hardest)"); }
            }
            catch (Exception e) { nextHard = now.AddMinutes(5); Log.W("BattleMix: Combat AI difficulty: " + (e.InnerException ?? e).Message); }
        }

        static long mixed;
        static DateTime nextStats = DateTime.MinValue;
        public static void Tick(string dir)
        {
            Load(dir);
            HardAI();
            var now = DateTime.UtcNow;
            if (now < nextStats) return;
            nextStats = now.AddMinutes(10);
            if (mixed > 0) { Log.W("BattleMix: " + mixed + " battle line(s) mixed in the last 10 min"); mixed = 0; }
        }
    }
}

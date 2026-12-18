// ============================================================================================================
//  ScreenCheck.cs (v1, 17/12/2026) — players' games: find out WHY some items show no picture and why heroes and
//  soldiers look crushed in the inventory / party screens (Ahmed's screenshots 17/12: "Ahmed Hafez" folded on the
//  ground next to his horse in the inventory; rusty gloves / bracers with an empty picture in a town's trade).
//
//  Measure only — nothing in the game is changed. When this player opens the inventory, a trade or the party screen
//  (at most once every 5 minutes), it looks at:
//  - every item in his bags, in the town's market, on his hero and on every troop type in his party: an item with no
//    3D model name, or whose model the engine cannot load on this PC (MetaMesh.GetCopy -> null) is exactly an item the
//    game cannot draw: its picture stays empty and a body wearing it is drawn broken;
//  - his hero's body numbers (age, weight, build, race, female): a value out of the game's range (NaN, weight or build
//    outside 0..1, age 0 or over 128) deforms the body in every screen.
//  What it finds goes to the server log: Guards[player] "item without a model: <id> (<name>) ..." / "hero body: ...".
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Aurelion.Core
{
    public static class ScreenCheck
    {
        public const string Version = "1";
        static DateTime next = DateTime.MinValue;
        static string lastPlace;
        static readonly HashSet<string> checkedItems = new HashSet<string>(StringComparer.Ordinal);
        static MethodInfo getCopy;
        static int bad, looked;

        public static void Tick(string place)
        {
            try
            {
                if (Battle.ServerMode || place == null) return;
                bool screen = place == "InventoryState" || place == "PartyState";
                bool entered = screen && place != lastPlace;
                lastPlace = place;
                if (!entered || DateTime.UtcNow < next) return;
                next = DateTime.UtcNow.AddMinutes(5);
                Check(place);
            }
            catch (Exception e) { Guards.Tell("screenCheckErr", "screen check failed: " + (e.InnerException ?? e).GetType().Name); }
        }

        static void Check(string place)
        {
            var items = new Dictionary<string, ItemObject>(StringComparer.Ordinal);
            Action<ItemObject> add = it => { if (it != null && it.StringId != null && !items.ContainsKey(it.StringId)) items[it.StringId] = it; };
            var mp = MobileParty.MainParty;
            if (mp != null)
            {
                try { foreach (var el in mp.ItemRoster) add(el.EquipmentElement.Item); } catch { }
                try
                {
                    for (int i = 0; i < mp.MemberRoster.Count; i++)
                    {
                        var ch = mp.MemberRoster.GetCharacterAtIndex(i);
                        if (ch == null) continue;
                        var eq = ch.FirstBattleEquipment;
                        if (eq != null) for (int s = 0; s < 12; s++) add(eq[s].Item);
                    }
                }
                catch { }
            }
            try { var st = Settlement.CurrentSettlement; if (st != null && st.ItemRoster != null) foreach (var el in st.ItemRoster) add(el.EquipmentElement.Item); } catch { }
            var h = Hero.MainHero;
            if (h != null)
                try
                {
                    for (int s = 0; s < 12; s++) { add(h.BattleEquipment[s].Item); add(h.CivilianEquipment[s].Item); }
                }
                catch { }

            int newBad = 0;
            foreach (var kv in items)
            {
                if (!checkedItems.Add(kv.Key) || checkedItems.Count > 3000) continue;
                looked++;
                var it = kv.Value;
                string why = null;
                var mesh = it.MultiMeshName;
                if (string.IsNullOrEmpty(mesh)) why = "no model name";
                else if (!MeshExists(mesh)) why = "model " + mesh + " not on this PC";
                if (why == null) continue;
                bad++; newBad++;
                Guards.Tell("noModel|" + kv.Key, "item without a model: " + kv.Key + " (" + it.Name + ", " + it.Type + (it.Culture != null ? ", " + it.Culture.StringId : "") + ") — " + why + " — seen in " + place);
            }
            if (h != null) Body(h);
            Log.W("ScreenCheck: " + place + ": " + items.Count + " item kinds, " + newBad + " without a model on this PC (" + bad + " in all, " + looked + " looked at)");
        }

        static bool MeshExists(string name)
        {
            try
            {
                if (getCopy == null)
                {
                    var mt = AccessTools.TypeByName("TaleWorlds.Engine.MetaMesh");
                    if (mt == null) return true;
                    foreach (var m in mt.GetMethods(BindingFlags.Static | BindingFlags.Public))
                        if (m.Name == "GetCopy" && m.GetParameters().Length == 3) { getCopy = m; break; }
                    if (getCopy == null) return true;
                }
                return getCopy.Invoke(null, new object[] { name, false, true }) != null;
            }
            catch { return true; }   // cannot tell: never report
        }

        static string bodySent;
        static void Body(Hero h)
        {
            try
            {
                var bp = h.BodyProperties;
                var dyn = bp.DynamicProperties;
                float age = dyn.Age, weight = dyn.Weight, build = dyn.Build;
                int race = h.CharacterObject != null ? h.CharacterObject.Race : -1;
                bool odd = float.IsNaN(age) || float.IsNaN(weight) || float.IsNaN(build) || weight < 0 || weight > 1 || build < 0 || build > 1 || age <= 0 || age > 128 || race != 0;
                var line = "hero body: age " + age.ToString("0.#", CultureInfo.InvariantCulture) + ", weight " + weight.ToString("0.##", CultureInfo.InvariantCulture) + ", build " + build.ToString("0.##", CultureInfo.InvariantCulture)
                    + ", race " + race + ", " + (h.IsFemale ? "female" : "male") + ", hero age " + h.Age.ToString("0.#", CultureInfo.InvariantCulture) + (odd ? " — OUT OF RANGE (this deforms the body)" : " — in range");
                if (line == bodySent) return;
                bodySent = line;
                Guards.Tell("body|" + (odd ? "odd" : "ok"), line);
            }
            catch (Exception e) { Guards.Tell("bodyErr", "hero body not readable: " + (e.InnerException ?? e).GetType().Name); }
        }
    }
}

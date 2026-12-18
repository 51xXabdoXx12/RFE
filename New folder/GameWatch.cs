// ============================================================================================================
//  GameWatch.cs (v1, 18/12/2026) — players' games: three precise watches, each reported to the server through the
//  Guards line of that player (then HealthWatch reads them):
//
//  1. Menus — which option the player pressed and what happened (Ahmed 18/12: the castle/keep menu "town_keep" was
//     reported stuck 9 times; the report said "8 clicks" but not on WHAT). Every press of a menu option
//     (GameMenu.RunMenuOptionConsequence) is remembered: option id, the menu before and after, and an error if it
//     threw. PlayerWatch's stuck-screen report adds the last presses ("pressed: town_lords_hall x5 -> menu stayed").
//
//  2. Loot — "a player wins a battle and gets no loot at all" (Ahmed 18/12). For every battle of the player's own
//     party: when it ends, the result (won / lost / no winner), his side, and in the next 120 s whether a loot screen
//     came (inventory loot, prisoners/troops screen) and what changed in his party: items in the bag, prisoners, men,
//     gold. One line per battle: "loot: battle won ... loot screen yes/no, bag 120->168 ...". A won battle with no loot
//     screen and nothing gained is marked NO LOOT (HealthWatch alerts).
//
//  3. Characters — "characters crumpled / mirrored" (Ahmed 17–18/12). Every character the game draws in a screen
//     (CharacterTableau: inventory, party, clan, encyclopedia, conversation) is checked when it is set: the body code
//     parses, age / weight / build in range, the race exists, the race and sex match the character's own; a wrong one is
//     told with the character's id and name and the values ("character drawn wrong: ...").
//  Read only. Errors inside a watch never reach the game.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace Aurelion.Core
{
    public static class GameWatch
    {
        public const string Version = "1";
        static bool patchedMenus, patchedBody; static int bodyTries; static DateTime nextBodyTry = DateTime.MinValue;
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public static void TryPatch(Harmony h)
        {
            if (!patchedMenus)
            {
                patchedMenus = true;
                try
                {
                    var m = AccessTools.Method(typeof(GameMenu), "RunMenuOptionConsequence");
                    if (m != null) h.Patch(m, new HarmonyMethod(typeof(GameWatch).GetMethod("MenuPre")), new HarmonyMethod(typeof(GameWatch).GetMethod("MenuPost")), null, new HarmonyMethod(typeof(GameWatch).GetMethod("MenuFin")));
                }
                catch (Exception e) { Log.W("GameWatch menus: " + (e.InnerException ?? e).Message); }
            }
            TryBody(h);
        }

        // ---- 1. menus ----------------------------------------------------------------------------------------
        public class Press { public DateTime T; public string Menu, Option, After, Error; }
        static readonly List<Press> presses = new List<Press>();
        public static void MenuPre(GameMenu __instance, TaleWorlds.CampaignSystem.GameState.MenuContext menuContext, int menuItemNumber, out Press __state)
        {
            __state = null;
            try
            {
                string opt = "#" + menuItemNumber;
                try { var o = __instance.MenuOptions.ElementAtOrDefault(menuItemNumber); if (o != null) opt = o.IdString; } catch { }
                __state = new Press { T = DateTime.UtcNow, Menu = __instance.StringId, Option = opt };
            }
            catch { }
        }
        public static void MenuPost(Press __state)
        {
            if (__state == null) return;
            try
            {
                var c = Campaign.Current; var mc = c == null ? null : c.CurrentMenuContext;
                __state.After = mc == null || mc.GameMenu == null ? "(no menu)" : mc.GameMenu.StringId;
                lock (presses) { presses.Add(__state); if (presses.Count > 30) presses.RemoveAt(0); }
            }
            catch { }
        }
        public static Exception MenuFin(Exception __exception, Press __state)
        {
            if (__exception != null && __state != null)
                try { __state.Error = __exception.GetType().Name + ": " + __exception.Message; __state.After = "(error)"; lock (presses) { presses.Add(__state); if (presses.Count > 30) presses.RemoveAt(0); } } catch { }
            return __exception;
        }
        // for PlayerWatch's stuck-screen report: the presses of the last seconds
        public static string LastPresses(double seconds)
        {
            try
            {
                List<Press> l; lock (presses) l = presses.Where(p => (DateTime.UtcNow - p.T).TotalSeconds <= seconds).ToList();
                if (l.Count == 0) return "no menu option pressed (the clicks did not reach an option)";
                return "pressed: " + string.Join(", ", l.GroupBy(p => p.Menu + "/" + p.Option + " -> " + (p.Error ?? (p.After == p.Menu ? "menu stayed" : "menu " + p.After)))
                    .Select(g => g.Key + (g.Count() > 1 ? " x" + g.Count() : "")).ToArray());
            }
            catch { return ""; }
        }

        // ---- 2. loot -----------------------------------------------------------------------------------------
        class Fight { public string Id; public BattleSideEnum Side; public int Items, Prisoners, Men, Gold; public bool Won, Ended; public string Result; public DateTime EndedAt; public bool LootScreen, PartyScreen; }
        static Fight fight;
        static int Bag(MobileParty p) { try { int n = 0; var r = p.ItemRoster; for (int i = 0; i < r.Count; i++) n += r.GetElementNumber(i); return n; } catch { return -1; } }

        public static void Tick(string place)
        {
            try
            {
                var c = Campaign.Current; var mp = MobileParty.MainParty;
                if (c == null || mp == null || Hero.MainHero == null) return;
                var me = mp.MapEvent;
                if (me != null && (fight == null || fight.Id != me.StringId))
                {
                    fight = new Fight { Id = me.StringId, Side = me.PlayerSide, Items = Bag(mp), Prisoners = mp.PrisonRoster.TotalManCount, Men = mp.MemberRoster.TotalManCount, Gold = Hero.MainHero.Gold };
                    return;
                }
                if (fight == null) return;
                if (me != null && me.StringId == fight.Id)
                {
                    if (me.HasWinner || me.IsFinalized)
                    {
                        fight.Won = me.WinningSide == fight.Side; fight.Result = me.HasWinner ? (fight.Won ? "won" : "lost") : "no winner";
                    }
                    return;
                }
                // the battle is over for this party
                if (!fight.Ended) { fight.Ended = true; fight.EndedAt = DateTime.UtcNow; if (fight.Result == null) fight.Result = "ended (result not seen)"; }
                if (place != null && place.StartsWith("InventoryState", StringComparison.Ordinal)) fight.LootScreen = true;
                if (place != null && place.StartsWith("PartyState", StringComparison.Ordinal)) fight.PartyScreen = true;
                if ((DateTime.UtcNow - fight.EndedAt).TotalSeconds < 120) return;
                int items = Bag(mp), pris = mp.PrisonRoster.TotalManCount, men = mp.MemberRoster.TotalManCount, gold = Hero.MainHero.Gold;
                bool gained = items > fight.Items || pris > fight.Prisoners || gold > fight.Gold;
                bool noLoot = fight.Won && !fight.LootScreen && !fight.PartyScreen && !gained;
                Guards.Tell("loot|" + fight.Id, "loot: battle " + fight.Result + " (" + fight.Id + ")" + (noLoot ? " — NO LOOT" : "")
                    + "; loot screen " + (fight.LootScreen ? "yes" : "no") + ", prisoners/troops screen " + (fight.PartyScreen ? "yes" : "no")
                    + "; bag " + fight.Items + "->" + items + ", prisoners " + fight.Prisoners + "->" + pris + ", men " + fight.Men + "->" + men + ", gold " + fight.Gold + "->" + gold);
                fight = null;
            }
            catch { }
        }

        // ---- 3. characters drawn ---------------------------------------------------------------------------
        static void TryBody(Harmony h)
        {
            if (patchedBody || bodyTries > 30 || DateTime.UtcNow < nextBodyTry) return;
            if (Campaign.Current == null) return;   // the view classes' static constructors need the game loaded (harness 18/12)
            nextBodyTry = DateTime.UtcNow.AddSeconds(10); bodyTries++;
            var t = AccessTools.TypeByName("TaleWorlds.MountAndBlade.View.Tableaus.CharacterTableau");
            if (t == null) return;
            patchedBody = true;
            try
            {
                foreach (var n in new[] { "SetBodyProperties", "SetRace", "SetIsFemale", "SetCharStringID" })
                {
                    var m = AccessTools.Method(t, n);
                    if (m != null) h.Patch(m, null, new HarmonyMethod(typeof(GameWatch).GetMethod("TabPost")));
                }
                var r = AccessTools.Method(t, "RefreshCharacterTableau");
                if (r != null) h.Patch(r, null, new HarmonyMethod(typeof(GameWatch).GetMethod("RefreshPost")));
                Log.W("GameWatch v" + Version + ": on (menus pressed, loot after each battle, every character drawn)");
            }
            catch (Exception e) { Log.W("GameWatch characters: " + (e.InnerException ?? e).Message); }
        }
        class Tab { public string Body, Char; public int Race = -1; public bool? Female; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, Tab> tabs = new System.Runtime.CompilerServices.ConditionalWeakTable<object, Tab>();
        static readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal);
        public static int Checked, Wrong;

        public static void TabPost(object __instance, MethodBase __originalMethod, object[] __args)
        {
            try
            {
                var tb = tabs.GetValue(__instance, x => new Tab());
                var a = __args != null && __args.Length > 0 ? __args[0] : null;
                switch (__originalMethod.Name)
                {
                    case "SetBodyProperties": tb.Body = a as string; break;
                    case "SetRace": tb.Race = a is int ? (int)a : -1; break;
                    case "SetIsFemale": tb.Female = a is bool ? (bool?)(bool)a : null; break;
                    case "SetCharStringID": tb.Char = a as string; break;
                }
            }
            catch { }
        }

        public static void RefreshPost(object __instance)
        {
            try
            {
                Tab tb; if (!tabs.TryGetValue(__instance, out tb) || tb.Body == null) return;
                Checked++;
                var bad = new List<string>();
                BodyProperties bp;
                if (!BodyProperties.FromString(tb.Body, out bp)) bad.Add("body code does not parse");
                else
                {
                    if (bp.Age < 0.1f || bp.Age > 130f) bad.Add("age " + bp.Age.ToString("0.#", IC));
                    if (bp.Weight < 0f || bp.Weight > 1f || float.IsNaN(bp.Weight)) bad.Add("weight " + bp.Weight.ToString("0.##", IC));
                    if (bp.Build < 0f || bp.Build > 1f || float.IsNaN(bp.Build)) bad.Add("build " + bp.Build.ToString("0.##", IC));
                    if (bp.KeyPart1 == 0 && bp.KeyPart2 == 0 && bp.KeyPart3 == 0 && bp.KeyPart4 == 0) bad.Add("face keys all zero");
                }
                int races = 0; try { races = FaceGen.GetRaceCount(); } catch { }
                if (tb.Race >= 0 && races > 0 && tb.Race >= races) bad.Add("race " + tb.Race + " of " + races);
                CharacterObject co = null;
                try { if (!string.IsNullOrEmpty(tb.Char)) co = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<CharacterObject>(tb.Char); } catch { }
                if (co != null)
                {
                    if (tb.Race >= 0 && co.Race != tb.Race) bad.Add("race drawn " + tb.Race + " but the character's is " + co.Race);
                    if (tb.Female.HasValue && co.IsFemale != tb.Female.Value) bad.Add("drawn as " + (tb.Female.Value ? "female" : "male") + " but the character is " + (co.IsFemale ? "female" : "male"));
                }
                if (bad.Count == 0) return;
                Wrong++;
                var key = (tb.Char ?? "?") + "|" + string.Join(",", bad.ToArray());
                lock (told) { if (told.Contains(key) || told.Count > 200) return; told.Add(key); }
                var name = co == null ? (tb.Char ?? "?") : co.Name.ToString() + " (" + co.StringId + ")";
                Guards.Tell("char|" + key, "character drawn wrong: " + name + " — " + string.Join("; ", bad.ToArray()) + " (" + Checked + " drawn, " + Wrong + " wrong so far)");
            }
            catch { }
        }
    }
}

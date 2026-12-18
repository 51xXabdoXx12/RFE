// ============================================================================================================
//  SiegeHelp.cs (v1, 18/12/2026) — players' games: a player outside may break into his besieged town or castle
//  (Bannerlord's "break in": he loses a few men on the way in), also when another player is in that siege.
//
//  Why: Ahmed 18/12 — "a player outside can't get into his besieged town to help it; in the game he can, losing a small
//  part of his men". Coop (GameInterface.Services.SiegeEvents.Patches.SiegeReliefMenuPatches) turns the "break in" and
//  "attack the besiegers" options off whenever any player is on either side of the siege ("Not available while a player
//  is involved in this siege").
//  What it does: after Coop's postfix on Bannerlord's break_in_to_help_defender_side_on_condition, if Bannerlord itself
//  allows the break-in and Coop's ONLY reason to refuse is that rule, the option is enabled again — but only while no
//  battle is running at that siege (no assault / sortie / relief battle on the map). "Attack the besiegers" stays as Coop
//  sets it (that starts a battle against the besiegers, Ahmed: leave it).
//  The losses on the way in are Bannerlord's own (BreakInOutBesiegedSettlementModel). Studio rule "siegeBreakIn"
//  (المعارك). Off -> Coop's rule.
// ============================================================================================================
using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;

namespace Aurelion.Core
{
    public static class SiegeHelp
    {
        public const string Version = "1";
        static bool patched; static int opened;

        public static void TryPatch(Harmony h)
        {
            if (patched || h == null) return;
            // only once a campaign runs: EncounterGameMenuBehavior's static constructor reads the game texts; patching it
            // before they are loaded would break that class for the whole session (harness 18/12)
            if (TaleWorlds.CampaignSystem.Campaign.Current == null) return;
            patched = true;
            try
            {
                var t = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignBehaviors.EncounterGameMenuBehavior");
                var m = t == null ? null : AccessTools.Method(t, "break_in_to_help_defender_side_on_condition");
                if (m == null) { Log.W("SiegeHelp v" + Version + ": the game's break-in option not found — off"); return; }
                var post = new HarmonyMethod(typeof(SiegeHelp).GetMethod("BreakInPost")) { priority = Priority.Last };
                h.Patch(m, null, post);
                Log.W("SiegeHelp v" + Version + ": on (break into your besieged town also when a player is in that siege, while no battle runs there)");
            }
            catch (Exception e) { Log.W("SiegeHelp: " + (e.InnerException ?? e).Message); }
        }

        public static void BreakInPost(MenuCallbackArgs args, bool __result)
        {
            try
            {
                if (!__result || args == null || args.IsEnabled || GameRules.Off("siegeBreakIn")) return;
                var tip = args.Tooltip == null ? "" : args.Tooltip.ToString();
                if (tip.IndexOf("player is involved in this siege", StringComparison.Ordinal) < 0) return;   // another reason: Bannerlord's / Coop's own, kept
                var s = Settlement.CurrentSettlement;
                if (s == null && TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.EncounterSettlement != null) s = TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.EncounterSettlement;
                if (s == null || s.SiegeEvent == null) return;
                var lead = s.SiegeEvent.BesiegerCamp == null ? null : s.SiegeEvent.BesiegerCamp.LeaderParty;
                if ((s.Party != null && s.Party.MapEvent != null) || (lead != null && lead.MapEvent != null)) return;   // a battle runs there: Coop's rule
                args.IsEnabled = true; args.Tooltip = null;
                if (++opened <= 3) Log.W("SiegeHelp: break-in into " + s.Name + " allowed (a player is in that siege, no battle running)");
            }
            catch { }
        }
    }
}

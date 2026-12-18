// =====================================================================================================================
//  system/RealmSpend.cs  v1 (13/12/2026) — spending the state treasury. Server only. Rule "realmStore" (same as the
//  treasury), param "spending" (on by default inside the rule).
//    realm.grant {clan, gold}       king / treasurer: a grant from the treasury to a clan of the kingdom (to its leader)
//    realm.payGarrisons {}          king / treasurer / steward: the treasury pays one week of every fief's garrison wages
//                                   (to each owner clan's leader, so no garrison melts away for lack of money)
//    realm.hireMercs {clan}         king / marshal / treasurer: an independent AI clan joins as mercenaries; the treasury
//                                   pays the signing money (signBase + signPerTier × tier) to its leader
//  AI rulers: when a kingdom's treasury is above aiKeep, its AI ruler pays the garrisons of fiefs whose owners are short
//  of money (once a week). Every order goes through RealmCommands (roles, checks, journal, result in the player's language).
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using Res = Aurelion.Core.RealmCommands.Res;
using Ctx = Aurelion.Core.RealmCommands.Ctx;

namespace Aurelion.Core
{
    public static class RealmSpend
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static Dictionary<string, object> R() { var r = GameRules.Active("realmStore"); return r != null && Mj.B(r, "spending", true) ? r : null; }
        static double P(Dictionary<string, object> r, string k, double d) { return Mj.N(r, k, d); }

        public static int WeekWages(Kingdom k, out int fiefs)
        {
            int sum = 0; fiefs = 0;
            foreach (var s in k.Settlements)
            {
                if (s == null || s.Town == null || s.Town.GarrisonParty == null) continue;
                int w = 0;
                try { w = s.Town.GarrisonParty.TotalWage; } catch { }
                if (w <= 0) continue;
                sum += w * 7; fiefs++;
            }
            return sum;
        }
        public static int SignCost(Clan c, Dictionary<string, object> r) { return (int)(P(r ?? new Dictionary<string, object>(), "signBase", 5000) + P(r ?? new Dictionary<string, object>(), "signPerTier", 4000) * Math.Max(0, c.Tier)); }
        public static List<Clan> MercOffers(Kingdom k)
        {
            return Clan.All.Where(c => c != null && !c.IsEliminated && c.Kingdom == null && !c.IsBanditFaction && c.Leader != null && c.Leader.IsAlive
                && !KingdomRules.IsPlayerClanPublic(c) && !FactionManager.IsAtWarAgainstFaction(c, k)).OrderByDescending(c => c.Tier).Take(12).ToList();
        }

        public static Res Grant(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var to = c.Kingdom.Clans.FirstOrDefault(x => x != null && x.StringId == c.S("clan"));
            if (to == null || to.Leader == null || !to.Leader.IsAlive) return Res.N("cmd.badarg", c.S("clan"));
            int gold = (int)Math.Max(0, c.N("gold", 0));
            if (gold <= 0) return Res.N("cmd.badarg", c.S("gold"));
            if (gold > c.K.Treasury) return Res.N("spend.nogold", gold.ToString(IC), ((int)c.K.Treasury).ToString(IC));
            c.K.Treasury -= gold; RealmCore.MarkDirty();
            GiveGoldAction.ApplyBetweenCharacters(null, to.Leader, gold, true);
            RealmCore.Publish("grant", c.K.Id, to.StringId, gold.ToString(IC), c.Issuer);
            return Res.Y("spend.grant", gold.ToString(IC), to.Name.ToString());
        }

        public static Res PayGarrisons(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            int fiefs; int cost = WeekWages(c.Kingdom, out fiefs);
            if (fiefs == 0) return Res.N("ui.none");
            if (cost > c.K.Treasury) return Res.N("spend.nogold", cost.ToString(IC), ((int)c.K.Treasury).ToString(IC));
            Pay(c.Kingdom, c.K, false);
            RealmCore.Publish("payGarrisons", c.K.Id, fiefs.ToString(IC), cost.ToString(IC), c.Issuer);
            return Res.Y("spend.paid", cost.ToString(IC), fiefs.ToString(IC));
        }
        static int Pay(Kingdom k, RealmCore.KState ks, bool onlyPoor)
        {
            int paid = 0;
            foreach (var s in k.Settlements)
            {
                if (s == null || s.Town == null || s.Town.GarrisonParty == null || s.OwnerClan == null || s.OwnerClan.Leader == null) continue;
                int w = 0;
                try { w = s.Town.GarrisonParty.TotalWage * 7; } catch { }
                if (w <= 0 || w > ks.Treasury) continue;
                if (onlyPoor && s.OwnerClan.Leader.Gold > w * 2) continue;
                ks.Treasury -= w; paid += w;
                GiveGoldAction.ApplyBetweenCharacters(null, s.OwnerClan.Leader, w, true);
            }
            if (paid > 0) RealmCore.MarkDirty();
            return paid;
        }

        public static Res HireMercs(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var cl = MercOffers(c.Kingdom).FirstOrDefault(x => x.StringId == c.S("clan"));
            if (cl == null) return Res.N("cmd.badarg", c.S("clan"));
            int cost = SignCost(cl, r);
            if (cost > c.K.Treasury) return Res.N("spend.nogold", cost.ToString(IC), ((int)c.K.Treasury).ToString(IC));
            c.K.Treasury -= cost; RealmCore.MarkDirty();
            GiveGoldAction.ApplyBetweenCharacters(null, cl.Leader, cost, true);
            ChangeKingdomAction.ApplyByJoinFactionAsMercenary(cl, c.Kingdom, CampaignTime.Never, 20 + 10 * Math.Max(0, cl.Tier), true);
            RealmCore.Publish("hireMercs", c.K.Id, cl.StringId, cost.ToString(IC), c.Issuer);
            return Res.Y("spend.hired", cl.Name.ToString(), cost.ToString(IC));
        }

        // AI rulers: once a week, pay the garrisons of owners short of money, when the treasury is above aiKeep
        static bool subscribed; static int dayCount;
        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            if (subscribed) return;
            subscribed = true;
            RealmCore.On("day", e =>
            {
                if (++dayCount % 7 != 0) return;
                var r = R(); if (r == null || !Mj.B(r, "aiPay", true)) return;
                double keep = P(r, "aiKeep", 50000);
                foreach (var k in Kingdom.All)
                {
                    if (k == null || k.IsEliminated || k.Leader == null || GameRules.IsPlayer(k.Leader)) continue;
                    var ks = RealmCore.Kingdom(k.StringId); if (ks == null || ks.Treasury <= keep) continue;
                    try { int paid = Pay(k, ks, true); if (paid > 0) Log.W("RealmSpend: " + k.Name + " paid " + paid + " for garrisons of poor owners"); } catch (Exception ex) { Log.W("RealmSpend: " + (ex.InnerException ?? ex).Message); }
                }
            });
        }

        public static void ViewExtra(Kingdom k, Dictionary<string, object> v)
        {
            var r = GameRules.Active("realmStore");
            int fiefs; v["wagesWeek"] = WeekWages(k, out fiefs);
            v["clans"] = k.Clans.Where(x => x != null && !x.IsEliminated && x.Leader != null).Select(x => (object)new Dictionary<string, object> {
                { "id", x.StringId }, { "name", x.Name.ToString() }, { "tier", x.Tier }, { "gold", x.Leader.Gold } }).ToList();
            v["mercs"] = MercOffers(k).Select(x => (object)new Dictionary<string, object> {
                { "id", x.StringId }, { "name", x.Name.ToString() }, { "tier", x.Tier }, { "cost", SignCost(x, r) },
                { "men", x.WarPartyComponents.Sum(w => w.MobileParty == null ? 0 : w.MobileParty.MemberRoster.TotalManCount) } }).ToList();
        }
    }
}

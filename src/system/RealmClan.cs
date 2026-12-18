// =====================================================================================================================
//  system/RealmClan.cs  v1 (13/12/2026) — the clan side of the Aurelion system (the side menu of the clan screen) and the
//  extra data the Realm tab needs. Server only. Orders go through RealmCommands (roles, checks, journal, results).
//
//  Orders (clan leader):
//    clan.gather  {parties:"id,id"}  the chosen parties of the clan follow the clan leader's party as one host, with or without a
//                                    kingdom (the game's own escort movement; their own decisions are paused while they follow)
//    clan.release {}                 they go back to their own decisions
//    clan.caravan {}                 a caravan from the town the clan leader is in (the game's own caravan party), within the
//                                    clan's caravan limit (WorldBalance "caravans": base + per tier, up to the max) and its cost
//    clan.contract {kingdom}         a mercenary contract with a kingdom at war (the game's own mercenary action); only for a clan
//                                    with no kingdom
//  Views: ViewOf(hero) for the clan page; KingdomExtra(kingdom) adds capital market goods, lords for offices and fief details.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using Res = Aurelion.Core.RealmCommands.Res;
using Ctx = Aurelion.Core.RealmCommands.Ctx;

namespace Aurelion.Core
{
    public static class RealmClan
    {
        public const string Version = "1";
        // clan id -> parties following the leader
        static readonly Dictionary<string, List<string>> gathered = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        static List<MobileParty> PartiesOf(Clan c)
        {
            var l = new List<MobileParty>();
            if (c == null) return l;
            foreach (var w in c.WarPartyComponents)
            {
                var mp = w == null ? null : w.MobileParty;
                if (mp == null || !mp.IsActive || mp.IsMainParty) continue;
                if (mp.LeaderHero != null && mp.LeaderHero == c.Leader) continue;
                l.Add(mp);
            }
            return l;
        }
        static MobileParty LeaderParty(Clan c) { var h = c == null ? null : c.Leader; return h == null ? null : h.PartyBelongedTo; }

        public static Res Gather(Ctx c)
        {
            var clan = c.Hero == null ? null : c.Hero.Clan;
            var lead = LeaderParty(clan);
            if (clan == null || lead == null) return Res.N("clan.noleader");
            if (lead.MapEvent != null) return Res.N("clan.busy");
            var want = new HashSet<string>(c.S("parties").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()), StringComparer.Ordinal);
            var picked = PartiesOf(clan).Where(p => want.Contains(p.StringId)).ToList();
            if (picked.Count < 1) return Res.N("clan.nopick");
            int men = lead.MemberRoster.TotalManCount;
            foreach (var p in picked)
            {
                AiHold.Hold(p);
                p.SetMoveEscortParty(lead, MobileParty.NavigationType.Default, false);
                men += p.MemberRoster.TotalManCount;
            }
            gathered[clan.StringId] = picked.Select(p => p.StringId).ToList();
            RealmCore.Publish("clanArmy", clan.StringId, picked.Count.ToString(), men.ToString(), c.Issuer);
            return Res.Y("clan.gathered", picked.Count + 1, men);
        }

        public static Res Release(Ctx c)
        {
            var clan = c.Hero == null ? null : c.Hero.Clan;
            List<string> ids;
            if (clan == null || !gathered.TryGetValue(clan.StringId, out ids)) return Res.N("clan.nothing");
            foreach (var p in PartiesOf(clan)) if (ids.Contains(p.StringId)) { AiHold.Release(p); p.SetMoveModeHold(); }
            gathered.Remove(clan.StringId);
            return Res.Y("clan.released");
        }

        // a gathered party whose leader is gone, or that got lost, stops following (from Tick)
        static DateTime nextCheck = DateTime.MinValue;
        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            var now = DateTime.UtcNow; if (now < nextCheck) return; nextCheck = now.AddSeconds(10);
            foreach (var kv in gathered.ToList())
            {
                var clan = Clan.All.FirstOrDefault(x => x.StringId == kv.Key);
                var lead = LeaderParty(clan);
                if (clan == null || lead == null || !lead.IsActive)
                {
                    if (clan != null) foreach (var p in PartiesOf(clan)) if (kv.Value.Contains(p.StringId)) AiHold.Release(p);
                    gathered.Remove(kv.Key); continue;
                }
                foreach (var p in PartiesOf(clan))
                    if (kv.Value.Contains(p.StringId) && p.MapEvent == null && p.TargetParty != lead)
                        p.SetMoveEscortParty(lead, MobileParty.NavigationType.Default, false);
            }
        }

        public static Res Caravan(Ctx c)
        {
            var h = c.Hero; var clan = h == null ? null : h.Clan;
            if (clan == null) return Res.N("cmd.nohero");
            var town = h.CurrentSettlement;
            if (town == null || !town.IsTown) return Res.N("clan.notown");
            int have = WorldBalance.CaravanCount(clan), max = WorldBalance.CaravanLimit(clan);
            if (have >= max) return Res.N("clan.carmax", max);
            int cost = 15000;
            try { cost = Campaign.Current.Models.CaravanModel.GetCaravanFormingCost(false, false); } catch { }
            if (h.Gold < cost) return Res.N("cmd.gold", cost, h.Gold);
            var cult = town.Culture ?? clan.Culture;
            var tpl = cult == null || cult.CaravanPartyTemplates == null || cult.CaravanPartyTemplates.Count == 0 ? null : cult.CaravanPartyTemplates[0];
            if (tpl == null) return Res.N("cmd.error");
            MobileParty mp = null;
            try { mp = CaravanPartyComponent.CreateCaravanParty(h, town, tpl, false, null, null, false); }
            catch (Exception e) { Log.W("RealmClan caravan: " + (e.InnerException ?? e).Message); }
            if (mp == null) return Res.N("cmd.error");
            GiveGoldAction.ApplyBetweenCharacters(h, null, cost, true);
            return Res.Y("clan.caravan", town.Name.ToString(), cost);
        }

        public static Res Contract(Ctx c)
        {
            var clan = c.Hero == null ? null : c.Hero.Clan;
            if (clan == null) return Res.N("cmd.nohero");
            if (clan.Kingdom != null) return Res.N("clan.inkingdom");
            var k = Kingdom.All.FirstOrDefault(x => x.StringId == c.S("kingdom") && !x.IsEliminated);
            if (k == null) return Res.N("cmd.badarg", c.S("kingdom"));
            if (!Offers().Contains(k)) return Res.N("clan.nooffer", k.Name.ToString());
            ChangeKingdomAction.ApplyByJoinFactionAsMercenary(clan, k, CampaignTime.Never, Pay(k, clan), true);
            return Res.Y("clan.contract", k.Name.ToString(), Pay(k, clan));
        }
        static List<Kingdom> Offers()
        {
            return Kingdom.All.Where(k => k != null && !k.IsEliminated && k.Leader != null && !GameRules.IsPlayer(k.Leader)
                && Kingdom.All.Any(o => o != k && !o.IsEliminated && FactionManager.IsAtWarAgainstFaction(k, o))).ToList();
        }
        static int Pay(Kingdom k, Clan clan) { return 20 + 10 * Math.Max(0, clan.Tier); }

        // ------------------------------------------------------------ views
        public static object ViewOf(Hero h)
        {
            var clan = h == null ? null : h.Clan;
            if (clan == null) return null;
            List<string> ids; gathered.TryGetValue(clan.StringId, out ids);
            var parties = PartiesOf(clan).Select(p => (object)new Dictionary<string, object> {
                { "id", p.StringId }, { "name", p.Name.ToString() }, { "men", p.MemberRoster.TotalManCount }, { "with", ids != null && ids.Contains(p.StringId) } }).ToList();
            var cars = new List<object>();
            foreach (var mp in MobileParty.AllCaravanParties)
            {
                var o = mp == null ? null : mp.Owner;
                if (o == null || o.Clan != clan) continue;
                var home = mp.HomeSettlement;
                cars.Add(new Dictionary<string, object> { { "name", mp.Name.ToString() }, { "home", home == null ? "" : home.Name.ToString() }, { "gold", mp.PartyTradeGold } });
            }
            var offers = clan.Kingdom != null ? new List<object>() : Offers().Select(k => (object)new Dictionary<string, object> {
                { "id", k.StringId }, { "name", k.Name.ToString() }, { "pay", Pay(k, clan) },
                { "wars", Kingdom.All.Count(o => o != k && !o.IsEliminated && FactionManager.IsAtWarAgainstFaction(k, o)) } }).ToList();
            int cost = 15000; try { cost = Campaign.Current.Models.CaravanModel.GetCaravanFormingCost(false, false); } catch { }
            var here = h.CurrentSettlement;
            return new Dictionary<string, object> {
                { "id", clan.StringId }, { "name", clan.Name.ToString() }, { "tier", clan.Tier }, { "gold", h.Gold },
                { "kingdom", clan.Kingdom == null ? "" : clan.Kingdom.Name.ToString() }, { "merc", clan.IsUnderMercenaryService },
                { "parties", parties }, { "gathered", ids != null && ids.Count > 0 }, { "caravans", cars }, { "carMax", WorldBalance.CaravanLimit(clan) },
                { "carCost", cost }, { "town", here != null && here.IsTown ? here.Name.ToString() : "" }, { "offers", offers } };
        }

        public static void KingdomExtra(Kingdom k, RealmCore.KState ks, Dictionary<string, object> v)
        {
            try
            {
                var cap = ks.Capital.Length == 0 ? null : Settlement.Find(ks.Capital);
                var goods = new List<object>();
                if (cap != null && cap.Town != null)
                    for (int i = 0; i < cap.ItemRoster.Count && goods.Count < 24; i++)
                    {
                        var el = cap.ItemRoster.GetElementCopyAtIndex(i); var it = el.EquipmentElement.Item;
                        if (it == null || !it.IsTradeGood || it.IsFood || el.Amount < 5) continue;
                        goods.Add(new Dictionary<string, object> { { "id", it.StringId }, { "name", it.Name.ToString() }, { "stock", el.Amount }, { "price", cap.Town.GetItemPrice(it, null, false) } });
                    }
                v["goods"] = goods;
                v["capSiege"] = cap != null && cap.IsUnderSiege;
                v["capGarrison"] = cap == null || cap.Town == null || cap.Town.GarrisonParty == null ? 0 : cap.Town.GarrisonParty.MemberRoster.TotalManCount;
                v["lords"] = k.Heroes.Where(x => x != null && x.IsAlive && !x.IsChild && x.Clan != null && x.Clan.Kingdom == k && x != k.Leader && (x.Clan.Leader == x || x.IsLord))
                    .Take(40).Select(x => (object)new Dictionary<string, object> { { "id", x.StringId }, { "name", x.Name.ToString() }, { "clan", x.Clan.Name.ToString() } }).ToList();
            }
            catch { }
        }
    }
}

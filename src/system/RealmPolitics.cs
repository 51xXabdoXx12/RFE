// =====================================================================================================================
//  system/RealmPolitics.cs  v1 (13/12/2026) — loyalty, coups, elections, war and peace, the ministers' powers.
//  Server only. Rule "realmPolitics" (Studio: الممالك والعشاير), OFF until tested in the twin.
//
//  Loyalty (0..100, per clan, saved in the realm ledger): every game day each clan's loyalty to its ruler moves toward
//    50 + relation(clan leader, ruler)/2 − (realm tax − 10) × 1.5 + 10 if the ruler gave it a grant this week
//    − 6 for each fief the kingdom lost this week + 5 when the kingdom has a judge (the judge keeps order) +
//    5 for each fief the kingdom took this week. The spymaster and the king see every clan's loyalty.
//  Orders:
//    realm.coup {}           a clan leader (tier ≥ coupTier) who is not the ruler: the clans whose loyalty is below
//                            disloyal (35) side with him. If his side's strength ≥ coupShare (50%) of the kingdom's,
//                            his clan takes the throne (the game's ChangeRulingClanAction); else his clan is thrown
//                            out of the kingdom and loses its influence. A player may win the throne this way.
//    realm.callElection {}   the king steps down for an election, or any clan leader when the average loyalty is under
//                            electAt (30): the game's own king election (KingSelectionKingdomDecision); players can
//                            win it when the Studio rule "elections" lets player clans stand.
//    realm.declareWar {k}    king / diplomat: war on a kingdom (the game's DeclareWarAction).
//    realm.makePeace {k}     king / diplomat: peace with a kingdom we are at war with (the game's MakePeaceAction).
//  AI: an AI clan leader plots a coup against an AI ruler when his side would win (aiCoups); against a player king
//  only when aiCoupPlayers is on. Coups and elections have a cooldown per kingdom (coupCooldownDays).
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Election;
using Res = Aurelion.Core.RealmCommands.Res;
using Ctx = Aurelion.Core.RealmCommands.Ctx;

namespace Aurelion.Core
{
    public static class RealmPolitics
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static Dictionary<string, object> R() { return GameRules.Active("realmPolitics"); }
        static double P(Dictionary<string, object> r, string k, double d) { return Mj.N(r, k, d); }

        static readonly Dictionary<string, DateTime> lastCoup = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        static readonly Dictionary<string, int> grantsWeek = new Dictionary<string, int>(StringComparer.Ordinal);   // clan -> grants this week
        static readonly Dictionary<string, int> lostWeek = new Dictionary<string, int>(StringComparer.Ordinal);     // kingdom -> fiefs lost
        static readonly Dictionary<string, int> wonWeek = new Dictionary<string, int>(StringComparer.Ordinal);      // kingdom -> fiefs won
        static bool subscribed; static int day;

        static double MinutesPerDay() { var w = GameRules.Active("realmWar"); return w == null ? 2.5 : Mj.N(w, "minutesPerDay", 2.5); }
        static int Loyalty(Clan c) { var s = c == null ? null : RealmCore.ClanState(c.StringId); return s == null ? 50 : s.Loyalty; }
        static void SetLoyalty(Clan c, int v) { var s = c == null ? null : RealmCore.ClanState(c.StringId); if (s == null) return; s.Loyalty = Math.Max(0, Math.Min(100, v)); RealmCore.MarkDirty(); }
        static float Str(Clan c) { try { return c.CurrentTotalStrength; } catch { return 0; } }
        static int Tax(Kingdom k)
        {
            var ks = RealmCore.Kingdom(k.StringId); string t;
            return ks != null && ks.Laws != null && ks.Laws.TryGetValue("tax", out t) ? (int)Mj.ToD(t, 0) : 0;
        }
        static bool Cool(Kingdom k, Dictionary<string, object> r)
        {
            DateTime t; return !lastCoup.TryGetValue(k.StringId, out t) || DateTime.UtcNow > t.AddMinutes(P(r, "coupCooldownDays", 20) * MinutesPerDay());
        }

        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null || subscribed) return;
            subscribed = true;
            RealmCore.On("grant", e => { if (e.B != null) { int n; grantsWeek.TryGetValue(e.B, out n); grantsWeek[e.B] = n + 1; } });
            RealmCore.On("fiefOwner", e =>
            {   // a = settlement, b = new owner clan, c = old owner clan (RealmCore's own event)
                try
                {
                    var s = TaleWorlds.CampaignSystem.Settlements.Settlement.Find(e.A); if (s == null || !s.IsFortification) return;
                    var nc = Clan.All.FirstOrDefault(x => x.StringId == e.B); var oc = Clan.All.FirstOrDefault(x => x.StringId == e.C);
                    if (nc != null && nc.Kingdom != null) { int n; wonWeek.TryGetValue(nc.Kingdom.StringId, out n); wonWeek[nc.Kingdom.StringId] = n + 1; }
                    if (oc != null && oc.Kingdom != null && (nc == null || nc.Kingdom != oc.Kingdom)) { int n; lostWeek.TryGetValue(oc.Kingdom.StringId, out n); lostWeek[oc.Kingdom.StringId] = n + 1; }
                }
                catch { }
            });
            RealmCore.On("day", e => { try { Daily(); } catch (Exception ex) { Log.W("RealmPolitics: " + (ex.InnerException ?? ex).Message); } });
        }

        static void Daily()
        {
            var r = R(); if (r == null) return;
            foreach (var k in Kingdom.All.ToList())
            {
                if (k == null || k.IsEliminated || k.Leader == null) continue;
                var ks = RealmCore.Kingdom(k.StringId);
                bool judge = ks != null && ks.Offices != null && ks.Offices.ContainsKey("judge") && ks.Offices["judge"].Length > 0;
                int tax = Tax(k), lost, won; lostWeek.TryGetValue(k.StringId, out lost); wonWeek.TryGetValue(k.StringId, out won);
                foreach (var c in k.Clans.ToList())
                {
                    if (c == null || c.IsEliminated || c == k.RulingClan || c.Leader == null || c.IsUnderMercenaryService) continue;
                    int rel = 0; try { rel = CharacterRelationManager.GetHeroRelation(c.Leader, k.Leader); } catch { }
                    int g; grantsWeek.TryGetValue(c.StringId, out g);
                    double aim = 50 + rel / 2.0 - Math.Max(0, tax - 10) * 1.5 + (g > 0 ? 10 : 0) - 6 * lost + 5 * won + (judge ? 5 : 0);
                    aim = Math.Max(0, Math.Min(100, aim));
                    int cur = Loyalty(c);
                    SetLoyalty(c, cur + (int)Math.Round((aim - cur) * 0.2));
                }
                // AI plots
                if (Mj.B(r, "aiCoups", true) && Cool(k, r) && (!GameRules.IsPlayer(k.Leader) || Mj.B(r, "aiCoupPlayers", false)))
                {
                    var plotter = k.Clans.Where(c => c != null && c != k.RulingClan && !c.IsEliminated && c.Leader != null && !GameRules.IsPlayer(c.Leader)
                        && !c.IsUnderMercenaryService && c.Tier >= (int)P(r, "coupTier", 4) && Loyalty(c) < P(r, "disloyal", 35))
                        .OrderByDescending(Str).FirstOrDefault();
                    if (plotter != null && Share(k, plotter, r) >= P(r, "coupShare", 50) / 100.0 + 0.1) Coup(k, plotter, r, "ai");
                }
            }
            if (++day % 7 == 0) { grantsWeek.Clear(); lostWeek.Clear(); wonWeek.Clear(); }
        }

        static List<Clan> Side(Kingdom k, Clan plotter, Dictionary<string, object> r)
        {
            double dis = P(r, "disloyal", 35);
            return k.Clans.Where(c => c != null && !c.IsEliminated && c != k.RulingClan && !c.IsUnderMercenaryService && (c == plotter || Loyalty(c) < dis)).ToList();
        }
        static double Share(Kingdom k, Clan plotter, Dictionary<string, object> r)
        {
            double all = k.Clans.Where(c => c != null && !c.IsEliminated && !c.IsUnderMercenaryService).Sum(c => (double)Str(c));
            return all <= 0 ? 0 : Side(k, plotter, r).Sum(c => (double)Str(c)) / all;
        }

        static Res Coup(Kingdom k, Clan plotter, Dictionary<string, object> r, string issuer)
        {
            lastCoup[k.StringId] = DateTime.UtcNow;
            double share = Share(k, plotter, r);
            var old = k.RulingClan;
            if (share >= P(r, "coupShare", 50) / 100.0)
            {
                ChangeRulingClanAction.Apply(k, plotter);
                foreach (var c in Side(k, plotter, r)) SetLoyalty(c, 70);
                if (old != null) SetLoyalty(old, 10);
                Log.W("RealmPolitics: COUP in " + k.Name + " — " + plotter.Name + " took the throne from " + (old == null ? "-" : old.Name.ToString()) + " (" + (int)(share * 100) + "% of the strength)");
                RealmCore.Publish("coup", k.StringId, plotter.StringId, old == null ? "" : old.StringId, "won:" + issuer);
                return Res.Y("pol.coupWon", plotter.Name.ToString(), k.Name.ToString(), ((int)(share * 100)).ToString(IC));
            }
            ChangeKingdomAction.ApplyByLeaveKingdom(plotter, true);
            try { ChangeClanInfluenceAction.Apply(plotter, -plotter.Influence); } catch { }
            Log.W("RealmPolitics: coup FAILED in " + k.Name + " — " + plotter.Name + " was thrown out (" + (int)(share * 100) + "% of the strength)");
            RealmCore.Publish("coup", k.StringId, plotter.StringId, old == null ? "" : old.StringId, "lost:" + issuer);
            return Res.N("pol.coupLost", plotter.Name.ToString(), ((int)(share * 100)).ToString(IC));
        }

        // ------------------------------------------------------------ orders
        public static Res CoupOrder(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            if (c.Clan == null || c.Clan.Leader != c.Hero) return Res.N("cmd.norole", "role.clanLeader");
            if (c.Clan == c.Kingdom.RulingClan) return Res.N("pol.youRule");
            if (c.Clan.IsUnderMercenaryService) return Res.N("pol.merc");
            if (c.Clan.Tier < (int)P(r, "coupTier", 4)) return Res.N("pol.lowTier", ((int)P(r, "coupTier", 4)).ToString(IC));
            if (!Cool(c.Kingdom, r)) return Res.N("pol.cooldown");
            return Coup(c.Kingdom, c.Clan, r, c.Issuer);
        }
        public static Res CallElection(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var k = c.Kingdom;
            bool king = c.Roles.Contains("king");
            double avg = k.Clans.Where(x => x != null && !x.IsEliminated && x != k.RulingClan && !x.IsUnderMercenaryService).Select(x => (double)Loyalty(x)).DefaultIfEmpty(50).Average();
            if (!king && !c.Owner && avg >= P(r, "electAt", 30)) return Res.N("pol.noElection", ((int)avg).ToString(IC));
            if (k.UnresolvedDecisions.Any(d => d is KingSelectionKingdomDecision)) return Res.N("pol.electing");
            if (!Cool(k, r) && !c.Owner) return Res.N("pol.cooldown");
            lastCoup[k.StringId] = DateTime.UtcNow;
            k.AddDecision(new KingSelectionKingdomDecision(c.Clan ?? k.RulingClan, k.RulingClan), true);
            RealmCore.Publish("election", k.StringId, c.Clan == null ? "" : c.Clan.StringId, ((int)avg).ToString(IC), c.Issuer);
            return Res.Y("pol.election", k.Name.ToString());
        }
        public static Res DeclareWar(Ctx c)
        {
            var r = R(); if (r == null || !Mj.B(r, "diplomacy", true)) return Res.N("cmd.off");
            var o = Kingdom.All.FirstOrDefault(x => x != null && !x.IsEliminated && x.StringId == c.S("k"));
            if (o == null || o == c.Kingdom) return Res.N("cmd.badarg", c.S("k"));
            if (FactionManager.IsAtWarAgainstFaction(c.Kingdom, o)) return Res.N("pol.atWar", o.Name.ToString());
            int wars = Kingdom.All.Count(x => x != c.Kingdom && !x.IsEliminated && FactionManager.IsAtWarAgainstFaction(c.Kingdom, x));
            if (wars >= (int)P(r, "maxWars", 3)) return Res.N("pol.manyWars", wars.ToString(IC));
            DeclareWarAction.ApplyByDefault(c.Kingdom, o);
            RealmCore.Publish("declareWar", c.Kingdom.StringId, o.StringId, "", c.Issuer);
            return Res.Y("pol.war", o.Name.ToString());
        }
        public static Res MakePeace(Ctx c)
        {
            var r = R(); if (r == null || !Mj.B(r, "diplomacy", true)) return Res.N("cmd.off");
            var o = Kingdom.All.FirstOrDefault(x => x != null && !x.IsEliminated && x.StringId == c.S("k"));
            if (o == null || !FactionManager.IsAtWarAgainstFaction(c.Kingdom, o)) return Res.N("cmd.badarg", c.S("k"));
            MakePeaceAction.Apply(c.Kingdom, o);
            RealmCore.Publish("makePeace", c.Kingdom.StringId, o.StringId, "", c.Issuer);
            return Res.Y("pol.peace", o.Name.ToString());
        }

        // ------------------------------------------------------------ view (page "السياسة")
        public static void ViewExtra(Kingdom k, Hero viewer, Dictionary<string, object> v, HashSet<string> roles)
        {
            var r = R() ?? new Dictionary<string, object>();
            bool sees = roles != null && (roles.Contains("king") || roles.Contains("spymaster"));
            var clans = k.Clans.Where(x => x != null && !x.IsEliminated && x != k.RulingClan && !x.IsUnderMercenaryService).ToList();
            double avg = clans.Select(x => (double)Loyalty(x)).DefaultIfEmpty(50).Average();
            v["loyaltyAvg"] = (int)avg; v["electAt"] = (int)P(r, "electAt", 30); v["coupTier"] = (int)P(r, "coupTier", 4);
            v["tax"] = Tax(k);
            if (viewer != null && viewer.Clan != null && viewer.Clan.Kingdom == k && viewer.Clan != k.RulingClan) v["coupShare"] = (int)(Share(k, viewer.Clan, r) * 100);
            v["loyalty"] = sees ? clans.OrderBy(Loyalty).Select(x => (object)new Dictionary<string, object> { { "name", x.Name.ToString() }, { "loyalty", Loyalty(x) }, { "tier", x.Tier }, { "player", x.Leader != null && GameRules.IsPlayer(x.Leader) } }).ToList() : new List<object>();
            v["kingdoms"] = Kingdom.All.Where(x => x != null && x != k && !x.IsEliminated).Select(x => (object)new Dictionary<string, object> {
                { "id", x.StringId }, { "name", x.Name.ToString() }, { "war", FactionManager.IsAtWarAgainstFaction(k, x) }, { "strength", (int)x.CurrentTotalStrength } }).ToList();
        }
    }
}

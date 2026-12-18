// =====================================================================================================================
//  system/RealmCourt.cs  v1 (16/12/2026) — Ahmed 16/12: "the AI must work on OUR kingdoms system too: its orders reach the
//  players in the middle of the screen, with penalties, for the AI and for the players; the AI sets its own offices".
//  Server only. Part of rule "realmDiplomacy" (params aiOffices, aiOrders ...).
//
//  1. OFFICES. Every AI king fills the empty offices of the ledger (marshal, treasurer, steward, spymaster, diplomat,
//     judge) with the best clan leader of his kingdom for each one — players too:
//       marshal: Leadership + Tactics · treasurer: Trade + Steward · steward: Steward + Engineering · spymaster: Roguery
//       diplomat: Charm · judge: Honor (trait) and Charm.
//     Each hero holds one office. A holder who died, left the kingdom or is a prisoner is replaced. A player who gets an
//     office gets a letter from his king. Through the order pipeline (issuer ai:<kingdom>), like a player king.
//  2. ORDERS TO PLAYERS. An AI king at war gives his online player lords orders (RealmOrders: rally / defend / siege, with
//     the penalty of the Studio): defend our besieged town or castle nearest to him, else march on the kingdom's war target
//     (RealmWar), at most one order per player every aiOrderDays game days, only to a player whose own party has at least
//     aiOrderMinMen men and is not in a battle. The player gets a window: accept / refuse (penalty), as with a player king.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Aurelion.Core
{
    public static class RealmCourt
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static Dictionary<string, object> R() { return GameRules.Active("realmDiplomacy"); }
        static double P(string k, double d) { var r = R(); return r == null ? d : Mj.N(r, k, d); }
        static bool PB(string k, bool d) { var r = R(); return r == null ? d : Mj.B(r, k, d); }
        static DateTime nextOffices = DateTime.UtcNow.AddMinutes(3), nextOrders = DateTime.UtcNow.AddMinutes(5);
        static readonly Dictionary<string, double> lastOrder = new Dictionary<string, double>(StringComparer.Ordinal);   // hero -> game day
        static readonly Dictionary<string, DateTime> lastOrderReal = new Dictionary<string, DateTime>(StringComparer.Ordinal);   // hero -> real time
        static double Today() { try { return CampaignTime.Now.ToDays; } catch { return 0; } }
        static int Sk(Hero h, SkillObject s) { try { return h.GetSkillValue(s); } catch { return 0; } }

        static double Fit(Hero h, string office)
        {
            switch (office)
            {
                case "marshal": return Sk(h, DefaultSkills.Leadership) + Sk(h, DefaultSkills.Tactics);
                case "treasurer": return Sk(h, DefaultSkills.Trade) * 1.5 + Sk(h, DefaultSkills.Steward) * 0.5;
                case "steward": return Sk(h, DefaultSkills.Steward) * 1.5 + Sk(h, DefaultSkills.Engineering) * 0.5;
                case "spymaster": return Sk(h, DefaultSkills.Roguery) * 1.5 + Sk(h, DefaultSkills.Scouting) * 0.5;
                case "diplomat": return Sk(h, DefaultSkills.Charm) * 2;
                case "judge":
                    int honor = 0; try { honor = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Honor); } catch { }
                    return honor * 80 + Sk(h, DefaultSkills.Charm);
            }
            return 0;
        }
        static bool Fit(Hero h, Kingdom k) { return h != null && h.IsAlive && !h.IsPrisoner && !h.IsChild && h.Clan != null && h.Clan.Kingdom == k && !h.Clan.IsUnderMercenaryService; }

        static void Offices()
        {
            if (!PB("aiOffices", true)) return;
            foreach (var k in Kingdom.All.ToList())
            {
                if (k == null || k.IsEliminated || k.Leader == null || GameRules.IsPlayer(k.Leader)) continue;
                var ks = RealmCore.Kingdom(k.StringId); if (ks == null) continue;
                var taken = new HashSet<string>(ks.Offices.Values, StringComparer.Ordinal);
                foreach (var office in RealmCommands.Offices)
                {
                    string cur; ks.Offices.TryGetValue(office, out cur);
                    var holder = string.IsNullOrEmpty(cur) ? null : Hero.Find(cur);
                    if (holder != null && Fit(holder, k)) continue;
                    if (holder != null) { RealmCommands.Submit("realm.dismiss", "ai:" + k.StringId, k.Leader, new Dictionary<string, object> { { "office", office } }, true, false, ""); taken.Remove(cur); }
                    var best = k.Clans.Where(c => c != null && !c.IsEliminated && !c.IsUnderMercenaryService && c.Leader != null && c.Leader != k.Leader)
                        .Select(c => c.Leader).Where(h => Fit(h, k) && !taken.Contains(h.StringId))
                        .OrderByDescending(h => Fit(h, office) + (GameRules.IsPlayer(h) ? P("aiOfficePlayerBonus", 20) : 0)).FirstOrDefault();
                    if (best == null) continue;
                    var res = RealmCommands.Submit("realm.appoint", "ai:" + k.StringId, k.Leader, new Dictionary<string, object> { { "office", office }, { "hero", best.StringId } }, true, false, "");
                    if (!res.Ok) continue;
                    taken.Add(best.StringId);
                    if (GameRules.IsPlayer(best)) RealmCommands.NoticeHero(best, "letter", k.Leader.StringId, "court.appointed", new object[] { k.Leader.Name.ToString(), "role." + office, k.Name.ToString() }, null, null);
                }
            }
        }

        static void Orders()
        {
            if (!PB("aiOrders", true) || GameRules.Active("realmOrders") == null) return;
            var today = Today(); double every = P("aiOrderDays", 3); int minMen = (int)P("aiOrderMinMen", 60);
            foreach (var o in AdminHost.OnlinePlayerHeroes())
            {
                var h = o as Hero;
                if (h == null || h.Clan == null || h.Clan.Leader != h) continue;
                var k = h.Clan.Kingdom;
                if (k == null || k.IsEliminated || k.Leader == null || k.Leader == h || GameRules.IsPlayer(k.Leader)) continue;
                double last; if (lastOrder.TryGetValue(h.StringId, out last) && today - last < every) continue;
                DateTime lastReal; if (lastOrderReal.TryGetValue(h.StringId, out lastReal) && (DateTime.UtcNow - lastReal).TotalMinutes < P("aiOrderRealMinutes", 60)) continue;   // 18/12: game days pass in ~2 real minutes
                var p = h.PartyBelongedTo;
                if (p == null || p.LeaderHero != h || p.MapEvent != null || p.SiegeEvent != null || p.MemberRoster.TotalManCount < minMen) continue;
                if (p.Army != null && p.Army.LeaderParty != p) continue;   // in someone's army: he follows that army
                var at = p.GetPosition2D;
                // 1) a fief of ours under siege, not far
                var besieged = k.Settlements.Where(s => s != null && s.IsFortification && s.SiegeEvent != null).OrderBy(s => s.GetPosition2D.Distance(at)).FirstOrDefault();
                string kind = null; Settlement place = null;
                if (besieged != null && besieged.GetPosition2D.Distance(at) < P("aiOrderReach", 120)) { kind = "defend"; place = besieged; }
                else
                {
                    var target = RealmWar.TargetOf(k);
                    if (target != null && target.GetPosition2D.Distance(at) < P("aiOrderReach", 120) * 1.5) { kind = "siege"; place = target; }
                }
                if (kind == null) continue;
                lastOrder[h.StringId] = today; lastOrderReal[h.StringId] = DateTime.UtcNow;
                var res = RealmCommands.Submit("realm.orderPlayer", "ai:" + k.StringId, k.Leader, new Dictionary<string, object> {
                    { "hero", h.StringId }, { "kind", kind }, { "s", place.StringId }, { "days", P("aiOrderGiveDays", 5) }, { "fine", P("aiOrderFine", 5000) },
                    { "rel", P("aiOrderRelation", 10) }, { "inf", P("aiOrderInfluence", 20) } }, true, false, "");
                Log.W("RealmCourt: " + k.Name + "'s AI king ordered " + h.Name + ": " + kind + " " + place.Name + " -> " + (res.Ok ? "sent" : res.Key));
            }
        }

        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null || R() == null || GameRules.Active("realmCommands") == null) return;
            var now = DateTime.UtcNow;
            if (now >= nextOffices) { nextOffices = now.AddMinutes(10); try { Offices(); } catch (Exception e) { Log.W("RealmCourt offices: " + (e.InnerException ?? e).Message); } }
            if (now >= nextOrders) { nextOrders = now.AddMinutes(2); try { Orders(); } catch (Exception e) { Log.W("RealmCourt orders: " + (e.InnerException ?? e).Message); } }
        }
    }
}

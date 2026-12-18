// =====================================================================================================================
//  system/RealmEvents.cs  v1 (16/12/2026) — Ahmed 16/12: "events and surprises that happen at random, so the game has more
//  excitement and the players love our server more". Server only. Studio rule "realmEvents" (الممالك والعشاير).
//
//  Every everyMinutes (real minutes) there is chance% that one world event happens (never the same one twice in a row).
//  Each one is told to EVERY online player in the middle of the screen, in his own language, and written to the log and
//  to the event bus ("worldEvent"). Only the game's own actions and the realm ledger are used (Coop sends them to all).
//    warlord    a bandit band near a town grows into a warlord's host (warlordSize men). Whoever destroys it gets
//               warlordGold and warlordInfluence (news to all).
//    bounty     an AI king at war puts a price (bountyGold) on an enemy lord: whoever destroys that lord's party gets it.
//    harvest    a kingdom's towns fill their stores (+harvestFood food each).
//    famine     a town and its neighbours lose famineShare% of their food — their kings must send convoys (RealmStore).
//    treasure   a kingdom finds a gold vein: treasureGold into its treasury (ledger).
//    festival   the most loyal kingdom holds a festival: every clan +festivalLoyalty loyalty, each player clan
//               +festivalInfluence influence.
//    defection  an AI clan with low loyalty (and no fief) changes sides to an enemy kingdom that has room (Coodsz cap).
//    comet      a comet over Calradia: every grudge -comet% and every trust +5 (a quiet week, perhaps).
//  Studio: each event can be switched off (param "<name>": false) and every number above is a param.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Aurelion.Core
{
    public static class RealmEvents
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static readonly Random rnd = new Random();
        static Dictionary<string, object> R() { return GameRules.Active("realmEvents"); }
        static double P(string k, double d) { var r = R(); return r == null ? d : Mj.N(r, k, d); }
        static bool On(string k) { var r = R(); return r != null && Mj.B(r, k, true); }
        static DateTime next = DateTime.UtcNow.AddMinutes(8); static string last = ""; static bool hooked;
        sealed class Hunt { public string Party, Kind, By, Name; public int Gold, Inf; public DateTime Until; }
        static readonly List<Hunt> hunts = new List<Hunt>();
        static readonly object owner = new object();
        static readonly string[] All = { "warlord", "bounty", "harvest", "famine", "treasure", "festival", "defection", "comet" };

        static string V(string key)
        {
            int n = 0; while (n < 9 && RealmText.Has(key + "." + (n + 1))) n++;
            return n == 0 ? key : key + "." + (1 + rnd.Next(n));
        }
        static void News(string from, string key, params object[] a) { RealmCommands.NotifyAll("center", from, V(key), a); }
        static bool Live(Kingdom k) { return k != null && !k.IsEliminated && k.Leader != null; }

        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null || R() == null) return;
            if (!hooked)
            {
                hooked = true;
                try { CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(owner, (mp, by) => { try { Destroyed(mp, by); } catch (Exception e) { Log.W("RealmEvents destroyed: " + e.Message); } }); }
                catch (Exception e) { Log.W("RealmEvents hook: " + e.Message); }
            }
            var now = DateTime.UtcNow;
            lock (hunts) hunts.RemoveAll(h => now > h.Until);
            if (now < next) return;
            next = now.AddMinutes(Math.Max(3, P("everyMinutes", 25)));
            if (rnd.NextDouble() * 100 >= P("chance", 70)) return;
            if (AdminHost.OnlinePlayerHeroes().Count == 0 && !Mj.B(R(), "withoutPlayers", false)) return;
            var pool = All.Where(x => x != last && On(x)).OrderBy(x => rnd.Next()).ToList();
            foreach (var e in pool)
            {
                bool done = false;
                try { done = Run(e); } catch (Exception x) { Log.W("RealmEvents " + e + ": " + (x.InnerException ?? x).Message); }
                if (done) { last = e; RealmCore.Publish("worldEvent", e, "", "", ""); break; }
            }
        }
        // a world event now (the owner's Studio / admin: "event <name>")
        public static string Force(string name)
        {
            if (Array.IndexOf(All, name) < 0) return "unknown event";
            try { return Run(name) ? "ok" : "not possible now"; } catch (Exception e) { return e.Message; }
        }

        static bool Run(string e)
        {
            switch (e)
            {
                case "warlord": return Warlord();
                case "bounty": return Bounty();
                case "harvest": return Harvest();
                case "famine": return Famine();
                case "treasure": return Treasure();
                case "festival": return Festival();
                case "defection": return Defection();
                case "comet": return Comet();
            }
            return false;
        }

        // ------------------------------------------------------------ the events
        static bool Warlord()
        {
            int size = (int)P("warlordSize", 220);
            var towns = Settlement.All.Where(s => s != null && s.IsTown && s.MapFaction is Kingdom && s.SiegeEvent == null).ToList();
            if (towns.Count == 0) return false;
            var bands = MobileParty.AllBanditParties.Where(p => p != null && p.IsActive && p.MapEvent == null && p.CurrentSettlement == null && p.MemberRoster.TotalManCount >= 8
                && p.ActualClan != null && p.ActualClan.StringId != "looters").ToList();
            var pick = bands.Select(p => new { p, t = towns.OrderBy(t => t.GetPosition2D.Distance(p.GetPosition2D)).First() })
                .Where(x => x.t.GetPosition2D.Distance(x.p.GetPosition2D) < 40).OrderBy(x => rnd.Next()).FirstOrDefault();
            if (pick == null) return false;
            var roster = pick.p.MemberRoster; int have = roster.TotalManCount;
            var lines = new List<KeyValuePair<CharacterObject, int>>();
            for (int i = 0; i < roster.Count; i++) { var el = roster.GetElementCopyAtIndex(i); if (el.Character != null && !el.Character.IsHero) lines.Add(new KeyValuePair<CharacterObject, int>(el.Character, el.Number)); }
            if (lines.Count == 0) return false;
            int add = Math.Max(0, size - have), baseN = lines.Sum(x => x.Value);
            foreach (var l in lines) roster.AddToCounts(l.Key, (int)Math.Round(add * (double)l.Value / baseN));
            var h = new Hunt { Party = pick.p.StringId, Kind = "warlord", Gold = (int)P("warlordGold", 60000), Inf = (int)P("warlordInfluence", 50), Until = DateTime.UtcNow.AddMinutes(P("warlordMinutes", 90)), Name = pick.p.Name.ToString() };
            lock (hunts) hunts.Add(h);
            News("", "ev.warlord", pick.t.Name.ToString(), pick.p.MemberRoster.TotalManCount.ToString(IC), h.Gold.ToString("N0", IC));
            Log.W("RealmEvents: WARLORD — " + pick.p.Name + " near " + pick.t.Name + " grew to " + pick.p.MemberRoster.TotalManCount + " men (bounty " + h.Gold + ")");
            return true;
        }
        static bool Bounty()
        {
            var kings = Kingdom.All.Where(k => Live(k) && !GameRules.IsPlayer(k.Leader)).OrderBy(x => rnd.Next()).ToList();
            foreach (var k in kings)
            {
                var foes = Kingdom.All.Where(o => Live(o) && o != k && FactionManager.IsAtWarAgainstFaction(k, o)).ToList();
                if (foes.Count == 0) continue;
                var lords = MobileParty.All.Where(p => p != null && p.IsActive && p.IsLordParty && p.LeaderHero != null && !GameRules.IsPlayer(p.LeaderHero) && foes.Contains(p.MapFaction as Kingdom)
                    && p.MemberRoster.TotalManCount >= 60).OrderByDescending(p => p.Party.EstimatedStrength).Take(6).ToList();
                if (lords.Count == 0) continue;
                var t = lords[rnd.Next(lords.Count)];
                var h = new Hunt { Party = t.StringId, Kind = "bounty", By = k.StringId, Gold = (int)P("bountyGold", 40000), Inf = (int)P("bountyInfluence", 30), Until = DateTime.UtcNow.AddMinutes(P("bountyMinutes", 120)), Name = t.LeaderHero.Name.ToString() };
                lock (hunts) hunts.Add(h);
                News(k.Leader.StringId, "ev.bounty", k.Leader.Name.ToString(), k.Name.ToString(), t.LeaderHero.Name.ToString(), t.MapFaction.Name.ToString(), h.Gold.ToString("N0", IC));
                Log.W("RealmEvents: BOUNTY — " + k.Name + " on " + t.LeaderHero.Name + " (" + h.Gold + ")");
                return true;
            }
            return false;
        }
        static void Destroyed(MobileParty mp, PartyBase by)
        {
            if (mp == null) return;
            Hunt h; lock (hunts) h = hunts.FirstOrDefault(x => x.Party == mp.StringId);
            if (h == null) return;
            lock (hunts) hunts.Remove(h);
            var hero = by == null ? null : by.LeaderHero;
            if (hero == null && by != null && by.MobileParty != null && by.MobileParty.Army != null && by.MobileParty.Army.LeaderParty != null) hero = by.MobileParty.Army.LeaderParty.LeaderHero;
            if (hero == null) { Log.W("RealmEvents: " + h.Kind + " " + h.Name + " was destroyed, nobody to reward"); return; }
            if (h.Kind == "bounty" && hero.Clan != null && hero.Clan.Kingdom != null && !FactionManager.IsAtWarAgainstFaction(hero.Clan.Kingdom, mp.MapFaction)) return;
            GiveGoldAction.ApplyBetweenCharacters(null, hero, h.Gold, true);
            if (hero.Clan != null && h.Inf > 0) try { ChangeClanInfluenceAction.Apply(hero.Clan, h.Inf); } catch { }
            News(hero.StringId, h.Kind == "warlord" ? "ev.warlordDone" : "ev.bountyDone", hero.Name.ToString(), h.Name, h.Gold.ToString("N0", IC));
            Log.W("RealmEvents: " + h.Kind + " " + h.Name + " destroyed by " + hero.Name + " — reward " + h.Gold + " gold, " + h.Inf + " influence");
        }
        static bool Harvest()
        {
            var k = Kingdom.All.Where(x => Live(x) && x.Fiefs.Any(f => f != null && f.IsTown)).OrderBy(x => rnd.Next()).FirstOrDefault();
            if (k == null) return false;
            float add = (float)P("harvestFood", 150); int n = 0;
            foreach (var t in k.Fiefs.Where(f => f != null && f.IsTown).ToList()) { t.FoodStocks = Math.Min(t.FoodStocks + add, Math.Max(t.FoodStocks, t.FoodStocksUpperLimit())); n++; }
            News(k.Leader.StringId, "ev.harvest", k.Name.ToString(), n.ToString(IC), ((int)add).ToString(IC));
            Log.W("RealmEvents: HARVEST in " + k.Name + " (" + n + " towns +" + add + " food)");
            return true;
        }
        static bool Famine()
        {
            var towns = Settlement.All.Where(s => s != null && s.IsTown && s.Town != null && s.MapFaction is Kingdom && s.Town.FoodStocks > 60).ToList();
            if (towns.Count == 0) return false;
            var c = towns[rnd.Next(towns.Count)];
            var hit = towns.OrderBy(t => t.GetPosition2D.Distance(c.GetPosition2D)).Take((int)P("famineTowns", 3)).ToList();
            double share = Math.Max(0.05, Math.Min(0.9, P("famineShare", 45) / 100.0));
            foreach (var t in hit) t.Town.FoodStocks = (float)(t.Town.FoodStocks * (1 - share));
            News("", "ev.famine", c.Name.ToString(), string.Join("، ", hit.Select(t => t.Name.ToString()).ToArray()), ((int)(share * 100)).ToString(IC));
            Log.W("RealmEvents: FAMINE around " + c.Name + " (" + hit.Count + " towns -" + (int)(share * 100) + "% food)");
            return true;
        }
        static bool Treasure()
        {
            var k = Kingdom.All.Where(Live).OrderBy(x => rnd.Next()).FirstOrDefault();
            var ks = k == null ? null : RealmCore.Kingdom(k.StringId);
            if (ks == null) return false;
            double g = Math.Round(P("treasureGold", 80000) * (0.6 + rnd.NextDouble() * 0.8) / 1000) * 1000;
            ks.Treasury += g; RealmCore.MarkDirty();
            var where = k.Settlements.Where(s => s != null && s.IsVillage).OrderBy(x => rnd.Next()).FirstOrDefault();
            News(k.Leader.StringId, "ev.treasure", k.Name.ToString(), where == null ? k.Name.ToString() : where.Name.ToString(), g.ToString("N0", IC));
            Log.W("RealmEvents: TREASURE — " + k.Name + " +" + g + " to its treasury");
            return true;
        }
        static bool Festival()
        {
            var k = Kingdom.All.Where(x => Live(x) && x.Clans.Count > 1).OrderByDescending(x => x.Clans.Where(c => c != null && !c.IsEliminated).Select(c => { var s = RealmCore.ClanState(c.StringId); return s == null ? 50.0 : s.Loyalty; }).DefaultIfEmpty(50).Average() + rnd.NextDouble() * 10).FirstOrDefault();
            if (k == null) return false;
            int loy = (int)P("festivalLoyalty", 10), inf = (int)P("festivalInfluence", 20);
            foreach (var c in k.Clans.Where(c => c != null && !c.IsEliminated).ToList())
            {
                var s = RealmCore.ClanState(c.StringId); if (s != null) s.Loyalty = Math.Min(100, s.Loyalty + loy);
                if (c.Leader != null && GameRules.IsPlayer(c.Leader) && inf > 0) try { ChangeClanInfluenceAction.Apply(c, inf); } catch { }
            }
            RealmCore.MarkDirty();
            var ks = RealmCore.Kingdom(k.StringId); var cap = ks == null || ks.Capital.Length == 0 ? null : Settlement.Find(ks.Capital);
            News(k.Leader.StringId, "ev.festival", k.Name.ToString(), cap == null ? k.Name.ToString() : cap.Name.ToString(), loy.ToString(IC), inf.ToString(IC));
            Log.W("RealmEvents: FESTIVAL in " + k.Name);
            return true;
        }
        static bool Defection()
        {
            int capMax, inK; bool capMercs;
            var cands = Clan.All.Where(c => c != null && !c.IsEliminated && c.Kingdom != null && c != c.Kingdom.RulingClan && !c.IsUnderMercenaryService && c.Leader != null && c.Leader.IsAlive
                && !GameRules.IsPlayer(c.Leader) && !KingdomRules.IsPlayerClanPublic(c) && (c.Settlements == null || c.Settlements.Count == 0 || Mj.B(R(), "defectFiefs", false)))
                .Select(c => new { c, loy = RealmCore.ClanState(c.StringId) == null ? 50 : RealmCore.ClanState(c.StringId).Loyalty })
                .Where(x => x.loy < P("defectLoyalty", 30)).OrderBy(x => x.loy).ToList();
            foreach (var x in cands)
            {
                var from = x.c.Kingdom;
                var to = Kingdom.All.Where(o => Live(o) && o != from && FactionManager.IsAtWarAgainstFaction(from, o) && !GameRules.IsPlayer(o.Leader) && !KingdomRules.KingdomFull(o, out capMax, out capMercs, out inK))
                    .OrderByDescending(o => o.CurrentTotalStrength).FirstOrDefault();
                if (to == null) continue;
                ChangeKingdomAction.ApplyByJoinToKingdom(x.c, to, default(CampaignTime), true);
                if (x.c.Kingdom != to) continue;
                News(x.c.Leader.StringId, "ev.defection", x.c.Name.ToString(), from.Name.ToString(), to.Name.ToString());
                Log.W("RealmEvents: DEFECTION — " + x.c.Name + " left " + from.Name + " for " + to.Name + " (loyalty " + x.loy + ")");
                return true;
            }
            return false;
        }
        static bool Comet()
        {
            RealmDiplomacy.Calm(P("comet", 20));
            News("", "ev.comet");
            Log.W("RealmEvents: COMET — grudges -" + P("comet", 20) + "%");
            return true;
        }
    }
}

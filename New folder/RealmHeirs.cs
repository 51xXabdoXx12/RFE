// =====================================================================================================================
//  system/RealmHeirs.cs  v1 (13/12/2026) — no kingdom and no noble AI clan is left without a head. Server only.
//  Rule "realmHeirs" (Studio: الممالك والعشاير), OFF until tested in the twin.
//
//  Ahmed 13/12: dead kings and clan leaders must not leave the world broken. The game already passes a clan to an heir
//  when one exists; this covers the cases where it does not, and keeps it from happening again:
//    1 leader   an AI noble clan whose leader is dead / missing gets the best grown-up of the clan (spouse, children,
//               brothers: oldest healthy free one first); when it has none, a NEW lord of its culture is made
//               (WorldRepair.NewLord: the game's own HeroCreator, like the game's "create clan") and leads it.
//    2 heirs    an AI noble clan with fewer than minAdults grown-ups gets new lords (perDay at most in the whole world),
//               so the game never has to end a clan because its last lord died.
//    3 ruler    a kingdom whose ruler is dead / missing, with no king election running, after graceMinutes gets a
//               ruling clan: its first ruling clan (from the campaign start) when alive and AI and in the kingdom,
//               else its strongest AI clan (tier, then men). Players can still win the throne by election/coup.
//  Every change goes on the event bus ("heir") and in the log. Players' clans are never touched.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace Aurelion.Core
{
    public static class RealmHeirs
    {
        public const string Version = "1";
        static bool subscribed; static DateTime nextCheck = DateTime.MinValue, nextReport = DateTime.MinValue;
        static int leaders, made, rulers, todayMade;
        static readonly Dictionary<string, DateTime> noRulerSince = new Dictionary<string, DateTime>(StringComparer.Ordinal);

        static Dictionary<string, object> R() { return GameRules.Active("realmHeirs"); }

        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            if (!subscribed)
            {
                subscribed = true;
                RealmCore.On("heroKilled", e => nextCheck = DateTime.UtcNow.AddSeconds(5));
                RealmCore.On("clanLeader", e => nextCheck = DateTime.UtcNow.AddSeconds(5));
                RealmCore.On("day", e => { todayMade = 0; Heirs(); });
            }
            var now = DateTime.UtcNow;
            if (now >= nextCheck)
            {
                nextCheck = now.AddMinutes(2);
                try { Leaders(); } catch (Exception ex) { Log.W("RealmHeirs leaders: " + (ex.InnerException ?? ex).Message); }
                try { Rulers(); } catch (Exception ex) { Log.W("RealmHeirs rulers: " + (ex.InnerException ?? ex).Message); }
            }
            if (now >= nextReport)
            {
                nextReport = now.AddMinutes(30);
                if (R() != null && (leaders + made + rulers) > 0) Log.W("RealmHeirs: last 30 min: " + leaders + " new clan leader(s), " + made + " new lord(s), " + rulers + " kingdom ruler(s) set");
                leaders = made = rulers = 0;
            }
        }

        static bool AiNoble(Clan c)
        {
            return c != null && !c.IsEliminated && !c.IsBanditFaction && !c.IsMinorFaction && !c.IsRebelClan && !KingdomRules.IsPlayerClanPublic(c) && c.Culture != null;
        }
        static bool Ok(Hero h) { return h != null && h.IsAlive && !h.IsChild && !h.IsDisabled && !h.IsPrisoner && !h.IsFugitive; }

        static Hero BestHeir(Clan c)
        {
            var l = c.Heroes.Where(h => Ok(h) && h != c.Leader && !GameRules.IsPlayer(h)).ToList();
            if (l.Count == 0) return null;
            var dead = c.Leader;
            // the old leader's spouse and children first, then the oldest grown-up
            var fam = l.Where(h => dead != null && (h == dead.Spouse || h.Father == dead || h.Mother == dead)).OrderByDescending(h => h.Age).FirstOrDefault();
            return fam ?? l.OrderByDescending(h => h.Age).First();
        }

        static void Leaders()
        {
            var r = R(); if (r == null) return;
            foreach (var c in Clan.All.ToList())
            {
                if (!AiNoble(c)) continue;
                var lead = c.Leader;
                if (lead != null && lead.IsAlive) continue;
                var h = BestHeir(c);
                bool fresh = false;
                if (h == null && Mj.B(r, "makeHeirs", true) && todayMade < (int)Mj.N(r, "perDay", 6) + 2)
                {
                    h = WorldRepair.NewLord(c); fresh = h != null;
                    if (fresh) { made++; todayMade++; }
                }
                if (h == null) continue;
                ChangeClanLeaderAction.ApplyWithSelectedNewLeader(c, h);
                leaders++;
                Log.W("RealmHeirs: " + c.Name + " is led by " + h.Name + (fresh ? " (new lord)" : " (heir)") + (lead == null ? "" : " after " + lead.Name));
                RealmCore.Publish("heir", c.StringId, h.StringId, fresh ? "new" : "heir", lead == null ? "" : lead.StringId);
            }
        }

        static void Heirs()
        {
            var r = R(); if (r == null) return;
            int min = (int)Mj.N(r, "minAdults", 2), per = (int)Mj.N(r, "perDay", 6);
            if (min <= 0 || per <= 0) return;
            foreach (var c in Clan.All.Where(AiNoble).OrderBy(x => x.Heroes.Count(Ok)).ToList())
            {
                if (todayMade >= per) break;
                if (c.Heroes.Count(Ok) >= min) continue;
                var h = WorldRepair.NewLord(c);
                if (h == null) continue;
                made++; todayMade++;
                Log.W("RealmHeirs: new lord " + h.Name + " for " + c.Name + " (fewer than " + min + " grown-ups)");
                RealmCore.Publish("heir", c.StringId, h.StringId, "spare", "");
            }
        }

        static void Rulers()
        {
            var r = R(); if (r == null) return;
            double grace = Mj.N(r, "graceMinutes", 10);
            foreach (var k in Kingdom.All.ToList())
            {
                if (k == null || k.IsEliminated) continue;
                var rc = k.RulingClan; var lead = k.Leader;
                bool fine = rc != null && !rc.IsEliminated && rc.Kingdom == k && lead != null && lead.IsAlive;
                if (fine) { noRulerSince.Remove(k.StringId); continue; }
                bool electing = false;
                try { electing = k.UnresolvedDecisions.Any(d => d != null && d.GetType().Name.IndexOf("KingSelection", StringComparison.Ordinal) >= 0); } catch { }
                if (electing) continue;   // the game's own election decides first
                DateTime since;
                if (!noRulerSince.TryGetValue(k.StringId, out since)) { noRulerSince[k.StringId] = DateTime.UtcNow; continue; }
                if ((DateTime.UtcNow - since).TotalMinutes < grace) continue;
                var pick = Pick(k);
                if (pick == null) continue;
                ChangeRulingClanAction.Apply(k, pick);
                noRulerSince.Remove(k.StringId); rulers++;
                Log.W("RealmHeirs: " + k.Name + " is ruled by " + pick.Name + " (" + (pick.Leader == null ? "-" : pick.Leader.Name.ToString()) + ")");
                RealmCore.Publish("heir", k.StringId, pick.StringId, "ruler", rc == null ? "" : rc.StringId);
            }
        }

        static Clan Pick(Kingdom k)
        {
            var first = WorldRepair.FirstRulingClan(k.StringId);
            var c = k.Clans.FirstOrDefault(x => x != null && x.StringId == first);
            if (c != null && AiNoble(c) && c.Leader != null && c.Leader.IsAlive && !c.IsUnderMercenaryService) return c;
            return k.Clans.Where(x => AiNoble(x) && x.Leader != null && x.Leader.IsAlive && !x.IsUnderMercenaryService)
                .OrderByDescending(x => x.Tier).ThenByDescending(x => x.WarPartyComponents.Sum(w => w.MobileParty == null ? 0 : w.MobileParty.MemberRoster.TotalManCount)).FirstOrDefault();
        }
    }
}

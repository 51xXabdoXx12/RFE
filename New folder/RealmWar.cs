// =====================================================================================================================
//  system/RealmWar.cs  v1 (13/12/2026) — the war brain of the kingdoms. Server only. Rule "realmWar" (Studio: الممالك
//  والعشاير), OFF until tested in the twin.
//
//  Orders (through RealmCommands: roles, checks, journal, result in the player's language):
//    realm.warTarget {s}     king / marshal: the kingdom's war target (an enemy town or castle). The kingdom's armies
//                            that are strong enough march on it and besiege it.
//    realm.clearTarget {}    king / marshal: no target; the armies go back to their own decisions.
//    realm.callArmy {s}      king / marshal: the marshal (or the strongest free AI lord) calls an army of the nearest free
//                            AI lords of the kingdom (the game's own Kingdom.CreateArmy) to besiege s.
//    realm.defend {s}        king / marshal: the nearest free AI lords go to defend our town / castle s.
//    realm.raid {s}          king / marshal: the nearest free AI lord raids the enemy village s.
//  The brain (every game day, AI kingdoms at war; player kingdoms only follow their king's / marshal's target):
//    - picks a target: the enemy fief closest to our own fiefs with the weakest defence (garrison + militia);
//    - sends each army of the kingdom that is at least attackRatio × the target's defence to besiege it;
//    - when one of our fiefs is besieged, sends free lords nearby (up to defenders) to defend it.
//  Parties under an order keep it (their own decisions paused, AiHold) until it is done, the target is no longer
//  valid, or holdDays pass; then they are released. Held parties are written to Admin\state\ai-hold.json and released
//  after every restart, so no party can stay frozen.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using Res = Aurelion.Core.RealmCommands.Res;
using Ctx = Aurelion.Core.RealmCommands.Ctx;

namespace Aurelion.Core
{
    // parties whose own AI decisions we paused; always released again (also after a restart)
    public static class AiHold
    {
        static readonly HashSet<string> held = new HashSet<string>(StringComparer.Ordinal);
        static bool loaded; static bool dirty;
        static string FilePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "ai-hold.json"); } }
        public static void Hold(MobileParty p) { if (p == null) return; try { p.Ai.SetDoNotMakeNewDecisions(true); } catch { } if (held.Add(p.StringId)) dirty = true; }
        public static void Release(MobileParty p) { if (p == null) return; try { p.Ai.SetDoNotMakeNewDecisions(false); } catch { } if (held.Remove(p.StringId)) dirty = true; }
        public static bool IsHeld(MobileParty p) { return p != null && held.Contains(p.StringId); }
        public static void Tick()
        {
            if (!loaded)
            {   // after a restart nothing is under an order any more: free everything that was held
                loaded = true;
                try
                {
                    if (File.Exists(FilePath))
                    {
                        var ids = File.ReadAllText(FilePath).Split(new[] { ',', '[', ']', '"', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                        int n = 0;
                        foreach (var mp in MobileParty.All) if (mp != null && ids.Contains(mp.StringId)) { try { mp.Ai.SetDoNotMakeNewDecisions(false); n++; } catch { } }
                        if (n > 0) Log.W("AiHold: released " + n + " parties held before the restart");
                        File.WriteAllText(FilePath, "[]");
                    }
                }
                catch (Exception e) { Log.W("AiHold load: " + e.Message); }
            }
            if (dirty)
            {
                dirty = false;
                try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)); File.WriteAllText(FilePath, "[" + string.Join(",", held.Select(x => "\"" + x + "\"").ToArray()) + "]"); } catch { }
            }
        }
    }

    public static class RealmWar
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static Dictionary<string, object> R() { return GameRules.Active("realmWar"); }
        static double P(Dictionary<string, object> r, string k, double d) { return Mj.N(r, k, d); }

        class Target { public string Kingdom, Settlement, By; public DateTime Until; }
        class Job { public string Party, Settlement, Kind, Kingdom; public DateTime Until; }
        static readonly Dictionary<string, Target> targets = new Dictionary<string, Target>(StringComparer.Ordinal);
        static readonly List<Job> jobs = new List<Job>();
        static bool subscribed; static DateTime nextCheck = DateTime.MinValue, nextReport = DateTime.MinValue;
        static int nSiege, nDefend, nRaid, nArmy;

        // ------------------------------------------------------------ helpers
        static bool AtWar(Kingdom k, IFaction f) { return k != null && f != null && f != k && FactionManager.IsAtWarAgainstFaction(k, f); }
        static float Defence(Settlement s)
        {
            float g = 0;
            try { if (s.Town != null && s.Town.GarrisonParty != null) g = s.Town.GarrisonParty.Party.EstimatedStrength; } catch { }
            return g + s.Militia * 0.6f + 1f;
        }
        static float Strength(MobileParty p)
        {
            if (p == null) return 0;
            try { if (p.Army != null && p.Army.LeaderParty == p) return p.Army.Parties.Sum(x => x.Party.EstimatedStrength); return p.Party.EstimatedStrength; } catch { return p.MemberRoster.TotalManCount; }
        }
        static bool FreeLord(MobileParty p, Kingdom k)
        {
            return p != null && p.IsActive && p.IsLordParty && p.LeaderHero != null && p.MapFaction == k && !GameRules.IsPlayer(p.LeaderHero)
                && p.MapEvent == null && p.SiegeEvent == null && p.Army == null && p.AttachedTo == null && !AiHold.IsHeld(p)
                && p.MemberRoster.TotalManCount >= 20 && !p.LeaderHero.IsPrisoner;
        }
        static List<MobileParty> FreeLords(Kingdom k, Settlement near, int max)
        {
            var at = near.GetPosition2D;
            return MobileParty.All.Where(p => FreeLord(p, k)).OrderBy(p => p.GetPosition2D.Distance(at)).Take(max).ToList();
        }
        static float DistToUs(Kingdom k, Settlement s)
        {
            var at = s.GetPosition2D; float best = float.MaxValue;
            foreach (var f in k.Settlements) if (f != null && f.IsFortification) { var d = f.GetPosition2D.Distance(at); if (d < best) best = d; }
            return best;
        }
        static float EnemyDist(Kingdom k, Settlement s)
        {
            var at = s.GetPosition2D; float best = float.MaxValue;
            foreach (var f in Settlement.All) if (f != null && f.IsFortification && AtWar(k, f.MapFaction)) { var d = f.GetPosition2D.Distance(at); if (d < best) best = d; }
            return best;
        }
        static Settlement Find(string id) { return string.IsNullOrEmpty(id) ? null : Settlement.Find(id); }
        static void AddJob(MobileParty p, Settlement s, string kind, Kingdom k, double days)
        {
            jobs.RemoveAll(j => j.Party == p.StringId);
            jobs.Add(new Job { Party = p.StringId, Settlement = s.StringId, Kind = kind, Kingdom = k.StringId, Until = DateTime.UtcNow.AddMinutes(days * MinutesPerDay()) });
            AiHold.Hold(p);
            Issue(p, s, kind);
        }
        // RealmOrders: a direct order from the king / an officer to one AI lord's party (held until done or time out)
        public static bool Command(MobileParty p, Settlement s, string kind, Kingdom k, double days)
        {
            if (p == null || s == null || k == null || !p.IsActive) return false;
            if (p.Army != null && p.Army.LeaderParty != p) return false;
            AddJob(p, s, kind == "siege" ? "siege" : kind == "defend" ? "defend" : kind == "patrol" ? "patrol" : "rally", k, days);
            return true;
        }
        public static void Release(MobileParty p) { if (p == null) return; var j = jobs.FirstOrDefault(x => x.Party == p.StringId); if (j != null) Drop(j); }
        static double MinutesPerDay() { var r = R(); return r == null ? 2.5 : P(r, "minutesPerDay", 2.5); }
        static void Issue(MobileParty p, Settlement s, string kind)
        {
            if (kind == "siege") p.SetMoveBesiegeSettlement(s, MobileParty.NavigationType.Default);
            else if (kind == "defend") p.SetMoveDefendSettlement(s, false, MobileParty.NavigationType.Default);
            else if (kind == "raid") p.SetMoveRaidSettlement(s, MobileParty.NavigationType.Default, false);
            else if (kind == "patrol" || kind == "cover" || kind == "guard") p.SetMovePatrolAroundSettlement(s, MobileParty.NavigationType.Default, false);
            else if (kind == "rally") p.SetMoveGoToSettlement(s, MobileParty.NavigationType.Default, false);
            else if (kind == "hunt")
            {   // the nearest bandit party around the place, else patrol there
                var at = s.GetPosition2D; MobileParty best = null; float bd = 45f;
                foreach (var b in MobileParty.All)
                {
                    if (b == null || !b.IsActive || !b.IsBandit || b.MapEvent != null) continue;
                    var d = b.GetPosition2D.Distance(at); if (d < bd) { bd = d; best = b; }
                }
                if (best != null) p.SetMoveEngageParty(best, MobileParty.NavigationType.Default);
                else p.SetMovePatrolAroundSettlement(s, MobileParty.NavigationType.Default, false);
            }
        }

        // ------------------------------------------------------------ orders
        public static Res WarTarget(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var s = Find(c.S("s"));
            if (s == null || !s.IsFortification) return Res.N("cmd.badarg", c.S("s"));
            if (!AtWar(c.Kingdom, s.MapFaction)) return Res.N("war.notenemy", s.Name.ToString());
            targets[c.Kingdom.StringId] = new Target { Kingdom = c.Kingdom.StringId, Settlement = s.StringId, By = c.Issuer, Until = DateTime.UtcNow.AddMinutes(P(r, "targetDays", 10) * MinutesPerDay()) };
            int sent = SendArmies(c.Kingdom, s, r);
            RealmCore.Publish("warTarget", c.Kingdom.StringId, s.StringId, "", c.Issuer);
            return Res.Y("war.target", s.Name.ToString(), sent.ToString(IC));
        }
        public static Res ClearTarget(Ctx c)
        {
            targets.Remove(c.Kingdom.StringId);
            foreach (var j in jobs.Where(x => x.Kingdom == c.Kingdom.StringId && x.Kind == "siege").ToList()) Drop(j);
            return Res.Y("war.cleared");
        }
        public static Res CallArmy(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var s = Find(c.S("s"));
            if (s == null || !s.IsFortification || !AtWar(c.Kingdom, s.MapFaction)) return Res.N("war.notenemy", s == null ? c.S("s") : s.Name.ToString());
            if (c.Kingdom.Armies.Count >= (int)P(r, "maxArmies", 3)) return Res.N("war.manyarmies", ((int)P(r, "maxArmies", 3)).ToString(IC));
            var lords = FreeLords(c.Kingdom, s, 40);
            MobileParty leadP = null;
            var marshalId = c.K != null && c.K.Offices != null && c.K.Offices.ContainsKey("marshal") ? c.K.Offices["marshal"] : "";
            leadP = lords.FirstOrDefault(p => p.LeaderHero.StringId == marshalId) ?? lords.OrderByDescending(p => p.Party.EstimatedStrength).FirstOrDefault();
            if (leadP == null) return Res.N("war.nolords");
            var others = lords.Where(p => p != leadP).OrderBy(p => p.GetPosition2D.Distance(leadP.GetPosition2D)).Take((int)P(r, "armySize", 6)).ToList();
            if (others.Count < 1) return Res.N("war.nolords");
            c.Kingdom.CreateArmy(leadP.LeaderHero, s, Army.ArmyTypes.Besieger, new MBList<MobileParty>(others));
            nArmy++;
            if (leadP.Army != null) AddJob(leadP, s, "siege", c.Kingdom, P(r, "holdDays", 6));
            RealmCore.Publish("callArmy", c.Kingdom.StringId, leadP.LeaderHero.StringId, s.StringId, c.Issuer);
            return Res.Y("war.army", leadP.LeaderHero.Name.ToString(), (others.Count + 1).ToString(IC), s.Name.ToString());
        }
        public static Res Defend(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var s = Find(c.S("s"));
            if (s == null || !s.IsFortification || s.MapFaction != c.Kingdom) return Res.N("cmd.badarg", c.S("s"));
            var lords = FreeLords(c.Kingdom, s, (int)P(r, "defenders", 3));
            if (lords.Count == 0) return Res.N("war.nolords");
            foreach (var p in lords) { AddJob(p, s, "defend", c.Kingdom, P(r, "holdDays", 6)); nDefend++; }
            return Res.Y("war.defend", lords.Count.ToString(IC), s.Name.ToString());
        }
        public static Res Raid(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var s = Find(c.S("s"));
            if (s == null || !s.IsVillage || s.IsRaided || s.IsUnderRaid || !AtWar(c.Kingdom, s.MapFaction)) return Res.N("war.notenemy", s == null ? c.S("s") : s.Name.ToString());
            var p = FreeLords(c.Kingdom, s, 1).FirstOrDefault();
            if (p == null) return Res.N("war.nolords");
            AddJob(p, s, "raid", c.Kingdom, P(r, "holdDays", 6)); nRaid++;
            return Res.Y("war.raid", p.LeaderHero.Name.ToString(), s.Name.ToString());
        }

        // batch 9 (13/12, Ahmed: a wide list of orders for the king and his commanders)
        static Settlement OurFort(Ctx c) { var s = Find(c.S("s")); return s != null && s.IsFortification && s.MapFaction == c.Kingdom ? s : null; }
        static MobileParty OurArmy(Ctx c)
        {
            var id = c.S("army");
            var a = c.Kingdom.Armies.FirstOrDefault(x => x.LeaderParty != null && x.LeaderParty.LeaderHero != null && x.LeaderParty.LeaderHero.StringId == id);
            return a == null ? null : a.LeaderParty;
        }
        static Res Lords(Ctx c, Settlement s, string kind, int n, string okKey)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var lords = FreeLords(c.Kingdom, s, n);
            if (lords.Count == 0) return Res.N("war.nolords");
            foreach (var p in lords) AddJob(p, s, kind, c.Kingdom, P(r, "holdDays", 6));
            RealmCore.Publish("warOrder", c.Kingdom.StringId, kind, s.StringId, c.Issuer);
            return Res.Y(okKey, lords.Count.ToString(IC), s.Name.ToString());
        }
        // border patrol (مرابطة): lords patrol around one of our towns / castles
        public static Res Patrol(Ctx c) { var s = OurFort(c); if (s == null) return Res.N("cmd.badarg", c.S("s")); return Lords(c, s, "patrol", (int)P(R() ?? new Dictionary<string, object>(), "patrolLords", 3), "war.patrol"); }
        // rally: free lords gather at one of our towns / castles and wait there
        public static Res Rally(Ctx c) { var s = OurFort(c); if (s == null) return Res.N("cmd.badarg", c.S("s")); return Lords(c, s, "rally", (int)P(R() ?? new Dictionary<string, object>(), "rallyLords", 8), "war.rally"); }
        // hunt: free lords clear the bandits around one of our towns / castles
        public static Res Hunt(Ctx c) { var s = OurFort(c); if (s == null) return Res.N("cmd.badarg", c.S("s")); return Lords(c, s, "hunt", (int)P(R() ?? new Dictionary<string, object>(), "patrolLords", 3), "war.hunt"); }
        // an army of the nearest free lords to defend one of our fiefs (the game's Defender army)
        public static Res DefenseArmy(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var s = OurFort(c); if (s == null) return Res.N("cmd.badarg", c.S("s"));
            if (c.Kingdom.Armies.Count >= (int)P(r, "maxArmies", 3)) return Res.N("war.manyarmies", ((int)P(r, "maxArmies", 3)).ToString(IC));
            var lords = FreeLords(c.Kingdom, s, 40);
            var leadP = lords.OrderByDescending(p => p.Party.EstimatedStrength).FirstOrDefault();
            if (leadP == null) return Res.N("war.nolords");
            var others = lords.Where(p => p != leadP).OrderBy(p => p.GetPosition2D.Distance(leadP.GetPosition2D)).Take((int)P(r, "armySize", 6)).ToList();
            if (others.Count < 1) return Res.N("war.nolords");
            c.Kingdom.CreateArmy(leadP.LeaderHero, s, Army.ArmyTypes.Defender, new MBList<MobileParty>(others));
            nArmy++;
            if (leadP.Army != null) AddJob(leadP, s, "defend", c.Kingdom, P(r, "holdDays", 6));
            RealmCore.Publish("callArmy", c.Kingdom.StringId, leadP.LeaderHero.StringId, s.StringId, c.Issuer);
            return Res.Y("war.defArmy", leadP.LeaderHero.Name.ToString(), (others.Count + 1).ToString(IC), s.Name.ToString());
        }
        // one army of ours: besiege a place / break up
        public static Res ArmySiege(Ctx c)
        {
            var r = R(); if (r == null) return Res.N("cmd.off");
            var lp = OurArmy(c); if (lp == null) return Res.N("cmd.badarg", c.S("army"));
            var s = Find(c.S("s"));
            if (s == null || !s.IsFortification || !AtWar(c.Kingdom, s.MapFaction)) return Res.N("war.notenemy", s == null ? c.S("s") : s.Name.ToString());
            if (GameRules.IsPlayer(lp.LeaderHero)) return Res.N("war.playerArmy");
            AddJob(lp, s, "siege", c.Kingdom, P(r, "holdDays", 6)); nSiege++;
            return Res.Y("war.armyGo", lp.LeaderHero.Name.ToString(), s.Name.ToString());
        }
        public static Res Disband(Ctx c)
        {
            var lp = OurArmy(c); if (lp == null || lp.Army == null) return Res.N("cmd.badarg", c.S("army"));
            if (GameRules.IsPlayer(lp.LeaderHero)) return Res.N("war.playerArmy");
            var name = lp.LeaderHero.Name.ToString();
            foreach (var p in lp.Army.Parties.ToList()) { var j = jobs.FirstOrDefault(x => x.Party == p.StringId); if (j != null) Drop(j); }
            DisbandArmyAction.ApplyByObjectiveFinished(lp.Army);
            return Res.Y("war.disband", name);
        }
        // every order of the kingdom is cancelled; all parties go back to their own decisions
        public static Res CancelAll(Ctx c)
        {
            int n = 0;
            foreach (var j in jobs.Where(x => x.Kingdom == c.Kingdom.StringId).ToList()) { Drop(j); n++; }
            targets.Remove(c.Kingdom.StringId);
            return Res.Y("war.cancelled", n.ToString(IC));
        }

        // ------------------------------------------------------------ brain
        static int SendArmies(Kingdom k, Settlement s, Dictionary<string, object> r)
        {
            int sent = 0; float need = Defence(s) * (float)P(r, "attackRatio", 1.6);
            foreach (var a in k.Armies.ToList())
            {
                var lp = a.LeaderParty;
                if (lp == null || lp.LeaderHero == null || GameRules.IsPlayer(lp.LeaderHero) || lp.MapEvent != null || lp.SiegeEvent != null) continue;
                if (Strength(lp) < need) continue;
                AddJob(lp, s, "siege", k, P(r, "holdDays", 6)); sent++; nSiege++;
            }
            return sent;
        }
        static Settlement PickTarget(Kingdom k)
        {
            Settlement best = null; float bestScore = float.MaxValue;
            foreach (var s in Settlement.All)
            {
                if (s == null || !s.IsFortification || !AtWar(k, s.MapFaction) || s.SiegeEvent != null) continue;
                string why; if (KingdomRules.SiegeProtected(s, out why)) continue;   // 18/12: its players are offline (10 real hours)
                float d = DistToUs(k, s); if (d > 120) continue;
                float score = Defence(s) * (1f + d / 40f);
                if (score < bestScore) { bestScore = score; best = s; }
            }
            return best;
        }
        static void Daily()
        {
            var r = R(); if (r == null) return;
            foreach (var k in Kingdom.All.ToList())
            {
                if (k == null || k.IsEliminated || k.Leader == null) continue;
                bool ai = !GameRules.IsPlayer(k.Leader);
                Target t; targets.TryGetValue(k.StringId, out t);
                var ts = t == null ? null : Find(t.Settlement);
                if (t != null && (ts == null || !AtWar(k, ts.MapFaction) || DateTime.UtcNow > t.Until)) { targets.Remove(k.StringId); t = null; ts = null; }
                if (t == null && ai && Mj.B(r, "aiBrain", true) && Kingdom.All.Any(o => AtWar(k, o)))
                {
                    ts = PickTarget(k);
                    if (ts != null) targets[k.StringId] = new Target { Kingdom = k.StringId, Settlement = ts.StringId, By = "ai", Until = DateTime.UtcNow.AddMinutes(P(r, "targetDays", 10) * MinutesPerDay()) };
                }
                // 16/12: an ally's target becomes ours when we have none (allies march together)
                if (ts == null && ai && Mj.B(r, "aiBrain", true))
                    foreach (var al in RealmDiplomacy.AlliesOf(k.StringId))
                    {
                        Target at; if (!targets.TryGetValue(al, out at)) continue;
                        var s2 = Find(at.Settlement); if (s2 == null || !AtWar(k, s2.MapFaction)) continue;
                        ts = s2; targets[k.StringId] = new Target { Kingdom = k.StringId, Settlement = s2.StringId, By = "ally", Until = at.Until }; break;
                    }
                if (ts != null) SendArmies(k, ts, r);
                if (ai && Mj.B(r, "aiBrain", true)) { try { Smarter(k, ts, r); } catch (Exception ex) { Log.W("RealmWar brain " + k.Name + ": " + (ex.InnerException ?? ex).Message); } }
                // defence of our besieged fiefs (AI kingdoms always; player kingdoms when aiDefendPlayers)
                if (ai || Mj.B(r, "aiDefendPlayers", true))
                    foreach (var f in k.Settlements.Where(x => x != null && x.IsFortification && x.SiegeEvent != null).ToList())
                    {
                        if (jobs.Count(j => j.Settlement == f.StringId && j.Kind == "defend") > 0) continue;
                        foreach (var p in FreeLords(k, f, (int)P(r, "defenders", 3)).Where(p => p.GetPosition2D.Distance(f.GetPosition2D) < 60)) { AddJob(p, f, "defend", k, P(r, "holdDays", 6)); nDefend++; }
                    }
            }
        }
        // 16/12 (Ahmed: "besiege with one army and keep another outside; weaken the enemy by raiding first; defend in time")
        public static Settlement TargetOf(Kingdom k)
        {
            Target t; var s = k != null && targets.TryGetValue(k.StringId, out t) ? Find(t.Settlement) : null;
            string why; if (s != null && KingdomRules.SiegeProtected(s, out why)) return null;   // 18/12: offline players' 10 real hours
            return s;
        }
        static bool ProtectedNow(Settlement s) { string why; return KingdomRules.SiegeProtected(s, out why); }
        static bool Threat(Kingdom k, Settlement s, float reach)
        {
            var at = s.GetPosition2D;
            foreach (var a in Kingdom.All)
            {
                if (a == null || a == k || !AtWar(k, a)) continue;
                foreach (var ar in a.Armies) { var lp = ar.LeaderParty; if (lp != null && lp.IsActive && lp.GetPosition2D.Distance(at) < reach) return true; }
            }
            return false;
        }
        static void Smarter(Kingdom k, Settlement ts, Dictionary<string, object> r)
        {
            int maxArmies = (int)P(r, "maxArmies", 3);
            // 1) no army strong enough for the target: the marshal (or the strongest free lord) gathers one
            if (ts != null && Mj.B(r, "aiArmies", true) && k.Armies.Count < maxArmies && ts.SiegeEvent == null)
            {
                float need = Defence(ts) * (float)P(r, "attackRatio", 1.6);
                bool strongEnough = k.Armies.Any(a => a.LeaderParty != null && !GameRules.IsPlayer(a.LeaderParty.LeaderHero) && Strength(a.LeaderParty) >= need);
                if (!strongEnough)
                {
                    var lords = FreeLords(k, ts, 40);
                    var ks = RealmCore.Kingdom(k.StringId); string mid = ""; if (ks != null && ks.Offices != null) ks.Offices.TryGetValue("marshal", out mid);
                    var leadP = lords.FirstOrDefault(p => p.LeaderHero.StringId == mid && !GameRules.IsPlayer(p.LeaderHero)) ?? lords.OrderByDescending(p => p.Party.EstimatedStrength).FirstOrDefault();
                    if (leadP != null)
                    {
                        var others = lords.Where(p => p != leadP).OrderBy(p => p.GetPosition2D.Distance(leadP.GetPosition2D)).ToList();
                        var pick = new List<MobileParty>(); float sum = leadP.Party.EstimatedStrength;
                        foreach (var p in others) { if (pick.Count >= (int)P(r, "armySize", 6) || sum >= need * 1.2f) break; pick.Add(p); sum += p.Party.EstimatedStrength; }
                        if (pick.Count >= 2 && sum >= need * 0.8f)
                        {
                            k.CreateArmy(leadP.LeaderHero, ts, Army.ArmyTypes.Besieger, new MBList<MobileParty>(pick));
                            if (leadP.Army != null) { AddJob(leadP, ts, "siege", k, P(r, "holdDays", 6)); nArmy++; nSiege++; Log.W("RealmWar: " + k.Name + " gathered an army under " + leadP.LeaderHero.Name + " (" + (pick.Count + 1) + " parties) for " + ts.Name); }
                        }
                    }
                }
            }
            // 2) raids first: the villages of the target, while the army gathers / marches
            if (ts != null && Mj.B(r, "aiRaids", true) && ts.SiegeEvent == null && jobs.Count(j => j.Kingdom == k.StringId && j.Kind == "raid") < (int)P(r, "raiders", 2))
            {
                Settlement vil = null;
                try { var bv = ts.BoundVillages; if (bv != null) vil = bv.Select(v => v.Settlement).Where(v => v != null && !v.IsRaided && !v.IsUnderRaid && AtWar(k, v.MapFaction)).OrderBy(x => rnd.Next()).FirstOrDefault(); } catch { }
                if (vil != null)
                {
                    var raider = FreeLords(k, vil, 1).FirstOrDefault(p => p.GetPosition2D.Distance(vil.GetPosition2D) < 70);
                    if (raider != null) { AddJob(raider, vil, "raid", k, 3); nRaid++; }
                }
            }
            // 3) an army besieges: a second force patrols around the siege and meets the relief armies
            foreach (var a in k.Armies.ToList())
            {
                var lp = a.LeaderParty; var bs = lp == null ? null : lp.BesiegedSettlement;
                if (bs == null || !Mj.B(r, "aiCover", true) || jobs.Any(j => j.Settlement == bs.StringId && j.Kind == "cover")) continue;
                if (!Threat(k, bs, 60f) && !(bs.MapFaction != null && MobileParty.All.Any(p => p != null && p.IsActive && p.IsLordParty && p.MapFaction == bs.MapFaction && p.GetPosition2D.Distance(bs.GetPosition2D) < 40f))) continue;
                foreach (var p in FreeLords(k, bs, (int)P(r, "coverLords", 3)).Where(p => p.GetPosition2D.Distance(bs.GetPosition2D) < 90)) { AddJob(p, bs, "cover", k, P(r, "holdDays", 6)); nDefend++; }
            }
            // 4) an enemy army near one of our fiefs before any siege: lords guard it
            foreach (var f in k.Settlements.Where(x => x != null && x.IsFortification && x.SiegeEvent == null).ToList())
            {
                if (jobs.Any(j => j.Settlement == f.StringId && (j.Kind == "guard" || j.Kind == "defend")) || !Threat(k, f, 35f)) continue;
                foreach (var p in FreeLords(k, f, (int)P(r, "guardLords", 2)).Where(p => p.GetPosition2D.Distance(f.GetPosition2D) < 60)) { AddJob(p, f, "guard", k, 3); nDefend++; }
            }
        }
        static readonly Random rnd = new Random();
        static void Drop(Job j)
        {
            jobs.Remove(j);
            var p = MobileParty.All.FirstOrDefault(x => x != null && x.StringId == j.Party);
            if (p != null) AiHold.Release(p);
        }
        static void Follow()
        {
            foreach (var j in jobs.ToList())
            {
                var p = MobileParty.All.FirstOrDefault(x => x != null && x.StringId == j.Party);
                var s = Find(j.Settlement); var k = Kingdom.All.FirstOrDefault(x => x.StringId == j.Kingdom);
                bool done = p == null || !p.IsActive || s == null || k == null || DateTime.UtcNow > j.Until || p.MapFaction != k
                    || (j.Kind == "siege" && (!AtWar(k, s.MapFaction) || (p.Army != null && p.Army.LeaderParty != p) || ProtectedNow(s)))
                    || (j.Kind == "defend" && (s.MapFaction != k || s.SiegeEvent == null))
                    || (j.Kind == "raid" && (s.IsRaided || !AtWar(k, s.MapFaction)))
                    || ((j.Kind == "patrol" || j.Kind == "rally" || j.Kind == "hunt") && s.MapFaction != k)
                    || (j.Kind == "cover" && (s.SiegeEvent == null || !AtWar(k, s.MapFaction)))
                    || (j.Kind == "guard" && (s.MapFaction != k || !Threat(k, s, 45f)));
                if (done) { Drop(j); continue; }
                if (p.MapEvent != null || p.SiegeEvent != null || p.BesiegedSettlement == s) continue;   // fighting / already there
                if (j.Kind == "hunt") { if (p.TargetParty == null || !p.TargetParty.IsActive) Issue(p, s, j.Kind); continue; }
                if (j.Kind == "patrol" || j.Kind == "rally" || j.Kind == "cover" || j.Kind == "guard") { if (p.TargetSettlement != s && p.CurrentSettlement != s) Issue(p, s, j.Kind); continue; }
                if (p.TargetSettlement != s) Issue(p, s, j.Kind);
            }
        }

        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            AiHold.Tick();
            if (!subscribed) { subscribed = true; RealmCore.On("day", e => { try { Daily(); } catch (Exception ex) { Log.W("RealmWar daily: " + (ex.InnerException ?? ex).Message); } }); }
            var now = DateTime.UtcNow;
            if (now >= nextCheck)
            {
                nextCheck = now.AddSeconds(10);
                if (R() == null) { if (jobs.Count > 0) foreach (var j in jobs.ToList()) Drop(j); targets.Clear(); }
                else try { Follow(); } catch (Exception ex) { Log.W("RealmWar follow: " + (ex.InnerException ?? ex).Message); }
            }
            if (now >= nextReport)
            {
                nextReport = now.AddMinutes(30);
                if (R() != null) Log.W("RealmWar: targets " + targets.Count + ", orders " + jobs.Count + " | last 30 min: sieges " + nSiege + ", defends " + nDefend + ", raids " + nRaid + ", armies " + nArmy);
                nSiege = nDefend = nRaid = nArmy = 0;
            }
        }

        // ------------------------------------------------------------ view (kingdom page "الحرب")
        public static void ViewExtra(Kingdom k, Dictionary<string, object> v)
        {
            Target t; targets.TryGetValue(k.StringId, out t);
            var ts = t == null ? null : Find(t.Settlement);
            v["warTarget"] = ts == null ? "" : ts.StringId; v["warTargetName"] = ts == null ? "" : ts.Name.ToString(); v["warBy"] = t == null ? "" : t.By;
            v["enemies"] = Kingdom.All.Where(o => AtWar(k, o)).Select(o => (object)o.Name.ToString()).ToList();
            v["foes"] = Settlement.All.Where(s => s != null && s.IsFortification && AtWar(k, s.MapFaction))
                .Select(s => new { s, d = DistToUs(k, s) }).Where(x => x.d < 150).OrderBy(x => x.d).Take(16)
                .Select(x => (object)new Dictionary<string, object> { { "id", x.s.StringId }, { "name", x.s.Name.ToString() }, { "owner", x.s.MapFaction.Name.ToString() },
                    { "defence", (int)Defence(x.s) }, { "siege", x.s.SiegeEvent != null }, { "castle", x.s.IsCastle } }).ToList();
            v["foeVillages"] = Settlement.All.Where(s => s != null && s.IsVillage && !s.IsRaided && !s.IsUnderRaid && AtWar(k, s.MapFaction))
                .Select(s => new { s, d = DistToUs(k, s) }).Where(x => x.d < 80).OrderBy(x => x.d).Take(10)
                .Select(x => (object)new Dictionary<string, object> { { "id", x.s.StringId }, { "name", x.s.Name.ToString() }, { "owner", x.s.MapFaction.Name.ToString() } }).ToList();
            v["armies"] = k.Armies.Where(a => a.LeaderParty != null && a.LeaderParty.LeaderHero != null).Select(a => (object)new Dictionary<string, object> {
                { "leader", a.LeaderParty.LeaderHero.Name.ToString() }, { "leaderId", a.LeaderParty.LeaderHero.StringId }, { "player", GameRules.IsPlayer(a.LeaderParty.LeaderHero) }, { "parties", a.Parties.Count }, { "men", a.Parties.Sum(x => x.MemberRoster.TotalManCount) },
                { "strength", (int)Strength(a.LeaderParty) }, { "to", a.LeaderParty.TargetSettlement == null ? "" : a.LeaderParty.TargetSettlement.Name.ToString() } }).ToList();
            v["freeLords"] = MobileParty.All.Count(p => FreeLord(p, k));
            v["ours"] = k.Settlements.Where(s => s != null && s.IsFortification).Select(s => new { s, d = EnemyDist(k, s) }).OrderBy(x => x.s.SiegeEvent != null ? -1 : x.d).Take(16)
                .Select(x => (object)new Dictionary<string, object> { { "id", x.s.StringId }, { "name", x.s.Name.ToString() }, { "siege", x.s.SiegeEvent != null }, { "castle", x.s.IsCastle },
                    { "border", x.d < 60 }, { "garrison", x.s.Town == null || x.s.Town.GarrisonParty == null ? 0 : x.s.Town.GarrisonParty.MemberRoster.TotalManCount },
                    { "orders", jobs.Count(j => j.Settlement == x.s.StringId) } }).ToList();
            v["warOrders"] = jobs.Count(j => j.Kingdom == k.StringId);
        }
    }
}

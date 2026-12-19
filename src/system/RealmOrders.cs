// =====================================================================================================================
//  system/RealmOrders.cs  v3 (14/12/2026 05:30) — Ahmed 05:05: the lord may REFUSE the order; then (or when he lets it run
//  out) the penalty is OWED: he pays it (fine / relation / influence) from the menu, or refuses to pay — then the king
//  decides the bigger penalty: out of the kingdom, or out of the kingdom AND war on his clan. The giver can set that
//  bigger penalty in advance ("big": expel / war). Nobody answers in time: the penalty is paid by force (silence =
//  pays); the king does not decide on a refusal in time: the penalty is taken x2. AI lords answer by themselves (they
//  refuse an order when their relation with the king is low, and pay when they can afford it or fear the big penalty).
//  States: on (the order runs) → due (penalty owed, payDays) → defied (refused to pay, decideDays) → closed.
//  v2: the giver sets the penalty; orders to AI lords too.
//  v1 (14/12/2026) — orders from the king / marshal to a PLAYER of the kingdom, with a penalty
//  when he does not carry it out in time. Server only. Rule "realmOrders" (Studio: الممالك والعشاير), OFF until tested.
//
//  Ahmed 14/12: "a player who gets an order from the king or from an office and does not do it must be punished:
//  a fine, the relation with the king goes down, influence is taken".
//  Order: realm.orderPlayer {hero, kind, s, days}   (king / marshal)
//    kind  rally  = come to our town / castle s            done when his party is at s (inside or within reach)
//          defend = defend our town / castle s             done when he is at s, or in the battle / siege there
//          siege  = besiege the enemy town / castle s       done when his party (or his army) besieges s, or s is ours
//          patrol = patrol around our town / castle s      done after he stayed near s for patrolHours game hours
//    days  game days to do it (minDays..maxDays)
//  The player gets the order as a notice in his language, a reminder at half time, and the result. On time out:
//  fineGold (never more than he has), relation with the king −relation, influence −influence (Studio). Orders survive
//  a restart (Admin\state\realm-player-orders.json). An order ends without penalty if the target stops making sense
//  (s lost / taken / peace) or the player leaves the kingdom (then the leaving is its own matter).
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
using Res = Aurelion.Core.RealmCommands.Res;
using Ctx = Aurelion.Core.RealmCommands.Ctx;

namespace Aurelion.Core
{
    public static class RealmOrders
    {
        public const string Version = "3";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static Dictionary<string, object> R() { return GameRules.Active("realmOrders"); }
        static double P(Dictionary<string, object> r, string k, double d) { return Mj.N(r, k, d); }
        static double MinutesPerDay() { var w = GameRules.Active("realmWar"); return w == null ? 2.5 : Mj.N(w, "minutesPerDay", 2.5); }

        class Ord { public string Id, Kingdom, Hero, By, ByName, Kind, S; public DateTime Given, Until; public double NearMinutes; public bool Reminded; public string Campaign;
            public int Fine, Rel, Inf; public bool Ai, Accepted;
            public string State = "on", Big = ""; public DateTime StateUntil; }
        static readonly List<Ord> orders = new List<Ord>();
        static bool loaded, dirty; static DateTime nextCheck = DateTime.MinValue, nextSaveAttempt = DateTime.MinValue, nextLoadAttempt = DateTime.MinValue; static long seq;
        static string FilePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "realm-player-orders.json"); } }
        static readonly string[] Kinds = { "rally", "defend", "siege", "patrol" };

        static Hero FindHero(string id) { return string.IsNullOrEmpty(id) ? null : Hero.AllAliveHeroes.FirstOrDefault(h => h.StringId == id); }
        static void Tell(Hero h, string key, params object[] a) { try { if (h != null && GameRules.IsPlayer(h)) RealmCommands.Notice(AdminHost.ControllerOfHero(h), key, a); } catch { } }
        static Kingdom KingdomOf(Ord o) { return Kingdom.All.FirstOrDefault(x => x.StringId == o.Kingdom); }
        // the giver, and the king when the giver is someone else (both hear about refusals)
        static void TellBoss(Ord o, string key, params object[] a)
        {
            var by = FindHero(o.By); Tell(by, key, a);
            var k = KingdomOf(o); if (k != null && k.Leader != null && k.Leader != by) Tell(k.Leader, key, a);
        }
        static string BigKey(string big) { return big == "war" ? "ord.big.war" : big == "expel" ? "ord.big.expel" : "ord.big.ask"; }

        // ------------------------------------------------------------ the order
        public static Res OrderPlayer(Ctx c)
        {
            if (!loaded) return Res.N("cmd.error"); // do not change orders before their state is safely loaded
            var r = R(); if (r == null) return Res.N("cmd.off");
            var h = FindHero(c.S("hero"));
            if (h == null || h.Clan == null || h.Clan.Kingdom != c.Kingdom || h == c.Kingdom.Leader) return Res.N("ord.notPlayer");
            bool ai = !GameRules.IsPlayer(h);
            if (ai && (h.PartyBelongedTo == null || h.PartyBelongedTo.LeaderHero != h)) return Res.N("ord.noParty", h.Name.ToString());
            if (h == c.Hero) return Res.N("ord.self");
            var kind = c.S("kind"); if (!Kinds.Contains(kind)) return Res.N("cmd.badarg", kind);
            var s = string.IsNullOrEmpty(c.S("s")) ? null : Settlement.Find(c.S("s"));
            if (s == null || !s.IsFortification) return Res.N("cmd.badarg", c.S("s"));
            bool ours = s.MapFaction == c.Kingdom;
            if (kind == "siege" ? (ours || !FactionManager.IsAtWarAgainstFaction(c.Kingdom, s.MapFaction)) : !ours) return Res.N("ord.badPlace", s.Name.ToString());
            if (orders.Count(o => o.Hero == h.StringId) >= (int)P(r, "maxPerPlayer", 2)) return Res.N("ord.busy", h.Name.ToString());
            double days = Math.Max(P(r, "minDays", 2), Math.Min(P(r, "maxDays", 10), c.N("days", P(r, "defaultDays", 4))));
            // v2: the giver decides the penalty, within the Studio's caps; v3: only the king sets the bigger penalty
            // (what happens if the lord refuses to pay): "" = the king decides then, "expel", "war"
            bool king = c.Roles != null && c.Roles.Contains("king") || c.Owner;
            int fine = (int)Math.Max(0, Math.Min(P(r, "maxFine", 50000), c.N("fine", P(r, "fineGold", 5000))));
            int rel = (int)Math.Max(0, Math.Min(P(r, "maxRelation", 50), c.N("rel", P(r, "relation", 10))));
            int inf = (int)Math.Max(0, Math.Min(P(r, "maxInfluence", 200), c.N("inf", P(r, "influence", 20))));
            string big = c.S("big"); if (c.S("expel") == "1") big = "expel";
            if (big != "expel" && big != "war") big = "";
            if (!king || (big == "expel" && !Mj.B(r, "allowExpel", true)) || (big == "war" && !Mj.B(r, "allowWar", true))) big = "";
            var o2 = new Ord { Id = (++seq).ToString(IC) + "-" + DateTime.UtcNow.Ticks.ToString(IC), Kingdom = c.Kingdom.StringId, Hero = h.StringId, By = c.Hero == null ? "" : c.Hero.StringId,
                ByName = c.Hero == null ? "" : c.Hero.Name.ToString(), Kind = kind, S = s.StringId, Given = DateTime.UtcNow, Until = DateTime.UtcNow.AddMinutes(days * MinutesPerDay()), Campaign = CampaignId(),
                Fine = fine, Rel = rel, Inf = inf, Big = big, Ai = ai };
            // v3: an AI lord who does not like his king refuses at once (the penalty is owed right away)
            if (ai)
            {
                int relK = 0; try { relK = c.Kingdom.Leader == null ? 0 : h.GetRelation(c.Kingdom.Leader); } catch { }
                if (relK < (int)P(r, "aiRefuseBelow", -20))
                {
                    orders.Add(o2); ToDue(o2, h, r, true);
                    RealmCore.Publish("orderRefused", c.Kingdom.StringId, h.StringId, kind + ":" + s.StringId, c.Issuer);
                    return Res.Y("ord.aiRefused", h.Name.ToString());
                }
                if (!RealmWar.Command(h.PartyBelongedTo, s, kind, c.Kingdom, days)) return Res.N("ord.noParty", h.Name.ToString());
            }
            orders.Add(o2); dirty = true;
            if (!ai) Tell(h, "ord.got2", o2.ByName, "ord.k." + kind, s.Name.ToString(), ((int)days).ToString(IC), PenaltyOf(o2), BigKey(big));
            RealmCore.Publish("orderPlayer", c.Kingdom.StringId, h.StringId, kind + ":" + s.StringId, c.Issuer);
            return Res.Y("ord.sent", h.Name.ToString(), "ord.k." + kind, s.Name.ToString(), ((int)days).ToString(IC));
        }
        static string PenaltyOf(Ord o)
        {
            return o.Fine.ToString(IC) + " / " + o.Rel.ToString(IC) + " / " + o.Inf.ToString(IC) + (o.Big == "war" ? " / ⚔" : o.Big == "expel" ? " / ⛔" : "");
        }
        static string Penalty(Dictionary<string, object> r)
        {
            return ((int)P(r, "fineGold", 5000)).ToString(IC) + " / " + ((int)P(r, "relation", 10)).ToString(IC) + " / " + ((int)P(r, "influence", 20)).ToString(IC);
        }
        public static Res Cancel(Ctx c)
        {
            if (!loaded) return Res.N("cmd.error"); // do not change orders before their state is safely loaded
            var o = orders.FirstOrDefault(x => x.Id == c.S("id") && x.Kingdom == c.Kingdom.StringId);
            if (o == null) return Res.N("cmd.badarg", c.S("id"));
            orders.Remove(o); dirty = true;
            var h = FindHero(o.Hero); Free(o, h);
            if (h != null) Tell(h, o.State == "on" ? "ord.cancelled" : "ord.forgiven", NameOf(o.S));
            return Res.Y(o.State == "on" ? "ord.cancelOk" : "ord.forgiveOk");
        }
        static string NameOf(string sid) { var s = Settlement.Find(sid); return s == null ? sid : s.Name.ToString(); }
        static string CampaignId() { try { return Campaign.Current.UniqueGameId; } catch { return ""; } }

        // ------------------------------------------------------------ v3: the lord's answers (realm.orderAnswer {id, a})
        //   a = accept (he will do it; the giver hears it) | refuse (he will not: the penalty is owed now)
        //       pay (he pays the owed penalty) | defy (he refuses to pay: the king decides the bigger penalty)
        public static Res Answer(Ctx c)
        {
            if (!loaded) return Res.N("cmd.error"); // do not change orders before their state is safely loaded
            var r = R(); if (r == null) return Res.N("cmd.off");
            var o = orders.FirstOrDefault(x => x.Id == c.S("id") && c.Hero != null && x.Hero == c.Hero.StringId);
            if (o == null) return Res.N("cmd.badarg", c.S("id"));
            var a = c.S("a"); var h = c.Hero; var k = KingdomOf(o);
            if (o.State == "on" && a == "accept")
            {
                if (o.Accepted) return Res.N("ord.already");
                o.Accepted = true; dirty = true;
                TellBoss(o, "ord.acceptedBy", h.Name.ToString(), "ord.k." + o.Kind, NameOf(o.S));
                return Res.Y("ord.acceptOk");
            }
            if (o.State == "on" && a == "refuse")
            {
                Free(o, h); ToDue(o, h, r, true);
                RealmCore.Publish("orderRefused", o.Kingdom, o.Hero, o.Kind + ":" + o.S, "");
                return Res.Y("ord.refuseOk", PenaltyOf(o));
            }
            if (o.State == "due" && a == "pay")
            {
                orders.Remove(o); dirty = true;
                ApplyPenalty(o, h, k, 1, "ord.paid");
                TellBoss(o, "ord.paidBy", h.Name.ToString());
                return Res.Y("ord.payOk");
            }
            if (o.State == "due" && a == "defy") { ToDefied(o, h, r); return Res.Y("ord.defyOk", BigKey(o.Big)); }
            return Res.N("ord.wrongStep");
        }

        // ------------------------------------------------------------ v3: the king's decision on a lord who refuses to pay
        //   realm.orderPunish {id, a}: expel | war (king only) · double (the penalty x2, king / marshal) · cancelPlayerOrder = forgive
        public static Res Decide(Ctx c)
        {
            if (!loaded) return Res.N("cmd.error"); // do not change orders before their state is safely loaded
            var r = R(); if (r == null) return Res.N("cmd.off");
            var o = orders.FirstOrDefault(x => x.Id == c.S("id") && x.Kingdom == c.Kingdom.StringId);
            if (o == null || o.State != "defied") return Res.N("ord.wrongStep");
            var a = c.S("a"); bool king = c.Roles.Contains("king") || c.Owner;
            if ((a == "expel" || a == "war") && !king) return Res.N("cmd.norole", "role.king");
            if (a == "expel" && !Mj.B(r, "allowExpel", true)) return Res.N("cmd.off");
            if (a == "war" && !Mj.B(r, "allowWar", true)) return Res.N("cmd.off");
            if (a != "expel" && a != "war" && a != "double") return Res.N("cmd.badarg", a);
            var h = FindHero(o.Hero); var k = KingdomOf(o);
            if (h == null || k == null) return Res.N("ord.wrongStep");
            orders.Remove(o); dirty = true;
            if (a == "double") ApplyPenalty(o, h, k, 2, "ord.forced"); else Escalate(o, h, k, a);
            return Res.Y("ord.decided", h.Name.ToString(), a == "war" ? "ord.big.war" : a == "expel" ? "ord.big.expel" : "ord.big.double");
        }

        // ------------------------------------------------------------ states
        static void ToDue(Ord o, Hero h, Dictionary<string, object> r, bool refused)
        {
            o.State = "due"; dirty = true;
            double payDays = Math.Max(0.5, P(r, "payDays", 2));
            o.StateUntil = DateTime.UtcNow.AddMinutes(payDays * MinutesPerDay());
            var who = h == null ? o.Hero : h.Name.ToString();
            Log.W("RealmOrders: " + who + (o.Ai ? " (AI)" : "") + (refused ? " refused" : " did not carry out") + " the order " + o.Kind + " " + NameOf(o.S) + "; penalty owed " + PenaltyOf(o));
            TellBoss(o, refused ? "ord.refusedBy" : "ord.failedBy2", who, "ord.k." + o.Kind, NameOf(o.S));
            if (!o.Ai) Tell(h, refused ? "ord.dueRefused" : "ord.due", "ord.k." + o.Kind, NameOf(o.S), PenaltyOf(o), ((int)Math.Ceiling(payDays)).ToString(IC), BigKey(o.Big));
            else AiAnswer(o, h, r);
        }
        static void ToDefied(Ord o, Hero h, Dictionary<string, object> r)
        {
            var k = KingdomOf(o);
            var who = h == null ? o.Hero : h.Name.ToString();
            RealmCore.Publish("orderDefied", o.Kingdom, o.Hero, o.Kind + ":" + o.S, o.Big);
            Log.W("RealmOrders: " + who + (o.Ai ? " (AI)" : "") + " refuses to pay the penalty (" + PenaltyOf(o) + ")");
            // the bigger penalty was set with the order, or the king is not a player: carried out at once
            bool kingPlayer = k != null && k.Leader != null && GameRules.IsPlayer(k.Leader);
            if (o.Big.Length > 0 && h != null && k != null) { orders.Remove(o); dirty = true; Escalate(o, h, k, o.Big); return; }
            if (!kingPlayer && h != null && k != null)
            {
                orders.Remove(o); dirty = true;
                int relK = 0; try { relK = k.Leader == null ? 0 : h.GetRelation(k.Leader); } catch { }
                if (relK < (int)P(r, "aiKingExpelBelow", -30) && Mj.B(r, "allowExpel", true)) Escalate(o, h, k, "expel"); else ApplyPenalty(o, h, k, 2, "ord.forced");
                return;
            }
            o.State = "defied"; dirty = true;
            o.StateUntil = DateTime.UtcNow.AddMinutes(Math.Max(0.5, P(r, "decideDays", 3)) * MinutesPerDay());
            if (!o.Ai) Tell(h, "ord.defied", ((int)Math.Ceiling(P(r, "decideDays", 3))).ToString(IC));
            TellBoss(o, "ord.defiedBy", who, "ord.k." + o.Kind, NameOf(o.S), ((int)Math.Ceiling(P(r, "decideDays", 3))).ToString(IC));
        }
        // an AI lord with a penalty owed: pays when he can afford it or fears the bigger penalty, else refuses
        static void AiAnswer(Ord o, Hero h, Dictionary<string, object> r)
        {
            if (h == null) return;
            bool afford = h.Gold >= o.Fine && (h.Clan == null || h.Clan.Influence >= o.Inf * 0.5f);
            bool fear = o.Big.Length > 0;
            if (afford || fear) { orders.Remove(o); dirty = true; ApplyPenalty(o, h, KingdomOf(o), 1, "ord.paid"); TellBoss(o, "ord.paidBy", h.Name.ToString()); }
            else ToDefied(o, h, r);
        }

        // ------------------------------------------------------------ checking (every 10 s)
        static bool Near(MobileParty p, Settlement s, float d)
        {
            if (p == null || s == null) return false;
            if (p.CurrentSettlement == s) return true;
            try { return p.GetPosition2D.Distance(s.GetPosition2D) <= d; } catch { return false; }
        }
        static bool Done(Ord o, Hero h, Settlement s, Kingdom k, Dictionary<string, object> r)
        {
            var p = h.PartyBelongedTo;
            var lead = p != null && p.Army != null ? p.Army.LeaderParty : p;
            switch (o.Kind)
            {
                case "rally": return Near(p, s, (float)P(r, "reach", 6));
                case "defend":
                    if (Near(p, s, (float)P(r, "reach", 6))) return true;
                    return p != null && p.MapEvent != null && p.MapEvent.MapEventSettlement == s;
                case "siege":
                    if (s.MapFaction == k) return true;
                    return (p != null && p.BesiegedSettlement == s) || (lead != null && lead.BesiegedSettlement == s)
                        || (p != null && p.MapEvent != null && p.MapEvent.MapEventSettlement == s);
                case "patrol":
                    if (Near(p, s, (float)P(r, "patrolReach", 25))) o.NearMinutes += 10.0 / 60.0;
                    return o.NearMinutes >= P(r, "patrolHours", 12) / 24.0 * MinutesPerDay();
            }
            return false;
        }
        static bool Pointless(Ord o, Hero h, Settlement s, Kingdom k)
        {
            if (h == null || !h.IsAlive || k == null || k.IsEliminated || h.Clan == null || h.Clan.Kingdom != k || s == null) return true;
            if (o.Kind == "siege") return !FactionManager.IsAtWarAgainstFaction(k, s.MapFaction) && s.MapFaction != k;
            return s.MapFaction != k;
        }

        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            if (!loaded)
            {
                if (DateTime.UtcNow < nextLoadAttempt) return;
                nextLoadAttempt = DateTime.UtcNow.AddSeconds(30);
                if (!Load()) return;
                loaded = true;
            }
            var now = DateTime.UtcNow;
            if (now < nextCheck) return;
            nextCheck = now.AddSeconds(10);
            var r = R();
            if (r != null)
                foreach (var o in orders.ToList())
                {
                    try
                    {
                        if (!orders.Contains(o)) continue;
                        var h = FindHero(o.Hero); var s = Settlement.Find(o.S); var k = KingdomOf(o);
                        if (o.State != "on") { TickOwed(o, h, k, r, now); continue; }
                        if (Pointless(o, h, s, k)) { orders.Remove(o); dirty = true; Free(o, h); if (h != null) Tell(h, "ord.void", NameOf(o.S)); continue; }
                        if (Done(o, h, s, k, r))
                        {
                            orders.Remove(o); dirty = true; Free(o, h);
                            Tell(h, "ord.done", "ord.k." + o.Kind, s.Name.ToString());
                            var by = FindHero(o.By); Tell(by, "ord.doneBy", h.Name.ToString(), "ord.k." + o.Kind, s.Name.ToString());
                            int rel = (int)P(r, "rewardRelation", 2); if (rel != 0 && k.Leader != null && k.Leader != h) ChangeRelationAction.ApplyRelationChangeBetweenHeroes(k.Leader, h, rel, false);
                            RealmCore.Publish("orderDone", o.Kingdom, o.Hero, o.Kind + ":" + o.S, "");
                            continue;
                        }
                        if (!o.Reminded && now > o.Given.AddTicks((o.Until - o.Given).Ticks / 2)) { o.Reminded = true; dirty = true; Tell(h, "ord.remind", "ord.k." + o.Kind, s.Name.ToString(), ((int)Math.Max(1, (o.Until - now).TotalMinutes / MinutesPerDay())).ToString(IC)); }
                        if (now > o.Until) { Free(o, h); ToDue(o, h, r, false); }
                    }
                    catch (Exception e) { Log.W("RealmOrders: " + (e.InnerException ?? e).Message); }
                }
            if (dirty && DateTime.UtcNow >= nextSaveAttempt)
            {
                nextSaveAttempt = DateTime.UtcNow.AddSeconds(30);
                if (Save()) { dirty = false; nextSaveAttempt = DateTime.MinValue; }
            }
        }
        // a penalty owed / a refusal waiting for the king
        static void TickOwed(Ord o, Hero h, Kingdom k, Dictionary<string, object> r, DateTime now)
        {
            if (h == null || !h.IsAlive || k == null || k.IsEliminated) { orders.Remove(o); dirty = true; return; }
            if (h.Clan == null || h.Clan.Kingdom != k)
            {   // he left the kingdom with a penalty owed: it is taken anyway (no running away from it)
                orders.Remove(o); dirty = true;
                if (Mj.B(r, "chargeOnLeave", true)) ApplyPenalty(o, h, k, 1, "ord.forced");
                return;
            }
            if (now <= o.StateUntil) return;
            orders.Remove(o); dirty = true;
            // silence: the penalty is paid by force; no decision of the king on a refusal: x2
            ApplyPenalty(o, h, k, o.State == "defied" ? 2 : 1, "ord.forced");
        }

        static void Free(Ord o, Hero h) { if (o.Ai && h != null && h.PartyBelongedTo != null) try { RealmWar.Release(h.PartyBelongedTo); } catch { } }

        // the penalty (x mult, capped by the Studio's caps x mult): gold (never more than he has), relation with the king, influence
        static void ApplyPenalty(Ord o, Hero h, Kingdom k, int mult, string key)
        {
            if (h == null) return;
            var r = R() ?? new Dictionary<string, object>();
            int fine = Math.Min(h.Gold, o.Fine * mult), rel = o.Rel * mult, inf = o.Inf * mult;
            try
            {
                if (fine > 0)
                {
                    GiveGoldAction.ApplyBetweenCharacters(h, null, fine, true);
                    var ks = k == null ? null : RealmCore.Kingdom(k.StringId);
                    if (ks != null && Mj.B(r, "fineToTreasury", true)) { ks.Treasury += fine; RealmCore.MarkDirty(); }
                }
                if (rel > 0 && k != null && k.Leader != null && k.Leader != h) ChangeRelationAction.ApplyRelationChangeBetweenHeroes(k.Leader, h, -rel, false);
                if (inf > 0 && h.Clan != null) ChangeClanInfluenceAction.Apply(h.Clan, -Math.Min(inf, Math.Max(0f, h.Clan.Influence)));
            }
            catch (Exception e) { Log.W("RealmOrders penalty: " + e.Message); }
            Tell(h, key, "ord.k." + o.Kind, NameOf(o.S), fine.ToString(IC), rel.ToString(IC), inf.ToString(IC));
            TellBoss(o, "ord.penaltyBy", h.Name.ToString(), fine.ToString(IC), rel.ToString(IC), inf.ToString(IC));
            Log.W("RealmOrders: " + h.Name + (o.Ai ? " (AI)" : "") + " penalty for " + o.Kind + " " + NameOf(o.S) + (mult > 1 ? " (x" + mult + ")" : "") + ": fine " + fine + ", relation -" + rel + ", influence -" + inf);
            RealmCore.Publish("orderPenalty", o.Kingdom, o.Hero, o.Kind + ":" + o.S, fine.ToString(IC));
        }
        // the bigger penalty: out of the kingdom; "war" = out of the kingdom and the kingdom at war with his clan
        static void Escalate(Ord o, Hero h, Kingdom k, string how)
        {
            if (h == null || h.Clan == null || k == null) return;
            if (h.Clan == k.RulingClan) { ApplyPenalty(o, h, k, 2, "ord.forced"); return; }
            bool outOk = false, warOk = false;
            try { if (h.Clan.Kingdom == k) ChangeKingdomAction.ApplyByLeaveKingdom(h.Clan, true); outOk = h.Clan.Kingdom != k; } catch (Exception e) { Log.W("RealmOrders expel: " + e.Message); }
            if (outOk && how == "war")
                try { if (!FactionManager.IsAtWarAgainstFaction(k, h.Clan)) DeclareWarAction.ApplyByDefault(k, h.Clan); warOk = FactionManager.IsAtWarAgainstFaction(k, h.Clan); } catch (Exception e) { Log.W("RealmOrders war: " + e.Message); }
            Tell(h, warOk ? "ord.warOn" : outOk ? "ord.expelled2" : "ord.forced", k.Name.ToString());
            TellBoss(o, "ord.escalatedBy", h.Name.ToString(), warOk ? "ord.big.war" : outOk ? "ord.big.expel" : "ord.big.ask");
            try { if (outOk) RealmCommands.NotifyKingdom(k, "ord.kingdomNews", h.Clan.Name.ToString(), warOk ? "ord.big.war" : "ord.big.expel"); } catch { }
            Log.W("RealmOrders: " + h.Name + (o.Ai ? " (AI)" : "") + " refused the penalty: " + (warOk ? "OUT of " + k.Name + " and at WAR with it" : outOk ? "OUT of " + k.Name : "could not be expelled"));
            RealmCore.Publish("orderEscalated", o.Kingdom, o.Hero, o.Kind + ":" + o.S, warOk ? "war" : outOk ? "expel" : "");
        }

        // ------------------------------------------------------------ save / load
        static bool Save()
        {
            try
            {
                var l = orders.Select(o => (object)new Dictionary<string, object> { { "id", o.Id }, { "k", o.Kingdom }, { "h", o.Hero }, { "by", o.By }, { "byName", o.ByName }, { "kind", o.Kind }, { "s", o.S },
                    { "given", o.Given.ToString("o", IC) }, { "until", o.Until.ToString("o", IC) }, { "near", o.NearMinutes }, { "rem", o.Reminded }, { "camp", o.Campaign },
                    { "fine", o.Fine }, { "rel", o.Rel }, { "inf", o.Inf }, { "big", o.Big }, { "ai", o.Ai }, { "acc", o.Accepted },
                    { "state", o.State }, { "stateUntil", o.StateUntil.ToString("o", IC) } }).ToList();
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, Jw.Write(l), new System.Text.UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
                return true;
            }
            catch (Exception e) { Log.W("RealmOrders save: " + e.Message); return false; }
        }
        static bool Load()
        {
            try
            {
                var camp = CampaignId();
                if (string.IsNullOrEmpty(camp)) throw new InvalidDataException("campaign ID unavailable");
                if (!File.Exists(FilePath)) return true;
                var l = Mj.ParseSingle(File.ReadAllText(FilePath)) as List<object>;
                if (l == null) throw new InvalidDataException("invalid order list; preserving file");
                var now = DateTime.UtcNow;
                var restored = new List<Ord>();
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var entry in l)
                {
                    var x = entry as Dictionary<string, object>;
                    if (x == null || Mj.S(x, "camp", "") != camp)
                        throw new InvalidDataException("invalid order or different campaign; preserving file");
                    var id = Mj.S(x, "id", "");
                    if (string.IsNullOrEmpty(id) || !ids.Add(id) || string.IsNullOrEmpty(Mj.S(x, "h", "")) || string.IsNullOrEmpty(Mj.S(x, "k", "")))
                        throw new InvalidDataException("missing or duplicate order identity; preserving file");
                    DateTime g, u, su;
                    if (!DateTime.TryParse(Mj.S(x, "given", ""), IC, DateTimeStyles.RoundtripKind, out g) ||
                        !DateTime.TryParse(Mj.S(x, "until", ""), IC, DateTimeStyles.RoundtripKind, out u))
                        throw new InvalidDataException("invalid order dates; preserving file");
                    var state = Mj.S(x, "state", "on");
                    if (!Kinds.Contains(Mj.S(x, "kind", "")) || string.IsNullOrEmpty(Mj.S(x, "s", "")) ||
                        (state != "on" && state != "due" && state != "defied"))
                        throw new InvalidDataException("invalid order details; preserving file");
                    var hasStateUntil = DateTime.TryParse(Mj.S(x, "stateUntil", ""), IC, DateTimeStyles.RoundtripKind, out su);
                    if (state != "on" && !hasStateUntil) throw new InvalidDataException("invalid penalty deadline; preserving file");
                    string big = Mj.S(x, "big", Mj.B(x, "expel", false) ? "expel" : "");
                    // the server was down for a while: the time left is kept (the order does not run out during the restart)
                    restored.Add(new Ord { Id = id, Kingdom = Mj.S(x, "k", ""), Hero = Mj.S(x, "h", ""), By = Mj.S(x, "by", ""), ByName = Mj.S(x, "byName", ""), Kind = Mj.S(x, "kind", ""),
                        S = Mj.S(x, "s", ""), Given = g, Until = u < now.AddMinutes(10) ? now.AddMinutes(10) : u, NearMinutes = Mj.N(x, "near", 0), Reminded = Mj.B(x, "rem", false), Campaign = camp,
                        Fine = (int)Mj.N(x, "fine", 5000), Rel = (int)Mj.N(x, "rel", 10), Inf = (int)Mj.N(x, "inf", 20), Big = big, Ai = Mj.B(x, "ai", false), Accepted = Mj.B(x, "acc", false),
                        State = Mj.S(x, "state", "on"), StateUntil = su < now.AddMinutes(5) ? now.AddMinutes(5) : su });
                }
                orders.Clear(); orders.AddRange(restored);
                if (orders.Count > 0) Log.W("RealmOrders: " + orders.Count + " order(s) loaded");
                return true;
            }
            catch (Exception e) { Log.W("RealmOrders load: " + e.Message + "; order operations paused"); return false; }
        }

        // ------------------------------------------------------------ views
        static int DaysLeft(Ord o, DateTime now, double mpd) { return Math.Max(0, (int)Math.Ceiling(((o.State == "on" ? o.Until : o.StateUntil) - now).TotalMinutes / mpd)); }
        public static void ViewExtra(Kingdom k, Hero viewer, Dictionary<string, object> v)
        {
            var now = DateTime.UtcNow; double mpd = MinutesPerDay();
            v["players"] = k.Heroes.Where(h => h != null && h.IsAlive && h != k.Leader && h.Clan != null && h.Clan.Kingdom == k
                    && ((GameRules.IsPlayer(h) && h.Clan.Leader == h) || (!GameRules.IsPlayer(h) && h.PartyBelongedTo != null && h.PartyBelongedTo.LeaderHero == h)))
                .OrderBy(h => GameRules.IsPlayer(h) ? 0 : 1).ThenByDescending(h => h.PartyBelongedTo == null ? 0 : h.PartyBelongedTo.MemberRoster.TotalManCount)
                .Take(60).Select(h => (object)new Dictionary<string, object> { { "id", h.StringId }, { "name", h.Name.ToString() }, { "clan", h.Clan.Name.ToString() }, { "player", GameRules.IsPlayer(h) },
                    { "men", h.PartyBelongedTo == null ? 0 : h.PartyBelongedTo.MemberRoster.TotalManCount }, { "orders", orders.Count(o => o.Hero == h.StringId) } }).ToList();
            v["playerOrders"] = orders.Where(o => o.Kingdom == k.StringId).Select(o => (object)new Dictionary<string, object> { { "id", o.Id }, { "hero", NameOfHero(o.Hero) },
                { "kind", o.Kind }, { "place", NameOf(o.S) }, { "daysLeft", DaysLeft(o, now, mpd) }, { "penalty", PenaltyOf(o) }, { "ai", o.Ai },
                { "state", o.State }, { "accepted", o.Accepted } }).ToList();
            if (viewer != null)
                v["myOrders"] = orders.Where(o => o.Hero == viewer.StringId).Select(o => (object)new Dictionary<string, object> { { "id", o.Id }, { "by", o.ByName },
                    { "kind", o.Kind }, { "place", NameOf(o.S) }, { "daysLeft", DaysLeft(o, now, mpd) }, { "penalty", PenaltyOf(o) },
                    { "state", o.State }, { "accepted", o.Accepted }, { "big", o.Big } }).ToList();
            var r = R() ?? new Dictionary<string, object>();
            v["ordPenalty"] = Penalty(r);
            v["ordFine"] = (int)P(r, "fineGold", 5000); v["ordRel"] = (int)P(r, "relation", 10); v["ordInf"] = (int)P(r, "influence", 20);
            v["ordMaxFine"] = (int)P(r, "maxFine", 50000); v["ordMaxRel"] = (int)P(r, "maxRelation", 50); v["ordMaxInf"] = (int)P(r, "maxInfluence", 200);
            v["ordExpel"] = Mj.B(r, "allowExpel", true); v["ordWar"] = Mj.B(r, "allowWar", true);
        }
        static string NameOfHero(string id) { var h = FindHero(id); return h == null ? id : h.Name.ToString(); }
    }
}

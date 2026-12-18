// =====================================================================================================================
//  system/RealmCommands.cs  v1 (13/12/2026) — kingdoms foundation, steps 2 + 3: the order pipeline, roles, results, and
//  the channel between the server and each player's game. Studio rule "realmCommands" (الممالك).
//
//  ORDER PIPELINE (server). Every order — from a player's menu, from the Studio / an admin, or from an AI ruler — is ONE
//  thing: type + issuer + values. The server checks it in this order: the order exists and is switched on -> the issuer's
//  hero exists -> he holds a role allowed to give it (king, clan leader, an office of the ledger, server owner) -> the
//  values are right -> the game state allows it (cooldown, siege, ...). Then it is carried out on the game thread (only
//  through the ledger or the game's own actions that Coop sends to every player) and a RESULT comes back: done, or
//  refused + why. Results are text keys + values (RealmText.cs), so each player reads them in his own language.
//  Every order and its result is written to Admin\state\realm-orders.jsonl.
//
//  Orders v1 (all of them only touch the ledger; the systems that act on these values come in the next layers):
//    realm.setCapital {s}          king           the capital (the ruler chooses it; until then the capital is temporary)
//    realm.setTax {percent}        king           the realm tax, 0..maxTax
//    realm.setGranary {percent}    king           the state granary's share of village produce, 0..maxGranary
//    realm.appoint {office, hero}  king           marshal / treasurer / steward / spymaster / diplomat / judge
//    realm.dismiss {office}        king
//    realm.sendConvoy {to, food, gold, goods, escort}  king / treasurer / steward   (RealmStore.cs: a real convoy from the capital)
//  AI rulers: a kingdom whose capital is temporary and whose ruler is AI chooses one itself (rich + central), through the
//  same pipeline (issuer "ai:<kingdom>"). A player ruler is reminded (in his language) to choose.
//
//  CHANNEL (steps 3). Players' games POST :4201/realm {cid, op}. op "view": what this player may see — his hero, his roles,
//  his kingdom's ledger page (capital, tax, granary, offices), the orders he may give, his last results, and his notices
//  (key + values). op "order": {type, args, nonce} -> queued, answered on the next view. The server only accepts a cid
//  from the address that player is connected from. Players' games ask for a view every viewSeconds (a few hundred bytes)
//  and show new notices in their own language (RealmText).
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace Aurelion.Core
{
    public static class RealmCommands
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        public static readonly string[] Offices = { "marshal", "treasurer", "steward", "spymaster", "diplomat", "judge" };

        // ============================================================ results
        public sealed class Res
        {
            public bool Ok; public string Key = ""; public object[] Args = new object[0];
            public static Res Y(string k, params object[] a) { return new Res { Ok = true, Key = k, Args = a ?? new object[0] }; }
            public static Res N(string k, params object[] a) { return new Res { Ok = false, Key = k, Args = a ?? new object[0] }; }
            public string Text(bool ar) { return RealmText.Get(Key, ar, Args); }
        }

        public sealed class Ctx
        {
            public string Issuer = "", Cid = "", Type = "";
            public bool Ai, Owner;
            public Hero Hero; public Clan Clan; public Kingdom Kingdom; public RealmCore.KState K;
            public Dictionary<string, object> Args = new Dictionary<string, object>();
            public HashSet<string> Roles = new HashSet<string>(StringComparer.Ordinal);
            public string S(string k) { return Mj.S(Args, k, "").Trim(); }
            public double N(string k, double def) { return Mj.N(Args, k, def); }
        }

        sealed class Def { public string Type; public string[] Roles; public Func<Ctx, Res> Run; }
        static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>(StringComparer.Ordinal);
        static void Add(string type, string[] roles, Func<Ctx, Res> run) { defs[type] = new Def { Type = type, Roles = roles, Run = run }; }

        static RealmCommands()
        {
            Add("realm.setCapital", new[] { "king" }, SetCapital);
            Add("realm.setTax", new[] { "king" }, c => SetLaw(c, "tax", 0, MaxOf("maxTax", 40), "tax.ok"));
            Add("realm.setGranary", new[] { "king" }, c => SetLaw(c, "granary", 0, MaxOf("maxGranary", 50), "granary.ok"));
            Add("realm.appoint", new[] { "king" }, Appoint);
            Add("realm.dismiss", new[] { "king" }, Dismiss);
            Add("realm.sendConvoy", new[] { "king", "treasurer", "steward" }, RealmStore.SendConvoy);   // batch 4 (RealmStore.cs)
            // batch 5 (RealmClan.cs): the clan's own orders, with or without a kingdom
            // batch 6 (RealmSpend.cs): spending the treasury
            Add("realm.grant", new[] { "king", "treasurer" }, RealmSpend.Grant);
            Add("realm.payGarrisons", new[] { "king", "treasurer", "steward" }, RealmSpend.PayGarrisons);
            Add("realm.hireMercs", new[] { "king", "marshal", "treasurer" }, RealmSpend.HireMercs);
            // batch 7 (RealmWar.cs): the war brain
            Add("realm.warTarget", new[] { "king", "marshal" }, RealmWar.WarTarget);
            Add("realm.clearTarget", new[] { "king", "marshal" }, RealmWar.ClearTarget);
            Add("realm.callArmy", new[] { "king", "marshal" }, RealmWar.CallArmy);
            Add("realm.defend", new[] { "king", "marshal" }, RealmWar.Defend);
            Add("realm.raid", new[] { "king", "marshal" }, RealmWar.Raid);
            Add("realm.patrol", new[] { "king", "marshal" }, RealmWar.Patrol);
            Add("realm.rally", new[] { "king", "marshal" }, RealmWar.Rally);
            Add("realm.hunt", new[] { "king", "marshal" }, RealmWar.Hunt);
            Add("realm.defenseArmy", new[] { "king", "marshal" }, RealmWar.DefenseArmy);
            Add("realm.armySiege", new[] { "king", "marshal" }, RealmWar.ArmySiege);
            Add("realm.disbandArmy", new[] { "king", "marshal" }, RealmWar.Disband);
            Add("realm.cancelOrders", new[] { "king", "marshal" }, RealmWar.CancelAll);
            // batch 8 (RealmPolitics.cs): coups, elections, war and peace
            Add("realm.coup", new[] { "clanLeader" }, RealmPolitics.CoupOrder);
            Add("realm.callElection", new[] { "king", "clanLeader" }, RealmPolitics.CallElection);
            Add("realm.declareWar", new[] { "king", "diplomat" }, RealmPolitics.DeclareWar);
            Add("realm.makePeace", new[] { "king", "diplomat" }, RealmPolitics.MakePeace);
            // batch 10 (RealmOrders.cs): orders to players, with a penalty
            Add("realm.orderPlayer", new[] { "king", "marshal" }, RealmOrders.OrderPlayer);
            Add("realm.cancelPlayerOrder", new[] { "king", "marshal" }, RealmOrders.Cancel);
            // 14/12 05:30 (RealmOrders v3): the lord answers (accept / refuse the order, pay / refuse the penalty); the king decides on a refusal
            Add("realm.orderAnswer", new[] { "clanLeader" }, RealmOrders.Answer);
            Add("realm.orderPunish", new[] { "king", "marshal" }, RealmOrders.Decide);
            Add("clan.gather", new[] { "clanLeader" }, RealmClan.Gather);
            Add("clan.release", new[] { "clanLeader" }, RealmClan.Release);
            Add("clan.caravan", new[] { "clanLeader" }, RealmClan.Caravan);
            Add("clan.contract", new[] { "clanLeader" }, RealmClan.Contract);
        }
        static double MaxOf(string k, double def) { var r = GameRules.Active("realmCommands"); return r == null ? def : Mj.N(r, k, def); }

        // ============================================================ roles
        public static HashSet<string> RolesOf(Hero h, RealmCore.KState k)
        {
            var r = new HashSet<string>(StringComparer.Ordinal);
            if (h == null) return r;
            if (h.Clan != null && h.Clan.Leader == h) r.Add("clanLeader");
            var kd = h.Clan == null ? null : h.Clan.Kingdom;
            if (kd != null && kd.Leader == h) r.Add("king");
            if (k != null) foreach (var o in k.Offices) if (o.Value == h.StringId) r.Add(o.Key);
            return r;
        }

        // ============================================================ submit (game thread)
        // AI / owner / Studio: carried out at once. Players' orders come through the gateway queue and end up here too.
        public static Res Submit(string type, string issuer, Hero hero, Dictionary<string, object> args, bool ai, bool owner, string cid)
        {
            var c = new Ctx { Type = type ?? "", Issuer = issuer ?? "", Hero = hero, Ai = ai, Owner = owner, Cid = cid ?? "", Args = args ?? new Dictionary<string, object>() };
            Res res;
            try { res = Check(c); if (res == null) res = defs[c.Type].Run(c); }
            catch (Exception e) { res = Res.N("cmd.error"); Log.W("Realm order " + type + " by " + issuer + " failed: " + (e.InnerException ?? e).Message); }
            Journal(c, res);
            return res;
        }

        static Res Check(Ctx c)
        {
            Def d;
            if (!defs.TryGetValue(c.Type, out d)) return Res.N("cmd.unknown", c.Type);
            var r = GameRules.Active("realmCommands");
            if (r == null) return Res.N("cmd.off");
            if (!Mj.B(r, "orders", true) && !c.Owner) return Res.N("cmd.off");
            if (c.Hero == null || !c.Hero.IsAlive) return Res.N("cmd.nohero");
            c.Clan = c.Hero.Clan; c.Kingdom = c.Clan == null ? null : c.Clan.Kingdom;
            if (c.Type.StartsWith("clan.", StringComparison.Ordinal))
            {   // clan orders need no kingdom; only the clan's leader gives them
                if (c.Clan == null) return Res.N("cmd.nohero");
                if (!Mj.B(r, "clanOrders", true) && !c.Owner) return Res.N("cmd.off");
                c.K = c.Kingdom == null ? null : RealmCore.Kingdom(c.Kingdom.StringId);
                c.Roles = RolesOf(c.Hero, c.K);
                if (!c.Owner && !c.Roles.Contains("clanLeader")) return Res.N("cmd.norole", "role.clanLeader");
                return null;
            }
            if (c.Kingdom == null) return Res.N("cmd.nokingdom");
            c.K = RealmCore.Kingdom(c.Kingdom.StringId);
            if (c.K == null) return Res.N("cmd.error");
            c.Roles = RolesOf(c.Hero, c.K);
            if (!c.Owner && !d.Roles.Any(x => c.Roles.Contains(x))) return Res.N("cmd.norole", "role." + d.Roles[0]);
            return null;
        }

        // ============================================================ orders
        static Res SetCapital(Ctx c)
        {
            var id = c.S("s");
            var s = id.Length == 0 ? null : Settlement.Find(id);
            if (s == null || !s.IsTown || s.MapFaction != c.Kingdom) return Res.N("cap.notown", s == null ? id : s.Name.ToString());
            if (c.K.Capital == s.StringId && c.K.CapitalBy != "auto") return Res.N("cap.same", s.Name.ToString());
            if (s.IsUnderSiege) return Res.N("cap.siege", s.Name.ToString());
            var oldCap = c.K.Capital.Length == 0 ? null : Settlement.Find(c.K.Capital);
            if (!c.Owner && oldCap != null && oldCap.MapFaction == c.Kingdom && oldCap.IsUnderSiege) return Res.N("cap.oldsiege", oldCap.Name.ToString());
            double today = Today();
            double cool = MaxOf("capitalCooldownDays", 0);   // 0 = the ruler may move the capital any time (Ahmed 13/12)
            string last; double lastDay;
            if (cool > 0 && !c.Owner && c.K.CapitalBy != "auto" && c.K.Laws.TryGetValue("capitalDay", out last) && double.TryParse(last, NumberStyles.Float, IC, out lastDay) && today - lastDay < cool)
                return Res.N("cmd.cooldown", Math.Ceiling(cool - (today - lastDay)).ToString(IC));
            var old = c.K.Capital;
            c.K.Capital = s.StringId; c.K.CapitalBy = c.Ai ? "ai" : c.Owner ? "owner" : "ruler";
            c.K.CapitalWhy = c.Ai ? Mj.S(c.Args, "why", "why.central") : "chosen";
            c.K.Laws["capitalDay"] = today.ToString("0.##", IC);
            RealmCore.MarkDirty();
            RealmCore.Publish("capital", c.K.Id, s.StringId, old, c.K.CapitalBy);
            NotifyKingdom(c.Kingdom, "cap.ok", s.Name.ToString());
            return Res.Y("cap.ok", s.Name.ToString());
        }

        static Res SetLaw(Ctx c, string law, double min, double max, string okKey)
        {
            double v = c.N("percent", double.NaN);
            if (double.IsNaN(v) || v < min || v > max) return Res.N("cmd.badarg", c.S("percent"));
            v = Math.Round(v);
            c.K.Laws[law] = v.ToString(IC);
            RealmCore.MarkDirty();
            RealmCore.Publish("law", c.K.Id, law, v.ToString(IC), c.Issuer);
            NotifyKingdom(c.Kingdom, okKey, v.ToString(IC));
            return Res.Y(okKey, v.ToString(IC));
        }

        static Res Appoint(Ctx c)
        {
            var office = c.S("office");
            if (Array.IndexOf(Offices, office) < 0) return Res.N("office.bad", office);
            var h = Hero.Find(c.S("hero"));
            if (h == null || h.Clan == null || h.Clan.Kingdom != c.Kingdom) return Res.N("office.notours", h == null ? c.S("hero") : h.Name.ToString());
            if (!h.IsAlive || h.IsPrisoner || h.IsChild) return Res.N("office.unfit", h.Name.ToString());
            foreach (var o in c.K.Offices) if (o.Value == h.StringId && o.Key != office) return Res.N("office.twice", h.Name.ToString(), "role." + o.Key);
            c.K.Offices[office] = h.StringId;
            RealmCore.MarkDirty();
            RealmCore.Publish("office", c.K.Id, office, h.StringId, c.Issuer);
            NotifyKingdom(c.Kingdom, "office.ok", h.Name.ToString(), "role." + office);
            return Res.Y("office.ok", h.Name.ToString(), "role." + office);
        }

        static Res Dismiss(Ctx c)
        {
            var office = c.S("office");
            if (Array.IndexOf(Offices, office) < 0) return Res.N("office.bad", office);
            c.K.Offices.Remove(office);
            RealmCore.MarkDirty();
            RealmCore.Publish("office", c.K.Id, office, "", c.Issuer);
            NotifyKingdom(c.Kingdom, "office.gone", "role." + office);
            return Res.Y("office.gone", "role." + office);
        }

        static double Today() { try { return CampaignTime.Now.ToDays; } catch { return 0; } }

        // ============================================================ AI rulers + reminders (game thread, from Tick)
        static DateTime nextAi = DateTime.UtcNow.AddMinutes(2);
        static readonly Dictionary<string, DateTime> reminded = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        static void AiAndReminders(DateTime now)
        {
            if (now < nextAi) return;
            nextAi = now.AddMinutes(10);
            foreach (var k in Kingdom.All)
            {
                if (k == null || k.IsEliminated || k.Leader == null) continue;
                var ks = RealmCore.Kingdom(k.StringId);
                if (ks == null) continue;
                // 14/12 (live check: every AI kingdom had tax 0 and granary 0, so the treasuries and state granaries stayed
                // empty and nothing could pay garrisons or send food): an AI ruler sets the realm tax and the granary share
                // himself (Studio realmCommands: aiTax, aiGranary), once, and again only if they are back to empty
                if (!GameRules.IsPlayer(k.Leader))
                {
                    var rc = GameRules.Active("realmCommands");
                    double aiTax = rc == null ? 10 : Mj.N(rc, "aiTax", 10), aiGran = rc == null ? 10 : Mj.N(rc, "aiGranary", 10);
                    string cur;
                    if (aiTax > 0 && (!ks.Laws.TryGetValue("tax", out cur) || cur.Length == 0))
                    { var rt = Submit("realm.setTax", "ai:" + k.StringId, k.Leader, new Dictionary<string, object> { { "percent", aiTax } }, true, false, ""); if (rt.Ok) Log.W("RealmCommands: " + k.Name + "'s AI ruler set the realm tax to " + aiTax + "%"); }
                    if (aiGran > 0 && (!ks.Laws.TryGetValue("granary", out cur) || cur.Length == 0))
                    { var rg = Submit("realm.setGranary", "ai:" + k.StringId, k.Leader, new Dictionary<string, object> { { "percent", aiGran } }, true, false, ""); if (rg.Ok) Log.W("RealmCommands: " + k.Name + "'s AI ruler set the state granary share to " + aiGran + "%"); }
                }
                if (ks.CapitalBy != "auto" && ks.Capital.Length > 0) continue;
                if (GameRules.IsPlayer(k.Leader))
                {
                    DateTime last;
                    if (reminded.TryGetValue(k.StringId, out last) && (now - last).TotalMinutes < 60) continue;
                    reminded[k.StringId] = now;
                    var cid = AdminHost.ControllerOfHero(k.Leader);
                    if (cid.Length > 0) Notice(cid, "cap.choose", NameOfSettlement(ks.Capital));
                    continue;
                }
                var pick = BestCapital(k);
                if (pick == null) continue;
                var res = Submit("realm.setCapital", "ai:" + k.StringId, k.Leader, new Dictionary<string, object> { { "s", pick.StringId }, { "why", "why.central" } }, true, false, "");
                if (res.Ok) Log.W("RealmCommands: " + k.Name + "'s AI ruler chose " + pick.Name + " as capital (rich and central)");
            }
        }

        // rich + central: prosperity (0..1 of the kingdom's best) minus mean distance to the kingdom's other fiefs (0..1)
        public static Settlement BestCapital(Kingdom k)
        {
            var towns = k.Fiefs.Where(t => t != null && t.IsTown && t.Settlement != null && !t.Settlement.IsUnderSiege).ToList();
            if (towns.Count == 0) return null;
            var all = k.Fiefs.Where(t => t != null && t.Settlement != null).Select(t => t.Settlement).ToList();
            float maxP = Math.Max(1f, towns.Max(t => t.Prosperity));
            var dist = new Dictionary<Town, float>();
            foreach (var t in towns)
            {
                float sum = 0; var p = t.Settlement.GetPosition2D;
                foreach (var o in all) sum += p.Distance(o.GetPosition2D);
                dist[t] = all.Count > 1 ? sum / (all.Count - 1) : 0;
            }
            float maxD = Math.Max(1f, dist.Values.Max());
            Town best = null; float bestScore = float.MinValue;
            foreach (var t in towns)
            {
                float score = t.Prosperity / maxP - 0.6f * dist[t] / maxD;
                if (k.RulingClan != null && k.RulingClan.HomeSettlement == t.Settlement) score += 0.15f;
                if (score > bestScore) { bestScore = score; best = t; }
            }
            return best == null ? null : best.Settlement;
        }
        static string NameOfSettlement(string id) { var s = string.IsNullOrEmpty(id) ? null : Settlement.Find(id); return s == null ? (id ?? "") : s.Name.ToString(); }

        // ============================================================ notices (per player, shown in his language)
        sealed class Note { public long N; public string Key; public object[] Args; public DateTime At; }
        static readonly Dictionary<string, List<Note>> inbox = new Dictionary<string, List<Note>>(StringComparer.Ordinal);
        static long noteSeq;
        public static void Notice(string cid, string key, params object[] args)
        {
            if (string.IsNullOrEmpty(cid)) return;
            lock (inbox)
            {
                List<Note> l;
                if (!inbox.TryGetValue(cid, out l)) { l = new List<Note>(); inbox[cid] = l; }
                l.Add(new Note { N = ++noteSeq, Key = key, Args = args ?? new object[0], At = DateTime.UtcNow });
                while (l.Count > 30) l.RemoveAt(0);
            }
        }
        // every online player of this kingdom
        public static void NotifyKingdom(Kingdom k, string key, params object[] args)
        {
            if (k == null) return;
            foreach (var o in AdminHost.OnlinePlayerHeroes())
            {
                var h = o as Hero;
                if (h == null || h.Clan == null || h.Clan.Kingdom != k) continue;
                Notice(AdminHost.ControllerOfHero(h), key, args);
            }
        }

        // ============================================================ gateway (gateway thread) + queue
        sealed class Pending { public string Cid, Type, Nonce; public Dictionary<string, object> Args; public DateTime At; }
        static readonly List<Pending> queue = new List<Pending>();
        static readonly Dictionary<string, List<Dictionary<string, object>>> results = new Dictionary<string, List<Dictionary<string, object>>>(StringComparer.Ordinal);
        static readonly Dictionary<string, Dictionary<string, object>> views = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        static readonly Dictionary<string, DateTime> lastOrderAt = new Dictionary<string, DateTime>(StringComparer.Ordinal);

        public static object Gateway(string body, string ip)
        {
            var r = new Dictionary<string, object>(); r["ok"] = false;
            try
            {
                var b = Mj.Parse(body ?? "") as Dictionary<string, object>;
                if (b == null) return r;
                var cid = Mj.S(b, "cid", "").Trim();
                if (cid.Length == 0 || cid.Length > 40) return r;
                var known = AdminHost.OnlineIp(cid);
                if (known.Length == 0 || known != ip) { r["note"] = "not online from this address"; return r; }
                var op = Mj.S(b, "op", "view");
                if (op == "order")
                {
                    var now = DateTime.UtcNow;
                    lock (queue)
                    {
                        DateTime last;
                        if (lastOrderAt.TryGetValue(cid, out last) && (now - last).TotalSeconds < 1.5) { r["key"] = "cmd.busy"; return r; }
                        lastOrderAt[cid] = now;
                        if (queue.Count >= 200) { r["key"] = "cmd.busy"; return r; }
                        queue.Add(new Pending { Cid = cid, Type = Mj.S(b, "type", ""), Nonce = Mj.S(b, "nonce", ""), Args = Mj.D(b, "args") ?? new Dictionary<string, object>(), At = now });
                    }
                    r["ok"] = true; r["key"] = "cmd.queued"; return r;
                }
                // view: the last page built on the game thread + this player's new notices
                long since = (long)Mj.N(b, "since", 0);
                lock (views) { Dictionary<string, object> v; if (views.TryGetValue(cid, out v)) foreach (var kv in v) r[kv.Key] = kv.Value; }
                wantView[cid] = DateTime.UtcNow;
                lock (results) { List<Dictionary<string, object>> l; if (results.TryGetValue(cid, out l)) r["results"] = l.ToList<object>(); }
                lock (inbox)
                {
                    List<Note> l;
                    if (inbox.TryGetValue(cid, out l))
                        r["notes"] = l.Where(n => n.N > since).Select(n => (object)new Dictionary<string, object> { { "n", n.N }, { "key", n.Key }, { "args", n.Args.Select(a => a == null ? "" : (object)a.ToString()).ToList() } }).ToList();
                }
                r["ok"] = true;
            }
            catch (Exception e) { Log.W("Realm gateway: " + e.Message); }
            return r;
        }
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> wantView = new System.Collections.Concurrent.ConcurrentDictionary<string, DateTime>(StringComparer.Ordinal);

        // ============================================================ tick (server, game thread; AdminHost.Tick)
        static DateTime nextViews = DateTime.MinValue;
        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            var r = GameRules.Active("realmCommands");
            if (r == null) return;
            var now = DateTime.UtcNow;
            try
            {
                List<Pending> due = null;
                lock (queue) { if (queue.Count > 0) { due = queue.Take(5).ToList(); queue.RemoveRange(0, due.Count); } }
                if (due != null) foreach (var p in due)
                    {
                        var hero = AdminHost.HeroOfController(p.Cid) as Hero;
                        var res = Submit(p.Type, p.Cid, hero, p.Args, false, AdminHost.IsAdmin(p.Cid) && Mj.B(p.Args, "asOwner", false), p.Cid);
                        var d = new Dictionary<string, object> { { "nonce", p.Nonce }, { "type", p.Type }, { "ok", res.Ok }, { "key", res.Key }, { "args", res.Args.Select(a => a == null ? "" : (object)a.ToString()).ToList() }, { "at", now.ToString("HH:mm:ss", IC) } };
                        lock (results)
                        {
                            List<Dictionary<string, object>> l;
                            if (!results.TryGetValue(p.Cid, out l)) { l = new List<Dictionary<string, object>>(); results[p.Cid] = l; }
                            l.Add(d); while (l.Count > 10) l.RemoveAt(0);
                        }
                    }
                AiAndReminders(now);
                if (now >= nextViews) { nextViews = now.AddSeconds(1); BuildViews(now); }
            }
            catch (Exception e) { Log.W("RealmCommands tick: " + (e.InnerException ?? e).Message); }
        }

        // pages for the players who asked in the last minute (game objects are only read on the game thread)
        // the kingdom's towns and castles with their garrisons, and its supply lines and trade routes (RealmTrade), for the menu;
        // built once per kingdom per view cycle
        static readonly Dictionary<string, object> fiefCache = new Dictionary<string, object>(StringComparer.Ordinal);
        static readonly Dictionary<string, object> roadCache = new Dictionary<string, object>(StringComparer.Ordinal);
        static object FiefsOf(Kingdom k, int cycle)
        {
            object o; var key = k.StringId + "#" + cycle;
            if (fiefCache.TryGetValue(key, out o)) return o;
            var l = new List<object>();
            try
            {
                foreach (var t in k.Fiefs)
                {
                    if (t == null || t.Settlement == null) continue;
                    var g = t.GarrisonParty;
                    l.Add(new Dictionary<string, object> { { "id", t.Settlement.StringId }, { "name", t.Settlement.Name.ToString() }, { "castle", t.IsCastle },
                        { "owner", t.OwnerClan == null ? "" : t.OwnerClan.Name.ToString() }, { "garrison", g == null || g.MemberRoster == null ? 0 : g.MemberRoster.TotalManCount },
                        { "siege", t.Settlement.IsUnderSiege }, { "prosperity", (int)t.Prosperity }, { "loyalty", (int)t.Loyalty }, { "security", (int)t.Security },
                        { "food", (int)t.FoodStocks }, { "foodChange", Math.Round(t.FoodChange, 1) },
                        { "foodDays", t.FoodChange < 0 ? (int)Math.Min(999, t.FoodStocks / -t.FoodChange) : 999 } });
                }
            }
            catch { }
            fiefCache[key] = l; return l;
        }
        static object RoadsOf(string kid, int cycle)
        {
            object o; var key = kid + "#" + cycle;
            if (roadCache.TryGetValue(key, out o)) return o;
            Func<RealmTrade.Route, object> J = x => new Dictionary<string, object> { { "from", x.FromName }, { "to", x.ToName }, { "kind", x.Kind }, { "goods", string.Join(", ", x.Goods.ToArray()) } };
            var d = new Dictionary<string, object> {
                { "supply", RealmTrade.Supply.Where(x => x.Kingdom == kid).Select(J).ToList() },
                { "trade", RealmTrade.Trade.Where(x => x.Kingdom == kid).Select(J).ToList() } };
            roadCache[key] = d; return d;
        }
        static int viewCycle;

        static void BuildViews(DateTime now)
        {
            int cycle = ++viewCycle; fiefCache.Clear(); roadCache.Clear();
            foreach (var kv in wantView.ToArray())
            {
                if ((now - kv.Value).TotalSeconds > 60) { DateTime x; wantView.TryRemove(kv.Key, out x); continue; }
                var v = new Dictionary<string, object>();
                var h = AdminHost.HeroOfController(kv.Key) as Hero;
                v["v"] = Version;
                if (h != null)
                {
                    v["hero"] = h.StringId;
                    var k = h.Clan == null ? null : h.Clan.Kingdom;
                    var ks = k == null ? null : RealmCore.Kingdom(k.StringId);
                    var roles = RolesOf(h, ks);
                    v["roles"] = roles.Cast<object>().ToList();
                    v["clan"] = h.Clan == null ? "" : h.Clan.StringId;
                    v["orders"] = defs.Values.Where(d => d.Roles.Any(x => roles.Contains(x))).Select(d => (object)d.Type).ToList();
                    if (ks != null)
                    {
                        string tax, gran;
                        ks.Laws.TryGetValue("tax", out tax); ks.Laws.TryGetValue("granary", out gran);
                        v["kingdom"] = new Dictionary<string, object> {
                            { "id", ks.Id }, { "name", ks.Name }, { "capital", ks.Capital }, { "capitalName", NameOfSettlement(ks.Capital) }, { "capitalBy", ks.CapitalBy },
                            { "tax", tax ?? "" }, { "granary", gran ?? "" },
                            { "offices", ks.Offices.ToDictionary(o => o.Key, o => { var oh = Hero.Find(o.Value); return (object)(oh == null ? o.Value : oh.Name.ToString()); }) },
                            { "fiefs", FiefsOf(k, cycle) }, { "roads", RoadsOf(k.StringId, cycle) }, { "store", RealmStore.ViewOf(ks) } };
                        try { RealmClan.KingdomExtra(k, ks, (Dictionary<string, object>)v["kingdom"]); } catch { }
                        try { RealmSpend.ViewExtra(k, (Dictionary<string, object>)v["kingdom"]); } catch { }
                        try { RealmWar.ViewExtra(k, (Dictionary<string, object>)v["kingdom"]); } catch { }
                        try { RealmPolitics.ViewExtra(k, h, (Dictionary<string, object>)v["kingdom"], roles); } catch { }
                        try { RealmOrders.ViewExtra(k, h, (Dictionary<string, object>)v["kingdom"]); } catch { }
                    }
                    try { var cv = RealmClan.ViewOf(h); if (cv != null) v["clanView"] = cv; } catch { }
                }
                lock (views) views[kv.Key] = v;
            }
        }

        // ============================================================ journal
        static void Journal(Ctx c, Res res)
        {
            try
            {
                var d = new Dictionary<string, object> {
                    { "at", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", IC) }, { "day", Math.Round(Today(), 2) }, { "type", c.Type }, { "issuer", c.Issuer },
                    { "who", c.Hero == null ? "" : c.Hero.Name.ToString() }, { "kingdom", c.Kingdom == null ? "" : c.Kingdom.StringId }, { "args", c.Args },
                    { "ok", res.Ok }, { "key", res.Key }, { "text", res.Text(true) } };
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "realm-orders.jsonl");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.AppendAllText(path, Jw.Write(d) + "\n", new UTF8Encoding(false));
                Log.W("Realm order " + c.Type + " by " + (c.Ai ? c.Issuer : c.Hero == null ? c.Issuer : c.Hero.Name.ToString()) + ": " + (res.Ok ? "done" : "refused") + " — " + res.Text(true));
            }
            catch { }
        }

        // ============================================================ players' games
        // RealmClient: ask for the view every few seconds (only on the campaign map), show new notices in this game's language.
        public static class Client
        {
            static DateTime next = DateTime.MinValue; static long since; static volatile bool busy;
            public static volatile string LastView = "";   // the menu (next layer) reads it
            public static Dictionary<string, object> LastData;   // LastView parsed (RealmUi reads it)
            public static volatile int ViewStamp;             // +1 on every new view
            public static volatile string LastResultText = ""; public static volatile bool LastResultOk;
            static readonly HashSet<string> shownResults = new HashSet<string>(StringComparer.Ordinal);
            static readonly Queue<string> toShow = new Queue<string>();

            public static void Tick(string place)
            {
                if (Battle.ServerMode) return;
                lock (toShow) while (toShow.Count > 0) { var t = toShow.Dequeue(); try { TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(t)); } catch { } }
                var now = DateTime.UtcNow;
                if (now < next || busy) return;
                var r = GameRules.Active("realmCommands");
                if (r == null || !Mj.B(r, "channel", true)) { next = now.AddSeconds(30); return; }
                next = now.AddSeconds(Math.Max(1, Math.Min(60, Mj.N(r, "viewSeconds", 1))));
                // the map, and the kingdom / clan screens where the Aurelion tab lives (RealmUi.cs)
                if (place == null || !(place.StartsWith("MapState", StringComparison.Ordinal) || place.StartsWith("KingdomState", StringComparison.Ordinal) || place.StartsWith("ClanState", StringComparison.Ordinal))) return;
                Send(new Dictionary<string, object> { { "op", "view" }, { "since", since } }, true);
            }

            public static void Order(string type, Dictionary<string, object> args)
            {
                Send(new Dictionary<string, object> { { "op", "order" }, { "type", type }, { "args", args ?? new Dictionary<string, object>() }, { "nonce", Guid.NewGuid().ToString("N").Substring(0, 8) } }, false);
                next = DateTime.UtcNow.AddSeconds(2);   // the result comes with the next view
            }

            static void Send(Dictionary<string, object> d, bool isView)
            {
                var host = Slots.LastHost; var cid = Battle.MyControllerId();
                if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(cid)) return;
                d["cid"] = cid;
                var body = Jw.Write(d); var url = "http://" + host + ":4201/realm";
                busy = isView;
                var th = new System.Threading.Thread(() =>
                {
                    try
                    {
                        var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                        req.Method = "POST"; req.ServicePoint.Expect100Continue = false; req.KeepAlive = false; req.Timeout = 5000; req.ReadWriteTimeout = 5000; req.ContentType = "application/json";
                        var b = Encoding.UTF8.GetBytes(body); req.ContentLength = b.Length;
                        using (var st = req.GetRequestStream()) st.Write(b, 0, b.Length);
                        string text;
                        using (var resp = req.GetResponse()) using (var rd = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) text = rd.ReadToEnd();
                        if (isView) Got(text);
                    }
                    catch { }
                    finally { if (isView) busy = false; }
                });
                th.IsBackground = true; th.Start();
            }

            static void Got(string text)
            {
                var d = Mj.Parse(text ?? "") as Dictionary<string, object>;
                if (d == null || !Mj.B(d, "ok", false)) return;
                LastView = text; LastData = d; ViewStamp++;
                bool ar = RealmText.Arabic;
                var notes = d.ContainsKey("notes") ? d["notes"] as List<object> : null;
                if (notes != null) foreach (var o in notes)
                    {
                        var n = o as Dictionary<string, object>; if (n == null) continue;
                        since = Math.Max(since, (long)Mj.N(n, "n", 0));
                        lock (toShow) toShow.Enqueue(RealmText.Get(Mj.S(n, "key", ""), ar, ArgsOf(n)));
                    }
                var res = d.ContainsKey("results") ? d["results"] as List<object> : null;
                if (res != null) foreach (var o in res)
                    {
                        var n = o as Dictionary<string, object>; if (n == null) continue;
                        var id = Mj.S(n, "nonce", "") + Mj.S(n, "at", "");
                        lock (shownResults) { if (!shownResults.Add(id)) continue; if (shownResults.Count > 200) shownResults.Clear(); }
                        var txt = RealmText.Get(Mj.S(n, "key", ""), ar, ArgsOf(n));
                        LastResultText = txt; LastResultOk = Mj.B(n, "ok", false);
                        lock (toShow) toShow.Enqueue(txt);
                    }
            }
            static object[] ArgsOf(Dictionary<string, object> n)
            {
                var l = n.ContainsKey("args") ? n["args"] as List<object> : null;
                return l == null ? new object[0] : l.Select(x => x == null ? "" : (object)x.ToString()).ToArray();
            }
        }
    }
}

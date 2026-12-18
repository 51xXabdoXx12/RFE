// =====================================================================================================================
//  system/RealmDiplomacy.cs  v1 (16/12/2026) — Ahmed 16/12: "diplomacy much bigger than a war button and a peace button:
//  treaties, secret deals between kingdoms, elections when the king declares war or makes peace, letters to the players,
//  AI kingdoms that think, remember and take revenge". Server only. Studio rule "realmDiplomacy" (الممالك والعشاير).
//
//  MEMORY between kingdoms (Admin\state\realm-diplomacy.json, per campaign):
//    grudge a>b  0..200  what b did to a: took a fief (+25), killed a lord (+12), raided a village (+3), declared war on a
//                (+10), broke a treaty (+50), insulted / threatened (+8), refused a fair offer (+5). Slowly forgotten (-1.5%/day).
//    trust  a|b  -100..100  grows with trade / pacts / alliances kept, falls with wars and broken words. A kingdom that breaks
//                a treaty loses trust with EVERY kingdom (its word is worth less).
//    since  a|b  the game day of the last war / peace between them.
//  TREATIES (between kingdoms, each with an end day; secret ones are only seen by the two kingdoms — and by spies):
//    trade     both treasuries earn tradeGold a day for each town of the partner (max 8), trust grows
//    nap       non-aggression pact: no war between them until it ends
//    alliance  defensive: when one is attacked, the other is called to arms (AI answers by trust; a player king gets a window)
//    tribute   one kingdom pays the other gold every day from its treasury (peace terms, demands, offers)
//    truce     after every peace, truceDays without war (automatic)
//    pact      SECRET war pact: both kingdoms go to war on a third one together; revealed to all when it starts
//  Breaking nap / truce / alliance (war on the partner, or cancelling early) = betrayal: news to every player, grudge and
//  trust lost with everybody.
//  SPIES: a kingdom with a spymaster (ledger office) may uncover the secret treaties of others (spyChance% a day, more with
//  the spymaster's Roguery); its king gets a letter, and a pact against him becomes a grudge.
//  VOTES (Ahmed: "when the king declares war or makes peace, an election shows for them"): a war / peace decided by a king
//  goes to the clans of the kingdom: every AI clan votes by its own interest and loyalty, every online player clan leader
//  gets a window (yes / no) for voteSeconds; weight = clan tier + 1 (the king x2). The king may force it (forceInfluence).
//  The same vote opens when an AI king of a kingdom with player clans decides a war or a peace.
//  AI BRAIN (every game day, each AI kingdom acts at most once, actChance%): its ruler's traits give it a character
//  (aggressive / careful / honourable / cunning). It weighs strength, borders, grudges, trust, its other wars and the
//  enemy's other wars; it declares war only after minPeaceDays of peace, makes peace only after minWarDays of war, with
//  tribute from the loser; it offers trade, pacts and alliances, plots secret pacts, demands tribute from weak neighbours,
//  threatens the players' kings it holds a grudge against, and answers the players' letters and offers.
//  The game's own AI war / peace decisions pass through the same rules (minimum days, treaties) — no more war on Monday
//  and peace on Tuesday.
//  Orders (RealmCommands): realm.declareWar {k, force, break} · realm.makePeace {k, pay, gold, days} ·
//    realm.propose {k, type, days, gold, target, secret} · realm.diploAnswer {id, yes} · realm.cancelTreaty {id} ·
//    realm.letter {k, kind} · realm.vote {id, yes}
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using Res = Aurelion.Core.RealmCommands.Res;
using Ctx = Aurelion.Core.RealmCommands.Ctx;

namespace Aurelion.Core
{
    public static class RealmDiplomacy
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static readonly Random rnd = new Random();
        static Dictionary<string, object> R() { return GameRules.Active("realmDiplomacy"); }
        static double P(string k, double d) { var r = R(); return r == null ? d : Mj.N(r, k, d); }
        static bool PB(string k, bool d) { var r = R(); return r == null ? d : Mj.B(r, k, d); }
        public static readonly string[] Types = { "trade", "nap", "alliance", "pact", "tribute", "pay" };   // tribute = they pay us; pay = we pay them

        // ------------------------------------------------------------ state
        public sealed class Treaty { public string Id = "", Type = "", A = "", B = "", Target = "", By = ""; public double Start, End, Gold; public bool Secret; }
        sealed class Prop { public string Id = "", Type = "", From = "", To = "", Target = "", By = "", Peace = ""; public double Days, Gold; public bool Secret; public DateTime Expires; }
        sealed class Vote
        {
            public string Id = "", Kingdom = "", What = "", Other = "", By = "", Prop = "", Payer = "";
            public double Gold, Days; public DateTime Ends; public bool Done;
            public Dictionary<string, double> Yes = new Dictionary<string, double>(StringComparer.Ordinal), No = new Dictionary<string, double>(StringComparer.Ordinal);
            public HashSet<string> Asked = new HashSet<string>(StringComparer.Ordinal);
        }
        sealed class Hist { public double Day; public string A = "", B = "", Key = ""; public string[] Args = new string[0]; public bool Secret; }
        static readonly Dictionary<string, double> grudge = new Dictionary<string, double>(StringComparer.Ordinal);   // "a>b"
        static readonly Dictionary<string, double> trust = new Dictionary<string, double>(StringComparer.Ordinal);    // "a|b"
        static readonly Dictionary<string, double> since = new Dictionary<string, double>(StringComparer.Ordinal);    // "a|b"
        static readonly Dictionary<string, int> taken = new Dictionary<string, int>(StringComparer.Ordinal);          // "a>b" fiefs b took from a (this war)
        static readonly Dictionary<string, double> lastLetter = new Dictionary<string, double>(StringComparer.Ordinal); // "a>b|kind" day
        static readonly List<Treaty> treaties = new List<Treaty>();
        static readonly List<Prop> props = new List<Prop>();
        static readonly List<Vote> votes = new List<Vote>();
        static readonly List<Hist> hist = new List<Hist>();
        static readonly Dictionary<string, HashSet<string>> spied = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        static string campaign = ""; static bool loaded, dirty, subscribed, patched; static long seq;
        static DateTime nextSave = DateTime.MinValue, nextTick = DateTime.MinValue, nextReport = DateTime.UtcNow.AddMinutes(10);
        static int nWars, nPeace, nTreaties, nVotes, nLetters, nBlocked, nSpied;
        [ThreadStatic] static bool allow;   // our own war / peace (passes the gate)

        static string FilePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "realm-diplomacy.json"); } }
        static double Today() { try { return CampaignTime.Now.ToDays; } catch { return 0; } }
        static string Pair(string a, string b) { return string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a; }
        static Kingdom KOf(string id) { return string.IsNullOrEmpty(id) ? null : Kingdom.All.FirstOrDefault(x => x != null && x.StringId == id); }
        static string Nm(Kingdom k) { return k == null ? "" : k.Name.ToString(); }
        static string NmId(string id) { var k = KOf(id); return k == null ? id : k.Name.ToString(); }
        static bool Live(Kingdom k) { return k != null && !k.IsEliminated && k.Leader != null; }
        static bool PlayerKing(Kingdom k) { return k != null && k.Leader != null && GameRules.IsPlayer(k.Leader); }
        static bool AtWar(Kingdom a, Kingdom b) { return a != null && b != null && a != b && FactionManager.IsAtWarAgainstFaction(a, b); }
        public static double Grudge(string a, string b) { double v; return grudge.TryGetValue(a + ">" + b, out v) ? v : 0; }
        static void AddGrudge(string a, string b, double v) { if (a == b || string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return; grudge[a + ">" + b] = Math.Max(0, Math.Min(200, Grudge(a, b) + v)); dirty = true; }
        public static double Trust(string a, string b) { double v; return trust.TryGetValue(Pair(a, b), out v) ? v : 0; }
        static void AddTrust(string a, string b, double v) { if (a == b) return; trust[Pair(a, b)] = Math.Max(-100, Math.Min(100, Trust(a, b) + v)); dirty = true; }
        static double Since(string a, string b) { double v; return since.TryGetValue(Pair(a, b), out v) ? Today() - v : 9999; }
        static double Str(Kingdom k) { try { return Math.Max(1, k.CurrentTotalStrength); } catch { return 1; } }
        static int Wars(Kingdom k) { return Kingdom.All.Count(o => Live(o) && AtWar(k, o)); }
        // RealmEvents (comet): every grudge -percent %, every trust +5
        public static void Calm(double percent) { foreach (var k in grudge.Keys.ToList()) grudge[k] *= 1 - percent / 100.0; foreach (var k in trust.Keys.ToList()) trust[k] = Math.Min(100, trust[k] + 5); dirty = true; }
        public static List<string> AlliesOf(string k) { var t = Today(); return treaties.Where(x => x.Type == "alliance" && x.End > t && (x.A == k || x.B == k)).Select(x => x.A == k ? x.B : x.A).ToList(); }
        static bool Has(string type, string a, string b) { var t = Today(); return treaties.Any(x => x.Type == type && x.End > t && ((x.A == a && x.B == b) || (x.A == b && x.B == a))); }
        static bool Blocking(string a, string b) { return Has("nap", a, b) || Has("truce", a, b) || Has("alliance", a, b); }
        static void Note(string a, string b, string key, bool secret, params string[] args)
        {
            hist.Add(new Hist { Day = Today(), A = a, B = b, Key = key, Args = args ?? new string[0], Secret = secret });
            while (hist.Count > 120) hist.RemoveAt(0);
            dirty = true;
        }
        // a letter key with variants: key.1, key.2 ... (RealmLetters) — a different text each time
        static string V(string key)
        {
            int n = 0; while (n < 9 && RealmText.Has(key + "." + (n + 1))) n++;
            return n == 0 ? key : key + "." + (1 + rnd.Next(n));
        }
        static string HeroId(Kingdom k) { return k == null || k.Leader == null ? "" : k.Leader.StringId; }
        // the king (and the diplomat, when he is a player) of k get a letter / a window
        static void ToCourt(Kingdom k, string kind, Kingdom from, string key, object[] args, Dictionary<string, object> yes, Dictionary<string, object> no)
        {
            if (k == null) return;
            nLetters++;
            var sent = new HashSet<Hero>();
            if (k.Leader != null && GameRules.IsPlayer(k.Leader)) { RealmCommands.NoticeHero(k.Leader, kind, HeroId(from), key, args, yes, no); sent.Add(k.Leader); }
            var ks = RealmCore.Kingdom(k.StringId); string did;
            if (ks != null && ks.Offices != null && ks.Offices.TryGetValue("diplomat", out did))
            { var dh = Hero.Find(did); if (dh != null && !sent.Contains(dh) && GameRules.IsPlayer(dh)) RealmCommands.NoticeHero(dh, kind == "ask" ? "letter" : kind, HeroId(from), key, args, null, null); }
        }

        // ------------------------------------------------------------ character of an AI ruler
        sealed class Pers { public double Aggr, Honor, Cunning; }
        static Pers PersOf(Kingdom k)
        {
            var p = new Pers { Aggr = 0.5, Honor = 0, Cunning = 0 };
            try
            {
                var h = k.Leader;
                int valor = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Valor);
                int mercy = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Mercy);
                int honor = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Honor);
                int calc = h.GetTraitLevel(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.Calculating);
                int seed = 0; foreach (var ch in k.StringId + h.StringId) seed = seed * 31 + ch;
                double noise = ((seed & 0xFF) / 255.0 - 0.5) * 0.3;   // each kingdom its own temper, stable
                p.Aggr = Math.Max(0, Math.Min(1, 0.5 + 0.15 * valor - 0.1 * mercy + noise));
                p.Honor = honor; p.Cunning = calc + (noise > 0.1 ? 1 : 0);
            }
            catch { }
            return p;
        }

        // ------------------------------------------------------------ geography (cached per day)
        static readonly Dictionary<string, double> border = new Dictionary<string, double>(StringComparer.Ordinal);
        static double borderDay = -1;
        static double Gap(Kingdom a, Kingdom b)
        {
            var t = Today();
            if (Math.Abs(t - borderDay) >= 1) { border.Clear(); borderDay = t; }
            double v; var key = Pair(a.StringId, b.StringId);
            if (border.TryGetValue(key, out v)) return v;
            v = 9999;
            try
            {
                var fa = a.Settlements.Where(s => s != null && s.IsFortification).Select(s => s.GetPosition2D).ToList();
                foreach (var s in b.Settlements) if (s != null && s.IsFortification) { var q = s.GetPosition2D; foreach (var x in fa) { var d = x.Distance(q); if (d < v) v = d; } }
            }
            catch { }
            border[key] = v; return v;
        }
        static bool Neighbour(Kingdom a, Kingdom b) { return Gap(a, b) < P("borderDistance", 75); }

        // ------------------------------------------------------------ scores (how much k wants war / peace with o)
        public static double WarScore(Kingdom k, Kingdom o)
        {
            var pe = PersOf(k);
            double ratio = Str(k) / Str(o);
            double s = Grudge(k.StringId, o.StringId) * 0.7 + Math.Max(-40, Math.Min(40, (ratio - 1) * 30)) + (Neighbour(k, o) ? 10 : -30)
                + Wars(o) * 8 - Wars(k) * 30 + pe.Aggr * 25 - Trust(k.StringId, o.StringId) * 0.4;
            if (Has("alliance", k.StringId, o.StringId)) s -= 100;
            if (Has("trade", k.StringId, o.StringId)) s -= 10 + pe.Honor * 5;
            // a common enemy: no reason to fight each other now
            if (Kingdom.All.Any(e => Live(e) && e != k && e != o && AtWar(k, e) && AtWar(o, e))) s -= 15;
            return s;
        }
        public static double PeaceScore(Kingdom k, Kingdom o)
        {
            var pe = PersOf(k);
            double ratio = Str(k) / Str(o); int lost; taken.TryGetValue(k.StringId + ">" + o.StringId, out lost); int won; taken.TryGetValue(o.StringId + ">" + k.StringId, out won);
            return Math.Min(60, Since(k.StringId, o.StringId)) * 0.8 + lost * 12 - won * 8 + (1 - Math.Min(2, ratio)) * 30 + Wars(k) * 12
                - Grudge(k.StringId, o.StringId) * 0.25 - pe.Aggr * 10;
        }

        // ------------------------------------------------------------ the gate (game's own AI war / peace)
        static bool Blocked(Kingdom a, Kingdom b, bool war, out string why)
        {
            why = "";
            if (allow || a == null || b == null || R() == null) return false;
            if (war)
            {
                if (Blocking(a.StringId, b.StringId)) { why = "treaty"; return true; }
                if (!PlayerKing(a) && Since(a.StringId, b.StringId) < P("minPeaceDays", 20)) { why = "peace " + (int)Since(a.StringId, b.StringId) + "d"; return true; }
                if (PB("brainOnly", true) && !PlayerKing(a)) { why = "our brain decides"; return true; }
            }
            else
            {
                if (!PlayerKing(a) && !PlayerKing(b) && Since(a.StringId, b.StringId) < P("minWarDays", 20)) { why = "war " + (int)Since(a.StringId, b.StringId) + "d"; return true; }
                if (PB("brainOnly", true) && !PlayerKing(a)) { why = "our brain decides"; return true; }
            }
            return false;
        }
        static void Install()
        {
            if (patched) return; patched = true;
            var on = new List<string>();
            try
            {
                var h = new Harmony("aurelion.realm.diplomacy");
                var dw = typeof(DeclareWarAction); var mp = typeof(MakePeaceAction);
                foreach (var name in new[] { "ApplyByKingdomDecision", "ApplyByCallToWarAgreement", "ApplyByDefault" })
                {
                    var m = dw.GetMethod(name, BindingFlags.Static | BindingFlags.Public);
                    if (m != null) { h.Patch(m, new HarmonyMethod(typeof(RealmDiplomacy).GetMethod("WarPre", BindingFlags.Static | BindingFlags.Public))); on.Add("war:" + name); }
                }
                var pm = mp.GetMethod("ApplyByKingdomDecision", BindingFlags.Static | BindingFlags.Public);
                if (pm != null) { h.Patch(pm, new HarmonyMethod(typeof(RealmDiplomacy).GetMethod("PeacePre", BindingFlags.Static | BindingFlags.Public))); on.Add("peace:decision"); }
                foreach (var tn in new[] { "TaleWorlds.CampaignSystem.Election.DeclareWarDecision", "TaleWorlds.CampaignSystem.Election.MakePeaceKingdomDecision" })
                {
                    var t = typeof(Kingdom).Assembly.GetType(tn);
                    var m = t == null ? null : t.GetMethod("IsAllowed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
                    if (m != null) { h.Patch(m, null, new HarmonyMethod(typeof(RealmDiplomacy).GetMethod("AllowedPost", BindingFlags.Static | BindingFlags.Public))); on.Add(t.Name + ".IsAllowed"); }
                }
            }
            catch (Exception e) { Log.W("RealmDiplomacy patch: " + (e.InnerException ?? e).Message); }
            Log.W("RealmDiplomacy v" + Version + ": gate on " + string.Join(", ", on.ToArray()));
        }
        public static bool WarPre(IFaction faction1, IFaction faction2)
        {
            try
            {
                string why;
                if (Blocked(faction1 as Kingdom, faction2 as Kingdom, true, out why))
                {
                    nBlocked++;
                    Log.W("RealmDiplomacy: the game's war " + faction1.Name + " -> " + faction2.Name + " stopped (" + why + ")");
                    return false;
                }
            }
            catch { }
            return true;
        }
        public static bool PeacePre(IFaction faction1, IFaction faction2)
        {
            try
            {
                string why;
                if (Blocked(faction1 as Kingdom, faction2 as Kingdom, false, out why))
                {
                    nBlocked++;
                    Log.W("RealmDiplomacy: the game's peace " + faction1.Name + " / " + faction2.Name + " stopped (" + why + ")");
                    return false;
                }
            }
            catch { }
            return true;
        }
        public static void AllowedPost(object __instance, ref bool __result)
        {
            if (!__result || __instance == null || !Battle.ServerMode) return;
            try
            {
                var t = __instance.GetType();
                bool war = t.Name.StartsWith("Declare", StringComparison.Ordinal);
                var prop = Traverse.Create(__instance).Property("ProposerClan").GetValue() as Clan;
                IFaction other = Traverse.Create(__instance).Field(war ? "FactionToDeclareWarOn" : "FactionToMakePeaceWith").GetValue() as IFaction;
                var k = prop == null ? null : prop.Kingdom;
                string why;
                if (k != null && other != null && Blocked(k, other as Kingdom, war, out why)) __result = false;
            }
            catch { }
        }

        // ------------------------------------------------------------ our own war / peace
        // other Aurelion code that must pass the gate (the owner's Studio orders)
        public static void Pass(Action a) { allow = true; try { a(); } finally { allow = false; } }
        static void DoWar(Kingdom k, Kingdom o, string by)
        {
            if (!Live(k) || !Live(o) || AtWar(k, o)) return;
            allow = true;
            try { DeclareWarAction.ApplyByDefault(k, o); } finally { allow = false; }
            if (!AtWar(k, o)) { Log.W("RealmDiplomacy: war " + Nm(k) + " -> " + Nm(o) + " did not apply"); return; }
            nWars++;
            Log.W("RealmDiplomacy: " + Nm(k) + " declared war on " + Nm(o) + " (" + by + ")");
            if (by.StartsWith("ai", StringComparison.Ordinal)) ToCourt(o, "letter", k, V("dip.l.war"), new object[] { k.Leader.Name.ToString(), Nm(k), Nm(o) }, null, null);
        }
        static void DoPeace(Kingdom k, Kingdom o, string payer, double gold, double days, string by)
        {
            if (!Live(k) || !Live(o) || !AtWar(k, o)) return;
            allow = true;
            try { MakePeaceAction.Apply(k, o); } finally { allow = false; }
            if (AtWar(k, o)) { Log.W("RealmDiplomacy: peace " + Nm(k) + " / " + Nm(o) + " did not apply"); return; }
            nPeace++;
            if (gold > 0 && days > 0 && (payer == k.StringId || payer == o.StringId))
            {
                var recv = payer == k.StringId ? o.StringId : k.StringId;
                AddTreaty("tribute", payer, recv, "", days, gold, false, by);
            }
            Log.W("RealmDiplomacy: peace " + Nm(k) + " / " + Nm(o) + (gold > 0 ? " (tribute " + gold + "/day from " + NmId(payer) + ")" : "") + " (" + by + ")");
        }
        static Treaty AddTreaty(string type, string a, string b, string target, double days, double gold, bool secret, string by)
        {
            var t = new Treaty { Id = "t" + (++seq).ToString(IC) + "-" + (DateTime.UtcNow.Ticks % 100000).ToString(IC), Type = type, A = a, B = b, Target = target ?? "", Start = Today(), End = Today() + days, Gold = gold, Secret = secret, By = by ?? "" };
            treaties.RemoveAll(x => x.Type == type && ((x.A == a && x.B == b) || (x.A == b && x.B == a)) && (type != "tribute" || x.A == a));
            treaties.Add(t); dirty = true; nTreaties++;
            if (type != "truce")
            {
                Note(a, b, "dip.h." + type, secret, NmId(a), NmId(b), ((int)days).ToString(IC), ((int)gold).ToString(IC), NmId(target));
                if (!secret && type != "tribute") RealmCommands.NotifyAll("center", HeroId(KOf(a)), V("dip.news." + type), NmId(a), NmId(b), ((int)days).ToString(IC));
            }
            RealmCore.Publish("treaty", a, b, type, secret ? "secret" : "");
            return t;
        }
        static void Betrayal(Kingdom k, Kingdom victim, string what)
        {
            AddGrudge(victim.StringId, k.StringId, 50);
            foreach (var o in Kingdom.All) if (Live(o) && o != k) AddTrust(k.StringId, o.StringId, o == victim ? -60 : -15);
            Note(k.StringId, victim.StringId, "dip.h.betray", false, Nm(k), Nm(victim), "dip.type." + what);
            RealmCommands.NotifyAll("center", HeroId(k), V("dip.news.betray"), Nm(k), Nm(victim), "dip.type." + what);
            Log.W("RealmDiplomacy: BETRAYAL — " + Nm(k) + " broke its " + what + " with " + Nm(victim));
        }

        // ------------------------------------------------------------ events (RealmCore bus)
        static void Subscribe()
        {
            if (subscribed) return; subscribed = true;
            RealmCore.On("war", e =>
            {
                var a = KOf(e.A); var b = KOf(e.B); if (a == null || b == null) return;
                since[Pair(a.StringId, b.StringId)] = Today();
                taken.Remove(a.StringId + ">" + b.StringId); taken.Remove(b.StringId + ">" + a.StringId);
                AddGrudge(b.StringId, a.StringId, 10); AddTrust(a.StringId, b.StringId, -15);
                foreach (var t in treaties.Where(x => x.Type != "pact" && ((x.A == a.StringId && x.B == b.StringId) || (x.A == b.StringId && x.B == a.StringId)) && x.End > Today()).ToList())
                {
                    if (t.Type == "nap" || t.Type == "truce" || t.Type == "alliance") Betrayal(a, b, t.Type);
                    treaties.Remove(t);
                }
                Note(a.StringId, b.StringId, "dip.h.war", false, Nm(a), Nm(b));
                RealmCommands.NotifyAll("center", HeroId(a), V("dip.news.war"), Nm(a), Nm(b));
                // the allies of the attacked are called to arms
                foreach (var t in treaties.Where(x => x.Type == "alliance" && x.End > Today() && (x.A == b.StringId || x.B == b.StringId)).ToList())
                {
                    var ally = KOf(t.A == b.StringId ? t.B : t.A);
                    if (!Live(ally) || ally == a || AtWar(ally, a)) continue;
                    CallToArms(ally, b, a);
                }
                // secret pacts against b that now started: revealed
                foreach (var t in treaties.Where(x => x.Type == "pact" && x.Target == b.StringId && (x.A == a.StringId || x.B == a.StringId)).ToList())
                {
                    var other = KOf(t.A == a.StringId ? t.B : t.A);
                    if (t.Secret) { t.Secret = false; RealmCommands.NotifyAll("center", HeroId(a), V("dip.news.pactOut"), Nm(a), Nm(other), Nm(b)); AddGrudge(b.StringId, other == null ? "" : other.StringId, 25); }
                    if (other != null && AtWar(other, b)) treaties.Remove(t);
                    dirty = true;
                }
                dirty = true;
            });
            RealmCore.On("peace", e =>
            {
                var a = KOf(e.A); var b = KOf(e.B); if (a == null || b == null) return;
                since[Pair(a.StringId, b.StringId)] = Today();
                AddTreaty("truce", a.StringId, b.StringId, "", P("truceDays", 20), 0, false, "peace");
                Note(a.StringId, b.StringId, "dip.h.peace", false, Nm(a), Nm(b));
                RealmCommands.NotifyAll("center", HeroId(a), V("dip.news.peace"), Nm(a), Nm(b));
            });
            RealmCore.On("fiefOwner", e =>
            {
                try
                {
                    var s = Settlement.Find(e.A); if (s == null || !s.IsFortification) return;
                    var nc = Clan.All.FirstOrDefault(x => x.StringId == e.B); var oc = Clan.All.FirstOrDefault(x => x.StringId == e.C);
                    var nk = nc == null ? null : nc.Kingdom; var ok = oc == null ? null : oc.Kingdom;
                    if (nk == null || ok == null || nk == ok) return;
                    AddGrudge(ok.StringId, nk.StringId, s.IsTown ? 30 : 20);
                    int n; taken.TryGetValue(ok.StringId + ">" + nk.StringId, out n); taken[ok.StringId + ">" + nk.StringId] = n + 1;
                    Note(nk.StringId, ok.StringId, "dip.h.fief", false, Nm(nk), s.Name.ToString(), Nm(ok));
                }
                catch { }
            });
            RealmCore.On("heroKilled", e =>
            {
                try
                {
                    var v = Hero.Find(e.A); var kl = Hero.Find(e.B);
                    var vk = v == null || v.Clan == null ? null : v.Clan.Kingdom; var kk = kl == null || kl.Clan == null ? null : kl.Clan.Kingdom;
                    if (vk != null && kk != null && vk != kk) { AddGrudge(vk.StringId, kk.StringId, v.Clan.Leader == v ? 18 : 10); Note(kk.StringId, vk.StringId, "dip.h.kill", false, kl.Name.ToString(), v.Name.ToString()); }
                }
                catch { }
            });
            RealmCore.On("villageLooted", e =>
            {
                try
                {
                    var s = Settlement.Find(e.A); var vk = s == null ? null : s.MapFaction as Kingdom; if (vk == null) return;
                    var at = s.GetPosition2D;
                    var raider = TaleWorlds.CampaignSystem.Party.MobileParty.All.Where(p => p != null && p.IsActive && p.IsLordParty && p.MapFaction is Kingdom && p.MapFaction != vk && p.GetPosition2D.Distance(at) < 4f).OrderBy(p => p.GetPosition2D.Distance(at)).FirstOrDefault();
                    if (raider != null) AddGrudge(vk.StringId, raider.MapFaction.StringId, 3);
                }
                catch { }
            });
            RealmCore.On("day", e => { try { Daily(); } catch (Exception x) { Log.W("RealmDiplomacy daily: " + (x.InnerException ?? x).Message); } });
        }

        // ------------------------------------------------------------ allies
        static void CallToArms(Kingdom ally, Kingdom friend, Kingdom enemy)
        {
            if (PlayerKing(ally))
            {
                var id = NewProp("arms", friend.StringId, ally.StringId, enemy.StringId, 0, 0, false, "ai", "");
                ToCourt(ally, "ask", friend, V("dip.l.arms"), new object[] { Nm(friend), Nm(enemy) },
                    RealmCommands.Ask("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", true } }),
                    RealmCommands.Ask("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", false } }));
                return;
            }
            double t = Trust(ally.StringId, friend.StringId);
            if (t >= P("allyAnswerTrust", 0) && Wars(ally) < (int)P("maxWars", 3) + 1)
            {
                if (HasPlayerClans(ally)) StartVote(ally, "war", enemy, ally.Leader, "ai:ally", "", 0, 0, "");
                else DoWar(ally, enemy, "ai:ally of " + Nm(friend));
                AddTrust(ally.StringId, friend.StringId, 10);
                ToCourt(friend, "letter", ally, V("dip.l.armsYes"), new object[] { Nm(ally), Nm(enemy) }, null, null);
            }
            else
            {
                AddTrust(ally.StringId, friend.StringId, -20);
                ToCourt(friend, "letter", ally, V("dip.l.armsNo"), new object[] { Nm(ally), Nm(enemy) }, null, null);
                treaties.RemoveAll(x => x.Type == "alliance" && ((x.A == ally.StringId && x.B == friend.StringId) || (x.B == ally.StringId && x.A == friend.StringId)));
                Note(ally.StringId, friend.StringId, "dip.h.armsNo", false, Nm(ally), Nm(friend), Nm(enemy));
            }
        }

        // ------------------------------------------------------------ proposals
        static string NewProp(string type, string from, string to, string target, double days, double gold, bool secret, string by, string peace)
        {
            var p = new Prop { Id = "p" + (++seq).ToString(IC) + (DateTime.UtcNow.Ticks % 10000).ToString(IC), Type = type, From = from, To = to, Target = target ?? "", Days = days, Gold = gold, Secret = secret, By = by ?? "", Peace = peace ?? "", Expires = DateTime.UtcNow.AddMinutes(P("offerMinutes", 8)) };
            props.RemoveAll(x => x.From == from && x.To == to && x.Type == type);
            props.Add(p); dirty = true;
            return p.Id;
        }
        // AI kingdom k answers an offer of type from o (true = yes)
        static bool AiAccepts(Kingdom k, Kingdom o, string type, double gold, string target, out string why)
        {
            why = "dip.why.no";
            double t = Trust(k.StringId, o.StringId), g = Grudge(k.StringId, o.StringId), ratio = Str(k) / Str(o);
            var pe = PersOf(k);
            double r = rnd.NextDouble() * 20 - 10;
            switch (type)
            {
                case "trade":
                    if (AtWar(k, o)) { why = "dip.why.war"; return false; }
                    if (g > 40) { why = "dip.why.grudge"; return false; }
                    return t + r + pe.Honor * 5 >= -5;
                case "nap":
                    if (AtWar(k, o)) { why = "dip.why.war"; return false; }
                    if (WarScore(k, o) > P("warAt", 45) - 10) { why = "dip.why.plans"; return false; }
                    return t + r + (Wars(k) > 0 ? 15 : 0) - g * 0.3 >= 0;
                case "alliance":
                    if (AtWar(k, o)) { why = "dip.why.war"; return false; }
                    if (t < 10 && !Kingdom.All.Any(e => Live(e) && AtWar(k, e) && AtWar(o, e))) { why = "dip.why.trust"; return false; }
                    return t + r + (Kingdom.All.Any(e => Live(e) && AtWar(k, e) && AtWar(o, e)) ? 25 : 0) - g * 0.5 >= 15;
                case "pact":
                    {
                        var tk = KOf(target);
                        if (!Live(tk) || tk == k) { why = "dip.why.target"; return false; }
                        if (Blocking(k.StringId, tk.StringId)) { why = "dip.why.treaty"; return false; }
                        if (Wars(k) >= (int)P("maxWars", 3)) { why = "dip.why.busy"; return false; }
                        return WarScore(k, tk) + r + pe.Cunning * 8 + t * 0.3 >= P("warAt", 45) - 20;
                    }
                case "tribute":   // o asks k to pay
                    if (ratio > 0.7) { why = "dip.why.strong"; return false; }
                    return WarScore(o, k) > 20 && rnd.NextDouble() < 0.7 - ratio * 0.5 && gold <= Math.Max(300, Str(k) / 20);
                case "pay":       // o offers to pay k (for peace or friendship)
                    AddTrust(k.StringId, o.StringId, 3);
                    return true;
            }
            return false;
        }
        static void Conclude(Prop p)
        {
            var a = KOf(p.From); var b = KOf(p.To);
            if (!Live(a) || !Live(b)) return;
            double days = p.Days > 0 ? p.Days : P("treatyDays", 40);
            switch (p.Type)
            {
                case "trade": case "nap": case "alliance":
                    AddTreaty(p.Type, a.StringId, b.StringId, "", days, 0, p.Secret, p.By); AddTrust(a.StringId, b.StringId, p.Type == "alliance" ? 15 : 8); break;
                case "pact":
                    AddTreaty("pact", a.StringId, b.StringId, p.Target, Math.Min(days, P("pactDays", 15)), 0, true, p.By); AddTrust(a.StringId, b.StringId, 10); break;
                case "tribute": AddTreaty("tribute", b.StringId, a.StringId, "", days, p.Gold, p.Secret, p.By); break;   // b pays a
                case "pay": AddTreaty("tribute", a.StringId, b.StringId, "", days, p.Gold, p.Secret, p.By); AddTrust(a.StringId, b.StringId, 5); break; // a pays b
                case "peace": DoPeace(a, b, p.Peace, p.Gold, p.Days, p.By); break;
                case "arms": break;
            }
        }

        // ------------------------------------------------------------ votes
        static bool HasPlayerClans(Kingdom k) { return k.Clans.Any(c => c != null && !c.IsEliminated && c != k.RulingClan && !c.IsUnderMercenaryService && c.Leader != null && GameRules.IsPlayer(c.Leader)); }
        static int Loyal(Clan c) { var s = RealmCore.ClanState(c.StringId); return s == null ? 50 : s.Loyalty; }
        static string StartVote(Kingdom k, string what, Kingdom other, Hero by, string issuer, string propId, double gold, double days, string payer)
        {
            var v = new Vote { Id = "v" + (++seq).ToString(IC) + (DateTime.UtcNow.Ticks % 10000).ToString(IC), Kingdom = k.StringId, What = what, Other = other.StringId, By = by == null ? "" : by.StringId,
                Prop = propId ?? "", Gold = gold, Days = days, Payer = payer ?? "", Ends = DateTime.UtcNow.AddSeconds(P("voteSeconds", 90)) };
            int secs = (int)P("voteSeconds", 90);
            foreach (var c in k.Clans.ToList())
            {
                if (c == null || c.IsEliminated || c.IsUnderMercenaryService || c.Leader == null || !c.Leader.IsAlive) continue;
                double w = c.Tier + 1;
                if (c == k.RulingClan) { w *= 2; v.Yes[c.StringId] = w; continue; }   // the king stands by his own decision
                if (GameRules.IsPlayer(c.Leader))
                {
                    var cid = AdminHost.ControllerOfHero(c.Leader);
                    if (cid.Length == 0) continue;   // offline: no vote
                    v.Asked.Add(c.StringId);
                    RealmCommands.NoticeEx(cid, "ask", by == null ? "" : by.StringId, "dip.vote.ask", new object[] { by == null ? Nm(k) : by.Name.ToString(), "dip.what." + what, Nm(other), secs.ToString(IC) },
                        RealmCommands.Ask("realm.vote", new Dictionary<string, object> { { "id", v.Id }, { "yes", true } }),
                        RealmCommands.Ask("realm.vote", new Dictionary<string, object> { { "id", v.Id }, { "yes", false } }));
                    continue;
                }
                double s = (what == "war" ? WarScore(k, other) - P("warAt", 45) : PeaceScore(k, other) - P("peaceAt", 40)) * 0.5
                    + (Loyal(c) - 50) * 0.6 + rnd.NextDouble() * 30 - 15 + 10;
                try { s += CharacterRelationManager.GetHeroRelation(c.Leader, k.Leader) * 0.3; } catch { }
                (s >= 0 ? v.Yes : v.No)[c.StringId] = w;
            }
            votes.Add(v); dirty = true; nVotes++;
            RealmCommands.NotifyKingdomEx(k, "center", v.By, "dip.vote.open", by == null ? Nm(k) : by.Name.ToString(), "dip.what." + what, Nm(other), secs.ToString(IC));
            if (v.Asked.Count == 0) Resolve(v);
            return v.Id;
        }
        static void Resolve(Vote v)
        {
            if (v.Done) return; v.Done = true; votes.Remove(v); dirty = true;
            var k = KOf(v.Kingdom); var o = KOf(v.Other);
            double yes = v.Yes.Values.Sum(), no = v.No.Values.Sum();
            bool pass = yes >= no;
            Log.W("RealmDiplomacy: vote in " + Nm(k) + " — " + v.What + " " + Nm(o) + ": yes " + yes + " / no " + no + " -> " + (pass ? "PASSED" : "failed"));
            if (k == null || o == null) return;
            RealmCommands.NotifyKingdomEx(k, "center", v.By, pass ? "dip.vote.passed" : "dip.vote.failed", "dip.what." + v.What, Nm(o), ((int)yes).ToString(IC), ((int)no).ToString(IC));
            Note(k.StringId, o.StringId, pass ? "dip.h.votePass" : "dip.h.voteFail", false, Nm(k), "dip.what." + v.What, Nm(o), ((int)yes).ToString(IC), ((int)no).ToString(IC));
            if (!pass)
            {
                if (v.What == "accept") { var p = props.FirstOrDefault(x => x.Id == v.Prop); if (p != null) { props.Remove(p); AnswerTo(p, false, "dip.why.vote"); } }
                return;
            }
            if (v.What == "war") DoWar(k, o, "vote");
            else if (v.What == "peace") DoPeace(k, o, v.Payer, v.Gold, v.Days, "vote");
            else if (v.What == "accept") { var p = props.FirstOrDefault(x => x.Id == v.Prop); if (p != null) { props.Remove(p); Conclude(p); AnswerTo(p, true, ""); } }
        }
        static void AnswerTo(Prop p, bool yes, string why)
        {
            var from = KOf(p.From); var to = KOf(p.To);
            if (from == null || to == null) return;
            ToCourt(from, "letter", to, V(yes ? "dip.l.yes" : "dip.l.no"), new object[] { Nm(to), "dip.type." + p.Type, why.Length > 0 ? why : "dip.why.no" }, null, null);
            if (!yes && p.Type != "tribute") AddGrudge(from.StringId, to.StringId, 3);
            if (!yes && p.Type == "tribute") { AddGrudge(from.StringId, to.StringId, 20); }
        }

        // ------------------------------------------------------------ daily
        static void Daily()
        {
            if (R() == null) return;
            var today = Today();
            foreach (var k in grudge.Keys.ToList()) { grudge[k] *= 1 - P("forgetPercent", 1.5) / 100.0; if (grudge[k] < 0.5) grudge.Remove(k); }
            foreach (var k in trust.Keys.ToList()) trust[k] *= 0.995;
            // treaties: effects and ends
            foreach (var t in treaties.ToList())
            {
                var a = KOf(t.A); var b = KOf(t.B);
                if (!Live(a) || !Live(b)) { treaties.Remove(t); continue; }
                if (t.End <= today)
                {
                    treaties.Remove(t);
                    if (t.Type != "truce" && t.Type != "pact") { ToCourt(a, "center", b, "dip.ended", new object[] { "dip.type." + t.Type, Nm(b) }, null, null); ToCourt(b, "center", a, "dip.ended", new object[] { "dip.type." + t.Type, Nm(a) }, null, null); }
                    if (t.Type == "pact" && !(AtWar(a, KOf(t.Target)) && AtWar(b, KOf(t.Target))))
                    {   // one of them did not keep the secret pact
                        var tk = KOf(t.Target);
                        if (tk != null) { if (!AtWar(a, tk)) AddTrust(a.StringId, b.StringId, -25); if (!AtWar(b, tk)) AddTrust(a.StringId, b.StringId, -25); }
                    }
                    continue;
                }
                var ka = RealmCore.Kingdom(t.A); var kb = RealmCore.Kingdom(t.B);
                if (t.Type == "trade" && ka != null && kb != null)
                {
                    double g = P("tradeGold", 150);
                    ka.Treasury += g * Math.Min(8, b.Fiefs.Count(f => f != null && f.IsTown)); kb.Treasury += g * Math.Min(8, a.Fiefs.Count(f => f != null && f.IsTown));
                    AddTrust(t.A, t.B, 0.6); RealmCore.MarkDirty();
                }
                else if ((t.Type == "nap" || t.Type == "alliance") ) AddTrust(t.A, t.B, 0.4);
                else if (t.Type == "tribute" && ka != null && kb != null)
                {   // A pays B
                    double pay = Math.Min(t.Gold, Math.Max(0, ka.Treasury));
                    ka.Treasury -= pay; kb.Treasury += pay; RealmCore.MarkDirty();
                    if (pay < t.Gold * 0.5) { AddGrudge(t.B, t.A, 4); if (pay <= 0) ToCourt(b, "center", a, "dip.tributeMissed", new object[] { Nm(a) }, null, null); }
                }
            }
            Spies();
            props.RemoveAll(x => DateTime.UtcNow > x.Expires);
            if (PB("aiBrain", true)) foreach (var k in Kingdom.All.Where(x => Live(x) && !PlayerKing(x)).OrderBy(x => rnd.Next()).ToList())
                {
                    try { if (rnd.NextDouble() * 100 < P("actChance", 35)) Brain(k); } catch (Exception e) { Log.W("RealmDiplomacy brain " + Nm(k) + ": " + (e.InnerException ?? e).Message); }
                }
            dirty = true;
        }
        static void Spies()
        {
            foreach (var k in Kingdom.All.Where(Live).ToList())
            {
                var ks = RealmCore.Kingdom(k.StringId); string sid;
                if (ks == null || ks.Offices == null || !ks.Offices.TryGetValue("spymaster", out sid)) continue;
                var spy = Hero.Find(sid); if (spy == null || !spy.IsAlive || spy.IsPrisoner) continue;
                int rog = 0; try { rog = spy.GetSkillValue(TaleWorlds.Core.DefaultSkills.Roguery); } catch { }
                double chance = P("spyChance", 10) + rog / 30.0;
                if (rnd.NextDouble() * 100 >= chance) continue;
                HashSet<string> known; if (!spied.TryGetValue(k.StringId, out known)) { known = new HashSet<string>(StringComparer.Ordinal); spied[k.StringId] = known; }
                var secret = treaties.Where(t => t.Secret && t.A != k.StringId && t.B != k.StringId && !known.Contains(t.Id)).OrderBy(t => t.Target == k.StringId ? 0 : 1).ThenBy(x => rnd.Next()).FirstOrDefault();
                if (secret == null) continue;
                known.Add(secret.Id); nSpied++; dirty = true;
                ToCourt(k, "letter", null, "dip.l.spied", new object[] { spy.Name.ToString(), "dip.type." + secret.Type, NmId(secret.A), NmId(secret.B), secret.Target.Length > 0 ? NmId(secret.Target) : "—" }, null, null);
                if (secret.Target == k.StringId) { AddGrudge(k.StringId, secret.A, 25); AddGrudge(k.StringId, secret.B, 25); }
                Note(k.StringId, secret.A, "dip.h.spied", true, Nm(k), NmId(secret.A), NmId(secret.B), "dip.type." + secret.Type);
                Log.W("RealmDiplomacy: " + Nm(k) + "'s spymaster uncovered the secret " + secret.Type + " " + NmId(secret.A) + " / " + NmId(secret.B));
            }
        }

        // ------------------------------------------------------------ the AI brain (one AI kingdom, one act a day at most)
        static void Brain(Kingdom k)
        {
            var pe = PersOf(k);
            var others = Kingdom.All.Where(o => Live(o) && o != k).ToList();
            if (others.Count == 0) return;
            double warAt = P("warAt", 45), peaceAt = P("peaceAt", 40), minWar = P("minWarDays", 20), minPeace = P("minPeaceDays", 20);
            // 1. peace where the war has gone on long enough and costs too much
            foreach (var o in others.Where(o => AtWar(k, o)).OrderByDescending(o => PeaceScore(k, o)))
            {
                if (Since(k.StringId, o.StringId) < minWar) continue;
                double ps = PeaceScore(k, o) + rnd.NextDouble() * 16 - 8;
                if (ps < peaceAt) continue;
                // terms: the side that is losing pays
                double ratio = Str(k) / Str(o); int lost; taken.TryGetValue(k.StringId + ">" + o.StringId, out lost); int won; taken.TryGetValue(o.StringId + ">" + k.StringId, out won);
                string payer = ""; double gold = 0, days = P("tributeDays", 20);
                if (ratio < 0.8 || lost > won) { payer = k.StringId; gold = Math.Round(Math.Max(200, Math.Min(3000, 300 / Math.Max(0.2, ratio))) / 50) * 50; }
                else if (ratio > 1.3 && won > lost) { payer = o.StringId; gold = Math.Round(Math.Max(200, Math.Min(3000, 300 * ratio)) / 50) * 50; }
                if (PlayerKing(o))
                {
                    if (LetterSent(k, o, "peace", 3)) continue;
                    var id = NewProp("peace", k.StringId, o.StringId, "", days, gold, false, "ai", payer);
                    var key = payer == "" ? "dip.l.peace" : payer == k.StringId ? "dip.l.peaceWePay" : "dip.l.peaceYouPay";
                    ToCourt(o, "ask", k, V(key), new object[] { k.Leader.Name.ToString(), Nm(k), ((int)gold).ToString(IC), ((int)days).ToString(IC) },
                        RealmCommands.Ask("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", true } }),
                        RealmCommands.Ask("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", false } }));
                    return;
                }
                double theirs = PeaceScore(o, k) + (payer == k.StringId ? 15 : payer == o.StringId ? -15 : 0) + 10;
                if (theirs < peaceAt - 15) continue;
                if (HasPlayerClans(k)) StartVote(k, "peace", o, k.Leader, "ai", "", gold, days, payer);
                else if (HasPlayerClans(o)) StartVote(o, "peace", k, o.Leader, "ai", "", gold, days, payer);
                else DoPeace(k, o, payer, gold, days, "ai");
                return;
            }
            // 2. secret pacts that are due: strike
            foreach (var t in treaties.Where(x => x.Type == "pact" && (x.A == k.StringId || x.B == k.StringId) && x.End > Today()).ToList())
            {
                var tk = KOf(t.Target); var partner = KOf(t.A == k.StringId ? t.B : t.A);
                if (!Live(tk) || AtWar(k, tk) || Blocking(k.StringId, tk.StringId)) continue;
                if ((partner != null && AtWar(partner, tk)) || rnd.NextDouble() < 0.35)
                {
                    if (HasPlayerClans(k)) StartVote(k, "war", tk, k.Leader, "ai:pact", "", 0, 0, "");
                    else DoWar(k, tk, "ai:secret pact with " + Nm(partner));
                    return;
                }
            }
            // 3. war
            if (Wars(k) < (int)P("maxWars", 3))
            {
                Kingdom best = null; double bestS = double.MinValue;
                foreach (var o in others)
                {
                    if (AtWar(k, o) || Blocking(k.StringId, o.StringId) || Since(k.StringId, o.StringId) < minPeace) continue;
                    if (PlayerKing(o) && !PB("aiWarOnPlayers", true)) continue;
                    var s = WarScore(k, o) + rnd.NextDouble() * 20 - 10;
                    if (s > bestS) { bestS = s; best = o; }
                }
                if (best != null && bestS >= warAt)
                {
                    if (PlayerKing(best) && !LetterSent(k, best, "threat", 6) && Grudge(k.StringId, best.StringId) >= 20)
                    {   // a warning first
                        ToCourt(best, "letter", k, V("dip.l.threat"), new object[] { k.Leader.Name.ToString(), Nm(k), Nm(best) }, null, null);
                        return;
                    }
                    if (HasPlayerClans(k)) StartVote(k, "war", best, k.Leader, "ai", "", 0, 0, "");
                    else DoWar(k, best, "ai (score " + (int)bestS + ")");
                    return;
                }
            }
            // 4. treaties and letters
            var roll = rnd.NextDouble();
            var near = others.Where(o => !AtWar(k, o) && Gap(k, o) < P("borderDistance", 75) * 2).OrderBy(o => rnd.Next()).ToList();
            foreach (var o in near)
            {
                double t = Trust(k.StringId, o.StringId);
                if (!Has("trade", k.StringId, o.StringId) && t >= -5 && Grudge(k.StringId, o.StringId) < 30 && roll < 0.35) { Offer(k, o, "trade", P("treatyDays", 40), 0, "", false); return; }
                if (!Has("nap", k.StringId, o.StringId) && Wars(k) > 0 && Str(o) > Str(k) * 0.8 && roll < 0.55) { Offer(k, o, "nap", P("treatyDays", 40), 0, "", false); return; }
                var common = others.FirstOrDefault(e => e != o && AtWar(k, e) && AtWar(o, e));
                if (!Has("alliance", k.StringId, o.StringId) && common != null && t >= 0 && roll < 0.7) { Offer(k, o, "alliance", P("treatyDays", 40), 0, "", false); return; }
                if (pe.Cunning > 0 || pe.Aggr > 0.6)
                {
                    var rival = others.Where(r => r != o && !AtWar(k, r) && !AtWar(o, r) && Neighbour(k, r) && Neighbour(o, r) && !Blocking(k.StringId, r.StringId))
                        .OrderByDescending(r => Grudge(k.StringId, r.StringId) + Grudge(o.StringId, r.StringId)).FirstOrDefault();
                    if (rival != null && Grudge(k.StringId, rival.StringId) + Grudge(o.StringId, rival.StringId) >= 25 && roll < 0.85 && !treaties.Any(x => x.Type == "pact" && (x.A == k.StringId || x.B == k.StringId)))
                    { Offer(k, o, "pact", P("pactDays", 15), 0, rival.StringId, true); return; }
                }
                if (Str(k) > Str(o) * 2 && Neighbour(k, o) && pe.Aggr > 0.5 && !Has("tribute", o.StringId, k.StringId) && roll > 0.85)
                { Offer(k, o, "tribute", P("tributeDays", 20), Math.Round(Math.Min(2000, Math.Max(300, Str(o) / 25)) / 50) * 50, "", false); return; }
                if (PlayerKing(o) && Grudge(k.StringId, o.StringId) >= 35 && !LetterSent(k, o, "threat", 6)) { ToCourt(o, "letter", k, V("dip.l.threat"), new object[] { k.Leader.Name.ToString(), Nm(k), Nm(o) }, null, null); return; }
                if (PlayerKing(o) && t >= 30 && !LetterSent(k, o, "praise", 15)) { ToCourt(o, "letter", k, V("dip.l.praise"), new object[] { k.Leader.Name.ToString(), Nm(k), Nm(o) }, null, null); return; }
            }
        }
        static bool LetterSent(Kingdom k, Kingdom o, string kind, double days)
        {
            double d; var key = k.StringId + ">" + o.StringId + "|" + kind;
            if (lastLetter.TryGetValue(key, out d) && Today() - d < days) return true;
            lastLetter[key] = Today(); dirty = true; return false;
        }
        // k offers o a treaty (AI or player)
        static Res Offer(Kingdom k, Kingdom o, string type, double days, double gold, string target, bool secret)
        {
            if (PlayerKing(o))
            {
                if (LetterSent(k, o, "offer:" + type, 4)) return Res.N("dip.wait");
                var id = NewProp(type, k.StringId, o.StringId, target, days, gold, secret, PlayerKing(k) ? "player" : "ai", "");
                ToCourt(o, "ask", k, V("dip.l.offer." + type), new object[] { k.Leader.Name.ToString(), Nm(k), ((int)days).ToString(IC), ((int)gold).ToString(IC), NmId(target) },
                    RealmCommands.Ask("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", true } }),
                    RealmCommands.Ask("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", false } }));
                return Res.Y("dip.sent", "dip.type." + type, Nm(o));
            }
            string why;
            var p = new Prop { Id = "x", Type = type, From = k.StringId, To = o.StringId, Target = target ?? "", Days = days, Gold = gold, Secret = secret, By = PlayerKing(k) ? "player" : "ai" };
            if (AiAccepts(o, k, type, gold, target, out why))
            {
                Conclude(p);
                if (PlayerKing(k)) ToCourt(k, "letter", o, V("dip.l.yes"), new object[] { Nm(o), "dip.type." + type, "" }, null, null);
                return Res.Y("dip.accepted", Nm(o), "dip.type." + type);
            }
            if (type == "tribute") AddGrudge(k.StringId, o.StringId, 15);
            Note(o.StringId, k.StringId, "dip.h.refused", secret, Nm(o), Nm(k), "dip.type." + type);
            return Res.N("dip.refused", Nm(o), "dip.type." + type, why);
        }

        // ------------------------------------------------------------ orders
        static Kingdom Other(Ctx c) { var o = KOf(c.S("k")); return Live(o) && o != c.Kingdom ? o : null; }
        public static Res DeclareWar(Ctx c)
        {
            if (R() == null) return RealmPolitics.DeclareWar(c);
            var o = Other(c); if (o == null) return Res.N("cmd.badarg", c.S("k"));
            if (AtWar(c.Kingdom, o)) return Res.N("pol.atWar", Nm(o));
            int wars = Wars(c.Kingdom);
            var pr = GameRules.Active("realmPolitics");
            if (wars >= (int)(pr == null ? 3 : Mj.N(pr, "maxWars", 3))) return Res.N("pol.manyWars", wars.ToString(IC));
            var tr = treaties.FirstOrDefault(x => (x.Type == "nap" || x.Type == "truce" || x.Type == "alliance") && x.End > Today() && ((x.A == c.Kingdom.StringId && x.B == o.StringId) || (x.B == c.Kingdom.StringId && x.A == o.StringId)));
            if (tr != null && c.S("break") != "1" && !Mj.B(c.Args, "break", false)) return Res.N("dip.treatyStops", "dip.type." + tr.Type, Nm(o), ((int)Math.Ceiling(tr.End - Today())).ToString(IC));
            return VoteOrForce(c, "war", o, "", 0, 0);
        }
        static Res VoteOrForce(Ctx c, string what, Kingdom o, string payer, double gold, double days)
        {
            bool force = c.S("force") == "1" || Mj.B(c.Args, "force", false) || c.Owner;
            if (force && !c.Owner)
            {
                double cost = P("forceInfluence", 300);
                if (c.Clan == null || c.Clan.Influence < cost) return Res.N("dip.noInfluence", ((int)cost).ToString(IC), c.Clan == null ? "0" : ((int)c.Clan.Influence).ToString(IC));
                ChangeClanInfluenceAction.Apply(c.Clan, -(float)cost);
            }
            if (!force && PB("votes", true) && c.Kingdom.Clans.Count(x => x != null && !x.IsEliminated && !x.IsUnderMercenaryService) > 1)
            {
                StartVote(c.Kingdom, what, o, c.Hero, c.Issuer, "", gold, days, payer);
                return Res.Y("dip.voteStarted", "dip.what." + what, Nm(o), ((int)P("voteSeconds", 90)).ToString(IC));
            }
            if (what == "war") { DoWar(c.Kingdom, o, c.Issuer); return AtWar(c.Kingdom, o) ? Res.Y("pol.war", Nm(o)) : Res.N("cmd.error"); }
            DoPeace(c.Kingdom, o, payer, gold, days, c.Issuer);
            return !AtWar(c.Kingdom, o) ? Res.Y("pol.peace", Nm(o)) : Res.N("cmd.error");
        }
        // peace: the enemy must agree (AI: by its own interest; a player king: a window), then our kingdom votes
        public static Res MakePeace(Ctx c)
        {
            if (R() == null) return RealmPolitics.MakePeace(c);
            var o = Other(c); if (o == null || !AtWar(c.Kingdom, o)) return Res.N("cmd.badarg", c.S("k"));
            var pay = c.S("pay");   // "we" | "they" | ""
            double gold = Math.Max(0, Math.Min(P("maxTribute", 5000), c.N("gold", 0))), days = Math.Max(5, Math.Min(60, c.N("days", P("tributeDays", 20))));
            string payer = pay == "we" && gold > 0 ? c.Kingdom.StringId : pay == "they" && gold > 0 ? o.StringId : "";
            if (payer == "") gold = 0;
            if (c.Owner) { DoPeace(c.Kingdom, o, payer, gold, days, "owner"); return Res.Y("pol.peace", Nm(o)); }
            if (PlayerKing(o))
            {
                var id = NewProp("peace", c.Kingdom.StringId, o.StringId, "", days, gold, false, "player", payer);
                var key = payer == "" ? "dip.l.peace" : payer == c.Kingdom.StringId ? "dip.l.peaceWePay" : "dip.l.peaceYouPay";
                ToCourt(o, "ask", c.Kingdom, V(key), new object[] { c.Hero.Name.ToString(), Nm(c.Kingdom), ((int)gold).ToString(IC), ((int)days).ToString(IC) },
                    RealmCommands.Ask("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", true } }),
                    RealmCommands.Ask("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", false } }));
                return Res.Y("dip.sent", "dip.type.peace", Nm(o));
            }
            if (Since(c.Kingdom.StringId, o.StringId) < P("minWarDays", 20) * 0.5 && payer != c.Kingdom.StringId) return Res.N("dip.tooSoon", Nm(o), ((int)Since(c.Kingdom.StringId, o.StringId)).ToString(IC));
            double theirs = PeaceScore(o, c.Kingdom) + (payer == c.Kingdom.StringId ? 10 + gold / 100.0 : payer == o.StringId ? -20 - gold / 100.0 : 0) + rnd.NextDouble() * 10;
            if (theirs < P("peaceAt", 40) - 20) { Note(o.StringId, c.Kingdom.StringId, "dip.h.refused", false, Nm(o), Nm(c.Kingdom), "dip.type.peace"); return Res.N("dip.refused", Nm(o), "dip.type.peace", "dip.why.winning"); }
            return VoteOrForce(c, "peace", o, payer, gold, days);
        }
        public static Res Propose(Ctx c)
        {
            if (R() == null) return Res.N("cmd.off");
            var o = Other(c); if (o == null) return Res.N("cmd.badarg", c.S("k"));
            var type = c.S("type"); if (Array.IndexOf(Types, type) < 0) return Res.N("cmd.badarg", type);
            double days = Math.Max(5, Math.Min(120, c.N("days", P("treatyDays", 40)))), gold = Math.Max(0, Math.Min(P("maxTribute", 5000), c.N("gold", 0)));
            if ((type == "tribute" || type == "pay") && gold < 50) return Res.N("cmd.badarg", gold.ToString(IC));
            if (type != "pay" && type != "tribute" && AtWar(c.Kingdom, o)) return Res.N("dip.why.war");
            var target = c.S("target");
            if (type == "pact")
            {
                var tk = KOf(target);
                if (!Live(tk) || tk == c.Kingdom || tk == o) return Res.N("cmd.badarg", target);
                if (Blocking(c.Kingdom.StringId, tk.StringId)) return Res.N("dip.why.treaty");
            }
            if (Has(type == "pay" ? "tribute" : type, c.Kingdom.StringId, o.StringId) && type != "tribute" && type != "pay") return Res.N("dip.already", "dip.type." + type, Nm(o));
            bool secret = c.S("secret") == "1" || Mj.B(c.Args, "secret", false) || type == "pact";
            return Offer(c.Kingdom, o, type, days, gold, target, secret);
        }
        public static Res Answer(Ctx c)
        {
            if (R() == null) return Res.N("cmd.off");
            var p = props.FirstOrDefault(x => x.Id == c.S("id") && x.To == c.Kingdom.StringId);
            if (p == null) return Res.N("dip.gone");
            bool yes = Mj.B(c.Args, "yes", false) || c.S("yes") == "1" || c.S("yes") == "true";
            var from = KOf(p.From);
            if (!Live(from)) { props.Remove(p); return Res.N("dip.gone"); }
            if (p.Type == "arms")
            {
                props.Remove(p);
                var enemy = KOf(p.Target);
                if (!yes) { AddTrust(c.Kingdom.StringId, p.From, -20); treaties.RemoveAll(x => x.Type == "alliance" && ((x.A == p.From && x.B == c.Kingdom.StringId) || (x.B == p.From && x.A == c.Kingdom.StringId))); AnswerTo(p, false, "dip.why.no"); return Res.Y("dip.answered.no"); }
                if (!Live(enemy) || AtWar(c.Kingdom, enemy)) return Res.Y("dip.answered.yes");
                AddTrust(c.Kingdom.StringId, p.From, 10);
                return VoteOrForce(c, "war", enemy, "", 0, 0);
            }
            if (!yes) { props.Remove(p); AnswerTo(p, false, "dip.why.no"); Note(c.Kingdom.StringId, p.From, "dip.h.refused", p.Secret, Nm(c.Kingdom), Nm(from), "dip.type." + p.Type); return Res.Y("dip.answered.no"); }
            if (p.Type == "peace")
            {
                if (!AtWar(c.Kingdom, from)) { props.Remove(p); return Res.N("dip.gone"); }
                if (PB("votes", true) && c.Kingdom.Clans.Count(x => x != null && !x.IsEliminated && !x.IsUnderMercenaryService) > 1)
                {
                    StartVote(c.Kingdom, "accept", from, c.Hero, c.Issuer, p.Id, 0, 0, "");
                    return Res.Y("dip.voteStarted", "dip.what.accept", Nm(from), ((int)P("voteSeconds", 90)).ToString(IC));
                }
            }
            props.Remove(p); Conclude(p); AnswerTo(p, true, "");
            return Res.Y("dip.answered.yes");
        }
        public static Res CancelTreaty(Ctx c)
        {
            if (R() == null) return Res.N("cmd.off");
            var t = treaties.FirstOrDefault(x => x.Id == c.S("id") && (x.A == c.Kingdom.StringId || x.B == c.Kingdom.StringId));
            if (t == null || t.Type == "truce") return Res.N("dip.gone");
            var other = KOf(t.A == c.Kingdom.StringId ? t.B : t.A);
            treaties.Remove(t); dirty = true;
            if (t.Type == "nap" || t.Type == "alliance" || (t.Type == "tribute" && t.A == c.Kingdom.StringId) || t.Type == "pact")
            {
                if (other != null) { AddGrudge(other.StringId, c.Kingdom.StringId, t.Type == "tribute" ? 30 : 25); AddTrust(c.Kingdom.StringId, other.StringId, -20); }
            }
            else if (other != null) AddTrust(c.Kingdom.StringId, other.StringId, -5);
            if (other != null) ToCourt(other, "letter", c.Kingdom, "dip.l.cancelled", new object[] { Nm(c.Kingdom), "dip.type." + t.Type }, null, null);
            Note(c.Kingdom.StringId, other == null ? "" : other.StringId, "dip.h.cancel", t.Secret, Nm(c.Kingdom), "dip.type." + t.Type, Nm(other));
            return Res.Y("dip.cancelled", "dip.type." + t.Type, Nm(other));
        }
        // a letter from our king to another king: threat / praise / warn / insult (the AI answers, the grudge / trust move)
        public static Res Letter(Ctx c)
        {
            if (R() == null) return Res.N("cmd.off");
            var o = Other(c); if (o == null) return Res.N("cmd.badarg", c.S("k"));
            var kind = c.S("kind"); if (kind != "threat" && kind != "praise" && kind != "warn" && kind != "insult") return Res.N("cmd.badarg", kind);
            if (LetterSent(c.Kingdom, o, "p:" + kind, P("letterDays", 2))) return Res.N("dip.wait");
            ToCourt(o, "letter", c.Kingdom, V("dip.l." + kind), new object[] { c.Hero.Name.ToString(), Nm(c.Kingdom), Nm(o) }, null, null);
            if (kind == "insult") AddGrudge(o.StringId, c.Kingdom.StringId, 10);
            else if (kind == "threat") { AddGrudge(o.StringId, c.Kingdom.StringId, 5); AddTrust(c.Kingdom.StringId, o.StringId, -3); }
            else if (kind == "praise") AddTrust(c.Kingdom.StringId, o.StringId, 3);
            Note(c.Kingdom.StringId, o.StringId, "dip.h.letter", false, Nm(c.Kingdom), Nm(o), "dip.lk." + kind);
            if (!PlayerKing(o))
            {   // the AI king answers
                string ans = kind == "praise" ? (Trust(o.StringId, c.Kingdom.StringId) >= 0 ? "dip.l.praise" : "dip.l.warn")
                    : (Str(o) > Str(c.Kingdom) * 1.2 || PersOf(o).Aggr > 0.6 ? "dip.l.threat" : "dip.l.warn");
                ToCourt(c.Kingdom, "letter", o, V(ans), new object[] { o.Leader.Name.ToString(), Nm(o), Nm(c.Kingdom) }, null, null);
            }
            return Res.Y("dip.letterSent", Nm(o));
        }
        public static Res CastVote(Ctx c)
        {
            var v = votes.FirstOrDefault(x => x.Id == c.S("id") && x.Kingdom == c.Kingdom.StringId);
            if (v == null) return Res.N("dip.voteGone");
            if (c.Clan == null || c.Clan.Leader != c.Hero) return Res.N("cmd.norole", "role.clanLeader");
            bool yes = Mj.B(c.Args, "yes", false) || c.S("yes") == "1" || c.S("yes") == "true";
            v.Yes.Remove(c.Clan.StringId); v.No.Remove(c.Clan.StringId);
            (yes ? v.Yes : v.No)[c.Clan.StringId] = (c.Clan.Tier + 1) * (c.Clan == c.Kingdom.RulingClan ? 2 : 1);
            v.Asked.Remove(c.Clan.StringId); dirty = true;
            if (v.Asked.Count == 0) Resolve(v);
            return Res.Y(yes ? "dip.votedYes" : "dip.votedNo");
        }

        // ------------------------------------------------------------ tick (server, game thread)
        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            if (R() == null) return;
            Install(); Subscribe();
            if (!loaded) { loaded = true; Load(); }
            var now = DateTime.UtcNow;
            if (now >= nextTick)
            {
                nextTick = now.AddSeconds(2);
                foreach (var v in votes.Where(x => now >= x.Ends).ToList()) { try { Resolve(v); } catch (Exception e) { Log.W("RealmDiplomacy vote: " + e.Message); } }
            }
            if (dirty && now >= nextSave) { nextSave = now.AddSeconds(20); dirty = false; Save(); }
            if (now >= nextReport)
            {
                nextReport = now.AddMinutes(30);
                Log.W("RealmDiplomacy: treaties " + treaties.Count + " (" + string.Join(", ", treaties.GroupBy(t => t.Type).Select(g => g.Key + " " + g.Count()).ToArray()) + "), offers " + props.Count + ", votes " + votes.Count
                    + " | last 30 min: wars " + nWars + ", peace " + nPeace + ", treaties " + nTreaties + ", votes " + nVotes + ", letters " + nLetters + ", game's war/peace stopped " + nBlocked + ", secrets uncovered " + nSpied);
                nWars = nPeace = nTreaties = nVotes = nLetters = nBlocked = nSpied = 0;
            }
        }

        // ------------------------------------------------------------ view (kingdom pages "الدبلوماسية" + "المعاهدات")
        public static void ViewExtra(Kingdom k, Hero viewer, Dictionary<string, object> v, HashSet<string> roles)
        {
            if (R() == null) return;
            var id = k.StringId; var today = Today();
            bool court = roles != null && (roles.Contains("king") || roles.Contains("diplomat") || roles.Contains("spymaster"));
            HashSet<string> known; spied.TryGetValue(id, out known);
            v["diploOn"] = true;
            v["voteSeconds"] = (int)P("voteSeconds", 90);
            v["rel"] = Kingdom.All.Where(o => Live(o) && o != k).Select(o => (object)new Dictionary<string, object> {
                { "id", o.StringId }, { "name", Nm(o) }, { "ruler", o.Leader.Name.ToString() }, { "player", PlayerKing(o) }, { "war", AtWar(k, o) },
                { "days", Since(id, o.StringId) >= 9999 ? -1 : (int)Since(id, o.StringId) }, { "ratio", Math.Round(Str(k) / Str(o), 2) }, { "trust", (int)Trust(id, o.StringId) },
                { "theirGrudge", (int)Grudge(o.StringId, id) }, { "ourGrudge", (int)Grudge(id, o.StringId) }, { "neighbour", Neighbour(k, o) }, { "wars", Wars(o) },
                { "treaties", treaties.Where(t => t.End > today && ((t.A == id && t.B == o.StringId) || (t.B == id && t.A == o.StringId))).Select(t => (object)t.Type).Distinct().ToList() } }).ToList();
            v["treaties"] = treaties.Where(t => t.End > today && (t.A == id || t.B == id || !t.Secret || (court && known != null && known.Contains(t.Id))))
                .Where(t => t.Type != "truce" || t.A == id || t.B == id)
                .Select(t => (object)new Dictionary<string, object> { { "id", t.Id }, { "type", t.Type }, { "a", NmId(t.A) }, { "b", NmId(t.B) }, { "ours", t.A == id || t.B == id },
                    { "left", (int)Math.Ceiling(t.End - today) }, { "gold", (int)t.Gold }, { "secret", t.Secret }, { "target", t.Target.Length > 0 ? NmId(t.Target) : "" }, { "payer", NmId(t.A) },
                    { "spied", t.A != id && t.B != id && t.Secret } }).ToList();
            v["props"] = props.Where(p => p.To == id || p.From == id).Select(p => (object)new Dictionary<string, object> { { "id", p.Id }, { "type", p.Type }, { "in", p.To == id },
                { "with", NmId(p.To == id ? p.From : p.To) }, { "days", (int)p.Days }, { "gold", (int)p.Gold }, { "target", p.Target.Length > 0 ? NmId(p.Target) : "" }, { "payer", p.Peace.Length > 0 ? NmId(p.Peace) : "" },
                { "secs", (int)Math.Max(0, (p.Expires - DateTime.UtcNow).TotalSeconds) } }).ToList();
            var myClan = viewer == null ? null : viewer.Clan;
            v["votes"] = votes.Where(x => x.Kingdom == id).Select(x => (object)new Dictionary<string, object> { { "id", x.Id }, { "what", x.What }, { "other", NmId(x.Other) },
                { "secs", (int)Math.Max(0, (x.Ends - DateTime.UtcNow).TotalSeconds) }, { "yes", (int)x.Yes.Values.Sum() }, { "no", (int)x.No.Values.Sum() },
                { "mine", myClan == null ? "" : x.Yes.ContainsKey(myClan.StringId) ? "yes" : x.No.ContainsKey(myClan.StringId) ? "no" : "" } }).ToList();
            v["dipHist"] = hist.Where(h => (h.A == id || h.B == id || !h.Secret)).Reverse().Take(14).Select(h => (object)new Dictionary<string, object> { { "day", (int)(today - h.Day) }, { "key", h.Key }, { "args", h.Args.Cast<object>().ToList() } }).ToList();
            v["reputation"] = (int)Kingdom.All.Where(o => Live(o) && o != k).Select(o => Trust(id, o.StringId)).DefaultIfEmpty(0).Average();
        }

        // ------------------------------------------------------------ save / load
        static string CampaignId() { try { return Campaign.Current.UniqueGameId ?? ""; } catch { return ""; } }
        static void Save()
        {
            try
            {
                var d = new Dictionary<string, object> {
                    { "campaign", CampaignId() }, { "day", Today() }, { "seq", seq },
                    { "grudge", grudge.ToDictionary(x => x.Key, x => (object)Math.Round(x.Value, 2)) }, { "trust", trust.ToDictionary(x => x.Key, x => (object)Math.Round(x.Value, 2)) },
                    { "since", since.ToDictionary(x => x.Key, x => (object)Math.Round(x.Value, 2)) }, { "taken", taken.ToDictionary(x => x.Key, x => (object)x.Value) },
                    { "letters", lastLetter.ToDictionary(x => x.Key, x => (object)Math.Round(x.Value, 2)) },
                    { "treaties", treaties.Select(t => (object)new Dictionary<string, object> { { "id", t.Id }, { "type", t.Type }, { "a", t.A }, { "b", t.B }, { "target", t.Target }, { "by", t.By }, { "start", t.Start }, { "end", t.End }, { "gold", t.Gold }, { "secret", t.Secret } }).ToList() },
                    { "spied", spied.ToDictionary(x => x.Key, x => (object)x.Value.Cast<object>().ToList()) },
                    { "hist", hist.Select(h => (object)new Dictionary<string, object> { { "day", h.Day }, { "a", h.A }, { "b", h.B }, { "key", h.Key }, { "args", h.Args.Cast<object>().ToList() }, { "secret", h.Secret } }).ToList() } };
                var tmp = FilePath + ".tmp";
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(tmp, Jw.Write(d), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
            }
            catch (Exception e) { Log.W("RealmDiplomacy save: " + e.Message); }
        }
        static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) { Seed(); return; }
                var d = Mj.Parse(File.ReadAllText(FilePath, Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null) { Seed(); return; }
                if (Mj.S(d, "campaign", "") != CampaignId()) { try { File.Copy(FilePath, FilePath.Replace(".json", "-" + Mj.S(d, "campaign", "old") + ".json"), true); } catch { } Seed(); return; }
                seq = (long)Mj.N(d, "seq", 0);
                Action<string, Dictionary<string, double>> num = (key, to) => { var m = Mj.D(d, key); if (m != null) foreach (var kv in m) to[kv.Key] = Mj.ToD(kv.Value, 0); };
                num("grudge", grudge); num("trust", trust); num("since", since); num("letters", lastLetter);
                var tk = Mj.D(d, "taken"); if (tk != null) foreach (var kv in tk) taken[kv.Key] = (int)Mj.ToD(kv.Value, 0);
                var tl = d.ContainsKey("treaties") ? d["treaties"] as List<object> : null;
                if (tl != null) foreach (var o in tl.OfType<Dictionary<string, object>>())
                        treaties.Add(new Treaty { Id = Mj.S(o, "id", ""), Type = Mj.S(o, "type", ""), A = Mj.S(o, "a", ""), B = Mj.S(o, "b", ""), Target = Mj.S(o, "target", ""), By = Mj.S(o, "by", ""),
                            Start = Mj.N(o, "start", 0), End = Mj.N(o, "end", 0), Gold = Mj.N(o, "gold", 0), Secret = Mj.B(o, "secret", false) });
                var sp = Mj.D(d, "spied"); if (sp != null) foreach (var kv in sp) { var l = kv.Value as List<object>; if (l != null) spied[kv.Key] = new HashSet<string>(l.Select(x => Convert.ToString(x, IC)), StringComparer.Ordinal); }
                var hl = d.ContainsKey("hist") ? d["hist"] as List<object> : null;
                if (hl != null) foreach (var o in hl.OfType<Dictionary<string, object>>())
                    {
                        var a = o.ContainsKey("args") ? o["args"] as List<object> : null;
                        hist.Add(new Hist { Day = Mj.N(o, "day", 0), A = Mj.S(o, "a", ""), B = Mj.S(o, "b", ""), Key = Mj.S(o, "key", ""), Secret = Mj.B(o, "secret", false), Args = a == null ? new string[0] : a.Select(x => Convert.ToString(x, IC)).ToArray() });
                    }
                Log.W("RealmDiplomacy: loaded " + treaties.Count + " treaties, " + grudge.Count + " grudges, " + trust.Count + " trust lines");
            }
            catch (Exception e) { Log.W("RealmDiplomacy load: " + e.Message); Seed(); }
        }
        // a new memory: the wars going on now count as started today minus minWarDays (so the old wars may end at once),
        // the peace going on now as old peace; first grudges from the wars going on
        static void Seed()
        {
            var t = Today();
            foreach (var a in Kingdom.All.Where(Live))
                foreach (var b in Kingdom.All.Where(x => Live(x) && string.CompareOrdinal(x.StringId, a.StringId) > 0))
                {
                    since[Pair(a.StringId, b.StringId)] = AtWar(a, b) ? t - P("minWarDays", 20) : t - P("minPeaceDays", 20);
                    if (AtWar(a, b)) { AddGrudge(a.StringId, b.StringId, 15); AddGrudge(b.StringId, a.StringId, 15); AddTrust(a.StringId, b.StringId, -20); }
                }
            dirty = true;
            Log.W("RealmDiplomacy: new memory for campaign " + CampaignId());
        }
    }
}

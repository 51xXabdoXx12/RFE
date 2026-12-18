// ============================================================================================================
//  WorldRepair.cs (v1, 09/12/2026) — «إصلاح العالم» in the Studio's kingdoms page. Server only.
//
//  Puts the map back the way the campaign started, without a rollback: players keep everything they own.
//  The start of the campaign comes from Admin\world-start.json (made from SandBox\ModuleData: spkingdoms.xml,
//  spclans.xml, heroes.xml, settlements.xml — the files the server's campaign was created from):
//    kingdoms {id: {ruler, rulerClan, culture}}, clans {id: {kingdom, culture}} (the 73 noble clans), fiefs {id: clan}
//
//  Steps, in this order (each one chosen in the Studio):
//    1 kingdoms  an ended kingdom comes back, ruled by its first ruling clan (or its strongest original clan alive)
//    2 clans     an original AI clan that left (independent, mercenary, another kingdom) goes back to its kingdom
//    3 rulers    every kingdom gets its first ruling clan back (when alive); a kingdom ruled by a player's clan gets
//                an AI ruler in any case
//    4 release   the player clans the owner ticked leave their kingdom (they keep their lords and parties)
//    5 fiefs     every town/castle goes back to its first owner clan (its villages follow); when that clan has ended,
//                to the ruling clan of its first kingdom. Fiefs under siege or in a battle wait and are retried.
//    6 lords     an original AI clan with fewer grown-ups than minLords gets new grown-up lords of its culture
//                (age 22-40, skills from the clan leader), at most maxNewLords in one run
//  v1.4 (10/12): «back from the dead» rebuilt as RE-CREATION (Ahmed: all 8 first rulers and the first clan leaders
//  back, leading their clans as at the start; the current leaders stay as ordinary members). A dead first leader
//  is not woken up (the game empties a hero at death); a NEW hero is made from his own character (the template the
//  campaign made him from: same face, same equipment, same personality traits) with the game's own
//  HeroCreator.CreateSpecialHero, given his name, the age he had at the start, the skills his character was written
//  with (lords.xml), placed in his clan's home, and made clan leader (and his clan rules its kingdom again when it was
//  the first ruling clan). Who was re-created is kept in Admin\state\recreated.json, so a second run never makes a
//  second copy (it finds the re-created one and only checks that he leads). The clan, its banner and its members are
//  untouched. Option "reviveLimit" (the Studio's "one first, to test") runs only that many.
//  v1.3 (09/12 06:20): the v1.2 «back from the dead» FAILED on the live server: Bannerlord empties a hero at death
//  (Hero.OnDeath sets skills, perks, attributes and HeroDeveloper to null), and ChangeState(Active) then threw in
//  CharacterDevelopmentCampaignBehavior.OnHeroActivated. 56 first leaders were left alive, without a clan and without
//  skills. Recover() (once per server start, from Battle.ServerTick via Realm.Tick) puts every such hero back the way
//  he was: dead, in his clan. The revive step is switched off until it is rebuilt another way.
//  v1.2: step 3b «رجوع من الموت»: the first kingdom rulers (reviveRulers) and/or the first clan leaders
//  (reviveLeaders) come back to life — the same hero, with his family, history and skills — at the age he had when
//  the campaign started (lords.xml), and lead his clan again (and so rule the kingdom when his clan rules it).
//  A first leader who is alive but no longer leads gets his clan back too.
//  v1.1: kingdoms that are not among the first ones (made by players or rebels) are never touched: not their
//  clans, fiefs or ruler; player clans of the first kingdoms can be released (any of them, ticked in the Studio).
//  Never touched: real players' heroes, their parties, gold, troops, their clans' membership (except step 4).
//
//  Orders (Admin\commands\*.json, action "realm"): op "repair-preview" (writes the plan, changes nothing),
//  op "repair" (the plan is run one step every 1.5 s so no frame carries much), op "repair-stop".
//  Progress and results: Admin\state\repair.json; every step also goes to the log ("Repair: ...").
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CHero = TaleWorlds.CampaignSystem.Hero;
using CClan = TaleWorlds.CampaignSystem.Clan;
using CKingdom = TaleWorlds.CampaignSystem.Kingdom;
using CSettlement = TaleWorlds.CampaignSystem.Settlements.Settlement;
using CChar = TaleWorlds.CampaignSystem.CharacterObject;
using CTime = TaleWorlds.CampaignSystem.CampaignTime;
using KAction = TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction;

namespace Aurelion.Core
{
    public static class WorldRepair
    {
        public const string Version = "1.4";
        static string Admin { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin"); } }
        static string RefFile { get { return Path.Combine(Admin, "world-start.json"); } }
        static string StateFile { get { return Path.Combine(Admin, "state", "repair.json"); } }

        class Step { public string Kind, A, B, Desc, Status = "pending", Result = ""; public int Tries; }
        static readonly List<Step> steps = new List<Step>();
        static int next;
        static bool running;
        static string mode = "";
        static DateTime nextStep = DateTime.MinValue, nextWrite = DateTime.MinValue, startedAt;
        static int lordsBudget;
        static int minLords;
        static readonly Random rnd = new Random();

        // ------------------------------------------------------------------------------------------------ reference
        class Ref
        {
            public Dictionary<string, string> KingdomRuler = new Dictionary<string, string>();   // kingdom -> ruling clan
            public Dictionary<string, string> ClanKingdom = new Dictionary<string, string>();    // clan -> kingdom
            public Dictionary<string, string> FiefOwner = new Dictionary<string, string>();      // fief -> clan
            public Dictionary<string, string> KingdomRulerHero = new Dictionary<string, string>(); // kingdom -> first ruler hero
            public Dictionary<string, string> ClanLeader = new Dictionary<string, string>();     // clan -> first leader hero
            public Dictionary<string, double> StartAge = new Dictionary<string, double>();       // hero -> age at the start
        }
        // for RealmHeirs: the clan that ruled this kingdom when the campaign started ("" when unknown)
        static Ref cachedRef; static DateTime cachedAt;
        public static string FirstRulingClan(string kingdomId)
        {
            try
            {
                if (cachedRef == null || DateTime.UtcNow > cachedAt.AddMinutes(30)) { string err; cachedRef = LoadRef(out err); cachedAt = DateTime.UtcNow; }
                string c; return cachedRef != null && kingdomId != null && cachedRef.KingdomRuler.TryGetValue(kingdomId, out c) ? c : "";
            }
            catch { return ""; }
        }
        public static bool FirstKingdom(string kingdomId) { return FirstRulingClan(kingdomId).Length > 0; }
        static Ref LoadRef(out string err)
        {
            err = null;
            try
            {
                if (!File.Exists(RefFile)) { err = "ملف بداية العالم مش موجود: " + RefFile; return null; }
                var d = Mj.Parse(File.ReadAllText(RefFile, Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null) { err = "ملف بداية العالم بايظ"; return null; }
                var r = new Ref();
                var ks = Mj.D(d, "kingdoms"); if (ks != null) foreach (var kv in ks)
                {
                    var o = kv.Value as Dictionary<string, object>; if (o == null) continue;
                    r.KingdomRuler[kv.Key] = Mj.S(o, "rulerClan", "");
                    var rh = Mj.S(o, "ruler", ""); if (rh.Length > 0) { r.KingdomRulerHero[kv.Key] = rh; var a = Mj.N(o, "rulerAge", 0); if (a > 0) r.StartAge[rh] = a; }
                }
                var cs = Mj.D(d, "clans"); if (cs != null) foreach (var kv in cs)
                {
                    var o = kv.Value as Dictionary<string, object>; if (o == null) continue;
                    r.ClanKingdom[kv.Key] = Mj.S(o, "kingdom", "");
                    var lh = Mj.S(o, "leader", ""); if (lh.Length > 0) { r.ClanLeader[kv.Key] = lh; var a = Mj.N(o, "leaderAge", 0); if (a > 0) r.StartAge[lh] = a; }
                }
                var fs = Mj.D(d, "fiefs"); if (fs != null) foreach (var kv in fs) r.FiefOwner[kv.Key] = Convert.ToString(kv.Value, CultureInfo.InvariantCulture);
                if (r.KingdomRuler.Count == 0 || r.ClanKingdom.Count == 0 || r.FiefOwner.Count == 0) { err = "ملف بداية العالم ناقص"; return null; }
                return r;
            }
            catch (Exception e) { err = "ملف بداية العالم: " + (e.InnerException ?? e).Message; return null; }
        }

        // ------------------------------------------------------------------------------------------------ helpers
        static CKingdom K(string id) { foreach (var k in CKingdom.All) if (k != null && k.StringId == id) return k; return null; }
        static CClan C(string id) { foreach (var c in CClan.All) if (c != null && c.StringId == id) return c; return null; }
        static CHero HeroById(string id)
        {
            var cmp = TaleWorlds.CampaignSystem.Campaign.Current;
            if (cmp == null) return null;
            foreach (var h in cmp.AliveHeroes) if (h != null && h.StringId == id) return h;
            foreach (var h in cmp.DeadOrDisabledHeroes) if (h != null && h.StringId == id) return h;
            return null;
        }
        static bool Player(CClan c) { return KingdomRules.IsPlayerClanPublic(c); }
        static string N(object o) { try { return o == null ? "-" : o.ToString(); } catch { return "-"; } }
        static bool Alive(CClan c) { return c != null && !c.IsEliminated && c.Leader != null && c.Leader.IsAlive; }
        static int Adults(CClan c) { try { return c.Heroes.Count(h => h != null && h.IsAlive && !h.IsChild); } catch { return 0; } }
        // v1.1: a kingdom that is not one of the campaign's first kingdoms was made by a player (or a rebellion):
        // nothing of it is touched — its clans stay, its fiefs stay, its ruler stays.
        static bool OtherKingdom(Ref rf, CKingdom k) { return k != null && !rf.KingdomRuler.ContainsKey(k.StringId); }
        static bool InOtherKingdom(Ref rf, CClan c) { return c != null && OtherKingdom(rf, c.Kingdom); }
        static bool Busy(CSettlement s) { try { return s.SiegeEvent != null || (s.Party != null && s.Party.MapEvent != null); } catch { return true; } }

        // the clan that should rule kingdom k: its first ruling clan when alive and AI, else the strongest original AI clan
        static CClan RulerFor(Ref rf, CKingdom k)
        {
            string first; CClan c;
            if (rf.KingdomRuler.TryGetValue(k.StringId, out first) && (c = C(first)) != null && Alive(c) && !Player(c) && !InOtherKingdom(rf, c)) return c;
            CClan best = null;
            foreach (var kv in rf.ClanKingdom)
            {
                if (kv.Value != k.StringId) continue;
                var x = C(kv.Key);
                if (!Alive(x) || Player(x) || InOtherKingdom(rf, x)) continue;
                if (best == null || x.Tier > best.Tier || (x.Tier == best.Tier && x.Renown > best.Renown)) best = x;
            }
            return best;
        }

        // ------------------------------------------------------------------------------------------------ plan
        static List<Step> Plan(Ref rf, Dictionary<string, object> o)
        {
            var list = new List<Step>();
            bool doK = Mj.B(o, "kingdoms", true), doC = Mj.B(o, "clans", true), doR = Mj.B(o, "rulers", true), doF = Mj.B(o, "fiefs", true), doL = Mj.B(o, "lords", true);
            var release = new List<string>();
            object ro; if (o != null && o.TryGetValue("release", out ro) && ro is System.Collections.IEnumerable && !(ro is string)) foreach (var x in (System.Collections.IEnumerable)ro) release.Add(Convert.ToString(x, CultureInfo.InvariantCulture));

            // 1. kingdoms
            if (doK)
                foreach (var kv in rf.KingdomRuler)
                {
                    var k = K(kv.Key);
                    if (k == null || !k.IsEliminated) continue;
                    var rc = RulerFor(rf, k);
                    list.Add(new Step { Kind = "kingdom", A = k.StringId, B = rc == null ? "" : rc.StringId, Desc = "ترجع مملكة " + N(k.Name) + (rc == null ? " (مفيش عشيرة أصلية عايشة تحكمها: هتتساب)" : " ويحكمها " + N(rc.Name)) });
                }
            // 2. clans back home
            if (doC)
                foreach (var kv in rf.ClanKingdom)
                {
                    var c = C(kv.Key);
                    if (!Alive(c) || Player(c)) continue;
                    bool merc = false; try { merc = c.IsUnderMercenaryService; } catch { }
                    if (c.Kingdom != null && c.Kingdom.StringId == kv.Value && !merc) continue;
                    if (InOtherKingdom(rf, c)) { list.Add(new Step { Kind = "note", A = c.StringId, Desc = "عشيرة " + N(c.Name) + " في مملكة " + N(c.Kingdom.Name) + " (مش من ممالك بداية الحملة): ما بتتلمسش", Status = "skip" }); continue; }
                    var home = K(kv.Value);
                    list.Add(new Step { Kind = "clan", A = c.StringId, B = kv.Value, Desc = "عشيرة " + N(c.Name) + " ترجع لـ " + (home == null ? kv.Value : N(home.Name)) + " (دلوقتي: " + (c.Kingdom == null ? "مستقلة" : N(c.Kingdom.Name) + (merc ? " مرتزقة" : "")) + ")" });
                }
            // 3. rulers
            foreach (var kv in rf.KingdomRuler)
            {
                var k = K(kv.Key);
                if (k == null) continue;
                bool willLive = !k.IsEliminated || (doK && list.Any(s => s.Kind == "kingdom" && s.A == k.StringId && s.B.Length > 0));
                if (!willLive) continue;
                var cur = k.RulingClan;
                bool playerRules = cur != null && Player(cur);
                if (!doR && !playerRules) continue;
                var want = RulerFor(rf, k);
                if (want == null || want == cur) continue;
                list.Add(new Step { Kind = "ruler", A = k.StringId, B = want.StringId, Desc = "حاكم " + N(k.Name) + ": " + (cur == null ? "-" : N(cur.Name) + (playerRules ? " (لاعب)" : "")) + " ← " + N(want.Name) });
            }
            // 3b. back from the dead: first rulers and/or first clan leaders
            bool revR = Mj.B(o, "reviveRulers", false), revL = Mj.B(o, "reviveLeaders", false);
            if (!ReviveEnabled && (revR || revL))
                list.Add(new Step { Kind = "note", A = "", Desc = "الرجوع من الموت متوقف مؤقتاً (اللعبة بتمسح مهارات البطل لما يموت، والطريقة القديمة فشلت)", Status = "skip" });
            if (ReviveEnabled && (revR || revL))
            {
                var rulerHeroes = new HashSet<string>(rf.KingdomRulerHero.Values);
                int reviveLimit = (int)Mj.N(o, "reviveLimit", 0), planned = 0;   // v1.4: 0 = all
                foreach (var kv in rulerHeroes.Count > 0 ? rf.ClanLeader.OrderBy(x => rulerHeroes.Contains(x.Value) ? 0 : 1).ToList() : rf.ClanLeader.ToList())   // rulers first
                {
                    bool isRuler = rulerHeroes.Contains(kv.Value);
                    if (isRuler ? !revR : !revL) continue;
                    if (reviveLimit > 0 && planned >= reviveLimit) break;
                    var c = C(kv.Key);
                    var h = Recreated(kv.Value) ?? HeroById(kv.Value);   // v1.4: the re-created one, when there is one
                    string who = h == null ? kv.Value : N(h.Name);
                    if (h == null) { list.Add(new Step { Kind = "note", A = kv.Value, Desc = who + ": مش موجود في اللعبة خالص", Status = "skip" }); continue; }
                    if (c == null || c.IsEliminated) { list.Add(new Step { Kind = "note", A = kv.Value, Desc = who + ": عشيرته (" + kv.Key + ") انتهت", Status = "skip" }); continue; }
                    if (Player(c) || InOtherKingdom(rf, c)) continue;
                    if (h.IsAlive && c.Leader == h) continue;
                    if (h.IsAlive && h.Clan != c) { list.Add(new Step { Kind = "note", A = kv.Value, Desc = who + ": عايش بس بقى في عشيرة تانية (" + N(h.Clan == null ? null : h.Clan.Name) + ")", Status = "skip" }); continue; }
                    double age; rf.StartAge.TryGetValue(kv.Value, out age);
                    planned++;
                    list.Add(new Step { Kind = "revive", A = kv.Value, B = kv.Key, Desc = (isRuler ? "الحاكم الأصلي " : "قائد العشيرة الأصلي ") + who + (h.IsAlive ? " (عايش) يرجع يقود " : " يرجع (شخصية جديدة من نفس الأصل: نفس الاسم والشكل والصفات والمهارات، بسن " + age.ToString("0", CultureInfo.InvariantCulture) + ") ويقود ") + N(c.Name) + (isRuler && c.Kingdom != null ? " ويحكم " + N(c.Kingdom.Name) : "") });
                }
            }
            // 4. player clans leave their kingdom
            foreach (var id in release)
            {
                var c = C(id);
                if (c == null || c.IsEliminated || c.Kingdom == null || !Player(c)) continue;
                if (OtherKingdom(rf, c.Kingdom)) continue;   // a player's own kingdom: never
                list.Add(new Step { Kind = "release", A = c.StringId, B = c.Kingdom.StringId, Desc = "عشيرة " + N(c.Name) + " (" + N(c.Leader == null ? null : c.Leader.Name) + ") تخرج من " + N(c.Kingdom.Name) + " وتبقى مستقلة" });
            }
            // 5. fiefs
            if (doF)
                foreach (var kv in rf.FiefOwner)
                {
                    var s = CSettlement.Find(kv.Key);
                    if (s == null || s.Town == null) continue;
                    if (PlayerSide(rf, s)) { list.Add(new Step { Kind = "note", A = s.StringId, Desc = N(s.Name) + ": مع " + N(s.OwnerClan.Name) + (Player(s.OwnerClan) ? " (لاعب)" : " في مملكة " + N(s.OwnerClan.Kingdom.Name)) + ": ما بتتلمسش", Status = "skip" }); continue; }
                    var first = C(kv.Value);
                    string why;
                    var to = FiefTarget(rf, kv.Value, out why);
                    if (to == null) { list.Add(new Step { Kind = "note", A = s.StringId, Desc = N(s.Name) + ": " + why, Status = "skip" }); continue; }
                    if (s.OwnerClan == to) continue;
                    list.Add(new Step { Kind = "fief", A = s.StringId, B = kv.Value, Desc = N(s.Name) + ": " + (s.OwnerClan == null ? "-" : N(s.OwnerClan.Name)) + " ← " + N(to.Name) + (first != to ? " (" + why + ")" : "") });
                }
            // 6. lords
            if (doL)
            {
                int min = (int)Math.Max(1, Math.Min(10, Mj.N(o, "minLords", 3)));
                int max = (int)Math.Max(0, Math.Min(300, Mj.N(o, "maxNewLords", 60)));
                int planned = 0;
                foreach (var kv in rf.ClanKingdom)
                {
                    var c = C(kv.Key);
                    if (!Alive(c) || Player(c) || InOtherKingdom(rf, c)) continue;
                    int need = min - Adults(c);
                    for (int i = 0; i < need && planned < max; i++, planned++)
                        list.Add(new Step { Kind = "lord", A = c.StringId, Desc = "لورد جديد كبير لعشيرة " + N(c.Name) + " (فيها " + Adults(c) + " كبار)" });
                }
            }
            return list;
        }

        // a fief held by a player's clan, or by any clan of a kingdom that is not one of the first kingdoms
        static bool PlayerSide(Ref rf, CSettlement s)
        {
            var o = s.OwnerClan;
            return o != null && (Player(o) || InOtherKingdom(rf, o));
        }

        // who gets a fief: its first owner when alive (and AI); else the ruling clan of the first owner's kingdom
        static CClan FiefTarget(Ref rf, string firstClan, out string why)
        {
            why = "";
            var c = C(firstClan);
            if (Alive(c) && !Player(c) && !InOtherKingdom(rf, c)) return c;
            string kid;
            if (!rf.ClanKingdom.TryGetValue(firstClan, out kid)) { why = "صاحبها الأول (" + firstClan + ") مش من العشاير الأصلية"; return null; }
            var k = K(kid);
            if (k == null) { why = "مملكتها الأصلية مش موجودة"; return null; }
            var rc = k.IsEliminated ? RulerFor(rf, k) : (k.RulingClan != null && !Player(k.RulingClan) ? k.RulingClan : RulerFor(rf, k));
            if (!Alive(rc)) { why = "صاحبها الأول انتهى ومملكته مالهاش حاكم"; return null; }
            why = "صاحبها الأول " + (c == null ? firstClan : N(c.Name)) + " انتهى، فبتروح لحاكم " + N(k.Name);
            return rc;
        }

        // ------------------------------------------------------------------------------------------------ v1.3 recovery
        const bool ReviveEnabled = true;    // v1.4: rebuilt as re-creation (Recreate)
        static bool recovered;
        public static void Recover()
        {
            if (recovered) return;
            var cmp = TaleWorlds.CampaignSystem.Campaign.Current;
            if (cmp == null) return;
            recovered = true;
            string err; var rf = LoadRef(out err);
            if (rf == null) { Log.W("Repair recovery: " + err); return; }
            var fSkills = typeof(CHero).GetField("_heroSkills", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            int fixedN = 0, failed = 0;
            foreach (var kv in rf.ClanLeader)
            {
                CHero h = null;
                foreach (var x in cmp.AliveHeroes.ToList()) if (x != null && x.StringId == kv.Value) { h = x; break; }
                if (h == null) continue;
                bool broken = h.HeroDeveloper == null;
                try { if (fSkills != null && fSkills.GetValue(h) == null) broken = true; } catch { }
                if (!broken) continue;
                var c = C(kv.Key);
                try
                {
                    try { h.ChangeState(CHero.CharacterStates.Dead); } catch (Exception e) { Log.W("Repair recovery: " + h.StringId + " state: " + (e.InnerException ?? e).Message); }
                    if (h.IsAlive) { failed++; continue; }
                    if (c != null && h.Clan != c) h.Clan = c;
                    fixedN++;
                }
                catch (Exception e) { failed++; Log.W("Repair recovery: " + h.StringId + ": " + (e.InnerException ?? e).Message); }
            }
            Log.W("Repair recovery v" + Version + ": " + fixedN + " hero(es) from the failed «back from the dead» put back as they were (dead, in their clan)" + (failed > 0 ? ", " + failed + " could not be" : ""));
        }

        // ------------------------------------------------------------------------------------------------ orders
        public static string Preview(Dictionary<string, object> o, out bool ok)
        {
            ok = false;
            if (running) return "في إصلاح شغال دلوقتي (" + next + "/" + steps.Count + ")";
            string err; var rf = LoadRef(out err);
            if (rf == null) return err;
            var plan = Plan(rf, o);
            steps.Clear(); steps.AddRange(plan); next = 0; mode = "preview";
            Write(true);
            ok = true;
            return "✓ المعاينة: " + Count(plan) + " (ما اتغيرش حاجة)";
        }
        public static string Start(Dictionary<string, object> o, out bool ok)
        {
            ok = false;
            if (running) return "في إصلاح شغال دلوقتي (" + next + "/" + steps.Count + ")";
            string err; var rf = LoadRef(out err);
            if (rf == null) return err;
            var plan = Plan(rf, o);
            steps.Clear(); steps.AddRange(plan); next = 0; mode = "running"; running = true;
            minLords = (int)Math.Max(1, Math.Min(10, Mj.N(o, "minLords", 3)));
            lordsBudget = (int)Math.Max(0, Math.Min(300, Mj.N(o, "maxNewLords", 60)));
            startedAt = DateTime.Now; nextStep = DateTime.UtcNow;
            Log.W("Repair: started, " + Count(plan));
            Write(true);
            ok = true;
            return "✓ الإصلاح بدأ: " + Count(plan) + ". خطوة كل ثانية ونص، والتقدم في صفحة الممالك.";
        }
        public static string Stop(out bool ok)
        {
            ok = true;
            if (!running) return "مفيش إصلاح شغال";
            running = false; mode = "stopped";
            Log.W("Repair: stopped by the owner at " + next + "/" + steps.Count);
            Write(true);
            return "✓ الإصلاح وقف عند " + next + "/" + steps.Count;
        }
        static string Count(List<Step> p)
        {
            Func<string, int> n = k => p.Count(s => s.Kind == k);
            return n("kingdom") + " مملكة، " + n("clan") + " عشيرة ترجع، " + n("ruler") + " حاكم، " + n("revive") + " حاكم/قائد أصلي يرجع، " + n("release") + " عشيرة لاعب تخرج، " + n("fief") + " مدينة/قلعة، " + n("lord") + " لورد جديد" + (n("note") > 0 ? "، " + n("note") + " ملاحظة" : "");
        }

        // ------------------------------------------------------------------------------------------------ run
        public static void Tick()
        {
            if (!running) return;
            var now = DateTime.UtcNow;
            if (now < nextStep) return;
            nextStep = now.AddSeconds(1.5);
            if (TaleWorlds.CampaignSystem.Campaign.Current == null) return;
            string err; var rf = LoadRef(out err);
            if (rf == null) { running = false; mode = "failed"; Log.W("Repair: " + err); Write(true); return; }
            // next pending step (fiefs that were busy come back at the end)
            while (next < steps.Count && steps[next].Status != "pending") next++;
            if (next >= steps.Count)
            {
                var later = steps.Where(s => s.Status == "later" && s.Tries < 20).ToList();
                if (later.Count > 0) { foreach (var ls in later) ls.Status = "pending"; next = steps.IndexOf(later[0]); nextStep = now.AddSeconds(30); Write(true); return; }
                running = false; mode = "done";
                Log.W("Repair: done — " + steps.Count(s => s.Status == "done") + " done, " + steps.Count(s => s.Status == "failed") + " failed, " + steps.Count(s => s.Status == "later") + " still busy, " + steps.Count(s => s.Status == "skip") + " skipped");
                Write(true);
                return;
            }
            var st = steps[next];
            st.Tries++;
            bool ok = false; string res;
            KingdomRules.AdminBypass = true;
            try { res = Run(rf, st, out ok); }
            catch (Exception e) { res = "خطأ: " + (e.InnerException ?? e).Message; Log.W("Repair: " + st.Kind + " " + st.A + ": " + (e.InnerException ?? e)); }
            finally { KingdomRules.AdminBypass = false; }
            if (st.Status == "pending") st.Status = ok ? "done" : "failed";
            st.Result = res;
            Log.W("Repair: [" + (next + 1) + "/" + steps.Count + "] " + st.Desc + " -> " + st.Status + " " + res);
            next++;
            Write(false);
        }

        static string Run(Ref rf, Step s, out bool ok)
        {
            ok = false;
            switch (s.Kind)
            {
                case "kingdom":
                    {
                        var k = K(s.A);
                        if (k == null) return "المملكة مش موجودة";
                        if (!k.IsEliminated) { ok = true; return "شغالة أصلاً"; }
                        var rc = RulerFor(rf, k);
                        if (rc == null) { s.Status = "skip"; return "مفيش عشيرة أصلية عايشة تحكمها"; }
                        if (rc.Kingdom != null && rc.Kingdom.RulingClan == rc) { s.Status = "skip"; return N(rc.Name) + " بتحكم " + N(rc.Kingdom.Name) + " دلوقتي"; }
                        LeaveKingdom(rc);
                        k.ReactivateKingdom();
                        KAction.ApplyByJoinToKingdom(rc, k, default(CTime), false);
                        if (rc.Kingdom == k) TaleWorlds.CampaignSystem.Actions.ChangeRulingClanAction.Apply(k, rc);
                        ok = !k.IsEliminated && rc.Kingdom == k && k.RulingClan == rc;
                        return ok ? "✓" : "اللعبة ما قبلتش (المملكة " + (k.IsEliminated ? "لسه منتهية" : "شغالة") + ")";
                    }
                case "clan":
                    {
                        var c = C(s.A); var k = K(s.B);
                        if (!Alive(c)) { s.Status = "skip"; return "العشيرة انتهت"; }
                        if (k == null || k.IsEliminated) { s.Status = "skip"; return "مملكتها لسه منتهية"; }
                        bool merc = false; try { merc = c.IsUnderMercenaryService; } catch { }
                        if (c.Kingdom == k && !merc) { ok = true; return "فيها أصلاً"; }
                        if (InOtherKingdom(rf, c)) { s.Status = "skip"; return "في مملكة مش من ممالك البداية"; }
                        if (c.Kingdom != null && c.Kingdom.RulingClan == c) { s.Status = "skip"; return "بتحكم " + N(c.Kingdom.Name) + " (خطوة الحكام هتظبطها)"; }
                        LeaveKingdom(c);
                        KAction.ApplyByJoinToKingdom(c, k, default(CTime), false);
                        ok = c.Kingdom == k;
                        return ok ? "✓" : "اللعبة ما قبلتش النقل";
                    }
                case "ruler":
                    {
                        var k = K(s.A);
                        if (k == null || k.IsEliminated) { s.Status = "skip"; return "المملكة منتهية"; }
                        var c = RulerFor(rf, k);
                        if (c == null) { s.Status = "skip"; return "مفيش عشيرة أصلية عايشة"; }
                        if (k.RulingClan == c) { ok = true; return "بتحكمها أصلاً"; }
                        if (c.Kingdom != k)
                        {
                            if (c.Kingdom != null && c.Kingdom.RulingClan == c) { s.Status = "skip"; return N(c.Name) + " بتحكم " + N(c.Kingdom.Name); }
                            LeaveKingdom(c);
                            KAction.ApplyByJoinToKingdom(c, k, default(CTime), false);
                        }
                        try { if (c.IsUnderMercenaryService) { LeaveKingdom(c); KAction.ApplyByJoinToKingdom(c, k, default(CTime), false); } } catch { }
                        if (c.Kingdom != k) return "العشيرة ما دخلتش المملكة";
                        TaleWorlds.CampaignSystem.Actions.ChangeRulingClanAction.Apply(k, c);
                        ok = k.RulingClan == c;
                        return ok ? "✓ " + N(c.Name) + " بتحكم، والحاكم " + N(k.Leader == null ? null : k.Leader.Name) : "اللعبة ما قبلتش";
                    }
                case "release":
                    {
                        var c = C(s.A);
                        if (c == null || c.IsEliminated) { s.Status = "skip"; return "العشيرة مش موجودة"; }
                        if (c.Kingdom == null) { ok = true; return "مستقلة أصلاً"; }
                        if (!Player(c) || OtherKingdom(rf, c.Kingdom)) { s.Status = "skip"; return "مش عشيرة لاعب في مملكة من ممالك البداية"; }
                        var k = c.Kingdom;
                        if (k.RulingClan == c)
                        {
                            var other = RulerFor(rf, k);
                            if (other == null || other.Kingdom != k)
                                other = k.Clans.Where(x => x != c && Alive(x) && !Player(x) && !x.IsUnderMercenaryService).OrderByDescending(x => x.Tier).ThenByDescending(x => x.Renown).FirstOrDefault();
                            if (other == null) { s.Status = "skip"; return "مفيش عشيرة AI تحكم " + N(k.Name) + " بدالها، فما خرجتش"; }
                            TaleWorlds.CampaignSystem.Actions.ChangeRulingClanAction.Apply(k, other);
                            if (k.RulingClan == c) return "الحكم ما اتنقلش";
                        }
                        LeaveKingdom(c);
                        ok = c.Kingdom == null;
                        // 14/12: releasing the player clan of Southern Empire / Sturgia / Battania ENDED those kingdoms (the game
                        // breaks a kingdom up when it loses that clan), and all their AI clans became independent. Now the
                        // kingdom is brought back at once with its first ruling clan (or its strongest original AI clan), and
                        // every original AI clan of it that is now on its own goes back.
                        if (k.IsEliminated)
                        {
                            int back = 0;
                            try
                            {
                                var rc = RulerFor(rf, k);
                                if (rc == null || !Alive(rc) || (rc.Kingdom != null && rc.Kingdom.RulingClan == rc))
                                    rc = CClan.All.Where(x => Alive(x) && !Player(x) && x.Kingdom == null && rf.ClanKingdom.ContainsKey(x.StringId) && rf.ClanKingdom[x.StringId] == k.StringId)
                                        .OrderByDescending(x => x.Tier).ThenByDescending(x => x.Renown).FirstOrDefault();
                                if (rc != null)
                                {
                                    LeaveKingdom(rc);
                                    k.ReactivateKingdom();
                                    KAction.ApplyByJoinToKingdom(rc, k, default(CTime), false);
                                    if (rc.Kingdom == k) TaleWorlds.CampaignSystem.Actions.ChangeRulingClanAction.Apply(k, rc);
                                    foreach (var x in CClan.All.ToList())
                                    {
                                        string ck;
                                        if (x == rc || !Alive(x) || Player(x) || x.Kingdom != null || !rf.ClanKingdom.TryGetValue(x.StringId, out ck) || ck != k.StringId) continue;
                                        KAction.ApplyByJoinToKingdom(x, k, default(CTime), false);
                                        if (x.Kingdom == k) back++;
                                    }
                                }
                            }
                            catch (Exception e) { Log.W("Repair: kingdom back after release: " + (e.InnerException ?? e).Message); }
                            Log.W("Repair: " + N(k.Name) + " ended when " + N(c.Name) + " left; brought back: " + (!k.IsEliminated) + ", " + back + " original clan(s) back");
                        }
                        return ok ? "✓ " + N(c.Name) + " مستقلة دلوقتي" + (k.IsEliminated ? " (" + N(k.Name) + " انتهت!)" : "") : "اللعبة ما قبلتش الخروج";
                    }
                case "fief":
                    {
                        var se = CSettlement.Find(s.A);
                        if (se == null || se.Town == null) { s.Status = "skip"; return "مش موجودة"; }
                        if (PlayerSide(rf, se)) { s.Status = "skip"; return "مع عشيرة لاعب أو مملكة لاعب: ما بتتلمسش"; }
                        string why; var to = FiefTarget(rf, s.B, out why);
                        if (to == null) { s.Status = "skip"; return why; }
                        if (se.OwnerClan == to) { ok = true; return "بتاعتها أصلاً"; }
                        if (Busy(se)) { s.Status = "later"; return "تحت حصار أو في معركة: هتتعاد بعدين"; }
                        TaleWorlds.CampaignSystem.Actions.ChangeOwnerOfSettlementAction.ApplyByDefault(to.Leader, se);
                        ok = se.OwnerClan == to;
                        return ok ? "✓" : "اللعبة ما قبلتش";
                    }
                case "lord":
                    {
                        var c = C(s.A);
                        if (!Alive(c)) { s.Status = "skip"; return "العشيرة انتهت"; }
                        if (InOtherKingdom(rf, c)) { s.Status = "skip"; return "في مملكة مش من ممالك البداية"; }
                        if (lordsBudget <= 0) { s.Status = "skip"; return "وصلنا لأقصى عدد لوردات جداد"; }
                        if (Adults(c) >= minLords) { s.Status = "skip"; return "العشيرة فيها " + Adults(c) + " كبار دلوقتي"; }
                        var h = NewLord(c);
                        if (h == null) return "ما اتعملش (مفيش قالب لورد لثقافة " + (c.Culture == null ? "-" : c.Culture.StringId) + " أو مكان يتولد فيه)";
                        lordsBudget--;
                        ok = true;
                        double age = 0; try { age = h.Age; } catch { }
                        return "✓ " + N(h.Name) + " (" + h.StringId + "، " + age.ToString("0", CultureInfo.InvariantCulture) + " سنة)";
                    }
                case "revive":
                    {
                        var h = Recreated(s.A) ?? HeroById(s.A); var c = C(s.B);
                        if (h == null) { s.Status = "skip"; return "مش موجود في اللعبة"; }
                        if (c == null || c.IsEliminated) { s.Status = "skip"; return "عشيرته انتهت"; }
                        if (Player(c) || InOtherKingdom(rf, c)) { s.Status = "skip"; return "عشيرته مع لاعب أو في مملكة لاعب"; }
                        if (!h.IsAlive)
                        {   // v1.4: a new hero from the same character, never the dead one woken up
                            double age; if (!rf.StartAge.TryGetValue(s.A, out age) || age < 18) age = 40;
                            string why;
                            var nh = Recreate(h, c, age, out why);
                            if (nh == null) return "ما اتعملش: " + why;
                            h = nh;
                        }
                        if (h.Clan != c) { s.Status = "skip"; return "عايش بس في عشيرة تانية"; }
                        if (c.Leader != h) TaleWorlds.CampaignSystem.Actions.ChangeClanLeaderAction.ApplyWithSelectedNewLeader(c, h);
                        var k = c.Kingdom;
                        if (k != null && rf.KingdomRulerHero.ContainsKey(k.StringId) && rf.KingdomRulerHero[k.StringId] == s.A && k.RulingClan != c && !k.IsEliminated)
                            TaleWorlds.CampaignSystem.Actions.ChangeRulingClanAction.Apply(k, c);
                        ok = h.IsAlive && c.Leader == h;
                        double now = 0; try { now = h.Age; } catch { }
                        return ok ? "✓ " + N(h.Name) + " عايش (" + now.ToString("0", CultureInfo.InvariantCulture) + " سنة) وبيقود " + N(c.Name) + (k != null && k.Leader == h ? " وبيحكم " + N(k.Name) : "") : "اللعبة ما قبلتش (عايش: " + h.IsAlive + "، القائد: " + N(c.Leader == null ? null : c.Leader.Name) + ")";
                    }
                case "note": s.Status = "skip"; return "";
            }
            s.Status = "skip";
            return "خطوة مش معروفة";
        }

        static void LeaveKingdom(CClan c)
        {
            if (c.Kingdom == null) return;
            bool merc = false; try { merc = c.IsUnderMercenaryService; } catch { }
            if (merc) KAction.ApplyByLeaveKingdomAsMercenary(c, false);
            else KAction.ApplyByLeaveKingdom(c, false);
        }

        // ---------------------------------------------------------------------------------------- v1.4 re-creation
        static string RecreatedFile { get { return Path.Combine(Admin, "state", "recreated.json"); } }
        static Dictionary<string, object> recreated;
        static Dictionary<string, object> RecreatedMap()
        {
            if (recreated != null) return recreated;
            recreated = new Dictionary<string, object>();
            try { if (File.Exists(RecreatedFile)) recreated = (Mj.Parse(File.ReadAllText(RecreatedFile, Encoding.UTF8)) as Dictionary<string, object>) ?? new Dictionary<string, object>(); } catch { }
            return recreated;
        }
        // the living hero made earlier from this first leader (null when none, or he died too)
        static CHero Recreated(string firstId)
        {
            object v;
            if (!RecreatedMap().TryGetValue(firstId, out v)) return null;
            var h = HeroById(Convert.ToString(v, CultureInfo.InvariantCulture));
            return h != null && h.IsAlive ? h : null;
        }

        static CHero Recreate(CHero dead, CClan c, double age, out string why)
        {
            why = "";
            var tpl = dead.CharacterObject;
            if (tpl == null) { why = "مالوش شخصية (CharacterObject)"; return null; }
            var home = c.HomeSettlement;
            if (home == null || !(home.IsTown || home.IsCastle))
            {
                home = c.Settlements.FirstOrDefault(x => x != null && (x.IsTown || x.IsCastle));
                if (home == null && c.Kingdom != null) home = c.Kingdom.Settlements.FirstOrDefault(x => x != null && x.IsTown);
                if (home == null) home = CSettlement.All.FirstOrDefault(x => x != null && x.IsTown && x.Culture == c.Culture);
            }
            if (home == null) { why = "مفيش مكان يتولد فيه"; return null; }
            var h = TaleWorlds.CampaignSystem.HeroCreator.CreateSpecialHero(tpl, home, c, null, (int)Math.Round(age));
            if (h == null) { why = "اللعبة ما عملتهوش"; return null; }
            // remembered at once: even if a later part fails, a second run finds him instead of making another one
            try
            {
                RecreatedMap()[dead.StringId] = h.StringId;
                Directory.CreateDirectory(Path.GetDirectoryName(RecreatedFile));
                File.WriteAllText(RecreatedFile, Jw.Write(RecreatedMap()), new UTF8Encoding(false));
            }
            catch (Exception e) { Log.W("Repair: recreated.json: " + e.Message); }
            try { if (dead.Name != null) h.SetName(dead.Name, dead.FirstName ?? dead.Name); } catch (Exception e) { Log.W("Repair: name: " + (e.InnerException ?? e).Message); }
            try { h.HeroDeveloper.InitializeHeroDeveloper(true); } catch (Exception e) { Log.W("Repair: stats: " + (e.InnerException ?? e).Message); }
            h.ChangeState(CHero.CharacterStates.Active);
            try { TaleWorlds.CampaignSystem.Actions.EnterSettlementAction.ApplyForCharacterOnly(h, home); } catch (Exception e) { Log.W("Repair: placement: " + (e.InnerException ?? e).Message); }
            // skills: the ones his character was written with (BasicCharacterObject.DefaultCharacterSkills, lords.xml)
            int set = 0;
            try
            {
                var f = typeof(TaleWorlds.Core.BasicCharacterObject).GetField("DefaultCharacterSkills", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                var mcs = f == null ? null : f.GetValue(tpl);
                var skills = mcs == null ? null : mcs.GetType().GetProperty("Skills").GetValue(mcs, null);
                var gv = skills == null ? null : skills.GetType().GetMethods().FirstOrDefault(m => m.Name == "GetPropertyValue" && m.GetParameters().Length == 1);
                if (gv != null && h.HeroDeveloper != null)
                    foreach (var sk in TaleWorlds.CampaignSystem.Extensions.Skills.All)
                    {
                        int want = Math.Min(300, Convert.ToInt32(gv.Invoke(skills, new object[] { sk })));
                        if (want > h.GetSkillValue(sk)) { h.HeroDeveloper.SetInitialSkillLevel(sk, want); set++; }
                    }
            }
            catch (Exception e) { Log.W("Repair: skills: " + (e.InnerException ?? e).Message); }
            // traits (mercy, valor, honor...): his character's own
            int traits = 0;
            try
            {
                var tf = typeof(CChar).GetField("_characterTraits", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                var ct = tf == null ? null : tf.GetValue(tpl);
                var gt = ct == null ? null : ct.GetType().GetMethods().FirstOrDefault(m => m.Name == "GetPropertyValue" && m.GetParameters().Length == 1);
                if (gt != null)
                    foreach (var p in typeof(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits).GetProperties(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public))
                    {
                        if (p.PropertyType != typeof(TaleWorlds.CampaignSystem.CharacterDevelopment.TraitObject)) continue;
                        var t = p.GetValue(null, null) as TaleWorlds.CampaignSystem.CharacterDevelopment.TraitObject; if (t == null) continue;
                        int v = Convert.ToInt32(gt.Invoke(ct, new object[] { t }));
                        if (v != 0 && h.GetTraitLevel(t) != v) { h.SetTraitLevel(t, v); traits++; }
                    }
            }
            catch (Exception e) { Log.W("Repair: traits: " + (e.InnerException ?? e).Message); }
            try { h.HitPoints = h.MaxHitPoints; } catch { }
            Log.W("Repair: re-created " + N(h.Name) + " (" + h.StringId + ") from " + dead.StringId + " in " + N(c.Name) + ", age " + age.ToString("0", CultureInfo.InvariantCulture) + ", " + set + " skills, " + traits + " traits from his character");
            return h;
        }

        // a grown-up lord of the clan's culture, in the way the game's own "create clan" makes its leader:
        // CreateSpecialHero, developed stats, Active, placed in the clan's home town/castle; skills near the leader's
        internal static CHero NewLord(CClan c)
        {
            var cul = c.Culture;
            if (cul == null) return null;
            List<CChar> tpl = null;
            try { tpl = cul.LordTemplates == null ? null : cul.LordTemplates.Where(t => t != null && t.Occupation == TaleWorlds.CampaignSystem.Occupation.Lord).ToList(); } catch { }
            if (tpl == null || tpl.Count == 0) return null;
            var home = c.HomeSettlement;
            if (home == null || !(home.IsTown || home.IsCastle))
            {
                home = c.Settlements.FirstOrDefault(x => x != null && (x.IsTown || x.IsCastle));
                if (home == null && c.Kingdom != null) home = c.Kingdom.Settlements.FirstOrDefault(x => x != null && x.IsTown);
                if (home == null) home = CSettlement.All.FirstOrDefault(x => x != null && x.IsTown && x.Culture == cul);
            }
            if (home == null) return null;
            int age = 22 + rnd.Next(19);
            var h = TaleWorlds.CampaignSystem.HeroCreator.CreateSpecialHero(tpl[rnd.Next(tpl.Count)], home, c, null, age);
            if (h == null) return null;
            try { h.HeroDeveloper.InitializeHeroDeveloper(true); } catch (Exception e) { Log.W("Repair: new lord stats: " + (e.InnerException ?? e).Message); }
            h.ChangeState(CHero.CharacterStates.Active);
            try { TaleWorlds.CampaignSystem.Actions.EnterSettlementAction.ApplyForCharacterOnly(h, home); } catch (Exception e) { Log.W("Repair: new lord placement: " + (e.InnerException ?? e).Message); }
            // skills: 60% of the clan leader's, when higher than what the template gave
            try
            {
                var lead = c.Leader;
                if (lead != null && lead != h && h.HeroDeveloper != null)
                    foreach (var sk in TaleWorlds.CampaignSystem.Extensions.Skills.All)
                    {
                        int want = (int)Math.Round(lead.GetSkillValue(sk) * 0.6);
                        if (want > 250) want = 250;
                        if (want > h.GetSkillValue(sk)) h.HeroDeveloper.SetInitialSkillLevel(sk, want);
                    }
            }
            catch { }
            return h;
        }

        // ------------------------------------------------------------------------------------------------ state
        static void Write(bool force)
        {
            var now = DateTime.UtcNow;
            if (!force && now < nextWrite) return;
            nextWrite = now.AddSeconds(5);
            try
            {
                var d = new Dictionary<string, object>();
                d["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                d["mode"] = mode; d["running"] = running; d["next"] = next; d["total"] = steps.Count;
                d["started"] = startedAt == default(DateTime) ? "" : startedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                d["steps"] = steps.Select(s => (object)new Dictionary<string, object> { { "kind", s.Kind }, { "id", s.A }, { "desc", s.Desc }, { "status", s.Status }, { "result", s.Result } }).ToList();
                var f = StateFile;
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                File.WriteAllText(f + ".tmp", Jw.Write(d), new UTF8Encoding(false));
                if (File.Exists(f)) File.Delete(f);
                File.Move(f + ".tmp", f);
            }
            catch (Exception e) { Log.W("Repair: repair.json: " + e.Message); }
        }
    }
}

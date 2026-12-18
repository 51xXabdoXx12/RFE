// ============================================================================================================
//  HeroAges.cs (v1, 05/12/2026) — ages of heroes. Switched from the Studio rules page: rule "ages" in
//  rules-live.json (master switch + on/off + always or from/to). Rule off = ages as in normal Bannerlord.
//
//  Ahmed 05/12 04:39:
//   - A real player's hero keeps the age he chose at character creation (20 / 30 / 40 / 50), for ever.
//     Heroes that already aged go back to that age.
//   - Every other hero (AI lords, their families, notables, wanderers, the players' children) grows normally
//     and stops at "aiMax" (80): never older.
//   - Once per campaign: AI heroes go back to the age they had when the campaign started (answer 05/12: "ترجع
//     أعمارهم لبداية الحملة"). A hero who is an adult now stays at least 18 (a married lord or a party leader must
//     not become a child). Heroes born during the campaign keep their real age.
//  Why it matters: the campaign runs without a pause, about half a game year per real hour (Summer 1084 on 04/12
//  11:54 -> Spring 1093 on 05/12 04:44), so everybody got ~9 years older in one day.
//
//  How: Hero.SetBirthDay on the server. Coop moves _birthDay writes through its own patch
//  (GameInterface HeroFieldPatches.BirthDayIntercept -> BirthDayChanged -> NetworkBirthDayChanged), so every
//  player's game gets the new age. The checks run on the game thread (Battle.ServerTick), every 30 s.
//  A hero is moved only when he is more than half a year off, so the network sees one small message per hero
//  about every 40 game days, not every tick.
//
//  Also: a hero born while players are online is created on their games by Coop WITHOUT his birthday (their game
//  shows an age of 1000+, e.g. Yulius's daughter). Every new-born hero gets his birthday sent again once (moved by
//  one hour), so every game shows the right age.
//
//  State: Admin\state\ages.json (chosen ages, reset done for which campaign). Seed for heroes created before this
//  code ran: Admin\ages-seed.json {"created": {"<hero StringId>": <game year when created, e.g. 1084.571>}}.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CHero = TaleWorlds.CampaignSystem.Hero;
using CTime = TaleWorlds.CampaignSystem.CampaignTime;
using CCampaign = TaleWorlds.CampaignSystem.Campaign;

namespace Aurelion.Core
{
    public static class HeroAges
    {
        public const string Version = "3";   // v3 (12/12): a player's clan only grows older while one of its players is online (rule "ages" familyOnline)
        static readonly double[] Options = { 20, 30, 40, 50 };   // character creation: young adult, adult, middle aged, elder
        static DateTime next = DateTime.MinValue, nextSave = DateTime.MinValue;
        static Dictionary<string, object> state;
        static bool dirty, announced, diagDone;
        static string loadedFor;
        static readonly HashSet<string> touched = new HashSet<string>(StringComparer.Ordinal);
        static Queue<CHero> resetQueue;
        static int resetMoved, resetKeptAdult, resetSkipped;
        static double resetYears;
        static string Root { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin"); } }
        static string StateFile { get { return Path.Combine(Root, "state", "ages.json"); } }
        static string SeedFile { get { return Path.Combine(Root, "ages-seed.json"); } }

        public static void Tick()
        {
            var now = DateTime.UtcNow;
            // the one-time reset goes in small batches (each moved hero is one Coop message to every player)
            if (resetQueue != null) { try { ResetBatch(); } catch (Exception e) { Log.W("Ages: reset: " + (e.InnerException ?? e).Message); resetQueue = null; } }
            if (now < next) return;
            next = now.AddSeconds(30);
            var r = GameRules.Active("ages");
            var cmp = CCampaign.Current;
            if (cmp == null) return;
            if (r == null)
            {
                if (announced) { announced = false; Log.W("Ages: rule OFF (ages as in normal Bannerlord); new-borns still get their birthday sent to the players"); }
                // v6 (08/12): with the rule off the players' games still need the birthday of every hero born while they
                // are online (Coop creates him there without it: age 1000+ on their screens). Always on.
                try
                {
                    foreach (var h in cmp.AliveHeroes)
                    {
                        if (h == null || h.StringId == null) continue;
                        double age; try { age = h.Age; } catch { continue; }
                        if (age > 150) { Fix1000(h, age); continue; }
                        if (age < 0.25 && touched.Add(h.StringId)) Resend(h);
                    }
                }
                catch (Exception e) { Log.W("Ages: birthdays: " + (e.InnerException ?? e).Message); }
                return;
            }
            LoadState(cmp);
            var aiMax = Math.Max(18, Mj.N(r, "aiMax", 80));
            var playersFixed = Mj.B(r, "playersFixed", true);
            var aiReset = Mj.B(r, "aiReset", true);
            if (!announced)
            {
                announced = true;
                Log.W("Ages v" + Version + ": ON (players keep their chosen age: " + (playersFixed ? "yes" : "no") + "; everyone else stops at " + aiMax.ToString("0", CultureInfo.InvariantCulture)
                    + "; AI back to their age at the campaign start: " + (aiReset ? (Mj.B(state, "resetDone", false) ? "done before" : "now") : "no") + ")");
            }

            // 1. players' heroes
            var players = new Dictionary<string, CHero>(StringComparer.Ordinal);
            foreach (var kv in AdminHost.PlayerHeroes())
            {
                var h = kv.Value as CHero;
                if (h != null && h.IsAlive && !string.IsNullOrEmpty(h.StringId)) players[h.StringId] = h;
            }
            if (playersFixed) foreach (var h in players.Values) KeepPlayerAge(h);

            // 1b. v3 (12/12, Ahmed): the family and clan of a real player (spouse, children, companions...) only grow
            //     older while one of that clan's players is in the game. Offline, their age is held where it was.
            if (Mj.B(r, "familyOnline", true)) { try { HoldOfflineFamilies(players); } catch (Exception e) { Log.W("Ages: families: " + (e.InnerException ?? e).Message); } }

            // 2. the one-time reset of the AI (starts here, runs in batches)
            if (aiReset && !Mj.B(state, "resetDone", false) && resetQueue == null) StartReset(cmp, players);

            // 3. nobody older than aiMax; new-borns get their birthday sent again
            int capped = 0;
            foreach (var h in cmp.AliveHeroes)
            {
                if (h == null || h.StringId == null || players.ContainsKey(h.StringId)) continue;
                double age;
                try { age = h.Age; } catch { continue; }
                if (age > 150) { Fix1000(h, age); continue; }
                if (age > aiMax + 0.5 && GameRules.Active("heroDeath") == null) { SetAge(h, aiMax); capped++; continue; }   // with the death rule on they grow old and die (Life.cs)
                if (age < 0.25 && touched.Add(h.StringId)) Resend(h);
            }
            if (capped > 0) Log.W("Ages: " + capped + " hero(es) reached " + aiMax.ToString("0", CultureInfo.InvariantCulture) + " and stay there");
            if (!diagDone) { diagDone = true; try { PlayerClanDiag(players); } catch (Exception e) { Log.W("Ages: player clans: " + e.Message); } }
            if (dirty && now >= nextSave) { nextSave = now.AddSeconds(30); SaveState(); }
        }

        // ---------------------------------------------------------------- players
        static void KeepPlayerAge(CHero h)
        {
            var fixedAges = Mj.D(state, "fixed");
            double want;
            object v;
            if (fixedAges.TryGetValue(h.StringId, out v)) want = Mj.ToD(v, h.Age);
            else
            {
                want = ChosenAge(h);
                fixedAges[h.StringId] = Math.Round(want, 2);
                state["fixed"] = fixedAges; dirty = true;
                Log.W("Ages: " + h.Name + " (" + h.StringId + ") keeps the age " + want.ToString("0.#", CultureInfo.InvariantCulture) + " (now " + h.Age.ToString("0.#", CultureInfo.InvariantCulture) + ")");
            }
            if (Math.Abs(h.Age - want) > 0.5) SetAge(h, want);
        }

        // v2 (09/12): the owner sets a player's age in the Studio (Lords page). It becomes that player's chosen age:
        // the same entry KeepPlayerAge reads (state "fixed"), so the "players keep their chosen age" part of this rule
        // keeps him there from now on, as if he had chosen it at character creation. The age he really chose is kept
        // once in "original" so "back to the creation age" can restore it. Game thread (AdminHost runs orders there).
        public static string SetChosen(string heroId, double age, bool reset, out bool ok)
        {
            ok = false;
            var cmp = CCampaign.Current;
            if (cmp == null) return "الحملة مش شغالة";
            LoadState(cmp);
            CHero h = null;
            foreach (var kv in AdminHost.PlayerHeroes())
            {
                var x = kv.Value as CHero;
                if (x != null && x.StringId == heroId) { h = x; break; }
            }
            if (h == null) return "ده مش بطل لاعب حقيقي (أو اللاعب مش في السيرفر)";
            if (!h.IsAlive) return "البطل مش عايش";
            var fixedAges = Mj.D(state, "fixed");
            var orig = Mj.D(state, "original");
            object v;
            double before = h.Age;
            if (!orig.ContainsKey(h.StringId))
                orig[h.StringId] = Math.Round(fixedAges.TryGetValue(h.StringId, out v) ? Mj.ToD(v, h.Age) : ChosenAge(h), 2);
            double want;
            if (reset) want = Mj.ToD(orig[h.StringId], h.Age);
            else
            {
                if (double.IsNaN(age) || age < 18 || age > 120) return "السن لازم يكون من 18 لـ 120";
                want = Math.Round(age, 1);
            }
            fixedAges[h.StringId] = want;
            state["fixed"] = fixedAges; state["original"] = orig;
            SetAge(h, want);
            dirty = true; SaveState();
            ok = true;
            var r = GameRules.Active("ages");
            bool kept = r != null && Mj.B(r, "playersFixed", true);
            Log.W("Ages: the owner set " + h.Name + " (" + h.StringId + ") to " + want.ToString("0.#", CultureInfo.InvariantCulture) + " (was " + before.ToString("0.#", CultureInfo.InvariantCulture) + (reset ? ", back to his creation age" : "") + ")");
            return "✓ " + h.Name + " بقى عنده " + want.ToString("0.#", CultureInfo.InvariantCulture) + " سنة" + (reset ? " (عمر إنشاء الشخصية)" : "") + "، وده بقى العمر اللي اختاره."
                 + (kept ? " قاعدة «أعمار الأبطال» هتثبّته عليه." : " خلي بالك: قاعدة «أعمار الأبطال» (أو تثبيت أعمار اللاعبين فيها) مقفولة، فالعمر هيكبر عادي من هنا.");
        }

        // the age the player chose: from the seed (game year of the character creation) or the age he has now,
        // snapped to the character creation choices (20/30/40/50) when it is close to one
        static double ChosenAge(CHero h)
        {
            double baseAge = h.Age;
            try
            {
                if (File.Exists(SeedFile))
                {
                    var seed = Mj.Parse(File.ReadAllText(SeedFile, Encoding.UTF8)) as Dictionary<string, object>;
                    var created = Mj.D(seed, "created");
                    object y;
                    if (created.TryGetValue(h.StringId, out y))
                    {
                        var nowYears = CTime.Now.ToYears;
                        var since = nowYears - Mj.ToD(y, nowYears);
                        if (since > 0 && since < 200) baseAge = h.Age - since;
                    }
                }
            }
            catch (Exception e) { Log.W("Ages: seed: " + e.Message); }
            foreach (var o in Options) if (Math.Abs(baseAge - o) <= 1.5) return o;
            return Math.Max(18, Math.Round(baseAge));
        }

        // ---------------------------------------------------------------- AI back to the campaign start
        static void StartReset(CCampaign cmp, Dictionary<string, CHero> players)
        {
            CTime start;
            try { start = cmp.Models.CampaignTimeModel.CampaignStartTime; } catch { Log.W("Ages: campaign start time not found, no reset"); state["resetDone"] = true; dirty = true; return; }
            resetYears = CTime.Now.ToYears - start.ToYears;
            if (resetYears <= 0.05) { state["resetDone"] = true; dirty = true; Log.W("Ages: the campaign just started, nothing to reset"); return; }
            var q = new Queue<CHero>();
            foreach (var h in cmp.AliveHeroes)
            {
                if (h == null || h.StringId == null || players.ContainsKey(h.StringId)) continue;
                if (!(h.BirthDay < start)) continue;   // born during the campaign: keeps his real age
                q.Enqueue(h);
            }
            resetMoved = resetKeptAdult = resetSkipped = 0;
            resetQueue = q;
            Log.W("Ages: AI heroes go back " + resetYears.ToString("0.0", CultureInfo.InvariantCulture) + " years (campaign start " + start + "): " + q.Count + " hero(es), in batches of 150");
        }

        static void ResetBatch()
        {
            int n = 0;
            while (resetQueue.Count > 0 && n < 150)
            {
                var h = resetQueue.Dequeue(); n++;
                if (h == null || !h.IsAlive) { resetSkipped++; continue; }
                var age = h.Age;
                var want = age - resetYears;
                if (age >= 18 && want < 18) { want = 18; resetKeptAdult++; }
                if (want < 0.1) want = 0.1;
                if (Math.Abs(want - age) < 0.05) { resetSkipped++; continue; }
                SetAge(h, want); resetMoved++;
            }
            if (resetQueue.Count == 0)
            {
                resetQueue = null;
                state["resetDone"] = true; state["resetAt"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                state["resetYears"] = Math.Round(resetYears, 2); dirty = true; SaveState();
                Log.W("Ages: reset done: " + resetMoved + " hero(es) younger by " + resetYears.ToString("0.0", CultureInfo.InvariantCulture) + " years (" + resetKeptAdult + " kept at 18 because they are adults now), " + resetSkipped + " skipped");
            }
        }

        // ---------------------------------------------------------------- v3: families of offline players
        static int heldMoves; static DateTime heldReport = DateTime.MinValue;
        static void HoldOfflineFamilies(Dictionary<string, CHero> players)
        {
            var online = new HashSet<object>();
            foreach (var o in AdminHost.OnlinePlayerHeroes()) { var oh = o as CHero; if (oh != null && oh.Clan != null) online.Add(oh.Clan); }
            var held = Mj.D(state, "familyAge");
            var clans = new HashSet<object>();
            foreach (var p in players.Values) if (p.Clan != null) clans.Add(p.Clan);
            foreach (var co in clans)
            {
                var clan = co as TaleWorlds.CampaignSystem.Clan;
                if (clan == null) continue;
                bool on = online.Contains(clan);
                foreach (var m in clan.Heroes.ToList())
                {
                    if (m == null || !m.IsAlive || string.IsNullOrEmpty(m.StringId) || players.ContainsKey(m.StringId)) continue;
                    double age; try { age = m.Age; } catch { continue; }
                    if (age > 150) continue;
                    if (on) { held[m.StringId] = Math.Round(age, 3); continue; }        // playing: the age runs, remember it
                    object v; double want;
                    if (!held.TryGetValue(m.StringId, out v)) { held[m.StringId] = Math.Round(age, 3); continue; }
                    want = Mj.ToD(v, age);
                    if (age - want > 0.2) { SetAge(m, want); heldMoves++; }                 // offline: back to the held age
                }
            }
            state["familyAge"] = held; dirty = true;
            if (DateTime.UtcNow >= heldReport) { heldReport = DateTime.UtcNow.AddMinutes(30); if (heldMoves > 0) Log.W("Ages: " + heldMoves + " age hold(s) in the last 30 min for families of players who are offline"); heldMoves = 0; }
        }

        // ---------------------------------------------------------------- helpers
        static void SetAge(CHero h, double years)
        {
            h.SetBirthDay(CTime.YearsFromNow(-(float)years));
        }

        // birthday sent again (one hour earlier): a hero born while players were online has no birthday on their games
        static void Resend(CHero h)
        {
            try { SetAge(h, h.Age + 1.0 / (24 * 84)); } catch { }   // one game hour older
        }

        static void Fix1000(CHero h, double age)
        {
            if (!touched.Add("old:" + h.StringId)) return;
            // the server itself has no birthday for him: treat him as born at the campaign start
            double want = 18;
            try { var cmp = CCampaign.Current; want = Math.Max(1, Math.Min(60, CTime.Now.ToYears - cmp.Models.CampaignTimeModel.CampaignStartTime.ToYears)); } catch { }
            SetAge(h, want);
            Log.W("Ages: " + h.Name + " (" + h.StringId + ") had the age " + age.ToString("0", CultureInfo.InvariantCulture) + " on the server (no birthday) -> " + want.ToString("0.#", CultureInfo.InvariantCulture));
        }

        // once after start: the players' clans as the server sees them (age, child, skills) — for the "1000 years,
        // all skills 0" report; every hero of a player clan also gets his birthday sent again
        static void PlayerClanDiag(Dictionary<string, CHero> players)
        {
            var skills = TaleWorlds.CampaignSystem.Extensions.Skills.All;
            var clans = new HashSet<object>();
            foreach (var p in players.Values) if (p.Clan != null) clans.Add(p.Clan);
            foreach (var c in clans.Cast<TaleWorlds.CampaignSystem.Clan>())
            {
                var parts = new List<string>();
                foreach (var h in c.Heroes)
                {
                    if (h == null || !h.IsAlive) continue;
                    int sum = 0;
                    if (skills != null) foreach (var s in skills) { try { sum += h.GetSkillValue(s); } catch { } }
                    parts.Add(h.Name + " " + h.Age.ToString("0.#", CultureInfo.InvariantCulture) + "y" + (h.IsChild ? " child" : "") + " skills " + sum);
                    if (!players.ContainsKey(h.StringId) && touched.Add(h.StringId)) Resend(h);
                }
                Log.W("Ages: clan " + c.Name + ": " + string.Join(", ", parts.ToArray()));
            }
        }

        static void LoadState(CCampaign cmp)
        {
            var id = "";
            try { id = cmp.UniqueGameId ?? ""; } catch { }
            if (state != null && loadedFor == id) return;
            Dictionary<string, object> d = null;
            try { if (File.Exists(StateFile)) d = Mj.Parse(File.ReadAllText(StateFile, Encoding.UTF8)) as Dictionary<string, object>; } catch { }
            if (d == null || Mj.S(d, "campaign", "") != id)
            {
                if (d != null) Log.W("Ages: new campaign (" + id + "), the old chosen ages are not used");
                d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                d["campaign"] = id; d["fixed"] = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase); d["resetDone"] = false;
                dirty = true;
            }
            state = d; loadedFor = id;
        }

        static void SaveState()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(StateFile));
                state["updated"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                File.WriteAllText(StateFile + ".tmp", Jw.Write(state), new UTF8Encoding(false));
                if (File.Exists(StateFile)) File.Delete(StateFile);
                File.Move(StateFile + ".tmp", StateFile);
                dirty = false;
            }
            catch (Exception e) { Log.W("Ages: save: " + e.Message); }
        }
    }
}

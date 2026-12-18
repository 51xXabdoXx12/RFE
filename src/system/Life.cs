// ============================================================================================================
//  Life.cs (v5, 09/12/2026 morning: every new hero's birthday is sent to the players again 15 s after he appears
//  (not only new-borns), and the Studio can send every hero's birthday again (ages 1000+ on the players' games);
//  v4, 09/12/2026: old age from minAge 80 with a chance growing every year, a daily limit, rulers and clan
//  leaders only if allowed, dry run; v3: last grown-up of a clan kept; v2, 08/12/2026 evening: lord cap counts adults only and never touches player clans; deaths journal;
//  executions hook found by type name)
//  (v1, 08/12/2026) - who dies, when, how old, how fast time runs, how many lords the world keeps.
//  Every part is a rule from the Studio (rules-live.json, «قواعد اللعب»), applied the moment it is saved:
//
//    heroDeath   AI heroes die: of old age between minAge and maxAge (our own daily roll, so the Studio decides the
//                ages, not Bannerlord's model), in battle (battleDeath), in childbirth (labor). Real players' heroes
//                NEVER die (wounded instead, HeroGuard). protectFamily: also keep the players' wives/children/companions.
//    executions  AI heroes can be executed (Coop's "executions disabled by the host" is overruled for them).
//                A real player's hero is never executed; his family only if protectFamily is off.
//    heroCap     The world keeps at most maxLords living lords: above it the oldest AI lords (never a player, never a
//                ruler or clan leader unless allowed) die of old age, a few per minute, until the count is back.
//    worldTime   How fast the campaign clock runs (100 = as now, about 81 real seconds per game day). Applied on the
//                server and on every player's game (Campaign.TickMapTime), so armies, days, nights, ages, incomes and
//                Coop's time sync all follow it together.
//    births      Chance that a newborn is a girl (Bannerlord: 50%).
//
//  Reports (server, every 30 min): living lords, children by sex, deaths of the period by cause, newborns by sex.
//  State for the Studio: Admin\state\heroes.json (every living lord: name, clan, kingdom, age, sex, player or not).
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using CHero = TaleWorlds.CampaignSystem.Hero;
using CTime = TaleWorlds.CampaignSystem.CampaignTime;
using CCampaign = TaleWorlds.CampaignSystem.Campaign;
using KillAction = TaleWorlds.CampaignSystem.Actions.KillCharacterAction;

namespace Aurelion.Core
{
    public static class Life
    {
        public const string Version = "6";   // 6 (10/12): lord balance (rule "lordBalance")
        public static volatile bool Server;
        static DateTime nextTick = DateTime.MinValue, nextReport = DateTime.MinValue, nextExport = DateTime.MinValue, nextCap = DateTime.MinValue;
        static int lastDay = -1;
        static readonly Random rnd = new Random();
        [ThreadStatic] static bool ourKill;
        public static bool OurKill { get { return ourKill; } }

        // counters for the 30-minute report
        static int dOld, dCap, dBattle, dExec, dOther, bornBoys, bornGirls;
        static readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        static bool seenReady;

        // ------------------------------------------------------------------ helpers
        public static bool Bo(Dictionary<string, object> d, string k, bool def)
        {
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return def;
            if (v is bool) return (bool)v;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture) != 0; } catch { }
            var s = Convert.ToString(v, CultureInfo.InvariantCulture).Trim().ToLowerInvariant();
            return s == "true" || s == "yes" || s == "on";
        }
        static string F(double x) { return x.ToString("0.#", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ patches
        public static int TryPatch(Harmony h)
        {
            int n = 0;
            try
            {
                // 1. campaign clock (server and players' games)
                var ct = typeof(CCampaign);
                var tm = AccessTools.Method(ct, "TickMapTime");
                if (tm != null && tm.GetParameters().Length == 1 && tm.GetParameters()[0].ParameterType == typeof(float))
                { h.Patch(tm, new HarmonyMethod(typeof(Life).GetMethod("TimePre", BindingFlags.Static | BindingFlags.Public))); n++; }
                else Log.W("Life: Campaign.TickMapTime(float) not found, worldTime OFF");

                // 2. Coop's execution rule (players' games ask it before offering "execute", the server before doing it)
                // v2: found by name in any namespace (the server's Coop build keeps it elsewhere than the source tree)
                Type er = Battle.FindType("GameInterface", "GameInterface.Services.Heroes.HeroExecutionRules");
                if (er == null)
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name != "GameInterface") continue;
                        Type[] ts; try { ts = asm.GetTypes(); } catch (ReflectionTypeLoadException ex) { ts = ex.Types; }
                        foreach (var t in ts) if (t != null && t.Name == "HeroExecutionRules") { er = t; break; }
                    }
                MethodInfo ie = null;
                if (er != null)
                    foreach (var m in er.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        if (m.Name == "IsExecutable" && m.ReturnType == typeof(bool) && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(CHero)) { ie = m; break; }
                if (ie == null)   // v3: any IsExecutable(Hero, ...) in Coop's GameInterface, whatever class holds it
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (asm.GetName().Name != "GameInterface" || ie != null) continue;
                        Type[] ts2; try { ts2 = asm.GetTypes(); } catch (ReflectionTypeLoadException ex2) { ts2 = ex2.Types; }
                        foreach (var t2 in ts2)
                        {
                            if (t2 == null || ie != null) continue;
                            MethodInfo[] ms; try { ms = t2.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); } catch { continue; }
                            foreach (var m2 in ms)
                                if (m2.Name == "IsExecutable" && m2.ReturnType == typeof(bool) && m2.GetParameters().Length >= 1 && m2.GetParameters()[0].ParameterType == typeof(CHero)) { ie = m2; er = t2; break; }
                        }
                    }
                if (er != null && ie == null) Log.W("Life: HeroExecutionRules found (" + er.FullName + ") but IsExecutable has another shape: " + string.Join(", ", er.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Select(m => m.Name + "(" + m.GetParameters().Length + ")").ToArray()));
                if (ie != null)
                { h.Patch(ie, null, new HarmonyMethod(typeof(Life).GetMethod("ExecPost", BindingFlags.Static | BindingFlags.Public)) { priority = Priority.Last }); n++; }
                else Log.W("Life: no IsExecutable(Hero, ...) in Coop found; executions follow Coop's own options in mod-config.json (heroes yes, player clan members yes, players no)");

                // 3. sex of newborns (the pregnancy model's girl chance)
                var pm = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.GameComponents.DefaultPregnancyModel");
                var pg = pm == null ? null : AccessTools.PropertyGetter(pm, "DeliveringFemaleOffspringProbability");
                if (pg != null && pg.ReturnType == typeof(float))
                { h.Patch(pg, null, new HarmonyMethod(typeof(Life).GetMethod("GirlPost", BindingFlags.Static | BindingFlags.Public))); n++; }
                else Log.W("Life: DefaultPregnancyModel.DeliveringFemaleOffspringProbability not found, births rule OFF");
                // 4. v6: lord balance — how often a hero conceives (the pregnancy model's daily chance)
                var pc = pm == null ? null : AccessTools.Method(pm, "GetDailyChanceOfPregnancyForHero");
                if (pc != null && pc.ReturnType == typeof(float)) { h.Patch(pc, null, new HarmonyMethod(typeof(Life).GetMethod("PregPost", BindingFlags.Static | BindingFlags.Public)) { priority = Priority.Last }); n++; }
                else Log.W("Life: DefaultPregnancyModel.GetDailyChanceOfPregnancyForHero not found, lord balance can not slow births (it can still end lords above the top)");

                Log.W("Life v" + Version + ": ready (" + n + "/4 hooks: world time, executions, newborn sex, pregnancy chance (lord balance); deaths and the lord cap run on the server tick)");
                return n;
            }
            catch (Exception e) { Log.W("Life setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        // the campaign clock: 100% = as before
        public static void TimePre(ref float __0)
        {
            try
            {
                var r = GameRules.Active("worldTime");
                if (r == null) return;
                var p = Mj.N(r, "percent", 100);
                if (p <= 0 || Math.Abs(p - 100) < 0.01) return;
                __0 = (float)(__0 * Math.Max(0.05, Math.Min(10.0, p / 100.0)));
            }
            catch { }
        }

        // Coop's IsExecutable(hero, out reason): an AI hero may be executed when the rule is on; a real player never
        public static void ExecPost(object[] __args, ref bool __result)
        {
            try
            {
                if (__args == null || __args.Length < 1) return;
                var hero = __args[0] as CHero;
                if (hero == null) return;
                var r = GameRules.Active("executions");
                if (r == null) return;
                if (HeroGuard.IsRealPlayer(hero)) { __result = false; return; }
                if (Bo(r, "protectFamily", false) && HeroGuard.InPlayerClan(hero)) { __result = false; return; }
                if (!Bo(r, "ai", true)) return;
                __result = true;
            }
            catch { }
        }

        public static void GirlPost(ref float __result)
        {
            try
            {
                var r = GameRules.Active("births");
                if (r == null) return;
                __result = (float)Math.Max(0, Math.Min(1, Mj.N(r, "girlPercent", 50) / 100.0));
            }
            catch { }
        }

        // asked by HeroGuard.CanDiePostfix for a hero that is NOT protected: what does the Studio say for this cause?
        // returns null = leave the game's answer, true/false = this answer
        public static bool? CanDie(CHero h, string cause)
        {
            var r = GameRules.Active("heroDeath");
            if (r == null) return null;
            switch (cause)
            {
                case "DiedOfOldAge": return ourKill || Bo(r, "gameOldAge", false);   // old age comes from our schedule only, unless allowed
                case "DiedInBattle": return Bo(r, "battle", true);
                case "DiedInLabor": return Bo(r, "labor", false);
                case "Executed": { var e = GameRules.Active("executions"); return e != null && Bo(e, "ai", true); }
                default: return null;
            }
        }

        // ------------------------------------------------------------------ server tick (every second from Battle.ServerTick)
        public static void Tick()
        {
            Server = true;
            var now = DateTime.UtcNow;
            if (now < nextTick) return;
            nextTick = now.AddSeconds(2);
            var cmp = CCampaign.Current;
            if (cmp == null) return;
            try { Count(cmp); } catch { }
            try { Deaths(cmp); } catch (Exception e) { Log.W("Life: deaths: " + (e.InnerException ?? e).Message); }
            if (now >= nextCap) { nextCap = now.AddSeconds(Math.Max(5, 60 / Math.Max(1, CapPerMinute()))); try { Cap(cmp); } catch (Exception e) { Log.W("Life: lord cap: " + (e.InnerException ?? e).Message); } }
            if (now >= nextBalance) { nextBalance = now.AddSeconds(60); try { Balance(cmp, now); } catch (Exception e) { Log.W("Life: lord balance: " + (e.InnerException ?? e).Message); } }
            try { Births(now); } catch (Exception e) { Log.W("Life: birthdays: " + (e.InnerException ?? e).Message); }
            if (now >= nextYoung) { nextYoung = now.AddSeconds(60); try { Young(cmp); } catch (Exception e) { Log.W("Life: young skills: " + (e.InnerException ?? e).Message); } }
            if (now >= nextExport) { nextExport = now.AddMinutes(5); try { Export(cmp); } catch (Exception e) { Log.W("Life: heroes.json: " + (e.InnerException ?? e).Message); } }
            if (now >= nextReport) { nextReport = now.AddMinutes(30); try { Report(cmp); } catch (Exception e) { Log.W("Life: report: " + (e.InnerException ?? e).Message); } }
        }

        // v2 rule youngSkills: a hero who just grew up (ageFrom..ageTo) with almost no skills (sum < minTotal) gets
        // percent% of the better parent's level in every skill (at least floor). Players' children grow up without
        // the education choices on the server, so they came out with 0 skills. Real players are never touched.
        static DateTime nextYoung = DateTime.MinValue;
        static readonly HashSet<string> youngDone = new HashSet<string>();
        static void Young(CCampaign cmp)
        {
            var r = GameRules.Active("youngSkills");
            if (r == null) return;
            double from = Mj.N(r, "ageFrom", 16), to = Mj.N(r, "ageTo", 30), minTotal = Mj.N(r, "minTotal", 200), pct = Mj.N(r, "percent", 60), floor = Mj.N(r, "floor", 15);
            bool familyOnly = Bo(r, "playersFamilyOnly", false);
            var all = TaleWorlds.CampaignSystem.Extensions.Skills.All;
            int done = 0;
            foreach (var h in cmp.AliveHeroes.ToList())
            {
                if (done >= 10) break;
                if (h == null || h.IsChild || h.StringId == null || youngDone.Contains(h.StringId) || h.HeroDeveloper == null) continue;
                double age; try { age = h.Age; } catch { continue; }
                if (age < from || age > to) continue;
                if (HeroGuard.IsRealPlayer(h)) continue;
                if (familyOnly && !HeroGuard.InPlayerClan(h)) continue;
                int sum = 0; foreach (var sk in all) sum += h.GetSkillValue(sk);
                if (sum >= minTotal) { youngDone.Add(h.StringId); continue; }
                int raised = 0;
                foreach (var sk in all)
                {
                    int best = 0;
                    try { if (h.Father != null) best = Math.Max(best, h.Father.GetSkillValue(sk)); } catch { }
                    try { if (h.Mother != null) best = Math.Max(best, h.Mother.GetSkillValue(sk)); } catch { }
                    int want = (int)Math.Max(floor, Math.Round(best * pct / 100.0));
                    if (want > 300) want = 300;
                    if (want > h.GetSkillValue(sk)) { h.HeroDeveloper.SetInitialSkillLevel(sk, want); raised++; }
                }
                youngDone.Add(h.StringId); done++;
                Log.W("Life: " + (h.Name == null ? h.StringId : h.Name.ToString()) + " (" + h.StringId + ", " + age.ToString("0", CultureInfo.InvariantCulture) + " y) grew up with " + sum + " skill points; " + raised + " skills raised from the parents");
            }
        }


        // ------------------------------------------------------------------ v5: birthdays to the players' games
        // Coop creates a new hero on the players' games without his birthday, so their game counts his age from year
        // 0 (about 1140 now: "1000+"); a dead hero's age (death day - birthday) shows the same. The server has the
        // right birthday: writing it again (one game hour earlier) makes Coop send it (HeroFieldPatches.BirthDayIntercept).
        static readonly Queue<KeyValuePair<CHero, DateTime>> birthQ = new Queue<KeyValuePair<CHero, DateTime>>();
        static readonly Queue<CHero> resyncQ = new Queue<CHero>();
        static int resent, resyncDone, resyncTotal;
        static void Resend(CHero h)
        {
            if (h == null) return;
            h.SetBirthDay(h.BirthDay - CTime.Hours(1));
            resent++;
        }
        static void Births(DateTime now)
        {
            int k = 0;
            lock (birthQ)
                while (birthQ.Count > 0 && birthQ.Peek().Value <= now && k < 10)
                {
                    var h = birthQ.Dequeue().Key; k++;
                    try { Resend(h); } catch { }
                }
            k = 0;
            while (resyncQ.Count > 0 && k < 20)
            {
                var h = resyncQ.Dequeue(); k++;
                try { Resend(h); resyncDone++; } catch { }
                if (resyncQ.Count == 0) Log.W("Life: ages sent again to the players for " + resyncDone + " of " + resyncTotal + " heroes (alive and dead)");
            }
        }
        // Studio (realm op "ages-resync"): every hero's birthday again, 10 a second; also lists heroes whose age is
        // wrong on the server itself (above 150 or below 0) without changing them
        public static string ResyncAges(out bool ok)
        {
            ok = false;
            var cmp = CCampaign.Current;
            if (cmp == null) return "الحملة مش شغالة";
            if (resyncQ.Count > 0) return "لسه شغال: فاضل " + resyncQ.Count + " بطل";
            var bad = new List<string>();
            int n = 0;
            foreach (var list in new IEnumerable<CHero>[] { cmp.AliveHeroes, cmp.DeadOrDisabledHeroes })
                foreach (var h in list.ToList())
                {
                    if (h == null) continue;
                    resyncQ.Enqueue(h); n++;
                    double age; try { age = h.Age; } catch { continue; }
                    if (age > 150 || age < 0) bad.Add((h.Name == null ? h.StringId : h.Name.ToString()) + " (" + h.StringId + ", " + F(age) + (h.IsAlive ? "" : ", ميت") + ")");
                }
            resyncDone = 0; resyncTotal = n;
            Log.W("Life: sending the ages of " + n + " heroes to the players again; wrong on the server itself: " + bad.Count + (bad.Count > 0 ? " — " + string.Join(", ", bad.Take(30).ToArray()) : ""));
            ok = true;
            return "✓ " + n + " بطل (عايش وميت) أعمارهم بتتبعت للاعبين تاني، 10 في الثانية (حوالي " + Math.Max(1, n / 600) + " دقيقة)." + (bad.Count == 0 ? " مفيش ولا عمر غلط على السيرفر نفسه." : " على السيرفر نفسه " + bad.Count + " عمر غلط (في اللوج)، ما اتغيروش.");
        }

        // newborns by sex (a hero not seen before and younger than one year)
        static void Count(CCampaign cmp)
        {
            foreach (var h in cmp.AliveHeroes)
            {
                if (h == null || h.StringId == null) continue;
                if (!seen.Add(h.StringId)) continue;
                if (!seenReady) continue;
                lock (birthQ) birthQ.Enqueue(new KeyValuePair<CHero, DateTime>(h, DateTime.UtcNow.AddSeconds(15)));   // v5
                double age; try { age = h.Age; } catch { continue; }
                if (age < 1) { if (h.IsFemale) bornGirls++; else bornBoys++; }
            }
            seenReady = true;
        }

        static bool AiAdult(CHero h)
        {
            if (h == null || !h.IsAlive || h.IsChild) return false;
            if (h.HeroDeveloper == null) return false;     // v5: a broken hero (no skills/developer) is never touched
            if (h.StringId == "main_hero") return false;   // v3: the server's own placeholder hero (owns the server's game state)
            if (LastAdult(h)) return false;
            return !HeroGuard.ProtectedFromDeath(h);
        }

        // v3 (09/12): the game ends a clan whose last grown-up dies, and every child of that clan dies with it ("Lost").
        // On 08/12 three noble clans (Maneolis, Vetranis, dey Folcun) and 18 of their children ended that way after
        // their old leader died of age. A clan's last grown-up (alive, not a child, not a prisoner-only case) never
        // ends by our rules; heroes outside any clan (notables, wanderers) are not affected.
        static readonly HashSet<string> lastAdultNoted = new HashSet<string>();
        static bool LastAdult(CHero h)
        {
            var c = h.Clan;
            if (c == null || c.IsEliminated) return false;
            try { if (c.IsBanditFaction) return false; } catch { }
            bool listed = false;
            foreach (var o in c.Heroes)
            {
                if (o == h) listed = true;
                else if (o != null && o.IsAlive && !o.IsChild) return false;
            }
            // 14/12: just after a load the clan's own hero list is still empty (1,375 lines "last grown-up" at the 05:31
            // start): not known yet = kept alive, but no line
            if (!listed) return true;
            if (lastAdultNoted.Add(h.StringId)) Log.W("Life: " + (h.Name == null ? h.StringId : h.Name.ToString()) + " is the last grown-up of " + c.Name + ": kept alive (his death would end the clan and its children)");
            return true;
        }

        // v4 (09/12/2026, after 5 kingdom rulers and many clan leaders died in one night): old age, balanced.
        //   - nobody dies of old age below minAge (Studio, default 80);
        //   - from minAge on, the chance in a game year starts at yearPercent and grows by stepPercent per year of age;
        //     at maxAge (0 = no ceiling) the hero dies for sure;
        //   - at most maxPerDay old-age deaths per game day for the whole world (the rest wait for the next days);
        //   - kingdom rulers and clan leaders die only if the Studio allows it (rulersDie / leadersDie);
        //   - never a real player, never main_hero, never the last grown-up of a clan (v3), never a child;
        //   - dryRun: nobody dies, the log says who would have died (to check the numbers on the real world first).
        static readonly List<CHero> dueToDie = new List<CHero>();
        static int diedToday, wouldDie, lastSkipDay = -1;
        static readonly HashSet<string> dryDead = new HashSet<string>(StringComparer.Ordinal);   // dry run: counted once each
        public static bool KingdomRuler(CHero h)
        {
            try { var c = h.Clan; var k = c == null ? null : c.Kingdom; return k != null && k.Leader == h; } catch { return false; }
        }
        public static bool ClanLeader(CHero h)
        {
            try { var c = h.Clan; return c != null && c.Leader == h; } catch { return false; }
        }
        // may our old-age rule take this hero (age aside)?
        static bool OldAgeAllowed(CHero h, Dictionary<string, object> r)
        {
            if (!AiAdult(h)) return false;
            if (KingdomRuler(h)) return Bo(r, "rulersDie", false);
            if (ClanLeader(h)) return Bo(r, "leadersDie", false);
            return true;
        }
        static void Deaths(CCampaign cmp)
        {
            var r = GameRules.Active("heroDeath");
            if (r == null) { dueToDie.Clear(); return; }
            if (belowFloor) { dueToDie.Clear(); return; }   // v6 lord balance: under its minimum nobody dies of our old-age rule
            int day = (int)Math.Floor(CTime.Now.ToDays);
            int perDay = (int)Math.Max(0, Math.Min(50, Mj.N(r, "maxPerDay", 2)));
            bool dry = Bo(r, "dryRun", true);
            if (!dry && dryDead.Count > 0) dryDead.Clear();
            if (day != lastDay)
            {
                bool first = lastDay < 0;
                lastDay = day;
                diedToday = 0;
                dueToDie.Clear();
                if (!first)
                {
                    double minAge = Math.Max(40, Mj.N(r, "minAge", 80));
                    double maxAge = Mj.N(r, "maxAge", 130);
                    if (maxAge > 0 && maxAge <= minAge) maxAge = minAge + 1;
                    double start = Math.Max(0, Math.Min(100, Mj.N(r, "yearPercent", 3))) / 100.0;
                    double step = Math.Max(0, Math.Min(100, Mj.N(r, "stepPercent", 3))) / 100.0;
                    double daysPerYear = 84;
                    try { daysPerYear = CTime.DaysInYear; } catch { }
                    var sure = new List<CHero>(); var rolled = new List<CHero>();
                    foreach (var h in cmp.AliveHeroes)
                    {
                        if (h == null) continue;
                        double age; try { age = h.Age; } catch { continue; }
                        if (age < minAge) continue;
                        if (!OldAgeAllowed(h, r)) continue;
                        if (dry && h.StringId != null && dryDead.Contains(h.StringId)) continue;
                        if (maxAge > 0 && age >= maxAge) { sure.Add(h); continue; }
                        double yearly = Math.Min(0.999, start + step * Math.Floor(age - minAge));
                        double daily = 1 - Math.Pow(1 - yearly, 1.0 / daysPerYear);
                        if (rnd.NextDouble() < daily) rolled.Add(h);
                    }
                    // the oldest of the sure ones first, then the rolled ones in random order; cut at maxPerDay
                    sure.Sort((a, b) => { double x = 0, y = 0; try { x = a.Age; y = b.Age; } catch { } return y.CompareTo(x); });
                    for (int i = rolled.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); var t = rolled[i]; rolled[i] = rolled[j]; rolled[j] = t; }
                    dueToDie.AddRange(sure); dueToDie.AddRange(rolled);
                    int over = dueToDie.Count - perDay;
                    if (over > 0)
                    {
                        dueToDie.RemoveRange(perDay, over);
                        if (lastSkipDay != day) { lastSkipDay = day; Log.W("Life: " + (over + perDay) + " heroes were due to die of old age today; " + perDay + " (the day's limit) go, " + over + " wait for the next days"); }
                    }
                }
            }
            // one per tick (every 2 s), so no single frame carries many deaths
            while (dueToDie.Count > 0)
            {
                var h = dueToDie[0]; dueToDie.RemoveAt(0);
                if (h == null || !h.IsAlive || !OldAgeAllowed(h, r)) continue;
                if (diedToday >= perDay) { dueToDie.Clear(); break; }
                diedToday++;
                double age = 0; try { age = h.Age; } catch { }
                var what = (h.Name == null ? h.StringId : h.Name.ToString()) + " (" + h.StringId + ", " + F(age) + " y, " + (h.Clan == null ? "no clan" : h.Clan.Name.ToString()) + (KingdomRuler(h) ? ", kingdom ruler" : ClanLeader(h) ? ", clan leader" : "") + ")";
                if (dry) { wouldDie++; if (h.StringId != null) dryDead.Add(h.StringId); Log.W("Life: [dry run] would die of old age: " + what); break; }
                if (KillOld(h, Bo(r, "notify", false))) { dOld++; Log.W("Life: died of old age: " + what); }
                break;
            }
        }

        // v2: Studio "شيل اللورد" (commands\*.json action hero-kill): an AI hero dies of old age now. Real players never.
        public static string KillById(string id, out bool ok)
        {
            ok = false;
            var cmp = CCampaign.Current;
            if (cmp == null) return "الحملة مش شغالة";
            if (id.StartsWith("Hero_", StringComparison.Ordinal)) id = id.Substring(5);
            CHero h = null;
            foreach (var x in cmp.AliveHeroes) if (x != null && x.StringId == id) { h = x; break; }
            if (h == null) return "البطل مش موجود أو ميت: " + id;
            if (HeroGuard.IsRealPlayer(h)) return "ده لاعب حقيقي، مش هيتشال";
            if (h.StringId == "main_hero") return "ده بطل السيرفر نفسه (main_hero)، مش هيتشال";
            if (!h.IsChild && LastAdult(h)) return h.Name + " آخر كبير في عشيرة " + h.Clan.Name + ": لو مات العشيرة كلها هتنتهي وعيالها يموتوا. مش هيتشال";
            HeroGuard.AllowOnce(h.StringId);
            var name = h.Name == null ? id : h.Name.ToString();
            ok = KillOld(h, false, "studio");
            if (ok) { Log.W("Life: " + name + " (" + id + ") removed from the Studio"); }
            return ok ? "✓ " + name + " اتشال" : "اللعبة رفضت تموّت " + name;
        }

        [ThreadStatic] static string killWhy;
        static bool KillOld(CHero h, bool notify) { return KillOld(h, notify, "oldAge"); }
        static bool KillOld(CHero h, bool notify, string why)
        {
            if (h == null || !h.IsAlive) return false;
            if (h.CharacterObject == null) { Log.W("Life: " + h.StringId + " has no CharacterObject, not ended (" + why + ")"); return false; }
            ourKill = true; killWhy = why;
            try { KillAction.ApplyByOldAge(h, notify); return !h.IsAlive; }
            catch (Exception e) { Log.W("Life: could not end " + h.Name + " (" + h.StringId + "): " + (e.InnerException ?? e).Message); return false; }
            finally { ourKill = false; killWhy = null; }
        }

        // v2: every death of a hero that is not protected (HeroGuard.KillPrefix calls this before the game kills him):
        // one line in Admin\state\deaths.jsonl (the Studio's lords page shows it). why = cap / oldAge / studio / game.
        static string DeathsFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "deaths.jsonl"); } }
        public static void Journal(object victim, string cause, string killer)
        {
            try
            {
                var h = victim as CHero;
                if (h == null || !Server) return;
                var d = new Dictionary<string, object>();
                d["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                try { d["gameDate"] = CTime.Now.ToString(); } catch { }
                d["id"] = h.StringId; d["name"] = h.Name == null ? "" : h.Name.ToString();
                double age = 0; try { age = h.Age; } catch { }
                d["age"] = Math.Round(age, 1); d["female"] = h.IsFemale; d["child"] = h.IsChild;
                d["clan"] = h.Clan == null ? "" : h.Clan.Name.ToString();
                d["kingdom"] = h.Clan == null || h.Clan.Kingdom == null ? "" : h.Clan.Kingdom.Name.ToString();
                d["cause"] = cause ?? ""; d["why"] = ourKill ? (killWhy ?? "aurelion") : "game"; d["killer"] = killer ?? "";
                d["playerClan"] = HeroGuard.InPlayerClan(h);
                // 14/12: an AI lord's full record (skills, traits, template, family) to lord-archive.jsonl, to bring him back one day
                try { WorldBalance.ArchiveDeath(h, cause, ourKill ? (killWhy ?? "aurelion") : "game"); } catch { }
                var f = DeathsFile;
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                if (File.Exists(f) && new FileInfo(f).Length > 2 * 1024 * 1024)
                {
                    var old = f + ".1"; if (File.Exists(old)) File.Delete(old); File.Move(f, old);
                }
                File.AppendAllText(f, Jw.Write(d).Replace("\r", "").Replace("\n", " ") + "\n", new UTF8Encoding(false));
            }
            catch { }
        }

        static int CapPerMinute() { var r = GameRules.Active("heroCap"); return r == null ? 1 : (int)Math.Max(1, Math.Min(120, Mj.N(r, "perMinute", 20))); }

        static bool IsRuler(CHero h)
        {
            try
            {
                var c = h.Clan;
                if (c == null) return false;
                if (c.Leader == h) return true;
                var k = c.Kingdom;
                return k != null && k.Leader == h;
            }
            catch { return false; }
        }

        // v2 (08/12, after v1 ended ~870 adult lords): the cap counts ADULT lords only (children never counted, never
        // ended) and ends only AI lords: never a real player, never anyone of a player's clan (wives, children,
        // companions die of age or in battle only), never a ruler or clan leader unless allowed, never younger than
        // minAge. Oldest first, one per call (perMinute calls a minute). When nobody is left to end, it says so once.
        static bool capStuck;
        static void Cap(CCampaign cmp)
        {
            var r = GameRules.Active("heroCap");
            if (r == null) { capStuck = false; return; }
            int max = (int)Math.Max(50, Mj.N(r, "maxLords", 1200));
            bool leaders = Bo(r, "allowLeaders", false);
            double minAge = Math.Max(18, Mj.N(r, "minAge", 50));
            int adults = 0; CHero oldest = null; double oldestAge = -1;
            foreach (var h in cmp.AliveHeroes)
            {
                if (h == null || !h.IsLord || h.IsChild) continue;
                adults++;
                if (HeroGuard.IsRealPlayer(h) || HeroGuard.InPlayerClan(h)) continue;
                if (!leaders && IsRuler(h)) continue;
                if (h.CharacterObject == null || h.StringId == "main_hero") continue;
                double age; try { age = h.Age; } catch { continue; }
                if (age < minAge) continue;
                if (age > oldestAge && !LastAdult(h)) { oldestAge = age; oldest = h; }
            }
            if (adults <= max) { capStuck = false; return; }
            if (oldest == null)
            {
                if (!capStuck) { capStuck = true; Log.W("Life: lord cap " + max + ": " + adults + " adult lords, but no AI lord of " + F(minAge) + "+ (outside player clans, not a leader) is left to end; waiting"); }
                return;
            }
            capStuck = false;
            var name = oldest.Name == null ? oldest.StringId : oldest.Name.ToString();
            if (KillOld(oldest, false, "cap")) { dCap++; Log.W("Life: lord cap " + max + ": " + adults + " adult lords; ended " + name + " (" + oldest.StringId + ", " + F(oldestAge) + ")"); }
        }

        // ------------------------------------------------------------------ v6 (10/12): lord balance (rule "lordBalance")
        // Ahmed: keep the world between about 1200 and 1800 lords, no mass dying. Births are the main tool, not deaths:
        //   counted = adult lords (+ the lords' children, who will be lords, unless count = "adults")
        //   counted <= slowFrom          -> AI births as the game makes them
        //   slowFrom..max                -> AI pregnancy chance goes down step by step (linear) to 0
        //   counted >= max               -> no new AI pregnancies
        //   real players' clans          -> births untouched (option playersBirths, on), always
        //   adults < min                 -> births back to 100% AND our old-age deaths wait (nobody dies of age)
        //   adults > hardMax             -> the oldest AI lord (minAge+, never a player's clan or a clan's last grown-up;
        //                                   kingdom rulers / clan leaders only if rulersDie / leadersDie, off by default) dies of old age, perHour at most (slow, never a wave)
        // Report every 30 min with the Life line: "lord balance <state>". Deaths it causes: deaths.jsonl why=balance.
        static double birthFactor = 1.0; static bool belowFloor; static string balState = "off"; static int dBalance;
        static DateTime nextBalance = DateTime.MinValue, nextBalanceKill = DateTime.MinValue;
        public static void PregPost(CHero hero, ref float __result)
        {
            try
            {
                if (!Server || __result <= 0 || hero == null) return;
                if (birthFactor >= 0.999) return;
                var r = GameRules.Active("lordBalance");
                if (r == null) return;
                bool players = HeroGuard.InPlayerClan(hero);
                try { if (!players && hero.Spouse != null) players = HeroGuard.InPlayerClan(hero.Spouse); } catch { }
                if (players && Bo(r, "playersBirths", true)) return;
                __result = (float)(__result * birthFactor);
            }
            catch { }
        }
        static void Balance(CCampaign cmp, DateTime now)
        {
            var r = GameRules.Active("lordBalance");
            if (r == null) { birthFactor = 1; belowFloor = false; balState = "off"; return; }
            int min = (int)Math.Max(0, Mj.N(r, "min", 1200)), slow = (int)Math.Max(0, Mj.N(r, "slowFrom", 1500)), max = (int)Math.Max(1, Mj.N(r, "max", 1800));
            int hard = (int)Mj.N(r, "hardMax", 1800);
            bool withKids = Mj.S(r, "count", "all") != "adults";
            double perHour = Math.Max(0, Math.Min(60, Mj.N(r, "perHour", 4))), minAge = Math.Max(18, Mj.N(r, "minAge", 50));
            if (slow > max) slow = max;
            bool rulersDie = Bo(r, "rulersDie", false), leadersDie = Bo(r, "leadersDie", false);   // Studio: protected by default
            int adults = 0, kids = 0; CHero oldest = null; double oldestAge = -1;
            foreach (var h in cmp.AliveHeroes)
            {
                if (h == null || !h.IsLord) continue;
                if (h.IsChild) { kids++; continue; }
                adults++;
                if (hard <= 0 || HeroGuard.IsRealPlayer(h) || HeroGuard.InPlayerClan(h) || h.CharacterObject == null || h.StringId == "main_hero" || h.HeroDeveloper == null) continue;
                double age; try { age = h.Age; } catch { continue; }
                if (age < minAge || age <= oldestAge) continue;
                if (KingdomRuler(h) ? !rulersDie : ClanLeader(h) && !leadersDie) continue;   // kings / clan leaders: only if allowed
                if (LastAdult(h)) continue;
                oldestAge = age; oldest = h;
            }
            int counted = withKids ? adults + kids : adults;
            belowFloor = adults < min;
            if (belowFloor || counted <= slow) birthFactor = 1;
            else if (counted >= max) birthFactor = 0;
            else birthFactor = (max - counted) / (double)Math.Max(1, max - slow);
            balState = (withKids ? adults + "+" + kids + " children" : adults + " adults") + " -> births " + F(birthFactor * 100) + "%" + (belowFloor ? ", under the minimum: no old-age deaths" : "") + (hard > 0 && adults > hard ? ", over the top" : "");
            if (hard > 0 && adults > hard && perHour > 0 && now >= nextBalanceKill)
            {
                nextBalanceKill = now.AddSeconds(3600.0 / perHour);
                if (oldest == null) { Log.W("Life: lord balance: " + adults + " adult lords (top " + hard + "), but no AI lord of " + F(minAge) + "+ outside player clans and not leading is left to end; waiting"); return; }
                var name = oldest.Name == null ? oldest.StringId : oldest.Name.ToString();
                if (KillOld(oldest, false, "balance")) { dBalance++; Log.W("Life: lord balance: " + adults + " adult lords (top " + hard + "); ended " + name + " (" + oldest.StringId + ", " + F(oldestAge) + ")"); }
            }
        }

        public static void Died(string cause)
        {
            switch (cause)
            {
                case "DiedInBattle": dBattle++; break;
                case "Executed": dExec++; break;
                case "DiedOfOldAge": break;   // counted where we cause it
                default: dOther++; break;
            }
        }

        static void Report(CCampaign cmp)
        {
            int lords = 0, kids = 0, boys = 0, girls = 0, players = 0;
            foreach (var h in cmp.AliveHeroes)
            {
                if (h == null) continue;
                if (h.IsLord) lords++;
                if (HeroGuard.IsRealPlayer(h)) players++;
                if (h.IsChild) { kids++; if (h.IsFemale) girls++; else boys++; }
            }
            Log.W("Life: " + lords + " living lords (" + players + " real players); children " + kids + " (" + boys + " boys, " + girls + " girls); last 30 min: died of old age " + dOld + ", lord cap " + dCap + ", in battle " + dBattle + ", executed " + dExec + ", balance " + dBalance + ", other " + dOther + "; born " + (bornBoys + bornGirls) + " (" + bornBoys + " boys, " + bornGirls + " girls)"
                + "; rules: death " + (GameRules.Active("heroDeath") != null ? (Bo(GameRules.Active("heroDeath"), "dryRun", true) ? "dry run" : "on") : "off") + ", executions " + (GameRules.Active("executions") != null ? "on" : "off") + ", lord cap " + (GameRules.Active("heroCap") != null ? "on" : "off") + ", lord balance " + balState + ", world time " + (GameRules.Active("worldTime") != null ? F(Mj.N(GameRules.Active("worldTime"), "percent", 100)) + "%" : "100%"));
            dOld = dCap = dBattle = dExec = dOther = bornBoys = bornGirls = wouldDie = dBalance = 0;
        }

        // every living lord, for the Studio's heroes page
        static void Export(CCampaign cmp)
        {
            var sb = new StringBuilder();
            sb.Append("{\"at\":\"").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append("\",\"heroes\":[");
            bool firstH = true;
            foreach (var h in cmp.AliveHeroes)
            {
                if (h == null || (!h.IsLord && !HeroGuard.IsRealPlayer(h))) continue;
                string clan = "", kingdom = "", spouse = "", father = "", mother = "";
                try { if (h.Clan != null) clan = h.Clan.Name.ToString(); } catch { }
                try { if (h.Clan != null && h.Clan.Kingdom != null) kingdom = h.Clan.Kingdom.Name.ToString(); } catch { }
                try { if (h.Spouse != null) spouse = h.Spouse.Name.ToString(); } catch { }
                try { if (h.Father != null) father = h.Father.Name.ToString(); } catch { }
                try { if (h.Mother != null) mother = h.Mother.Name.ToString(); } catch { }
                double age = 0; try { age = h.Age; } catch { }
                if (!firstH) sb.Append(','); firstH = false;
                sb.Append("{\"id\":").Append(Q(h.StringId)).Append(",\"name\":").Append(Q(h.Name == null ? "" : h.Name.ToString()))
                  .Append(",\"clan\":").Append(Q(clan)).Append(",\"kingdom\":").Append(Q(kingdom))
                  .Append(",\"age\":").Append(age.ToString("0.0", CultureInfo.InvariantCulture))
                  .Append(",\"female\":").Append(h.IsFemale ? "true" : "false")
                  .Append(",\"child\":").Append(h.IsChild ? "true" : "false")
                  .Append(",\"player\":").Append(HeroGuard.IsRealPlayer(h) ? "true" : "false")
                  .Append(",\"ruler\":").Append(IsRuler(h) ? "true" : "false")
                  .Append(",\"spouse\":").Append(Q(spouse)).Append(",\"father\":").Append(Q(father)).Append(",\"mother\":").Append(Q(mother)).Append('}');
            }
            sb.Append("]}");
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state");
            Directory.CreateDirectory(dir);
            var f = Path.Combine(dir, "heroes.json");
            File.WriteAllText(f + ".tmp", sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(f)) File.Delete(f);
            File.Move(f + ".tmp", f);
        }
        static string Q(string s)
        {
            if (s == null) return "\"\"";
            var b = new StringBuilder("\"");
            foreach (var c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
    }
}

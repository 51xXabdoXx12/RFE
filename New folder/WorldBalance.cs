// =====================================================================================================================
//  system/WorldBalance.cs  v1 (13/12/2026) — world balance for the kingdoms era: fewer lords, bigger armies, richer
//  villages and towns, dearer goods, capped caravans and births. Every part is its own Studio rule (الخريطة والتوازن);
//  a rule that is off changes nothing. Model hooks run on the server AND on players' games (same numbers both sides:
//  prices are shown on the player's game); births, caravans and the lord trim are decided on the server only.
//
//    volunteers  {fillPercent, tierUp, rollsPerDay}  (15/12: rollsPerDay = the daily recruit refill runs N times)            how fast village/town notables get new recruits, and recruits one or
//                                                  more tiers higher (the troop's first upgrade line)
//    economy     {villageProduction, villageFood, prices, caravanGold, fiefIncome, villageIncome, townGold, villageGold,
//                 goldFillPercent}  (15/12: owners' income from towns/castles/villages, and the market gold of towns and
//                 villages refilled every day toward townGold / villageGold, scaled by prosperity / hearths)
//                                                  village goods and food per day, every buy/sell price, a new caravan's
//                                                  trade gold. Town prosperity and taxes stay on the existing rules
//                                                  «الرخاء» and «الضرايب» (raise them there).
//    armies      {lordParty, caravanParty, playersToo}
//                                                  party size of AI lords (and players' if playersToo) and of caravans
//    caravans    {playerBase, perTier, playerMax, aiPerClan}
//                                                  how many caravans a clan may run: players start with playerBase, +perTier
//                                                  per clan tier, never above playerMax; AI clans aiPerClan
//    births      {clanMaxAdults, worldMin, worldMax, playerChildren}
//                                                  AI clans with clanMaxAdults grown-up lords have no more children; AI
//                                                  births stop when the world has worldMax lords and start again under
//                                                  worldMin; a real player (or his wife) has at most playerChildren living
//                                                  children (one wife: Bannerlord's own rule)
//    lordTrim    {run, dryRun, perClan, perMinute, job, mode, restoreBelow, restoreAll}   v2 (14/12): mode "reserve" (default)
//                                                  = the extra lords leave the game but stay in Admin\state\lord-reserve.json
//                                                  and come back by themselves when their clan falls under restoreBelow
//                                                  ONE time (per job name): every AI clan above perClan grown-up lords goes
//                                                  down to perClan. Kept: the clan leader, his wife and children, rulers,
//                                                  office holders, party leaders, governors, players and their families.
//                                                  The others die of old age, oldest first, perMinute at a time. dryRun
//                                                  (default) only writes the plan: Admin\state\lord-trim-plan.json. Meant
//                                                  for the twin first, then the real world at the reset.
//  Report every 30 min: lords, AI births on/off and why, caravans refused, trim progress.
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
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Actions;
using EN = TaleWorlds.CampaignSystem.ExplainedNumber;

namespace Aurelion.Core
{
    public static class WorldBalance
    {
        public const string Version = "2";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static readonly TaleWorlds.Localization.TextObject Tag = new TaleWorlds.Localization.TextObject("Aurelion");
        static object patchedCampaign; static Harmony harmony;
        static readonly HashSet<MethodBase> done = new HashSet<MethodBase>();

        static readonly string[][] Targets =
        {
            new[] { "VolunteerModel", "GetDailyVolunteerProductionProbability", "3", "VolunteerProbPost" },
            new[] { "VolunteerModel", "GetBasicVolunteer", "1", "BasicVolunteerPost" },
            new[] { "VillageProductionCalculatorModel", "CalculateDailyProductionAmount", "2", "VillageProdPost" },
            new[] { "VillageProductionCalculatorModel", "CalculateDailyFoodProductionAmount", "1", "VillageFoodPost" },
            new[] { "TradeItemPriceFactorModel", "GetPrice", "7", "PricePost" },
            new[] { "CaravanModel", "GetInitialTradeGold", "3", "CaravanGoldPost" },
            new[] { "SettlementTaxModel", "CalculateTownTax", "2", "TownTaxPost" },                   // 15/12: economy.fiefIncome (towns and castles)
            new[] { "SettlementTaxModel", "CalculateVillageTaxFromIncome", "2", "VillageTaxPost" },   // 15/12: economy.villageIncome
            new[] { "CaravanModel", "CanHeroCreateCaravan", "1", "CanCaravanPost" },
            new[] { "PartySizeLimitModel", "GetPartyMemberSizeLimit", "3", "PartySizePost" },
            new[] { "PregnancyModel", "GetDailyChanceOfPregnancyForHero", "1", "PregnancyPost" },
            new[] { "PartyWageModel", "GetTotalWage", "3", "LordWagePost" },   // v2 (14/12): AI lord parties' wages (armies.lordWage)
        };

        // AdminHost.Tick, server and players' games
        public static void Patch()
        {
            var camp = Campaign.Current;
            if (camp == null || ReferenceEquals(camp, patchedCampaign)) return;
            var models = camp.Models; if (models == null) return;
            patchedCampaign = camp;
            if (harmony == null) harmony = new Harmony("aurelion.worldbalance");
            int ok = 0; var miss = new List<string>();
            foreach (var t in Targets)
            {
                try
                {
                    var prop = models.GetType().GetProperty(t[0], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    var model = prop == null ? null : prop.GetValue(models, null);
                    int n = int.Parse(t[2]);
                    MethodInfo m = null;
                    for (var ty = model == null ? null : model.GetType(); ty != null && m == null; ty = ty.BaseType)
                        m = ty.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                            .FirstOrDefault(x => x.Name == t[1] && x.GetParameters().Length == n && !x.IsAbstract);
                    if (m == null) { miss.Add(t[0] + "." + t[1]); continue; }
                    if (done.Contains(m)) { ok++; continue; }
                    var hm = new HarmonyMethod(typeof(WorldBalance).GetMethod(t[3], BindingFlags.Static | BindingFlags.Public));
                    hm.priority = Priority.Last;
                    harmony.Patch(m, null, hm);
                    done.Add(m); ok++;
                }
                catch (Exception e) { miss.Add(t[1] + ": " + (e.InnerException ?? e).Message); }
            }
            Log.W("WorldBalance v" + Version + ": " + ok + "/" + Targets.Length + " game models hooked" + (miss.Count > 0 ? " | missing: " + string.Join(", ", miss.ToArray()) : ""));
        }

        static Dictionary<string, object> R(string key) { return GameRules.Active(key); }
        static double P(Dictionary<string, object> r, string k, double def) { return Mj.N(r, k, def); }
        static void Scale(ref EN n, double pct)
        {
            if (Math.Abs(pct - 100) < 0.01) return;
            float cur = n.ResultNumber; if (cur <= 0) return;
            float delta = (float)(cur * pct / 100.0 - cur);
            float f = 1f + n.SumOfFactors;
            n.Add(f > 0.05f ? delta / f : delta, Tag, null);
        }
        static bool IsPlayerHero(Hero h) { try { return h != null && GameRules.IsPlayer(h); } catch { return false; } }
        static bool IsPlayerClan(Clan c) { try { return c != null && WorldLimits.IsPlayerClan(c); } catch { return false; } }

        // ------------------------------------------------------------ volunteers
        public static void VolunteerProbPost(ref float __result)
        {
            try { var r = R("volunteers"); if (r != null) __result = Math.Min(1f, __result * (float)(P(r, "fillPercent", 150) / 100.0)); } catch { }
        }
        static readonly Random rnd = new Random();
        public static void BasicVolunteerPost(ref CharacterObject __result)
        {
            try
            {
                var r = R("volunteers"); if (r == null || __result == null) return;
                int up = (int)P(r, "tierUp", 1);
                for (int i = 0; i < up && __result != null; i++)
                {
                    var t = __result.UpgradeTargets;
                    if (t == null || t.Length == 0) break;
                    __result = t[t.Length == 1 ? 0 : rnd.Next(t.Length)];
                }
            }
            catch { }
        }

        // ------------------------------------------------------------ economy
        public static void VillageProdPost(ref EN __result) { try { var r = R("economy"); if (r != null) Scale(ref __result, P(r, "villageProduction", 150)); } catch { } }
        public static void VillageFoodPost(ref float __result) { try { var r = R("economy"); if (r != null && __result > 0) __result *= (float)(P(r, "villageFood", 150) / 100.0); } catch { } }
        public static void PricePost(ref int __result)
        {
            try { var r = R("economy"); if (r != null && __result > 0) __result = Math.Max(1, (int)Math.Round(__result * P(r, "prices", 130) / 100.0)); } catch { }
        }
        // 15/12 (Ahmed: "the world is big now, wars cost more; towns must hold hundreds of thousands, villages and castles
        // must produce much more"): the owner's daily tax of every town / castle and the village tax, and (EconomyDaily) the
        // market gold of towns and villages refilled toward a target every day — the gold merchants pay players with.
        public static void TownTaxPost(ref EN __result) { try { var r = R("economy"); if (r != null) Scale(ref __result, P(r, "fiefIncome", 300)); } catch { } }
        public static void VillageTaxPost(ref int __result) { try { var r = R("economy"); if (r != null && __result > 0) __result = (int)Math.Round(__result * P(r, "villageIncome", 300) / 100.0); } catch { } }
        static double econDay = -1;
        static int econTowns, econVillages; static long econGold;
        static void EconomyDaily()
        {
            var r = R("economy"); if (r == null) return;
            double day = CampaignTime.Now.ToDays; if (econDay >= 0 && day - econDay < 1) return;
            econDay = day;
            double townGold = P(r, "townGold", 300000), villageGold = P(r, "villageGold", 30000), fill = Math.Max(0, Math.Min(100, P(r, "goldFillPercent", 30))) / 100.0;
            if (fill <= 0) return;
            econTowns = econVillages = 0; econGold = 0;
            foreach (var s in TaleWorlds.CampaignSystem.Settlements.Settlement.All)
            {
                try
                {
                    if (s == null || s.IsUnderSiege) continue;
                    TaleWorlds.CampaignSystem.Settlements.SettlementComponent comp = null; double target = 0;
                    if (s.IsTown && s.Town != null) { comp = s.Town; target = townGold * Math.Max(0.5, Math.Min(2.0, s.Town.Prosperity / 5000.0)); }   // richer towns hold more
                    else if (s.IsVillage && s.Village != null) { comp = s.Village; target = villageGold * Math.Max(0.5, Math.Min(2.0, s.Village.Hearth / 600.0)); }
                    if (comp == null || target <= 0) continue;
                    int gap = (int)(target - comp.Gold);
                    if (gap <= 0) continue;
                    int add = (int)Math.Ceiling(gap * fill);
                    comp.ChangeGold(add);
                    econGold += add; if (s.IsTown) econTowns++; else econVillages++;
                }
                catch { }
            }
            Log.W("WorldBalance economy: " + econTowns + " town(s) and " + econVillages + " village(s) got " + econGold + " market gold toward their targets (town " + townGold.ToString("0") + ", village " + villageGold.ToString("0") + ", " + (fill * 100).ToString("0") + "% of the gap a day)");
        }
        // 15/12: volunteers.rollsPerDay — the game refills notables' recruits once a day; with N it does it N times (more men
        // for the big armies). The game's own method, so Coop sends the recruits to every player as usual.
        static double volDay = -1; static System.Reflection.MethodInfo updVol; static object recruitBeh;
        static void VolunteersDaily()
        {
            var r = R("volunteers"); if (r == null) return;
            int rolls = (int)Math.Max(1, Math.Min(10, P(r, "rollsPerDay", 3)));
            if (rolls <= 1) return;
            double day = CampaignTime.Now.ToDays; if (volDay >= 0 && day - volDay < 1) return;
            volDay = day;
            if (updVol == null)
            {
                recruitBeh = Campaign.Current.GetCampaignBehavior<TaleWorlds.CampaignSystem.CampaignBehaviors.RecruitmentCampaignBehavior>();
                updVol = recruitBeh == null ? null : recruitBeh.GetType().GetMethod("UpdateVolunteersOfNotablesInSettlement", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (updVol == null) { volDay = double.MaxValue; Log.W("WorldBalance volunteers: the game's volunteer update was not found, rollsPerDay OFF"); return; }
            }
            int n = 0;
            foreach (var s in TaleWorlds.CampaignSystem.Settlements.Settlement.All)
            {
                if (s == null || (!s.IsTown && !s.IsVillage) || s.IsUnderSiege || s.Notables == null || s.Notables.Count == 0) continue;
                for (int i = 1; i < rolls; i++) { try { updVol.Invoke(recruitBeh, new object[] { s }); n++; } catch { } }
            }
            Log.W("WorldBalance volunteers: " + n + " extra recruit update(s) (" + rolls + " a day in every town and village)");
        }
        public static void CaravanGoldPost(ref int __result) { try { var r = R("economy"); if (r != null && __result > 0) __result = (int)Math.Round(__result * P(r, "caravanGold", 150) / 100.0); } catch { } }

        // ------------------------------------------------------------ armies
        // True when the "armies" rule sizes this party. The old Studio rule "partySize" (GameRules) then leaves it alone,
        // so the two never multiply: armies sizes AI lords and caravans (and players with playersToo), partySize the rest.
        public static bool ArmiesCovers(object party)
        {
            try
            {
                var r = R("armies"); var pb = party as PartyBase; if (r == null || pb == null) return false;
                var mp = pb.MobileParty; if (mp == null) return false;
                if (mp.IsCaravan) return true;
                if (!mp.IsLordParty) return false;
                var leader = mp.LeaderHero;
                if (leader != null && IsPlayerHero(leader)) return PlayersByArmies(r);
                return true;
            }
            catch { return false; }
        }
        // 15/12: players' armies follow the Studio rule "partySize" whenever it is on. Before, "armies" with playersToo
        // took the players over and partySize did nothing for them (15/12: Ahmed raised partySize and nothing moved).
        // armies.playersToo now sizes players only while partySize is off.
        static bool PlayersByArmies(Dictionary<string, object> r)
        {
            if (!Mj.B(r, "playersToo", false)) return false;
            try { return GameRules.Active("partySize") == null; } catch { return true; }
        }
        public static void PartySizePost(PartyBase __0, ref EN __result)
        {
            try
            {
                var r = R("armies"); if (r == null || __0 == null) return;
                var mp = __0.MobileParty; if (mp == null) return;
                if (mp.IsCaravan) { Scale(ref __result, P(r, "caravanParty", 200)); return; }
                if (mp.IsLordParty)
                {
                    var leader = mp.LeaderHero;
                    if (leader != null && IsPlayerHero(leader) && !PlayersByArmies(r)) return;
                    Scale(ref __result, P(r, "lordParty", 175));
                }
            }
            catch { }
        }

        // v2 (14/12, Ahmed: bigger armies, smaller wages): an AI lord party's (and a caravan's) daily wages x lordWage %
        public static void LordWagePost(MobileParty __0, ref EN __result)
        {
            try
            {
                var r = R("armies"); if (r == null || __0 == null || !(__0.IsLordParty || __0.IsCaravan)) return;
                var leader = __0.LeaderHero;
                if (leader != null && IsPlayerHero(leader) && !Mj.B(r, "playersToo", false)) return;
                if (__0.ActualClan != null && IsPlayerClan(__0.ActualClan) && !Mj.B(r, "playersToo", false)) return;
                double pct = P(r, "lordWage", 100);
                float cur = __result.ResultNumber; if (cur <= 0 || Math.Abs(pct - 100) < 0.01) return;
                float delta = (float)(cur * pct / 100.0 - cur);
                float f = 1f + __result.SumOfFactors;
                __result.Add(f > 0.05f ? delta / f : delta, Tag, null);
            }
            catch { }
        }

        // ------------------------------------------------------------ caravans (server decides; players' games refuse the same)
        static readonly Dictionary<Clan, int> caravansOf = new Dictionary<Clan, int>();
        static DateTime caravansAt = DateTime.MinValue; static int caravansRefused;
        public static void CanCaravanPost(Hero __0, ref bool __result)
        {
            try
            {
                if (!__result || __0 == null || __0.Clan == null) return;
                var r = R("caravans"); if (r == null) return;
                if ((DateTime.UtcNow - caravansAt).TotalSeconds > 30) CountCaravans();
                var c = __0.Clan; int have; caravansOf.TryGetValue(c, out have);
                int limit = IsPlayerClan(c) ? (int)Math.Min(P(r, "playerMax", 4), P(r, "playerBase", 1) + P(r, "perTier", 1) * c.Tier) : (int)P(r, "aiPerClan", 1);
                if (have >= limit) { __result = false; caravansRefused++; }
            }
            catch { }
        }
        // for the clan page of the Realm menu (RealmClan.cs)
        public static int CaravanLimit(Clan c)
        {
            if (c == null) return 0;
            var r = R("caravans");
            if (r == null) return Math.Max(1, c.Tier + 1);
            return IsPlayerClan(c) ? (int)Math.Min(P(r, "playerMax", 4), P(r, "playerBase", 1) + P(r, "perTier", 1) * c.Tier) : (int)P(r, "aiPerClan", 1);
        }
        public static int CaravanCount(Clan c) { if (c == null) return 0; CountCaravans(); int n; caravansOf.TryGetValue(c, out n); return n; }
        static void CountCaravans()
        {
            caravansAt = DateTime.UtcNow; caravansOf.Clear();
            foreach (var mp in MobileParty.AllCaravanParties)
            {
                var c = mp == null ? null : (mp.Owner != null ? mp.Owner.Clan : mp.ActualClan);
                if (c == null) continue;
                int n; caravansOf.TryGetValue(c, out n); caravansOf[c] = n + 1;
            }
        }

        // ------------------------------------------------------------ births (server)
        static readonly Dictionary<Clan, int> adultsOf = new Dictionary<Clan, int>();
        static int worldLords; static bool worldFull; static DateTime countsAt = DateTime.MinValue;
        static int blockedWorld, blockedClan, blockedPlayer;
        public static void PregnancyPost(Hero __0, ref float __result)
        {
            try
            {
                if (__result <= 0 || __0 == null || !Battle.ServerMode) return;
                var r = R("births"); if (r == null) return;
                if ((DateTime.UtcNow - countsAt).TotalMinutes > 10) CountLords(r);
                var spouse = __0.Spouse;
                if (IsPlayerHero(__0) || IsPlayerHero(spouse))
                {
                    int kids = 0;
                    foreach (var k in __0.Children) if (k != null && k.IsAlive) kids++;
                    if (kids >= (int)P(r, "playerChildren", 3)) { __result = 0; blockedPlayer++; }
                    return;   // players' families: only their own cap
                }
                if (IsPlayerClan(__0.Clan)) return;
                if (worldFull) { __result = 0; blockedWorld++; return; }
                int a; if (__0.Clan != null && adultsOf.TryGetValue(__0.Clan, out a) && a >= (int)P(r, "clanMaxAdults", 10)) { __result = 0; blockedClan++; }
            }
            catch { }
        }
        static void CountLords(Dictionary<string, object> r)
        {
            countsAt = DateTime.UtcNow; adultsOf.Clear(); int n = 0;
            foreach (var h in Hero.AllAliveHeroes)
            {
                if (h == null || !h.IsLord || h.IsChild || h.Clan == null || h.Clan.IsBanditFaction) continue;
                n++; int a; adultsOf.TryGetValue(h.Clan, out a); adultsOf[h.Clan] = a + 1;
            }
            worldLords = n;
            int max = (int)P(r, "worldMax", 1100), min = (int)P(r, "worldMin", 800);
            if (!worldFull && n >= max) { worldFull = true; Log.W("WorldBalance: the world has " + n + " lords (max " + max + "): AI births stop until it is under " + min); }
            else if (worldFull && n < min) { worldFull = false; Log.W("WorldBalance: the world has " + n + " lords (under " + min + "): AI births start again"); }
        }

        // ------------------------------------------------------------ lord trim (server, one time per job)
        static List<Hero> trimList; static string trimJob = ""; static int trimDone; static DateTime nextTrim = DateTime.MinValue;
        static string StateDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state"); } }

        static void TrimTick(DateTime now)
        {
            var r = R("lordTrim");
            if (r == null) { trimList = null; return; }
            try { RestoreTick(r, now); } catch (Exception e) { Log.W("WorldBalance reserve restore: " + (e.InnerException ?? e).Message); }
            if (!Mj.B(r, "run", false)) { trimList = null; return; }
            var job = Mj.S(r, "job", "v1");
            var doneFile = Path.Combine(StateDir, "lord-trim-done-" + job + ".txt");
            if (File.Exists(doneFile)) return;
            bool dry = Mj.B(r, "dryRun", true);
            bool reserve = Mj.S(r, "mode", "reserve") != "die";
            var key = job + "|" + dry + "|" + (int)P(r, "perClan", 10) + "|" + reserve;
            if (trimJob != key)
            {
                trimJob = key; trimDone = 0;
                trimList = PlanTrim((int)P(r, "perClan", 10));   // dry run: the plan file only
                if (dry) trimList = null;
            }
            if (trimList == null) return;
            if (now < nextTrim) return;
            nextTrim = now.AddMinutes(1);
            int per = (int)Math.Max(1, Math.Min(200, P(r, "perMinute", 20)));
            int n = 0;
            while (trimList.Count > 0 && n < per)
            {
                var h = trimList[0]; trimList.RemoveAt(0);
                // checked again now: things changed since the plan (a party, a battle, a prison, a fief)
                if (h == null || !h.IsAlive || IsPlayerHero(h) || h.IsPrisoner || (h.PartyBelongedTo != null && (h.PartyBelongedTo.LeaderHero == h || h.PartyBelongedTo.MapEvent != null)) || h.GovernorOf != null
                    || (h.Clan != null && (h.Clan.Leader == h || (h.Clan.Kingdom != null && h.Clan.Kingdom.Leader == h)))) continue;
                try
                {
                    if (reserve) { if (Reserve(h)) { n++; trimDone++; } }
                    else { KillCharacterAction.ApplyByOldAge(h, false); n++; trimDone++; }
                }
                catch (Exception e) { Log.W("WorldBalance trim: " + h.Name + ": " + e.Message); }
            }
            if (n > 0) { if (reserve) SaveReserve(); Log.W("WorldBalance trim (" + job + "): " + n + " lord(s) " + (reserve ? "moved to the reserve (out of the game, kept in lord-reserve.json)" : "died of old age") + " this minute, " + trimDone + " so far, " + trimList.Count + " left"); }
            if (trimList.Count == 0)
            {
                try { Directory.CreateDirectory(StateDir); File.WriteAllText(doneFile, DateTime.UtcNow.ToString("u", IC) + " " + trimDone + " lords", new UTF8Encoding(false)); } catch { }
                Log.W("WorldBalance trim (" + job + "): finished, " + trimDone + " lord(s)");
            }
        }

        // ------------------------------------------------------------ v2 (14/12): the lord reserve
        //  Ahmed: "the extra lords must not be in the game for the players, but we keep them in our files to bring
        //  them back when we need them". A reserved lord: his record (name, sex, age, clan, culture, template, skills,
        //  traits, family) goes to Admin\state\lord-reserve.json, then the game removes him quietly (KillCharacterAction
        //  .ApplyByRemove: no notice, no heir fights; the game may later drop him from the save altogether).
        //  Back: the game makes a new hero from his template (or a lord template of his culture and sex) in his clan,
        //  with his name, age, skills and traits — automatically for a clan that falls under restoreBelow grown-ups,
        //  or all at once with restoreAll (once per job name).
        static List<Dictionary<string, object>> reserve; static DateTime nextRestore = DateTime.MinValue;
        static string ReserveFile { get { return Path.Combine(StateDir, "lord-reserve.json"); } }
        static List<Dictionary<string, object>> Reserved()
        {
            if (reserve != null) return reserve;
            reserve = new List<Dictionary<string, object>>();
            try { if (File.Exists(ReserveFile)) { var l = Mj.Parse(File.ReadAllText(ReserveFile, Encoding.UTF8)) as List<object>; if (l != null) reserve = l.OfType<Dictionary<string, object>>().ToList(); } } catch (Exception e) { Log.W("WorldBalance reserve: read: " + e.Message); }
            return reserve;
        }
        static void SaveReserve()
        {
            try
            {
                Directory.CreateDirectory(StateDir);
                File.WriteAllText(ReserveFile + ".tmp", Jw.Write(Reserved().Select(x => (object)x).ToList()), new UTF8Encoding(false));
                if (File.Exists(ReserveFile)) File.Delete(ReserveFile);
                File.Move(ReserveFile + ".tmp", ReserveFile);
            }
            catch (Exception e) { Log.W("WorldBalance reserve: save: " + e.Message); }
        }
        static string TemplateId(Hero h)
        {
            try { var p = typeof(Hero).GetProperty("Template", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); var t = p == null ? null : p.GetValue(h, null) as CharacterObject; if (t != null) return t.StringId; } catch { }
            try { var c = h.CharacterObject; var p = c == null ? null : c.GetType().GetProperty("OriginalCharacter"); var t = p == null ? null : p.GetValue(c, null) as CharacterObject; if (t != null) return t.StringId; } catch { }
            return "";
        }
        static IEnumerable<TaleWorlds.CampaignSystem.CharacterDevelopment.TraitObject> Traits()
        {
            foreach (var p in typeof(TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits).GetProperties(BindingFlags.Static | BindingFlags.Public))
            {
                if (p.PropertyType != typeof(TaleWorlds.CampaignSystem.CharacterDevelopment.TraitObject)) continue;
                var t = p.GetValue(null, null) as TaleWorlds.CampaignSystem.CharacterDevelopment.TraitObject; if (t != null) yield return t;
            }
        }
        static bool Reserve(Hero h)
        {
            var d = Record(h);
            d["why"] = "reserve";
            Reserved().Add(d);   // written before the removal: a crash in between keeps the record
            KillCharacterAction.ApplyByRemove(h, false, true);
            if (h.IsAlive) { Reserved().Remove(d); Log.W("WorldBalance reserve: the game kept " + h.Name + " (" + h.StringId + ")"); return false; }
            return true;
        }
        // everything needed to make him again
        static Dictionary<string, object> Record(Hero h)
        {
            var d = new Dictionary<string, object>();
            d["id"] = h.StringId; d["name"] = h.Name == null ? "" : h.Name.ToString(); d["first"] = h.FirstName == null ? d["name"] : h.FirstName.ToString();
            d["female"] = h.IsFemale; double age = 30; try { age = h.Age; } catch { } d["age"] = Math.Round(age, 1);
            d["clan"] = h.Clan == null ? "" : h.Clan.StringId; d["clanName"] = h.Clan == null ? "" : h.Clan.Name.ToString();
            d["kingdom"] = h.Clan == null || h.Clan.Kingdom == null ? "" : h.Clan.Kingdom.StringId;
            d["culture"] = h.Culture == null ? "" : h.Culture.StringId; d["template"] = TemplateId(h);
            d["spouse"] = h.Spouse == null ? "" : h.Spouse.StringId; d["father"] = h.Father == null ? "" : h.Father.StringId; d["mother"] = h.Mother == null ? "" : h.Mother.StringId;
            var sk = new Dictionary<string, object>();
            try { foreach (var s in TaleWorlds.CampaignSystem.Extensions.Skills.All) { int v = h.GetSkillValue(s); if (v > 0) sk[s.StringId] = v; } } catch { }
            d["skills"] = sk;
            var tr = new Dictionary<string, object>();
            try { foreach (var t in Traits()) { int v = h.GetTraitLevel(t); if (v != 0) tr[t.StringId] = v; } } catch { }
            d["traits"] = tr;
            d["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", IC); try { d["gameDate"] = CampaignTime.Now.ToString(); } catch { }
            d["back"] = "";
            return d;
        }

        // v2 (14/12, Ahmed: "whoever dies must be kept in our files, so we can bring him back"): every AI lord who
        // dies (old age, balance, battle, execution...) — one line in Admin\state\lord-archive.jsonl, called by Life.Journal
        // just before the death (the hero still has his skills). Players' clans are not archived (they never die).
        static string ArchiveFile { get { return Path.Combine(StateDir, "lord-archive.jsonl"); } }
        public static void ArchiveDeath(Hero h, string cause, string why)
        {
            try
            {
                if (h == null || !Battle.ServerMode || !h.IsLord || h.IsChild || IsPlayerHero(h) || IsPlayerClan(h.Clan)) return;
                if (Reserved().Any(q => Mj.S(q, "id", "") == h.StringId)) return;   // moved to the reserve, not a death
                var d = Record(h); d["why"] = "death"; d["cause"] = cause ?? ""; d["by"] = why ?? "";
                Directory.CreateDirectory(StateDir);
                File.AppendAllText(ArchiveFile, Jw.Write(d).Replace("\r", "").Replace("\n", " ") + "\n", new UTF8Encoding(false));
            }
            catch { }
        }
        // the dead of a clan, from the archive (restoreDead), not brought back yet
        static List<Dictionary<string, object>> ArchivedOf(string clanId, HashSet<string> taken)
        {
            var l = new List<Dictionary<string, object>>();
            try
            {
                if (!File.Exists(ArchiveFile)) return l;
                foreach (var line in File.ReadAllLines(ArchiveFile, Encoding.UTF8))
                {
                    if (line.IndexOf(clanId, StringComparison.Ordinal) < 0) continue;
                    var d = Mj.Parse(line) as Dictionary<string, object>;
                    if (d == null || Mj.S(d, "clan", "") != clanId || taken.Contains(Mj.S(d, "id", ""))) continue;
                    l.Add(d);
                }
            }
            catch { }
            return l;
        }

        static void RestoreTick(Dictionary<string, object> r, DateTime now)
        {
            if (now < nextRestore) return;
            nextRestore = now.AddMinutes(1);
            // restoreDead: a clan under restoreBelow with nobody left in the reserve takes its dead back from the archive
            if (Mj.B(r, "restoreDead", false) && P(r, "restoreBelow", 3) > 0)
            {
                var taken = new HashSet<string>(Reserved().Select(q => Mj.S(q, "id", "")));
                int below0 = (int)P(r, "restoreBelow", 3), added = 0;
                foreach (var c0 in Clan.All.ToList())
                {
                    if (c0 == null || c0.IsEliminated || c0.IsBanditFaction || IsPlayerClan(c0) || c0.Leader == null) continue;
                    int ad = c0.Heroes.Count(hh => hh != null && hh.IsAlive && hh.IsLord && !hh.IsChild);
                    if (ad >= below0 || ad == 0) continue;
                    int waiting = Reserved().Count(q => Mj.S(q, "back", "") == "" && Mj.S(q, "clan", "") == c0.StringId);
                    if (waiting >= below0 - ad) continue;
                    foreach (var d0 in ArchivedOf(c0.StringId, taken).OrderBy(q => Mj.N(q, "age", 40)).Take(below0 - ad - waiting)) { Reserved().Add(d0); taken.Add(Mj.S(d0, "id", "")); added++; }
                }
                if (added > 0) Log.W("WorldBalance reserve: " + added + " dead lord(s) taken from the archive for clans under " + below0);
            }
            var list = Reserved().Where(q => Mj.S(q, "back", "") == "").ToList();
            if (list.Count == 0) return;
            int per = (int)Math.Max(1, Math.Min(200, P(r, "perMinute", 20))), n = 0;
            // 1. "restoreAll": every reserved lord back (once per job name)
            var job = Mj.S(r, "job", "v1"); var allFile = Path.Combine(StateDir, "lord-restore-done-" + job + ".txt");
            if (Mj.B(r, "restoreAll", false) && !File.Exists(allFile))
            {
                foreach (var rec in list.Take(per)) if (Restore(rec)) n++;
                if (list.Count <= per) { try { File.WriteAllText(allFile, DateTime.UtcNow.ToString("u", IC), new UTF8Encoding(false)); } catch { } Log.W("WorldBalance reserve: everyone is back (" + job + ")"); }
            }
            else
            {   // 2. a clan that fell under restoreBelow grown-ups gets its own lords back (the youngest first)
                int below = (int)P(r, "restoreBelow", 3);
                if (below > 0)
                    foreach (var g in list.GroupBy(q => Mj.S(q, "clan", "")))
                    {
                        if (n >= per) break;
                        var c = Clan.All.FirstOrDefault(q => q != null && q.StringId == g.Key);
                        if (c == null || c.IsEliminated || IsPlayerClan(c)) continue;
                        int adults = c.Heroes.Count(hh => hh != null && hh.IsAlive && hh.IsLord && !hh.IsChild);
                        if (adults == 0 && c.Leader == null) continue;   // the clan's own list is not ready (just after a load)
                        foreach (var rec in g.OrderBy(q => Mj.N(q, "age", 40)))
                        {
                            if (adults >= below || n >= per) break;
                            if (Restore(rec)) { n++; adults++; }
                        }
                    }
            }
            if (n > 0) { SaveReserve(); Log.W("WorldBalance reserve: " + n + " lord(s) brought back, " + Reserved().Count(q => Mj.S(q, "back", "") == "") + " still in the reserve"); }
        }
        static bool Restore(Dictionary<string, object> x)
        {
            var c = Clan.All.FirstOrDefault(y => y != null && y.StringId == Mj.S(x, "clan", ""));
            if (c == null || c.IsEliminated) return false;
            bool female = Mj.B(x, "female", false);
            CharacterObject tpl = null;
            try { var tid = Mj.S(x, "template", ""); if (tid.Length > 0) tpl = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<CharacterObject>(tid); } catch { }
            if (tpl != null && tpl.IsFemale != female) tpl = null;
            var cul = c.Culture;
            if (tpl == null && cul != null)
                try { var l = cul.LordTemplates == null ? null : cul.LordTemplates.Where(t => t != null && t.Occupation == Occupation.Lord && t.IsFemale == female).ToList(); if (l != null && l.Count > 0) tpl = l[rnd.Next(l.Count)]; } catch { }
            if (tpl == null) return false;
            var home = c.HomeSettlement;
            if (home == null || !(home.IsTown || home.IsCastle))
            {
                home = c.Settlements.FirstOrDefault(y => y != null && (y.IsTown || y.IsCastle));
                if (home == null && c.Kingdom != null) home = c.Kingdom.Settlements.FirstOrDefault(y => y != null && y.IsTown);
            }
            if (home == null) return false;
            var h = HeroCreator.CreateSpecialHero(tpl, home, c, null, (int)Math.Round(Mj.N(x, "age", 35)));
            if (h == null) return false;
            x["back"] = h.StringId;   // remembered at once: never made twice
            try { var nm = new TaleWorlds.Localization.TextObject(Mj.S(x, "name", "")); var fn = new TaleWorlds.Localization.TextObject(Mj.S(x, "first", Mj.S(x, "name", ""))); if (Mj.S(x, "name", "").Length > 0) h.SetName(nm, fn); } catch { }
            try { h.HeroDeveloper.InitializeHeroDeveloper(true); } catch { }
            h.ChangeState(Hero.CharacterStates.Active);
            try { EnterSettlementAction.ApplyForCharacterOnly(h, home); } catch { }
            var sk = x.ContainsKey("skills") ? x["skills"] as Dictionary<string, object> : null;
            if (sk != null && h.HeroDeveloper != null)
                foreach (var s in TaleWorlds.CampaignSystem.Extensions.Skills.All)
                {
                    object v; if (!sk.TryGetValue(s.StringId, out v)) continue;
                    int want = Math.Min(330, (int)Mj.ToD(Convert.ToString(v, IC), 0));
                    if (want > h.GetSkillValue(s)) try { h.HeroDeveloper.SetInitialSkillLevel(s, want); } catch { }
                }
            var tr = x.ContainsKey("traits") ? x["traits"] as Dictionary<string, object> : null;
            if (tr != null) foreach (var t in Traits()) { object v; if (tr.TryGetValue(t.StringId, out v)) try { h.SetTraitLevel(t, (int)Mj.ToD(Convert.ToString(v, IC), 0)); } catch { } }
            try { h.HitPoints = h.MaxHitPoints; } catch { }
            Log.W("WorldBalance reserve: " + h.Name + " back in " + c.Name + " (" + Mj.S(x, "id", "") + " -> " + h.StringId + ")");
            return true;
        }
        static List<Hero> PlanTrim(int perClan)
        {
            var kill = new List<Hero>(); var plan = new List<object>();
            var keepOffices = new HashSet<string>(StringComparer.Ordinal);
            foreach (var k in Kingdom.All) { var ks = k == null ? null : RealmCore.Kingdom(k.StringId); if (ks != null) foreach (var o in ks.Offices.Values) keepOffices.Add(o); }
            foreach (var c in Clan.All)
            {
                if (c == null || c.IsEliminated || c.IsBanditFaction || IsPlayerClan(c)) continue;
                var adults = c.Heroes.Where(h => h != null && h.IsAlive && h.IsLord && !h.IsChild).ToList();
                if (adults.Count <= perClan) continue;
                var keep = new HashSet<Hero>();
                var leader = c.Leader;
                if (leader != null) { keep.Add(leader); if (leader.Spouse != null) keep.Add(leader.Spouse); foreach (var ch in leader.Children) if (ch != null) keep.Add(ch); }
                foreach (var h in adults)
                {
                    if ((c.Kingdom != null && c.Kingdom.Leader == h) || keepOffices.Contains(h.StringId) || h.GovernorOf != null || IsPlayerHero(h) || IsPlayerHero(h.Spouse)
                        || (h.PartyBelongedTo != null && h.PartyBelongedTo.LeaderHero == h) || h.IsPrisoner) keep.Add(h);
                }
                int excess = adults.Count - Math.Max(perClan, keep.Count(x => adults.Contains(x)));
                var cand = adults.Where(h => !keep.Contains(h)).OrderByDescending(h => h.Age).Take(Math.Max(0, excess)).ToList();
                kill.AddRange(cand);
                plan.Add(new Dictionary<string, object> { { "clan", c.Name.ToString() }, { "id", c.StringId }, { "adults", adults.Count }, { "kept", keep.Count }, { "out", cand.Count },
                    { "names", cand.Take(15).Select(h => (object)(h.Name + " (" + (int)h.Age + ")")).ToList() } });
            }
            try
            {
                Directory.CreateDirectory(StateDir);
                File.WriteAllText(Path.Combine(StateDir, "lord-trim-plan.json"), Jw.Write(new Dictionary<string, object> { { "at", DateTime.UtcNow.ToString("u", IC) }, { "perClan", perClan }, { "total", kill.Count }, { "clans", plan } }), new UTF8Encoding(false));
            }
            catch { }
            Log.W("WorldBalance trim plan: " + kill.Count + " lord(s) in " + plan.Count + " clan(s) above " + perClan + " (Admin\\state\\lord-trim-plan.json)");
            return kill;
        }

        // ------------------------------------------------------------ tick + report (server)
        static DateTime nextReport = DateTime.UtcNow.AddMinutes(30);
        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            var now = DateTime.UtcNow;
            try { TrimTick(now); } catch (Exception e) { Log.W("WorldBalance trim: " + (e.InnerException ?? e).Message); }
            try { EconomyDaily(); } catch (Exception e) { Log.W("WorldBalance economy: " + (e.InnerException ?? e).Message); }
            try { VolunteersDaily(); } catch (Exception e) { Log.W("WorldBalance volunteers: " + (e.InnerException ?? e).Message); }
            if (now < nextReport) return;
            nextReport = now.AddMinutes(30);
            var b = R("births"); if (b != null) CountLords(b);
            Log.W("WorldBalance: " + worldLords + " grown-up lords, AI births " + (worldFull ? "stopped (world full)" : "on") + "; births stopped in 30 min: world " + blockedWorld + ", clan cap " + blockedClan + ", players' cap " + blockedPlayer + "; caravans refused " + caravansRefused);
            blockedWorld = blockedClan = blockedPlayer = caravansRefused = 0;
        }
    }
}

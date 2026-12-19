using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using EN = TaleWorlds.CampaignSystem.ExplainedNumber;
using CHero = TaleWorlds.CampaignSystem.Hero;
using CClan = TaleWorlds.CampaignSystem.Clan;
using CMobileParty = TaleWorlds.CampaignSystem.Party.MobileParty;
using CPartyBase = TaleWorlds.CampaignSystem.Party.PartyBase;
using CTown = TaleWorlds.CampaignSystem.Settlements.Town;
using CVillage = TaleWorlds.CampaignSystem.Settlements.Village;
using CWorkshop = TaleWorlds.CampaignSystem.Settlements.Workshops.Workshop;
using CSkill = TaleWorlds.Core.SkillObject;
using CDev = TaleWorlds.CampaignSystem.CharacterDevelopment.HeroDeveloper;
using CTime = TaleWorlds.CampaignSystem.CampaignTime;
using CText = TaleWorlds.Localization.TextObject;

namespace Aurelion.Core
{
    // Gameplay rules that the Studio changes LIVE (no publish): the Studio writes
    // %ProgramData%\Aurelion\Admin\rules-live.json on the server machine; the server re-reads it every 10 s,
    // and every player's game pulls the same rules (plus the list of player heroes) from the gateway /rules
    // every 60 s. Each rule has its own on/off switch and either "always" or a from/to window (UTC, written
    // by the Studio from Cairo time). Rules are enforced at the lowest level of the game, so nothing goes past
    // them: not the F10 admin menu, not Coop debug commands (the skill cap clamps Hero.SetSkillValue itself).
    public static class GameRules
    {
        public const string Version = "1";
        public static volatile bool Server;

        sealed class Rule
        {
            public bool On, Always;
            public DateTime From, To;
            public Dictionary<string, object> P;
        }

        static volatile Dictionary<string, Rule> rules = new Dictionary<string, Rule>();
        static volatile bool master;
        static volatile HashSet<string> players = new HashSet<string>();
        static volatile Dictionary<string, object> lastDoc;
        static string lastText = "";
        static CText tag;
        static CText Tag { get { if (tag == null) tag = new CText("Aurelion", null); return tag; } }
        static readonly object gate = new object();
        static Harmony harmony;
        static readonly HashSet<MethodBase> patched = new HashSet<MethodBase>();
        static readonly List<string> errors = new List<string>();
        static object patchedCampaign;
        static DateTime nextFile = DateTime.MinValue, nextPlayers = DateTime.MinValue, nextFetch = DateTime.MinValue, nextCapt = DateTime.MinValue, nextLower = DateTime.MinValue, nextStatus = DateTime.MinValue;
        static DateTime fileStamp = DateTime.MinValue;
        static volatile bool fetching;
        static readonly Random rng = new Random();
        static readonly Dictionary<string, CTime> captCheck = new Dictionary<string, CTime>();
        static string Root { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin"); } }
        public static string LiveFile { get { return Path.Combine(Root, "rules-live.json"); } }

        // ------------------------------------------------------------------ install
        public static void Start(Harmony h)
        {
            harmony = h;
            Direct("TaleWorlds.CampaignSystem.CharacterDevelopment.HeroDeveloper", "AddSkillXp", 4, "SkillXpPre", true);
            Direct("TaleWorlds.CampaignSystem.CharacterDevelopment.HeroDeveloper", "ChangeSkillLevel", 3, "ChangeSkillPre", true);
            Direct("TaleWorlds.CampaignSystem.CharacterDevelopment.HeroDeveloper", "GainRawXp", 2, "RawXpPre", true);
            Direct("TaleWorlds.CampaignSystem.CharacterDevelopment.HeroDeveloper", "CheckLevel", 1, "LevelPre", true);
            Direct("TaleWorlds.CampaignSystem.CharacterDevelopment.HeroDeveloper", "OnGainLevel", 1, "LevelPre", true);
            Direct("TaleWorlds.CampaignSystem.Hero", "SetSkillValue", 2, "SetSkillPre", true);
            Direct("TaleWorlds.CampaignSystem.Actions.GainRenownAction", "ApplyInternal", 3, "RenownPre", true);
            Direct("TaleWorlds.CampaignSystem.Actions.GainKingdomInfluenceAction", "ApplyInternal", 4, "InfluenceActPre", true);
            Direct("TaleWorlds.CampaignSystem.CampaignBehaviors.CraftingCampaignBehavior", "GetOrderResult", 6, "OrderPost", false);
            Log.W("[rules] live rules v" + Version + " installed: " + patched.Count + " direct patches" + (errors.Count > 0 ? " | " + string.Join(" | ", errors.ToArray()) : ""));
        }

        static void Direct(string type, string method, int n, string fix, bool prefix)
        {
            try
            {
                var t = AccessTools.TypeByName(type);
                var m = t == null ? null : t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(x => x.Name == method && x.GetParameters().Length == n && !x.IsAbstract);
                if (m == null) { errors.Add("missing " + type.Split('.').Last() + "." + method); return; }
                Patch(m, fix, prefix);
            }
            catch (Exception e) { errors.Add(method + ": " + e.Message); }
        }

        static void Patch(MethodBase m, string fix, bool prefix)
        {
            lock (patched)
            {
                if (patched.Contains(m)) return;
                var hm = new HarmonyMethod(typeof(GameRules).GetMethod(fix, BindingFlags.Static | BindingFlags.Public));
                hm.priority = prefix ? Priority.First : Priority.Last;
                if (prefix) harmony.Patch(m, hm, null); else harmony.Patch(m, null, hm);
                patched.Add(m);
            }
        }

        // the game models are only known once a campaign exists; the method actually called by the game is the one
        // on the active model (Campaign.Current.Models.X), so that one is patched - mods/DLC wrappers included.
        static readonly string[][] ModelTargets =
        {
            new[] { "PartySpeedCalculatingModel", "CalculateFinalSpeed", "2", "SpeedPost" },
            new[] { "PartySizeLimitModel", "GetPartyMemberSizeLimit", "3", "PartySizePost" },
            new[] { "ClanTierModel", "GetCompanionLimit", "1", "CompanionsPost" },
            new[] { "ClanTierModel", "GetPartyLimitForTier", "2", "ClanPartiesPost" },
            new[] { "PartyTrainingModel", "GetEffectiveDailyExperience", "2", "TroopXpPost" },
            new[] { "PartyWageModel", "GetTotalWage", "3", "WagesPost" },
            new[] { "PartyWageModel", "GetTroopRecruitmentCost", "3", "RecruitPost" },
            new[] { "PartyHealingModel", "GetDailyHealingForRegulars", "3", "HealRegularsPost" },
            new[] { "PartyHealingModel", "GetDailyHealingHpForHeroes", "3", "HealHeroesPost" },
            new[] { "MobilePartyFoodConsumptionModel", "CalculateDailyFoodConsumptionf", "2", "FoodPost" },
            new[] { "SmithingModel", "GetEnergyCostForSmithing", "2", "StaminaPost" },
            new[] { "SmithingModel", "GetEnergyCostForSmelting", "2", "StaminaPost" },
            new[] { "SmithingModel", "GetEnergyCostForRefining", "2", "StaminaPost" },
            new[] { "SettlementTaxModel", "CalculateTownTax", "2", "TaxPost" },
            new[] { "SettlementProsperityModel", "CalculateProsperityChange", "2", "ProsperityPost" },
            new[] { "SettlementProsperityModel", "CalculateHearthChange", "2", "HearthPost" },
            new[] { "ClanFinanceModel", "CalculateOwnerIncomeFromWorkshop", "1", "WorkshopPost" },
            new[] { "ClanFinanceModel", "CalculateOwnerIncomeFromCaravan", "1", "CaravanPost" },
            new[] { "ClanPoliticsModel", "CalculateInfluenceChange", "2", "InfluencePost" },
            new[] { "CharacterDevelopmentModel", "get_FocusPointsPerLevel", "0", "FocusPerLevelPost" },
            new[] { "CharacterDevelopmentModel", "get_LevelsPerAttributePoint", "0", "AttrLevelsPost" },
            new[] { "CharacterDevelopmentModel", "get_MaxFocusPerSkill", "0", "MaxFocusPost" },
            new[] { "CharacterDevelopmentModel", "get_MaxAttribute", "0", "MaxAttributePost" },
        };

        static void PatchModels()
        {
            var camp = TaleWorlds.CampaignSystem.Campaign.Current;
            if (camp == null || ReferenceEquals(camp, patchedCampaign)) return;
            var models = camp.Models;
            if (models == null) return;
            patchedCampaign = camp;
            int ok = 0; var miss = new List<string>();
            foreach (var t in ModelTargets)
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
                    if (m == null)
                    {
                        // private helpers (workshop / caravan income) live on the vanilla model only
                        var def = AccessTools.TypeByName("TaleWorlds.CampaignSystem.GameComponents.Default" + t[0].Replace("PartySpeedCalculatingModel", "PartySpeedCalculatingModel"));
                        if (def != null) m = def.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                            .FirstOrDefault(x => x.Name == t[1] && x.GetParameters().Length == n && !x.IsAbstract);
                    }
                    if (m == null) { miss.Add(t[1]); continue; }
                    Patch(m, t[3], false); ok++;
                }
                catch (Exception e) { miss.Add(t[1] + ":" + e.Message); }
            }
            Log.W("[rules] game models patched: " + ok + "/" + ModelTargets.Length + (miss.Count > 0 ? " | missing: " + string.Join(", ", miss.ToArray()) : ""));
            lock (errors) { errors.AddRange(miss.Select(x => "model " + x)); }
        }

        // ------------------------------------------------------------------ tick (main thread)
        public static void Tick(bool isServer, string stateDir)
        {
            var now = DateTime.UtcNow;
            if (isServer) Server = true;
            try { PatchModels(); } catch { }
            if (Server)
            {
                if (now >= nextFile) { nextFile = now.AddSeconds(10); try { ReadFile(); } catch (Exception e) { Note("read: " + e.Message); } }
                if (now >= nextPlayers) { nextPlayers = now.AddSeconds(20); try { RefreshPlayers(); } catch { } }
                if (now >= nextCapt) { nextCapt = now.AddSeconds(5); try { Captivity(); } catch (Exception e) { Note("captivity: " + e.Message); } }
                if (now >= nextLower) { nextLower = now.AddSeconds(60); try { LowerSkills(); } catch (Exception e) { Note("lower: " + e.Message); } }
                if (now >= nextStatus && stateDir != null) { nextStatus = now.AddSeconds(15); try { WriteStatus(stateDir); } catch { } }
            }
            else if (now >= nextFetch && !fetching)
            {
                var host = Slots.LastHost;
                if (!string.IsNullOrEmpty(host))
                {
                    nextFetch = now.AddSeconds(60); fetching = true;
                    ThreadPool.QueueUserWorkItem(_ => { try { Fetch(host); } catch { } finally { fetching = false; } });
                }
            }
        }

        static void Note(string s) { lock (errors) { if (errors.Count > 30) errors.RemoveAt(0); errors.Add(DateTime.Now.ToString("HH:mm:ss") + " " + s); } }

        static void ReadFile()
        {
            var f = LiveFile;
            if (!File.Exists(f)) { if (fileStamp != DateTime.MinValue || lastDoc == null) { fileStamp = DateTime.MinValue; Apply("{}"); } return; }
            var st = File.GetLastWriteTimeUtc(f);
            if (st == fileStamp) return;
            string text;
            using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs, Encoding.UTF8)) text = sr.ReadToEnd();
            var document = Mj.ParseSingle(text) as Dictionary<string, object>;
            if (document == null) throw new InvalidDataException("rules file is not a JSON object; keeping the previous rules");
            object value;
            if ((document.TryGetValue("rules", out value) && !(value is Dictionary<string, object>)) ||
                (document.TryGetValue("enabled", out value) && !(value is bool)))
                throw new InvalidDataException("invalid rules file structure; keeping the previous rules");
            Apply(text);
            fileStamp = st;
        }

        static void Fetch(string host)
        {
            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://" + host + ":4201/rules");
            req.Timeout = 8000; req.ReadWriteTimeout = 8000; req.Proxy = null;
            string text;
            using (var resp = req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) text = sr.ReadToEnd();
            var d = Mj.Parse(text) as Dictionary<string, object>;
            if (d == null) return;
            object psv; d.TryGetValue("players", out psv);
            var set = new HashSet<string>(StringComparer.Ordinal);
            var ps = psv as System.Collections.IEnumerable;
            if (ps != null && !(psv is string)) foreach (var p in ps) if (p != null) set.Add(Convert.ToString(p, CultureInfo.InvariantCulture));
            players = set;
            try { KingdomRules.ClientState(Mj.D(d, "shields")); } catch { }
            Apply(Jw.Write(Mj.D(d, "rules")));
        }

        static void Apply(string text)
        {
            if (text == lastText) return;
            var d = (Mj.Parse(text) as Dictionary<string, object>) ?? new Dictionary<string, object>();
            var map = new Dictionary<string, Rule>(StringComparer.OrdinalIgnoreCase);
            var rs = Mj.D(d, "rules");
                foreach (var kv in rs)
                {
                    var p = kv.Value as Dictionary<string, object>;
                    if (p == null) continue;
                    var r = new Rule { P = p, On = Mj.B(p, "on", false), Always = Mj.B(p, "always", true), From = Utc(Mj.S(p, "fromUtc", ""), DateTime.MinValue), To = Utc(Mj.S(p, "toUtc", ""), DateTime.MaxValue) };
                    map[kv.Key] = r;
                }
            rules = map;
            master = Mj.B(d, "enabled", false);
            lastDoc = d;
            lastText = text;
            var on = map.Where(x => Get(x.Key) != null).Select(x => x.Key).ToArray();
            Log.W("[rules] live rules loaded (" + (Server ? "server" : "client") + "): master=" + (master ? "on" : "off") + " active=[" + string.Join(",", on) + "] of " + map.Count);
        }

        static DateTime Utc(string s, DateTime def)
        {
            DateTime t;
            if (!string.IsNullOrEmpty(s) && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t)) return t;
            return def;
        }

        static void RefreshPlayers()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in AdminHost.PlayerHeroes())
            {
                var h = kv.Value as CHero;
                if (h != null && !string.IsNullOrEmpty(h.StringId)) set.Add(h.StringId);
            }
            players = set;
        }

        // served by the gateway (background thread): the rules exactly as the server runs them + who the players are
        public static object Gateway()
        {
            var d = new Dictionary<string, object>();
            d["version"] = Version;
            d["rules"] = lastDoc ?? new Dictionary<string, object>();
            d["players"] = players.ToList();
            try { d["shields"] = KingdomRules.GatewayState(); } catch { }   // offline shields of players' kingdoms (KingdomRules.cs)
            return d;
        }

        static void WriteStatus(string dir)
        {
            var d = new Dictionary<string, object>();
            d["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            d["version"] = Version; d["master"] = master;
            d["fileTime"] = fileStamp == DateTime.MinValue ? "" : fileStamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            d["active"] = rules.Keys.Where(k => Get(k) != null).ToList();
            d["patched"] = patched.Count;
            d["campaign"] = patchedCampaign != null;
            d["players"] = players.Count;
            lock (errors) d["errors"] = errors.ToList();
            Directory.CreateDirectory(dir);
            var f = Path.Combine(dir, "rules-status.json");
            File.WriteAllText(f + ".tmp", Jw.Write(d), new UTF8Encoding(false));
            if (File.Exists(f)) File.Delete(f);
            File.Move(f + ".tmp", f);
        }

        // ------------------------------------------------------------------ helpers
        // for KingdomRules.cs: a rule's settings when it is in force now (master on, rule on, inside its window), else null
        public static Dictionary<string, object> Active(string key) { var r = Get(key); return r == null ? null : r.P; }
        // v(09/12): a rule the Studio has (in rules-live) but switched off, while the rules master is on. Code that is ON by
        // default (no rule = normal behaviour) uses this to let the Studio turn it off: absent rule / master off -> false.
        public static bool Off(string key)
        {
            if (!master) return false;
            Rule r;
            return rules.TryGetValue(key, out r) && Get(key) == null;
        }
        public static bool IsPlayer(CHero h) { return PlayerHero(h); }

        static Rule Get(string key)
        {
            if (!master) return null;
            Rule r;
            if (!rules.TryGetValue(key, out r) || !r.On) return null;
            if (!r.Always) { var now = DateTime.UtcNow; if (now < r.From || now >= r.To) return null; }
            return r;
        }
        static double N(Rule r, string k, double def) { return Mj.N(r.P, k, def); }
        static string Scope(Rule r) { return Mj.S(r.P, "scope", "players").ToLowerInvariant(); }

        static bool PlayerHero(CHero h)
        {
            if (h == null) return false;
            try { if (h.IsHumanPlayerCharacter) return true; } catch { }
            var id = h.StringId;
            return id != null && players.Contains(id);
        }
        static CClan ClanOf(object o)
        {
            if (o == null) return null;
            var h = o as CHero; if (h != null) return h.Clan;
            var c = o as CClan; if (c != null) return c;
            var mp = o as CMobileParty;
            if (mp != null) { var ac = mp.ActualClan; if (ac != null) return ac; return mp.LeaderHero != null ? mp.LeaderHero.Clan : null; }
            var pb = o as CPartyBase;
            if (pb != null) { if (pb.MobileParty != null) return ClanOf(pb.MobileParty); if (pb.Settlement != null) return pb.Settlement.OwnerClan; return null; }
            var t = o as CTown; if (t != null) return t.OwnerClan;
            var v = o as CVillage; if (v != null) return v.Settlement != null ? v.Settlement.OwnerClan : null;
            var w = o as CWorkshop; if (w != null) return w.Owner != null ? w.Owner.Clan : null;
            return null;
        }
        static CHero HeroOf(object o)
        {
            var h = o as CHero; if (h != null) return h;
            var mp = o as CMobileParty; if (mp != null) return mp.LeaderHero;
            var pb = o as CPartyBase; if (pb != null) return pb.LeaderHero;
            var w = o as CWorkshop; if (w != null) return w.Owner;
            var c = o as CClan; if (c != null) return c.Leader;
            return null;
        }
        static bool IsPlayers(object o)
        {
            if (PlayerHero(HeroOf(o))) return true;
            var c = ClanOf(o);
            return c != null && PlayerHero(c.Leader);
        }
        static bool In(Rule r, object o)
        {
            var s = Scope(r);
            if (s == "all") return true;
            var p = false;
            try { p = IsPlayers(o); } catch { }
            return s == "ai" ? !p : p;
        }

        // final = result * percent/100 + flat   (the change shows in the game's own tooltip as "Aurelion")
        static void Shape(ref EN n, double pct, double flat, bool positiveOnly)
        {
            float cur = n.ResultNumber;
            if (positiveOnly && cur <= 0) pct = 100;
            double want = cur * pct / 100.0 + flat;
            float delta = (float)(want - cur);
            if (Math.Abs(delta) < 0.0001f) return;
            float f = 1f + n.SumOfFactors;
            n.Add(f > 0.05f ? delta / f : delta, Tag, null);
        }
        static int ShapeI(int v, double pct, double flat, bool positiveOnly)
        {
            if (positiveOnly && v <= 0) pct = 100;
            return (int)Math.Round(v * pct / 100.0 + flat);
        }

        static int SkillCap(Rule r, string skillId)
        {
            var per = Mj.D(r.P, "perSkill");
            if (per != null && skillId != null)
            {
                object v;
                if (per.TryGetValue(skillId, out v) && v != null)
                {
                    double x;
                    if (double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && x > 0) return (int)x;
                }
            }
            var m = N(r, "max", 0);
            return m > 0 ? (int)m : int.MaxValue;
        }
        static double SkillPct(Rule r, string skillId)
        {
            var pct = N(r, "percent", 100);
            var per = Mj.D(r.P, "perSkill");
            object v; double x;
            if (per != null && skillId != null && per.TryGetValue(skillId, out v) && v != null &&
                double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && x >= 0) pct = x;
            return pct;
        }

        // the F10 "skill" command asks for this before running Coop's set_skill
        public static string ClampSkillCommand(string skillId, string want, out string note)
        {
            note = "";
            var r = Get("skillCap");
            if (r == null || Scope(r) == "ai") return want;
            int w; if (!int.TryParse(want, NumberStyles.Integer, CultureInfo.InvariantCulture, out w)) return want;
            var cap = SkillCap(r, skillId);
            if (w <= cap) return want;
            note = " (حد المهارة من الاستوديو " + cap + ")";
            return cap.ToString(CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ progression
        public static bool SkillXpPre(object __instance, object __0, ref float __1)
        {
            try
            {
                if (__1 <= 0) return true;
                var dev = __instance as CDev; var hero = dev == null ? null : dev.Hero; var sk = __0 as CSkill;
                var sid = sk == null ? null : sk.StringId;
                var c = Get("skillCap");
                if (c != null && hero != null && sk != null && In(c, hero) && hero.GetSkillValue(sk) >= SkillCap(c, sid)) return false;
                var r = Get("skillXp");
                if (r != null && In(r, hero)) __1 = (float)(__1 * SkillPct(r, sid) / 100.0);
            }
            catch { }
            return true;
        }

        public static void ChangeSkillPre(object __instance, object __0, ref int __1)
        {
            try
            {
                if (__1 <= 0) return;
                var dev = __instance as CDev; var hero = dev == null ? null : dev.Hero; var sk = __0 as CSkill;
                var c = Get("skillCap");
                if (c == null || hero == null || sk == null || !In(c, hero)) return;
                var room = SkillCap(c, sk.StringId) - hero.GetSkillValue(sk);
                if (__1 > room) __1 = Math.Max(0, room);
            }
            catch { }
        }

        // the lowest level: every skill change in the game (Coop debug set_skill, F10, cheats...) ends here.
        // Only raising above the cap is blocked; a skill that was already higher stays (unless "lower" is on).
        public static void SetSkillPre(object __instance, object __0, ref int __1)
        {
            try
            {
                if (!Server) return;
                var hero = __instance as CHero; var sk = __0 as CSkill;
                var c = Get("skillCap");
                if (c == null || hero == null || sk == null || !In(c, hero)) return;
                var cap = SkillCap(c, sk.StringId);
                if (__1 <= cap) return;
                __1 = Math.Max(cap, Math.Min(__1, hero.GetSkillValue(sk)));
            }
            catch { }
        }

        public static void RawXpPre(object __instance, ref float __0)
        {
            try
            {
                if (__0 <= 0) return;
                var r = Get("levelXp"); if (r == null) return;
                var dev = __instance as CDev;
                if (dev != null && In(r, dev.Hero)) __0 = (float)(__0 * N(r, "percent", 100) / 100.0);
            }
            catch { }
        }

        public static bool LevelPre(object __instance)
        {
            try
            {
                var r = Get("maxLevel"); if (r == null) return true;
                var dev = __instance as CDev; var hero = dev == null ? null : dev.Hero;
                if (hero == null || !In(r, hero)) return true;
                var max = (int)N(r, "max", 0);
                return max <= 0 || hero.Level < max;
            }
            catch { return true; }
        }

        public static void RenownPre(object __0, ref float __1)
        {
            try
            {
                if (__1 <= 0) return;
                var r = Get("renown");
                if (r != null && In(r, __0)) __1 = (float)(__1 * N(r, "percent", 100) / 100.0);
            }
            catch { }
        }

        public static void FocusPerLevelPost(ref int __result) { try { var r = Get("focusPerLevel"); if (r != null) __result = Math.Max(0, (int)N(r, "value", __result)); } catch { } }
        public static void AttrLevelsPost(ref int __result) { try { var r = Get("attrEveryLevels"); if (r != null) __result = Math.Max(1, (int)N(r, "value", __result)); } catch { } }
        public static void MaxFocusPost(ref int __result) { try { var r = Get("maxFocus"); if (r != null) __result = Math.Max(1, (int)N(r, "value", __result)); } catch { } }
        public static void MaxAttributePost(ref int __result) { try { var r = Get("maxAttribute"); if (r != null) __result = Math.Max(1, (int)N(r, "value", __result)); } catch { } }

        // ------------------------------------------------------------------ movement
        public static void SpeedPost(object __0, ref EN __result)
        {
            try
            {
                var r = Get("mapSpeed"); if (r == null || !In(r, __0)) return;
                Shape(ref __result, N(r, "percent", 100), N(r, "flat", 0), false);
                if (__result.ResultNumber < 0.5f) __result.Add(0.5f - __result.ResultNumber, Tag, null);
            }
            catch { }
        }

        // ------------------------------------------------------------------ army
        public static void PartySizePost(object __0, ref EN __result)
        {
            try { var r = Get("partySize"); if (r != null && In(r, __0) && !WorldBalance.ArmiesCovers(__0)) Shape(ref __result, N(r, "percent", 100), N(r, "flat", 0), false); } catch { }
        }
        public static void CompanionsPost(object __0, ref int __result)
        {
            try { var r = Get("companions"); if (r != null && In(r, __0)) __result = Math.Max(0, ShapeI(__result, N(r, "percent", 100), N(r, "flat", 0), false)); } catch { }
        }
        public static void ClanPartiesPost(object __0, ref int __result)
        {
            try { var r = Get("clanParties"); if (r != null && In(r, __0)) __result = Math.Max(0, ShapeI(__result, N(r, "percent", 100), N(r, "flat", 0), false)); } catch { }
        }
        public static void TroopXpPost(object __0, ref EN __result)
        {
            try { var r = Get("troopXp"); if (r != null && In(r, __0)) Shape(ref __result, N(r, "percent", 100), N(r, "flat", 0), false); } catch { }
        }
        public static void WagesPost(object __0, ref EN __result)
        {
            try { var r = Get("wages"); if (r != null && In(r, __0)) Shape(ref __result, N(r, "percent", 100), 0, false); } catch { }
        }
        public static void RecruitPost(object __1, ref EN __result)
        {
            try { var r = Get("recruitCost"); if (r != null && In(r, __1)) Shape(ref __result, N(r, "percent", 100), 0, false); } catch { }
        }
        public static void HealRegularsPost(object __0, ref EN __result)
        {
            try { var r = Get("healing"); if (r != null && In(r, __0)) Shape(ref __result, N(r, "percent", 100), 0, true); } catch { }
        }
        public static void HealHeroesPost(object __0, ref EN __result)
        {
            try { var r = Get("healing"); if (r != null && In(r, __0)) Shape(ref __result, N(r, "heroesPercent", 100), 0, true); } catch { }
        }
        public static void FoodPost(object __0, ref EN __result)
        {
            try { var r = Get("food"); if (r != null && In(r, __0)) Shape(ref __result, N(r, "percent", 100), 0, false); } catch { }
        }

        // ------------------------------------------------------------------ economy
        public static void StaminaPost(object __1, ref int __result)
        {
            try { var r = Get("smithing"); if (r != null && In(r, __1)) __result = Math.Max(0, ShapeI(__result, N(r, "staminaPercent", 100), 0, false)); } catch { }
        }
        public static void OrderPost(ref int __5)
        {
            try { var r = Get("smithing"); if (r != null && __5 > 0) __5 = Math.Max(0, ShapeI(__5, N(r, "orderGoldPercent", 100), 0, true)); } catch { }
        }
        public static void TaxPost(object __0, ref EN __result)
        {
            try { var r = Get("townTax"); if (r != null && In(r, __0)) Shape(ref __result, N(r, "percent", 100), 0, true); } catch { }
        }
        public static void ProsperityPost(object __0, ref EN __result)
        {
            try { var r = Get("prosperity"); if (r != null && In(r, __0)) Shape(ref __result, N(r, "percent", 100), 0, true); } catch { }
        }
        public static void HearthPost(object __0, ref EN __result)
        {
            try { var r = Get("prosperity"); if (r != null && In(r, __0)) Shape(ref __result, N(r, "villagesPercent", 100), 0, true); } catch { }
        }
        public static void WorkshopPost(object __0, ref int __result)
        {
            try { var r = Get("workshops"); if (r != null && In(r, __0)) __result = ShapeI(__result, N(r, "percent", 100), 0, true); } catch { }
        }
        public static void CaravanPost(object __0, ref int __result)
        {
            try { var r = Get("caravans"); if (r != null && In(r, __0)) __result = ShapeI(__result, N(r, "percent", 100), 0, true); } catch { }
        }
        public static void InfluencePost(object __0, ref EN __result)
        {
            try { var r = Get("influence"); if (r != null && In(r, __0)) Shape(ref __result, N(r, "percent", 100), 0, true); } catch { }
        }
        public static void InfluenceActPre(object __0, object __1, ref float __2)
        {
            try
            {
                if (__2 <= 0) return;
                var r = Get("influence"); if (r == null) return;
                if (In(r, __0 ?? __1)) __2 = (float)(__2 * N(r, "actionsPercent", 100) / 100.0);
            }
            catch { }
        }

        // ------------------------------------------------------------------ server-only sweeps
        // captivity of players: released after N in-game days, and/or a daily escape chance (Coop's own release command)
        static void Captivity()
        {
            var r = Get("captivity");
            if (r == null) { captCheck.Clear(); return; }
            var maxDays = N(r, "maxDays", 0); var perDay = Math.Min(100, N(r, "escapePerDay", 0));
            if (maxDays <= 0 && perDay <= 0) return;
            foreach (var kv in AdminHost.PlayerHeroes())
            {
                var h = kv.Value as CHero;
                if (h == null || !h.IsPrisoner) { captCheck.Remove(kv.Key); continue; }
                var free = false; var why = "";
                if (maxDays > 0 && h.CaptivityStartTime.ElapsedDaysUntilNow >= maxDays) { free = true; why = "max " + maxDays + " days"; }
                else if (perDay > 0)
                {
                    CTime last;
                    if (!captCheck.TryGetValue(kv.Key, out last)) { captCheck[kv.Key] = CTime.Now; continue; }
                    var hours = last.ElapsedHoursUntilNow;
                    if (hours < 1) continue;
                    captCheck[kv.Key] = CTime.Now;
                    var p = 1 - Math.Pow(1 - perDay / 100.0, hours / 24.0);
                    if (rng.NextDouble() < p) { free = true; why = "escape " + perDay + "%/day"; }
                }
                if (!free) continue;
                bool ok; var res = AdminHost.FreePlayer(kv.Key, out ok);
                captCheck.Remove(kv.Key);
                Log.W("[rules] captivity: " + h.Name + " released (" + why + "): " + res);
            }
        }

        // "lower": skills that are already above the cap go down to it (players only, through Coop so it syncs)
        static void LowerSkills()
        {
            var c = Get("skillCap");
            if (c == null || !Mj.B(c.P, "lower", false)) return;
            if (TaleWorlds.CampaignSystem.Campaign.Current == null) return;   // 05/12: the server was still loading (NullReference at 03:03:58)
            var all = TaleWorlds.CampaignSystem.Extensions.Skills.All;
            if (all == null) return;
            foreach (var kv in AdminHost.PlayerHeroes())
            {
                var h = kv.Value as CHero;
                if (h == null || !h.IsAlive || !In(c, h)) continue;
                foreach (var sk in all)
                {
                    if (sk == null) continue;
                    var cap = SkillCap(c, sk.StringId);
                    var cur = h.GetSkillValue(sk);
                    if (cur <= cap) continue;
                    bool ok; var res = AdminHost.SetSkillCoop(kv.Key, sk.StringId, cap, cur, out ok);
                    Log.W("[rules] skill cap: " + h.Name + " " + sk.StringId + " " + cur + " -> " + cap + ": " + res);
                }
            }
        }
    }
}

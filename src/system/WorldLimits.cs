// ============================================================================================================
//  WorldLimits.cs (v2, 04/12/2026) — a light cut of the parties that walk the campaign map. Server only.
//
//  Ahmed (06:04–06:18): reduce a little, so nobody notices and nothing runs short (food, defence); whatever is cut
//  is gone from the map for good. No hero, lord, clan or kingdom is removed. Players' clans are never touched.
//
//  1. AI lord parties: a clan's party limit (ClanTierModel.GetPartyLimitForTier, used by Clan.WarPartyLimit and by
//     HeroSpawnCampaignBehavior.ConsiderSpawningLordParties) is capped for AI clans:
//       kingdom clans at aiKingdomClanMaxParties (2: native gives tier >= 5 three), minor clans at aiMinorClanMaxParties
//       (3: native gives tier, max 4). A lord without a party stays in his clan's town/castle, alive.
//  2. Hideout bandits: BanditDensityModel.NumberOfMaximumBanditPartiesAroundEachHideout (native 3) capped at
//     banditPartiesAroundEachHideout (2); NumberOfMaximumHideoutsAtEachBanditFaction (native 9) at maxHideoutsPerBanditKind (8).
//  3. AI caravans: CaravanModel.CanHeroCreateCaravan says no when the AI owner already has aiCaravansPerOwner (1).
//  2b. Looters (v2): BanditDensityModel.GetMaxSupportedNumberOfLootersForClan (native 270 for the "looters" clan;
//     BanditSpawnCampaignBehavior.GetCurrentLimitForLooters takes min(hideouts x 7, this)) capped at maxLooterParties
//     (190 = about 70%). The Coop panel's maximumLootersMultiplier only takes whole numbers (1, 2 ...), so the 70% is here.
//  Patched on the Default* model types at load (so a new campaign is created with the limits) and again on the
//  active model types once a campaign runs (a mod or DLC may wrap them). Every hook only lowers a number (min), so a
//  method reached twice gives the same answer.
//  4. One-time trim per campaign (Campaign.UniqueGameId, remembered in Admin\state\world-limits-trimmed.txt), 3 min
//     after the campaign is up: AI clans with more active lord parties than their limit → the extra ones are disbanded
//     the game's own way (DisbandPartyAction.StartDisband: the party walks to a friendly town/castle, its troops join
//     the garrison, the lord stays there); bandit parties around a hideout above the cap → removed
//     (DestroyPartyAction.Apply). Never a party in a battle, a siege or an army, never the clan leader's party.
//  Settings: C:\ProgramData\Aurelion\Admin\world-limits.json, re-read every 30 s (0 or less = no cap).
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

namespace Aurelion.Core
{
    public static class WorldLimits
    {
        public static volatile bool Server;
        static volatile bool enabled = true, trimOnce = true;
        static volatile int kingdomMax = 2, minorMax = 3, aroundHideout = 2, hideoutsMax = 8, caravansPerOwner = 1, lootersMax = 190;
        static DateTime stamp = DateTime.MinValue, nextLoad = DateTime.MinValue, campaignSeen = DateTime.MinValue, nextActive = DateTime.MinValue;
        static string trimmedFor = null;
        static readonly HashSet<MethodBase> done = new HashSet<MethodBase>();
        static Harmony harm;
        static readonly string StateDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state");
        const string Defaults = "{\r\n  \"enabled\": true,\r\n  \"aiKingdomClanMaxParties\": 2,\r\n  \"aiMinorClanMaxParties\": 3,\r\n  \"banditPartiesAroundEachHideout\": 2,\r\n  \"maxHideoutsPerBanditKind\": 8,\r\n  \"aiCaravansPerOwner\": 1,\r\n  \"maxLooterParties\": 190,\r\n  \"trimOnce\": true,\r\n  \"help\": \"Light cut of map parties (players' clans never touched, nobody removed). aiKingdomClanMaxParties: most lord parties an AI kingdom clan fields at once (native: tier 1-2 = 1, 3-4 = 2, 5-6 = 3). aiMinorClanMaxParties: same for AI minor clans (native: tier, max 4). banditPartiesAroundEachHideout: native 3. maxHideoutsPerBanditKind: native 9. aiCaravansPerOwner: caravans one AI hero may own. maxLooterParties: most Looters parties on the map (native 270; 190 = about 70%). 0 = no cap. trimOnce: once per campaign, extra AI lord parties are disbanded (troops go to a garrison, the lord stays in the town) and extra bandits around hideouts removed. The Coop panel's maximumLootersMultiplier (whole numbers) still multiplies on top.\"\r\n}\r\n";

        // ---------------------------------------------------------------------------------- patches
        static void Hook(MethodInfo m, string postfix, string what)
        {
            if (m == null || harm == null) return;
            lock (done)
            {
                if (done.Contains(m)) return;
                harm.Patch(m, null, new HarmonyMethod(typeof(WorldLimits).GetMethod(postfix, BindingFlags.Static | BindingFlags.Public)) { priority = Priority.Last });
                done.Add(m);
            }
            Log.W("WorldLimits: " + what + " hooked on " + (m.DeclaringType == null ? "?" : m.DeclaringType.Name));
        }
        static MethodInfo M(Type t, string name, int args)
        {
            if (t == null) return null;
            return t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .FirstOrDefault(x => x.Name == name && x.GetParameters().Length == args && !x.IsAbstract);
        }
        static void HookModelType(Type t)
        {
            // walk up to the first type that really has the method (an override or the Default model)
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
            {
                var pl = M(x, "GetPartyLimitForTier", 2);
                if (pl != null && pl.ReturnType == typeof(int)) { Hook(pl, "PartyLimitPostfix", "party limit"); break; }
            }
        }
        static void HookBandits(Type t)
        {
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
            {
                var a = M(x, "get_NumberOfMaximumBanditPartiesAroundEachHideout", 0);
                if (a != null && a.ReturnType == typeof(int)) { Hook(a, "AroundPostfix", "bandits around each hideout"); break; }
            }
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
            {
                var h = M(x, "get_NumberOfMaximumHideoutsAtEachBanditFaction", 0);
                if (h != null && h.ReturnType == typeof(int)) { Hook(h, "HideoutsPostfix", "hideouts per bandit kind"); break; }
            }
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
            {
                var l = M(x, "GetMaxSupportedNumberOfLootersForClan", 1);
                if (l != null && l.ReturnType == typeof(int)) { Hook(l, "LootersPostfix", "looters limit"); break; }
            }
        }
        static void HookCaravans(Type t)
        {
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
            {
                var c = M(x, "CanHeroCreateCaravan", 1);
                if (c != null && c.ReturnType == typeof(bool)) { Hook(c, "CaravanPostfix", "caravans per owner"); break; }
            }
        }

        public static int TryPatch(Harmony h)
        {
            try
            {
                harm = h;
                var tier = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.GameComponents.DefaultClanTierModel");
                var band = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.GameComponents.DefaultBanditDensityModel");
                var car = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.GameComponents.DefaultCaravanModel");
                if (tier == null || band == null || car == null) return 0;     // not loaded yet: try again later
                HookModelType(tier); HookBandits(band); HookCaravans(car);
                Log.W("WorldLimits v2: ready (AI kingdom clans max " + kingdomMax + " lord parties, AI minor clans max " + minorMax + ", " + aroundHideout + " bandit parties around each hideout, max " + hideoutsMax + " hideouts per bandit kind, " + caravansPerOwner + " caravan per AI owner, max " + lootersMax + " Looters parties)");
                return 1;
            }
            catch (Exception e) { Log.W("WorldLimits setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        // the active models of the running campaign (a mod or DLC may have put its own model in place)
        static void HookActiveModels(object camp)
        {
            try
            {
                var models = camp.GetType().GetProperty("Models").GetValue(camp, null);
                if (models == null) return;
                var mt = models.GetType();
                Func<string, object> get = n => { var p = mt.GetProperty(n); return p == null ? null : p.GetValue(models, null); };
                var t = get("ClanTierModel"); if (t != null) HookModelType(t.GetType());
                var b = get("BanditDensityModel"); if (b != null) HookBandits(b.GetType());
                var c = get("CaravanModel"); if (c != null) HookCaravans(c.GetType());
            }
            catch (Exception e) { Log.W("WorldLimits: active models: " + (e.InnerException ?? e).Message); }
        }

        // ---------------------------------------------------------------------------------- who is a player
        static MethodInfo coopIsPlayerClan; static bool coopLooked;
        static object P(object o, string n)
        {
            if (o == null) return null;
            try { var p = o.GetType().GetProperty(n, BindingFlags.Instance | BindingFlags.Public); return p == null ? null : p.GetValue(o, null); }
            catch { return null; }
        }
        static bool B(object o, string n) { var v = P(o, n); return v is bool && (bool)v; }
        static string Sid(object o) { var v = P(o, "StringId"); return v == null ? null : v.ToString(); }
        public static bool IsPlayerClan(object clan)
        {
            if (clan == null) return false;
            try
            {
                if (!coopLooked)
                {
                    coopLooked = true;
                    var t = Battle.FindType("GameInterface", "GameInterface.Services.Clans.Extensions.ClanExtensions");
                    coopIsPlayerClan = t == null ? null : t.GetMethod("IsPlayerClan", BindingFlags.Static | BindingFlags.Public);
                }
                if (coopIsPlayerClan != null && (bool)coopIsPlayerClan.Invoke(null, new[] { clan })) return true;
            }
            catch { }
            var lid = Sid(P(clan, "Leader"));
            return lid != null && lid.StartsWith("Player", StringComparison.Ordinal);    // Coop's player heroes: Player<n>
        }

        // ---------------------------------------------------------------------------------- postfixes (only lower)
        public static void PartyLimitPostfix(object[] __args, ref int __result)
        {
            if (!Server || !enabled || __args == null || __args.Length < 1 || __args[0] == null) return;
            try
            {
                var clan = __args[0];
                if (B(clan, "IsBanditFaction") || B(clan, "IsRebelClan") || IsPlayerClan(clan)) return;
                var cap = B(clan, "IsMinorFaction") ? minorMax : kingdomMax;
                if (cap > 0 && __result > cap) __result = cap;
            }
            catch { }
        }
        public static void AroundPostfix(ref int __result) { if (Server && enabled && aroundHideout > 0 && __result > aroundHideout) __result = aroundHideout; }
        public static void HideoutsPostfix(ref int __result) { if (Server && enabled && hideoutsMax > 0 && __result > hideoutsMax) __result = hideoutsMax; }
        public static void LootersPostfix(object[] __args, ref int __result)
        {
            if (!Server || !enabled || lootersMax <= 0 || __result <= lootersMax || __args == null || __args.Length < 1) return;
            try { if (GameRules.Active("looters") != null) return; } catch { }   // v3 (09/12): the Studio rule "looters" (Looters.cs) sets the cap instead
            if (Sid(__args[0]) == "looters") __result = lootersMax;    // only the Looters clan (deserters keep their own 50)
        }
        public static void CaravanPostfix(object[] __args, ref bool __result)
        {
            if (!__result || !Server || !enabled || caravansPerOwner <= 0 || __args == null || __args.Length < 1 || __args[0] == null) return;
            try
            {
                var hero = __args[0];
                if (B(hero, "IsHumanPlayerCharacter")) return;
                var id = Sid(hero); if (id != null && id.StartsWith("Player", StringComparison.Ordinal)) return;
                var clan = P(hero, "Clan"); if (clan != null && IsPlayerClan(clan)) return;
                var owned = P(hero, "OwnedCaravans") as ICollection;
                if (owned != null && owned.Count >= caravansPerOwner) __result = false;
            }
            catch { }
        }

        // ---------------------------------------------------------------------------------- tick (server game thread)
        public static void Tick(string dir)
        {
            Server = true;
            var now = DateTime.UtcNow;
            if (now >= nextLoad) { nextLoad = now.AddSeconds(30); Load(dir); }
            object camp = null;
            try
            {
                var ct = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Campaign");
                camp = ct == null ? null : ct.GetProperty("Current", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
            }
            catch { }
            if (camp == null) { campaignSeen = DateTime.MinValue; return; }
            if (campaignSeen == DateTime.MinValue) campaignSeen = now;
            if (now >= nextActive) { nextActive = now.AddMinutes(5); HookActiveModels(camp); }
            if (!enabled || !trimOnce || now < campaignSeen.AddMinutes(3)) return;
            string gid = null;
            try { gid = Convert.ToString(P(camp, "UniqueGameId")); } catch { }
            if (string.IsNullOrEmpty(gid) || gid == trimmedFor) return;
            trimmedFor = gid;
            try
            {
                var f = Path.Combine(StateDir, "world-limits-trimmed.txt");
                var seen = File.Exists(f) ? File.ReadAllLines(f) : new string[0];
                if (seen.Contains(gid)) return;
                Trim(camp);
                Directory.CreateDirectory(StateDir);
                File.AppendAllText(f, gid + "\r\n");
            }
            catch (Exception e) { Log.W("WorldLimits trim: " + (e.InnerException ?? e).Message); }
        }

        static void Trim(object camp)
        {
            var ct = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Clan");
            var disband = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Actions.DisbandPartyAction");
            var destroy = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Actions.DestroyPartyAction");
            var startDisband = disband == null ? null : disband.GetMethod("StartDisband", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var destroyApply = destroy == null ? null : destroy.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault(m => m.Name == "Apply" && m.GetParameters().Length == 2);
            if (ct == null || startDisband == null || destroyApply == null) { Log.W("WorldLimits trim: game actions not found, nothing trimmed"); return; }

            // 1. AI lord parties above the clan's limit
            int lordsCut = 0, clansCut = 0;
            var clans = ct.GetProperty("All", BindingFlags.Static | BindingFlags.Public).GetValue(null, null) as IEnumerable;
            foreach (var clan in clans ?? new object[0])
            {
                if (clan == null || B(clan, "IsEliminated") || B(clan, "IsBanditFaction") || B(clan, "IsRebelClan") || IsPlayerClan(clan)) continue;
                int limit;
                try { limit = Convert.ToInt32(P(clan, "WarPartyLimit"), CultureInfo.InvariantCulture); } catch { continue; }
                var leader = P(clan, "Leader");
                var parties = new List<object>();
                foreach (var wpc in (P(clan, "WarPartyComponents") as IEnumerable) ?? new object[0])
                {
                    var mp = P(wpc, "MobileParty");
                    if (mp == null || !B(mp, "IsActive") || B(mp, "IsDisbanding") || B(mp, "IsMainParty") || P(mp, "LeaderHero") == null) continue;
                    parties.Add(mp);
                }
                int extra = parties.Count - limit;
                if (limit < 1 || extra <= 0) continue;
                var free = parties.Where(mp => P(mp, "Army") == null && P(mp, "MapEvent") == null && P(mp, "SiegeEvent") == null && P(mp, "BesiegedSettlement") == null
                                               && !ReferenceEquals(P(mp, "LeaderHero"), leader))
                                  .OrderBy(mp => { try { return Convert.ToInt32(P(P(mp, "MemberRoster"), "TotalManCount")); } catch { return 0; } })
                                  .Take(extra).ToList();
                if (free.Count == 0) continue;
                clansCut++;
                foreach (var mp in free)
                {
                    if (lordsCut >= 60) break;    // safety: at most 60 in one go
                    try { startDisband.Invoke(null, new[] { mp }); lordsCut++; } catch (Exception e) { Log.W("WorldLimits trim: disband " + Sid(mp) + ": " + (e.InnerException ?? e).Message); }
                }
            }
            Log.W("WorldLimits trim: " + lordsCut + " extra AI lord parties sent home to disband (" + clansCut + " clans; their lords stay in a town or castle, their troops join its garrison)");

            // 2. bandit parties around a hideout above the cap
            int banditsCut = 0, hideouts = 0;
            if (aroundHideout > 0)
            {
                var parties = P(camp, "MobileParties") as IEnumerable;
                var byHideout = new Dictionary<object, List<object>>();
                foreach (var mp in parties ?? new object[0])
                {
                    if (mp == null || !B(mp, "IsBandit") || !B(mp, "IsActive") || P(mp, "CurrentSettlement") != null) continue;   // inside the hideout: not "around"
                    var home = P(mp, "HomeSettlement");
                    if (home == null || !B(home, "IsHideout")) continue;
                    List<object> l; if (!byHideout.TryGetValue(home, out l)) byHideout[home] = l = new List<object>();
                    l.Add(mp);
                }
                foreach (var kv in byHideout)
                {
                    var extra = kv.Value.Count - aroundHideout;
                    if (extra <= 0) continue;
                    hideouts++;
                    foreach (var mp in kv.Value.Where(x => P(x, "MapEvent") == null).Take(extra))
                    {
                        if (banditsCut >= 150) break;
                        try { destroyApply.Invoke(null, new object[] { null, mp }); banditsCut++; } catch (Exception e) { Log.W("WorldLimits trim: remove " + Sid(mp) + ": " + (e.InnerException ?? e).Message); }
                    }
                }
            }
            Log.W("WorldLimits trim: " + banditsCut + " extra bandit parties removed around " + hideouts + " hideouts (cap " + aroundHideout + " each). Done once for this campaign.");
        }

        static int I(Dictionary<string, object> d, string k, int def)
        {
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return def;
            try { return (int)Math.Round(Convert.ToDouble(v, CultureInfo.InvariantCulture)); } catch { return def; }
        }
        static void Load(string dir)
        {
            try
            {
                var f = Path.Combine(dir, "world-limits.json");
                if (!File.Exists(f)) { Directory.CreateDirectory(dir); File.WriteAllText(f, Defaults, new UTF8Encoding(false)); }
                var t = File.GetLastWriteTimeUtc(f);
                if (t == stamp) return;
                var d = Mj.Parse(File.ReadAllText(f)) as Dictionary<string, object>;
                if (d == null) { Log.W("world-limits.json: not valid JSON, keeping the current values"); return; }
                enabled = Mj.B(d, "enabled", true);
                trimOnce = Mj.B(d, "trimOnce", true);
                kingdomMax = I(d, "aiKingdomClanMaxParties", 2);
                minorMax = I(d, "aiMinorClanMaxParties", 3);
                aroundHideout = I(d, "banditPartiesAroundEachHideout", 2);
                hideoutsMax = I(d, "maxHideoutsPerBanditKind", 8);
                caravansPerOwner = I(d, "aiCaravansPerOwner", 1);
                lootersMax = I(d, "maxLooterParties", 190);
                stamp = t;
                Log.W("world-limits.json: " + (enabled ? "on" : "OFF") + ", AI kingdom clans " + kingdomMax + " / minor clans " + minorMax + " lord parties, " + aroundHideout
                    + " bandits around each hideout, " + hideoutsMax + " hideouts per kind, " + caravansPerOwner + " caravan per AI owner, max " + lootersMax + " Looters parties, trim once " + (trimOnce ? "on" : "off"));
            }
            catch (Exception e) { Log.W("world-limits.json: " + e.Message); }
        }
    }
}

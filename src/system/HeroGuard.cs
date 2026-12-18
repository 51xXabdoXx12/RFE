// ============================================================================================================
//  HeroGuard.cs (v4, 08/12/2026: with the Studio rule «موت الأبطال» on (Life.cs), only REAL PLAYERS are protected,
//  and their family too only when protectFamily is set; hero-guard.json applies only while that rule is off)
//  (v3, 03/12/2026) — heroes of REAL PLAYERS' clans are never gone for good. Everyone else
//  (AI lords, their families, notables, wanderers not in a player's clan) lives and dies as in normal Bannerlord.
//
//  Ahmed (17:45): "ممكن نحط إن الأبطال يموتوا، لكن البطل اللي في عشيرة لاعب حقيقي ما ينفعش يموت."
//  A protected hero who falls in battle is WOUNDED, not dead: he is out of that battle (his troops fight on under
//  the AI, Battle.cs part 3), and after it he is captured if his side lost, or wounded and healing if it won.
//  No execution, old age, murder, labor or any other final death for him.
//
//  Who is protected ("player clan"):
//    - a player's hero: StringId "Player<n>" (Coop id "Hero_Player<n>"), or a HeroId in Coop's player list;
//    - every hero whose Clan is a player clan: a clan whose leader, or any of whose heroes, is a player's hero
//      (the player, his family, his companions, a spouse who joined his clan); also Hero.CompanionOf a player clan.
//  The list of player clans is rebuilt every 30 s on the server (Clan.All, 146 clans). Until it has been built
//  once, EVERY hero is protected (never a wrong death while the server is starting).
//
//  Two hooks, server only:
//    1. Hero.CanDie(cause) answers "no" for a protected hero (postfix). Bannerlord asks this before it decides, so
//       its own code takes the living path: an auto-resolved battle wounds him, old age never marks him.
//    2. KillCharacterAction.ApplyInternal is stopped (prefix) for a protected hero, for callers that do not ask
//       first (execution, murder, labor, forced deaths). A prisoner stays a prisoner.
//  Let through even for protected heroes: "Lost" (KillCharacterAction.ApplyByRemove — taken out on purpose; blocking
//  it breaks the game's bookkeeping) and a hero the Studio is deleting right now (AdminHost "delete-character"
//  calls HeroGuard.AllowOnce first).
//  Each stopped death is logged (hero, killer, kind of death, caller); deaths of other heroes are counted.
//  Settings: C:\ProgramData\Aurelion\Admin\hero-guard.json
//    {"enabled": true, "protect": "players", "allow": ["Lost"]}   protect: "players" (default) or "all"
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class HeroGuard
    {
        public static volatile bool Server;
        static volatile bool enabled = true;
        static volatile bool protectAll = false;
        static HashSet<string> allow = new HashSet<string> { "Lost" };
        static readonly Dictionary<string, DateTime> allowOnce = new Dictionary<string, DateTime>();
        static readonly object gate = new object();
        static DateTime stamp = DateTime.MinValue, nextLoad = DateTime.MinValue, nextClans = DateTime.MinValue;
        const string Defaults = "{\r\n  \"enabled\": true,\r\n  \"protect\": \"players\",\r\n  \"allow\": [\"Lost\"],\r\n  \"help\": \"enabled: heroes of real players' clans never die for good (a fallen one is wounded; no execution, old age, murder, labor). protect: players = only heroes in a real player's clan (others die as in normal Bannerlord), all = no hero dies. allow: kinds of death still let through (None, Murdered, DiedInLabor, DiedOfOldAge, DiedInBattle, WoundedInBattle, Executed, ExecutionAfterMapEvent, Lost). Lost = removed from the game on purpose; keep it.\"\r\n}\r\n";

        // player clans, rebuilt every 30 s on the server; null = not built yet (then everyone is protected)
        static volatile HashSet<object> playerClans;
        static volatile HashSet<string> playerHeroIds = new HashSet<string>();
        sealed class RefEq : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) { return ReferenceEquals(a, b); }
            public int GetHashCode(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
        }

        public static int TryPatch(Harmony h)
        {
            try
            {
                var t = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Actions.KillCharacterAction");
                if (t == null) return 0;
                var m = AccessTools.Method(t, "ApplyInternal");
                if (m == null || m.GetParameters().Length != 5 || m.GetParameters()[0].Name != "victim" || m.GetParameters()[2].Name != "actionDetail")
                { Log.W("HeroGuard: KillCharacterAction.ApplyInternal is not what this code expects, hero guard OFF"); return -1; }
                h.Patch(m, new HarmonyMethod(typeof(HeroGuard).GetMethod("KillPrefix", BindingFlags.Static | BindingFlags.Public)) { priority = Priority.First });
                var hero = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Hero");
                var cd = hero == null ? null : AccessTools.Method(hero, "CanDie");
                bool canDie = cd != null && cd.ReturnType == typeof(bool) && cd.GetParameters().Length == 1 && cd.GetParameters()[0].ParameterType == m.GetParameters()[2].ParameterType;
                if (canDie) h.Patch(cd, null, new HarmonyMethod(typeof(HeroGuard).GetMethod("CanDiePostfix", BindingFlags.Static | BindingFlags.Public)) { priority = Priority.Last });
                else Log.W("HeroGuard: Hero.CanDie is not what this code expects; only the death itself is stopped");
                Log.W("HeroGuard v3: ready (heroes of real players' clans: wounded, never dead; other heroes as in normal Bannerlord; " + string.Join(", ", allow.ToArray()) + " let through" + (canDie ? "" : "; CanDie hook OFF") + ")");
                return 1;
            }
            catch (Exception e) { Log.W("HeroGuard setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        // the Studio deletes a character: let this one hero die once (within 60 s)
        public static void AllowOnce(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return;
            var until = DateTime.UtcNow.AddSeconds(60);
            lock (gate)
            {
                allowOnce[heroId] = until;                                                     // Coop id, e.g. Hero_Player4662
                if (heroId.StartsWith("Hero_", StringComparison.Ordinal)) allowOnce[heroId.Substring(5)] = until;   // the hero's StringId, e.g. Player4662
            }
        }

        static PropertyInfo pName, pStringId, pClan, pCompanionOf, cLeader, cHeroes;
        static void Props(object hero)
        {
            if (pName != null) return;
            var ht = hero.GetType();
            pStringId = ht.GetProperty("StringId"); pClan = ht.GetProperty("Clan", BindingFlags.Instance | BindingFlags.Public); pCompanionOf = ht.GetProperty("CompanionOf", BindingFlags.Instance | BindingFlags.Public);
            pName = ht.GetProperty("Name");
        }
        static bool IsPlayerHeroId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id.StartsWith("Player", StringComparison.Ordinal)) return true;    // Coop's player heroes: Player<n>
            return playerHeroIds.Contains(id);
        }
        static string Sid(object o) { try { return o == null ? null : Convert.ToString(o.GetType().GetProperty("StringId").GetValue(o, null)); } catch { return null; } }

        // is this hero in a real player's clan (or is protection for everyone on)?
        static bool Protected(object hero, string id)
        {
            // Studio rule «موت الأبطال» (Life.cs): only real players (and their family when asked) are protected
            var death = GameRules.Active("heroDeath");
            if (death != null)
            {
                if (IsPlayerHeroId(id)) return true;
                if (!Life.Bo(death, "protectFamily", false)) return false;
                if (playerClans == null) return true;
                return InClans(hero);
            }
            if (protectAll) return true;
            var pcs = playerClans;
            if (pcs == null) return true;                     // not built yet: protect everyone
            if (IsPlayerHeroId(id)) return true;
            object clan = null;
            try { clan = pClan == null ? null : pClan.GetValue(hero, null); } catch { }
            if (clan != null && pcs.Contains(clan)) return true;
            object comp = null;                               // a companion of a player clan
            try { comp = pCompanionOf == null ? null : pCompanionOf.GetValue(hero, null); } catch { }
            return comp != null && pcs.Contains(comp);
        }

        static bool InClans(object hero)
        {
            var pcs = playerClans;
            if (pcs == null) return false;
            object clan = null, comp = null;
            try { Props(hero); clan = pClan == null ? null : pClan.GetValue(hero, null); } catch { }
            if (clan != null && pcs.Contains(clan)) return true;
            try { comp = pCompanionOf == null ? null : pCompanionOf.GetValue(hero, null); } catch { }
            return comp != null && pcs.Contains(comp);
        }
        // a real player's own hero (Coop's player list or StringId Player<n>)
        public static bool IsRealPlayer(TaleWorlds.CampaignSystem.Hero h) { try { return h != null && IsPlayerHeroId(h.StringId); } catch { return false; } }
        // the hero is in a real player's clan (wife, children, companions...) or is the player
        public static bool InPlayerClan(TaleWorlds.CampaignSystem.Hero h) { try { return h != null && (IsRealPlayer(h) || InClans(h)); } catch { return false; } }
        // what HeroGuard would answer: this hero may not die for good
        public static bool ProtectedFromDeath(TaleWorlds.CampaignSystem.Hero h) { try { Props(h); return Protected(h, h.StringId); } catch { return true; } }

        // Hero.CanDie(cause): "no" for a protected hero, so Bannerlord picks the living path itself
        public static void CanDiePostfix(object __instance, object[] __args, ref bool __result)
        {
            if (!Server || !enabled || __instance == null || __args == null || __args.Length < 1) return;
            try
            {
                var cause = Convert.ToString(__args[0]);
                Props(__instance);
                var id = Convert.ToString(pStringId.GetValue(__instance, null));
                lock (gate) { DateTime until; if (id != null && allowOnce.TryGetValue(id, out until) && until > DateTime.UtcNow) { __result = true; return; } }   // Studio delete: let it through
                if (Protected(__instance, id))
                {
                    if (!__result || allow.Contains(cause)) return;
                    __result = false;
                    canDieNo++;
                    return;
                }
                // not protected: the Studio's death rule decides (null = the game's own answer)
                var h = __instance as TaleWorlds.CampaignSystem.Hero;
                var say = h == null ? null : Life.CanDie(h, cause);
                if (say.HasValue) __result = say.Value;
            }
            catch { }
        }
        static int canDieNo, otherDied;
        public static int TakeCanDieCount() { var n = canDieNo; canDieNo = 0; return n; }

        public static bool KillPrefix(object[] __args)
        {
            if (!Server || !enabled || __args == null || __args.Length < 3 || __args[0] == null) return true;
            var victim = __args[0]; var killer = __args[1];
            try
            {
                var detail = Convert.ToString(__args[2]);
                Props(victim);
                var id = Convert.ToString(pStringId.GetValue(victim, null));
                var name = Convert.ToString(pName.GetValue(victim, null));
                var kname = killer == null ? "-" : Convert.ToString(pName.GetValue(killer, null));
                bool once = false;
                lock (gate)
                {
                    DateTime until;
                    if (id != null && allowOnce.TryGetValue(id, out until)) once = until > DateTime.UtcNow;   // kept until it runs out (60 s): CanDie, asked right after, must also say yes
                }
                bool prot = Protected(victim, id);
                if (!prot) { otherDied++; try { Life.Died(detail); } catch { } try { Life.Journal(victim, detail, kname); } catch { } return true; }   // not protected: normal Bannerlord death
                var from = Caller();
                if (once || allow.Contains(detail))
                {
                    Log.W("HeroGuard: let " + name + " (" + id + ") die: " + detail + (once ? " (Studio delete)" : "") + ", killer " + kname + "  <- " + from);
                    try { Life.Journal(victim, detail, kname); } catch { }
                    return true;
                }
                Log.W("HeroGuard: STOPPED the death of " + name + " (" + id + ", player clan): " + detail + ", killer " + kname + "  <- " + from);
                return false;
            }
            catch (Exception e) { Log.W("HeroGuard: " + (e.InnerException ?? e).Message + " (death let through)"); return true; }
        }

        static string Caller()
        {
            try
            {
                var st = new StackTrace(2, false);
                var parts = new List<string>();
                foreach (var f in st.GetFrames() ?? new StackFrame[0])
                {
                    var m = f.GetMethod(); if (m == null) continue;
                    var dt = m.DeclaringType == null ? "" : m.DeclaringType.Name;
                    if (dt == "HeroGuard") continue;
                    parts.Add(dt + "." + m.Name);
                    if (parts.Count >= 6) break;
                }
                return string.Join(" <- ", parts.ToArray());
            }
            catch { return "?"; }
        }

        // player clans: a clan whose leader or any of whose heroes is a player's hero (Coop player list or StringId Player<n>)
        static object players; static PropertyInfo playersList; static FieldInfo plHero;
        static int lastClanCount = -1;
        static void RebuildPlayerClans()
        {
            // Coop's player list (all players the server knows): HeroId "Hero_Player<n>" -> StringId
            var ids = new HashSet<string>();
            int nPlayers = 0;
            try
            {
                if (players == null) players = AdminHost.Resolve("GameInterface.Services.Players.IPlayerManager");
                if (players != null)
                {
                    if (playersList == null)
                    {
                        var it = players.GetType().GetInterfaces().First(i => i.FullName == "GameInterface.Services.Players.IPlayerManager");
                        playersList = it.GetProperty("Players");
                    }
                    var list = playersList.GetValue(players, null) as IEnumerable;
                    if (list != null)
                        foreach (var pl in list)
                        {
                            if (pl == null) continue;
                            if (plHero == null) plHero = pl.GetType().GetField("HeroId");
                            var hid = plHero == null ? null : Convert.ToString(plHero.GetValue(pl));
                            if (string.IsNullOrEmpty(hid)) continue;
                            ids.Add(hid); nPlayers++;
                            if (hid.StartsWith("Hero_", StringComparison.Ordinal)) ids.Add(hid.Substring(5));
                        }
                }
            }
            catch { }
            playerHeroIds = ids;

            var ct = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Clan");
            if (ct == null) return;
            var all = ct.GetProperty("All", BindingFlags.Static | BindingFlags.Public);
            var clans = all == null ? null : all.GetValue(null, null) as IEnumerable;
            if (clans == null) return;
            if (cLeader == null) { cLeader = ct.GetProperty("Leader"); cHeroes = ct.GetProperty("Heroes"); }
            var set = new HashSet<object>(new RefEq());
            int n = 0;
            foreach (var c in clans)
            {
                if (c == null) continue;
                n++;
                bool mine = IsPlayerHeroId(Sid(cLeader.GetValue(c, null)));
                if (!mine)
                {
                    var hs = cHeroes.GetValue(c, null) as IEnumerable;
                    if (hs != null) foreach (var h in hs) { if (IsPlayerHeroId(Sid(h))) { mine = true; break; } }
                }
                if (mine) set.Add(c);
            }
            if (n == 0) return;                            // campaign not loaded yet: keep protecting everyone
            bool first = playerClans == null;
            playerClans = set;
            if (first || set.Count != lastClanCount)
                Log.W("HeroGuard: " + set.Count + " player clan(s) protected out of " + n + " clans (" + nPlayers + " player(s) in Coop's list)" + (first ? (protectAll ? "; hero-guard.json protect=all: no hero dies at all" : "; other heroes now live and die as in normal Bannerlord") : ""));
            lastClanCount = set.Count;
        }

        static long sumNo, sumOther; static DateTime nextSum = DateTime.UtcNow.AddMinutes(10);
        public static void Tick(string dir)
        {
            Server = true;
            var now = DateTime.UtcNow;
            if (now >= nextClans)
            {
                nextClans = now.AddSeconds(30);
                try { RebuildPlayerClans(); } catch (Exception e) { Log.W("HeroGuard: player clans: " + (e.InnerException ?? e).Message + " (keeping the last list)"); }
            }
            if (now < nextLoad) return;
            nextLoad = now.AddSeconds(30);
            // 12/12: summed and written every 10 min (was every 30 s: 3,191 lines a day, 12% of the log)
            sumNo += TakeCanDieCount(); sumOther += otherDied; otherDied = 0;
            if (now >= nextSum)
            {
                nextSum = now.AddMinutes(10);
                if (sumNo > 0) Log.W("HeroGuard: answered 'cannot die' " + sumNo + " time(s) in the last 10 min (player clans: the game took the living path)");
                if (sumOther > 0) Log.W("HeroGuard: " + sumOther + " hero(es) outside player clans died normally in the last 10 min");
                sumNo = 0; sumOther = 0;
            }
            try
            {
                var f = Path.Combine(dir, "hero-guard.json");
                if (!File.Exists(f)) { Directory.CreateDirectory(dir); File.WriteAllText(f, Defaults, new UTF8Encoding(false)); }
                var t = File.GetLastWriteTimeUtc(f);
                if (t == stamp) return;
                stamp = t;
                var d = Mj.Parse(File.ReadAllText(f)) as Dictionary<string, object>;
                if (d == null) { Log.W("hero-guard.json: not valid JSON, keeping the current values"); return; }
                enabled = Mj.B(d, "enabled", true);
                protectAll = string.Equals(Mj.S(d, "protect", "players").Trim(), "all", StringComparison.OrdinalIgnoreCase);
                var a = new HashSet<string>();
                object ao;
                if (d.TryGetValue("allow", out ao) && ao is IEnumerable && !(ao is string))
                    foreach (var x in (IEnumerable)ao) { var s = Convert.ToString(x).Trim(); if (s.Length > 0) a.Add(s); }
                else a.Add("Lost");
                allow = a;
                Log.W("hero-guard.json: " + (!enabled ? "OFF" : protectAll ? "on, no hero dies" : "on, heroes of real players' clans never die") + ", let through: " + (a.Count > 0 ? string.Join(", ", a.ToArray()) : "nothing"));
            }
            catch (Exception e) { Log.W("hero-guard.json: " + e.Message); }
        }
    }
}

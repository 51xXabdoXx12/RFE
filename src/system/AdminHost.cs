// =====================================================================================
//  system/AdminHost.cs — نظام إدارة اللاعبين (جزء السيرفر)
//  ملف نظام: الاستوديو بيكتبه من جديد مع كل بناء. متعدّلش فيه — أي تعديل هيتمسح.
//
//  بيشتغل على السيرفر بس (على أجهزة اللاعيبة بيفضل نايم ومش بيعمل حاجة).
//  بيتكلم مع الاستوديو عن طريق ملفات في  C:\ProgramData\Aurelion\Admin :
//    state\players.json     اللاعيبة الأونلاين دلوقتي (بيتكتب كل 3 ثواني)
//    state\server.json      حالة نظام الإدارة على السيرفر
//    state\catalog.json     كل أوامر Coop (تبويب CHEATS) بأسمائها ووصفها
//    known-players.json     كل لاعب دخل السيرفر قبل كده
//    bans.json              قايمة الحظر بتاعتنا (بالاسم والسبب) — منها بيتعمل ملف حظر Coop
//    commands\*.json        أوامر من الاستوديو (طرد / حظر / فك حظر / أمر Coop) — بتتنفذ وتتنقل لـ commands\done
//    audit.jsonl            سجل كل فعل: مين عمل إيه لمين وإمتى (مابيتمسحش)
//    alerts.jsonl           تنبيهات الحاجات الغريبة (غش محتمل)
//    admin-config.json      حدود كشف الغش (الاستوديو بيكتبها)
//  كل التعامل مع Coop واللعبة بالـ reflection، فمش بيعتمد على إصدار معين.
// =====================================================================================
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
    public static class AdminHost
    {
        public const int Version = 12;
        static readonly BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static string Root { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin"); } }
        static string StateDir { get { return Path.Combine(Root, "state"); } }
        static string CmdDir { get { return Path.Combine(Root, "commands"); } }

        static bool isServer, gaveUp;
        static DateTime nextProbe = DateTime.MinValue, nextSnap = DateTime.MinValue, nextCmd = DateTime.MinValue, nextKnownSave = DateTime.MinValue, nextWorld = DateTime.MinValue;
        static int probes, errors;
        static DateTime nextTime = DateTime.MinValue;
        static object playerManager, terminator, banList, dispatcher, registry;
        static MethodInfo tryResolve;
        static readonly Dictionary<string, Online> online = new Dictionary<string, Online>();
        static Dictionary<string, object> known;
        static bool knownDirty;
        static DateTime bansStamp = DateTime.MinValue;
        static string banPath, banFormat;
        static readonly Dictionary<string, DateTime> ignoreUntil = new Dictionary<string, DateTime>();   // players an admin just changed (no cheat alert)
        static readonly Dictionary<string, DateTime> alertSeen = new Dictionary<string, DateTime>();
        static AdminCfg cfg = new AdminCfg();
        static DateTime cfgStamp = DateTime.MinValue;

        class Online { public string Ip = ""; public DateTime Since; public Snap Last; }
        class Snap { public DateTime At; public double Gold, Renown, Troops, Skills, Settlements, X, Y; public bool Pos, Prisoner; }
        class AdminCfg
        {
            public bool CheatsEnabled = true;
            public double GoldMinJump = 50000; public double GoldPerMin = 100000, RenownPerMin = 300, TroopsPerMin = 150, SkillsPerMin = 60, SettlementsPerMin = 2;
            public bool SameIpAlert = true;
            public double MapJump = 80;   // map units between two 3-second checks
            public bool AlwaysTime = true;   // campaign time always runs at normal speed; players can't pause or speed it up
        }

        // ------------------------------------------------------------------ called by SubModule
        static Harmony harmony; static bool clientOff;
        public static void Start(Harmony h) { harmony = h; Log.W("AdminHost v" + Version + " ready (waits until the Coop server is up)"); PerfSetup(); PolicySetup(); try { Battle.Setup(h); } catch (Exception e) { Log.W("Battle setup: " + (e.InnerException ?? e).Message); } try { AdminClient.Start(h); } catch (Exception e) { clientOff = true; Log.W("AdminClient off: " + (e.InnerException ?? e).Message); } try { Slots.InstallClient(h); } catch (Exception e) { Log.W("Slots client: " + e.Message); } try { GameRules.Start(h); } catch (Exception e) { Log.W("GameRules: " + (e.InnerException ?? e).Message); } }


        // ===== policy: "Send troops" (04/12/2026, Ahmed) =====
        // Allowed ONLY against bandits (looters and the other bandit parties) and in hideouts. Everywhere else it stays off:
        // towns, castles, villages, sieges, lords, and other players. The hideout option is the game's own (not touched here).
        // The encounter option lives in the game's menus, so this runs on the players' machines (Aurelion.Core ships with Coop).
        static void PolicySetup()
        {
            try
            {
                int n = 0;
                var t = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignBehaviors.EncounterGameMenuBehavior");
                if (t == null) Log.W("Policy: EncounterGameMenuBehavior not found");
                else
                {
                    var c = AccessTools.Method(t, "game_menu_encounter_order_attack_on_condition");
                    if (c != null) { harmony.Patch(c, null, new HarmonyMethod(typeof(AdminHost).GetMethod("SendTroopsCond", BindingFlags.Static | BindingFlags.Public)) { priority = Priority.Last }); n++; }
                    else Log.W("Policy: game_menu_encounter_order_attack_on_condition not found");
                    var q = AccessTools.Method(t, "game_menu_encounter_order_attack_on_consequence");
                    if (q != null) { harmony.Patch(q, new HarmonyMethod(typeof(AdminHost).GetMethod("SendTroopsCons", BindingFlags.Static | BindingFlags.Public)) { priority = Priority.First }); n++; }
                    else Log.W("Policy: game_menu_encounter_order_attack_on_consequence not found");
                }
                Log.W("Policy: Send troops only against bandits / looters and in hideouts; towns, castles, lords, players: OFF (" + n + " menu methods patched)");
            }
            catch (Exception e) { Log.W("PolicySetup: " + (e.InnerException ?? e).Message); }
        }

        public static void SendTroopsCond(ref bool __result) { if (__result && !SendTroopsAllowed()) __result = false; }
        public static bool SendTroopsCons() { return SendTroopsAllowed(); }

        // true only when every party on the enemy side is a bandit party (no settlement, no lord, no player, no siege)
        static PropertyInfo stBattle, stEncParty, stPlayerSide, stAttSide, stDefSide, stParties, stMepParty, stIsSettlement, stMobile, stIsBandit, stSiege;
        static bool SendTroopsAllowed()
        {
            try
            {
                if (stBattle == null)
                {
                    var pe = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Encounters.PlayerEncounter");
                    var me = AccessTools.TypeByName("TaleWorlds.CampaignSystem.MapEvents.MapEvent");
                    var ms = AccessTools.TypeByName("TaleWorlds.CampaignSystem.MapEvents.MapEventSide");
                    var mp = AccessTools.TypeByName("TaleWorlds.CampaignSystem.MapEvents.MapEventParty");
                    var pb = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Party.PartyBase");
                    var mo = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Party.MobileParty");
                    if (pe == null || me == null || ms == null || mp == null || pb == null || mo == null) return false;
                    stEncParty = pe.GetProperty("EncounteredParty", BindingFlags.Static | BindingFlags.Public);
                    stPlayerSide = me.GetProperty("PlayerSide"); stAttSide = me.GetProperty("AttackerSide"); stDefSide = me.GetProperty("DefenderSide");
                    stSiege = me.GetProperty("IsSiegeAssault");
                    stParties = ms.GetProperty("Parties"); stMepParty = mp.GetProperty("Party");
                    stIsSettlement = pb.GetProperty("IsSettlement"); stMobile = pb.GetProperty("MobileParty"); stIsBandit = mo.GetProperty("IsBandit");
                    stBattle = pe.GetProperty("Battle", BindingFlags.Static | BindingFlags.Public);
                }
                var battle = stBattle.GetValue(null, null);
                if (battle == null)
                {
                    var p = stEncParty.GetValue(null, null);
                    return IsBanditParty(p);
                }
                if (stSiege != null && (bool)stSiege.GetValue(battle, null)) return false;
                var ps = Convert.ToString(stPlayerSide.GetValue(battle, null));
                var enemy = ps == "Attacker" ? stDefSide.GetValue(battle, null) : ps == "Defender" ? stAttSide.GetValue(battle, null) : null;
                if (enemy == null) return IsBanditParty(stEncParty.GetValue(null, null));   // not in the battle yet: the party met
                var list = stParties.GetValue(enemy, null) as IEnumerable;
                if (list == null) return false;
                int count = 0;
                foreach (var mep in list)
                {
                    if (mep == null) continue;
                    if (!IsBanditParty(stMepParty.GetValue(mep, null))) return false;
                    count++;
                }
                return count > 0;
            }
            catch { return false; }
        }
        static bool IsBanditParty(object partyBase)
        {
            if (partyBase == null) return false;
            if ((bool)stIsSettlement.GetValue(partyBase, null)) return false;
            var m = stMobile.GetValue(partyBase, null);
            return m != null && (bool)stIsBandit.GetValue(m, null);
        }

        public static void Tick()
        {
            PerfFrame();
            Battle.Tick(isServer);   // battles and performance (Battle.cs)
            try { GameRules.Tick(isServer, isServer ? StateDir : null); } catch { }   // live gameplay rules from the Studio (GameRules.cs)
            try { WorldBalance.Patch(); } catch { }   // 13/12: world balance model hooks, server AND players' games (WorldBalance.cs)
            try { Garrisons.Patch(); } catch { }   // 13/12 batch 3: garrison size limit, wages, food (Garrisons.cs)
            try { RealmStore.Patch(); } catch { }   // batch 4: town food storage (RealmStore.cs)
            // Keep chooser/menu cleanup alive even if the separate admin panel is disabled after an error.
            if (!isServer)
            {
                try { if (TaleWorlds.InputSystem.Input.InputManager != null) UiKeep.Tick(); } catch (Exception e) { Log.W("UiKeep: " + e.Message); }
            }
            if (!isServer && !clientOff)
            {
                try { AdminClient.Tick(); }
                catch (Exception e) { clientOff = true; try { AdminClient.Close(); } catch { } Log.W("AdminClient off: " + (e.InnerException ?? e).Message); }
            }
            if (gaveUp) return;
            var now = DateTime.UtcNow;
            try
            {
                if (!isServer)
                {
                    if (now < nextProbe) return;
                    nextProbe = now.AddSeconds(5);
                    if (++probes > 720) { gaveUp = true; return; }   // ~1 hour: this is a player's game, not the server
                    if (!Probe()) return;
                }
                if (now >= nextCmd) { nextCmd = now.AddSeconds(1); ProcessCommands(); SyncBans(false); LoadCfg(); LoadAdmins(); GatewayStart(); LoadTestMode(); SaveLaunchers(false); }
                if (now >= nextSnap) { nextSnap = now.AddSeconds(3); Snapshot(); }
                if (now >= nextWorld) { nextWorld = now.AddSeconds(60); WriteWorld(); SyncBans(true); }
                RunMainQueue(); RunLater();
                if (isServer) { try { CrashRescue.Tick(); } catch (Exception e) { Log.W("CrashRescue: " + e.Message); } }   // 10/12 (CrashRescue.cs)
                if (isServer) { try { PlayerArchive.Tick(); } catch (Exception e) { Log.W("PlayerArchive: " + e.Message); } }   // 10/12 (PlayerArchive.cs)
                if (isServer) { try { SaveStats.Tick(); } catch (Exception e) { Log.W("SaveStats: " + e.Message); } }   // 10/12 (SaveStats.cs, once after start)
                if (isServer) { try { TwinFeed.Tick(); } catch (Exception e) { Log.W("TwinFeed: " + e.Message); } }   // 10/12 (TwinFeed.cs, read-only live feed for Aurelion Twin)
                if (isServer) { try { Maintenance.Tick(); } catch (Exception e) { Log.W("Maintenance: " + e.Message); } }   // 12/12 (Maintenance.cs: restart countdown, AFK, auto-free)
                if (isServer) { try { RealmCore.Tick(); } catch (Exception e) { Log.W("RealmCore: " + e.Message); } }   // 13/12 (RealmCore.cs: kingdoms foundation, event bus + state ledger)
                if (isServer) { try { RealmCommands.Tick(); } catch (Exception e) { Log.W("RealmCommands: " + e.Message); } }   // 13/12 (RealmCommands.cs: orders, roles, results, players' channel)
                if (isServer) { try { WorldBalance.Tick(); } catch (Exception e) { Log.W("WorldBalance: " + e.Message); } }   // 13/12 (WorldBalance.cs: births caps, caravan limits, lord trim)
                if (isServer) { try { Garrisons.Tick(); } catch (Exception e) { Log.W("Garrisons: " + e.Message); } }   // 13/12 batch 3 (Garrisons.cs: 700/1500 garrisons, AI recruits and trains)
                if (isServer) { try { RealmStore.Tick(); } catch (Exception e) { Log.W("RealmStore: " + e.Message); } }   // batch 4 (RealmStore.cs: treasury, granary, convoys)
                if (isServer) { try { RealmClan.Tick(); } catch (Exception e) { Log.W("RealmClan: " + e.Message); } }
                if (isServer) { try { RealmHeirs.Tick(); } catch (Exception e) { Log.W("RealmHeirs: " + e.Message); } }   // batch 6 (RealmHeirs.cs: no kingdom/clan without a head)
                if (isServer) { try { RealmSpend.Tick(); } catch (Exception e) { Log.W("RealmSpend: " + e.Message); } }
                if (isServer) { try { RealmWar.Tick(); } catch (Exception e) { Log.W("RealmWar: " + e.Message); } }
                if (isServer) { try { RealmPolitics.Tick(); } catch (Exception e) { Log.W("RealmPolitics: " + e.Message); } }
                if (isServer) { try { HideoutWatch.Tick(); } catch (Exception e) { Log.W("HideoutWatch: " + e.Message); } }
                if (isServer) { try { RealmOrders.Tick(); } catch (Exception e) { Log.W("RealmOrders: " + e.Message); } }   // 14/12: orders to players + penalties   // 13/12: facts of every player's hideout battle (log only)   // batch 8 (RealmPolitics.cs: loyalty, coups, elections)   // batch 7 (RealmWar.cs: war brain + AiHold release after restart)   // batch 6 (RealmSpend.cs: AI rulers pay poor garrisons)   // batch 5 (RealmClan.cs: clan army keeps following its leader)
                if (isServer) { try { RealmTrade.Tick(); } catch (Exception e) { Log.W("RealmTrade: " + e.Message); } }   // 13/12 batch 3 (RealmTrade.cs: supply lines + trade routes)
                if (now >= nextSched) { nextSched = now.AddSeconds(5); ProcessSchedules(); }
                if (now >= nextTime) { nextTime = now.AddSeconds(4); TimeKeep(); }
                if (knownDirty && now >= nextKnownSave) { nextKnownSave = now.AddSeconds(30); SaveKnown(); }
                errors = 0;
            }
            catch (Exception e)
            {
                if (++errors <= 20) Log.W("AdminHost.Tick: " + e);
                if (errors > 200) { gaveUp = true; Log.W("AdminHost stopped after repeated errors"); }
            }
        }

        // ------------------------------------------------------------------ finding Coop's services
        internal static object Resolve(string typeName)
        {
            try
            {
                if (tryResolve == null)
                {
                    var cp = AccessTools.TypeByName("GameInterface.ContainerProvider");
                    if (cp == null) return null;
                    tryResolve = cp.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                        .FirstOrDefault(m => m.Name == "TryResolve" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1);
                    if (tryResolve == null) return null;
                }
                var t = AccessTools.TypeByName(typeName);
                if (t == null) return null;
                var args = new object[1];
                var ok = tryResolve.MakeGenericMethod(t).Invoke(null, args);
                return ok is bool && (bool)ok ? args[0] : null;
            }
            catch (Exception e) { Log.W("Resolve " + typeName + ": " + (e.InnerException ?? e).Message); return null; }
        }

        static bool Probe()
        {
            if (Resolve("Coop.Core.Server.ICoopServer") == null) return false;
            playerManager = Resolve("GameInterface.Services.Players.IPlayerManager");
            if (playerManager == null) return false;
            terminator = Resolve("Coop.Core.Server.Connections.IPeerTerminator") ?? Resolve("Coop.Core.Server.Connections.IJoinPeerTerminator");   // renamed in Coop 0.1.8
            banList = Resolve("Coop.Core.Server.Connections.ISteamBanList");
            registry = Resolve("Common.Commands.ICoopCommandRegistry");
            var argsFactory = Resolve("Common.Commands.ICoopCommandArgsFactory");
            try
            {
                var dt = AccessTools.TypeByName("GameInterface.Services.LiveTesting.LiveTestCommandDispatcher");
                if (dt != null)
                {
                    var inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                    var c2 = dt.GetConstructors(inst).FirstOrDefault(c => c.GetParameters().Length == 2);
                    if (c2 != null && registry != null && argsFactory != null) dispatcher = c2.Invoke(new[] { registry, argsFactory });
                    else { var c0 = dt.GetConstructors(inst).FirstOrDefault(c => c.GetParameters().Length == 0); if (c0 != null) dispatcher = c0.Invoke(null); }
                }
            }
            catch (Exception e) { Log.W("dispatcher: " + (e.InnerException ?? e).Message); }
            isServer = true; serverSince = DateTime.UtcNow;
            Directory.CreateDirectory(StateDir); Directory.CreateDirectory(CmdDir); Directory.CreateDirectory(Path.Combine(CmdDir, "done"));
            try
            {
                var sb = AccessTools.TypeByName("Coop.Core.Server.Connections.SteamBanList");
                var rp = sb == null ? null : sb.GetMethods(All).FirstOrDefault(m => m.Name == "ResolvePath" && m.IsStatic && m.GetParameters().Length == 0);
                if (rp != null) banPath = rp.Invoke(null, null) as string;
            }
            catch (Exception e) { Log.W("ban path: " + (e.InnerException ?? e).Message); }
            if (string.IsNullOrEmpty(banPath)) banPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "CoopData", "DedicatedServer", "steam-bans.json");
            try { var f = Path.Combine(StateDir, "ban-format.txt"); if (File.Exists(f)) banFormat = File.ReadAllText(f).Trim(); } catch { }
            LoadKnown(); LoadCfg();
            WriteCatalog();
            SyncBans(true);
            WriteServerState();
            PatchChat();
            Slots.InstallServer(harmony, ConnectedIds);
            Audit("system", "النظام", "server-start", "", "", "", true, "نظام الإدارة اشتغل على السيرفر");
            Log.W("AdminHost: server mode ON (players=" + (playerManager != null) + " kick=" + (terminator != null) + " bans=" + (banList != null) + " commands=" + (dispatcher != null) + ") banFile=" + banPath);
            return true;
        }

        static void WriteServerState()
        {
            var d = new Dictionary<string, object>();
            d["version"] = Version; d["started"] = Iso(DateTime.Now); d["kick"] = terminator != null; d["ban"] = banList != null;
            d["commands"] = dispatcher != null; d["banFile"] = banPath ?? ""; d["banFormat"] = banFormat ?? ""; d["build"] = Rules.BuildVersion;
            WriteJson(Path.Combine(StateDir, "server.json"), d);
        }

        // ------------------------------------------------------------------ players
        static IEnumerable<object> Players()
        {
            var p = Get(playerManager, "Players") as IEnumerable;
            if (p == null) yield break;
            foreach (var x in p) if (x != null) yield return x;
        }

        // live gameplay rules (GameRules.cs): every registered player's Coop hero id + the hero object
        public static List<KeyValuePair<string, object>> PlayerHeroes()
        {
            var l = new List<KeyValuePair<string, object>>();
            if (playerManager == null) return l;
            foreach (var p in Players())
            {
                var id = Str(Get(p, "HeroId"));
                if (id.Length == 0) continue;
                object h = null;
                try { h = FindHero(id, p); } catch { }
                if (h != null) l.Add(new KeyValuePair<string, object>(id, h));
            }
            return l;
        }
        // KingdomRules.cs: the heroes of the players connected right now
        public static List<object> OnlinePlayerHeroes()
        {
            var l = new List<object>();
            if (playerManager == null) return l;
            foreach (var p in Players())
            {
                var cid = Str(Get(p, "ControllerId")); var id = Str(Get(p, "HeroId"));
                if (cid.Length == 0 || id.Length == 0 || Peer(cid) == null) continue;
                object h = null;
                try { h = FindHero(id, p); } catch { }
                if (h != null) l.Add(h);
            }
            return l;
        }
        // KingdomRules.cs v3: the hero a Coop controller (player) plays
        public static object HeroOfController(string controllerId)
        {
            if (playerManager == null || string.IsNullOrEmpty(controllerId)) return null;
            foreach (var p in Players())
            {
                var cid = Str(Get(p, "ControllerId")); var id = Str(Get(p, "HeroId"));
                if (cid != controllerId || id.Length == 0) continue;
                try { return FindHero(id, p); } catch { return null; }
            }
            return null;
        }
        // RealmCommands.cs (13/12): the Coop controller id of the player who plays this hero ("" = AI / offline)
        internal static string ControllerOfHero(object hero)
        {
            if (playerManager == null || hero == null) return "";
            try
            {
                foreach (var p in Players())
                {
                    var cid = Str(Get(p, "ControllerId")); var id = Str(Get(p, "HeroId"));
                    if (cid.Length == 0 || id.Length == 0) continue;
                    object h = null;
                    try { h = FindHero(id, p); } catch { }
                    if (ReferenceEquals(h, hero)) return cid;
                }
            }
            catch { }
            return "";
        }
        // KingdomRules.cs: a chat line to the player who plays this hero (if he is online)
        public static void TellHero(object hero, string text)
        {
            if (playerManager == null || hero == null) return;
            foreach (var p in Players())
            {
                var cid = Str(Get(p, "ControllerId")); var id = Str(Get(p, "HeroId"));
                if (cid.Length == 0 || id.Length == 0) continue;
                object h = null;
                try { h = FindHero(id, p); } catch { }
                if (!ReferenceEquals(h, hero)) continue;
                var peer = Peer(cid);
                if (peer != null) Say(peer, cid, text);
            }
        }
        public static string FreePlayer(string heroId, out bool ok) { return Run("coop.debug.player_captivity.release_player", new List<string> { heroId }, out ok); }
        public static string SetSkillCoop(string heroId, string skill, int value, int old, out bool ok)
        {
            return Run("coop.debug.hero_developer.set_skill", new List<string> { heroId, skill, value.ToString(CultureInfo.InvariantCulture), old.ToString(CultureInfo.InvariantCulture) }, out ok);
        }

        static object Peer(string controllerId)
        {
            try
            {
                var m = playerManager.GetType().GetMethods(All).FirstOrDefault(x => x.Name == "TryGetPeer" && x.GetParameters().Length == 2 && x.GetParameters()[0].ParameterType == typeof(string));
                if (m == null) return null;
                var a = new object[] { controllerId, null };
                var ok = m.Invoke(playerManager, a);
                return ok is bool && (bool)ok ? a[1] : null;
            }
            catch { return null; }
        }

        static void PeerInfo(object peer, out string ip, out int port, out int ping)
        {
            ip = ""; port = 0; ping = -1;
            if (peer == null) return;
            try
            {
                var ep = Get(peer, "EndPoint") ?? Get(peer, "RemoteEndPoint");
                var ipe = (ep ?? peer) as System.Net.IPEndPoint;
                if (ipe != null) { ip = ipe.Address.ToString(); port = ipe.Port; }
                else { var s = Convert.ToString(ep ?? peer); var i = s.LastIndexOf(':'); ip = i > 0 ? s.Substring(0, i) : s; }
                if (ip.StartsWith("::ffff:")) ip = ip.Substring(7);
                var pg = Get(peer, "Ping") ?? Get(peer, "RoundTripTime");
                if (pg != null) ping = Convert.ToInt32(pg, CultureInfo.InvariantCulture);
            }
            catch { }
        }

        static MethodInfo heroFind; static bool heroLogged;
        static object FindHero(string heroId, object player)
        {
            object h = null;
            var heroType = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Hero");
            if (heroType == null) return null;
            if (!string.IsNullOrEmpty(heroId))
            {
                // 1) Hero.Find(stringId) - campaign object manager (heroes made at runtime live here)
                try
                {
                    if (heroFind == null) heroFind = heroType.GetMethods(BindingFlags.Static | BindingFlags.Public).FirstOrDefault(m => m.Name == "Find" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));
                    if (heroFind != null) h = heroFind.Invoke(null, new object[] { heroId });
                }
                catch { }
                // 2) Coop object manager
                if (h == null) h = CoopObject(heroType, heroId);
                // 3) scan all heroes
                if (h == null) h = Scan(Get(heroType, "AllAliveHeroes") as IEnumerable, heroId) ?? Scan(Get(heroType, "DeadOrDisabledHeroes") as IEnumerable, heroId);
                // 4) MBObjectManager
                if (h == null)
                    try
                    {
                        var mgrType = AccessTools.TypeByName("TaleWorlds.ObjectSystem.MBObjectManager");
                        var mgr = Get(mgrType, "Instance");
                        var gm = mgrType.GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(m => m.Name == "GetObject" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));
                        h = gm.MakeGenericMethod(heroType).Invoke(mgr, new object[] { heroId });
                    }
                    catch { }
            }
            // 5) through the player's party
            if (h == null && player != null)
            {
                var pid = Convert.ToString(Get(player, "MobilePartyId"));
                if (!string.IsNullOrEmpty(pid))
                {
                    var mpType = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Party.MobileParty");
                    var party = CoopObject(mpType, pid) ?? Scan(Get(mpType, "All") as IEnumerable, pid);
                    if (party != null) h = Get(party, "LeaderHero");
                }
            }
            if (h == null && !heroLogged) { heroLogged = true; Log.W("AdminHost: hero not found for id=" + heroId + " party=" + Convert.ToString(Get(player, "MobilePartyId"))); }
            return h;
        }

        static object Scan(IEnumerable all, string id)
        {
            if (all == null) return null;
            try { foreach (var o in all) if (o != null && Convert.ToString(Get(o, "StringId")) == id) return o; } catch { }
            return null;
        }

        static object coopObjMgr; static MethodInfo coopTryGet;
        static object CoopObject(Type t, string id)
        {
            if (t == null || string.IsNullOrEmpty(id)) return null;
            try
            {
                if (coopObjMgr == null)
                {
                    var it = AccessTools.TypeByName("GameInterface.Services.ObjectManager.IObjectManager");
                    if (it == null) return null;
                    coopObjMgr = Resolve(it.FullName);
                    if (coopObjMgr == null) return null;
                    coopTryGet = it.GetMethods().FirstOrDefault(m => m.Name == "TryGetObject" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(string));
                }
                if (coopTryGet == null) return null;
                var args = new object[] { id, null };
                var ok = coopTryGet.MakeGenericMethod(t).Invoke(coopObjMgr, args);
                return ok is bool && (bool)ok ? args[1] : null;
            }
            catch { return null; }
        }

        static MethodInfo getSkill; static IEnumerable skillsAll;
        static bool skillsLogged;
        static IEnumerable AllSkills()
        {
            foreach (var n in new[] { "TaleWorlds.CampaignSystem.Extensions.Skills", "TaleWorlds.Core.Skills" })
            {
                var t = AccessTools.TypeByName(n);
                var a = t == null ? null : Get(t, "All") as IEnumerable;
                if (a != null && a.Cast<object>().Any()) return a;
            }
            try
            {   // MBObjectManager.Instance.GetObjectTypeList<SkillObject>()
                var so = AccessTools.TypeByName("TaleWorlds.Core.SkillObject");
                var mgrType = AccessTools.TypeByName("TaleWorlds.ObjectSystem.MBObjectManager");
                var mgr = Get(mgrType, "Instance");
                var m = mgrType.GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(x => x.Name == "GetObjectTypeList" && x.IsGenericMethodDefinition && x.GetParameters().Length == 0);
                var a = m == null ? null : m.MakeGenericMethod(so).Invoke(mgr, null) as IEnumerable;
                if (a != null && a.Cast<object>().Any()) return a;
            }
            catch { }
            if (!skillsLogged) { skillsLogged = true; Log.W("AdminHost: skills list not found"); }
            return null;
        }

        static Dictionary<string, object> Skills(object hero, out double total)
        {
            total = 0; var d = new Dictionary<string, object>();
            try
            {
                if (skillsAll == null) skillsAll = AllSkills();
                if (getSkill == null) getSkill = hero.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(m => m.Name == "GetSkillValue" && m.GetParameters().Length == 1);
                if (skillsAll == null || getSkill == null) return d;
                foreach (var s in skillsAll)
                {
                    var v = Convert.ToDouble(getSkill.Invoke(hero, new[] { s }), CultureInfo.InvariantCulture);
                    d[Convert.ToString(Get(s, "StringId"))] = v; total += v;
                }
            }
            catch { }
            return d;
        }

        static void Snapshot()
        {
            var list = new List<object>();
            var seen = new HashSet<string>();
            var now = DateTime.Now;
            var byIp = new Dictionary<string, List<string>>();
            foreach (var p in Players())
            {
                var cid = Convert.ToString(Get(p, "ControllerId"));
                if (string.IsNullOrEmpty(cid)) continue;
                var peer = Peer(cid);
                if (peer == null) continue;   // registered but not connected
                seen.Add(cid);
                string ip; int port, ping; PeerInfo(peer, out ip, out port, out ping);
                var heroId = Convert.ToString(Get(p, "HeroId"));
                var hero = FindHero(heroId, p);
                var e = new Dictionary<string, object>();
                e["controllerId"] = cid; e["steam64"] = IsSteam64(Slots.ShortId(cid)); e["slot"] = Slots.SlotOf(cid); e["platformName"] = Str(Get(p, "PlatformName"));
                e["heroId"] = heroId; e["ip"] = ip; e["port"] = port; e["ping"] = ping;
                e["clanId"] = Str(Get(p, "ClanId")); e["partyId"] = Str(Get(p, "MobilePartyId"));
                double gold = 0, renown = 0, troops = 0, skillTotal = 0, setCount = 0;
                if (hero != null)
                {
                    e["heroName"] = Str(Get(hero, "Name"));
                    gold = Num(Get(hero, "Gold")); e["gold"] = gold;
                    e["level"] = Num(Get(hero, "Level"));
                    var cul = Get(hero, "Culture"); if (cul != null) { e["culture"] = Str(Get(cul, "StringId")); e["cultureName"] = Str(Get(cul, "Name")); }
                    e["hp"] = Num(Get(hero, "HitPoints"));
                    e["isPrisoner"] = Get(hero, "IsPrisoner") is bool && (bool)Get(hero, "IsPrisoner");
                    var clan = Get(hero, "Clan");
                    if (clan != null)
                    {
                        e["clan"] = Str(Get(clan, "Name")); renown = Num(Get(clan, "Renown")); e["renown"] = renown;
                        e["tier"] = Num(Get(clan, "Tier")); e["influence"] = Num(Get(clan, "Influence"));
                        var k = Get(clan, "Kingdom"); e["kingdom"] = k == null ? "" : Str(Get(k, "Name")); e["kingdomId"] = k == null ? "" : Str(Get(k, "StringId"));
                        if (Str(e["clanId"]).Length == 0) e["clanId"] = Str(Get(clan, "StringId"));
                        var names = new List<object>(); var sids = new List<object>();
                        var sets = Get(clan, "Settlements") as IEnumerable;
                        if (sets != null) foreach (var s in sets) { names.Add(Str(Get(s, "Name"))); sids.Add(Str(Get(s, "StringId"))); }
                        setCount = names.Count; e["settlements"] = names; e["settlementIds"] = sids;
                    }
                    var party = Get(hero, "PartyBelongedTo");
                    if (party != null)
                    {
                        if (Str(e["partyId"]).Length == 0) e["partyId"] = Str(Get(party, "StringId"));
                        troops = Num(Get(Get(party, "MemberRoster"), "TotalManCount")); e["troops"] = troops;
                        e["prisoners"] = Num(Get(Get(party, "PrisonRoster"), "TotalManCount"));
                    }
                    e["skills"] = Skills(hero, out skillTotal); e["skillTotal"] = skillTotal;
                }
                Online o;
                if (!online.TryGetValue(cid, out o))
                {
                    o = new Online { Ip = ip, Since = now }; online[cid] = o;
                    Audit("system", "النظام", "join", cid, Str(e.ContainsKey("heroName") ? e["heroName"] : e["platformName"]), "", true, "دخل السيرفر من " + ip);
                    TestGate(cid, ip, Str(e.ContainsKey("heroName") ? e["heroName"] : e["platformName"]));
                }
                o.Ip = ip;
                e["since"] = Iso(o.Since);
                var cur = new Snap { At = DateTime.UtcNow, Gold = gold, Renown = renown, Troops = troops, Skills = skillTotal, Settlements = setCount };
                if (hero != null)
                {
                    try { var pp = Get(hero, "PartyBelongedTo"); double px, py; if (pp != null && PartyPos(pp, out px, out py)) { cur.X = px; cur.Y = py; cur.Pos = true; } } catch { }
                    cur.Prisoner = e.ContainsKey("isPrisoner") && e["isPrisoner"] is bool && (bool)e["isPrisoner"];
                    CheckCheat(cid, e, o.Last, cur); o.Last = cur;
                }
                Remember(cid, e);
                if (ip.Length > 0) { List<string> l; if (!byIp.TryGetValue(ip, out l)) byIp[ip] = l = new List<string>(); l.Add(cid); }
                list.Add(e);
            }
            lock (gwLock) onlinePub = new HashSet<string>(seen);   // the character choice screen asks who is online
            if ((DateTime.UtcNow - worldCheck).TotalSeconds >= 20) { worldCheck = DateTime.UtcNow; try { RefreshInWorld(); } catch (Exception ex) { Log.W("AdminHost: world check failed: " + ex.Message); } }
            foreach (var gone in online.Keys.Where(k => !seen.Contains(k)).ToList())
            {
                Audit("system", "النظام", "leave", gone, KnownName(gone), "", true, "خرج من السيرفر");
                authed.Remove(gone);
                online.Remove(gone); MarkSeen(gone);
            }
            if (cfg.CheatsEnabled && cfg.SameIpAlert)
                foreach (var kv in byIp.Where(x => x.Value.Count > 1))
                    Alert("same-ip", string.Join(",", kv.Value), "أكتر من حساب من نفس الـIP", kv.Value.Count + " حسابات أونلاين من " + kv.Key + ": " + string.Join(" ، ", kv.Value.Select(KnownName)));
            var d = new Dictionary<string, object>();
            lastList = list; gwPlayers = list.Count;
            FlushPendingUi();
            d["updated"] = Iso(now); d["serverRunning"] = true; d["players"] = list;
            WriteJson(Path.Combine(StateDir, "players.json"), d);
        }

        static void CheckCheat(string cid, Dictionary<string, object> e, Snap a, Snap b)
        {
            if (!cfg.CheatsEnabled || a == null) return;
            DateTime until;
            if (ignoreUntil.TryGetValue(cid, out until) && DateTime.UtcNow < until) return;
            var mins = Math.Max(1.0 / 60, (b.At - a.At).TotalMinutes);
            var name = Str(e.ContainsKey("heroName") ? e["heroName"] : cid);
            Action<string, string, double, double, string> chk = (kind, label, before, after, unit) =>
            {
                double limit = kind == "gold" ? cfg.GoldPerMin : kind == "renown" ? cfg.RenownPerMin : kind == "troops" ? cfg.TroopsPerMin : kind == "skills" ? cfg.SkillsPerMin : cfg.SettlementsPerMin;
                var diff = after - before;
                // 12/12: the daily income of a rich player arrives in one snapshot (5-11k in 3 s = "120k a minute"): 1,304
                // false alerts. Gold needs a real jump too: at least goldMinJump AND 2% of what he had.
                if (kind == "gold" && (diff < cfg.GoldMinJump || diff < before * 0.02)) return;
                if (limit > 0 && diff > 0 && diff / mins > limit)
                    Alert(kind, cid, label + " زاد بسرعة غريبة", name + ": " + label + " زاد " + diff.ToString("N0", CultureInfo.InvariantCulture) + " " + unit + " في " + Math.Max(1, (int)Math.Round(mins * 60)) + " ثانية (من " + before.ToString("N0", CultureInfo.InvariantCulture) + " لـ " + after.ToString("N0", CultureInfo.InvariantCulture) + ")", kind == "gold" ? "gold " + cid + " " + Inv(before) : kind == "renown" ? "renown " + cid + " -" + Inv(diff) : "");
            };
            chk("gold", "الفلوس", a.Gold, b.Gold, "دينار");
            chk("renown", "الشهرة", a.Renown, b.Renown, "");
            chk("troops", "عدد الجنود", a.Troops, b.Troops, "جندي");
            chk("skills", "مجموع المهارات", a.Skills, b.Skills, "نقطة");
            chk("settlements", "عدد الممتلكات", a.Settlements, b.Settlements, "");
            if (a.Pos && b.Pos && !a.Prisoner && !b.Prisoner && cfg.MapJump > 0)
            {
                var dist = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
                if (dist > cfg.MapJump * Math.Max(1.0, (b.At - a.At).TotalSeconds / 3.0))
                    Alert("speed", cid, "جيش اتنقل بسرعة غريبة", name + ": جيشه اتحرك " + dist.ToString("N0", CultureInfo.InvariantCulture) + " وحدة على الخريطة في " + Math.Max(1, (int)Math.Round((b.At - a.At).TotalSeconds)) + " ثانية — ممكن نقل بالغش أو سرعة غريبة.");
            }
        }

        static void Alert(string kind, string cid, string title, string text, string fix = "")
        {
            var key = kind + "|" + cid; DateTime last;
            if (alertSeen.TryGetValue(key, out last) && (DateTime.UtcNow - last).TotalMinutes < 10) return;
            alertSeen[key] = DateTime.UtcNow;
            var d = new Dictionary<string, object>();
            d["time"] = Iso(DateTime.Now); d["kind"] = kind; d["target"] = cid; d["targetName"] = cid.Contains(",") ? "" : KnownName(cid); d["title"] = title; d["text"] = text; if (fix.Length > 0) d["fix"] = fix;
            AppendLine(Path.Combine(Root, "alerts.jsonl"), d);
        }

        // ------------------------------------------------------------------ players seen before
        static void LoadKnown()
        {
            known = ReadJson(Path.Combine(Root, "known-players.json"));
            PublishKnown();
        }
        static void SaveKnown() { WriteJson(Path.Combine(Root, "known-players.json"), known); knownDirty = false; PublishKnown(); }
        // the gateway runs on its own thread: it reads this copy, never the live dictionary
        static Dictionary<string, Dictionary<string, object>> knownPub = new Dictionary<string, Dictionary<string, object>>();
        static HashSet<string> onlinePub = new HashSet<string>();
        static void PublishKnown()
        {
            var c = new Dictionary<string, Dictionary<string, object>>();
            if (known != null) foreach (var kv in known) { var v = kv.Value as Dictionary<string, object>; if (v != null) c[kv.Key] = new Dictionary<string, object>(v); }
            lock (gwLock) knownPub = c;
        }
        internal static IEnumerable<string> ConnectedIds()
        {
            var l = new List<string>();
            foreach (var p in Players()) { var c = Convert.ToString(Get(p, "ControllerId")); if (!string.IsNullOrEmpty(c) && Peer(c) != null) l.Add(c); }
            return l;
        }
        static void Remember(string cid, Dictionary<string, object> e)
        {
            object o; Dictionary<string, object> k;
            if (known.TryGetValue(cid, out o) && o is Dictionary<string, object>) k = (Dictionary<string, object>)o;
            else { k = new Dictionary<string, object>(); k["firstSeen"] = Iso(DateTime.Now); known[cid] = k; knownDirty = true; }
            foreach (var f in new[] { "platformName", "heroId", "heroName", "clan", "kingdom", "ip", "culture", "cultureName" })
            {
                object v; if (!e.TryGetValue(f, out v) || v == null || Convert.ToString(v).Length == 0) continue;
                object old; if (!k.TryGetValue(f, out old) || !Equals(Convert.ToString(old), Convert.ToString(v))) { k[f] = v; knownDirty = true; }
            }
            object ipo; var ip = e.TryGetValue("ip", out ipo) ? Convert.ToString(ipo) : "";
            if (ip.Length > 0)
            {
                var ips = (k.ContainsKey("ips") ? k["ips"] as IEnumerable : null);
                var l = ips == null ? new List<object>() : ips.Cast<object>().ToList();
                if (!l.Any(x => Convert.ToString(x) == ip)) { l.Add(ip); k["ips"] = l; knownDirty = true; }
            }
            k["lastSeen"] = Iso(DateTime.Now);
            foreach (var f in new[] { "gold", "renown", "troops", "skillTotal", "level", "tier" }) { object v; if (e.TryGetValue(f, out v)) k[f] = v; }
            object hn; if (e.TryGetValue("heroName", out hn) && Str(hn).Length > 0) { var wid = WorldId(); if (wid.Length > 0) { object ow; if (!k.TryGetValue("world", out ow) || Str(ow) != wid) { k["world"] = wid; knownDirty = true; lock (gwLock) inWorldPub.Add(cid); } } }
        }
        // which known characters live in the world the server runs now. A new campaign (22/11: aurelion_157) leaves the old records behind:
        // the character choice then offers a new lineage instead of a hero Coop no longer has.
        static DateTime worldCheck = DateTime.MinValue;
        static HashSet<string> inWorldPub = new HashSet<string>(); static bool inWorldKnown;
        static string WorldId()
        {
            try { var ct = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Campaign"); var c = ct == null ? null : Get(ct, "Current"); return c == null ? "" : Str(Get(c, "UniqueGameId")); }
            catch { return ""; }
        }
        static void RefreshInWorld()
        {
            if (known == null) return;
            var wid = WorldId();
            if (wid.Length == 0) return;   // no campaign loaded: say nothing rather than something wrong
            var set = new HashSet<string>();
            foreach (var kv in known)
            {
                var k = kv.Value as Dictionary<string, object>; if (k == null) continue;
                object w; var tag = k.TryGetValue("world", out w) ? Str(w) : "";
                bool here = false;
                if (tag.Length > 0) here = tag == wid;
                else
                {
                    var hid = Str(k.ContainsKey("heroId") ? k["heroId"] : null);
                    var h = hid.Length > 0 ? FindHero(hid, null) : null;
                    if (h != null) { var alive = Get(h, "IsAlive"); here = !(alive is bool) || (bool)alive; }
                    // Coop gives player heroes ids that come back in every new world, so the id alone is not proof: the name must match too (22/11: Rotwar stayed)
                    if (here) { var was = Str(k.ContainsKey("heroName") ? k["heroName"] : null); var now = Str(Get(h, "Name")); if (was.Length > 0 && now != was) here = false; }
                    if (here) { k["world"] = wid; knownDirty = true; }   // tagged once, so the next check is a plain comparison
                }
                if (here) set.Add(kv.Key);
            }
            lock (gwLock) { inWorldPub = set; inWorldKnown = true; }
        }
        static int InWorld(string cid) { lock (gwLock) return !inWorldKnown ? -1 : inWorldPub.Contains(cid) ? 1 : 0; }
        static void MarkSeen(string cid) { object o; if (known.TryGetValue(cid, out o) && o is Dictionary<string, object>) ((Dictionary<string, object>)o)["lastSeen"] = Iso(DateTime.Now); knownDirty = true; }
        // for Battle.cs (called from gateway threads too: never throws)
        // CrashRescue.cs (10/12): connected players and their party ids (from the last snapshot, every 3 s), a chat line to one player
        internal static Dictionary<string, string> OnlineParties()
        {
            var r = new Dictionary<string, string>();
            try { foreach (var x in lastList.OfType<Dictionary<string, object>>()) { var c = Mj.S(x, "controllerId", ""); if (c.Length > 0) r[c] = Mj.S(x, "partyId", ""); } } catch { }
            return r;
        }
        internal static void SayTo(string cid, string text) { try { var p = Peer(cid); if (p != null) Say(p, cid, text); } catch { } }
        // 12/12: for Maintenance.cs (restart countdown, AFK, auto-free)
        internal static string RunCoop(string cmd, List<string> args, out bool ok) { ok = false; try { return Run(cmd, args, out ok); } catch (Exception e) { return "✗ " + (e.InnerException ?? e).Message; } }
        internal static string KickPlayer(string cid, string reason, out bool ok) { ok = false; try { return Kick(cid, reason, out ok); } catch (Exception e) { return "✗ " + (e.InnerException ?? e).Message; } }
        internal static void AuditSystem(string action, string target, string targetName, string reason, bool ok, string output) { try { Audit("system", "النظام", action, target, targetName, reason, ok, output); } catch { } }
        internal static bool IsAdmin(string cid) { try { return cid != null && admins.ContainsKey(cid); } catch { return false; } }
        internal static void OnMainThread(Action a) { OnMain(a); }
        internal static void BannerTo(string cid, string text)
        {
            try
            {
                var pr = Peer(cid); if (pr == null) return;
                var d = new Dictionary<string, object>(); d["text"] = text; d["by"] = "السيرفر";
                UiSend(pr, cid, "banner", d); Say(pr, cid, "[السيرفر]  " + text);
            }
            catch { }
        }
        static bool InCampaign()
        {
            try { var c = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Campaign"); return c != null && Get(c, "Current") != null; } catch { return false; }
        }
        internal static string OnlineIp(string cid) { try { Online o; return cid != null && online.TryGetValue(cid, out o) && o != null ? (o.Ip ?? "") : ""; } catch { return ""; } }
        internal static string NameOf(string cid) { try { var n = KnownName(cid); return string.IsNullOrEmpty(n) ? (cid ?? "") : n; } catch { return cid ?? ""; } }

        static string KnownName(string cid)
        {
            object o; if (known != null && known.TryGetValue(cid, out o) && o is Dictionary<string, object>)
            {
                var k = (Dictionary<string, object>)o; object n;
                if (k.TryGetValue("heroName", out n) && Convert.ToString(n).Length > 0) return Convert.ToString(n);
                if (k.TryGetValue("platformName", out n) && Convert.ToString(n).Length > 0) return Convert.ToString(n);
            }
            return cid;
        }

        // ------------------------------------------------------------------ commands from the Studio
        static DateTime commandMoveLog = DateTime.MinValue;
        static void ProcessCommands()
        {
            if (!Directory.Exists(CmdDir)) return;
            foreach (var f in Directory.GetFiles(CmdDir, "*.json").OrderBy(x => x, StringComparer.Ordinal).Take(20))
            {
                Dictionary<string, object> c = null;
                try { c = Mj.Parse(File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object>; }
                catch (IOException) { continue; }   // still being written
                catch (Exception e) { Log.W("bad command file " + f + ": " + e.Message); }
                try { File.Move(f, Path.Combine(CmdDir, "done", Path.GetFileName(f))); }
                catch (Exception e)
                {
                    // Keep the command in place rather than delete or execute it without a record.
                    if (DateTime.UtcNow >= commandMoveLog) { commandMoveLog = DateTime.UtcNow.AddMinutes(1); Log.W("Command archive failed; command kept: " + e.Message); }
                    continue;
                }
                if (c == null) continue;
                Execute(c);
            }
        }

        static void Execute(Dictionary<string, object> c)
        {
            var id = Mj.S(c, "id", ""); var by = Mj.S(c, "by", "owner"); var byName = Mj.S(c, "byName", "المالك");
            var action = Mj.S(c, "action", ""); var target = Mj.S(c, "target", ""); var reason = Mj.S(c, "reason", "");
            var tname = target.Length > 0 ? KnownName(target) : "";
            bool ok = false; string output;
            try
            {
                switch (action)
                {
                    case "kick":
                        output = Kick(target, reason.Length > 0 ? reason : "اتطردت من السيرفر بواسطة الإدارة", out ok); break;
                    case "ban":
                        SyncBans(true);
                        output = banList == null ? "قايمة الحظر بتاعة Coop مش متاحة" : CheckBanned(target);
                        ok = banList != null && output.StartsWith("✓");
                        if (online.ContainsKey(target)) { bool k; Kick(target, "اتحظرت من السيرفر" + (reason.Length > 0 ? ": " + reason : ""), out k); output += " — واتطرد"; }
                        break;
                    case "unban":
                        SyncBans(true); ok = true; output = "✓ اتفك الحظر"; break;
                    case "run":
                        var cmd = Mj.S(c, "command", "");
                        var args = new List<string>();
                        object ao; if (c.TryGetValue("args", out ao) && ao is IEnumerable && !(ao is string)) foreach (var a in (IEnumerable)ao) args.Add(Convert.ToString(a, CultureInfo.InvariantCulture));
                        output = Run(cmd, args, out ok);
                        if (target.Length > 0) ignoreUntil[target] = DateTime.UtcNow.AddSeconds(60);
                        action = "run:" + cmd;
                        break;
                    case "gold-add":
                        {   // args: heroId, delta  -> set_gold_state heroId (current + delta)
                            var ga = new List<string>();
                            object go; if (c.TryGetValue("args", out go) && go is IEnumerable && !(go is string)) foreach (var a in (IEnumerable)go) ga.Add(Convert.ToString(a, CultureInfo.InvariantCulture));
                            if (ga.Count < 2) { output = "ناقص بيانات"; break; }
                            var hero = FindHero(ga[0], null);
                            if (hero == null) { output = "البطل مش موجود: " + ga[0]; break; }
                            double delta; double.TryParse(ga[1], NumberStyles.Float, CultureInfo.InvariantCulture, out delta);
                            var cur = Num(Get(hero, "Gold"));
                            var nv = Math.Max(0, Math.Round(cur + delta));
                            output = Run("coop.debug.hero.set_gold_state", new List<string> { ga[0], nv.ToString("0", CultureInfo.InvariantCulture) }, out ok);
                            output = (ok ? cur.ToString("N0", CultureInfo.InvariantCulture) + " ← " + nv.ToString("N0", CultureInfo.InvariantCulture) + "  " : "") + output;
                            if (target.Length > 0) ignoreUntil[target] = DateTime.UtcNow.AddSeconds(60);
                            break;
                        }
                    case "hero-kill":
                        {   // v-life: remove an AI lord (Studio heroes page); target or args[0] = hero id; real players are refused
                            var hid = target;
                            object hk; if (hid.Length == 0 && c.TryGetValue("args", out hk) && hk is IList && ((IList)hk).Count > 0) hid = Convert.ToString(((IList)hk)[0], CultureInfo.InvariantCulture);
                            if (string.IsNullOrEmpty(hid)) { output = "مفيش بطل متحدد"; break; }
                            output = Life.KillById(hid, out ok);
                            break;
                        }
                    case "realm":
                        output = Realm.Run(c, out ok); action = "realm:" + Mj.S(c, "op", ""); break;
                    case "refresh-catalog":
                        WriteCatalog(); ok = true; output = "✓"; break;
                    case "delete-character":
                        {
                            if (target.Length == 0) { output = "مفيش لاعب متحدد"; break; }
                            if (Peer(target) != null)
                            {   // online: out first, then the deletion a few seconds later (Coop finishes the disconnect in between)
                                bool k; Kick(target, "شخصيتك اتمسحت بواسطة الإدارة" + (reason.Length > 0 ? ": " + reason : ""), out k);
                                if (!k) { output = "اللاعب أونلاين ومقدرتش أطرده، فالشخصية ما اتمسحتش"; break; }
                                var cid0 = target; var by0 = by; var byName0 = byName; var reason0 = reason; var id0 = id; var c0 = c; var tname0 = tname;
                                Later(6, () =>
                                {
                                    bool ok2; string o2;
                                    try { o2 = DeleteCharacter(cid0, out ok2); } catch (Exception e2) { ok2 = false; o2 = "خطأ: " + (e2.InnerException ?? e2).Message; Log.W("delete-character: " + e2); }
                                    Audit(by0, byName0, "delete-character", cid0, tname0, reason0, ok2, "اتطرد الأول، وبعدين: " + o2, id0, c0);
                                });
                                return;   // the audit line is written when the deletion really happens
                            }
                            output = DeleteCharacter(target, out ok);
                            break;
                        }
                    default:
                        output = "أمر مش معروف: " + action; break;
                }
            }
            catch (Exception e) { output = "خطأ: " + (e.InnerException ?? e).Message; ok = false; }
            Audit(by, byName, action, target, tname, reason, ok, output, id, c);
        }

        // Deletes one character for good (one slot of a player: "<steam64>" or "<steam64>~2"):
        // the hero dies in the world through Coop's own synced command, Coop's registration for that controller is dropped
        // (the same thing Coop does by itself for a registration whose hero is gone), so the next join with that slot
        // opens character creation. The player's record moves to deleted-characters.jsonl and a save follows.
        static string DeleteCharacter(string cid, out bool ok)
        {
            ok = false;
            if (Peer(cid) != null) return "اللاعب لسه أونلاين";
            object player = null;
            foreach (var p in Players()) if (Convert.ToString(Get(p, "ControllerId")) == cid) { player = p; break; }
            var heroName = KnownName(cid);
            var done = new List<string>();
            if (player != null)
            {
                var heroId = Str(Get(player, "HeroId"));
                var hero = heroId.Length > 0 ? FindHero(heroId, player) : null;
                if (hero != null)
                {
                    var hn = Str(Get(hero, "Name")); if (hn.Length > 0) heroName = hn;
                    var alive = Get(hero, "IsAlive");
                    if (!(alive is bool) || (bool)alive)
                    {
                        HeroGuard.AllowOnce(heroId);   // no hero dies on this server, except the one the Studio deletes now
                        try { var sid = Str(Get(hero, "StringId")); if (sid.Length > 0) HeroGuard.AllowOnce(sid); } catch { }
                        bool k; var r = Run("coop.debug.hero.kill_player", new List<string> { heroId, "old_age" }, out k);
                        if (!k) return "مقدرتش أنهي البطل في العالم، فالشخصية ما اتمسحتش: " + r;
                        done.Add("البطل " + heroName + " مات في العالم");
                    }
                    else done.Add("البطل كان ميت أصلاً");
                }
                else done.Add("البطل مش موجود في العالم");
                var rm = playerManager.GetType().GetMethods(All).FirstOrDefault(x => x.Name == "RemovePlayer" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType.IsInstanceOfType(player));
                if (rm == null) return "مش لاقي RemovePlayer في Coop" + (done.Count > 0 ? " (" + string.Join("، ", done) + ")" : "");
                var res = rm.Invoke(playerManager, new[] { player });
                if (res is bool && !(bool)res) return "Coop رفض يشيل تسجيل اللاعب" + (done.Count > 0 ? " (" + string.Join("، ", done) + ")" : "");
                done.Add("تسجيله في Coop اتشال");
            }
            else done.Add("مكانش له بطل مسجّل في العالم");
            object rec;
            if (known != null && known.TryGetValue(cid, out rec))
            {
                var arch = new Dictionary<string, object>(); arch["time"] = Iso(DateTime.Now); arch["controllerId"] = cid; arch["record"] = rec;
                AppendLine(Path.Combine(Root, "deleted-characters.jsonl"), arch);
                known.Remove(cid); SaveKnown();
            }
            ignoreUntil[cid] = DateTime.UtcNow.AddSeconds(120);
            Later(3, () => { bool sv; var so = Run("coop.debug.save.force_autosave", new List<string>(), out sv); Log.W("delete-character " + cid + ": save " + (sv ? "ok" : "failed " + so)); });
            Log.W("delete-character " + cid + " (" + heroName + "): " + string.Join(" / ", done));
            ok = true;
            return "✓ الشخصية اتمسحت (" + string.Join("، ", done) + "). المرة الجاية اللاعب هيبدأ شخصية جديدة في الخانة دي.";
        }

        static string Kick(string cid, string reason, out bool ok)
        {
            ok = false;
            var peer = Peer(cid);
            if (peer == null) return "اللاعب مش أونلاين";
            try
            {
                if (terminator == null) throw new InvalidOperationException("Coop's peer terminator is not available");
                var m = terminator.GetType().GetMethods(All).FirstOrDefault(x => x.Name == "Disconnect" && x.GetParameters().Length == 2);
                if (m == null) throw new MissingMethodException("Disconnect");
                m.Invoke(terminator, new[] { peer, reason });
            }
            catch (Exception e)
            {   // fall back to the network peer itself
                Log.W("kick via terminator failed: " + (e.InnerException ?? e).Message);
                var d = peer.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(x => x.Name == "Disconnect" && x.GetParameters().Length == 0);
                if (d == null) return "مقدرتش أطرده: " + (e.InnerException ?? e).Message;
                d.Invoke(peer, null);
            }
            ok = true; return "✓ اتطرد";
        }

        static string Run(string cmd, List<string> args, out bool ok)
        {
            ok = false;
            if (dispatcher == null) return "أوامر Coop مش متاحة";
            var ready = dispatcher.GetType().GetMethod("EnsureReady", All);
            if (ready != null) ready.Invoke(dispatcher, null);
            var ex = dispatcher.GetType().GetMethods(All).FirstOrDefault(x => x.Name == "Execute" && x.GetParameters().Length == 2);
            var r = ex.Invoke(dispatcher, new object[] { cmd, args });
            var found = Get(r, "Found"); var succ = Get(r, "Succeeded"); var outp = Str(Get(r, "Output")); var err = Str(Get(r, "ErrorCode"));
            if (found is bool && !(bool)found) return "الأمر مش موجود: " + cmd;
            ok = succ is bool ? (bool)succ : err.Length == 0;
            return (ok ? "✓ " : "✗ ") + outp + (err.Length > 0 ? " [" + err + "]" : "");
        }

        // towns / castles / villages and kingdoms, for the Studio's pickers (owner actions)
        static void WriteWorld()
        {
            try
            {
                var sets = new List<object>();
                var st = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Settlements.Settlement");
                var all = Get(st, "All") as IEnumerable;
                if (all != null)
                    foreach (var s in all)
                    {
                        bool town = Get(s, "IsTown") is bool && (bool)Get(s, "IsTown");
                        bool castle = Get(s, "IsCastle") is bool && (bool)Get(s, "IsCastle");
                        bool village = Get(s, "IsVillage") is bool && (bool)Get(s, "IsVillage");
                        if (!town && !castle && !village) continue;
                        var d = new Dictionary<string, object>();
                        d["id"] = Str(Get(s, "StringId")); d["name"] = Str(Get(s, "Name"));
                        d["type"] = town ? "town" : castle ? "castle" : "village";
                        var oc = Get(s, "OwnerClan"); d["owner"] = oc == null ? "" : Str(Get(oc, "Name"));
                        var ok = oc == null ? null : Get(oc, "Kingdom");
                        d["kingdom"] = ok == null ? "" : Str(Get(ok, "Name")); d["kingdomId"] = ok == null ? "" : Str(Get(ok, "StringId"));
                        if (village) { var vc = Get(s, "Village"); var bt = vc == null ? null : Get(vc, "Bound"); d["bound"] = bt == null ? "" : Str(Get(bt, "Name")); }
                        sets.Add(d);
                    }
                var kings = new List<object>();
                var kt = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Kingdom");
                var ka = Get(kt, "All") as IEnumerable;
                if (ka != null)
                    foreach (var k in ka)
                    {
                        if (Get(k, "IsEliminated") is bool && (bool)Get(k, "IsEliminated")) continue;
                        var d = new Dictionary<string, object>();
                        d["id"] = Str(Get(k, "StringId")); d["name"] = Str(Get(k, "Name"));
                        var ld = Get(k, "Leader"); d["leaderId"] = ld == null ? "" : Str(Get(ld, "StringId")); d["leader"] = ld == null ? "" : Str(Get(ld, "Name"));
                        var kid = Mj.S(d, "id", "");
                        d["towns"] = sets.OfType<Dictionary<string, object>>().Count(x => Mj.S(x, "kingdomId", "") == kid && Mj.S(x, "type", "") == "town");
                        d["castles"] = sets.OfType<Dictionary<string, object>>().Count(x => Mj.S(x, "kingdomId", "") == kid && Mj.S(x, "type", "") == "castle");
                        var cl = Get(k, "Clans") as IEnumerable; d["clans"] = cl == null ? 0 : cl.Cast<object>().Count();
                        kings.Add(d);
                    }
                var root = new Dictionary<string, object>();
                root["updated"] = Iso(DateTime.Now); root["settlements"] = sets; root["kingdoms"] = kings;
                WriteJson(Path.Combine(StateDir, "world.json"), root);
            }
            catch (Exception e) { Log.W("AdminHost.WriteWorld: " + (e.InnerException ?? e).Message); }
        }

        static void WriteCatalog()
        {
            try
            {
                var list = new List<object>();
                var descs = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
                var cmds = registry == null ? null : Get(registry, "Commands") as IEnumerable;
                if (cmds != null)
                    foreach (var c in cmds)
                    {
                        var d = new Dictionary<string, object>();
                        var pre = Str(Get(c, "Prefix")); var nm = Str(Get(c, "Name"));
                        d["name"] = pre.Length > 0 ? pre + "." + nm : nm; d["description"] = Str(Get(c, "Description")); d["side"] = Str(Get(c, "Side"));
                        var al = new List<object>();
                        var ea = Get(c, "ExpectedArgs") as IEnumerable;
                        if (ea != null) foreach (var a in ea)
                            {
                                var ad = new Dictionary<string, object>();
                                foreach (var pi in a.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)) { try { var v = pi.GetValue(a, null); if (v == null || v is string || v.GetType().IsPrimitive || v is Enum) ad[pi.Name] = v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture); } catch { } }
                                ad["text"] = Convert.ToString(a);
                                al.Add(ad);
                            }
                        d["args"] = al;
                        descs[Convert.ToString(d["name"])] = d;
                    }
                var names = new List<string>();
                if (dispatcher != null)
                {
                    var gn = dispatcher.GetType().GetMethod("GetCommandNames", All);
                    var ready = dispatcher.GetType().GetMethod("EnsureReady", All);
                    if (ready != null) ready.Invoke(dispatcher, null);
                    var n = gn == null ? null : gn.Invoke(dispatcher, null) as IEnumerable;
                    if (n != null) foreach (var x in n) names.Add(Convert.ToString(x));
                }
                foreach (var n in names.Count > 0 ? names : descs.Keys.ToList())
                {
                    Dictionary<string, object> d;
                    if (!descs.TryGetValue(n, out d)) { d = new Dictionary<string, object>(); d["name"] = n; d["description"] = ""; d["args"] = new List<object>(); }
                    else d["name"] = n;
                    list.Add(d);
                }
                var root = new Dictionary<string, object>(); root["updated"] = Iso(DateTime.Now); root["commands"] = list;
                WriteJson(Path.Combine(StateDir, "catalog.json"), root);
            }
            catch (Exception e) { Log.W("catalog: " + (e.InnerException ?? e).Message); }
        }

        // ------------------------------------------------------------------ bans (our list -> Coop's Steam ban file)
        static List<string> BannedIds()
        {
            var d = ReadJson(Path.Combine(Root, "bans.json"));
            var r = new List<string>();
            object o; if (d.TryGetValue("bans", out o) && o is IEnumerable)
                foreach (var b in (IEnumerable)o)
                {
                    var bd = b as Dictionary<string, object>; var id = bd == null ? "" : Mj.S(bd, "controllerId", "");
                    DateTime until; var us = bd == null ? "" : Mj.S(bd, "until", "");
                    if (us.Length > 0 && DateTime.TryParseExact(us, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out until) && until <= DateTime.Now) continue;   // temp ban over
                    if (id.Length > 0 && !r.Contains(id)) r.Add(id);
                }
            return r;
        }

        static void SyncBans(bool force)
        {
            var f = Path.Combine(Root, "bans.json");
            var stamp = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue;
            if (!force && stamp == bansStamp) return;
            bansStamp = stamp;
            var ids = BannedIds();
            WriteBanFile(ids, banFormat);
            // make sure Coop really reads our file; if not, try the other shapes once and remember the one that works
            if (ids.Count > 0 && banList != null && !IsBanned(ids[0]))
                foreach (var fmt in new[] { "object", "list", "objects" })
                {
                    WriteBanFile(ids, fmt);
                    if (IsBanned(ids[0])) { banFormat = fmt; try { File.WriteAllText(Path.Combine(StateDir, "ban-format.txt"), fmt); } catch { } WriteServerState(); Log.W("ban file format: " + fmt); break; }
                }
            foreach (var id in ids) if (online.ContainsKey(id)) { bool k; Kick(id, "اتحظرت من السيرفر", out k); }
        }

        static void WriteBanFile(List<string> ids, string fmt)
        {
            if (string.IsNullOrEmpty(banPath)) return;
            object body;
            if (fmt == "list") body = ids.Cast<object>().ToList();
            else if (fmt == "objects") body = ids.Select(x => { var d = new Dictionary<string, object>(); d["steamId"] = x; return (object)d; }).ToList();
            else { var d = new Dictionary<string, object>(); d["steamIds"] = ids.Cast<object>().ToList(); body = d; }
            try { Directory.CreateDirectory(Path.GetDirectoryName(banPath)); WriteJson(banPath, body); }
            catch (Exception e) { Log.W("ban file: " + e.Message); }
        }

        static bool IsBanned(string id)
        {
            try
            {
                System.Threading.Thread.Sleep(30);   // the reload looks at the file time
                var m = banList.GetType().GetMethod("IsBanned", All);
                return m != null && (bool)m.Invoke(banList, new object[] { id });
            }
            catch { return false; }
        }
        static string CheckBanned(string id) { return IsBanned(id) ? "✓ اتحظر (Coop أكّد إنه هيترفض)" : "⚠ اتسجل في القايمة بس Coop لسه ما أكّدش الحظر"; }

        // ------------------------------------------------------------------ settings from the Studio
        static void LoadCfg()
        {
            var f = Path.Combine(Root, "admin-config.json");
            var st = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue;
            if (st == cfgStamp) return; cfgStamp = st;
            var d = ReadJson(f); var c = Mj.D(d, "cheats");
            cfg = new AdminCfg
            {
                CheatsEnabled = Mj.B(c, "enabled", true), SameIpAlert = Mj.B(c, "sameIp", true),
                GoldMinJump = Mj.N(c, "goldMinJump", 50000), GoldPerMin = Mj.N(c, "goldPerMin", 100000), RenownPerMin = Mj.N(c, "renownPerMin", 300), TroopsPerMin = Mj.N(c, "troopsPerMin", 150),
                SkillsPerMin = Mj.N(c, "skillsPerMin", 60), SettlementsPerMin = Mj.N(c, "settlementsPerMin", 2),
                AlwaysTime = Mj.B(Mj.D(d, "time"), "always", true)
            };
            Slots.Max = (int)Mj.N(Mj.D(d, "slots"), "max", 2) >= 2 ? 2 : 1;
        }


        // ==================================================================== in-game admins (chat commands)
        //  admins.json : { "admins": [ { "steam64": "...", "name": "...", "level": "observer|moderator|admin", "perms": ["kick", ...] (optional) } ] }
        //  An admin types  !help  in the Coop chat. The command never reaches the other players;
        //  the answer comes back to him only (system message). Everything goes to audit.jsonl under his name.
        static List<object> lastList = new List<object>();
        static Dictionary<string, Dictionary<string, object>> admins = new Dictionary<string, Dictionary<string, object>>(new Slots.SameIdComparer());   // both character slots = one admin
        static DateTime adminsStamp = DateTime.MinValue;
        static bool chatPatched; static object chatHandler; static MethodInfo sysMsg;

        public static readonly string[] PermKeys = { "view", "kick", "ban", "chat", "announce", "rescue", "move", "gold", "renown", "skills", "troops", "settlements", "kingdom", "commands" };
        static readonly Dictionary<string, string[]> LevelPerms = new Dictionary<string, string[]>
        {
            { "observer", new[] { "view" } },
            { "moderator", new[] { "view", "kick", "ban", "chat", "announce", "rescue", "move" } },
            { "admin", PermKeys }
        };

        static void LoadAdmins()
        {
            var f = Path.Combine(Root, "admins.json");
            var st = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue;
            if (st == adminsStamp) return; adminsStamp = st;
            var d = new Dictionary<string, Dictionary<string, object>>(new Slots.SameIdComparer());
            object lo; var root = ReadJson(f);
            if (root.TryGetValue("admins", out lo) && lo is IEnumerable)
                foreach (var o in (IEnumerable)lo)
                {
                    var a = o as Dictionary<string, object>; if (a == null) continue;
                    var id = Mj.S(a, "steam64", ""); if (id.Length == 0) continue;
                    if (a.ContainsKey("enabled") && !Mj.B(a, "enabled", true)) continue;
                    d[id] = a;
                }
            admins = d;
        }

        static HashSet<string> PermsOf(string cid)
        {
            var r = new HashSet<string>();
            Dictionary<string, object> a;
            if (!admins.TryGetValue(cid ?? "", out a)) return r;
            object po;
            if (a.TryGetValue("perms", out po) && po is IEnumerable && !(po is string))
                foreach (var x in (IEnumerable)po) r.Add(Convert.ToString(x));
            else
            {
                string[] l; if (LevelPerms.TryGetValue(Mj.S(a, "level", "observer"), out l)) foreach (var x in l) r.Add(x);
            }
            return r;
        }
        static string AdminName(string cid)
        {
            Dictionary<string, object> a;
            if (admins.TryGetValue(cid ?? "", out a) && Mj.S(a, "name", "").Length > 0) return Mj.S(a, "name", "");
            return KnownName(cid);
        }

        static void PatchChat()
        {
            if (chatPatched || harmony == null) return;
            chatPatched = true;
            try
            {
                var t = AccessTools.TypeByName("Coop.Core.Server.Services.Chat.Handlers.ServerChatHandler");
                var m = t == null ? null : AccessTools.Method(t, "RouteMessage");
                sysMsg = t == null ? null : AccessTools.Method(t, "SendSystemMessage");
                if (m == null || sysMsg == null) { Log.W("AdminChat: Coop chat not found — in-game admin commands OFF"); return; }
                harmony.Patch(m, new HarmonyMethod(typeof(AdminHost).GetMethod("ChatPrefix", BindingFlags.Static | BindingFlags.Public)));
                // v16 (05/12): the chat handler was only known after somebody typed in the chat, so announcements, admin
                // replies and banners sent before that went nowhere. Now it is also taken when a player joins / leaves.
                int seen = 0;
                foreach (var nm in new[] { "HandlePlayerCampaignSynchronized", "HandlePlayerDisconnected", "HandleParticipantRequest", "BroadcastParticipants" })
                {
                    var hm = AccessTools.Method(t, nm);
                    if (hm == null) continue;
                    try { harmony.Patch(hm, new HarmonyMethod(typeof(AdminHost).GetMethod("ChatSeenPrefix", BindingFlags.Static | BindingFlags.Public))); seen++; } catch { }
                }
                try { var inst = Resolve("Coop.Core.Server.Services.Chat.Handlers.ServerChatHandler"); if (inst != null) chatHandler = inst; } catch { }
                Log.W("AdminChat: in-game admin commands ON (prefix !); chat handler taken from " + seen + " join/leave hook(s)" + (chatHandler != null ? ", already known" : ""));
                SayHook();
            }
            catch (Exception e) { Log.W("AdminChat patch: " + (e.InnerException ?? e).Message); }
        }

        public static void ChatSeenPrefix(object __instance) { if (__instance != null && chatHandler == null) { chatHandler = __instance; Log.W("AdminChat: chat handler ready (announcements can be sent)"); } }

        // v16: the Server Manager's "say" (DedicatedServer.Core publishes Coop's SendInformationMessage) also goes to
        // the announcements every player's game fetches with its 10 s report, so it reaches players inside a battle.
        static void SayHook()
        {
            try
            {
                var mt = AccessTools.TypeByName("GameInterface.Services.GameDebug.Messages.SendInformationMessage");
                var bt = AccessTools.TypeByName("Common.Messaging.MessageBroker");
                var pt = AccessTools.TypeByName("Common.Messaging.MessagePayload`1");
                if (mt == null || bt == null || pt == null) { Log.W("Say: Coop message types not found, the Server Manager's say stays chat-only"); return; }
                var broker = AccessTools.Property(bt, "Instance").GetValue(null, null);
                var payloadT = pt.MakeGenericType(mt);
                var actT = typeof(Action<>).MakeGenericType(payloadT);
                var sub = bt.GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(x => x.Name == "Subscribe" && x.IsGenericMethodDefinition && x.GetParameters().Length == 1);
                if (broker == null || sub == null) { Log.W("Say: MessageBroker.Subscribe not found"); return; }
                var h = typeof(AdminHost).GetMethod("OnSayPayload", BindingFlags.Static | BindingFlags.Public).MakeGenericMethod(payloadT);
                sub.MakeGenericMethod(mt).Invoke(broker, new object[] { Delegate.CreateDelegate(actT, h) });
                Log.W("Say: the Server Manager's say also reaches players inside a battle");
            }
            catch (Exception e) { Log.W("Say hook: " + (e.InnerException ?? e).Message); }
        }
        static DateTime sayQuiet = DateTime.MinValue; static int sayBurst;
        public static void OnSayPayload<P>(P payload)
        {
            try
            {
                var what = Get(payload, "What");
                var text = Str(Get(what, "Text")).Trim();
                if (text.Length == 0) return;
                var now = DateTime.UtcNow;
                if (now > sayQuiet) { sayQuiet = now.AddSeconds(10); sayBurst = 0; }
                if (++sayBurst > 3) return;   // never a flood of game messages
                Battle.Notice(text, "Server", true);
                Log.W("Say: \"" + (text.Length > 120 ? text.Substring(0, 120) + "…" : text) + "\" also sent to players in battles");
            }
            catch { }
        }

        public static bool ChatPrefix(object __instance, object[] __args)
        {
            try
            {
                chatHandler = __instance;
                if (__args == null || __args.Length < 2) return true;
                var text = Str(Get(__args[1], "Text")).Trim();
                var peer = __args[0];
                bool cmd = text.Length >= 2 && (text[0] == '!' || text[0] == '/');
                bool uiReq = text.StartsWith("!ui", StringComparison.OrdinalIgnoreCase) && (text.Length == 3 || text[3] == ' ');
                DateTime mu;
                if (!cmd)
                {
                    var c0 = CidOfPeer(peer);
                    if (c0 != null && IsMuted(c0, out mu))
                    { Say(peer, c0, "[الإدارة]  انت مكتوم في الشات" + (mu.Year > 9000 ? "." : " لحد " + mu.ToString("HH:mm", CultureInfo.InvariantCulture) + ".")); return false; }
                    return true;
                }
                var cid = CidOfPeer(peer);
                if (cid == null) return !uiReq;
                if (!admins.ContainsKey(cid))
                {
                    if (uiReq) { UiSend(peer, cid, "denied", new Dictionary<string, object>()); return false; }   // menu traffic never shows in chat
                    if (IsMuted(cid, out mu)) { Say(peer, cid, "[الإدارة]  انت مكتوم في الشات."); return false; }
                    try { if (Maintenance.PlayerCommand(cid, text)) return false; } catch (Exception e) { Log.W("Player command: " + e.Message); }   // 12/12: !فك
                    return true;      // normal players: "!" messages are just chat
                }
                var body = uiReq ? (text.Length > 3 ? text.Substring(4).Trim() : "") : text.Substring(1).Trim();
                if (!IsAuthed(cid, peer))
                {
                    var tk0 = Tokens(body);
                    if (tk0.Count >= 2 && tk0[0].Equals("pin", StringComparison.OrdinalIgnoreCase)) TryPin(peer, cid, tk0[1], uiReq);
                    else if (uiReq) UiSend(peer, cid, "pin", PinInfo(cid, ""));
                    else Say(peer, cid, "[الإدارة]  اكتب الكود السري الأول:  !pin <الكود>   (أو دوس F10)");
                    return false;
                }
                if (uiReq) UiRequest(peer, cid, body);
                else ChatCommand(peer, cid, body);
                return false;
            }
            catch (Exception e) { Log.W("AdminChat: " + (e.InnerException ?? e).Message); return true; }
        }

        static string CidOfPeer(object peer)
        {
            if (peer == null) return null;
            foreach (var p in Players())
            {
                var cid = Str(Get(p, "ControllerId"));
                if (cid.Length == 0) continue;
                var pp = Peer(cid);
                if (pp != null && (ReferenceEquals(pp, peer) || pp.Equals(peer))) return cid;
            }
            return null;
        }

        static void Say(object peer, string cid, string text)
        {
            if (sysMsg == null || chatHandler == null || peer == null) return;
            foreach (var line in (text ?? "").Split('\n'))
                if (line.Trim().Length > 0)
                    try { sysMsg.Invoke(chatHandler, new object[] { peer, cid, line.TrimEnd() }); } catch (Exception e) { Log.W("AdminChat say: " + (e.InnerException ?? e).Message); }
        }
        public static void Broadcast(string text)
        {
            foreach (var p in Players())
            {
                var cid = Str(Get(p, "ControllerId")); var peer = Peer(cid);
                if (peer != null) Say(peer, cid, text);
            }
        }

        static List<string> Tokens(string s)
        {   // words, "quoted words" kept together
            var r = new List<string>(); var sb = new StringBuilder(); bool q = false;
            foreach (var ch in s)
            {
                if (ch == '"') { q = !q; continue; }
                if (char.IsWhiteSpace(ch) && !q) { if (sb.Length > 0) { r.Add(sb.ToString()); sb.Length = 0; } continue; }
                sb.Append(ch);
            }
            if (sb.Length > 0) r.Add(sb.ToString());
            return r;
        }

        static List<Dictionary<string, object>> OnlineSorted()
        {
            return lastList.OfType<Dictionary<string, object>>().OrderBy(x => Mj.S(x, "heroName", Mj.S(x, "platformName", "")), StringComparer.OrdinalIgnoreCase).ToList();
        }
        static string PName(Dictionary<string, object> p)
        {
            var h = Mj.S(p, "heroName", ""); var s = Mj.S(p, "platformName", "");
            return h.Length > 0 ? h + (s.Length > 0 && s != h ? " (" + s + ")" : "") : s;
        }
        // "#2" / "2" (number from !players) / Steam64 / start of the hero or Steam name
        static Dictionary<string, object> FindPlayer(string q, out string err)
        {
            err = null; var list = OnlineSorted();
            var t = q.TrimStart('#'); int n;
            if (int.TryParse(t, out n) && t.Length < 4) { if (n >= 1 && n <= list.Count) return list[n - 1]; err = "مفيش لاعب رقم " + n + " — اكتب !players"; return null; }
            var exact = list.FirstOrDefault(x => Mj.S(x, "controllerId", "") == q);
            if (exact != null) return exact;
            var m = list.Where(x => Mj.S(x, "heroName", "").StartsWith(q, StringComparison.OrdinalIgnoreCase) || Mj.S(x, "platformName", "").StartsWith(q, StringComparison.OrdinalIgnoreCase)).ToList();
            if (m.Count == 0) m = list.Where(x => Mj.S(x, "heroName", "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || Mj.S(x, "platformName", "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (m.Count == 1) return m[0];
            err = m.Count == 0 ? "مفيش لاعب أونلاين اسمه \"" + q + "\" — اكتب !players" : "فيه أكتر من لاعب: " + string.Join(" ، ", m.Select(PName)) + " — استخدم الرقم من !players";
            return null;
        }
        static Dictionary<string, object> FindIn(string file, string listKey, string q)
        {
            var root = ReadJson(Path.Combine(StateDir, file)); object lo;
            if (!root.TryGetValue(listKey, out lo) || !(lo is IEnumerable)) return null;
            var all = ((IEnumerable)lo).OfType<Dictionary<string, object>>().ToList();
            return all.FirstOrDefault(x => string.Equals(Mj.S(x, "id", ""), q, StringComparison.OrdinalIgnoreCase))
                ?? all.FirstOrDefault(x => string.Equals(Mj.S(x, "name", ""), q, StringComparison.OrdinalIgnoreCase))
                ?? all.FirstOrDefault(x => Mj.S(x, "name", "").StartsWith(q, StringComparison.OrdinalIgnoreCase));
        }

        // ---------------------------------------------------------------- secret code (PIN) per admin
        //  admins.json: "pinHash" = SHA-256 of "<steam64>:<code>" (the Studio writes it). The code is asked once per connection.
        static readonly Dictionary<string, object> authed = new Dictionary<string, object>();
        static readonly Dictionary<string, int> pinFails = new Dictionary<string, int>();
        static readonly Dictionary<string, DateTime> pinLock = new Dictionary<string, DateTime>();
        public static string PinHash(string cid, string pin)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes((cid ?? "") + ":" + (pin ?? "").Trim())).Select(b => b.ToString("x2")));
        }
        static bool HasPin(string cid) { Dictionary<string, object> a; return admins.TryGetValue(cid ?? "", out a) && Mj.S(a, "pinHash", "").Length > 0; }
        static bool IsAuthed(string cid, object peer)
        {
            if (!HasPin(cid)) return true;      // no code set yet (the Studio shows a warning)
            object p; return authed.TryGetValue(cid, out p) && (ReferenceEquals(p, peer) || (p != null && p.Equals(peer)));
        }
        static Dictionary<string, object> PinInfo(string cid, string error)
        {
            var d = new Dictionary<string, object>(); d["name"] = AdminName(cid); d["error"] = error;
            DateTime until; d["locked"] = pinLock.TryGetValue(cid, out until) && until > DateTime.Now ? until.ToString("HH:mm", CultureInfo.InvariantCulture) : "";
            return d;
        }
        static void TryPin(object peer, string cid, string code, bool ui)
        {
            DateTime until;
            if (pinLock.TryGetValue(cid, out until) && until > DateTime.Now)
            {
                var msg = "محاولات كتير غلط — جرّب تاني بعد " + until.ToString("HH:mm", CultureInfo.InvariantCulture);
                if (ui) UiSend(peer, cid, "pin", PinInfo(cid, msg)); else Say(peer, cid, "[الإدارة]  " + msg);
                return;
            }
            Dictionary<string, object> a; admins.TryGetValue(cid, out a);
            if (a != null && string.Equals(Mj.S(a, "pinHash", ""), PinHash(cid, code), StringComparison.OrdinalIgnoreCase))
            {
                authed[cid] = peer; pinFails.Remove(cid);
                Audit(cid, AdminName(cid), "pin-ok", cid, AdminName(cid), "", true, "دخل بالكود السري");
                if (ui) UiHello(peer, cid, false); else Say(peer, cid, "[الإدارة]  ✓ الكود صح. اكتب !help أو دوس F10");
                return;
            }
            int n; pinFails.TryGetValue(cid, out n); n++; pinFails[cid] = n;
            Audit(cid, AdminName(cid), "pin-fail", cid, AdminName(cid), "", false, "كود غلط (" + n + "/3)");
            string err = "الكود غلط (" + n + " من 3)";
            if (n >= 3)
            {
                pinLock[cid] = DateTime.Now.AddMinutes(10); pinFails.Remove(cid);
                Alert("pin", cid, "محاولات كود أدمن غلط", "3 محاولات غلط لكود الأدمن " + AdminName(cid) + " (" + cid + ") من IP " + IpOf(cid) + " — اتقفل 10 دقايق. لو مش هو، حد بيحاول ينتحل شخصيته.");
                err = "3 محاولات غلط — اتقفل 10 دقايق، والإدارة اتبلّغت";
            }
            if (ui) UiSend(peer, cid, "pin", PinInfo(cid, err)); else Say(peer, cid, "[الإدارة]  " + err);
        }
        static string IpOf(string cid)
        {
            var e = lastList.OfType<Dictionary<string, object>>().FirstOrDefault(x => Mj.S(x, "controllerId", "") == cid);
            return e == null ? "?" : Mj.S(e, "ip", "?");
        }

        class ChatCmd { public string Perm, Usage, Help; public int Args; }
        static readonly Dictionary<string, ChatCmd> ChatCmds = new Dictionary<string, ChatCmd>(StringComparer.OrdinalIgnoreCase)
        {
            { "help",      new ChatCmd { Perm = "",            Args = 0, Usage = "!help",                          Help = "الأوامر المسموحة ليك" } },
            { "menu",      new ChatCmd { Perm = "",            Args = 0, Usage = "!menu   (أو F10)",               Help = "يفتح لوحة الإدارة" } },
            { "players",   new ChatCmd { Perm = "view",        Args = 0, Usage = "!players",                       Help = "اللاعيبة الأونلاين بأرقامهم" } },
            { "info",      new ChatCmd { Perm = "view",        Args = 1, Usage = "!info <لاعب>",                   Help = "بيانات لاعب" } },
            { "kick",      new ChatCmd { Perm = "kick",        Args = 1, Usage = "!kick <لاعب> [السبب]",           Help = "طرد" } },
            { "ban",       new ChatCmd { Perm = "ban",         Args = 1, Usage = "!ban <لاعب> [السبب]",            Help = "حظر نهائي" } },
            { "tban",      new ChatCmd { Perm = "ban",         Args = 2, Usage = "!tban <لاعب> <ساعات> [السبب]",   Help = "حظر مؤقت" } },
            { "unban",     new ChatCmd { Perm = "ban",         Args = 1, Usage = "!unban <Steam64>",               Help = "فك حظر" } },
            { "warn",      new ChatCmd { Perm = "chat",        Args = 1, Usage = "!warn <لاعب> [السبب]",           Help = "تحذير" } },
            { "mute",      new ChatCmd { Perm = "chat",        Args = 2, Usage = "!mute <لاعب> <دقايق، 0=دايم>",   Help = "كتم الشات" } },
            { "unmute",    new ChatCmd { Perm = "chat",        Args = 1, Usage = "!unmute <لاعب>",                 Help = "فك الكتم" } },
            { "pm",        new ChatCmd { Perm = "chat",        Args = 2, Usage = "!pm <لاعب> <رسالة>",             Help = "رسالة خاصة من الإدارة" } },
            { "say",       new ChatCmd { Perm = "announce",    Args = 1, Usage = "!say <الرسالة>",                 Help = "إعلان لكل اللاعيبة" } },
            { "unstuck",   new ChatCmd { Perm = "rescue",      Args = 1, Usage = "!unstuck <لاعب>",                Help = "فك علقة جيش" } },
            { "free",      new ChatCmd { Perm = "rescue",      Args = 1, Usage = "!free <لاعب>",                   Help = "فك أسر" } },
            { "tp",        new ChatCmd { Perm = "move",        Args = 2, Usage = "!tp <لاعب> <مدينة>",             Help = "نقل جيش لمدينة" } },
            { "goto",      new ChatCmd { Perm = "move",        Args = 1, Usage = "!goto <لاعب>",                   Help = "انقل جيشك عند لاعب" } },
            { "bring",     new ChatCmd { Perm = "move",        Args = 1, Usage = "!bring <لاعب>",                  Help = "هات جيش لاعب عندك" } },
            { "gold",      new ChatCmd { Perm = "gold",        Args = 2, Usage = "!gold <لاعب> <+/-مبلغ أو رقم>",  Help = "فلوس (زوّد/اخصم/حدّد)" } },
            { "renown",    new ChatCmd { Perm = "renown",      Args = 2, Usage = "!renown <لاعب> <+/-رقم>",        Help = "شهرة (زوّد/اخصم)" } },
            { "influence", new ChatCmd { Perm = "renown",      Args = 2, Usage = "!influence <لاعب> <+/-رقم>",     Help = "نفوذ (زوّد/اخصم)" } },
            { "skill",     new ChatCmd { Perm = "skills",      Args = 3, Usage = "!skill <لاعب> <مهارة> <مستوى>",  Help = "مهارة (OneHanded, Bow, Riding...)" } },
            { "skillreset",new ChatCmd { Perm = "skills",      Args = 1, Usage = "!skillreset <لاعب>",             Help = "صفّر كل المهارات" } },
            { "attr",      new ChatCmd { Perm = "skills",      Args = 2, Usage = "!attr <لاعب> <عدد>",             Help = "نقط صفات" } },
            { "focus",     new ChatCmd { Perm = "skills",      Args = 2, Usage = "!focus <لاعب> <عدد>",            Help = "نقط تركيز" } },
            { "troops",    new ChatCmd { Perm = "troops",      Args = 1, Usage = "!troops <لاعب>",                 Help = "ضيف جنود" } },
            { "troopsclear",new ChatCmd{ Perm = "troops",      Args = 1, Usage = "!troopsclear <لاعب>",            Help = "شيل كل جنوده" } },
            { "troopxp",   new ChatCmd { Perm = "troops",      Args = 2, Usage = "!troopxp <لاعب> <خبرة>",         Help = "خبرة للجنود" } },
            { "troopset",  new ChatCmd { Perm = "troops",      Args = 3, Usage = "!troopset <لاعب> <نوع الجندي> <+/-عدد>", Help = "جنود من نوع معيّن (زوّد/شيل)" } },
            { "itemset",   new ChatCmd { Perm = "troops",      Args = 3, Usage = "!itemset <لاعب> <الحاجة> <+/-عدد>",    Help = "حاجات في الشنطة (زوّد/شيل)" } },
            { "prisoners", new ChatCmd { Perm = "troops",      Args = 1, Usage = "!prisoners <لاعب>",              Help = "ضيف أسرى" } },
            { "prisonersclear",new ChatCmd{Perm = "troops",    Args = 1, Usage = "!prisonersclear <لاعب>",         Help = "شيل الأسرى" } },
            { "give",      new ChatCmd { Perm = "settlements", Args = 2, Usage = "!give <لاعب> <مدينة>",           Help = "ادّي مدينة/قلعة" } },
            { "take",      new ChatCmd { Perm = "settlements", Args = 3, Usage = "!take <لاعب> <مدينة> <مملكة>",   Help = "اسحب مدينة منه وادّيها لحاكم مملكة" } },
            { "kingdom",   new ChatCmd { Perm = "kingdom",     Args = 2, Usage = "!kingdom <لاعب> <مملكة>",        Help = "دخّله مملكة" } },
            { "vassal",    new ChatCmd { Perm = "kingdom",     Args = 2, Usage = "!vassal <لاعب> <مملكة>",         Help = "خلّيه تابع لمملكة" } },
            { "leave",     new ChatCmd { Perm = "kingdom",     Args = 1, Usage = "!leave <لاعب> [normal|keep|war|allwar|bare]", Help = "طلّعه من مملكته: normal عادي، keep بإقطاعاته من غير حرب مع أي مملكة، war بإقطاعاته وحرب مع القديمة بس، allwar بإقطاعاته وحرب مع الكل، bare من غير إقطاعيات ولا ممالك ولا حروب" } },
            { "kwar",      new ChatCmd { Perm = "kingdom",     Args = 2, Usage = "!kwar <مملكة> <مملكة>",          Help = "حرب بين مملكتين" } },
            { "kpeace",    new ChatCmd { Perm = "kingdom",     Args = 2, Usage = "!kpeace <مملكة> <مملكة>",        Help = "سلام بين مملكتين" } },
            { "relations", new ChatCmd { Perm = "kingdom",     Args = 1, Usage = "!relations <لاعب>",              Help = "مين في حرب مع عشيرته دلوقتي" } },
            { "starter",   new ChatCmd { Perm = "gold",        Args = 1, Usage = "!starter <لاعب>",                Help = "باقة لاعب جديد: 5,000 دينار + جنود + أكل" } },
            { "note",      new ChatCmd { Perm = "view",        Args = 2, Usage = "!note <لاعب> <ملاحظة>",          Help = "ملاحظة إدارة على لاعب (الإداريين بس بيشوفوها)" } },
            { "undo",      new ChatCmd { Perm = "",            Args = 0, Usage = "!undo",                          Help = "رجّع آخر أمر عملته (فلوس، شهرة، نفوذ، مهارة، جنود، حاجات، كتم)" } },
            { "banner",    new ChatCmd { Perm = "announce",    Args = 1, Usage = "!banner <الرسالة>",              Help = "إعلان بانر في نص الشاشة لكل اللاعيبة" } },
            { "adminsay",  new ChatCmd { Perm = "chat",        Args = 1, Usage = "!adminsay <الرسالة>",            Help = "رسالة للإداريين الأونلاين بس" } },
            { "sched",     new ChatCmd { Perm = "announce",    Args = 4, Usage = "!sched <بعد دقايق> <كل دقايق، 0=مرة> <chat|banner|admins> <الرسالة>", Help = "إعلان مجدول / متكرر" } },
            { "unsched",   new ChatCmd { Perm = "announce",    Args = 1, Usage = "!unsched <رقم>",                 Help = "الغي إعلان مجدول" } },
            { "banid",     new ChatCmd { Perm = "ban",         Args = 1, Usage = "!banid <Steam64> [السبب]",       Help = "حظر برقم Steam64 (حتى لو مش أونلاين)" } },
            { "save",      new ChatCmd { Perm = "commands",    Args = 0, Usage = "!save",                          Help = "احفظ الحملة دلوقتي" } },
            { "restart",   new ChatCmd { Perm = "commands",    Args = 1, Usage = "!restart <دقايق>",               Help = "اقفل السيرفر بعد تحذير (بيحفظ)" } },
            { "cmd",       new ChatCmd { Perm = "commands",    Args = 1, Usage = "!cmd <أمر Coop> [مدخلات]",       Help = "أي أمر من أوامر Coop" } },
        };
        static readonly HashSet<string> Disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { };   // kingdom/vassal/leave back on: the 06-11 crash was save003 vs the patched More Nations map, not these commands
        static readonly HashSet<string> NoPlayerCmds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "help", "menu", "players", "say", "unban", "cmd", "restart", "kwar", "kpeace", "undo", "banner", "adminsay", "sched", "unsched", "banid", "save" };

        // reply: chat line, or a hidden "result" packet when the request came from the in-game menu
        static void Reply(object peer, string cid, bool ui, bool ok, string text)
        {
            if (!ui) { Say(peer, cid, text); return; }
            var d = new Dictionary<string, object>(); d["ok"] = ok; d["text"] = text;
            UiSend(peer, cid, "result", d);
        }

        static string Fmt(double v) { return v.ToString("N0", CultureInfo.InvariantCulture); }
        static string Inv(double v) { return Math.Round(v).ToString("0", CultureInfo.InvariantCulture); }

        static void ChatCommand(object peer, string cid, string line, bool ui = false)
        {
            var tk = Tokens(line);
            if (tk.Count == 0) return;
            var name = tk[0].ToLowerInvariant(); tk.RemoveAt(0);
            var perms = PermsOf(cid); var by = AdminName(cid);
            ChatCmd cmd;
            if (!ChatCmds.TryGetValue(name, out cmd)) { Reply(peer, cid, ui, false, "أمر مش معروف: !" + name + " — اكتب !help"); return; }
            if (cmd.Perm.Length > 0 && !perms.Contains(cmd.Perm)) { Reply(peer, cid, ui, false, "مش مسموحلك بالأمر ده (!" + name + ")."); Audit(cid, by, "denied:" + name, "", "", line, false, "مرفوض — مفيش صلاحية"); return; }
            if (tk.Count < cmd.Args) { Reply(peer, cid, ui, false, "الاستخدام: " + cmd.Usage); return; }
            if (Disabled.Contains(name)) { Reply(peer, cid, ui, false, "الأمر ده موقوف مؤقتاً: أوامر الممالك بتاعة Coop تجريبية وبتوقّع السيرفر. هترجع لما نلاقي طريقة آمنة."); return; }
            string err; Dictionary<string, object> p = null; string target = "", tname = "";
            bool needsPlayer = !NoPlayerCmds.Contains(name);
            if (needsPlayer)
            {
                p = FindPlayer(tk[0], out err);
                if (p == null) { Reply(peer, cid, ui, false, err); return; }
                target = Mj.S(p, "controllerId", ""); tname = PName(p);
            }
            var heroId = p == null ? "" : Mj.S(p, "heroId", ""); var heroName = p == null ? "" : Mj.S(p, "heroName", heroId);
            var rest = string.Join(" ", tk.Skip(needsPlayer ? 1 : 0));
            var arg1 = tk.Count > 1 ? tk[1] : "";
            var after1 = string.Join(" ", tk.Skip(needsPlayer ? 2 : 1));
            bool ok = true; string output; string undoLine = null, undoLabel = null;
            switch (name)
            {
                case "help":
                    Reply(peer, cid, ui, true, "أوامر الإدارة (" + by + "):\n" + string.Join("\n", ChatCmds.Values.Where(c => c.Perm.Length == 0 || perms.Contains(c.Perm)).Select(c => c.Usage + "  —  " + c.Help)) + "\nاللاعب = رقمه من !players أو أول اسمه أو Steam64.");
                    return;
                case "menu":
                    UiHello(peer, cid, false); return;
                case "players":
                    {
                        var l = OnlineSorted();
                        Reply(peer, cid, ui, true, l.Count == 0 ? "مفيش حد أونلاين." : "أونلاين (" + l.Count + "):\n" + string.Join("\n", l.Select((x, i) => "#" + (i + 1) + "  " + PName(x) + "  •  " + Mj.S(x, "clan", "") + "  •  " + Fmt(Mj.N(x, "gold", 0)) + " دينار")));
                        return;
                    }
                case "info":
                    Reply(peer, cid, ui, true, PName(p) + "\nالعشيرة: " + Mj.S(p, "clan", "—") + "  •  المملكة: " + Mj.S(p, "kingdom", "—") + "\nالفلوس: " + Fmt(Mj.N(p, "gold", 0)) + "  •  الشهرة: " + Fmt(Mj.N(p, "renown", 0)) + "  •  الجنود: " + Fmt(Mj.N(p, "troops", 0)) + "\nSteam64: " + target + (perms.Contains("ban") ? "  •  IP: " + Mj.S(p, "ip", "") : "") + "  •  تحذيرات: " + Warnings(target).Count);
                    return;
                case "kick":
                    output = Kick(target, rest.Length > 0 ? rest : "اتطردت بواسطة الإدارة", out ok); break;
                case "ban":
                    output = ServerBan(target, tname, rest, by, 0); break;
                case "tban":
                    {
                        double h; if (!double.TryParse(arg1, NumberStyles.Float, CultureInfo.InvariantCulture, out h) || h <= 0) { Reply(peer, cid, ui, false, "عدد الساعات مش صحيح"); return; }
                        output = ServerBan(target, tname, after1, by, h); break;
                    }
                case "unban":
                    output = ServerUnban(tk[0]); target = tk[0]; tname = KnownName(tk[0]); ok = output.StartsWith("✓"); break;
                case "warn":
                    {
                        var n = AddWarning(target, by, rest);
                        Say(Peer(target), target, "[تحذير من الإدارة]  " + (rest.Length > 0 ? rest : "التزم بقواعد السيرفر") + "  (التحذير رقم " + n + ")");
                        output = "✓ اتحذّر — ده التحذير رقم " + n; break;
                    }
                case "mute":
                    {
                        double m; if (!double.TryParse(arg1, NumberStyles.Float, CultureInfo.InvariantCulture, out m) || m < 0) { Reply(peer, cid, ui, false, "عدد الدقايق مش صحيح"); return; }
                        SetMute(target, m);
                        Say(Peer(target), target, "[الإدارة]  اتكتمت في الشات " + (m <= 0 ? "لحد ما الإدارة تفك الكتم" : Inv(m) + " دقيقة"));
                        output = "✓ اتكتم " + (m <= 0 ? "(دايم)" : Inv(m) + " دقيقة"); undoLine = "unmute " + target; undoLabel = "فك الكتم عن " + tname; break;
                    }
                case "unmute":
                    SetMute(target, -1); Say(Peer(target), target, "[الإدارة]  اتفك الكتم عنك"); output = "✓ اتفك الكتم"; break;
                case "pm":
                    Say(Peer(target), target, "[رسالة من الإدارة — " + by + "]  " + rest); output = "✓ الرسالة وصلت"; break;
                case "say":
                    Broadcast("[إعلان من " + by + "]  " + rest); try { Battle.Notice(rest, by, true); } catch { } output = "✓ اتبعت لكل اللاعيبة (واللي في المعارك كمان)"; break;
                case "unstuck":
                    output = Run("coop.unstuck", new List<string> { target }, out ok); break;
                case "free":
                    output = Run("coop.debug.player_captivity.release_player", new List<string> { heroId }, out ok); break;
                case "tp":
                    {
                        var st = FindIn("world.json", "settlements", rest);
                        if (st == null) { Reply(peer, cid, ui, false, "مش لاقي مدينة اسمها \"" + rest + "\""); return; }
                        output = Run("coop.debug.mobile_party.move_to_settlement", new List<string> { Mj.S(p, "partyId", ""), Mj.S(st, "id", ""), "true" }, out ok) + " ← " + Mj.S(st, "name", "");
                        break;
                    }
                case "goto":
                case "bring":
                    {
                        var me = lastList.OfType<Dictionary<string, object>>().FirstOrDefault(x => Mj.S(x, "controllerId", "") == cid);
                        if (me == null) { Reply(peer, cid, ui, false, "لازم تكون جوه الحملة بجيشك"); return; }
                        var mover = name == "goto" ? me : p; var anchor = name == "goto" ? p : me;
                        output = MoveNextTo(Mj.S(mover, "partyId", ""), Mj.S(anchor, "partyId", ""), out ok); break;
                    }
                case "gold":
                    {
                        double v; var a = arg1.Replace(",", "");
                        if (!double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { Reply(peer, cid, ui, false, "المبلغ مش رقم"); return; }
                        var h = FindHero(heroId, null); var cur = Num(Get(h, "Gold"));
                        var nv = Math.Max(0, Math.Round(a.StartsWith("+") || a.StartsWith("-") ? cur + v : v));
                        output = Run("coop.debug.hero.set_gold_state", new List<string> { heroId, Inv(nv) }, out ok) + "  (" + Fmt(cur) + " ← " + Fmt(nv) + ")";
                        undoLine = "gold " + target + " " + Inv(cur); undoLabel = "فلوس " + tname + " ترجع " + Fmt(cur);
                        break;
                    }
                case "renown":
                case "influence":
                    {
                        double v; if (!double.TryParse(arg1.TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { Reply(peer, cid, ui, false, "اكتب رقم زي +100 أو -50"); return; }
                        output = Run(name == "renown" ? "coop.debug.clan.add_renown" : "coop.debug.clan.add_influence", new List<string> { Mj.S(p, "clanId", ""), Inv(v) }, out ok);
                        undoLine = name + " " + target + " " + (v >= 0 ? "-" : "+") + Inv(Math.Abs(v)); undoLabel = (name == "renown" ? "شهرة " : "نفوذ ") + tname + " " + (v >= 0 ? "-" : "+") + Inv(Math.Abs(v));
                        break;
                    }
                case "skill":
                    {
                        var skills = Mj.D(p, "skills"); var sk = skills.Keys.FirstOrDefault(k => k.StartsWith(arg1, StringComparison.OrdinalIgnoreCase)) ?? arg1;
                        string capNote; var wantSkill = GameRules.ClampSkillCommand(sk, tk[2], out capNote);   // the Studio's skill cap wins over F10
                        output = Run("coop.debug.hero_developer.set_skill", new List<string> { heroId, sk, wantSkill, Inv(Mj.N(skills, sk, 0)) }, out ok) + capNote;
                        undoLine = "skill " + target + " " + sk + " " + Inv(Mj.N(skills, sk, 0)); undoLabel = sk + " لـ " + tname + " ترجع " + Inv(Mj.N(skills, sk, 0));
                        break;
                    }
                case "skillreset":
                    output = Run("coop.debug.hero_developer.reset_skills", new List<string> { heroId }, out ok); break;
                case "attr":
                    output = Run("coop.debug.hero_developer.add_attribute_points", new List<string> { heroId, arg1 }, out ok); break;
                case "focus":
                    output = Run("coop.debug.hero_developer.add_focus_points", new List<string> { heroId, arg1 }, out ok); break;
                case "troops":
                    output = Run("coop.debug.mobile_party.add_troops", new List<string> { heroName }, out ok); break;
                case "troopsclear":
                    output = ClearTroops(heroId, Mj.S(p, "partyId", ""), out ok); break;
                case "troopxp":
                    output = Run("coop.debug.mobile_party.add_troop_xp", new List<string> { heroName, arg1 }, out ok); break;
                case "troopset":
                case "itemset":
                    {
                        int d; if (!int.TryParse(tk[2].Replace("+", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out d) || d == 0) { Reply(peer, cid, ui, false, "اكتب عدد زي +10 أو -5"); return; }
                        var pp = p; var what = arg1; var isTroop = name == "troopset"; var lineCopy = line;
                        OnMain(() =>
                        {
                            bool ok2; var o2 = isTroop ? TroopSet(pp, what, d, out ok2) : ItemSet(pp, what, d, out ok2);
                            if (ok2) SetUndo(cid, name + " " + target + " " + what + " " + (d > 0 ? "-" : "+") + Math.Abs(d), (d > 0 ? "شيل " : "رجّع ") + Math.Abs(d) + " " + what + " من " + tname);
                            ignoreUntil[target] = DateTime.UtcNow.AddSeconds(60);
                            Audit(cid, by, "chat:" + name, target, tname, lineCopy, ok2, o2);
                            ReplyU(peer, cid, ui, ok2, tname + ": " + o2, ok2);
                            if (ui) { nextSnap = DateTime.UtcNow.AddSeconds(2); pendingUi[cid] = peer; }
                        });
                        return;
                    }
                case "prisoners":
                    output = Run("coop.debug.mobile_party.add_prisoners", new List<string> { heroName }, out ok); break;
                case "prisonersclear":
                    output = Run("coop.debug.mobile_party.remove_prisoners", new List<string> { heroName }, out ok); break;
                case "give":
                    {
                        var st = FindIn("world.json", "settlements", rest);
                        if (st == null) { Reply(peer, cid, ui, false, "مش لاقي مدينة اسمها \"" + rest + "\""); return; }
                        if (Mj.S(st, "type", "") == "village") { Reply(peer, cid, ui, false, "القرية بتتبع المدينة أو القلعة بتاعتها (" + Mj.S(st, "bound", "") + "). ادّيه دي، والقرية هتيجي معاها."); return; }
                        output = Run("coop.debug.settlements.set_owner_clan", new List<string> { Mj.S(st, "id", ""), heroId }, out ok) + " ← " + Mj.S(st, "name", "");
                        break;
                    }
                case "take":
                    {
                        var st = FindIn("world.json", "settlements", arg1);
                        var k = FindIn("world.json", "kingdoms", after1);
                        if (st == null) { Reply(peer, cid, ui, false, "مش لاقي المدينة \"" + arg1 + "\""); return; }
                        if (Mj.S(st, "type", "") == "village") { Reply(peer, cid, ui, false, "القرية بتتبع المدينة أو القلعة بتاعتها (" + Mj.S(st, "bound", "") + ")."); return; }
                        if (k == null || Mj.S(k, "leaderId", "").Length == 0) { Reply(peer, cid, ui, false, "مش لاقي حاكم المملكة \"" + after1 + "\""); return; }
                        output = Run("coop.debug.settlements.set_owner_clan", new List<string> { Mj.S(st, "id", ""), Mj.S(k, "leaderId", "") }, out ok) + "  " + Mj.S(st, "name", "") + " ← " + Mj.S(k, "name", "");
                        break;
                    }
                case "kingdom":
                case "vassal":
                    {
                        var k = FindIn("world.json", "kingdoms", rest);
                        if (k == null) { Reply(peer, cid, ui, false, "مش لاقي مملكة اسمها \"" + rest + "\""); return; }
                        output = Run(name == "kingdom" ? "coop.debug.kingdom.force_player_join_kingdom" : "coop.debug.kingdom.force_player_vassalage", new List<string> { target, Mj.S(k, "id", "") }, out ok) + " ← " + Mj.S(k, "name", "");
                        break;
                    }
                case "leave":
                    {
                        // modes:  normal = plain leave (fiefs go back) | keep = leaves with the fiefs, peace with EVERY kingdom
                        //         war = leaves with the fiefs, war only with the old kingdom (peace with all the others)
                        //         allwar = leaves with the fiefs, war with every kingdom | bare = leaves with nothing: no kingdom, no wars, no fiefs
                        var mode = arg1.ToLowerInvariant(); var clanId = Mj.S(p, "clanId", ""); var kid = Mj.S(p, "kingdomId", "");
                        if (kid.Length == 0) { Reply(peer, cid, ui, false, PName(p) + " مش في مملكة."); return; }
                        if (mode == "war" || mode == "keep" || mode == "allwar" || mode == "bare")
                        {
                            try { WriteWorld(); } catch { }
                            var kings = new List<Dictionary<string, object>>();
                            try { var wr = ReadJson(Path.Combine(StateDir, "world.json")); object ko; if (wr.TryGetValue("kingdoms", out ko) && ko is IEnumerable) kings = ((IEnumerable)ko).OfType<Dictionary<string, object>>().ToList(); } catch { }
                            string leaderId = ""; foreach (var kk in kings) if (Mj.S(kk, "id", "") == kid) leaderId = Mj.S(kk, "leaderId", "");
                            var clanName = Mj.S(p, "clan", "");
                            // fiefs of the clan (read before the clan leaves)
                            var fiefs = new List<Dictionary<string, object>>();
                            if (mode == "bare" && clanName.Length > 0)
                                try { var wr = ReadJson(Path.Combine(StateDir, "world.json")); object so; if (wr.TryGetValue("settlements", out so) && so is IEnumerable) fiefs = ((IEnumerable)so).OfType<Dictionary<string, object>>().Where(x => Mj.S(x, "owner", "") == clanName).ToList(); } catch { }
                            output = Run("coop.debug.clan.leave_kingdom", new List<string> { clanId, mode == "bare" ? "normal" : "rebellion", target }, out ok);
                            if (!ok && mode != "bare" && output.IndexOf("mercenary", StringComparison.OrdinalIgnoreCase) >= 0)
                            {   // a mercenary clan has no fiefs to keep: plain leave
                                output = Run("coop.debug.clan.leave_kingdom", new List<string> { clanId, "normal", target }, out ok); mode = "normal";
                            }
                            else if (ok)
                            {
                                int handed = 0;
                                if (mode == "bare" && leaderId.Length > 0)
                                    foreach (var f in fiefs)
                                    { bool okf; Run("coop.debug.settlements.set_owner_clan", new List<string> { Mj.S(f, "id", ""), leaderId }, out okf); if (okf) handed++; }
                                // the game hands the old kingdom's wars to the clan when it leaves; Coop replicates stance changes a moment later.
                                // So the wanted relations are checked against the live campaign several times and fixed until they hold.
                                LeaveFix(peer, cid, ui, by, target, tname, clanId, kid, mode, 0);
                                if (mode == "keep") output += "\nبإقطاعاته. بظبط السلام مع كل الممالك وبتأكد منه خلال ثواني…";
                                else if (mode == "war") output += "\nبإقطاعاته. حرب مع مملكته القديمة بس — بظبط السلام مع الباقي وبتأكد…";
                                else if (mode == "allwar") output += "\nبإقطاعاته. بعلن الحرب على كل الممالك وبتأكد…";
                                else if (mode == "bare") output += "\nسلّم " + handed + " إقطاعية من " + fiefs.Count + " لحاكم المملكة القديمة. بظبط السلام مع الكل…";
                            }
                        }
                        else output = Run("coop.debug.clan.leave_kingdom", new List<string> { clanId, "normal", target }, out ok);
                        break;
                    }
                case "restart":
                    {
                        double m; if (!double.TryParse(tk[0], NumberStyles.Float, CultureInfo.InvariantCulture, out m) || m < 1) { Reply(peer, cid, ui, false, "اكتب عدد الدقايق (1 أو أكتر)"); return; }
                        Broadcast("[إعلان من " + by + "]  السيرفر هيقفل للصيانة بعد " + Inv(m) + " دقيقة. اللعبة هتتحفظ.");
                        output = Run("coop.server.shutdown", new List<string> { Inv(m * 60) }, out ok); break;
                    }
                case "cmd":
                    output = Run(tk[0], tk.Skip(1).ToList(), out ok); break;
                case "kwar":
                case "kpeace":
                    {
                        var k1 = FindIn("world.json", "kingdoms", tk[0]); var k2 = FindIn("world.json", "kingdoms", string.Join(" ", tk.Skip(1)));
                        if (k1 == null || k2 == null) { Reply(peer, cid, ui, false, "مش لاقي المملكة \"" + (k1 == null ? tk[0] : string.Join(" ", tk.Skip(1))) + "\""); return; }
                        if (Mj.S(k1, "id", "") == Mj.S(k2, "id", "")) { Reply(peer, cid, ui, false, "اختار مملكتين مختلفين"); return; }
                        var a = FacById(Mj.S(k1, "id", "")); var b = FacById(Mj.S(k2, "id", ""));
                        if (a == null || b == null) { Reply(peer, cid, ui, false, "مش لاقي الممالك في الحملة"); return; }
                        bool want = name == "kwar"; string err2;
                        ok = SetWar(a, b, want, Mj.S(k1, "id", ""), Mj.S(k2, "id", ""), "", out err2);
                        var pairName = Mj.S(k1, "name", "") + " و " + Mj.S(k2, "name", "");
                        if (!ok)
                        {   // Coop may apply the stance change a moment later: check again before calling it a failure
                            var pr0 = peer; var ui0 = ui; var e0 = err2;
                            Later(3, () => { bool now = AtWar(a, b) == want; ReplyU(Peer(cid) ?? pr0, cid, ui0, now, now ? (want ? "⚔ حرب بين " : "☮ سلام بين ") + pairName : "مقدرتش أغيّر العلاقة بين " + pairName + (e0.Length > 0 ? ": " + Cut(e0, 120) : ""), false); });
                            Audit(cid, by, "chat:" + name, "", "", line, true, "pending");
                            return;
                        }
                        output = (want ? "⚔ حرب بين " : "☮ سلام بين ") + pairName;
                        undoLine = (want ? "kpeace " : "kwar ") + "\"" + Mj.S(k1, "name", "") + "\" \"" + Mj.S(k2, "name", "") + "\""; undoLabel = (want ? "سلام" : "حرب") + " بين " + Mj.S(k1, "name", "") + " و " + Mj.S(k2, "name", "");
                        break;
                    }
                case "relations":
                    {
                        var c = FacById(Mj.S(p, "clanId", "")); if (c == null) { Reply(peer, cid, ui, false, "مش لاقي عشيرته"); return; }
                        var wars = Enemies(c).Select(x => Str(Get(x, "Name"))).ToList();
                        Reply(peer, cid, ui, true, tname + (wars.Count == 0 ? ": مش في حرب مع حد" : ": في حرب مع " + string.Join("، ", wars)));
                        return;
                    }
                case "starter":
                    {
                        var h = FindHero(heroId, null); var cur = Num(Get(h, "Gold"));
                        bool ok1, ok2; Run("coop.debug.hero.set_gold_state", new List<string> { heroId, Inv(cur + 5000) }, out ok1);
                        Run("coop.debug.mobile_party.add_troops", new List<string> { heroName }, out ok2);
                        var pp = p;
                        OnMain(() => { bool ok3; ItemSet(pp, "grain", 15, out ok3); });
                        ok = ok1 || ok2;
                        output = (ok1 ? "✓ +5,000 دينار" : "✗ الفلوس") + "  •  " + (ok2 ? "✓ جنود" : "✗ الجنود") + "  •  أكل (15 قمح)";
                        undoLine = "gold " + target + " " + Inv(cur); undoLabel = "فلوس " + tname + " ترجع " + Fmt(cur);
                        break;
                    }
                case "note":
                    AddNote(target, by, rest); output = "✓ اتسجلت الملاحظة"; break;
                case "undo":
                    {
                        string[] u; if (!lastUndo.TryGetValue(cid, out u)) { Reply(peer, cid, ui, false, "مفيش أمر أرجّعه"); return; }
                        lastUndo.Remove(cid);
                        Audit(cid, by, "undo", "", "", u[1], true, u[0]);
                        ChatCommand(peer, cid, u[0], ui);   // runs (and checks the permission of) the inverse command
                        return;
                    }
                case "banner":
                    {
                        int n = BannerAll(rest, by);
                        output = "✓ البانر ظهر لـ " + n + " لاعب"; break;
                    }
                case "adminsay":
                    {
                        int n = 0;
                        foreach (var x in OnlineSorted())
                        {
                            var xc = Mj.S(x, "controllerId", ""); if (!admins.ContainsKey(xc)) continue;
                            var pr = Peer(xc); if (pr == null) continue; Say(pr, xc, "[للإدارة — " + by + "]  " + rest); n++;
                        }
                        output = "✓ وصلت لـ " + n + " إداري"; break;
                    }
                case "sched":
                    {
                        double after, every;
                        if (!double.TryParse(tk[0], NumberStyles.Float, CultureInfo.InvariantCulture, out after) || after < 0 || !double.TryParse(tk[1], NumberStyles.Float, CultureInfo.InvariantCulture, out every) || every < 0)
                        { Reply(peer, cid, ui, false, "الاستخدام: " + cmd.Usage); return; }
                        var mode = tk[2].ToLowerInvariant(); if (mode != "chat" && mode != "banner" && mode != "admins") { Reply(peer, cid, ui, false, "الطريقة: chat أو banner أو admins"); return; }
                        if (every > 0 && every < 5) { Reply(peer, cid, ui, false, "أقل تكرار كل 5 دقايق"); return; }
                        var text = string.Join(" ", tk.Skip(3));
                        var id = AddSchedule(after, every, mode, text, by);
                        output = "✓ إعلان مجدول رقم " + id + (after > 0 ? " — بعد " + Inv(after) + " دقيقة" : " — دلوقتي") + (every > 0 ? " ويتكرر كل " + Inv(every) + " دقيقة" : "");
                        break;
                    }
                case "unsched":
                    output = RemoveSchedule(tk[0]) ? "✓ اتلغى الإعلان المجدول " + tk[0] : "مفيش إعلان مجدول بالرقم ده"; ok = output.StartsWith("✓"); break;
                case "banid":
                    {
                        var id = tk[0].Trim(); ulong tmp;
                        if (id.Length < 15 || !ulong.TryParse(id, out tmp)) { Reply(peer, cid, ui, false, "رقم Steam64 مش صحيح (17 رقم)"); return; }
                        target = id; tname = KnownName(id);
                        var why = string.Join(" ", tk.Skip(1));
                        output = ServerBan(id, tname, why, by, 0);
                        if (Peer(id) != null) { bool okk; Kick(id, why.Length > 0 ? why : "اتحظرت بواسطة الإدارة", out okk); }
                        break;
                    }
                case "save":
                    output = Run("coop.debug.save.force_autosave", new List<string>(), out ok); if (ok) output = "✓ الحملة اتحفظت  " + output; break;
                default:
                    return;
            }
            if (target.Length > 0) ignoreUntil[target] = DateTime.UtcNow.AddSeconds(60);
            Audit(cid, by, "chat:" + name, target, tname, line, ok, output);
            if (ok && undoLine != null) SetUndo(cid, undoLine, undoLabel);
            ReplyU(peer, cid, ui, ok, (tname.Length > 0 && name != "banid" ? tname + ": " : "") + output, ok && undoLine != null);
            if (ui) { nextSnap = DateTime.UtcNow.AddSeconds(2); pendingUi[cid] = peer; }
        }

        // ---------------------------------------------------------------- warnings / mutes
        static Dictionary<string, object> WarnFile() { return ReadJson(Path.Combine(Root, "warnings.json")); }
        static List<object> Warnings(string cid)
        {
            object o; var d = WarnFile();
            return d.TryGetValue(cid ?? "", out o) && o is IEnumerable && !(o is string) ? ((IEnumerable)o).Cast<object>().ToList() : new List<object>();
        }
        static int AddWarning(string cid, string by, string reason)
        {
            var d = WarnFile(); var l = Warnings(cid);
            var w = new Dictionary<string, object>(); w["time"] = Iso(DateTime.Now); w["by"] = by; w["reason"] = reason;
            l.Add(w); d[cid] = l; WriteJson(Path.Combine(Root, "warnings.json"), d);
            return l.Count;
        }
        static Dictionary<string, DateTime> mutes;
        static void LoadMutes()
        {
            if (mutes != null) return;
            mutes = new Dictionary<string, DateTime>();
            foreach (var kv in ReadJson(Path.Combine(Root, "mutes.json")))
            { DateTime t; if (DateTime.TryParseExact(Convert.ToString(kv.Value), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) mutes[kv.Key] = t; }
        }
        static void SetMute(string cid, double minutes)
        {
            LoadMutes();
            if (minutes < 0) mutes.Remove(cid); else mutes[cid] = minutes == 0 ? DateTime.MaxValue.AddDays(-1) : DateTime.Now.AddMinutes(minutes);
            var d = new Dictionary<string, object>();
            foreach (var kv in mutes) d[kv.Key] = Iso(kv.Value);
            WriteJson(Path.Combine(Root, "mutes.json"), d);
        }
        static bool IsMuted(string cid, out DateTime until)
        {
            LoadMutes();
            if (mutes.TryGetValue(cid ?? "", out until)) { if (until > DateTime.Now) return true; mutes.Remove(cid); }
            return false;
        }

        // ---------------------------------------------------------------- Aurelion Gateway (server only)
        //  A tiny HTTP endpoint inside the server process (TCP, admin-config.json "gateway": { "port": 4201 }):
        //    GET  /status?steam64=…   → online, players, test mode (+ whether this player already has a test pass)
        //    POST /hello   {steam64,name,version,lang,state}  → the launcher checks in (Publisher shows who has it open)
        //    POST /redeem  {code,steam64,name}                → test pass for 24 h (Steam64 and IP), 5 wrong tries = 10 min lock
        //  Test mode itself is test-mode.json (written by the Publisher): when it is on, anyone who joins without a pass
        //  and isn't an admin is kicked with the test message.
        static volatile int gwPlayers;
        static System.Net.Sockets.TcpListener gw; static bool gwTried; static int gwPort = 4201;
        static readonly object gwLock = new object();
        static readonly Dictionary<string, Dictionary<string, object>> launchers = new Dictionary<string, Dictionary<string, object>>();
        static bool launchersDirty; static DateTime launchersSaved = DateTime.MinValue;
        static volatile bool testOn; static string testCode = "", testMsg = "", testMsgAr = "";
        static DateTime testStamp = DateTime.MinValue, testersStamp = DateTime.MinValue;
        static List<Dictionary<string, object>> testers = new List<Dictionary<string, object>>();
        static readonly Dictionary<string, List<DateTime>> redeemFails = new Dictionary<string, List<DateTime>>();

        static void GatewayStart()
        {
            if (gwTried) return;
            gwTried = true;
            try
            {
                var c = Mj.D(ReadJson(Path.Combine(Root, "admin-config.json")), "gateway");
                if (!Mj.B(c, "enabled", true)) { Log.W("Gateway: off (admin-config.json)"); return; }
                gwPort = (int)Mj.N(c, "port", 4201);
                gw = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Any, gwPort);
                gw.Start();
                var t = new System.Threading.Thread(GatewayLoop) { IsBackground = true, Name = "AurelionGateway" };
                t.Start();
                LoadTestMode(); LoadTesters(); LoadLaunchers();
                Log.W("Gateway: listening on TCP " + gwPort + " (status / hello / redeem)");
            }
            catch (Exception e) { Log.W("Gateway: can't listen on " + gwPort + ": " + (e.InnerException ?? e).Message); }
        }

        static void GatewayLoop()
        {
            while (true)
            {
                try
                {
                    var client = gw.AcceptTcpClient();
                    System.Threading.ThreadPool.QueueUserWorkItem(o => GatewayServe((System.Net.Sockets.TcpClient)o), client);
                }
                catch (Exception e) { Log.W("Gateway accept: " + e.Message); System.Threading.Thread.Sleep(1000); }
            }
        }

        static void GatewayServe(System.Net.Sockets.TcpClient client)
        {
            try
            {
                using (client)
                {
                    client.ReceiveTimeout = 4000; client.SendTimeout = 4000;
                    var ns = client.GetStream();
                    var ip = ((System.Net.IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
                    // read the request (head + small body)
                    var buf = new byte[8192]; int len = 0, headEnd = -1, bodyLen = 0;
                    while (len < buf.Length)
                    {
                        var n = ns.Read(buf, len, buf.Length - len); if (n <= 0) break; len += n;
                        if (headEnd < 0)
                        {
                            var txt = Encoding.ASCII.GetString(buf, 0, len); headEnd = txt.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                            if (headEnd >= 0)
                            {
                                var m = System.Text.RegularExpressions.Regex.Match(txt.Substring(0, headEnd), @"(?im)^content-length:\s*(\d+)");
                                // crash and benchmark reports may be up to 256 KB, performance reports 16 KB, everything else 4 KB
                                var lim = txt.StartsWith("POST /crash", StringComparison.Ordinal) || txt.StartsWith("POST /bench", StringComparison.Ordinal) || txt.StartsWith("POST /ldiag", StringComparison.Ordinal) ? 262144
                                    : txt.StartsWith("POST /perf", StringComparison.Ordinal) ? 16384 : 4096;
                                bodyLen = m.Success ? Math.Min(lim, int.Parse(m.Groups[1].Value)) : 0;
                                if (headEnd + 4 + bodyLen > buf.Length) { var nb = new byte[headEnd + 4 + bodyLen]; Buffer.BlockCopy(buf, 0, nb, 0, len); buf = nb; }
                            }
                        }
                        if (headEnd >= 0 && len >= headEnd + 4 + bodyLen) break;
                    }
                    if (headEnd < 0) return;
                    var head = Encoding.ASCII.GetString(buf, 0, headEnd);
                    var first = head.Split(new[] { "\r\n" }, StringSplitOptions.None)[0].Split(' ');
                    var method = first.Length > 0 ? first[0] : ""; var target = first.Length > 1 ? first[1] : "/";
                    var body = bodyLen > 0 ? Encoding.UTF8.GetString(buf, headEnd + 4, Math.Min(bodyLen, len - headEnd - 4)) : "";
                    var path = target; var query = "";
                    var qi = target.IndexOf('?'); if (qi >= 0) { path = target.Substring(0, qi); query = target.Substring(qi + 1); }
                    object res; int code = 200;
                    try { res = GatewayHandle(method, path.ToLowerInvariant(), Query(query), body, ip, out code); }
                    catch (Exception e) { code = 500; var d = new Dictionary<string, object>(); d["error"] = e.Message; res = d; }
                    var json = Encoding.UTF8.GetBytes(res is TwinFeed.Raw ? ((TwinFeed.Raw)res).Text : Jw.Write(res));   // TwinFeed sends ready JSON text
                    var hdr = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + (code == 200 ? " OK" : " Error") + "\r\nContent-Type: " + (res is TwinFeed.Raw && ((TwinFeed.Raw)res).Type != null ? ((TwinFeed.Raw)res).Type : "application/json; charset=utf-8") + "\r\nContent-Length: " + json.Length +
                                                       "\r\nAccess-Control-Allow-Origin: *\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
                    ns.Write(hdr, 0, hdr.Length); ns.Write(json, 0, json.Length); ns.Flush();
                }
            }
            catch { }
        }

        static Dictionary<string, string> Query(string q)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in (q ?? "").Split('&'))
            {
                var i = part.IndexOf('='); if (i <= 0) continue;
                d[Uri.UnescapeDataString(part.Substring(0, i))] = Uri.UnescapeDataString(part.Substring(i + 1).Replace('+', ' '));
            }
            return d;
        }

        static string Clean(string s, int max) { s = (s ?? "").Trim(); if (s.Length > max) s = s.Substring(0, max); return new string(s.Where(ch => !char.IsControl(ch)).ToArray()); }

        static object GatewayHandle(string method, string path, Dictionary<string, string> q, string body, string ip, out int code)
        {
            code = 200;
            if (path == "/status")
            {
                string sid; q.TryGetValue("steam64", out sid);
                return StatusFor(Clean(sid, 20), ip);
            }
            if (path == "/slots")
            {
                string sid; q.TryGetValue("steam64", out sid); sid = Clean(sid, 20); if (!IsSteam64(sid)) sid = "";
                return Slots.Gateway(sid, x => { lock (gwLock) { Dictionary<string, object> k; return knownPub.TryGetValue(x, out k) ? k : null; } },
                                          x => { lock (gwLock) return onlinePub.Contains(x); }, InWorld);
            }
            if (path == "/rules") return GameRules.Gateway();   // live gameplay rules for players' games (GameRules.cs)
            if (path == "/perf") return Battle.GatewayPerf(method == "POST" ? body : "", ip);   // performance reports from players' games (Battle.cs)
            if (path == "/crash") return Battle.GatewayCrash(method == "POST" ? body : "", ip);  // crash reports from players' games (Battle.cs)
            if (path == "/bench") return Battle.GatewayBench(method == "POST" ? body : "", ip);  // Coop battle benchmark reports from players' games (BattleProbe.cs)
            if (path == "/merc") return KingdomRules.GatewayMerc(method == "POST" ? body : "", ip);   // mercenary requests from players' games (KingdomRules.cs v3)
            if (path == "/vassal") return KingdomRules.GatewayVassal(method == "POST" ? body : "", ip);   // vassal oaths from players' games (KingdomRules.cs v8)
            if (path == "/realm") return RealmCommands.Gateway(method == "POST" ? body : "", ip);   // 13/12 kingdoms: views + orders from players' games (RealmCommands.cs)
            if (path == "/ldiag") return LauncherDiag(method == "POST" ? body : "", ip);             // launcher 1.3.15: game / Coop / launcher log excerpts
            if (path.StartsWith("/twin/", StringComparison.Ordinal)) return TwinFeed.Gateway(path, q, ip);   // 10/12: Aurelion Twin feed (TwinFeed.cs, needs the key)
            var b = (method == "POST" && body.Length > 0 ? Mj.Parse(body) as Dictionary<string, object> : null) ?? new Dictionary<string, object>();
            if (path == "/hello")
            {
                var sid = Clean(Mj.S(b, "steam64", ""), 20); if (IsSteam64(sid) == false) sid = "";
                var key = sid.Length > 0 ? sid : "ip:" + ip;
                lock (gwLock)
                {
                    Dictionary<string, object> e;
                    if (!launchers.TryGetValue(key, out e)) { e = new Dictionary<string, object>(); e["first"] = Iso(DateTime.Now); launchers[key] = e; }
                    e["steam64"] = sid; e["ip"] = ip; e["name"] = Clean(Mj.S(b, "name", ""), 40); e["version"] = Clean(Mj.S(b, "version", ""), 20);
                    e["lang"] = Clean(Mj.S(b, "lang", ""), 8); e["state"] = Clean(Mj.S(b, "state", ""), 40); e["last"] = Iso(DateTime.Now);
                    // launcher 1.3.15: what stops PLAY on this PC, and the state of every server mod there
                    var blk = Clean(Mj.S(b, "block", ""), 300); var mds = Clean(Mj.S(b, "mods", ""), 600);
                    if (b.ContainsKey("block") || b.ContainsKey("mods"))
                    {
                        if (blk != Mj.S(e, "block", "") && blk.Length > 0) Log.W("Launcher[" + (Mj.S(e, "name", "").Length > 0 ? Mj.S(e, "name", "") : ip) + "]: can't play: " + blk + (mds.Length > 0 ? "  | mods: " + mds : ""));
                        e["block"] = blk; e["mods"] = mds;
                    }
                    launchersDirty = true;
                }
                return StatusFor(sid, ip);
            }
            if (path == "/redeem")
            {
                var r = new Dictionary<string, object>();
                if (!testOn) { r["ok"] = true; r["note"] = "test mode is off"; return r; }
                lock (gwLock)
                {
                    List<DateTime> f; if (!redeemFails.TryGetValue(ip, out f)) redeemFails[ip] = f = new List<DateTime>();
                    f.RemoveAll(x => (DateTime.UtcNow - x).TotalMinutes > 10);
                    if (f.Count >= 5) { r["ok"] = false; r["error"] = "locked"; return r; }
                    var given = Clean(Mj.S(b, "code", ""), 32).ToUpperInvariant();
                    if (testCode.Length == 0 || !SameText(given, testCode.ToUpperInvariant())) { f.Add(DateTime.UtcNow); r["ok"] = false; r["error"] = f.Count >= 5 ? "locked" : "wrong"; r["left"] = 5 - f.Count; return r; }
                    var sid = Clean(Mj.S(b, "steam64", ""), 20); if (!IsSteam64(sid)) sid = "";
                    var t = new Dictionary<string, object>();
                    t["steam64"] = sid; t["ip"] = ip; t["name"] = Clean(Mj.S(b, "name", ""), 40); t["since"] = Iso(DateTime.Now); t["until"] = Iso(DateTime.Now.AddHours(24));
                    testers.RemoveAll(x => (sid.Length > 0 && Mj.S(x, "steam64", "") == sid) || (sid.Length == 0 && Mj.S(x, "ip", "") == ip));
                    testers.Add(t); SaveTesters();
                }
                var aSid = Clean(Mj.S(b, "steam64", ""), 20); var aName = Clean(Mj.S(b, "name", ""), 40);
                OnMain(() => Audit("system", "النظام", "test-pass", aSid, aName, "", true, "دخل كود التجربة من " + ip));
                r["ok"] = true; r["until"] = Iso(DateTime.Now.AddHours(24));
                return r;
            }
            code = 404; var nf = new Dictionary<string, object>(); nf["error"] = "not found"; return nf;
        }

        // launcher 1.3.15 sends the useful part of a player's logs when his game closes, a start fails or Steam fails:
        // Admin\state\launcher-diag\<steam64 or ip>-<time>.txt (the newest 200 are kept)
        static DateTime ldiagQuiet = DateTime.MinValue; static int ldiagCount;
        static object LauncherDiag(string body, string ip)
        {
            var r = new Dictionary<string, object>();
            try
            {
                var now = DateTime.UtcNow;
                if (now > ldiagQuiet) { ldiagQuiet = now.AddMinutes(1); ldiagCount = 0; }
                if (++ldiagCount > 20 || body.Length > 200000) { r["ok"] = false; return r; }
                var b = Mj.Parse(body) as Dictionary<string, object>;
                if (b == null) { r["ok"] = false; return r; }
                var sid = Clean(Mj.S(b, "steam64", ""), 20); if (!IsSteam64(sid)) sid = "";
                var who = sid.Length > 0 ? sid : "ip-" + ip.Replace(':', '_').Replace('.', '_');
                var dir = Path.Combine(Root, "state", "launcher-diag");
                Directory.CreateDirectory(dir);
                var f = Path.Combine(dir, who + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt");
                var text = "name: " + Clean(Mj.S(b, "name", ""), 40) + "\r\nsteam64: " + sid + "\r\nip: " + ip + "\r\nlauncher: " + Clean(Mj.S(b, "version", ""), 20) + "\r\n" + Mj.S(b, "text", "");
                File.WriteAllText(f, text, new UTF8Encoding(false));
                foreach (var old in new DirectoryInfo(dir).GetFiles("*.txt").OrderByDescending(x => x.LastWriteTimeUtc).Skip(200)) { try { old.Delete(); } catch { } }
                Log.W("Launcher diag from " + (Mj.S(b, "name", "").Length > 0 ? Mj.S(b, "name", "") : ip) + ": " + Clean(Mj.S(b, "reason", ""), 120) + " -> state\\launcher-diag\\" + Path.GetFileName(f));
                r["ok"] = true;
            }
            catch (Exception e) { Log.W("Launcher diag: " + e.Message); r["ok"] = false; }
            return r;
        }

        static IEnumerable<object> ListOf(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v is IEnumerable && !(v is string) ? ((IEnumerable)v).Cast<object>() : Enumerable.Empty<object>(); }
        static bool SameText(string a, string b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0; for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static Dictionary<string, object> StatusFor(string steam64, string ip)
        {
            var d = new Dictionary<string, object>();
            d["online"] = true; d["players"] = gwPlayers; d["maxPlayers"] = 0; d["time"] = Iso(DateTime.Now);
            var t = new Dictionary<string, object>();
            t["enabled"] = testOn; t["message"] = testMsg; t["messageAr"] = testMsgAr;
            d["test"] = t; d["tester"] = testOn && (IsTester(steam64, ip) || admins.ContainsKey(steam64 ?? ""));
            // how many players of each people are in the world right now (the culture step of character creation shows it)
            var cu = new Dictionary<string, object>();
            lock (gwLock)
                foreach (var cid in onlinePub)
                {
                    Dictionary<string, object> k; if (!knownPub.TryGetValue(cid, out k)) continue;
                    var c = Mj.S(k, "culture", ""); if (c.Length == 0) continue;
                    object n; cu[c] = (cu.TryGetValue(c, out n) ? Convert.ToInt32(n) : 0) + 1;
                }
            d["cultures"] = cu;
            return d;
        }

        static bool IsTester(string steam64, string ip)
        {
            lock (gwLock)
                return testers.Any(x => DateTime.Now < ParseIso(Mj.S(x, "until", "")) &&
                    ((steam64 ?? "").Length > 0 && Mj.S(x, "steam64", "") == steam64 || (ip ?? "").Length > 0 && Mj.S(x, "ip", "") == ip));
        }
        static DateTime ParseIso(string s) { DateTime t; return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out t) ? t : DateTime.MinValue; }

        static void LoadTestMode()
        {
            try
            {
                var f = Path.Combine(Root, "test-mode.json");
                var st = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue;
                if (st != testStamp)
                {
                    testStamp = st;
                    var d = ReadJson(f);
                    var was = testOn;
                    testCode = Mj.S(d, "code", ""); testMsg = Mj.S(d, "message", ""); testMsgAr = Mj.S(d, "messageAr", "");
                    testOn = Mj.B(d, "enabled", false) && testCode.Length > 0;
                    if (was != testOn) Log.W("Gateway: test mode " + (testOn ? "ON" : "off"));
                }
                LoadTesters();
            }
            catch (Exception e) { Log.W("Gateway test-mode: " + e.Message); }
        }
        static void LoadTesters()
        {
            var f = Path.Combine(Root, "testers.json");
            var st = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue;
            if (st == testersStamp) return;
            testersStamp = st;
            var l = ListOf(ReadJson(f), "testers").OfType<Dictionary<string, object>>().ToList();
            lock (gwLock) testers = l;
        }
        static void SaveTesters()
        {
            var d = new Dictionary<string, object>();
            d["testers"] = testers.Where(x => DateTime.Now < ParseIso(Mj.S(x, "until", ""))).Cast<object>().ToList();
            WriteJson(Path.Combine(Root, "testers.json"), d);
            testersStamp = File.GetLastWriteTimeUtc(Path.Combine(Root, "testers.json"));
        }
        static void LoadLaunchers()
        {
            foreach (var x in ListOf(ReadJson(Path.Combine(StateDir, "launchers.json")), "launchers").OfType<Dictionary<string, object>>())
            {
                var k = Mj.S(x, "steam64", ""); if (k.Length == 0) k = "ip:" + Mj.S(x, "ip", "");
                lock (gwLock) launchers[k] = x;
            }
        }
        static void SaveLaunchers(bool force)
        {
            if (!launchersDirty && !force) return;
            if (!force && (DateTime.UtcNow - launchersSaved).TotalSeconds < 10) return;
            launchersSaved = DateTime.UtcNow;
            List<object> l;
            lock (gwLock)
            {
                launchersDirty = false;
                // keep 30 days, newest first
                foreach (var k in launchers.Where(kv => (DateTime.Now - ParseIso(Mj.S(kv.Value, "last", ""))).TotalDays > 30).Select(kv => kv.Key).ToList()) launchers.Remove(k);
                l = launchers.Values.OrderByDescending(x => Mj.S(x, "last", "")).Select(x => (object)new Dictionary<string, object>(x)).ToList();
            }
            var d = new Dictionary<string, object>(); d["updated"] = Iso(DateTime.Now); d["launchers"] = l;
            WriteJson(Path.Combine(StateDir, "launchers.json"), d);
        }

        // someone joined while the server is in test mode
        static void TestGate(string cid, string ip, string name)
        {
            if (!testOn || admins.ContainsKey(cid) || IsTester(Slots.ShortId(cid), ip)) return;
            bool ok; var why = testMsgAr.Length > 0 ? testMsgAr : "السيرفر في وضع تجربة للإداريين والمختبرين بس. ادخل كود التجربة من اللانشر.";
            Kick(cid, why, out ok);
            Audit("system", "النظام", "test-kick", cid, name, "", ok, "اتطرد لأن السيرفر في وضع تجربة (" + ip + ")");
        }

        // ---------------------------------------------------------------- performance probes (server and players)
        //  Measures the campaign's periodic ticks and any frame that takes over 0.75 s, and writes them to aurelion.log
        //  ("Perf: ..."). Used to find the short freezes players see every minute or so.
        static readonly System.Diagnostics.Stopwatch perfFrameSw = new System.Diagnostics.Stopwatch();
        static int perfLogged; static DateTime perfWindow = DateTime.UtcNow;
        static void PerfSetup()
        {
            try
            {
                var t = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignPeriodicEventManager");
                var pre = new HarmonyMethod(typeof(AdminHost).GetMethod("PerfPrefix", BindingFlags.Static | BindingFlags.Public));
                var post = new HarmonyMethod(typeof(AdminHost).GetMethod("PerfPostfix", BindingFlags.Static | BindingFlags.Public));
                int n = 0;
                if (t != null)
                    foreach (var name in new[] { "PeriodicDailyTick", "PeriodicHourlyTick", "PeriodicQuarterDailyTick", "TickPeriodicEvents" })
                    {
                        var m = AccessTools.Method(t, name);
                        if (m != null) { harmony.Patch(m, pre, post); n++; }
                    }
                Log.W("Perf: probes on " + n + " campaign tick methods (logs ticks > 0.25 s and frames > 0.75 s)");
            }
            catch (Exception e) { Log.W("Perf setup: " + (e.InnerException ?? e).Message); }
        }
        public static void PerfPrefix(out long __state) { __state = System.Diagnostics.Stopwatch.GetTimestamp(); }
        public static void PerfPostfix(long __state, MethodBase __originalMethod)
        {
            try
            {
                var ms = (System.Diagnostics.Stopwatch.GetTimestamp() - __state) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (ms >= 250) PerfLog(__originalMethod.Name + " took " + ms.ToString("0") + " ms");
            }
            catch { }
        }
        static void PerfFrame()
        {
            try
            {
                if (perfFrameSw.IsRunning)
                {
                    var ms = perfFrameSw.Elapsed.TotalMilliseconds;
                    if (ms >= 750) PerfLog("frame stall " + ms.ToString("0") + " ms");
                    frameAvg = frameAvg <= 0 ? ms : frameAvg * 0.98 + Math.Min(ms, 2000) * 0.02;
                }
                perfFrameSw.Reset(); perfFrameSw.Start();
            }
            catch { }
        }
        static void PerfLog(string what)
        {
            if ((DateTime.UtcNow - perfWindow).TotalMinutes >= 10) { perfWindow = DateTime.UtcNow; perfLogged = 0; }
            if (++perfLogged > 200) return;
            string date = "";
            try { if (InCampaign()) { var ct = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignTime"); date = Str(Get(ct, "Now")); } } catch { }
            Log.W("Perf: " + what + (date.Length > 0 ? "  @ " + date : "") + (isServer ? "  [server]" : "  [player]"));
        }

        // ---------------------------------------------------------------- time: always running at normal speed
        //  Coop (v0.1.7) lets every player pause / fast-forward, pauses when nobody is connected and when all players sit in towns.
        //  Owner's rule (2026-11-07): the campaign clock never stops and runs at 1x, with or without players.
        //   - TimeHandler.Handle_NetworkRequestTimeSpeedChange  → ignored (players can't change time)
        //   - DisconnectedPlayersServerHandler.PlayersConnectedPolicy → always "allowed"; PauseWhenNoPlayersConnected → skipped
        //   - every 4 s: if the campaign isn't playing, ask Coop for Play_1x (Coop's own catch-up protection still applies)
        //  Switch off: admin-config.json  "time": { "always": false }
        static bool timePatched; static int timeBlocked, timeFixes; static string lastTimeMode = ""; static DateTime timeQuietUntil = DateTime.MinValue;
        public static bool TimeRequestPrefix() { if (!cfg.AlwaysTime) return true; timeBlocked++; return false; }
        public static void TimeAllowPostfix(ref bool __result) { if (cfg.AlwaysTime) __result = true; }
        public static bool TimeSkipPrefix() { return !cfg.AlwaysTime; }
        // Coop pauses the clock by itself while a joining player catches up (OverloadedPeerManager.PauseTime/ResumeTime).
        // Our 4-second "keep it playing" loop must not undo that pause, otherwise the joiner's replay queue fills up (100000) and the join is aborted.
        static DateTime catchUpPauseSince = DateTime.MinValue;
        public static void CatchUpPausePrefix() { catchUpPauseSince = DateTime.UtcNow; }
        public static void CatchUpResumePrefix() { catchUpPauseSince = DateTime.MinValue; }
        static bool CatchUpPaused() { return joinLease != null || (catchUpPauseSince != DateTime.MinValue && (DateTime.UtcNow - catchUpPauseSince).TotalMinutes < 20); }

        // Join hold (v10, 2026-11-13). Root cause of "JoinReplayQueueLimit":
        //   Coop only pauses for peers that already finished loading (OverloadedPeerManager.GetLivePeersAboveThreshold skips IsLoading).
        //   A joiner is "loading" from the save transfer until its replay is applied (~1.5 min with our campaign), so the clock kept running,
        //   MoreNations produced ~1000 sync packets/s, and the joiner's catch-up queue passed 100000 before it could enter → join aborted.
        //   Fix: while ANY peer is in TransferSave/Loading we hold a Coop automatic-pause lease (same mechanism Coop uses itself),
        //   and release it the moment nobody is loading. Safety: never hold longer than 12 minutes in one go.
        static object joinLease; static DateTime joinHoldSince = DateTime.MinValue, joinNextCheck = DateTime.MinValue, joinLogQuiet = DateTime.MinValue;
        static FieldInfo opmConns, opmTime; static int joinHolds, joinLoading; static bool joinCapped;
        public static void JoinHoldPostfix(object __instance)
        {
            var now = DateTime.UtcNow;
            if (now < joinNextCheck) return;
            joinNextCheck = now.AddMilliseconds(250);
            try
            {
                if (opmConns == null) { opmConns = AccessTools.Field(__instance.GetType(), "connectionCollection"); opmTime = AccessTools.Field(__instance.GetType(), "timeControlInterface"); }
                var conns = opmConns == null ? null : opmConns.GetValue(__instance) as IEnumerable;
                int loading = 0;
                if (conns != null)
                    foreach (var c in conns)
                    {
                        var st = Get(c, "State");
                        var il = st == null ? null : Get(st, "IsLoading");
                        if (il is bool && (bool)il) loading++;
                    }
                joinLoading = loading;
                if (JoinSync.HoldOff) { JoinRelease(now, "hold switched off (joinhold-never.txt)"); return; }
                // v12: the world keeps running while a player joins (JoinSync replays the queue fast);
                // time is held only as a last resort, at most 10 s per joining player (JoinSync.WantHold)
                if (loading == 0) joinCapped = false;
                if (!JoinSync.WantHold) { JoinRelease(now, loading == 0 ? "all players finished loading" : "replay caught up / hold budget used"); return; }
                if (joinLease != null)
                {
                    if ((now - joinHoldSince).TotalMinutes >= 12) { joinCapped = true; JoinRelease(now, "safety limit 12 min (a player is stuck loading)"); }
                    return;
                }
                if (joinCapped) return;   // same stuck join: don't freeze the world again until loading clears
                var tci = opmTime == null ? null : opmTime.GetValue(__instance);
                var acq = tci == null ? null : tci.GetType().GetMethod("ServerAcquireAutomaticPause", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (acq == null) { if (now >= joinLogQuiet) { Log.W("AdminTime: join hold NOT AVAILABLE (ServerAcquireAutomaticPause missing)"); joinLogQuiet = now.AddMinutes(10); } return; }
                joinLease = acq.Invoke(tci, null);
                if (joinLease == null) return;
                joinHoldSince = now; joinHolds++;
                Log.W("AdminTime: campaign time held while " + loading + " player(s) load into the campaign (join #" + joinHolds + ")");
            }
            catch (Exception e) { if (now >= joinLogQuiet) { Log.W("AdminTime join hold: " + (e.InnerException ?? e).Message); joinLogQuiet = now.AddMinutes(10); } }
        }
        static void JoinRelease(DateTime now, string why)
        {
            if (joinLease == null) return;
            var lease = joinLease; bool ok = false;
            try
            {
                MethodInfo rel = null;
                foreach (var it in lease.GetType().GetInterfaces()) { rel = it.GetMethod("TryRelease"); if (rel != null) break; }
                if (rel == null) rel = lease.GetType().GetMethod("TryRelease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var r = rel == null ? null : rel.Invoke(lease, null);
                ok = r is bool && (bool)r;
            }
            catch (Exception e) { Log.W("AdminTime join release: " + (e.InnerException ?? e).Message); }
            if (!ok) return;   // try again on the next check
            joinLease = null;
            Log.W("AdminTime: campaign time released after " + (now - joinHoldSince).TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + "s join hold (" + why + ")");
        }

        static void TimeSetup()
        {
            if (timePatched || harmony == null) return;
            timePatched = true;
            var st = BindingFlags.Static | BindingFlags.Public;
            try
            {
                var th = AccessTools.TypeByName("Coop.Core.Server.Services.Time.Handlers.TimeHandler");
                var req = th == null ? null : AccessTools.Method(th, "Handle_NetworkRequestTimeSpeedChange");
                if (req != null) harmony.Patch(req, new HarmonyMethod(typeof(AdminHost).GetMethod("TimeRequestPrefix", st)));
                var dh = AccessTools.TypeByName("Coop.Core.Server.Services.Players.Handlers.DisconnectedPlayersServerHandler");
                var pol = dh == null ? null : AccessTools.Method(dh, "PlayersConnectedPolicy");
                if (pol != null && pol.ReturnType == typeof(bool)) harmony.Patch(pol, null, new HarmonyMethod(typeof(AdminHost).GetMethod("TimeAllowPostfix", st)));
                var pw = dh == null ? null : AccessTools.Method(dh, "PauseWhenNoPlayersConnected");
                if (pw != null) harmony.Patch(pw, new HarmonyMethod(typeof(AdminHost).GetMethod("TimeSkipPrefix", st)));
                var opm = AccessTools.TypeByName("Coop.Core.Server.Services.Time.OverloadedPeerManager");
                var opPause = opm == null ? null : AccessTools.Method(opm, "PauseTime");
                var opResume = opm == null ? null : AccessTools.Method(opm, "ResumeTime");
                if (opPause != null) harmony.Patch(opPause, new HarmonyMethod(typeof(AdminHost).GetMethod("CatchUpPausePrefix", st)));
                if (opResume != null) harmony.Patch(opResume, new HarmonyMethod(typeof(AdminHost).GetMethod("CatchUpResumePrefix", st)));
                Log.W("AdminTime: join catch-up pause is " + (opPause != null && opResume != null ? "respected" : "NOT FOUND"));
                MethodInfo opCheck = null;
                if (opm != null) foreach (var m in opm.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    if (m.Name == "CheckForOverloadedPeers" && m.GetParameters().Length == 1) opCheck = m;
                if (opCheck != null) harmony.Patch(opCheck, null, new HarmonyMethod(typeof(AdminHost).GetMethod("JoinHoldPostfix", st)));
                Log.W("AdminTime: join hold (pause while a player loads) is " + (opCheck != null ? "ON" : "NOT FOUND"));
                JoinSync.Setup(harmony);
                Log.W("AdminTime: player time requests " + (req != null ? "blocked" : "NOT FOUND") + ", no-players pause " + (pol != null && pw != null ? "off" : "NOT FOUND") + " (always=" + cfg.AlwaysTime + ")");
            }
            catch (Exception e) { Log.W("AdminTime setup: " + (e.InnerException ?? e).Message); }
        }

        static string CampaignMode()
        {
            var ct = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Campaign");
            var c = Get(ct, "Current");
            return c == null ? "" : Str(Get(c, "TimeControlMode"));
        }

        static void TimeKeep()
        {
            TimeSetup();
            if (!cfg.AlwaysTime || dispatcher == null) return;
            if (CatchUpPaused()) return;   // a joining player is catching up: Coop holds the clock on purpose
            var mode = CampaignMode();
            if (mode.Length == 0) return;
            if (mode != lastTimeMode) { Log.W("AdminTime: campaign mode " + (lastTimeMode.Length == 0 ? "" : lastTimeMode + " → ") + mode + (timeBlocked > 0 ? "  (player requests ignored so far: " + timeBlocked + ")" : "")); lastTimeMode = mode; }
            if (mode.IndexOf("Play", StringComparison.OrdinalIgnoreCase) >= 0 && mode.IndexOf("FastForward", StringComparison.OrdinalIgnoreCase) < 0) return;
            bool ok; var r = Run("coop.debug.set_time_mode", new List<string> { "Play_1x" }, out ok);
            timeFixes++;
            if (DateTime.UtcNow >= timeQuietUntil) { Log.W("AdminTime: " + mode + " → Play_1x: " + r); timeQuietUntil = DateTime.UtcNow.AddMinutes(5); }
        }

        // ---------------------------------------------------------------- work that must run on the game thread
        static readonly Queue<Action> mainQueue = new Queue<Action>();
        static void OnMain(Action a) { lock (mainQueue) mainQueue.Enqueue(a); }
        static void RunMainQueue()
        {
            for (int i = 0; i < 20; i++)
            {
                Action a;
                lock (mainQueue) { if (mainQueue.Count == 0) return; a = mainQueue.Dequeue(); }
                try { a(); } catch (Exception e) { Log.W("AdminHost main-thread job: " + (e.InnerException ?? e)); }
            }
        }

        // ---------------------------------------------------------------- troops of a chosen type / items in the bag
        static object ObjectById(string typeName, string id)
        {
            try
            {
                var t = AccessTools.TypeByName(typeName); if (t == null || string.IsNullOrEmpty(id)) return null;
                var mgrType = AccessTools.TypeByName("TaleWorlds.ObjectSystem.MBObjectManager");
                var mgr = Get(mgrType, "Instance");
                var gm = mgrType.GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(m => m.Name == "GetObject" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));
                return gm == null ? null : gm.MakeGenericMethod(t).Invoke(mgr, new object[] { id });
            }
            catch { return null; }
        }
        static object PartyOf(Dictionary<string, object> p)
        {
            var hero = FindHero(Mj.S(p, "heroId", ""), null);
            var party = Get(hero, "PartyBelongedTo");
            if (party != null) return party;
            var mpType = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Party.MobileParty");
            var pid = Mj.S(p, "partyId", "");
            return pid.Length == 0 ? null : (CoopObject(mpType, pid) ?? Scan(Get(mpType, "All") as IEnumerable, pid));
        }

        static string TroopSet(Dictionary<string, object> p, string charId, int delta, out bool ok)
        {
            ok = false;
            var ch = ObjectById("TaleWorlds.CampaignSystem.CharacterObject", charId);
            if (ch == null) return "نوع الجندي ده مش موجود: " + charId;
            if (Get(ch, "IsHero") is bool && (bool)Get(ch, "IsHero")) return "ده بطل مش جندي";
            var party = PartyOf(p); var roster = Get(party, "MemberRoster");
            if (roster == null) return "مش لاقي جيشه";
            int cur = 0, wounded = 0, xp = 0;
            var m = roster.GetType().GetMethods(All).FirstOrDefault(x => x.Name == "GetTroopRoster" && x.GetParameters().Length == 0);
            var list = m == null ? null : m.Invoke(roster, null) as IEnumerable;
            if (list != null)
                foreach (var el in list)
                {
                    var c = Get(el, "Character");
                    if (c == null || Str(Get(c, "StringId")) != charId) continue;
                    cur = (int)Num(Get(el, "Number")); wounded = (int)Num(Get(el, "WoundedNumber")); xp = (int)Num(Get(el, "Xp"));
                }
            var n = Math.Max(0, Math.Min(5000, cur + delta));
            if (n == cur) { ok = true; return "مفيش تغيير (" + cur + ")"; }
            var pid = Str(Get(party, "StringId")); if (pid.Length == 0) pid = Mj.S(p, "partyId", "");
            var r = Run("coop.debug.mobile_party.set_troop_state", new List<string> { pid, charId, n > 0 ? "true" : "false", Inv(n), Inv(Math.Min(wounded, n)), Inv(n > 0 ? xp : 0) }, out ok);
            return (ok ? "✓ " : "") + Str(Get(ch, "Name")) + ": " + cur + " ← " + n + (ok ? "" : "  " + r);
        }

        static string ItemSet(Dictionary<string, object> p, string itemId, int delta, out bool ok)
        {
            ok = false;
            var item = ObjectById("TaleWorlds.Core.ItemObject", itemId);
            if (item == null) return "الحاجة دي مش موجودة: " + itemId;
            var party = PartyOf(p); var roster = Get(party, "ItemRoster");
            if (roster == null) return "مش لاقي شنطته";
            var it = item.GetType();
            var num = roster.GetType().GetMethods(All).FirstOrDefault(x => x.Name == "GetItemNumber" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType.IsAssignableFrom(it));
            int cur = num == null ? 0 : Convert.ToInt32(num.Invoke(roster, new[] { item }));
            if (delta < 0) delta = Math.Max(delta, -cur);
            if (delta == 0) { ok = true; return "مفيش منها في الشنطة"; }
            var add = roster.GetType().GetMethods(All).FirstOrDefault(x => x.Name == "AddToCounts" && x.GetParameters().Length == 2 && x.GetParameters()[0].ParameterType.IsAssignableFrom(it) && x.GetParameters()[1].ParameterType == typeof(int));
            if (add == null) return "مش قادر أضيف للشنطة (AddToCounts)";
            add.Invoke(roster, new object[] { item, delta });   // Coop's ItemRosterPatch sends this to every client
            ok = true;
            return "✓ " + Str(Get(item, "Name")) + ": " + cur + " ← " + (cur + delta);
        }

        // ---------------------------------------------------------------- troops / moving
        static string ClearTroops(string heroId, string partyId, out bool ok)
        {
            ok = false;
            var hero = FindHero(heroId, null); var party = Get(hero, "PartyBelongedTo");
            var roster = Get(party, "MemberRoster");
            if (roster == null) return "مش لاقي جيشه";
            var m = roster.GetType().GetMethods(All).FirstOrDefault(x => x.Name == "GetTroopRoster" && x.GetParameters().Length == 0);
            var list = m == null ? null : m.Invoke(roster, null) as IEnumerable;
            if (list == null) return "مش قادر أقرا الجنود";
            int n = 0, fail = 0; string last = "";
            foreach (var el in list.Cast<object>().ToList())
            {
                var ch = Get(el, "Character");
                if (ch == null || (Get(ch, "IsHero") is bool && (bool)Get(ch, "IsHero"))) continue;
                bool k; last = Run("coop.debug.mobile_party.set_troop_state", new List<string> { partyId, Str(Get(ch, "StringId")), "false", "0", "0", "0" }, out k);
                if (k) n++; else fail++;
            }
            ok = fail == 0;
            return (n > 0 ? "✓ اتشال " + n + " نوع جنود" : "") + (fail > 0 ? "  ✗ " + fail + " فشلوا: " + last : "") + (n == 0 && fail == 0 ? "مفيش جنود" : "");
        }

        static bool PartyPos(object party, out double x, out double y)
        {
            x = y = 0;
            foreach (var pn in new[] { "Position2D", "Position", "VisualPosition2DWithoutError" })
            {
                var pos = Get(party, pn); if (pos == null) continue;
                var v = Get(pos, "ToVec2") ?? pos;
                var mx = pos.GetType().GetMethod("ToVec2", Type.EmptyTypes); if (mx != null) try { v = mx.Invoke(pos, null); } catch { }
                var ox = Get(v, "x") ?? Get(v, "X"); var oy = Get(v, "y") ?? Get(v, "Y");
                if (ox != null && oy != null) { x = Num(ox); y = Num(oy); return true; }
            }
            return false;
        }
        static string MoveNextTo(string fromParty, string toParty, out bool ok)
        {
            ok = false;
            var mpType = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Party.MobileParty");
            var to = CoopObject(mpType, toParty) ?? Scan(Get(mpType, "All") as IEnumerable, toParty);
            double x, y;
            if (to == null || !PartyPos(to, out x, out y)) return "مش عارف أجيب مكان الجيش";
            return Run("coop.debug.mobile_party.restore_position", new List<string> { fromParty, (x + 0.6).ToString("0.###", CultureInfo.InvariantCulture), y.ToString("0.###", CultureInfo.InvariantCulture), "true" }, out ok);
        }

        static string ServerBan(string target, string tname, string reason, string by, double hours)
        {
            var f = Path.Combine(Root, "bans.json");
            var root = ReadJson(f); object lo;
            var list = root.TryGetValue("bans", out lo) && lo is IEnumerable ? ((IEnumerable)lo).Cast<object>().Where(x => !(x is Dictionary<string, object>) || Mj.S((Dictionary<string, object>)x, "controllerId", "") != target).ToList() : new List<object>();
            var d = new Dictionary<string, object>();
            d["controllerId"] = target; d["name"] = tname; d["reason"] = reason; d["by"] = by; d["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            if (hours > 0) d["until"] = DateTime.Now.AddHours(hours).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            list.Add(d);
            var r = new Dictionary<string, object>(); r["bans"] = list;
            WriteJson(f, r);
            SyncBans(true);
            return hours > 0 ? "✓ اتحظر " + Inv(hours) + " ساعة واتطرد" : "✓ اتحظر واتطرد";
        }
        static string ServerUnban(string target)
        {
            var f = Path.Combine(Root, "bans.json");
            var root = ReadJson(f); object lo;
            var list = root.TryGetValue("bans", out lo) && lo is IEnumerable ? ((IEnumerable)lo).Cast<object>().ToList() : new List<object>();
            var before = list.Count;
            list = list.Where(x => !(x is Dictionary<string, object>) || Mj.S((Dictionary<string, object>)x, "controllerId", "") != target).ToList();
            if (list.Count == before) return "الرقم ده مش محظور";
            var r = new Dictionary<string, object>(); r["bans"] = list;
            WriteJson(f, r);
            SyncBans(true);
            return "✓ اتفك الحظر";
        }

        // ==================================================================== in-game menu channel
        //  menu → server : chat text "!ui <verb> ..."  (never shown to anyone)
        //  server → menu : system message "\u0001AUR|<kind>|<json>"  (the menu hides it from the chat)
        public const string UiMarker = "\u0001AUR|";
        static readonly Dictionary<string, object> pendingUi = new Dictionary<string, object>();

        static void UiSend(object peer, string cid, string kind, object data)
        {
            if (sysMsg == null || chatHandler == null || peer == null) return;
            try { sysMsg.Invoke(chatHandler, new object[] { peer, cid, UiMarker + kind + "|" + Jw.Write(data) }); }
            catch (Exception e) { Log.W("AdminUi send: " + (e.InnerException ?? e).Message); }
        }

        static Dictionary<string, object> UiPlayer(Dictionary<string, object> x, HashSet<string> perms)
        {
            var d = new Dictionary<string, object>(x);
            if (!perms.Contains("ban")) { d.Remove("ip"); d.Remove("port"); }
            var cid = Mj.S(x, "controllerId", "");
            d["warnings"] = Warnings(cid).Count;
            DateTime mu; d["muted"] = IsMuted(cid, out mu) ? (mu.Year > 9000 ? "دايم" : mu.ToString("HH:mm", CultureInfo.InvariantCulture)) : "";
            d["isAdmin"] = admins.ContainsKey(cid);
            var nl = Notes(cid); d["notes"] = nl.Count;
            if (nl.Count > 0) { var last = nl[nl.Count - 1] as Dictionary<string, object>; if (last != null) d["note"] = Mj.S(last, "text", "") + "  — " + Mj.S(last, "by", "") + " " + Mj.S(last, "time", ""); }
            Online on; if (online.TryGetValue(cid, out on)) d["onlineMin"] = Math.Round((DateTime.UtcNow - on.Since).TotalMinutes);
            return d;
        }

        static void UiPlayers(object peer, string cid)
        {
            var perms = PermsOf(cid);
            var d = new Dictionary<string, object>();
            d["players"] = OnlineSorted().Select(x => (object)UiPlayer(x, perms)).ToList();
            UiSend(peer, cid, "players", d);
        }

        static void UiHello(object peer, string cid, bool lite)
        {
            Dictionary<string, object> a; admins.TryGetValue(cid, out a);
            var me = new Dictionary<string, object>();
            me["name"] = AdminName(cid); me["cid"] = cid; me["level"] = a == null ? "" : Mj.S(a, "level", "observer"); me["perms"] = PermsOf(cid).Cast<object>().ToList();
            var w = ReadJson(Path.Combine(StateDir, "world.json"));
            var d = new Dictionary<string, object>();
            d["me"] = me;
            object so, ko;
            d["settlements"] = lite ? new List<object>() : w.TryGetValue("settlements", out so) && so is IEnumerable ? ((IEnumerable)so).OfType<Dictionary<string, object>>().Where(x => Mj.S(x, "type", "") != "village").Cast<object>().ToList() : new List<object>();
            d["kingdoms"] = w.TryGetValue("kingdoms", out ko) ? ko : new List<object>();
            UiSend(peer, cid, "hello", d);
            UiPlayers(peer, cid);
        }

        static void UiRequest(object peer, string cid, string rest)
        {
            var tk = Tokens(rest);
            var verb = tk.Count > 0 ? tk[0].ToLowerInvariant() : "hello";
            var perms = PermsOf(cid);
            switch (verb)
            {
                case "hello": UiHello(peer, cid, tk.Count > 1 && tk[1] == "lite"); break;
                case "world":
                    {
                        // fallback when the admin's own campaign can't be read: send every settlement in small parts
                        var w = ReadJson(Path.Combine(StateDir, "world.json")); object so;
                        var all = w.TryGetValue("settlements", out so) && so is IEnumerable ? ((IEnumerable)so).OfType<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
                        const int part = 60; int parts = Math.Max(1, (all.Count + part - 1) / part);
                        for (int i = 0; i < parts; i++)
                        {
                            var d = new Dictionary<string, object>(); d["part"] = i; d["parts"] = parts;
                            d["items"] = all.Skip(i * part).Take(part).Select(x => (object)(Mj.S(x, "id", "") + "\t" + Mj.S(x, "type", "") + "\t" + Mj.S(x, "name", "") + "\t" + Mj.S(x, "owner", "") + "\t" + Mj.S(x, "kingdom", "") + "\t" + Mj.S(x, "kingdomId", ""))).ToList();
                            UiSend(peer, cid, "world", d);
                        }
                        break;
                    }
                case "players": UiPlayers(peer, cid); break;
                case "alerts": UiAlerts(peer, cid); break;
                case "health": UiHealth(peer, cid); break;
                case "do": ChatCommand(peer, cid, string.Join(" ", tk.Skip(1).Select(x => x.IndexOf(' ') >= 0 ? "\"" + x + "\"" : x)), true); break;
                case "bans":
                    {
                        if (!perms.Contains("ban")) { UiSend(peer, cid, "bans", new Dictionary<string, object>()); break; }
                        var root = ReadJson(Path.Combine(Root, "bans.json")); object lo;
                        var d = new Dictionary<string, object>(); d["bans"] = root.TryGetValue("bans", out lo) ? lo : new List<object>();
                        UiSend(peer, cid, "bans", d); break;
                    }
                case "log":
                    {
                        var lines = new List<object>();
                        try
                        {
                            var f = Path.Combine(Root, "audit.jsonl");
                            if (File.Exists(f))
                                foreach (var l in File.ReadAllLines(f, Encoding.UTF8).Reverse().Where(x => x.Trim().Length > 0).Take(80))
                                {
                                    var h = Mj.Parse(l) as Dictionary<string, object>; if (h == null) continue;
                                    var s = new Dictionary<string, object>();
                                    foreach (var k in new[] { "time", "byName", "action", "target", "targetName", "reason", "output", "ok" }) { object v; if (h.TryGetValue(k, out v)) s[k] = v; }
                                    lines.Add(s);
                                }
                        }
                        catch { }
                        var d = new Dictionary<string, object>(); d["lines"] = lines;
                        UiSend(peer, cid, "log", d); break;
                    }
            }
        }

        // ==================================================================== v9 helpers
        static DateTime nextSched = DateTime.MinValue, serverSince = DateTime.UtcNow;
        static double frameAvg;

        static void ReplyU(object peer, string cid, bool ui, bool ok, string text, bool canUndo)
        {
            if (!ui) { Say(peer, cid, text + (canUndo ? "   (اكتب !undo عشان ترجّعه)" : "")); return; }
            var d = new Dictionary<string, object>(); d["ok"] = ok; d["text"] = text; d["undo"] = canUndo;
            UiSend(peer, cid, "result", d);
        }

        // ---- undo: the inverse command of each admin's last change
        static readonly Dictionary<string, string[]> lastUndo = new Dictionary<string, string[]>();
        static void SetUndo(string cid, string line, string label) { if (!string.IsNullOrEmpty(line)) lastUndo[cid ?? ""] = new[] { line, label ?? line }; }

        // ---- jobs that run a few seconds later on the game thread
        static readonly List<KeyValuePair<DateTime, Action>> later = new List<KeyValuePair<DateTime, Action>>();
        static void Later(double seconds, Action a) { lock (later) later.Add(new KeyValuePair<DateTime, Action>(DateTime.UtcNow.AddSeconds(seconds), a)); }
        static void RunLater()
        {
            List<Action> due = null; var now = DateTime.UtcNow;
            lock (later)
            {
                if (later.Count == 0) return;
                for (int i = later.Count - 1; i >= 0; i--)
                    if (later[i].Key <= now) { if (due == null) due = new List<Action>(); due.Add(later[i].Value); later.RemoveAt(i); }
            }
            if (due != null) foreach (var a in due) { try { a(); } catch (Exception e) { Log.W("AdminHost later-job: " + (e.InnerException ?? e)); } }
        }

        // ---- factions in the live campaign (all by reflection)
        static Type tClan, tKingdom, tFM, tPeace, tWar, tIFaction;
        static void FacTypes()
        {
            if (tClan != null) return;
            tClan = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Clan"); tKingdom = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Kingdom");
            tFM = AccessTools.TypeByName("TaleWorlds.CampaignSystem.FactionManager"); tIFaction = AccessTools.TypeByName("TaleWorlds.CampaignSystem.IFaction");
            tPeace = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Actions.MakePeaceAction"); tWar = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Actions.DeclareWarAction");
        }
        static object FacById(string id)
        {
            FacTypes(); if (string.IsNullOrEmpty(id)) return null;
            foreach (var t in new[] { tKingdom, tClan })
            {
                var all = Get(t, "All") as IEnumerable; if (all == null) continue;
                foreach (var f in all) if (Str(Get(f, "StringId")) == id) return f;
            }
            return null;
        }
        static List<object> LiveKingdoms()
        {
            FacTypes(); var r = new List<object>(); var all = Get(tKingdom, "All") as IEnumerable;
            if (all != null) foreach (var k in all) { var el = Get(k, "IsEliminated"); if (!(el is bool && (bool)el)) r.Add(k); }
            return r;
        }
        static bool B0(object o, string n) { var v = Get(o, n); return v is bool && (bool)v; }
        // independent clans the player's clan could be at war with (no bandits, no clans inside a kingdom: their kingdom covers them)
        static List<object> FreeClans(object self)
        {
            FacTypes(); var r = new List<object>(); var all = Get(tClan, "All") as IEnumerable;
            if (all != null) foreach (var c in all) if (c != self && Get(c, "Kingdom") == null && !B0(c, "IsBanditFaction") && !B0(c, "IsEliminated")) r.Add(c);
            return r;
        }
        static MethodInfo atWarM;
        static bool AtWar(object a, object b)
        {
            FacTypes();
            if (atWarM == null) atWarM = tFM.GetMethod("IsAtWarAgainstFaction", BindingFlags.Static | BindingFlags.Public);
            try { var v = atWarM.Invoke(null, new[] { a, b }); return v is bool && (bool)v; } catch { return false; }
        }
        static List<object> Enemies(object clan)
        {
            var r = new List<object>();
            foreach (var k in LiveKingdoms()) if (AtWar(clan, k)) r.Add(k);
            foreach (var c in FreeClans(clan)) if (AtWar(clan, c)) r.Add(c);
            return r;
        }
        // war on/off between two factions: Coop's own command first (it replicates to every player), the game's action if that refused
        static bool SetWar(object a, object b, bool war, string aId, string bId, string actor, out string err)
        {
            err = "";
            if (AtWar(a, b) == war) return true;
            bool ok;
            var args = new List<string> { aId, bId }; if (actor.Length > 0) args.Add(actor);
            string r;
            if (war)
            {
                r = "";
                foreach (var cause in new[] { "Default", "CausedByKingdomDecision", "CausedByPlayerHostility" })
                {
                    var a2 = new List<string> { aId, bId, cause }; if (actor.Length > 0) a2.Add(actor);
                    r = Run("coop.debug.kingdom.declare_war", a2, out ok); if (ok) break;
                }
            }
            else r = Run("coop.debug.kingdom.make_peace", args, out ok);
            if (AtWar(a, b) == war) return true;
            try
            {
                if (war) tWar.GetMethod("ApplyByDefault", BindingFlags.Static | BindingFlags.Public).Invoke(null, new[] { a, b });
                else tPeace.GetMethods(BindingFlags.Static | BindingFlags.Public).First(m => m.Name == "Apply" && m.GetParameters().Length == 2).Invoke(null, new[] { a, b });
            }
            catch (Exception e) { err = (e.InnerException ?? e).Message; }
            if (AtWar(a, b) == war) return true;
            if (err.Length == 0) err = r;
            return false;
        }

        // keep = peace with everybody | war = war with the old kingdom only | allwar = war with every kingdom | bare = peace with everybody
        // pass 0 runs right away, then again after 3 s, 10 s and 30 s (Coop replicates the leave and its wars a moment later);
        // the admin gets the real end state.
        static readonly double[] LeavePasses = { 0, 3, 10, 30 };
        static void LeaveFix(object peer, string cid, bool ui, string by, string target, string tname, string clanId, string oldKid, string mode, int pass)
        {
            Action job = () =>
            {
                var clan = FacById(clanId); if (clan == null) { Log.W("LeaveFix: clan " + clanId + " not found"); return; }
                int fixedN = 0; var failed = new List<string>();
                foreach (var k in LiveKingdoms())
                {
                    var kid = Str(Get(k, "StringId"));
                    bool want = mode == "allwar" || (mode == "war" && kid == oldKid);
                    if (AtWar(clan, k) == want) continue;
                    string err; if (SetWar(clan, k, want, clanId, kid, target, out err)) fixedN++; else failed.Add(Str(Get(k, "Name")) + (err.Length > 0 ? " (" + Cut(err, 60) + ")" : ""));
                }
                foreach (var c in FreeClans(clan))
                {
                    if (!AtWar(clan, c) || mode == "allwar") continue;   // only peace with independent clans; allwar is about kingdoms
                    string err; if (SetWar(clan, c, false, clanId, Str(Get(c, "StringId")), target, out err)) fixedN++; else failed.Add(Str(Get(c, "Name")));
                }
                if (fixedN > 0 || failed.Count > 0) Log.W("LeaveFix " + mode + " pass " + pass + " " + tname + ": fixed " + fixedN + ", failed " + failed.Count);
                if (pass + 1 < LeavePasses.Length) { LeaveFix(peer, cid, ui, by, target, tname, clanId, oldKid, mode, pass + 1); return; }
                // final report: the relations as they are now
                var wars = Enemies(clan).Select(x => Str(Get(x, "Name"))).ToList();
                bool good = failed.Count == 0;
                var txt = tname + ": " + (wars.Count == 0 ? "✓ خرج ومش في حرب مع أي حد" : (good ? "✓ " : "⚠ ") + "خرج وفي حرب مع: " + string.Join("، ", wars)) + (failed.Count > 0 ? "\nمقدرتش أظبط: " + string.Join("، ", failed) : "");
                Audit(cid, by, "leave-fix:" + mode, target, tname, "", good, txt);
                var pr = Peer(cid) ?? peer;
                if (ui) { var d = new Dictionary<string, object>(); d["ok"] = good; d["text"] = txt; UiSend(pr, cid, "result", d); pendingUi[cid] = pr; nextSnap = DateTime.UtcNow.AddSeconds(1); }
                else Say(pr, cid, txt);
            };
            var delay = LeavePasses[pass] - (pass == 0 ? 0 : LeavePasses[pass - 1]);
            if (pass == 0) OnMain(job); else Later(delay, job);
        }
        static string Cut(string s, int n) { s = s ?? ""; return s.Length > n ? s.Substring(0, n) + "…" : s; }

        // ---- notes
        static List<object> Notes(string cid)
        {
            object o; var d = ReadJson(Path.Combine(Root, "notes.json"));
            return d.TryGetValue(cid ?? "", out o) && o is IEnumerable && !(o is string) ? ((IEnumerable)o).Cast<object>().ToList() : new List<object>();
        }
        static void AddNote(string cid, string by, string text)
        {
            var f = Path.Combine(Root, "notes.json"); var d = ReadJson(f);
            var l = Notes(cid); var n = new Dictionary<string, object>(); n["by"] = by; n["text"] = text; n["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            l.Add(n); while (l.Count > 30) l.RemoveAt(0); d[cid] = l; WriteJson(f, d);
        }

        // ---- banner in the middle of every player's screen (their Aurelion client shows it)
        internal static int BannerToAll(string text, string by)
        {
            try { return BannerAll(text, by); } catch (Exception e) { Log.W("Banner: " + (e.InnerException ?? e).Message); return 0; }
        }
        static int BannerAll(string text, string by)
        {
            int n = 0; var d = new Dictionary<string, object>(); d["text"] = text; d["by"] = by;
            try { d["nid"] = Battle.Notice(text, by); } catch { }   // v16: also reaches players inside a battle (Battle.cs report answer)
            foreach (var x in OnlineSorted())
            {
                var xc = Mj.S(x, "controllerId", ""); var pr = Peer(xc); if (pr == null) continue;
                UiSend(pr, xc, "banner", d); Say(pr, xc, "[إعلان من الإدارة]  " + text); n++;
            }
            return n;
        }

        // ---- scheduled / repeating announcements (schedule.json survives restarts)
        static List<Dictionary<string, object>> Schedules()
        {
            object o; var d = ReadJson(Path.Combine(Root, "schedule.json"));
            return d.TryGetValue("items", out o) && o is IEnumerable ? ((IEnumerable)o).OfType<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
        }
        static void SaveSchedules(List<Dictionary<string, object>> l) { var d = new Dictionary<string, object>(); d["items"] = l.Cast<object>().ToList(); WriteJson(Path.Combine(Root, "schedule.json"), d); }
        static string AddSchedule(double after, double every, string mode, string text, string by)
        {
            var l = Schedules(); int id = 1; foreach (var x in l) { int v; if (int.TryParse(Mj.S(x, "id", "0"), out v) && v >= id) id = v + 1; }
            var d = new Dictionary<string, object>();
            d["id"] = id.ToString(CultureInfo.InvariantCulture); d["next"] = Iso(DateTime.Now.AddMinutes(after)); d["every"] = every; d["mode"] = mode; d["text"] = text; d["by"] = by; d["created"] = Iso(DateTime.Now);
            l.Add(d); SaveSchedules(l);
            if (after <= 0) ProcessSchedules();
            return d["id"].ToString();
        }
        static bool RemoveSchedule(string id)
        {
            var l = Schedules(); var n = l.RemoveAll(x => Mj.S(x, "id", "") == id); if (n > 0) SaveSchedules(l); return n > 0;
        }
        static void ProcessSchedules()
        {
            var l = Schedules(); if (l.Count == 0) return; bool dirty = false;
            foreach (var x in l.ToList())
            {
                DateTime next; if (!DateTime.TryParseExact(Mj.S(x, "next", ""), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out next)) { l.Remove(x); dirty = true; continue; }
                if (next > DateTime.Now) continue;
                var text = Mj.S(x, "text", ""); var mode = Mj.S(x, "mode", "chat"); var by = Mj.S(x, "by", "");
                if (mode == "banner") BannerAll(text, by);
                else if (mode == "admins") { foreach (var p in OnlineSorted()) { var xc = Mj.S(p, "controllerId", ""); if (admins.ContainsKey(xc)) { var pr = Peer(xc); if (pr != null) Say(pr, xc, "[للإدارة — " + by + "]  " + text); } } }
                else { Broadcast("[إعلان من " + by + "]  " + text); try { Battle.Notice(text, by, true); } catch { } }
                Audit("", by, "sched", "", "", mode, true, text);
                var every = Mj.N(x, "every", 0);
                if (every > 0) { var nx = next; while (nx <= DateTime.Now) nx = nx.AddMinutes(every); x["next"] = Iso(nx); } else l.Remove(x);
                dirty = true;
            }
            if (dirty) SaveSchedules(l);
        }

        // ---- the menu's alerts tab
        static void UiAlerts(object peer, string cid)
        {
            var list = new List<object>();
            try
            {
                var f = Path.Combine(Root, "alerts.jsonl");
                if (File.Exists(f))
                    foreach (var l in File.ReadAllLines(f, Encoding.UTF8).Reverse().Where(x => x.Trim().Length > 0).Take(40))
                    { var h = Mj.Parse(l) as Dictionary<string, object>; if (h != null) list.Add(h); }
            }
            catch { }
            var rules = new List<object>();
            Action<string, string, bool> rule = (n, lim, on) => { var r = new Dictionary<string, object>(); r["name"] = n; r["limit"] = lim; r["on"] = on; rules.Add(r); };
            rule("فلوس غريبة", "أكتر من " + Fmt(cfg.GoldPerMin) + " دينار في الدقيقة", cfg.CheatsEnabled);
            rule("شهرة غريبة", "أكتر من " + Fmt(cfg.RenownPerMin) + " في الدقيقة", cfg.CheatsEnabled);
            rule("جنود غريبة", "أكتر من " + Fmt(cfg.TroopsPerMin) + " جندي في الدقيقة", cfg.CheatsEnabled);
            rule("مهارات غريبة", "أكتر من " + Fmt(cfg.SkillsPerMin) + " نقطة في الدقيقة", cfg.CheatsEnabled);
            rule("مدن غريبة", "أكتر من " + Fmt(cfg.SettlementsPerMin) + " مدينة في الدقيقة", cfg.CheatsEnabled);
            rule("سرعة / نقل غريب", "الجيش اتحرك أكتر من " + Fmt(cfg.MapJump) + " وحدة في 3 ثواني", cfg.CheatsEnabled && cfg.MapJump > 0);
            rule("نفس الـ IP", "أكتر من لاعب من نفس الجهاز", cfg.SameIpAlert);
            rule("كود أدمن غلط", "3 محاولات غلط ← قفل 10 دقايق", true);
            var d = new Dictionary<string, object>(); d["alerts"] = list; d["rules"] = rules;
            UiSend(peer, cid, "alerts", d);
        }

        // ---- the menu's server tab
        static void UiHealth(object peer, string cid)
        {
            var d = new Dictionary<string, object>();
            d["online"] = OnlineSorted().Count; d["known"] = known == null ? 0 : known.Count;
            d["uptimeMin"] = Math.Round((DateTime.UtcNow - serverSince).TotalMinutes);
            string date = ""; try { if (InCampaign()) date = Str(Get(AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignTime"), "Now")); } catch { }
            d["date"] = date; d["mode"] = CampaignMode(); d["frameMs"] = Math.Round(frameAvg, 1);
            d["catchUp"] = CatchUpPaused(); d["joinHold"] = joinLease != null; d["joinLoading"] = joinLoading; d["joinHolds"] = joinHolds; d["alwaysTime"] = cfg.AlwaysTime; d["timeFixes"] = timeFixes; d["timeBlocked"] = timeBlocked; d["version"] = Version;
            int ban = 0, temp = 0; try { object lo; var br = ReadJson(Path.Combine(Root, "bans.json")); if (br.TryGetValue("bans", out lo) && lo is IEnumerable) foreach (var b in ((IEnumerable)lo).OfType<Dictionary<string, object>>()) { ban++; if (Mj.S(b, "until", "").Length > 0) temp++; } } catch { }
            d["bans"] = ban; d["tempBans"] = temp;
            int al = 0; try { var f = Path.Combine(Root, "alerts.jsonl"); if (File.Exists(f)) { var today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); al = File.ReadAllLines(f, Encoding.UTF8).Count(x => x.Contains("\"" + today)); } } catch { }
            d["alertsToday"] = al;
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "Game Saves");
                if (Directory.Exists(dir))
                {
                    var f = new DirectoryInfo(dir).GetFiles("*.sav", SearchOption.AllDirectories).OrderByDescending(x => x.LastWriteTime).FirstOrDefault();
                    if (f != null) { d["lastSave"] = f.LastWriteTime.ToString("HH:mm", CultureInfo.InvariantCulture); d["lastSaveMin"] = Math.Round((DateTime.Now - f.LastWriteTime).TotalMinutes); d["lastSaveName"] = Path.GetFileNameWithoutExtension(f.Name); }
                }
            }
            catch { }
            var adm = new List<object>(); var on = new HashSet<string>(OnlineSorted().Select(x => Mj.S(x, "controllerId", "")));
            foreach (var kv in admins)
            {
                var a = new Dictionary<string, object>(); a["name"] = Mj.S(kv.Value, "name", KnownName(kv.Key)); a["level"] = Mj.S(kv.Value, "level", "observer");
                a["online"] = on.Contains(kv.Key); a["perms"] = PermsOf(kv.Key).Count; adm.Add(a);
            }
            d["admins"] = adm;
            d["schedules"] = Schedules().Cast<object>().ToList();
            UiSend(peer, cid, "health", d);
        }

        static void FlushPendingUi()
        {
            if (pendingUi.Count == 0) return;
            foreach (var kv in pendingUi.ToList()) { var pr = Peer(kv.Key); if (pr != null) UiPlayers(pr, kv.Key); }
            pendingUi.Clear();
        }

        // ------------------------------------------------------------------ audit log
        static void Audit(string by, string byName, string action, string target, string targetName, string reason, bool ok, string output, string id = "", Dictionary<string, object> cmd = null)
        {
            var d = new Dictionary<string, object>();
            d["time"] = Iso(DateTime.Now); d["id"] = id; d["by"] = by; d["byName"] = byName; d["action"] = action;
            d["target"] = target; d["targetName"] = targetName; d["reason"] = reason; d["ok"] = ok; d["output"] = output ?? "";
            if (cmd != null) { object a; if (cmd.TryGetValue("args", out a)) d["args"] = a; object l; if (cmd.TryGetValue("label", out l)) d["label"] = l; }
            AppendLine(Path.Combine(Root, "audit.jsonl"), d);
        }

        // ------------------------------------------------------------------ small helpers
        public static object Get(object o, string name)
        {
            if (o == null) return null;
            var t = o as Type ?? o.GetType(); var inst = o is Type ? null : o;
            for (var x = t; x != null; x = x.BaseType)
            {
                var p = x.GetProperty(name, All | BindingFlags.DeclaredOnly);
                if (p != null && p.GetIndexParameters().Length == 0) { try { return p.GetValue(inst, null); } catch { return null; } }
                var f = x.GetField(name, All | BindingFlags.DeclaredOnly);
                if (f != null) { try { return f.GetValue(inst); } catch { return null; } }
            }
            return null;
        }
        static string Str(object o) { return o == null ? "" : Convert.ToString(o, CultureInfo.InvariantCulture); }
        static double Num(object o) { try { return o == null ? 0 : Convert.ToDouble(o, CultureInfo.InvariantCulture); } catch { return 0; } }
        static bool IsSteam64(string s) { ulong v; return s != null && s.Length == 17 && s.StartsWith("7656") && ulong.TryParse(s, out v); }
        static string Iso(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }

        static Dictionary<string, object> ReadJson(string path)
        {
            try { if (File.Exists(path)) return Mj.Parse(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase); }
            catch (Exception e) { Log.W("read " + path + ": " + e.Message); }
            return new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        }
        static void WriteJson(string path, object o)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, Jw.Write(o), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            }
            catch (Exception e) { Log.W("write " + path + ": " + e.Message); }
        }
        static void AppendLine(string path, object o)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.AppendAllText(path, Jw.Write(o) + "\n", new UTF8Encoding(false)); }
            catch (Exception e) { Log.W("append " + path + ": " + e.Message); }
        }
    }

    // ---------------------------------------------------------------- tiny JSON writer (one line)
    public static class Jw
    {
        public static string Write(object o) { var sb = new StringBuilder(); W(sb, o); return sb.ToString(); }
        static void W(StringBuilder sb, object o)
        {
            if (o == null) { sb.Append("null"); return; }
            if (o is string) { S(sb, (string)o); return; }
            if (o is bool) { sb.Append((bool)o ? "true" : "false"); return; }
            if (o is IDictionary<string, object>)
            {
                sb.Append('{'); bool first = true;
                foreach (var kv in (IDictionary<string, object>)o) { if (!first) sb.Append(','); first = false; S(sb, kv.Key); sb.Append(':'); W(sb, kv.Value); }
                sb.Append('}'); return;
            }
            if (o is IEnumerable)
            {
                sb.Append('['); bool first = true;
                foreach (var x in (IEnumerable)o) { if (!first) sb.Append(','); first = false; W(sb, x); }
                sb.Append(']'); return;
            }
            if (o is double || o is float || o is decimal) { var d = Convert.ToDouble(o); sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "0" : d.ToString("0.######", CultureInfo.InvariantCulture)); return; }
            if (o.GetType().IsPrimitive) { sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)); return; }
            S(sb, Convert.ToString(o, CultureInfo.InvariantCulture));
        }
        static void S(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                if (c == '"') sb.Append("\\\""); else if (c == '\\') sb.Append("\\\\");
                else if (c == '\n') sb.Append("\\n"); else if (c == '\r') sb.Append("\\r"); else if (c == '\t') sb.Append("\\t");
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }
    }
}

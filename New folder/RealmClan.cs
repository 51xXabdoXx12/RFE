// =====================================================================================================================
//  system/RealmClan.cs  v1 (13/12/2026) — the clan side of the Aurelion system (the side menu of the clan screen) and the
//  extra data the Realm tab needs. Server only. Orders go through RealmCommands (roles, checks, journal, results).
//
//  Orders (clan leader):
//    clan.gather  {parties:"id,id"}  v2 (15/12): the chosen parties join the clan leader's ARMY (a real game army: one host, the
//                                    leader commands it, they fight every battle with him), with or without a kingdom
//    clan.release {}                 the army is released; the parties go back to their own decisions
//    clan.caravan {}                 a caravan from the town the clan leader is in (the game's own caravan party), within the
//                                    clan's caravan limit (WorldBalance "caravans": base + per tier, up to the max) and its cost
//    clan.contract {kingdom}         a mercenary contract with a kingdom at war (the game's own mercenary action); only for a clan
//                                    with no kingdom
//  Views: ViewOf(hero) for the clan page; KingdomExtra(kingdom) adds capital market goods, lords for offices and fief details.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using Res = Aurelion.Core.RealmCommands.Res;
using Ctx = Aurelion.Core.RealmCommands.Ctx;

namespace Aurelion.Core
{
    public static class RealmClan
    {
        public const string Version = "2";

        static List<MobileParty> PartiesOf(Clan c)
        {
            var l = new List<MobileParty>();
            if (c == null) return l;
            foreach (var w in c.WarPartyComponents)
            {
                var mp = w == null ? null : w.MobileParty;
                if (mp == null || !mp.IsActive || mp.IsMainParty) continue;
                if (mp.LeaderHero != null && mp.LeaderHero == c.Leader) continue;
                l.Add(mp);
            }
            return l;
        }
        static MobileParty LeaderParty(Clan c) { var h = c == null ? null : c.Leader; return h == null ? null : h.PartyBelongedTo; }

        // 15/12 v2: the clan army is a REAL army of the game (one host on the map, the leader commands it, it enters every battle
        // of its leader with him), not parties walking behind him. In a kingdom: the kingdom's own army (Kingdom.CreateArmy, the
        // same call Coop makes when a player creates an army). Without a kingdom: the same Army object with no kingdom (Coop
        // replicates every Army it is built with). Clan armies are kept alive: no cohesion loss, no "no war" / inactivity
        // dispersal (Patch below); they end when the leader releases them, dies, is captured or leaves the map.
        static readonly HashSet<string> armies = new HashSet<string>(StringComparer.Ordinal);   // leader party ids
        static bool armiesLoaded, armiesDirty;
        static string ArmiesFile { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "clan-armies.json"); } }
        static void LoadArmies()
        {
            if (armiesLoaded) return; armiesLoaded = true;
            try
            {
                if (!System.IO.File.Exists(ArmiesFile)) return;
                foreach (var id in System.IO.File.ReadAllText(ArmiesFile).Split(new[] { ',', '[', ']', '"', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) armies.Add(id);
            }
            catch (Exception e) { Log.W("RealmClan armies load: " + e.Message); }
        }
        static void SaveArmies()
        {
            if (!armiesDirty) return; armiesDirty = false;
            try { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ArmiesFile)); System.IO.File.WriteAllText(ArmiesFile, "[" + string.Join(",", armies.Select(x => "\"" + x + "\"").ToArray()) + "]"); } catch { }
        }
        public static bool IsClanArmy(Army a)
        {
            try { return a != null && a.LeaderParty != null && armies.Contains(a.LeaderParty.StringId); } catch { return false; }
        }

        static Settlement Nearest(MobileParty p)
        {
            try
            {
                var at = p.GetPosition2D;
                return Settlement.All.Where(s => s != null && s.IsFortification).OrderBy(s => s.GetPosition2D.Distance(at)).FirstOrDefault();
            }
            catch { return null; }
        }

        public static Res Gather(Ctx c)
        {
            LoadArmies();
            var clan = c.Hero == null ? null : c.Hero.Clan;
            var lead = LeaderParty(clan);
            if (clan == null || lead == null || !lead.IsActive) return Res.N("clan.noleader");
            // 15/12 (عبدالله 14/12: after a battle in someone's army he left, but the server still had him in the battle / the army,
            // so the clan army was refused): his own game is asked. If his game shows no battle (or no army) while the server
            // still has one, the server's side is a leftover: it is cleared at once and the order goes on.
            bool enc, myBattle, inArmy; string menu;
            bool known = Maintenance.ClientView(c.Cid, out enc, out myBattle, out inArmy, out menu);
            if (lead.MapEvent != null && known && !enc && !myBattle && menu.Length == 0)
            {
                string why; var left = CrashRescue.LeaveBattle(lead.StringId, out why);
                Log.W("RealmClan gather: " + clan.Name + "'s leader was still in a finished battle on the server only: " + (left ? "taken out" : "not freed: " + why));
                return Res.N(left ? "clan.ghost" : "clan.busy");
            }
            if (lead.MapEvent != null || lead.SiegeEvent != null)
            {   // 16/12: say WHERE the server still has him (after a crash the battle goes on without him until it ends)
                string at = ""; try { var me = lead.MapEvent; at = me == null ? (lead.BesiegedSettlement != null ? lead.BesiegedSettlement.Name.ToString() : "") : me.MapEventSettlement != null ? me.MapEventSettlement.Name.ToString() : ""; } catch { }
                return Res.N(at.Length > 0 ? "clan.busyAt" : "clan.busy", at);
            }
            // 16/12 (الفاتح 16/12 08:27–08:48, 7 refusals "all busy"): his 3 parties still pointed to an army led by his party, but
            // his own party was no longer in it (after a crash / leaving a battle) — on his map they were gone, on the server they
            // were "in an army". Such a broken army is broken up now, and the parties are free to be called again.
            Repair(clan, true);
            if (lead.Army != null && lead.Army.LeaderParty != lead)
            {
                if (known && !inArmy && lead.MapEvent == null)
                {
                    var was = lead.Army.LeaderParty == null ? "?" : lead.Army.LeaderParty.Name.ToString();
                    try { lead.Army = null; } catch (Exception e) { Log.W("RealmClan gather: leaving " + was + ": " + (e.InnerException ?? e).Message); }
                    Log.W("RealmClan gather: " + clan.Name + "'s leader had left the army of " + was + " on his game but not on the server: " + (lead.Army == null ? "taken out" : "still in it"));
                }
                if (lead.Army != null && lead.Army.LeaderParty != lead) return Res.N("clan.inarmy", lead.Army.LeaderParty == null ? "" : lead.Army.LeaderParty.Name.ToString());
            }
            var want = new HashSet<string>(c.S("parties").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()), StringComparer.Ordinal);
            var all = PartiesOf(clan).Where(p => want.Contains(p.StringId)).ToList();
            if (all.Count < 1) return Res.N("clan.nopick");
            // a party that is fighting, besieging, in another lord's army or led by a captured hero cannot answer the call now
            var picked = all.Where(p => p.MapEvent == null && p.SiegeEvent == null && (p.Army == null || p.Army == lead.Army || p.Army.LeaderParty == lead)
                && p.LeaderHero != null && !p.LeaderHero.IsPrisoner).ToList();
            int busy = all.Count - picked.Count;
            if (picked.Count < 1) return Res.N("clan.allbusy");
            foreach (var p in picked) { AiHold.Release(p); }   // the game's own army-member AI must run (it walks them to the leader and merges them)
            var army = lead.Army;
            try
            {
                if (army == null)
                {
                    var list = new MBList<MobileParty>(picked);
                    if (clan.Kingdom != null)
                    {
                        clan.Kingdom.CreateArmy(clan.Leader, Nearest(lead), Army.ArmyTypes.Patrolling, list);
                        army = lead.Army;
                    }
                    else
                    {
                        army = new Army(null, lead, Army.ArmyTypes.Patrolling);
                        foreach (var p in picked) p.Army = army;
                        try { CampaignEventDispatcher.Instance.OnArmyOverlaySetDirty(); } catch { }
                    }
                }
                else foreach (var p in picked) if (p.Army != army) p.Army = army;
            }
            catch (Exception e) { Log.W("RealmClan gather: " + (e.InnerException ?? e).Message); }
            if (army == null || lead.Army != army) return Res.N("cmd.error");
            try { army.Cohesion = 100f; } catch { }
            if (armies.Add(lead.StringId)) armiesDirty = true;
            SaveArmies();
            int men = 0; try { men = army.Parties.Sum(x => x.MemberRoster.TotalManCount); } catch { }
            int n = 0; try { n = army.Parties.Count; } catch { }
            RealmCore.Publish("clanArmy", clan.StringId, n.ToString(), men.ToString(), c.Issuer);
            Log.W("RealmClan: army of " + clan.Name + (clan.Kingdom == null ? " (no kingdom)" : " (" + clan.Kingdom.Name + ")") + ": " + n + " parties, " + men + " men, " + busy + " busy");
            return busy > 0 ? Res.Y("clan.gathered2", n, men, busy) : Res.Y("clan.gathered", n, men);
        }

        public static Res Release(Ctx c)
        {
            LoadArmies();
            var clan = c.Hero == null ? null : c.Hero.Clan;
            var lead = LeaderParty(clan);
            if (clan == null || lead == null || lead.Army == null || lead.Army.LeaderParty != lead || !armies.Contains(lead.StringId)) return Res.N("clan.nothing");
            if (lead.MapEvent != null) return Res.N("clan.busy");
            var army = lead.Army;
            armies.Remove(lead.StringId); armiesDirty = true; SaveArmies();
            try { TaleWorlds.CampaignSystem.Actions.DisbandArmyAction.ApplyByObjectiveFinished(army); }   // not "released by player": that one charges influence and relations of the server's own hero
            catch (Exception e) { Log.W("RealmClan release: " + (e.InnerException ?? e).Message); }
            return Res.Y("clan.released");
        }

        // clan armies: forget the ones that are gone; keep cohesion full (the clan's own men do not tire of their own leader)
        static DateTime nextCheck = DateTime.MinValue;
        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            var now = DateTime.UtcNow; if (now < nextCheck) return; nextCheck = now.AddSeconds(10);
            LoadArmies();
            foreach (var id in armies.ToList())
            {
                MobileParty lead = null;
                try { lead = MobileParty.All.FirstOrDefault(x => x != null && x.StringId == id); } catch { }
                if (lead == null || !lead.IsActive || lead.Army == null || lead.Army.LeaderParty != lead)
                {
                    armies.Remove(id); armiesDirty = true; offlineSince.Remove(id);
                    // 16/12: the leader's party is gone but the army may still be in its kingdom's list: break it up the game's way
                    try { if (lead != null && lead.Army != null && lead.Army.LeaderParty == lead) TaleWorlds.CampaignSystem.Actions.DisbandArmyAction.ApplyByLeaderPartyRemoved(lead.Army); } catch { }
                    continue;
                }
                // 16/12: a clan army whose leader is OFFLINE is released after 60 s (it used to stay for ever: the offline
                // leader's party is not on the joining players' games, the game finds the army with no leader while loading
                // (Army.CheckPositionsForMapChangeAndUpdateIfNeeded) and the game crashed on every join: حزم القرمزي 8 times
                // and شيبان القرمزي on 15–16/12; محمد الجزار was stuck in it for 5 minutes).
                bool on = false;
                try { foreach (var v in AdminHost.OnlineParties().Values) if (v == id || v == "MobileParty_" + id || ("MobileParty_" + v) == id) { on = true; break; } } catch { on = true; }
                if (!on && lead.MapEvent == null && lead.SiegeEvent == null)
                {
                    DateTime t0;
                    if (!offlineSince.TryGetValue(id, out t0)) offlineSince[id] = now;
                    else if ((now - t0).TotalSeconds >= 60)
                    {
                        var army = lead.Army;
                        armies.Remove(id); armiesDirty = true; offlineSince.Remove(id);
                        try { TaleWorlds.CampaignSystem.Actions.DisbandArmyAction.ApplyByObjectiveFinished(army); Log.W("RealmClan: clan army of " + lead.Name + " released — its leader is offline"); }
                        catch (Exception e) { Log.W("RealmClan offline release: " + (e.InnerException ?? e).Message); }
                        continue;
                    }
                }
                else offlineSince.Remove(id);
                try { if (lead.Army.Cohesion < 100f) lead.Army.Cohesion = 100f; } catch { }
            }
            SaveArmies();
            ArmiesWithoutLeader(now);
            try { Repair(null, false); } catch (Exception e) { Log.W("RealmClan repair: " + (e.InnerException ?? e).Message); }
            if (!besiegeGuard) { besiegeGuard = true; try { var m = HarmonyLib.AccessTools.Method(typeof(Army), "IsAnotherEnemyBesiegingTarget"); if (m != null) { new HarmonyLib.Harmony("aurelion.realmclan.armyguard").Patch(m, null, null, null, new HarmonyLib.HarmonyMethod(typeof(RealmClan).GetMethod("BesiegeFin", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public))); Log.W("RealmClan: army target guard on"); } } catch (Exception e) { Log.W("RealmClan army guard: " + e.Message); } }
        }
        // 16/12 12:13–12:15: Army.IsAnotherEnemyBesiegingTarget threw NullReference (a siege camp with no leader party) 292
        // times in the army's hourly tick; Coop's guard caught it, but the WHOLE server game tick of that frame was skipped
        // each time (3 minutes of a half-stopped world). Now that one check answers "no" and the tick goes on.
        static bool besiegeGuard; static int besiegeErrors;
        public static Exception BesiegeFin(Exception __exception, ref bool __result)
        {
            if (!(__exception is NullReferenceException)) return __exception;
            __result = false;
            if (++besiegeErrors == 1 || besiegeErrors % 500 == 0) Log.W("RealmClan: army target check broke (siege camp without leader) x" + besiegeErrors + ": answered no");
            return null;
        }

        // 16/12: an army is BROKEN when its leader's party is gone, or is not in that army itself any more (leader.Army != army).
        // Its members still "belong" to it on the server, while on the players' maps the army is gone. Broken twice in a row
        // (20 s; at once when the clan leader asks for his army) -> taken apart: the kingdom's own disband, then every member
        // that still points to it is set free (Coop sends Army = none to every game). Members in a battle wait until it ends.
        static readonly Dictionary<Army, int> broken = new Dictionary<Army, int>();
        static int Repair(Clan only, bool now)
        {
            var bad = new Dictionary<Army, List<MobileParty>>();
            foreach (var p in MobileParty.All)
            {
                var a = p == null ? null : p.Army;
                if (a == null || !p.IsActive) continue;
                if (only != null && p.ActualClan != only) continue;
                var lp = a.LeaderParty;
                if (lp != null && lp.IsActive && lp.Army == a) continue;
                List<MobileParty> l; if (!bad.TryGetValue(a, out l)) { l = new List<MobileParty>(); bad[a] = l; }
                l.Add(p);
            }
            foreach (var k in broken.Keys.ToList()) if (!bad.ContainsKey(k)) broken.Remove(k);
            int freed = 0;
            foreach (var kv in bad)
            {
                int n; broken.TryGetValue(kv.Key, out n); broken[kv.Key] = ++n;
                if (!now && n < 2) continue;
                var a = kv.Key; var lp = a.LeaderParty;
                string who = lp == null ? "?" : lp.Name.ToString();
                try { if (a.Kingdom != null && a.Kingdom.Armies != null && a.Kingdom.Armies.Contains(a)) TaleWorlds.CampaignSystem.Actions.DisbandArmyAction.ApplyByLeaderPartyRemoved(a); } catch (Exception e) { Log.W("RealmClan repair disband: " + (e.InnerException ?? e).Message); }
                var names = new List<string>();
                foreach (var p in kv.Value)
                {
                    if (p.MapEvent != null || p.SiegeEvent != null) continue;   // in a battle: next time
                    try { if (p.Army == a) p.Army = null; } catch { }
                    if (p.Army == null) { AiHold.Release(p); freed++; names.Add(p.Name.ToString()); }
                }
                if (lp != null) { armies.Remove(lp.StringId); armiesDirty = true; }
                broken.Remove(a);
                if (names.Count > 0) Log.W("RealmClan: broken army of " + who + " (its leader is not in it any more) taken apart: " + string.Join(", ", names.ToArray()) + " are free again");
            }
            if (freed > 0) { SaveArmies(); try { CampaignEventDispatcher.Instance.OnArmyOverlaySetDirty(); } catch { } }
            return freed;
        }
        static readonly Dictionary<string, DateTime> offlineSince = new Dictionary<string, DateTime>();

        // 16/12: any army in a kingdom's list with no leader party (it crashes every player's game while loading): out of the
        // list, the game's own way, and written in the log.
        static DateTime nextScan = DateTime.MinValue;
        static readonly Dictionary<string, DateTime> armyOffline = new Dictionary<string, DateTime>();
        static void ArmiesWithoutLeader(DateTime now)
        {
            if (now < nextScan) return; nextScan = now.AddSeconds(30);
            try
            {
                foreach (var k in Kingdom.All)
                {
                    if (k == null || k.Armies == null) continue;
                    foreach (var a in k.Armies.ToList())
                    {
                        if (a == null) continue;
                        // 16/12: any army led by a player who is offline for 2 minutes is broken up (its leader's party is not
                        // on the other players' games: the kingdom screen and the loading crashed on it 15–16/12)
                        if (a.LeaderParty != null && a.LeaderParty.IsActive)
                        {
                            var lh = a.LeaderParty.LeaderHero; var lid = a.LeaderParty.StringId;
                            bool player = false; try { player = lh != null && HeroGuard.IsRealPlayer(lh); } catch { }
                            if (!player) { armyOffline.Remove(lid); continue; }
                            bool on = false;
                            try { foreach (var v in AdminHost.OnlineParties().Values) if (v == lid || v == "MobileParty_" + lid || ("MobileParty_" + v) == lid) { on = true; break; } } catch { on = true; }
                            DateTime t0;
                            if (on || a.LeaderParty.MapEvent != null) { armyOffline.Remove(lid); continue; }
                            if (!armyOffline.TryGetValue(lid, out t0)) { armyOffline[lid] = now; continue; }
                            if ((now - t0).TotalSeconds < 120) continue;
                            armyOffline.Remove(lid);
                            try { TaleWorlds.CampaignSystem.Actions.DisbandArmyAction.ApplyByObjectiveFinished(a); Log.W("RealmClan: army of " + lh.Name + " (" + k.Name + ") broken up — its leader has been offline for 2 minutes"); }
                            catch (Exception e) { Log.W("RealmClan offline army: " + (e.InnerException ?? e).Message); }
                            continue;
                        }
                        Log.W("RealmClan: army with no leader party in " + k.Name + " — removed (it breaks players' games while loading)");
                        try { TaleWorlds.CampaignSystem.Actions.DisbandArmyAction.ApplyByLeaderPartyRemoved(a); }
                        catch
                        {
                            try { var m = HarmonyLib.AccessTools.Method(typeof(Kingdom), "RemoveArmyInternal"); if (m != null) m.Invoke(k, new object[] { a }); } catch (Exception e2) { Log.W("RealmClan: could not remove it: " + (e2.InnerException ?? e2).Message); }
                        }
                    }
                }
            }
            catch { }
        }

        // ------------------------------------------------------------ hooks (server + players' games), from AdminHost
        static bool patched;
        public static void Patch()
        {
            if (patched) return; patched = true;
            try
            {
                var h = new HarmonyLib.Harmony("aurelion.realmclan");
                // server: a clan army never falls apart on its own (no war, inactivity, cohesion)
                var disp = HarmonyLib.AccessTools.Method(typeof(Army), "CheckArmyDispersion");
                if (disp != null) h.Patch(disp, new HarmonyLib.HarmonyMethod(typeof(RealmClan).GetMethod("DispersionPrefix", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)));
                var inact = HarmonyLib.AccessTools.Method(typeof(Army), "CheckInactivity");
                if (inact != null) h.Patch(inact, new HarmonyLib.HarmonyMethod(typeof(RealmClan).GetMethod("DispersionPrefix", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)));
                // players' games: meeting an army with no kingdom (a clan army) must not break the encounter menu (the game reads the
                // kingdom's culture for the background picture)
                var bg = HarmonyLib.AccessTools.Method("TaleWorlds.CampaignSystem.CampaignBehaviors.EncounterGameMenuBehavior:army_encounter_background_on_init");
                if (bg != null) h.Patch(bg, new HarmonyLib.HarmonyMethod(typeof(RealmClan).GetMethod("ArmyBackgroundPrefix", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)));
                Log.W("RealmClan v" + Version + ": clan army hooks " + ((disp != null ? 1 : 0) + (inact != null ? 1 : 0) + (bg != null ? 1 : 0)) + "/3");
            }
            catch (Exception e) { Log.W("RealmClan hooks: " + (e.InnerException ?? e).Message); }
        }
        public static bool DispersionPrefix(Army __instance)
        {
            try
            {
                // 16/12: the game may still break it up when its leader is gone, inactive or taken prisoner
                var lp = __instance == null ? null : __instance.LeaderParty;
                if (lp == null || !lp.IsActive || (lp.LeaderHero != null && lp.LeaderHero.IsPrisoner)) return true;
                return !IsClanArmy(__instance);
            }
            catch { return true; }
        }
        public static bool ArmyBackgroundPrefix(TaleWorlds.CampaignSystem.GameMenus.MenuCallbackArgs args)
        {
            try
            {
                var mp = TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.EncounteredMobileParty;
                if (mp == null || mp.Army == null || mp.Army.Kingdom != null) return true;
                var cult = mp.ActualClan == null ? null : mp.ActualClan.Culture;
                args.MenuContext.SetBackgroundMeshName(cult == null ? "wait_fallback" : cult.EncounterBackgroundMesh);
                return false;
            }
            catch { return true; }
        }

        public static Res Caravan(Ctx c)
        {
            var h = c.Hero; var clan = h == null ? null : h.Clan;
            if (clan == null) return Res.N("cmd.nohero");
            var town = h.CurrentSettlement;
            if (town == null || !town.IsTown) return Res.N("clan.notown");
            int have = WorldBalance.CaravanCount(clan), max = WorldBalance.CaravanLimit(clan);
            if (have >= max) return Res.N("clan.carmax", max);
            int cost = 15000;
            try { cost = Campaign.Current.Models.CaravanModel.GetCaravanFormingCost(false, false); } catch { }
            if (h.Gold < cost) return Res.N("cmd.gold", cost, h.Gold);
            var cult = town.Culture ?? clan.Culture;
            var tpl = cult == null || cult.CaravanPartyTemplates == null || cult.CaravanPartyTemplates.Count == 0 ? null : cult.CaravanPartyTemplates[0];
            if (tpl == null) return Res.N("cmd.error");
            MobileParty mp = null;
            try { mp = CaravanPartyComponent.CreateCaravanParty(h, town, tpl, false, null, null, false); }
            catch (Exception e) { Log.W("RealmClan caravan: " + (e.InnerException ?? e).Message); }
            if (mp == null) return Res.N("cmd.error");
            GiveGoldAction.ApplyBetweenCharacters(h, null, cost, true);
            return Res.Y("clan.caravan", town.Name.ToString(), cost);
        }

        public static Res Contract(Ctx c)
        {
            var clan = c.Hero == null ? null : c.Hero.Clan;
            if (clan == null) return Res.N("cmd.nohero");
            if (clan.Kingdom != null) return Res.N("clan.inkingdom");
            var k = Kingdom.All.FirstOrDefault(x => x.StringId == c.S("kingdom") && !x.IsEliminated);
            if (k == null) return Res.N("cmd.badarg", c.S("kingdom"));
            if (!Offers().Contains(k)) return Res.N("clan.nooffer", k.Name.ToString());
            // 15/12: the same checks as the game's own mercenary offer (live 14/12: one clan "signed" 19 contracts in 25 minutes
            // and the server answered "done" every time, also for a kingdom that was full)
            int capMax, inK; bool capMercs;
            if (KingdomRules.KingdomFull(k, out capMax, out capMercs, out inK)) return Res.N("clan.kfull", k.Name.ToString(), inK, capMax);
            try { if (clan.Tier < Campaign.Current.Models.ClanTierModel.MercenaryEligibleTier) return Res.N("clan.lowtier", Campaign.Current.Models.ClanTierModel.MercenaryEligibleTier); } catch { }
            if (clan.Settlements != null && clan.Settlements.Count > 0) return Res.N("clan.hasfief");
            ChangeKingdomAction.ApplyByJoinFactionAsMercenary(clan, k, CampaignTime.Never, Pay(k, clan), true);
            if (clan.Kingdom != k)
            {
                Log.W("RealmClan contract: " + clan.Name + " -> " + k.Name + " did not stick (clan kingdom: " + (clan.Kingdom == null ? "none" : clan.Kingdom.Name.ToString()) + ")");
                return Res.N("clan.nostick", k.Name.ToString());
            }
            return Res.Y("clan.contract", k.Name.ToString(), Pay(k, clan));
        }
        static List<Kingdom> Offers()
        {
            int capMax, inK; bool capMercs;
            return Kingdom.All.Where(k => k != null && !k.IsEliminated && k.Leader != null && !GameRules.IsPlayer(k.Leader)
                && Kingdom.All.Any(o => o != k && !o.IsEliminated && FactionManager.IsAtWarAgainstFaction(k, o))
                && !KingdomRules.KingdomFull(k, out capMax, out capMercs, out inK)).ToList();   // 15/12: a full kingdom makes no offer
        }
        static int Pay(Kingdom k, Clan clan) { return 20 + 10 * Math.Max(0, clan.Tier); }

        // ------------------------------------------------------------ views
        // 16/12: what the menu says about one party — the truth of the server, not a guess
        static string State(MobileParty p, MobileParty lp, Army mine)
        {
            if (p.MapEvent != null || p.SiegeEvent != null) return "battle";
            if (p.LeaderHero != null && p.LeaderHero.IsPrisoner) return "prisoner";
            var a = p.Army;
            if (a == null) return "free";
            if (a.LeaderParty == null || !a.LeaderParty.IsActive || a.LeaderParty.Army != a) return "broken";
            if (mine == null || a != mine) return "other";
            try { if (p.AttachedTo == lp || p.GetPosition2D.Distance(lp.GetPosition2D) < 3f) return "with"; } catch { }
            return "coming";
        }
        public static object ViewOf(Hero h)
        {
            var clan = h == null ? null : h.Clan;
            if (clan == null) return null;
            LoadArmies();
            var lp = LeaderParty(clan);
            var myArmy = lp != null && lp.Army != null && lp.Army.LeaderParty == lp && armies.Contains(lp.StringId) ? lp.Army : null;
            var parties = PartiesOf(clan).Select(p => (object)new Dictionary<string, object> {
                { "id", p.StringId }, { "name", p.Name.ToString() }, { "men", p.MemberRoster.TotalManCount }, { "with", myArmy != null && p.Army == myArmy },
                { "state", State(p, lp, myArmy) } }).ToList();
            var cars = new List<object>();
            foreach (var mp in MobileParty.AllCaravanParties)
            {
                var o = mp == null ? null : mp.Owner;
                if (o == null || o.Clan != clan) continue;
                var home = mp.HomeSettlement;
                cars.Add(new Dictionary<string, object> { { "name", mp.Name.ToString() }, { "home", home == null ? "" : home.Name.ToString() }, { "gold", mp.PartyTradeGold } });
            }
            // 16/12 (Ahmed: "contracts nobody understands"): every offer says who offers, against whom, how full the kingdom is,
            // how strong it is and what the pay means
            int capMax, inK; bool capMercs;
            var offers = clan.Kingdom != null ? new List<object>() : Offers().Select(k => { KingdomRules.KingdomFull(k, out capMax, out capMercs, out inK); return (object)new Dictionary<string, object> {
                { "id", k.StringId }, { "name", k.Name.ToString() }, { "pay", Pay(k, clan) }, { "ruler", k.Leader == null ? "" : k.Leader.Name.ToString() },
                { "clans", inK }, { "cap", capMax }, { "strength", (int)k.CurrentTotalStrength },
                { "enemies", Kingdom.All.Where(o => o != k && !o.IsEliminated && FactionManager.IsAtWarAgainstFaction(k, o)).Select(o => (object)o.Name.ToString()).ToList() },
                { "wars", Kingdom.All.Count(o => o != k && !o.IsEliminated && FactionManager.IsAtWarAgainstFaction(k, o)) } }; }).ToList();
            int cost = 15000; try { cost = Campaign.Current.Models.CaravanModel.GetCaravanFormingCost(false, false); } catch { }
            var here = h.CurrentSettlement;
            return new Dictionary<string, object> {
                { "id", clan.StringId }, { "name", clan.Name.ToString() }, { "tier", clan.Tier }, { "gold", h.Gold },
                { "kingdom", clan.Kingdom == null ? "" : clan.Kingdom.Name.ToString() }, { "merc", clan.IsUnderMercenaryService },
                { "parties", parties }, { "gathered", myArmy != null }, { "caravans", cars }, { "carMax", WorldBalance.CaravanLimit(clan) },
                { "carCost", cost }, { "town", here != null && here.IsTown ? here.Name.ToString() : "" }, { "offers", offers } };
        }

        public static void KingdomExtra(Kingdom k, RealmCore.KState ks, Dictionary<string, object> v)
        {
            try
            {
                var cap = ks.Capital.Length == 0 ? null : Settlement.Find(ks.Capital);
                var goods = new List<object>();
                if (cap != null && cap.Town != null)
                    for (int i = 0; i < cap.ItemRoster.Count && goods.Count < 24; i++)
                    {
                        var el = cap.ItemRoster.GetElementCopyAtIndex(i); var it = el.EquipmentElement.Item;
                        if (it == null || !it.IsTradeGood || it.IsFood || el.Amount < 5) continue;
                        goods.Add(new Dictionary<string, object> { { "id", it.StringId }, { "name", it.Name.ToString() }, { "stock", el.Amount }, { "price", cap.Town.GetItemPrice(it, null, false) } });
                    }
                v["goods"] = goods;
                v["capSiege"] = cap != null && cap.IsUnderSiege;
                v["capGarrison"] = cap == null || cap.Town == null || cap.Town.GarrisonParty == null ? 0 : cap.Town.GarrisonParty.MemberRoster.TotalManCount;
                v["lords"] = k.Heroes.Where(x => x != null && x.IsAlive && !x.IsChild && x.Clan != null && x.Clan.Kingdom == k && x != k.Leader && (x.Clan.Leader == x || x.IsLord))
                    .Take(40).Select(x => (object)new Dictionary<string, object> { { "id", x.StringId }, { "name", x.Name.ToString() }, { "clan", x.Clan.Name.ToString() } }).ToList();
            }
            catch { }
        }
    }
}

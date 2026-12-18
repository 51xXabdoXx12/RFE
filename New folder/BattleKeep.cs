// ============================================================================================================
//  BattleKeep.cs (v1, 17/12/2026) — server: a war or a peace somewhere never pulls armies out of a battle that
//  players are fighting.
//
//  What happened 17/12 12:30–12:41 (Coop server log + aurelion.log + the mirror):
//  - 12:30:13 a player joined SPARTA's sortie at Castle ES3 attacking the Southern Empire; Coop applied the join as
//    an attack: "war between كون and Southern Empire". 3 s later Coop started dropping every casualty of three
//    AI parties of that battle ("Casualty ... dropped: map event is no longer active") until 12:40.
//  - 12:32:31 the Northern Empire made peace with the Khuzait (RealmDiplomacy vote). 27 s later the four AI lords of
//    محمد الجزار's army fighting the besiegers of Diathma were out of the battle on the server; on his PC the attackers
//    fell from 1267 to 2 (12:34), no more reinforcements, the defenders kept coming, kills of 268 soldiers counted
//    nowhere, and every player who joined after that entered a battle that no longer matched the server.
//  The cause is Bannerlord's own rule (PartyDiplomaticHandlerCampaignBehavior.OnMapEventContinuityNeedsUpdate, run on
//  EVERY war/peace change and every clan changing kingdom): for each battle of that faction it removes from the
//  battle every party that is not at war with ALL the parties of the other side (CheckMapEvents ->
//  PartyBase.MapEventSide = null), and lifts sieges the same way (CheckSiegeEventContinuity). In single player this
//  can never happen during a battle (time stops while the player fights). On our server time runs, diplomacy changes
//  every few minutes (AI kings, votes, treaties) and a player joining a battle against a faction he is at peace with
//  declares war at that very moment — so it happens exactly when people join running battles.
//
//  What it does (server only): while that rule runs, a battle in which a player's party fights (a battle fought as a
//  mission on players' PCs) is left as it is — no party is taken out of it, and the siege it belongs to is not
//  lifted. Battles of AI only are untouched (they keep Bannerlord's rule). When the battle ends Bannerlord takes the
//  parties out anyway; a siege left in place is checked again by the same rule every 10 s once no player fights in it.
//  Logged: "BattleKeep: kept N part(ies) in a battle with players (…)".
//  Studio rule "battleKeep" (المعارك). Off -> Bannerlord's rule as is.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Siege;

namespace Aurelion.Core
{
    public static class BattleKeep
    {
        public const string Version = "1";
        static bool patched;
        [ThreadStatic] static int inCheck;
        static int kept, keptSieges, recheckedSieges;
        static readonly Dictionary<string, int> keptIn = new Dictionary<string, int>(StringComparer.Ordinal);
        static readonly List<SiegeEvent> waitingSieges = new List<SiegeEvent>();
        static object behaviour; static MethodInfo mContinuity;
        static DateTime nextTick = DateTime.MinValue, nextReport = DateTime.MinValue;

        public static void ServerPatch()
        {
            if (patched) return; patched = true;
            try
            {
                var t = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignBehaviors.PartyDiplomaticHandlerCampaignBehavior");
                var cm = t == null ? null : AccessTools.Method(t, "CheckMapEvents");
                mContinuity = t == null ? null : AccessTools.Method(t, "CheckSiegeEventContinuity");
                var side = AccessTools.PropertySetter(typeof(PartyBase), "MapEventSide");
                if (cm == null || side == null) { Log.W("BattleKeep v" + Version + ": Bannerlord's battle check not found — off"); return; }
                var h = new Harmony("aurelion.battlekeep");
                h.Patch(cm, new HarmonyMethod(typeof(BattleKeep).GetMethod("CheckPre")), null, null, new HarmonyMethod(typeof(BattleKeep).GetMethod("CheckFin")));
                h.Patch(side, new HarmonyMethod(typeof(BattleKeep).GetMethod("SidePre")));
                if (mContinuity != null) h.Patch(mContinuity, new HarmonyMethod(typeof(BattleKeep).GetMethod("SiegePre")));
                Log.W("BattleKeep v" + Version + ": on (a war or peace no longer pulls armies out of battles that players fight" + (mContinuity != null ? ", nor lifts their siege" : "") + ")");
            }
            catch (Exception e) { Log.W("BattleKeep: " + (e.InnerException ?? e).Message); }
        }

        static bool On() { try { return !GameRules.Off("battleKeep"); } catch { return true; } }

        // a battle fought as a mission on players' PCs: a player's party is in it
        static bool Live(MapEvent me)
        {
            if (me == null || me.IsFinalized) return false;
            try
            {
                foreach (var p in me.InvolvedParties)
                {
                    if (p == null) continue;
                    var mp = p.MobileParty;
                    if (mp != null && mp.StringId != null && mp.StringId.StartsWith("Player", StringComparison.Ordinal)) return true;
                    var h = p.LeaderHero;
                    if (h != null && GameRules.IsPlayer(h)) return true;
                }
            }
            catch { }
            return false;
        }

        public static void CheckPre(object __instance) { inCheck++; behaviour = __instance; }
        public static Exception CheckFin(Exception __exception) { inCheck = Math.Max(0, inCheck - 1); return __exception; }

        public static bool SidePre(PartyBase __instance, MapEventSide value)
        {
            try
            {
                if (inCheck <= 0 || value != null || __instance == null || !On()) return true;
                var me = __instance.MapEvent;
                if (!Live(me)) return true;
                kept++;
                var k = me.StringId ?? "?"; int n; keptIn.TryGetValue(k, out n); keptIn[k] = n + 1;
                return false;   // stays in the battle; Bannerlord takes it out when the battle ends
            }
            catch { return true; }
        }

        public static bool SiegePre(object __instance, SiegeEvent siegeEvent)
        {
            try
            {
                behaviour = __instance;
                if (siegeEvent == null || !On()) return true;
                if (!LiveSiege(siegeEvent)) return true;
                keptSieges++;
                lock (waitingSieges) if (!waitingSieges.Contains(siegeEvent)) waitingSieges.Add(siegeEvent);
                return false;
            }
            catch { return true; }
        }

        static bool LiveSiege(SiegeEvent se)
        {
            try
            {
                var lead = se.BesiegerCamp == null ? null : se.BesiegerCamp.LeaderParty;
                if (lead != null && Live(lead.MapEvent)) return true;
                var st = se.BesiegedSettlement;
                if (st != null && st.Party != null && Live(st.Party.MapEvent)) return true;
                if (st != null) foreach (var p in st.Parties) if (p != null && Live(p.MapEvent)) return true;
            }
            catch { }
            return false;
        }

        // server tick: sieges left in place are checked again once no player fights in them; one report a minute
        public static void ServerTick()
        {
            if (!patched || DateTime.UtcNow < nextTick) return;
            nextTick = DateTime.UtcNow.AddSeconds(10);
            try
            {
                List<SiegeEvent> again = null;
                lock (waitingSieges)
                {
                    for (int i = waitingSieges.Count - 1; i >= 0; i--)
                    {
                        var se = waitingSieges[i];
                        if (se == null || se.ReadyToBeRemoved) { waitingSieges.RemoveAt(i); continue; }
                        if (LiveSiege(se)) continue;
                        waitingSieges.RemoveAt(i);
                        if (again == null) again = new List<SiegeEvent>();
                        again.Add(se);
                    }
                }
                if (again != null && behaviour != null && mContinuity != null)
                    foreach (var se in again) { try { mContinuity.Invoke(behaviour, new object[] { se }); recheckedSieges++; } catch { } }
            }
            catch { }
            if (DateTime.UtcNow >= nextReport && (kept > 0 || keptSieges > 0))
            {
                nextReport = DateTime.UtcNow.AddMinutes(1);
                string where; lock (keptIn) { where = string.Join(", ", keptIn.Select(x => x.Key + " " + x.Value).ToArray()); keptIn.Clear(); }
                Log.W("BattleKeep: a war/peace change would have pulled " + kept + " part(ies) out of battle(s) with players — kept (" + where + "); sieges with players kept " + keptSieges + ", checked again after their battle " + recheckedSieges);
                kept = 0; keptSieges = 0; recheckedSieges = 0;
            }
        }
    }
}

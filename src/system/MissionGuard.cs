// ============================================================================================================
//  MissionGuard.cs (v2, 13/12/2026: siege battles that never finish loading; v1, 09/12/2026) — errors on the players' games that stop a battle or a party removal half-way.
//  Players' games and server.
//
//  1. Battles that never start (the "stuck when we go in to take a town" reports):
//     DeploymentMissionController.FinishDeployment -> Mission.OnDeploymentFinished -> every mission behaviour's
//     OnDeploymentFinished. In Coop the GeneralsAndCaptainsAssignmentLogic throws a NullReferenceException there (the
//     player team's general / the player's first agent is not set the way the single-player game expects). The
//     exception leaves FinishDeployment half-way: the AI is never switched on (Mission.AllowAiTicking), the hidden side is
//     not shown, dying stays disabled, the deployment behaviour is not removed, and the game calls FinishDeployment
//     again and again (09/12 05:01: 245 times in 10 s on عبدالله's game, the battle frozen in deployment).
//     Fix: a Harmony finalizer on GeneralsAndCaptainsAssignmentLogic.OnDeploymentFinished swallows that exception, so
//     the other behaviours get their call and FinishDeployment ends normally. Only the general's bodyguard formation
//     is missing in that battle. Logged once per battle with what was missing.
//  2. A lord's party removed on the players' games: WarPartyComponent.OnFinalize throws (clan / kingdom lists on the
//     player's game) inside MobileParty.RemoveParty, so the party is not fully removed there. Same finalizer: the
//     removal finishes.
//  3. v2 (13/12) Siege battles that never finish loading (castle sieges: حزم 12/12 battania_castle_b, لورد القرمزي and
//     الفاتح 13/12 empire_castle_f; the game had to be killed). A player joining a siege that is already being fought:
//     Mission.AfterStart -> DeploymentPoint.AfterMissionStart -> SetBreachSideDeploymentPoint throws a
//     NullReferenceException (the point's siege engine is gone, or no wall segment of its side is left: the engine was
//     destroyed / the wall breached before he joined). AfterStart stops half-way; the game calls it again every frame and
//     every new try stops at "Number of teams is not 0": the loading screen never ends.
//     Fix: a Harmony finalizer on SetBreachSideDeploymentPoint swallows that exception and marks the point as a normal
//     (not breach-side) point, so AfterMissionStart and AfterStart finish and the battle opens. That deployment point has no
//     breach target in that battle (it had nothing to deploy anyway). Counted and sent to the server with the 10 s report.
// ============================================================================================================
using System;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class MissionGuard
    {
        public const string Version = "2";
        static int deploySwallowed, partySwallowed, breachSwallowed; static FieldInfo fBreach; internal static string breachOut = "";
        static DateTime nextDeployNote = DateTime.MinValue, nextPartyNote = DateTime.MinValue;

        public static int TryPatch(Harmony h)
        {
            int n = 0;
            try
            {
                var g = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.GeneralsAndCaptainsAssignmentLogic");
                var od = g == null ? null : AccessTools.Method(g, "OnDeploymentFinished");
                if (od != null) { h.Patch(od, null, null, null, new HarmonyMethod(typeof(MissionGuard).GetMethod("DeployFinalizer", BindingFlags.Static | BindingFlags.Public))); n++; }
                else Log.W("MissionGuard: GeneralsAndCaptainsAssignmentLogic.OnDeploymentFinished not found");
                var w = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Party.PartyComponents.WarPartyComponent");
                var of = w == null ? null : AccessTools.Method(w, "OnFinalize");
                if (of != null && !of.IsAbstract) { h.Patch(of, null, null, null, new HarmonyMethod(typeof(MissionGuard).GetMethod("PartyFinalizer", BindingFlags.Static | BindingFlags.Public))); n++; }
                else Log.W("MissionGuard: WarPartyComponent.OnFinalize not found");
                var dp = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.DeploymentPoint");
                var sb = dp == null ? null : AccessTools.Method(dp, "SetBreachSideDeploymentPoint");
                if (sb != null) { fBreach = AccessTools.Field(dp, "_isBreachSideDeploymentPoint"); h.Patch(sb, null, null, null, new HarmonyMethod(typeof(MissionGuard).GetMethod("BreachFinalizer", BindingFlags.Static | BindingFlags.Public))); n++; }
                else Log.W("MissionGuard: DeploymentPoint.SetBreachSideDeploymentPoint not found");
                Log.W("MissionGuard v" + Version + ": " + n + "/3 guards (battles that never leave deployment, lord parties half-removed, sieges that never finish loading)");
                return n == 0 ? -1 : n;
            }
            catch (Exception e) { Log.W("MissionGuard setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        public static Exception DeployFinalizer(Exception __exception, object __instance)
        {
            if (__exception == null) return null;
            if (!(__exception is NullReferenceException)) return __exception; // only the documented failure
            deploySwallowed++;
            if (DateTime.UtcNow >= nextDeployNote)
            {
                nextDeployNote = DateTime.UtcNow.AddSeconds(30);
                string what = "";
                try
                {
                    // by reflection: the mod is built without TaleWorlds.DotNet, which Mission derives from
                    var mt = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                    var mission = mt == null ? null : mt.GetProperty("Current", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
                    if (mission == null) what = "no mission";
                    else
                    {
                        Func<object, string, object> get = (o, n) => { if (o == null) return null; var pr = o.GetType().GetProperty(n, BindingFlags.Instance | BindingFlags.Public); return pr == null ? null : pr.GetValue(o, null); };
                        var pt = get(mission, "PlayerTeam");
                        what = "player team " + (pt == null ? "MISSING" : "ok") + ", general " + (get(pt, "GeneralAgent") == null ? "MISSING" : "ok")
                             + ", player agent " + (get(mission, "MainAgent") == null ? "MISSING" : "ok") + ", first player agent " + (get(mission, "InitialPlayerAgent") == null ? "MISSING" : "ok");
                    }
                }
                catch { }
                Log.W("MissionGuard: the battle's general set-up failed at the end of deployment (" + __exception.GetType().Name + "; " + what + "); the battle starts without the general's bodyguard (" + deploySwallowed + " so far)");
            }
            return null;
        }

        public static Exception BreachFinalizer(Exception __exception, object __instance)
        {
            if (__exception == null) return null;
            if (!(__exception is NullReferenceException)) return __exception;   // only the known failure
            try
            {
                if (fBreach == null || __instance == null || fBreach.FieldType != typeof(bool)) return __exception;
                fBreach.SetValue(__instance, false);
                if (!(fBreach.GetValue(__instance) is bool) || (bool)fBreach.GetValue(__instance)) return __exception;
            }
            catch { return __exception; } // do not pretend the siege point was repaired
            breachSwallowed++;
            if (breachSwallowed <= 3 || breachSwallowed % 20 == 0)
                Log.W("MissionGuard: a siege deployment point had no siege engine / wall left (" + __exception.GetType().Name + "); made a normal point so the siege opens (" + breachSwallowed + " so far)");
            breachOut = breachSwallowed + " siege deployment point(s) without engine/wall made normal so the battle opens";
            return null;
        }

        public static Exception PartyFinalizer(Exception __exception)
        {
            if (__exception == null) return null;
            partySwallowed++;
            if (DateTime.UtcNow >= nextPartyNote)
            {
                nextPartyNote = DateTime.UtcNow.AddMinutes(5);
                Log.W("MissionGuard: a lord party's removal threw " + __exception.GetType().Name + " in WarPartyComponent.OnFinalize; removal finished anyway (" + partySwallowed + " so far)");
            }
            return null;
        }
    }
}

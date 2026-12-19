// A narrow safeguard for Coop field battles: do not report a side depleted when its
// mission still contains an active human agent. All other depletion decisions stay with
// Bannerlord/Coop, including empty sides, reinforcements, and unsupported versions.
using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class FieldDepletionGuard
    {
        static Type controller;
        static PropertyInfo currentMission;
        static DateTime nextLog = DateTime.MinValue;

        public static int TryPatch(Harmony h)
        {
            try
            {
                controller = Battle.FindType("Missions", "Missions.Battles.CoopBattleController");
                var mission = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                var spawn = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.DefaultBattleMissionAgentSpawnLogic");
                if (controller == null || mission == null || spawn == null) return 0;
                currentMission = mission.GetProperty("Current", BindingFlags.Public | BindingFlags.Static);
                var side = Battle.FindType("TaleWorlds.Core", "TaleWorlds.Core.BattleSideEnum");
                var method = side == null ? null : spawn.GetMethod("IsSideDepleted", BindingFlags.Public | BindingFlags.Instance, null, new Type[] { side }, null);
                if (currentMission == null || method == null || method.ReturnType != typeof(bool))
                {
                    Log.W("FieldDepletionGuard: unsupported game API; no patch applied");
                    return -1;
                }
                h.Patch(method, null, new HarmonyMethod(typeof(FieldDepletionGuard).GetMethod("Postfix")));
                Log.W("FieldDepletionGuard: field-battle live-agent check installed");
                return 1;
            }
            catch (Exception e) { Log.W("FieldDepletionGuard setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static object Property(object obj, string name)
        {
            if (obj == null) return null;
            var p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            return p == null ? null : p.GetValue(obj, null);
        }

        [HarmonyPriority(Priority.Last)]
        public static void Postfix(object __0, ref bool __result)
        {
            if (!__result || __0 == null) return;
            try
            {
                var side = Convert.ToString(__0);
                if (side != "Attacker" && side != "Defender") return;
                var mission = currentMission.GetValue(null, null);
                if (mission == null || Tactics.Hideout(mission)) return;
                // Only a positively identified field battle; unknown versions keep the original result.
                var field = Property(mission, "IsFieldBattle");
                if (!(field is bool) || !(bool)field) return;
                foreach (var flag in new string[] { "IsSiegeBattle", "IsSallyOutBattle", "IsNavalBattle", "IsNavalRaidBattle" })
                {
                    var value = Property(mission, flag);
                    if (value is bool && (bool)value) return;
                }
                var behaviours = Property(mission, "MissionBehaviors") as IEnumerable;
                if (behaviours == null) return;
                bool coop = false;
                foreach (var behaviour in behaviours)
                    if (behaviour != null && controller.IsInstanceOfType(behaviour)) { coop = true; break; }
                if (!coop) return;
                var teams = Property(mission, "Teams") as IEnumerable;
                if (teams == null) return;
                foreach (var team in teams)
                {
                    if (team == null || Convert.ToString(Property(team, "Side")) != side) continue;
                    var agents = Property(team, "ActiveAgents") as IEnumerable;
                    if (agents == null) return;
                    foreach (var agent in agents)
                    {
                        var human = Property(agent, "IsHuman");
                        if (!(human is bool) || !(bool)human) continue;
                        __result = false;
                        if (DateTime.UtcNow >= nextLog)
                        {
                            nextLog = DateTime.UtcNow.AddSeconds(30);
                            Log.W("FieldDepletionGuard: " + side + " still has active troops; not depleted");
                        }
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                if (DateTime.UtcNow >= nextLog) { nextLog = DateTime.UtcNow.AddSeconds(30); Log.W("FieldDepletionGuard check: " + (e.InnerException ?? e).Message); }
            }
        }
    }
}

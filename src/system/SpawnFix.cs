// ============================================================================================================
//  SpawnFix.cs (v1, 10/12/2026) — players' games: a soldier is never created outside the walkable ground.
//
//  Why: 09/12 عبدالله's siege (empire_siege_001) — for over a minute every militia troop another player's game sent
//  over was created at the same spot that is NOT on the walkable ground ("Agent initial frame is out of walkable
//  area: x:566.69 y:425.17" again and again in the game's own log), and then the game died inside the engine
//  (access violation reading 0x20 = the engine used the "ground piece" of a soldier that has none).
//  Coop creates another player's soldier at the exact spot that player's game reports; when that spot is off the
//  walkable ground the engine still makes the soldier, with no ground under him.
//
//  What this does: just before the game creates a soldier at a given spot (Mission.SpawnAgent), if that spot is not
//  on the walkable ground, the soldier is created at the nearest walkable point instead — only if one is found
//  within 15 m (2D) and 5 m height; otherwise nothing is changed. Soldiers whose spot the game picks itself (no
//  given spot) and spots that are already fine are never touched. Each mission: the first moves are written to the
//  player's log, and a count goes to the server with SafetyNet's report.
//  Studio rule "spawnFix" (العالم) switched off -> soldiers are created exactly as before.
// ============================================================================================================
using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Library;

namespace Aurelion.Core
{
    public static class SpawnFix
    {
        public const string Version = "1";
        const float MaxMove = 15f, HeightLimit = 5f;

        static MethodInfo getScene, onMesh, nearest, setPos;
        static PropertyInfo initPos;
        static object lastMission;
        static int movedHere, notesHere;
        static int movedTotal, keptTotal;
        public static string Report;   // read by SafetyNet into its report

        public static bool TryPatch(Harmony h)
        {
            try
            {
                var missionT = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Mission");
                var bdT = AccessTools.TypeByName("TaleWorlds.MountAndBlade.AgentBuildData");
                var sceneT = AccessTools.TypeByName("TaleWorlds.Engine.Scene");
                if (missionT == null || bdT == null || sceneT == null) { Log.W("SpawnFix: game types not found, OFF"); return false; }
                getScene = AccessTools.PropertyGetter(missionT, "Scene");
                initPos = AccessTools.Property(bdT, "AgentInitialPosition");
                setPos = bdT.GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(m => m.Name == "InitialPosition" && m.GetParameters().Length == 1);
                onMesh = sceneT.GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(m => m.Name == "GetNavigationMeshForPosition" && m.GetParameters().Length == 1);
                nearest = sceneT.GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(m => m.Name == "GetNearestNavigationMeshForPosition" && m.GetParameters().Length == 3);
                var spawn = missionT.GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(m => m.Name == "SpawnAgent" && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == bdT);
                if (getScene == null || initPos == null || setPos == null || onMesh == null || nearest == null || spawn == null)
                { Log.W("SpawnFix: a game method was not found (game version changed?), OFF"); return false; }
                if (onMesh.ReturnType != typeof(UIntPtr) || nearest.ReturnType != typeof(UIntPtr)) { Log.W("SpawnFix: the game's walkable-ground methods changed, OFF"); return false; }
                h.Patch(spawn, new HarmonyMethod(typeof(SpawnFix).GetMethod("Pre", BindingFlags.Static | BindingFlags.Public)));
                Log.W("SpawnFix v" + Version + ": on (a soldier given a spot off the walkable ground is created at the nearest walkable point, up to " + MaxMove + " m)");
                return true;
            }
            catch (Exception e) { Log.W("SpawnFix setup: " + (e.InnerException ?? e).Message); return false; }
        }

        // Harmony prefix on Mission.SpawnAgent(AgentBuildData, ...): never blocks the spawn, only may move its spot
        public static void Pre(object __instance, object[] __args)
        {
            try
            {
                if (__args == null || __args.Length == 0 || __args[0] == null) return;
                var bd = __args[0];
                var pv = initPos.GetValue(bd, null);   // Vec3? boxed: null or a Vec3
                if (!(pv is Vec3)) return;
                if (GameRules.Off("spawnFix")) return;
                var scene = getScene.Invoke(__instance, null);
                if (scene == null) return;
                if (!ReferenceEquals(__instance, lastMission)) { lastMission = __instance; movedHere = 0; notesHere = 0; }
                var pos = (Vec3)pv;
                if (!Finite(pos)) return; // never pass non-finite coordinates to the native navigation API
                var a1 = new object[] { pos };
                var face = (UIntPtr)onMesh.Invoke(scene, a1);
                if (face != UIntPtr.Zero) return;   // on the walkable ground: as before
                var a3 = new object[] { pos, HeightLimit, false };
                var near = (UIntPtr)nearest.Invoke(scene, a3);
                var np = (Vec3)a3[0];
                if (!Finite(np)) { keptTotal++; return; }
                float dx = np.x - pos.x, dy = np.y - pos.y, dz = np.z - pos.z;
                var d2 = (float)Math.Sqrt(dx * dx + dy * dy);
                if (near == UIntPtr.Zero || d2 > MaxMove || Math.Abs(dz) > HeightLimit || (d2 < 0.01f && Math.Abs(dz) < 0.01f))
                {
                    keptTotal++;
                    if (notesHere < 3) { notesHere++; Log.W("SpawnFix: soldier spot " + P(pos) + " is off the walkable ground and no walkable point is close (" + (near == UIntPtr.Zero ? "none found" : Math.Round(d2, 1) + " m") + "); left as it is"); }
                    return;
                }
                setPos.Invoke(bd, new object[] { np });
                movedHere++; movedTotal++;
                if (notesHere < 3) { notesHere++; Log.W("SpawnFix: soldier spot " + P(pos) + " is off the walkable ground, created at " + P(np) + " (" + Math.Round(d2, 1) + " m away)"); }
                if (movedHere == 1 || movedHere == 10 || movedHere == 100 || movedHere % 1000 == 0)
                    Report = "spawns moved onto walkable ground: " + movedHere + " in this battle (" + movedTotal + " since start" + (keptTotal > 0 ? ", " + keptTotal + " left with no walkable point near" : "") + "), first at " + P(pos);
            }
            catch { }   // never stops a spawn
        }

        static bool Finite(Vec3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }

        static string P(Vec3 v) { return "x:" + Math.Round(v.x, 1) + " y:" + Math.Round(v.y, 1) + " z:" + Math.Round(v.z, 1); }
    }
}

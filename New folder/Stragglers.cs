// ============================================================================================================
//  Stragglers.cs (v1, 17/12/2026) — players' games: a battle that cannot end because of one or two enemy soldiers
//  stuck somewhere nobody can reach.
//
//  Why (17/12 03:49–03:52, the Tyal sally-out, battle_terrain_biome_144): the garrison side was down to ONE man for
//  three minutes on every PC (شيبان, الجزار, حزم) while the players had 300+; he stood outside the playable ground,
//  nobody could reach him, and the battle could not end. The same shape shows in other battles of the night (one to
//  three men left for minutes far from everybody).
//
//  What it does, every 5 s in a field battle / siege / sally-out on this PC:
//  - a side is "the last few" when it has 1–3 men alive and the other side has at least 30 men and 15 times as many;
//  - each of those men who has had NO enemy within 30 m for 60 s in a row, and is not a hero (lords and players are
//    never touched), retreats off the field (Agent.FadeOut = routed, exactly what a fleeing soldier does at the map
//    edge). Coop sends that rout to the other PCs and the server as for any soldier who flees, so the battle ends the
//    same everywhere.
//  - only the PC that runs the soldier does it (his Controller is AI here). A soldier that NO PC runs any more
//    (a player who left) is let go on each PC after 120 s.
//  Also measured (no action): soldiers run by ANOTHER PC that have not moved at all for 60 s while the battle goes on
//  ("standing and doing nothing", e.g. after the PC that ran them dropped out). Their count goes to the server log
//  (Guards[...] "... soldiers of other PCs frozen 60 s+") so the next fix is built on numbers.
//  v1.1 (17/12): the frozen soldiers are counted per PC that runs them (Coop's agent registry: CurrentAuthority), next to
//    how many of that PC's soldiers still move: "604 frozen — PC <id>: 600 frozen, 0 moving" = that PC froze/dropped;
//    a few frozen among many moving = soldiers stuck in place. This PC's own id goes in every report (ctlId), so the
//    server writes player names, not ids.
//  Studio rule "stragglers" (المعارك) off or missing -> nothing is done. Params: men (3), seconds (60), meters (30).
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Library;

namespace Aurelion.Core
{
    public static class Stragglers
    {
        public const string Version = "1.1";
        static DateTime next = DateTime.MinValue;
        static object lastMission;
        static readonly Dictionary<int, DateTime> farSince = new Dictionary<int, DateTime>();
        static readonly Dictionary<int, KeyValuePair<Vec3, DateTime>> still = new Dictionary<int, KeyValuePair<Vec3, DateTime>>();
        static int frozenTop;
        // Coop's agent registry (who runs each soldier)
        static PropertyInfo regP, authP; static MethodInfo infoM; static bool regTried;
        public static string OwnCtl = "";
        static int sent, orphans;
        static MethodInfo isActive, fadeOut, isMount, isHuman;
        static PropertyInfo team, position, controller, character, index;

        public static void Tick(string place)
        {
            try
            {
                if (place == null || !place.StartsWith("mission Battle", StringComparison.Ordinal)) { farSince.Clear(); return; }
                var now = DateTime.UtcNow;
                if (now < next) return;
                next = now.AddSeconds(5);
                var r = GameRules.Active("stragglers");
                if (r == null) return;
                var mission = Traverse.Create(AccessTools.TypeByName("TaleWorlds.MountAndBlade.Mission")).Property("Current").GetValue();
                if (mission == null) return;
                if (!ReferenceEquals(mission, lastMission)) { lastMission = mission; farSince.Clear(); still.Clear(); frozenTop = 0; }
                var agents = Traverse.Create(mission).Property("Agents").GetValue() as IEnumerable;
                if (agents == null) return;

                int maxMen = (int)Math.Max(1, Math.Min(10, Mj.N(r, "men", 3)));
                double secs = Math.Max(20, Math.Min(600, Mj.N(r, "seconds", 60)));
                float meters = (float)Math.Max(10, Math.Min(200, Mj.N(r, "meters", 30)));

                var bySide = new Dictionary<string, List<object>>();
                int frozenNow = 0;
                var frozenBy = new Dictionary<string, int>(); var movingBy = new Dictionary<string, int>();
                var reg = Registry(mission);
                try { var ma = Traverse.Create(mission).Property("MainAgent").GetValue(); if (ma != null && reg != null) { var o = Authority(reg, ma); if (o.Length > 0) OwnCtl = o; } } catch { }
                foreach (var a in agents)
                {
                    if (a == null) continue;
                    Members(a.GetType());
                    if (!(bool)isActive.Invoke(a, null) || !(bool)isHuman.Invoke(a, null)) continue;
                    // measure: soldiers of other PCs that do not move at all
                    try
                    {
                        if (Convert.ToString(controller.GetValue(a, null)) == "None")
                        {
                            int ix = Convert.ToInt32(index.GetValue(a, null)); var pp = (Vec3)position.GetValue(a, null);
                            KeyValuePair<Vec3, DateTime> was;
                            bool frozen = false;
                            if (!still.TryGetValue(ix, out was) || was.Key.DistanceSquared(pp) > 0.01f) still[ix] = new KeyValuePair<Vec3, DateTime>(pp, now);
                            else if ((now - was.Value).TotalSeconds >= 60) { frozenNow++; frozen = true; }
                            if (reg != null)
                            {
                                var who = Authority(reg, a); if (who.Length == 0) who = "no PC";
                                var m = frozen ? frozenBy : movingBy; int c; m.TryGetValue(who, out c); m[who] = c + 1;
                            }
                        }
                    }
                    catch { }
                    var tm = team.GetValue(a, null);
                    if (tm == null) continue;
                    var side = Convert.ToString(Traverse.Create(tm).Property("Side").GetValue());
                    if (side == null || side == "None") continue;
                    List<object> l; if (!bySide.TryGetValue(side, out l)) bySide[side] = l = new List<object>();
                    l.Add(a);
                }
                if (frozenNow >= 10 && frozenNow >= frozenTop * 2)
                {
                    frozenTop = frozenNow;
                    var by = new List<string>();
                    foreach (var kv in frozenBy) { int mv; movingBy.TryGetValue(kv.Key, out mv); by.Add("PC [" + kv.Key + "]: " + kv.Value + " frozen, " + mv + " moving"); }
                    Guards.Tell("frozen|" + frozenNow / 10, frozenNow + " soldiers of other PCs frozen 60 s+ in this battle (not moving at all; measured only)" + (by.Count > 0 ? " — " + string.Join("; ", by.ToArray()) : ""));
                }
                if (bySide.Count != 2) { farSince.Clear(); return; }
                var sides = new List<string>(bySide.Keys);
                for (int s = 0; s < 2; s++)
                {
                    var few = bySide[sides[s]]; var many = bySide[sides[1 - s]];
                    if (few.Count < 1 || few.Count > maxMen || many.Count < 30 || many.Count < few.Count * 15) continue;
                    foreach (var a in few)
                    {
                        int id = Convert.ToInt32(index.GetValue(a, null));
                        var ctl = Convert.ToString(controller.GetValue(a, null));
                        if (ctl == "Player") { farSince.Remove(id); continue; }   // a player's own man: never
                        if (IsHero(a)) { farSince.Remove(id); continue; }        // lords and players' heroes: never
                        var p = (Vec3)position.GetValue(a, null);
                        bool near = false;
                        foreach (var e in many) { var q = (Vec3)position.GetValue(e, null); if (p.DistanceSquared(q) < meters * meters) { near = true; break; } }
                        if (near) { farSince.Remove(id); continue; }
                        DateTime since; if (!farSince.TryGetValue(id, out since)) { farSince[id] = now; continue; }
                        double alone = (now - since).TotalSeconds;
                        bool mine = ctl == "AI";
                        if (alone < (mine ? secs : secs * 2)) continue;
                        fadeOut.Invoke(a, new object[] { false, true });
                        farSince.Remove(id);
                        if (mine) sent++; else orphans++;
                        Guards.Tell("straggler|" + (sent + orphans), "battle could not end: last " + few.Count + " enemy soldier(s), one alone " + (int)alone + " s with nobody within " + (int)meters + " m (at "
                            + p.x.ToString("0") + "," + p.y.ToString("0") + ") — sent off the field as routed (" + (mine ? "run by this PC" : "run by no PC") + ")");
                    }
                }
            }
            catch (Exception e) { Guards.Tell("stragglerErr", "stragglers check failed: " + (e.InnerException ?? e).GetType().Name); }
        }

        static object Registry(object mission)
        {
            try
            {
                var list = Traverse.Create(mission).Property("MissionBehaviors").GetValue() as IEnumerable;
                if (list == null) return null;
                foreach (var b in list)
                {
                    if (b == null || b.GetType().FullName != "Missions.CoopMissionComponent") continue;
                    if (!regTried)
                    {
                        regTried = true;
                        regP = AccessTools.Property(b.GetType(), "AgentRegistry");
                        if (regP != null)
                            foreach (var m in regP.PropertyType.GetMethods())
                            {
                                var ps = m.GetParameters();
                                if (m.Name == "TryGetAgentInfo" && ps.Length == 2 && ps[0].ParameterType.Name == "Agent" && ps[1].ParameterType.IsByRef) { infoM = m; break; }
                            }
                        var it = infoM == null ? null : infoM.GetParameters()[1].ParameterType.GetElementType();
                        authP = it == null ? null : AccessTools.Property(it, "CurrentAuthority");
                    }
                    return regP == null || infoM == null || authP == null ? null : regP.GetValue(b, null);
                }
            }
            catch { }
            return null;
        }
        static string Authority(object reg, object agent)
        {
            try
            {
                var args = new object[] { agent, null };
                if (!(bool)infoM.Invoke(reg, args) || args[1] == null) return "";
                return Convert.ToString(authP.GetValue(args[1], null)) ?? "";
            }
            catch { return ""; }
        }

        static void Members(Type t)
        {
            if (isActive != null) return;
            isActive = t.GetMethod("IsActive", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            isHuman = AccessTools.PropertyGetter(t, "IsHuman");
            isMount = AccessTools.PropertyGetter(t, "IsMount");
            team = t.GetProperty("Team", BindingFlags.Instance | BindingFlags.Public);
            position = t.GetProperty("Position", BindingFlags.Instance | BindingFlags.Public);
            controller = t.GetProperty("Controller", BindingFlags.Instance | BindingFlags.Public);
            character = t.GetProperty("Character", BindingFlags.Instance | BindingFlags.Public);
            index = t.GetProperty("Index", BindingFlags.Instance | BindingFlags.Public);
            foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public))
                if (m.Name == "FadeOut" && m.GetParameters().Length == 2) { fadeOut = m; break; }
        }
        static bool IsHero(object a)
        {
            try
            {
                var c = character.GetValue(a, null);
                if (c == null) return false;
                var h = Traverse.Create(c).Property("IsHero").GetValue();
                return h is bool && (bool)h;
            }
            catch { return true; }   // unsure -> leave him alone
        }
    }
}

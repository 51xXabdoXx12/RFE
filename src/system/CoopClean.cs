// =====================================================================================================================
//  system/CoopClean.cs  v1 (12/12/2026) — battle leftovers out of Coop's object list (server AND players' games).
//  Studio rule "coopClean" (قواعد اللعب ← السيرفر والصيانة).
//
//  Every battle on the map makes, for each party in it, one MapEventParty and its 3 troop lists (died / wounded /
//  routed). Coop gives each of them a network id in its ObjectManager, but nothing ever removes them when the battle
//  is over (12/12 audit: TroopRoster 34,503 made / 5,394 removed, MapEventParty 7,261 / 0 in 50 minutes). The list only
//  grows while the server runs, on the server and on every player's game.
//  Every N minutes this finds the MapEventParty objects whose battle is gone (not in any battle that is still on the
//  map), and only after they were seen gone TWICE in a row (N minutes apart, so a battle that just ended is never
//  touched), removes them and their 3 troop lists from Coop's ObjectManager. Only the id lists of Coop; the game itself
//  does not use these objects after the battle.
// =====================================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Aurelion.Core
{
    public static class CoopClean
    {
        public const string Version = "2";
        static object om; static MethodInfo removeM; static FieldInfo idObjsF, gateF;
        static DateTime next = DateTime.UtcNow.AddMinutes(3);
        static HashSet<object> seenGone = new HashSet<object>();
        static long removedTotal; static bool off, announced;

        // server: Maintenance.Tick; players: Battle.ClientTick (only on the open map, so never during a battle)
        public static void Tick(string place)
        {
            if (off) return;
            var now = DateTime.UtcNow;
            if (now < next) return;
            var r = GameRules.Active("coopClean");
            if (r == null) { seenGone.Clear(); next = now.AddMinutes(1); return; }
            bool server = Battle.ServerMode;
            if (server && !Mj.B(r, "server", true)) { seenGone.Clear(); next = now.AddMinutes(1); return; }
            if (!server && (!Mj.B(r, "players", false) || place == null || !place.StartsWith("MapState", StringComparison.Ordinal))) { seenGone.Clear(); next = now.AddSeconds(30); return; }
            next = now.AddMinutes(Math.Max(2, Math.Min(60, Mj.N(r, "everyMinutes", 10))));
            try { Run(server); }
            catch (Exception e) { seenGone.Clear(); Log.W("CoopClean: " + (e.InnerException ?? e).Message); }
        }

        static bool Ready()
        {
            if (om != null) return removeM != null && idObjsF != null;
            om = AdminHost.Resolve("GameInterface.Services.ObjectManager.IObjectManager");
            if (om == null) return false;
            var t = om.GetType();
            idObjsF = t.GetField("idObjs", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            gateF = t.GetField("_gate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            removeM = t.GetMethods(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(m => m.Name == "Remove" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(object));
            if (idObjsF == null || removeM == null) { off = true; Log.W("CoopClean: Coop's ObjectManager changed (idObjs/Remove not found), clean-up off"); return false; }
            return true;
        }

        static void Run(bool server)
        {
            if (TaleWorlds.CampaignSystem.Campaign.Current == null || !Ready()) { seenGone.Clear(); return; }
            if (!announced) { announced = true; Log.W("CoopClean v" + Version + ": on (" + (server ? "server" : "this game") + ")"); }
            // every MapEventParty of a battle that is still on the map
            var alive = new HashSet<object>();
            var mgr = TaleWorlds.CampaignSystem.Campaign.Current.MapEventManager;
            if (mgr == null) { seenGone.Clear(); return; }
            try
            {
                foreach (var me in mgr.MapEvents.ToList())
                {
                    if (me == null) continue;
                    if (me.AttackerSide == null || me.DefenderSide == null)
                        throw new InvalidOperationException("battle side unavailable");
                    foreach (var p in me.AttackerSide.Parties) if (p != null) alive.Add(p);
                    foreach (var p in me.DefenderSide.Parties) if (p != null) alive.Add(p);
                }
            }
            catch
            {
                // An incomplete snapshot must never mark active parties as finished.
                seenGone.Clear();
                throw;
            }
            // Coop's objects (a copy; Coop may add while we look)
            List<object> objs;
            var dict = idObjsF.GetValue(om) as IDictionary;
            if (dict == null) { seenGone.Clear(); return; }
            var gate = gateF == null ? null : gateF.GetValue(om);
            bool locked = false;
            try
            {
                if (gate != null && !(gate is ValueType)) { Monitor.Enter(gate); locked = true; }
                objs = new List<object>(dict.Count);
                foreach (var v in dict.Values) objs.Add(v);
            }
            catch (InvalidOperationException) { seenGone.Clear(); return; }   // incomplete snapshot: start the two-scan wait again
            finally { if (locked) Monitor.Exit(gate); }

            var gone = new HashSet<object>();
            int removed = 0, rosters = 0, found = 0, aliveHit = 0, waiting = 0, refused = 0, errors = 0;
            string firstErr = "", typeName = "";
            foreach (var o in objs)
            {
                if (o == null) continue;
                var mep = o as TaleWorlds.CampaignSystem.MapEvents.MapEventParty;
                if (mep == null)
                {
                    if (typeName.Length == 0 && o.GetType().Name == "MapEventParty") typeName = o.GetType().AssemblyQualifiedName;   // same name, other type: say so
                    continue;
                }
                found++;
                if (alive.Contains(mep)) { aliveHit++; continue; }
                gone.Add(mep);
                if (!seenGone.Contains(mep)) { waiting++; continue; }   // first time seen gone: wait for the next round
                try
                {
                    if ((bool)removeM.Invoke(om, new object[] { mep })) removed++; else { refused++; continue; }
                }
                catch (Exception e) { errors++; if (firstErr.Length == 0) firstErr = "part: " + (e.InnerException ?? e).GetType().Name + " " + (e.InnerException ?? e).Message; continue; }
                foreach (var get in new Func<object>[] { () => mep.DiedInBattle, () => mep.WoundedInBattle, () => mep.RoutedInBattle })
                {
                    try { var tr = get(); if (tr != null && (bool)removeM.Invoke(om, new[] { tr })) rosters++; }
                    catch (Exception e) { errors++; if (firstErr.Length == 0) firstErr = "list: " + (e.InnerException ?? e).GetType().Name + " " + (e.InnerException ?? e).Message; }
                }
            }
            seenGone = gone;
            removedTotal += removed;
            // 12/12 v2: the first live day removed nothing; this line says at which step it stops
            Log.W("CoopClean v" + Version + ": " + removed + " finished-battle part(ies) and " + rosters + " troop list(s) removed (" + removedTotal + " since the start; " + objs.Count + " objects in the list)"
                + " | parts in the list " + found + ", still in a battle " + aliveHit + ", seen ended once (wait) " + waiting + ", refused by Coop " + refused + ", errors " + errors
                + ", battles on the map " + mgr.MapEvents.Count + (firstErr.Length > 0 ? ", first error " + firstErr : "") + (typeName.Length > 0 ? ", other MapEventParty type " + typeName : ""));
            if (!server && removed > 0) PlayerWatch.NoteClean(removed, rosters, objs.Count);
        }
    }
}

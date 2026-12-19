// ============================================================================================================
//  BattleAi.cs (v1, 09/12/2026) — the battle AI levels Ahmed picks in the Studio, for field battles and sieges.
//
//  Where it runs: a Coop battle is played on the players' PCs, not on the server. Each player's PC runs his own
//  troops; the battle host's PC runs every AI army (lords, looters, bandits, anybody). The server only holds the
//  settings (rules "battleAi" and "siegeAi" in rules-live.json); every PC reads them from the server. So whatever
//  the Studio says runs on the PC that moves those troops.
//
//  Studio rule "battleAi" (field battles), on top of Tactics.cs (formations, full plans, one plan per side):
//    style        balanced | offensive | defensive | expert  -> how the AI armies weigh Bannerlord's battle plans
//                 (a postfix on every TacticComponent.GetTacticWeight; Bannerlord then picks the best weighted plan)
//    fallenStyle  same | offensive | hold | expert           -> the same, for a player's army after he fell
//                 ("hold": defensive line / ring / choke point on either side, until allies arrive)
//    skill        normal | strong | veryStrong | legendary   -> each soldier's own fighting (block, parry, aim, timing):
//                 a postfix on AgentStatCalculateModel.CalculateAILevel (0..1, Bannerlord's own scale)
//    skillWho     all | ai | players                         -> whose soldiers get it (a real player's own hero never)
//    morale       normal | steady | lastMan                  -> steady: a soldier does not run while his group still
//                 has half its men; lastMan: nobody runs (postfix on the battle morale model's CanPanicDueToMorale)
//    sticky       flexible | normal | stubborn               -> how long an army keeps its plan before Bannerlord may
//                 swap it (0 / 10 / 30 s; a plan that no longer fits, our own re-plans and a fallen general always pass)
//  Studio rule "siegeAi" (sieges and sally-outs):
//    attack       balanced | shock      -> shock: the attackers go up every ladder/tower lane at once
//    noRetreat    bool                  -> the attackers never call the assault off
//    sally        game | stronger | never -> the defenders ride out of the gates (stronger: only when ahead)
//    keep         game | late | never   -> the defenders fall back to the keep (late: only when nearly beaten)
//    skill / morale as above, for sieges
//  Every report from a player's game (every 30 s in a battle) carries what was applied: "Battle AI[...]" on the server.
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class BattleAi
    {
        public const string Version = "1.2";   // 1.2 (10/12): nothing in tournaments / the arena; 1.1 (09/12): nothing in hideouts

        // ---- settings (read from the rules every 2 s) -------------------------------------------------------
        static bool fieldOn = true, siegeOn = true;
        static string style = "expert", fallenStyle = "same", skill = "veryStrong", skillWho = "all", morale = "steady", sticky = "normal";
        static string sAttack = "balanced", sSally = "game", sKeep = "game", sSkill = "veryStrong", sMorale = "steady";
        static bool sNoRetreat;
        static DateTime nextCfg = DateTime.MinValue; static bool smartFallbackNoted;

        static string Pick(Dictionary<string, object> p, string key, string def, params string[] allowed)
        {
            if (p == null) return def;
            var v = Mj.S(p, key, def);
            foreach (var a in allowed) if (string.Equals(a, v, StringComparison.OrdinalIgnoreCase)) return a;
            return def;
        }

        public static void ReadCfg()
        {
            if (DateTime.UtcNow < nextCfg) return;
            nextCfg = DateTime.UtcNow.AddSeconds(2);
            try
            {
                fieldOn = !GameRules.Off("battleAi");
                var p = GameRules.Active("battleAi");
                style = Pick(p, "style", "expert", "balanced", "offensive", "defensive", "expert");
                fallenStyle = Pick(p, "fallenStyle", "same", "same", "offensive", "hold", "expert");
                skill = Pick(p, "skill", "veryStrong", "normal", "strong", "veryStrong", "legendary");
                skillWho = Pick(p, "skillWho", "all", "all", "ai", "players");
                morale = Pick(p, "morale", "steady", "normal", "steady", "lastMan", "smart");
                sticky = Pick(p, "sticky", "normal", "flexible", "normal", "stubborn");
                siegeOn = !GameRules.Off("siegeAi");
                var s = GameRules.Active("siegeAi");
                sAttack = Pick(s, "attack", "balanced", "balanced", "shock");
                sNoRetreat = s != null && Mj.B(s, "noRetreat", false);
                sSally = Pick(s, "sally", "game", "game", "stronger", "never");
                sKeep = Pick(s, "keep", "game", "game", "late", "never");
                sSkill = Pick(s, "skill", "veryStrong", "normal", "strong", "veryStrong", "legendary");
                sMorale = Pick(s, "morale", "steady", "normal", "steady", "lastMan", "smart");
                if (!smartFallbackNoted && ((fieldOn && morale == "smart") || (siegeOn && sMorale == "smart")))
                { smartFallbackNoted = true; Log.W("BattleAi: smart morale is not implemented in this build; using the game morale instead of steady"); }
            }
            catch { }
        }

        // ---- the mission now -------------------------------------------------------------------------------
        static PropertyInfo pMissionCurrent, pIsSiege, pIsSally;
        static object lastMission; static bool lastSiege, lastHideout;
        // v1.1: hideouts are left to the game (Tactics.Hideout)
        // 1.2 (10/12): tournaments and the arena are left as the game makes them too (only real battles get our AI)
        static bool Skip() { SiegeNow(); return lastHideout || lastArena; }
        static bool lastArena;
        static bool Arena(object m)
        {
            try
            {
                var sn = m.GetType().GetProperty("SceneName");
                var name = sn == null ? null : sn.GetValue(m, null) as string;
                if (name != null && name.IndexOf("arena", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                var bs = m.GetType().GetProperty("MissionBehaviors");
                var list = bs == null ? null : bs.GetValue(m, null) as System.Collections.IEnumerable;
                if (list != null) foreach (var b in list) { if (b == null) continue; var n = b.GetType().Name; if (n.IndexOf("Tournament", StringComparison.Ordinal) >= 0 || n.IndexOf("Arena", StringComparison.Ordinal) >= 0) return true; }
            }
            catch { }
            return false;
        }
        static object Mission()
        {
            if (pMissionCurrent == null)
            {
                var mt = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                if (mt == null) return null;
                pMissionCurrent = mt.GetProperty("Current", BindingFlags.Static | BindingFlags.Public);
                pIsSiege = mt.GetProperty("IsSiegeBattle"); pIsSally = mt.GetProperty("IsSallyOutBattle");
            }
            return pMissionCurrent == null ? null : pMissionCurrent.GetValue(null, null);
        }
        static bool SiegeNow()
        {
            var m = Mission();
            if (m == null) return false;
            if (!ReferenceEquals(m, lastMission))
            {
                lastMission = m;
                bool a = false, b = false;
                try { a = pIsSiege != null && (bool)pIsSiege.GetValue(m, null); } catch { }
                try { b = pIsSally != null && (bool)pIsSally.GetValue(m, null); } catch { }
                lastSiege = a || b;
                lastHideout = Tactics.Hideout(m);
                lastArena = Arena(m);
                NewMission();
            }
            return lastSiege;
        }

        // ---- counters for the report ------------------------------------------------------------------------
        static int boosted, panicsStopped, plansKept, weighted, shockSet, retreatsStopped, salliesStopped, keepStopped;
        static void NewMission() { boosted = panicsStopped = plansKept = weighted = shockSet = retreatsStopped = salliesStopped = keepStopped = 0; }
        public static string ReportTail()
        {
            ReadCfg();
            bool sg = SiegeNow();
            if (sg)
                return "siegeAi " + (siegeOn ? "on" : "OFF") + ": attack " + sAttack + (sNoRetreat ? " no-retreat" : "") + ", sally " + sSally + ", keep " + sKeep
                    + ", skill " + sSkill + "/" + skillWho + " (" + boosted + " soldiers), morale " + (sMorale == "smart" ? "smart (game fallback)" : sMorale) + " (" + panicsStopped + " kept from running)"
                    + ", shock " + shockSet + ", retreats stopped " + retreatsStopped + ", sallies stopped " + salliesStopped + ", keep falls stopped " + keepStopped
                    + ", plans kept " + plansKept;
            return "battleAi " + (fieldOn ? "on" : "OFF") + ": style " + style + ", fallen " + fallenStyle + ", skill " + skill + "/" + skillWho + " (" + boosted + " soldiers)"
                + ", morale " + (morale == "smart" ? "smart (game fallback)" : morale) + " (" + panicsStopped + " kept from running), sticky " + sticky + " (" + plansKept + " swaps held), plan weights " + weighted;
        }

        // ---- setup ------------------------------------------------------------------------------------------
        static Harmony harm;
        static bool moraleDone;
        public static int TryPatch(Harmony h)
        {
            try
            {
                var asm = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                if (asm == null) return 0;
                var a = asm.Assembly;
                harm = h;
                int n = 0; var st = BindingFlags.Static | BindingFlags.Public;
                var notes = new List<string>();

                // 1. each soldier's fighting level
                var asc = a.GetType("TaleWorlds.MountAndBlade.AgentStatCalculateModel");
                var cal = asc == null ? null : AccessTools.Method(asc, "CalculateAILevel");
                if (cal != null) { h.Patch(cal, null, new HarmonyMethod(typeof(BattleAi).GetMethod("AiLevelPost", st))); n++; } else notes.Add("CalculateAILevel not found");

                // 2. how long an army keeps its plan
                var tai = a.GetType("TaleWorlds.MountAndBlade.TeamAIComponent");
                var mk = tai == null ? null : AccessTools.Method(tai, "MakeDecision");
                if (mk != null) { h.Patch(mk, new HarmonyMethod(typeof(BattleAi).GetMethod("DecidePre", st))); n++; } else notes.Add("MakeDecision not found");

                // 3. the style: every battle plan's weight
                var tc = a.GetType("TaleWorlds.MountAndBlade.TacticComponent");
                int w = 0;
                if (tc != null)
                {
                    mWeight = AccessTools.Method(tc, "GetTacticWeight");
                    pTacTeam = AccessTools.Property(tc, "Team");
                    Type[] all;
                    try { all = a.GetTypes(); } catch (ReflectionTypeLoadException le) { all = le.Types; }
                    foreach (var t in all)
                    {
                        if (t == null || t.IsAbstract || !tc.IsAssignableFrom(t) || t == tc) continue;
                        var gw = t.GetMethod("GetTacticWeight", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                        if (gw == null) continue;
                        h.Patch(gw, null, new HarmonyMethod(typeof(BattleAi).GetMethod("WeightPost", st))); w++;
                    }
                }
                if (w > 0) n++; else notes.Add("no battle plan weights found");

                // 4. sieges
                var bw = a.GetType("TaleWorlds.MountAndBlade.TacticBreachWalls");
                var dc = a.GetType("TaleWorlds.MountAndBlade.TacticDefendCastle");
                int sg = 0;
                if (bw != null)
                {
                    var sr = AccessTools.Method(bw, "ShouldRetreat"); if (sr != null) { h.Patch(sr, new HarmonyMethod(typeof(BattleAi).GetMethod("NoRetreatPre", st))); sg++; }
                    var dl = AccessTools.Method(bw, "DetermineCurrentLanes"); fShock = AccessTools.Field(bw, "_isShockAssault");
                    if (dl != null && fShock != null) { h.Patch(dl, null, new HarmonyMethod(typeof(BattleAi).GetMethod("ShockPost", st))); sg++; }
                }
                if (dc != null)
                {
                    var so = AccessTools.Method(dc, "IsSallyOutApplicable"); if (so != null) { h.Patch(so, new HarmonyMethod(typeof(BattleAi).GetMethod("SallyPre", st))); sg++; }
                    var rk = AccessTools.Method(dc, "MustRetreatToCastle"); if (rk != null) { h.Patch(rk, new HarmonyMethod(typeof(BattleAi).GetMethod("KeepPre", st))); sg++; }
                }
                if (sg < 4) notes.Add("siege hooks " + sg + "/4");
                if (sg > 0) n++;

                Log.W("BattleAi v" + Version + ": " + n + "/4 parts on (soldier level, plan keeping, plan styles x" + w + ", siege x" + sg + "; morale hooks in at the first battle)"
                    + (notes.Count > 0 ? " — " + string.Join(", ", notes.ToArray()) : ""));
                return n == 0 ? -1 : n;
            }
            catch (Exception e) { Log.W("BattleAi setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        // every frame from Battle.ClientTick (players' games): morale hook once the battle models exist, and
        // the biggest size each group had (for "steady")
        static DateTime nextTick = DateTime.MinValue;
        public static void Tick()
        {
            if (harm == null) return;
            var now = DateTime.UtcNow;
            if (now < nextTick) return;
            nextTick = now.AddMilliseconds(500);
            try
            {
                var m = Mission();
                if (m == null) return;
                SiegeNow();
                ReadCfg();
                if (!moraleDone) HookMorale();
                var teams = G(m, "Teams") as IEnumerable;
                if (teams == null) return;
                foreach (var t in teams)
                {
                    var fs = t == null ? null : G(t, "FormationsIncludingEmpty") as IEnumerable;
                    if (fs == null) continue;
                    foreach (var f in fs)
                    {
                        var c = f == null ? null : G(f, "CountOfUnits");
                        if (!(c is int)) continue;
                        var mx = biggest.GetValue(f, x => new int[1]);
                        if ((int)c > mx[0]) mx[0] = (int)c;
                    }
                }
            }
            catch { }
        }

        static void HookMorale()
        {
            moraleDone = true;
            try
            {
                var mgm = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.MissionGameModels");
                var cur = mgm == null ? null : mgm.GetProperty("Current", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
                var model = cur == null ? null : G(cur, "BattleMoraleModel");
                if (model == null) { moraleDone = false; return; }   // not there yet: try again at the next tick
                var mm = model.GetType().GetMethod("CanPanicDueToMorale", BindingFlags.Instance | BindingFlags.Public);
                if (mm == null || mm.IsAbstract) { Log.W("BattleAi: the battle morale model has no CanPanicDueToMorale, morale setting OFF"); return; }
                harm.Patch(mm, null, new HarmonyMethod(typeof(BattleAi).GetMethod("PanicPost", BindingFlags.Static | BindingFlags.Public)));
                Log.W("BattleAi: morale hook on " + model.GetType().Name);
            }
            catch (Exception e) { Log.W("BattleAi morale hook: " + (e.InnerException ?? e).Message); }
        }

        // ---- helpers ----------------------------------------------------------------------------------------
        static object G(object o, string name)
        {
            if (o == null) return null;
            try { var p = o.GetType().GetProperty(name); return p == null ? null : p.GetValue(o, null); } catch { return null; }
        }
        static bool B(object o, string name) { var v = G(o, name); return v is bool && (bool)v; }
        static float Share(object team)
        {
            var qs = G(team, "QuerySystem"); var r = qs == null ? null : G(qs, "RemainingPowerRatio");
            if (r == null) return 0.5f;
            var f = Convert.ToSingle(r);
            return f < 0 ? 0.5f : f / (1f + f);
        }

        // a soldier of a real player's party (or of the local player's own team on this PC)
        static readonly ConditionalWeakTable<object, object> playerArmy = new ConditionalWeakTable<object, object>();
        static bool PlayerArmy(object agent)
        {
            object v;
            if (playerArmy.TryGetValue(agent, out v)) return (bool)v;
            bool r = false;
            try
            {
                var m = Mission();
                var pt = m == null ? null : G(m, "PlayerTeam");
                if (pt != null && ReferenceEquals(G(agent, "Team"), pt)) r = true;
                if (!r)
                {
                    var party = G(G(agent, "Origin"), "BattleCombatant") as TaleWorlds.CampaignSystem.Party.PartyBase;
                    var leader = party == null ? null : (party.LeaderHero ?? party.Owner);
                    r = leader != null && GameRules.IsPlayer(leader);
                }
            }
            catch { }
            try { playerArmy.Add(agent, r); } catch { }
            return r;
        }

        static readonly ConditionalWeakTable<object, int[]> biggest = new ConditionalWeakTable<object, int[]>();
        static readonly ConditionalWeakTable<object, object> fallen = new ConditionalWeakTable<object, object>();

        // Battle.cs: the local player's hero fell, his army goes to the AI
        public static void MarkFallen(object team)
        {
            if (team == null) return;
            try { fallen.Remove(team); fallen.Add(team, true); } catch { }
        }
        static bool IsFallen(object team) { object v; return team != null && fallen.TryGetValue(team, out v); }

        // Tactics.GivePlans: a fallen player's army set to "hold" gets the defensive plans on either side
        public static bool WantsDefensivePlans(object team)
        {
            ReadCfg();
            return fieldOn && IsFallen(team) && fallenStyle == "hold";
        }

        // ---- 1. each soldier's fighting level ---------------------------------------------------------------
        public static void AiLevelPost(object __0, ref float __result)
        {
            try
            {
                if (__0 == null) return;
                if (Skip()) return;
                ReadCfg();
                bool sg = SiegeNow();
                if (sg ? !siegeOn : !fieldOn) return;
                var level = sg ? sSkill : skill;
                if (level == "normal") return;
                if (B(__0, "IsPlayerControlled")) return;
                if (skillWho != "all")
                {
                    bool pl = PlayerArmy(__0);
                    if (skillWho == "ai" && pl) return;
                    if (skillWho == "players" && !pl) return;
                }
                float v = __result, nv = v;
                if (level == "strong") nv = Math.Min(1f, v * 1.4f + 0.05f);
                else if (level == "veryStrong") nv = Math.Max(Math.Min(1f, v * 1.6f), 0.75f);
                else if (level == "legendary") nv = 1f;
                if (nv > v) { __result = nv; boosted++; }
            }
            catch { }
        }

        // ---- 2. keep the plan -------------------------------------------------------------------------------
        static readonly ConditionalWeakTable<object, DateTime[]> decided = new ConditionalWeakTable<object, DateTime[]>();
        static MethodInfo mWeight; static PropertyInfo pTacTeam;
        public static bool DecidePre(object __instance)
        {
            try
            {
                if (Tactics.Replanning) return true;
                if (Skip()) return true;
                ReadCfg();
                bool sg = SiegeNow();
                if (sg ? !siegeOn : !fieldOn) return true;
                int hold = sticky == "flexible" ? 0 : sticky == "stubborn" ? 30 : 10;
                if (hold == 0) return true;
                var cur = Tactics.TacOf(__instance);
                if (cur == null) return true;   // no plan yet: choose now
                var last = decided.GetValue(__instance, x => new[] { DateTime.MinValue });
                var now = DateTime.UtcNow;
                if ((now - last[0]).TotalSeconds < hold)
                {
                    float w = 1f;
                    try { if (mWeight != null) w = Convert.ToSingle(mWeight.Invoke(cur, null)); } catch { }
                    if (w > 0f) { plansKept++; return false; }   // the plan still fits: keep it
                }
                last[0] = now;
            }
            catch { }
            return true;
        }

        // ---- 3. style: the weight of each battle plan -------------------------------------------------------
        public static void WeightPost(object __instance, ref float __result)
        {
            try
            {
                if (__result <= 0f) return;
                if (Skip()) return;
                ReadCfg();
                if (!fieldOn || SiegeNow()) return;
                var team = pTacTeam == null ? null : pTacTeam.GetValue(__instance, null);
                if (team == null) return;
                var st = style;
                if (IsFallen(team) && fallenStyle != "same") st = fallenStyle;
                if (st == "balanced") return;
                bool defender = Convert.ToString(G(team, "Side")) == "Defender";
                var f = Bias(st, __instance.GetType().Name, defender);
                if (f != 1f) { __result *= f; weighted++; }
            }
            catch { }
        }

        static float Bias(string st, string plan, bool defender)
        {
            switch (st)
            {
                case "offensive":
                    switch (plan)
                    {
                        case "TacticFullScaleAttack": return 1.6f;
                        case "TacticFrontalCavalryCharge": return 1.6f;
                        case "TacticRangedHarrassmentOffensive": return 1.2f;
                        case "TacticCharge": return 1.1f;
                        case "TacticDefensiveLine": case "TacticDefensiveRing": case "TacticDefensiveEngagement": case "TacticHoldChokePoint": return 0.5f;
                    }
                    return 1f;
                case "defensive":
                    if (!defender)   // an attacker that waits would never fight: it wears the enemy down from range first
                    {
                        if (plan == "TacticRangedHarrassmentOffensive") return 1.5f;
                        if (plan == "TacticCharge") return 0.8f;
                        return 1f;
                    }
                    switch (plan)
                    {
                        case "TacticDefensiveLine": return 1.8f;
                        case "TacticHoldChokePoint": return 1.8f;
                        case "TacticDefensiveEngagement": return 1.6f;
                        case "TacticDefensiveRing": return 1.4f;
                        case "TacticFullScaleAttack": case "TacticFrontalCavalryCharge": return 0.7f;
                        case "TacticCharge": return 0.5f;
                    }
                    return 1f;
                case "hold":
                    switch (plan)
                    {
                        case "TacticDefensiveLine": return 2f;
                        case "TacticHoldChokePoint": return 1.8f;
                        case "TacticDefensiveRing": return 1.6f;
                        case "TacticDefensiveEngagement": return 1.5f;
                    }
                    return 0.6f;
                case "expert":
                    switch (plan)
                    {
                        case "TacticRangedHarrassmentOffensive": return 1.5f;   // bleed them with arrows first
                        case "TacticFrontalCavalryCharge": return 1.3f;         // riders hit when the lines meet
                        case "TacticFullScaleAttack": return 1.2f;
                        case "TacticDefensiveEngagement": return defender ? 1.3f : 1f;
                        case "TacticDefensiveLine": return defender ? 1.1f : 1f;
                        case "TacticCharge": return 0.5f;                     // never a blind rush if anything better fits
                    }
                    return 1f;
            }
            return 1f;
        }

        // ---- 4. sieges --------------------------------------------------------------------------------------
        static FieldInfo fShock;
        public static bool NoRetreatPre(ref bool __result)
        {
            try
            {
                ReadCfg();
                if (siegeOn && sNoRetreat) { __result = false; retreatsStopped++; return false; }
            }
            catch { }
            return true;
        }
        public static void ShockPost(object __instance)
        {
            try
            {
                ReadCfg();
                if (!siegeOn || sAttack != "shock" || fShock == null) return;
                if (!(bool)fShock.GetValue(__instance)) { fShock.SetValue(__instance, true); shockSet++; }
            }
            catch { }
        }
        public static bool SallyPre(object __instance, ref bool __result)
        {
            try
            {
                ReadCfg();
                if (!siegeOn || sSally == "game") return true;
                if (sSally == "never") { __result = false; salliesStopped++; return false; }
                // "stronger": only when the defenders hold over 60% of the fight
                var team = pTacTeam == null ? null : pTacTeam.GetValue(__instance, null);
                if (team != null && Share(team) >= 0.6f) return true;
                __result = false; salliesStopped++; return false;
            }
            catch { return true; }
        }
        public static bool KeepPre(object __instance, ref bool __result)
        {
            try
            {
                ReadCfg();
                if (!siegeOn || sKeep == "game") return true;
                if (sKeep == "never") { __result = false; keepStopped++; return false; }
                // "late": only when the defenders are down to under 20% of the fight
                var team = pTacTeam == null ? null : pTacTeam.GetValue(__instance, null);
                if (team != null && Share(team) >= 0.2f) { __result = false; keepStopped++; return false; }
                return true;
            }
            catch { return true; }
        }

        // ---- 5. morale --------------------------------------------------------------------------------------
        public static void PanicPost(object __0, ref bool __result)
        {
            try
            {
                if (!__result || __0 == null) return;
                if (Skip()) return;
                ReadCfg();
                bool sg = SiegeNow();
                if (sg ? !siegeOn : !fieldOn) return;
                var mode = sg ? sMorale : morale;
                if (mode == "normal" || mode == "smart") return; // smart is not implemented here: retain the game result
                if (B(__0, "IsPlayerControlled")) return;
                if (mode == "lastMan") { __result = false; panicsStopped++; return; }
                // steady: nobody runs while his group still has at least half of the most men it had
                var f = G(__0, "Formation");
                var c = f == null ? null : G(f, "CountOfUnits");
                if (!(c is int)) return;
                var mx = biggest.GetValue(f, x => new int[1]);
                if ((int)c > mx[0]) mx[0] = (int)c;
                if (mx[0] > 0 && (int)c * 2 >= mx[0]) { __result = false; panicsStopped++; }
            }
            catch { }
        }
    }
}

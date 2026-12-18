// ============================================================================================================
//  Tactics.cs (v1, 03/12/2026) — smarter AI formations on top of Bannerlord's own battle AI.
//
//  Runs on every PC in a field battle, for formations the AI commands (Formation.IsAIControlled): AI armies,
//  and a player's troops after his commander fell. A real player's formations are never touched (his orders
//  stand). It is a postfix on FormationAI.TickOccasionally: Bannerlord's behaviour decides first, then this
//  adjusts the formation's shape (and, in one case, its movement), so the two never fight over it.
//
//  Infantry with shields:
//    - cavalry charging in (a mounted enemy within 35 m, and enemy riders are a big part of the enemies around)
//        -> square, so riders find no open side;
//    - under arrows/throwing while the enemy foot is still far (over 25 m) -> shield wall;
//    - under arrows for 12 s or more while standing (stop/hold), and the fight is not hopeless
//        -> advance on the enemy, still in shield wall (instead of standing to be shot or ridden down);
//    - enemy foot within 15 m -> back to a line, to fight (only if this code had changed the shape).
//  Archers: enemy riders within 30 m -> loose order (fewer killed per charge). Enemy within 100 m and a
//    friendly infantry group on the field -> Bannerlord's own "behind the infantry" behaviours weigh more.
//  Infantry clearly outnumbering the enemy it fights (power 1.4+, 30+ men) -> wider front, back ranks wrap round.
//  Cavalry (not horse archers): when free, ride for the nearest big enemy archer group (up to 40 s), then
//    Bannerlord leads again. v6: with no archers to hunt, they hit the biggest enemy foot group our infantry is
//    holding (hammer and anvil).
//  Each change holds at least 6 s (no flicker). Sieges are left to Bannerlord's siege AI.
//  The player's own infantry in a plain line: shields up under arrows while carrying out his orders, down
//    again when the enemy is close (his orders and any shape he picks always stand).
//  Sieges: every 10 s a short line of what each AI group does goes with the player's report (for the siege work).
//  Each decision is counted; the count goes to the player's own aurelion.log once a minute.
//
//  v6 (05/12/2026) — the whole army thinks, not only each group:
//  - Bannerlord gives an AI army its battle plans ("tactics") by its general's Tactics skill: under 20 only
//    "everybody charge", 50+ for the cavalry charge / ring / choke point. Most lords got only the charge. Now every
//    AI army in a field battle gets the full set and Bannerlord picks the plan that fits the fight (its own weights:
//    the force ratio, troop mix, the ground): stronger -> full attack / cavalry charge / ranged harassment, weaker
//    defender -> defensive line / engagement / ring / choke point. The attacker gets no defensive plan (a battle where
//    both sides wait would never start); nobody gets the coordinated retreat (an AI army does not run away).
//  - The same plans for the player's army when his commander falls (also when it had no team AI at all: one is
//    created), so it fights as one army instead of one blind charge.
//  - When a general falls (AI or player), his army re-plans at once with what is left (Bannerlord waits up to 10 s).
//  - Every 30 s in a battle the player's game reports each army's plan, strength and general to the server
//    (aurelion.log "Battle AI[...]"), so it can be checked from the server.
//
//  v7 (05/12/2026, Ahmed: "the moment the commander dies, decide at once, and all the AI must work as one system"):
//  - No waiting. The instant a general or a group captain falls (the agent-removed event, not a timer), that army
//    throws away its plan and picks a new one from what is left (TeamAI.ResetTactic(false): Bannerlord's
//    MakeDecision runs right then), and each of its AI groups re-runs our formation logic at once (the 6 s
//    no-flicker hold is dropped for that moment). Same when the balance of the fight swings hard (strength changes
//    by 0.3 or more since the last plan) or an army loses a whole group.
//  - One plan per side: all AI armies on the same side (a lord's army and his allies, or the player's army after
//    its commander fell and the allies) follow the plan of the side's biggest AI army. Every half second, an army
//    whose plan differs is put on the same plan (if it has it). A real player who still commands keeps his orders.
//
//  v8 (09/12/2026) — fixes found in the server's "Battle AI[...]" lines (every army "plan -, general down", hundreds of
//  re-plans per battle):
//  - TeamAIComponent.CurrentTactic is protected: our public-only lookup always read null. So the report showed no plan,
//    and "one plan per side" never did anything (it saw no plan to copy). Read/written now with AccessTools.
//  - Agent.IsActive is a method, not a property: every general looked dead and a real player never looked in
//    command (that would have let "one plan per side" override a player's own orders once the plan read worked).
//  - "Balance swing" compared RemainingPowerRatio, which runs from 0 to over 1000: tiny changes passed 0.3, so every
//    army threw its plan away every 5 s and re-formed (the AI kept restarting its orders). Now it compares the side's
//    share of the fight (ratio / (1 + ratio), 0..1) and needs a real swing (Studio, default 20 points), at most once per 15 s.
//  - Studio rule "battleAi" (المعارك): switched off there -> all of this off; its options turn each part on/off.
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class Tactics
    {
        public const int Version = 10;   // v10 (09/12): hideouts left to the game (crash after the hero fell in the boss fight)
        class St { public string Shape = ""; public float ChangedAt = -100; public float UnderFireSince = -1, LastFire = -100; public bool Advanced; public object Target; public float TargetAt = -100; public bool Wide; public float WideAt = -100; }
        static readonly ConditionalWeakTable<object, St> states = new ConditionalWeakTable<object, St>();

        static FieldInfo aiFormation, fMovement, moEnum;
        static PropertyInfo pAiControlled, pQuery, pCount, pArr, pArrEnum;
        static PropertyInfo qInfantry, qRanged, qShieldRatio, qUnderRanged, qUnderRatio, qClosestAgent, qLocalEnemies, qPowerRatio, qUnderCavCharge;
        static PropertyInfo agPos3, agMount, agTeam;
        static MethodInfo setArr, setMove;
        static object arrSquare, arrShield, arrLine, arrLoose, moAdvance;
        static PropertyInfo missionCurrent, missionSiege, missionTime;
        static bool ready, failed;
        static int changes;

        public static int TryPatch(Harmony h)
        {
            try
            {
                var fai = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.FormationAI");
                if (fai == null) return 0;
                var tick = AccessTools.Method(fai, "TickOccasionally", new[] { typeof(float) });
                if (tick == null) { Log.W("Tactics: FormationAI.TickOccasionally not found, tactics OFF"); return -1; }
                h.Patch(tick, new HarmonyMethod(typeof(Tactics).GetMethod("TickPrefix", BindingFlags.Static | BindingFlags.Public)), new HarmonyMethod(typeof(Tactics).GetMethod("TickPostfix", BindingFlags.Static | BindingFlags.Public)));
                var mcl = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.MissionCombatantsLogic");
                var es = mcl == null ? null : AccessTools.Method(mcl, "EarlyStart");
                if (es != null) { h.Patch(es, null, new HarmonyMethod(typeof(Tactics).GetMethod("EarlyStartPostfix", BindingFlags.Static | BindingFlags.Public))); Log.W("Tactics v6: every AI army gets the full set of battle plans"); }
                else Log.W("Tactics: MissionCombatantsLogic.EarlyStart not found, armies keep Bannerlord's plans");
                Log.W("Tactics v" + Version + ": smarter AI formations ready (field battles, AI-commanded formations only)");
                return 1;
            }
            catch (Exception e) { Log.W("Tactics setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static bool Init(object formation)
        {
            if (ready) return true;
            if (failed) return false;
            try
            {
                var asm = formation.GetType().Assembly;
                var fT = formation.GetType();
                aiFormation = AccessTools.Field(asm.GetType("TaleWorlds.MountAndBlade.FormationAI"), "_formation");
                pAiControlled = fT.GetProperty("IsAIControlled"); pQuery = fT.GetProperty("QuerySystem"); pCount = fT.GetProperty("CountOfUnits"); pArr = fT.GetProperty("ArrangementOrder");
                fMovement = AccessTools.Field(fT, "_movementOrder");
                var aoT = asm.GetType("TaleWorlds.MountAndBlade.ArrangementOrder"); var moT = asm.GetType("TaleWorlds.MountAndBlade.MovementOrder");
                setArr = fT.GetMethod("SetArrangementOrder", new[] { aoT }); setMove = fT.GetMethod("SetMovementOrder", new[] { moT });
                arrSquare = aoT.GetField("ArrangementOrderSquare").GetValue(null); arrShield = aoT.GetField("ArrangementOrderShieldWall").GetValue(null);
                arrLine = aoT.GetField("ArrangementOrderLine").GetValue(null); arrLoose = aoT.GetField("ArrangementOrderLoose").GetValue(null);
                pArrEnum = null; var oe = aoT.GetField("OrderEnum");
                moAdvance = moT.GetField("MovementOrderAdvance").GetValue(null); moEnum = moT.GetField("OrderEnum");
                var qT = asm.GetType("TaleWorlds.MountAndBlade.FormationQuerySystem");
                qInfantry = qT.GetProperty("IsInfantryFormation"); qRanged = qT.GetProperty("IsRangedFormation"); qShieldRatio = qT.GetProperty("HasShieldUnitRatio");
                qUnderRanged = qT.GetProperty("IsUnderRangedAttack"); qUnderRatio = qT.GetProperty("UnderRangedAttackRatio"); qClosestAgent = qT.GetProperty("ClosestEnemyAgent");
                qLocalEnemies = qT.GetProperty("LocalEnemyUnits"); qPowerRatio = qT.GetProperty("LocalPowerRatio"); qUnderCavCharge = qT.GetProperty("IsUnderCavalryChargeFromFront");
                var agT = asm.GetType("TaleWorlds.MountAndBlade.Agent");
                agPos3 = agT.GetProperty("Position"); agMount = agT.GetProperty("HasMount");
                var mT = asm.GetType("TaleWorlds.MountAndBlade.Mission");
                missionCurrent = mT.GetProperty("Current", BindingFlags.Static | BindingFlags.Public); missionSiege = mT.GetProperty("IsSiegeBattle"); missionTime = mT.GetProperty("CurrentTime");
                arrEnumField = oe;
                qCav = qT.GetProperty("IsCavalryFormation"); qRangedCav = qT.GetProperty("IsRangedCavalryFormation");
                fTeam = fT.GetField("Team"); mTeams = mT.GetProperty("Teams");
                var tT = asm.GetType("TaleWorlds.MountAndBlade.Team");
                teamIsEnemy = tT.GetMethod("IsEnemyOf", new[] { tT }); teamForms = tT.GetProperty("FormationsIncludingEmpty");
                moChargeTo = moT.GetMethod("MovementOrderChargeToTarget", BindingFlags.Static | BindingFlags.Public, null, new[] { fT }, null);
                moTarget = moT.GetProperty("TargetFormation");
                aiBehaviors = AccessTools.Field(asm.GetType("TaleWorlds.MountAndBlade.FormationAI"), "_behaviors");
                bcWeight = asm.GetType("TaleWorlds.MountAndBlade.BehaviorComponent").GetProperty("WeightFactor");
                var foT = asm.GetType("TaleWorlds.MountAndBlade.FormOrder");
                setForm = fT.GetMethod("SetFormOrder", new[] { foT, typeof(bool) }); pForm = fT.GetProperty("FormOrder");
                formWide = foT.GetField("FormOrderWide").GetValue(null); formWider = foT.GetField("FormOrderWider").GetValue(null); formEnum = foT.GetField("OrderEnum");
                ready = aiFormation != null && pAiControlled != null && pQuery != null && setArr != null && setMove != null && fMovement != null && moEnum != null && qInfantry != null && qClosestAgent != null && agPos3 != null && missionCurrent != null && oe != null;
                if (!ready) { failed = true; Log.W("Tactics: Bannerlord's formation code is not what this code expects, tactics OFF"); }
                return ready;
            }
            catch (Exception e) { failed = true; Log.W("Tactics init: " + (e.InnerException ?? e).Message); return false; }
        }
        // mTeams is filled by Init(formation); before the first formation tick it can be taken from the mission itself
        static bool Init0(object m) { if (mTeams == null) mTeams = m.GetType().GetProperty("Teams"); return mTeams != null; }
        static FieldInfo arrEnumField, fTeam;
        static PropertyInfo qCav, qRangedCav, mTeams, teamForms, moTarget;
        static MethodInfo teamIsEnemy, moChargeTo;
        static PropertyInfo agFormation;
        static FieldInfo aiBehaviors, formEnum; static PropertyInfo bcWeight, pForm; static MethodInfo setForm; static object formWide, formWider;

        static object lastMission; static bool siege;
        public static void TickPostfix(object __instance)
        {
            if (failed || !Enabled || !cFormations) return;
            try
            {
                var f = aiFormation != null ? aiFormation.GetValue(__instance) : AccessTools.Field(__instance.GetType(), "_formation").GetValue(__instance);
                if (f == null || !Init(f)) return;
                if (!(bool)pAiControlled.GetValue(f, null)) return;
                if ((int)pCount.GetValue(f, null) < 8) return;
                var m = missionCurrent.GetValue(null, null);
                if (m == null) return;
                if (!ReferenceEquals(m, lastMission)) { lastMission = m; siege = missionSiege != null && (bool)missionSiege.GetValue(m, null); }
                if (siege || Hideout(m)) return;
                var now = Convert.ToSingle(missionTime.GetValue(m, null));
                var q = pQuery.GetValue(f, null);
                if (q == null) return;
                var st = states.GetValue(f, x => new St());
                bool infantry = (bool)qInfantry.GetValue(q, null), ranged = qRanged != null && (bool)qRanged.GetValue(q, null);
                bool cavalry = qCav != null && (bool)qCav.GetValue(q, null) && !(qRangedCav != null && (bool)qRangedCav.GetValue(q, null));
                if (!infantry && !ranged && !cavalry) return;

                // the closest enemy, and how many of the enemies around ride
                var ca = qClosestAgent.GetValue(q, null);
                float dist = 9999; bool closestMounted = false;
                if (ca != null)
                {
                    var myPos = FormationPos(f, q);
                    var p = agPos3.GetValue(ca, null);
                    float dx = F(p, "x") - myPos[0], dy = F(p, "y") - myPos[1];
                    dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    closestMounted = agMount != null && (bool)agMount.GetValue(ca, null);
                }
                int enemies = 0, riders = 0;
                var le = qLocalEnemies == null ? null : qLocalEnemies.GetValue(q, null) as IEnumerable;
                if (le != null && agMount != null) foreach (var a in le) { if (a == null) continue; enemies++; if ((bool)agMount.GetValue(a, null)) riders++; }
                float riderShare = enemies > 0 ? (float)riders / enemies : 0;
                bool underFire = (qUnderRanged != null && (bool)qUnderRanged.GetValue(q, null)) || (qUnderRatio != null && Convert.ToSingle(qUnderRatio.GetValue(q, null)) > 0.15f);
                if (underFire) { if (st.UnderFireSince < 0) st.UnderFireSince = now; } else st.UnderFireSince = -1;

                if (cavalry) { Cavalry(f, q, st, m, now, dist); return; }

                string want = null;
                if (infantry)
                {
                    var shields = qShieldRatio == null ? 1f : Convert.ToSingle(qShieldRatio.GetValue(q, null));
                    bool cavCharge = (qUnderCavCharge != null && (bool)qUnderCavCharge.GetValue(q, null)) || (closestMounted && dist < 35 && riderShare >= 0.4f);
                    if (cavCharge) want = "square";
                    else if (dist < 15) want = st.Shape.Length > 0 ? "line" : null;
                    else if (underFire && dist > 25 && shields >= 0.4f) want = "shieldwall";
                    else if (st.Shape == "square" && !(closestMounted && dist < 60)) want = "line";
                    // standing under fire: advance in shield wall (unless the fight is hopeless), and keep advancing
                    // until the enemy is close or the arrows stop for 5 s
                    var mo = fMovement.GetValue(f);
                    var oe = Convert.ToString(moEnum.GetValue(mo));
                    if (underFire) st.LastFire = now;
                    if (!st.Advanced && want == "shieldwall" && st.UnderFireSince >= 0 && now - st.UnderFireSince >= 12)
                    {
                        var power = qPowerRatio == null ? 1f : Convert.ToSingle(qPowerRatio.GetValue(q, null));
                        if (power >= 0.7f && (oe == "Stop" || oe == "Move" || oe == "Invalid") && dist < 160) { st.Advanced = true; changes++; Announce(f, m, "advance", "infantry"); }
                    }
                    if (st.Advanced && (dist < 15 || now - st.LastFire > 5 || cavCharge)) st.Advanced = false;
                    if (st.Advanced && oe != "Advance" && oe != "Charge" && oe != "ChargeToTarget") setMove.Invoke(f, new[] { moAdvance });
                    Wrap(f, q, st, now, dist, cavCharge);
                }
                else if (ranged)
                {
                    if (closestMounted && dist < 30 && riderShare >= 0.3f) want = "loose";
                    else if (st.Shape == "loose") want = "line";
                }
                if (want == null || want == st.Shape) { if (want != null) Keep(f, want); return; }
                if (now - st.ChangedAt < 6 && st.Shape.Length > 0) { Keep(f, st.Shape); return; }
                st.Shape = want == "line" ? "" : want; st.ChangedAt = now;
                Apply(f, want);
                changes++;
                Announce(f, m, want, infantry ? "infantry" : "archers");
            }
            catch { }
        }

        // Infantry that clearly outnumbers the enemy it is fighting spreads into a wider front, so the men in the
        // back ranks come round the sides instead of standing behind their friends. Back to a normal width when the
        // advantage is gone or the fight moved away. Not during a cavalry charge (the square keeps them closed).
        static void Wrap(object f, object q, St st, float now, float dist, bool cavCharge)
        {
            if (setForm == null || pForm == null || formWider == null || formWide == null || formEnum == null) return;
            var power = qPowerRatio == null ? 1f : Convert.ToSingle(qPowerRatio.GetValue(q, null));
            int n = (int)pCount.GetValue(f, null);
            bool want = !cavCharge && dist < 20 && power >= 1.4f && n >= 30;
            bool stop = cavCharge || dist > 40 || power < 1.1f;
            if (!st.Wide && want && now - st.WideAt >= 6) { st.Wide = true; st.WideAt = now; changes++; }
            else if (st.Wide && stop && now - st.WideAt >= 6) { st.Wide = false; st.WideAt = now; SetForm(f, formWide); changes++; return; }
            if (st.Wide) SetForm(f, formWider);
        }
        static void SetForm(object f, object order)
        {
            var cur = pForm.GetValue(f, null);
            if (cur != null && Equals(formEnum.GetValue(cur), formEnum.GetValue(order))) return;
            setForm.Invoke(f, new object[] { order, true });
        }

        // Archers fall back behind their own infantry when the enemy comes on: before Bannerlord picks the
        // archers' behaviour, its own "skirmish screened by infantry" / "fire from infantry cover" behaviours
        // get more weight (only if the tactic gave the formation those behaviours, and only if a friendly
        // infantry group of 15+ is on the field).
        public static void TickPrefix(object __instance)
        {
            if (failed || !Enabled || !cFormations || !ready) return;
            try
            {
                var f = aiFormation.GetValue(__instance);
                if (f == null || !(bool)pAiControlled.GetValue(f, null) || (int)pCount.GetValue(f, null) < 8) return;
                var m = missionCurrent.GetValue(null, null);
                if (m == null) return;
                if (!ReferenceEquals(m, lastMission)) { lastMission = m; siege = missionSiege != null && (bool)missionSiege.GetValue(m, null); }
                if (siege) return;
                var q = pQuery.GetValue(f, null);
                if (q == null || !(bool)qRanged.GetValue(q, null)) return;
                if (qRangedCav != null && (bool)qRangedCav.GetValue(q, null)) return;
                var ca = qClosestAgent.GetValue(q, null);
                if (ca == null) return;
                var myPos = FormationPos(f, q); var p = agPos3.GetValue(ca, null);
                float dx = F(p, "x") - myPos[0], dy = F(p, "y") - myPos[1];
                if (dx * dx + dy * dy > 100f * 100f) return;
                var team = fTeam.GetValue(f);
                var forms = team == null ? null : teamForms.GetValue(team, null) as IEnumerable;
                bool cover = false;
                if (forms != null)
                    foreach (var of in forms)
                    {
                        if (of == null || ReferenceEquals(of, f) || (int)pCount.GetValue(of, null) < 15) continue;
                        var oq = pQuery.GetValue(of, null);
                        if (oq != null && (bool)qInfantry.GetValue(oq, null)) { cover = true; break; }
                    }
                if (!cover) return;
                var list = aiBehaviors == null ? null : aiBehaviors.GetValue(__instance) as IEnumerable;
                if (list == null || bcWeight == null) return;
                foreach (var b in list)
                {
                    if (b == null) continue;
                    var n = b.GetType().Name;
                    if (n != "BehaviorScreenedSkirmish" && n != "BehaviorFireFromInfantryCover") continue;
                    var w = Convert.ToSingle(bcWeight.GetValue(b, null));
                    if (w < 2.5f) bcWeight.SetValue(b, 2.5f, null);
                }
            }
            catch { }
        }

        // Cavalry: when not already fighting, ride for the nearest big enemy archer group (archers die fast to a
        // charge and are what kills infantry). Keeps the target up to 40 s, drops it when the archers are almost
        // gone, when the riders are caught in a fight, or when the fight around them is lost. Then Bannerlord leads again.
        static void Cavalry(object f, object q, St st, object m, float now, float dist)
        {
            if (fTeam == null || mTeams == null || teamIsEnemy == null || teamForms == null || moChargeTo == null || moTarget == null) return;
            var power = qPowerRatio == null ? 1f : Convert.ToSingle(qPowerRatio.GetValue(q, null));
            if (st.Target != null)
            {
                bool drop = (int)pCount.GetValue(st.Target, null) < 5 || now - st.TargetAt > 40 || power < 0.5f;
                if (!drop && dist < 12)
                {
                    // the closest enemy is not one of the archers we ride for: we got caught on the way
                    var ca = qClosestAgent.GetValue(q, null);
                    if (agFormation == null && ca != null) agFormation = ca.GetType().GetProperty("Formation");
                    var cf = ca == null || agFormation == null ? null : agFormation.GetValue(ca, null);
                    drop = cf != null && !ReferenceEquals(cf, st.Target);
                }
                if (drop) { st.Target = null; st.TargetAt = now; return; }
                var mo = fMovement.GetValue(f);
                if (!ReferenceEquals(moTarget.GetValue(mo, null), st.Target)) fSetChargeTo(f, st.Target);
                return;
            }
            if (now - st.TargetAt < 10 || dist < 25 || power < 0.8f) return;
            var myTeam = fTeam.GetValue(f);
            var my = FormationPos(f, q);
            object best = null; float bestD = 250f * 250f;
            foreach (var t in (IEnumerable)mTeams.GetValue(m, null))
            {
                if (t == null || ReferenceEquals(t, myTeam) || !(bool)teamIsEnemy.Invoke(myTeam, new[] { t })) continue;
                var forms = teamForms.GetValue(t, null) as IEnumerable;
                if (forms == null) continue;
                foreach (var ef in forms)
                {
                    if (ef == null || (int)pCount.GetValue(ef, null) < 10) continue;
                    var eq = pQuery.GetValue(ef, null);
                    if (eq == null || !(bool)qRanged.GetValue(eq, null)) continue;
                    var p = FormationPos(ef, eq);
                    float dx = p[0] - my[0], dy = p[1] - my[1], d2 = dx * dx + dy * dy;
                    if (d2 < bestD) { bestD = d2; best = ef; }
                }
            }
            string how = "charge";
            if (best == null) { best = Anvil(f, myTeam, m, my); how = "flank"; }   // v6: no archers to hunt -> hit the enemy our infantry is holding
            if (best == null) return;
            st.Target = best; st.TargetAt = now;
            fSetChargeTo(f, best);
            changes++;
            Announce(f, m, how, "cavalry");
        }

        // v6 hammer and anvil: the biggest enemy foot group that is locked in a fight with our own infantry (within 25 m
        // of one of our infantry groups of 15+), not further than 220 m from the riders. The riders hit it while it is busy.
        static object Anvil(object f, object myTeam, object m, float[] my)
        {
            var ours = new List<float[]>();
            var myForms = teamForms.GetValue(myTeam, null) as IEnumerable;
            if (myForms == null) return null;
            foreach (var of in myForms)
            {
                if (of == null || ReferenceEquals(of, f) || (int)pCount.GetValue(of, null) < 15) continue;
                var oq = pQuery.GetValue(of, null);
                if (oq != null && (bool)qInfantry.GetValue(oq, null)) ours.Add(FormationPos(of, oq));
            }
            if (ours.Count == 0) return null;
            object best = null; int bestN = 0;
            foreach (var t in (IEnumerable)mTeams.GetValue(m, null))
            {
                if (t == null || ReferenceEquals(t, myTeam) || !(bool)teamIsEnemy.Invoke(myTeam, new[] { t })) continue;
                var forms = teamForms.GetValue(t, null) as IEnumerable;
                if (forms == null) continue;
                foreach (var ef in forms)
                {
                    if (ef == null) continue;
                    int n = (int)pCount.GetValue(ef, null);
                    if (n < 15 || n <= bestN) continue;
                    var eq = pQuery.GetValue(ef, null);
                    if (eq == null || !(bool)qInfantry.GetValue(eq, null)) continue;
                    var p = FormationPos(ef, eq);
                    float dx = p[0] - my[0], dy = p[1] - my[1];
                    if (dx * dx + dy * dy > 220f * 220f) continue;
                    bool locked = false;
                    foreach (var o in ours) { float ox = p[0] - o[0], oy = p[1] - o[1]; if (ox * ox + oy * oy < 25f * 25f) { locked = true; break; } }
                    if (locked) { best = ef; bestN = n; }
                }
            }
            return best;
        }
        static void fSetChargeTo(object f, object target)
        {
            var order = moChargeTo.Invoke(null, new[] { target });
            setMove.Invoke(f, new[] { order });
        }

        // The formation's captain shouts the order (Bannerlord's own order voices), only on the PC that runs him
        // (Coop passes his voice on), and on the player's side the order shows as a line on screen
        // (the player's troops are AI-led only after his commander fell). At most one line every 4 s.
        static PropertyInfo fCaptain, agCtl, mPlayerTeam; static Type voiceT; static object noPrediction; static MethodInfo makeVoice;
        static float lastSay = -100;
        static void Announce(object f, object m, string what, string who)
        {
            try
            {
                if (fCaptain == null)
                {
                    var asm = f.GetType().Assembly;
                    fCaptain = f.GetType().GetProperty("Captain"); mPlayerTeam = m.GetType().GetProperty("PlayerTeam");
                    voiceT = asm.GetType("TaleWorlds.MountAndBlade.SkinVoiceManager+VoiceType");
                    var predT = asm.GetType("TaleWorlds.MountAndBlade.SkinVoiceManager+CombatVoiceNetworkPredictionType");
                    noPrediction = predT == null ? null : Enum.Parse(predT, "NoPrediction");
                    var svT = asm.GetType("TaleWorlds.MountAndBlade.SkinVoiceManager+SkinVoiceType");
                    var agT = asm.GetType("TaleWorlds.MountAndBlade.Agent");
                    agCtl = agT.GetProperty("Controller");
                    makeVoice = svT == null || predT == null ? null : agT.GetMethod("MakeVoice", new[] { svT, predT });
                }
                var vname = what == "square" ? "FormSquare" : what == "shieldwall" ? "FormShieldWall" : what == "loose" ? "FormLoose" : what == "line" ? "FormLine" : what == "advance" ? "Advance" : "Charge";   // flank: Charge
                var cap = fCaptain == null ? null : fCaptain.GetValue(f, null);
                if (cap != null && makeVoice != null && voiceT != null && noPrediction != null)
                {
                    var ctl = agCtl == null ? "" : Convert.ToString(agCtl.GetValue(cap, null));
                    var vf = voiceT.GetField(vname, BindingFlags.Static | BindingFlags.Public);
                    if ((ctl == "AI" || ctl == "Player") && vf != null) makeVoice.Invoke(cap, new[] { vf.GetValue(null), noPrediction });
                }
                if (mPlayerTeam == null || fTeam == null || !ReferenceEquals(fTeam.GetValue(f), mPlayerTeam.GetValue(m, null))) return;
                var now = Convert.ToSingle(missionTime.GetValue(m, null));
                if (now - lastSay < 4) return;
                lastSay = now;
                string ar = who == "infantry" ? "المشاة" : who == "archers" ? "الرماة" : "الخيالة";
                string en = who == "infantry" ? "Infantry" : who == "archers" ? "Archers" : "Cavalry";
                string aa = what == "square" ? "شكّلوا مربع، خيالة جاية!" : what == "shieldwall" ? "حيطة دروع!" : what == "loose" ? "اتفرقوا!" : what == "line" ? "صف واحد، اشتبكوا!" : what == "advance" ? "تقدموا بالدروع!" : what == "flank" ? "التفوا واضربوهم من الجنب!" : "اهجموا على رماة العدو!";
                string ee = what == "square" ? "form square, cavalry incoming!" : what == "shieldwall" ? "shield wall!" : what == "loose" ? "loose formation!" : what == "line" ? "form line, engage!" : what == "advance" ? "advance under shields!" : what == "flank" ? "hit them in the flank!" : "charge their archers!";
                Battle.Say(UiText.L(en + ": " + ee, ar + ": " + aa));
            }
            catch { }
        }

        // keep our shape after Bannerlord's behaviour ran (it may set its own every tick)
        static void Keep(object f, string shape) { if (shape.Length > 0 && shape != "line") Apply(f, shape); }
        static void Apply(object f, string shape)
        {
            var target = shape == "square" ? arrSquare : shape == "shieldwall" ? arrShield : shape == "loose" ? arrLoose : arrLine;
            var cur = pArr.GetValue(f, null);
            if (cur != null && Equals(arrEnumField.GetValue(cur), arrEnumField.GetValue(target))) return;
            setArr.Invoke(f, new[] { target });
        }

        static PropertyInfo fCachedPos;
        static float[] FormationPos(object f, object q)
        {
            if (fCachedPos == null) fCachedPos = f.GetType().GetProperty("CachedAveragePosition") ?? f.GetType().GetProperty("CurrentPosition");
            var v = fCachedPos == null ? null : fCachedPos.GetValue(f, null);
            return new[] { F(v, "x"), F(v, "y") };
        }
        static float F(object v, string field)
        {
            if (v == null) return 0;
            var t = v.GetType();
            var fi = t.GetField(field) ?? t.GetField(field.ToUpperInvariant());
            if (fi != null) return Convert.ToSingle(fi.GetValue(v));
            var p = t.GetProperty(field.ToUpperInvariant()) ?? t.GetProperty(field);
            return p == null ? 0 : Convert.ToSingle(p.GetValue(v, null));
        }

        // ---- the player's own formations: his orders always stand; while they carry them out, infantry in a plain
        //      line raise their shields under arrows (shield wall) and lower them again when the enemy is close or the
        //      arrows stop. If the player picked any other shape himself, nothing is changed. Every second, on the
        //      player's PC (his troops run there).
        class Ps { public bool Raised; public float LastFire = -100; }
        static readonly ConditionalWeakTable<object, Ps> pstates = new ConditionalWeakTable<object, Ps>();
        static DateTime nextAssist = DateTime.MinValue;
        static FieldInfo fIndexP;
        public static void ClientTick()
        {
            Stats();
            ReadCfg();
            if (!Enabled || failed) return;
            var nowUtc = DateTime.UtcNow;
            if (nowUtc >= nextArmy)
            {   // the armies' check runs every half second (its own timer), before the 1 s player assist below
                try
                {
                    var mA = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                    var ma = mA == null ? null : mA.GetProperty("Current", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
                    if (ma != null && Init0(ma)) Armies(ma);
                }
                catch { }
            }
            if (nowUtc < nextAssist) return;
            nextAssist = nowUtc.AddSeconds(1);
            if (!cShields) { if (siege) { try { var mS = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission"); var mm = mS == null ? null : mS.GetProperty("Current", BindingFlags.Static | BindingFlags.Public).GetValue(null, null); if (mm != null) SiegeLook(mm); } catch { } } return; }
            try
            {
                var mT = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                var m = mT == null ? null : mT.GetProperty("Current", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
                if (m == null) { SiegeReport = null; return; }
                if (Hideout(m)) return;   // v10
                var team = mT.GetProperty("PlayerTeam").GetValue(m, null);
                if (team == null) return;
                var forms = team.GetType().GetProperty("FormationsIncludingEmpty").GetValue(team, null) as IEnumerable;
                if (forms == null) return;
                foreach (var f in forms)
                {
                    if (f == null) continue;
                    if (!Init(f)) return;
                    if (!ReferenceEquals(m, lastMission)) { lastMission = m; siege = missionSiege != null && (bool)missionSiege.GetValue(m, null); }
                    if ((int)pCount.GetValue(f, null) < 8 || (bool)pAiControlled.GetValue(f, null)) continue;
                    var q = pQuery.GetValue(f, null);
                    if (q == null || !(bool)qInfantry.GetValue(q, null)) continue;
                    var now = Convert.ToSingle(missionTime.GetValue(m, null));
                    var ps = pstates.GetValue(f, x => new Ps());
                    // v9b (Ahmed): no automatic square for the player's troops. A living player's order and shape are
                    // carried out as he gave them; only the optional shield raise below (Studio, off by default) touches them.
                    var shields = qShieldRatio == null ? 1f : Convert.ToSingle(qShieldRatio.GetValue(q, null));
                    if (shields < 0.4f) continue;
                    bool underFire = (qUnderRanged != null && (bool)qUnderRanged.GetValue(q, null)) || (qUnderRatio != null && Convert.ToSingle(qUnderRatio.GetValue(q, null)) > 0.15f);
                    if (underFire) ps.LastFire = now;
                    float dist = 9999;
                    var ca = qClosestAgent.GetValue(q, null);
                    if (ca != null) { var my = FormationPos(f, q); var p = agPos3.GetValue(ca, null); float dx = F(p, "x") - my[0], dy = F(p, "y") - my[1]; dist = (float)Math.Sqrt(dx * dx + dy * dy); }
                    var cur = Convert.ToString(arrEnumField.GetValue(pArr.GetValue(f, null)));
                    if (!ps.Raised)
                    {
                        if (underFire && dist > 25 && cur == "Line") { Apply(f, "shieldwall"); ps.Raised = true; changes++; }
                    }
                    else
                    {
                        if (cur != "ShieldWall") { ps.Raised = false; continue; }   // the player changed the shape himself: his choice stands
                        if (dist < 15 || now - ps.LastFire > 5) { Apply(f, "line"); ps.Raised = false; changes++; }
                    }
                }
                if (siege) SiegeLook(m);
            }
            catch { }
        }

        // ---- sieges: what every AI group is doing (the base for the siege defence work), sent with the 10 s report
        public static string SiegeReport;
        static DateTime nextSiegeLook = DateTime.MinValue;
        static PropertyInfo aiActive; static PropertyInfo fAI;
        static void SiegeLook(object m)
        {
            if (DateTime.UtcNow < nextSiegeLook) return;
            nextSiegeLook = DateTime.UtcNow.AddSeconds(10);
            var sb = new System.Text.StringBuilder();
            foreach (var t in (IEnumerable)mTeams.GetValue(m, null))
            {
                if (t == null) continue;
                var side = Convert.ToString(t.GetType().GetProperty("Side").GetValue(t, null));
                var forms = teamForms.GetValue(t, null) as IEnumerable;
                if (forms == null) continue;
                foreach (var f in forms)
                {
                    if (f == null) continue;
                    var n = (int)pCount.GetValue(f, null);
                    if (n < 5) continue;
                    if (fAI == null) { fAI = f.GetType().GetProperty("AI"); fIndexP = f.GetType().GetField("FormationIndex"); }
                    var ai = fAI == null ? null : fAI.GetValue(f, null);
                    if (aiActive == null && ai != null) aiActive = ai.GetType().GetProperty("ActiveBehavior");
                    var beh = ai == null || aiActive == null ? null : aiActive.GetValue(ai, null);
                    var mo = Convert.ToString(moEnum.GetValue(fMovement.GetValue(f)));
                    var arr = Convert.ToString(arrEnumField.GetValue(pArr.GetValue(f, null)));
                    if (sb.Length > 0) sb.Append("; ");
                    sb.Append(side).Append("/").Append(fIndexP == null ? "?" : Convert.ToString(fIndexP.GetValue(f))).Append(" ").Append(n)
                      .Append((bool)pAiControlled.GetValue(f, null) ? " AI " : " player ").Append(beh == null ? "-" : beh.GetType().Name.Replace("Behavior", ""))
                      .Append(" ").Append(mo).Append(" ").Append(arr);
                }
            }
            SiegeReport = sb.Length > 600 ? sb.ToString(0, 600) : sb.ToString();
        }

        // ---- v6: battle plans for the whole army -------------------------------------------------------------
        static readonly string[] PlansAll = { "TacticCharge", "TacticFullScaleAttack", "TacticRangedHarrassmentOffensive", "TacticFrontalCavalryCharge" };
        static readonly string[] PlansDefender = { "TacticDefensiveEngagement", "TacticDefensiveLine", "TacticDefensiveRing", "TacticHoldChokePoint" };
        static int plansGiven;

        // after Bannerlord gave each army its plans (by the general's skill): field battles get the full set
        public static void EarlyStartPostfix()
        {
            ReadCfg();
            if (!Enabled || !cPlans) return;
            try
            {
                var mT = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                var m = mT == null ? null : mT.GetProperty("Current", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
                if (m == null || !FieldBattle(m)) return;
                int n = 0;
                foreach (var t in (IEnumerable)mT.GetProperty("Teams").GetValue(m, null))
                {
                    if (t == null) continue;
                    var has = t.GetType().GetProperty("HasTeamAi");
                    if (has == null || !(bool)has.GetValue(t, null)) continue;
                    if (GivePlans(t)) n++;
                }
                if (n > 0) { plansGiven += n; Log.W("Tactics: " + n + " arm(ies) got the full set of battle plans"); }
            }
            catch (Exception e) { Log.W("Tactics plans: " + (e.InnerException ?? e).Message); }
        }

        // v10 (09/12): hideouts are Coop's own missions (stealth, the boss talk, the duel or the boss fight with its own
        // rules). Players crashed there right after their hero fell in the boss fight, when the commander code gave the
        // player's team a battle team AI and plans the hideout was never built for. Hideouts are left to the game now:
        // no plans, no formation changes, no take-over, no Studio battle levels.
        static object hideoutMission; static bool hideoutVal;
        public static bool Hideout(object m)
        {
            if (m == null) return false;
            if (ReferenceEquals(m, hideoutMission)) return hideoutVal;
            bool h = false;
            try
            {
                var sn = m.GetType().GetProperty("SceneName");
                var name = sn == null ? null : sn.GetValue(m, null) as string;
                if (name != null && name.IndexOf("hideout", StringComparison.OrdinalIgnoreCase) >= 0) h = true;
                if (!h)
                {
                    var bs = m.GetType().GetProperty("MissionBehaviors");
                    var list = bs == null ? null : bs.GetValue(m, null) as IEnumerable;
                    if (list != null) foreach (var b in list) if (b != null && b.GetType().Name.IndexOf("Hideout", StringComparison.Ordinal) >= 0) { h = true; break; }
                }
            }
            catch { }
            hideoutMission = m; hideoutVal = h;
            return h;
        }

        static bool FieldBattle(object m)
        {
            if (Hideout(m)) return false;
            Func<string, bool> b = name => { var p = m.GetType().GetProperty(name); return p != null && p.GetValue(m, null) is bool && (bool)p.GetValue(m, null); };
            return !b("IsSiegeBattle") && !b("IsSallyOutBattle") && !b("IsNavalBattle") && !b("IsNavalRaidBattle");
        }

        // the plans for one army (already has a team AI); then it picks again
        static bool GivePlans(object team)
        {
            var tt = team.GetType(); var asm = tt.Assembly;
            var add = tt.GetMethod("AddTacticOption"); var rem = tt.GetMethod("RemoveTacticOption", new[] { typeof(Type) });
            if (add == null || rem == null) return false;
            var side = Convert.ToString(tt.GetProperty("Side").GetValue(team, null));
            var list = new List<string>(PlansAll);
            // v9: a fallen player's army set to "hold" (BattleAi) gets the defensive plans on either side
            if (side == "Defender" || BattleAi.WantsDefensivePlans(team)) list.AddRange(PlansDefender);
            int added = 0;
            foreach (var name in list)
            {
                var pt = asm.GetType("TaleWorlds.MountAndBlade." + name);
                if (pt == null) continue;
                try
                {
                    rem.Invoke(team, new object[] { pt });   // no double: Bannerlord may have given it already
                    add.Invoke(team, new[] { Activator.CreateInstance(pt, new[] { team }) });
                    added++;
                }
                catch { }
            }
            var ai = G(team, "TeamAI");
            var rt = ai == null ? null : ai.GetType().GetMethod("ResetTactic", new[] { typeof(bool) });
            Replanning = true;
            try
            {
                if (rt != null) rt.Invoke(ai, new object[] { false });   // pick from the full set now
                else { var reset = tt.GetMethod("ResetTactic", Type.EmptyTypes); if (reset != null) reset.Invoke(team, null); }
            }
            finally { Replanning = false; }
            return added > 0;
        }

        // Battle.cs (commander succession): the player's army after its commander fell. It gets a team AI if it had
        // none (Bannerlord only gives one to armies without a player general), then the full plans.
        public static bool TakeOverArmy(object team, object mission)
        {
            try
            {
                if (Hideout(mission)) return false;   // v10: never in a hideout
                var tt = team.GetType(); var asm = tt.Assembly;
                var has = tt.GetProperty("HasTeamAi");
                if (has != null && !(bool)has.GetValue(team, null))
                {
                    var gt = asm.GetType("TaleWorlds.MountAndBlade.TeamAIGeneral");
                    var addAi = tt.GetMethod("AddTeamAI");
                    if (gt == null || addAi == null) return false;
                    var ai = Activator.CreateInstance(gt, new object[] { mission, team, 10f, 1f });
                    var ps = addAi.GetParameters(); var args = new object[ps.Length]; args[0] = ai; for (int i = 1; i < ps.Length; i++) args[i] = false;
                    addAi.Invoke(team, args);
                    Log.W("Tactics: the fallen commander's army got a team AI");
                }
                if (!FieldBattle(mission) || !Enabled || !cPlans)
                {
                    var reset = tt.GetMethod("ResetTactic", Type.EmptyTypes);
                    Replanning = true;
                    try { if (reset != null) reset.Invoke(team, null); } finally { Replanning = false; }
                    return true;
                }
                return GivePlans(team);
            }
            catch (Exception e) { Log.W("Tactics take over: " + (e.InnerException ?? e).Message); return false; }
        }

        // every half second on the player's game: generals are remembered (so their fall is caught the instant it happens),
        // a hard swing of the fight -> re-plan, one plan per side; every 30 s: what each army does
        class Gs { public object General; public bool HadGeneral; public float PlanPower = -1; public int PlanForms = -1; public DateTime PlannedAt = DateTime.MinValue; public DateTime StartTry = DateTime.MinValue; public Type Forced; public DateTime ForcedAt = DateTime.MinValue; public int Fights; }
        static readonly ConditionalWeakTable<object, Gs> gstates = new ConditionalWeakTable<object, Gs>();
        static DateTime nextArmy = DateTime.MinValue, nextArmyReport = DateTime.MinValue;
        public static string ArmyReport;
        static void Armies(object m)
        {
            var now = DateTime.UtcNow;
            if (now < nextArmy) return;
            nextArmy = now.AddMilliseconds(500);
            if (Hideout(m)) return;   // v10
            var teams = mTeams == null ? null : mTeams.GetValue(m, null) as IEnumerable;
            if (teams == null) return;
            bool report = now >= nextArmyReport;
            if (report) nextArmyReport = now.AddSeconds(30);
            var sb = report ? new System.Text.StringBuilder() : null;
            foreach (var t in teams)
            {
                if (t == null) continue;
                var tt = t.GetType();
                var gen = tt.GetProperty("GeneralAgent").GetValue(t, null);
                bool alive = Alive(gen);
                var gs = gstates.GetValue(t, x => new Gs());
                if (gs.HadGeneral && !alive && cInstant) Replan(t, "general");   // caught here only if the removal event was missed
                gs.HadGeneral = alive; if (alive) gs.General = gen;
                // a hard swing (strength +-0.3 since the last plan) or a whole group lost -> re-plan now (at most every 5 s)
                if (HasAi(t))
                {
                    // v9: an AI army on the field with no plan yet (it just arrived, any army: lord, looters, the player's
                    // after his fall) picks one now instead of waiting for Bannerlord's think timer; tried every 2 s
                    if (Tac(G(t, "TeamAI")) == null && LiveForms(t) > 0 && !PlayerCommands(t) && (now - gs.StartTry).TotalSeconds >= 2)
                    { gs.StartTry = now; starts++; Replan(t, "start"); }
                    var qsw = G(t, "QuerySystem");
                    var pwo = qsw == null ? null : G(qsw, "RemainingPowerRatio");
                    float pwr = pwo == null ? -1 : Share(Convert.ToSingle(pwo));
                    int forms = LiveForms(t);
                    if (gs.PlanPower < 0) { gs.PlanPower = pwr; gs.PlanForms = forms; }
                    else if (cInstant && (now - gs.PlannedAt).TotalSeconds >= 15 && pwr >= 0
                        && ((cSwing > 0 && Math.Abs(pwr - gs.PlanPower) >= cSwing) || forms < gs.PlanForms))
                        Replan(t, forms < gs.PlanForms ? "group lost" : "balance swing");
                }
                if (sb == null) continue;
                var qs = G(t, "QuerySystem");
                var cnt = qs == null ? null : G(qs, "MemberCount");
                if (!(cnt is int) || (int)cnt == 0) continue;
                var ai = G(t, "TeamAI");
                var cur = Tac(ai);
                var pw = qs == null ? null : G(qs, "RemainingPowerRatio");
                if (sb.Length > 0) sb.Append(" | ");
                sb.Append(Convert.ToString(G(t, "Side"))).Append(G(t, "IsPlayerTeam") is bool && (bool)G(t, "IsPlayerTeam") ? "(you)" : "")
                  .Append(": ").Append(cnt).Append(" men, plan ").Append(cur == null ? (ai == null ? "player" : "-") : cur.GetType().Name.Replace("Tactic", ""))
                  .Append(", power ").Append(pw == null ? "?" : Convert.ToSingle(pw).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                  .Append(", general ").Append(alive ? "up" : "down");
            }
            if (sb != null && sb.Length > 0) ArmyReport = sb.Append(" | decisions ").Append(changes).Append(", re-plans ").Append(replans).Append(", first plans ").Append(starts).Append(" | ").Append(BattleAi.ReportTail()).ToString();
            if (cOnePlan) try { OnePlanPerSide(teams); } catch { }
        }

        static bool HasAi(object t) { var h = G(t, "HasTeamAi"); return h is bool && (bool)h; }
        static int LiveForms(object t)
        {
            int n = 0;
            var fs = G(t, "FormationsIncludingEmpty") as IEnumerable;
            if (fs != null) foreach (var f in fs) { var c = f == null ? null : G(f, "CountOfUnits"); if (c is int && (int)c > 0) n++; }
            return n;
        }

        // Battle.cs calls this for EVERY agent that leaves the battle (killed, knocked out, fled): a general -> his army
        // re-plans now; a group's captain -> that group decides again now.
        public static void OnAgentRemoved(object agent)
        {
            if (!Enabled || failed || agent == null || !cInstant) return;
            try
            {
                var team = G(agent, "Team");
                if (team == null) return;
                if (Hideout(G(agent, "Mission"))) return;   // v10
                Gs gs;
                bool general = ReferenceEquals(G(team, "GeneralAgent"), agent) || (gstates.TryGetValue(team, out gs) && ReferenceEquals(gs.General, agent));
                if (general) { Replan(team, "general"); return; }
                var f = G(agent, "Formation");
                if (f != null && ReferenceEquals(G(f, "Captain"), agent)) DecideNow(f);
            }
            catch { }
        }

        static int replans, starts;
        // v9: true while our own re-plan runs, so BattleAi's "keep the plan" check lets Bannerlord choose right then
        [ThreadStatic] public static bool Replanning;
        public static object TacOf(object teamAi) { return Tac(teamAi); }
        // throw the plan away and pick again right now, then every AI group of the army decides again right now
        public static void Replan(object team, string why)
        {
            try
            {
                var ai = G(team, "TeamAI");
                if (ai != null)
                {
                    var rt = ai.GetType().GetMethod("ResetTactic", new[] { typeof(bool) });
                    Replanning = true;
                    try { if (rt != null) rt.Invoke(ai, new object[] { false }); }   // CurrentTactic = null, MakeDecision + TickOccasionally now
                    finally { Replanning = false; }
                }
                var fs = G(team, "FormationsIncludingEmpty") as IEnumerable;
                if (fs != null) foreach (var f in fs) { var c = f == null ? null : G(f, "CountOfUnits"); if (c is int && (int)c > 0) DecideNow(f); }
                Gs gs = gstates.GetValue(team, x => new Gs());
                var qs = G(team, "QuerySystem"); var pw = qs == null ? null : G(qs, "RemainingPowerRatio");
                gs.PlanPower = pw == null ? -1 : Share(Convert.ToSingle(pw)); gs.PlanForms = LiveForms(team); gs.PlannedAt = DateTime.UtcNow;
                if (why == "general") { gs.HadGeneral = false; gs.General = null; }
                replans++; changes++;
                lastPlanChange = DateTime.MinValue;   // the side follows at once
                if (why != "general") return;
                var isEnemy = G(team, "IsPlayerEnemy"); var isAlly = G(team, "IsPlayerAlly"); var mine = G(team, "IsPlayerTeam");
                if (isEnemy is bool && (bool)isEnemy) Battle.Say(UiText.L("The enemy general has fallen — they re-form at once!", "قائد العدو وقع — بيعيدوا التشكيل في نفس اللحظة!"));
                else if (isAlly is bool && (bool)isAlly && !(mine is bool && (bool)mine)) Battle.Say(UiText.L("An allied general has fallen — his army re-forms under the AI at once.", "قائد حليف وقع — جيشه بيعيد التشكيل بالذكاء الاصطناعي في نفس اللحظة."));
            }
            catch (Exception e) { Log.W("Tactics re-plan: " + (e.InnerException ?? e).Message); }
        }

        // our formation logic, now, for one AI group (no 6 s hold this time)
        static void DecideNow(object f)
        {
            try
            {
                if (!Init(f) || !(bool)pAiControlled.GetValue(f, null)) return;
                St st; if (states.TryGetValue(f, out st)) { st.ChangedAt = -100; st.TargetAt = -100; st.Target = null; }
                var ai = G(f, "AI");
                if (ai == null) return;
                TickPrefix(ai);
                TickPostfix(ai);
            }
            catch { }
        }

        // one plan per side: the biggest AI army of a side leads; the other AI armies of that side take the same plan
        static DateTime lastPlanChange = DateTime.MinValue;
        static void OnePlanPerSide(IEnumerable teams)
        {
            var bySide = new Dictionary<string, List<object>>();
            foreach (var t in teams)
            {
                if (t == null || !HasAi(t)) continue;
                if (PlayerCommands(t) || HumanGeneral(t)) continue;   // a real player still in command (this PC's or another player's army): his orders stand
                var side = Convert.ToString(G(t, "Side"));
                List<object> l; if (!bySide.TryGetValue(side, out l)) bySide[side] = l = new List<object>();
                l.Add(t);
            }
            foreach (var kv in bySide)
            {
                if (kv.Value.Count < 2) continue;
                object lead = null; int best = -1;
                foreach (var t in kv.Value) { var qs = G(t, "QuerySystem"); var c = qs == null ? null : G(qs, "MemberCount"); int n = c is int ? (int)c : 0; if (n > best) { best = n; lead = t; } }
                var leadPlan = Tac(G(lead, "TeamAI"));
                if (leadPlan == null) continue;
                var pt = leadPlan.GetType();
                foreach (var t in kv.Value)
                {
                    if (ReferenceEquals(t, lead)) continue;
                    var ai = G(t, "TeamAI");
                    if (ai == null) continue;
                    var cur = Tac(ai);
                    if (cur != null && cur.GetType() == pt) continue;
                    // v8: Bannerlord switches back when its own pick weighs 1.5x more; then this army keeps its own plan
                    // (no tug of war that would restart its orders): 20 s between tries, 2 reverts -> leave it this battle
                    var gsx = gstates.GetValue(t, x => new Gs());
                    if (gsx.Fights >= 2) continue;
                    if ((DateTime.UtcNow - gsx.ForcedAt).TotalSeconds < 20) continue;
                    if (gsx.Forced != null && gsx.Forced == pt) gsx.Fights++;
                    if (gsx.Fights >= 2) continue;
                    var avail = AccessTools.Field(ai.GetType(), "_availableTactics");
                    var list = avail == null ? null : avail.GetValue(ai) as IEnumerable;
                    object same = null;
                    if (list != null) foreach (var o in list) { var tac = o == null ? null : (G(o, "Tactic") ?? o); if (tac != null && tac.GetType() == pt) { same = tac; break; } }
                    if (same == null) continue;
                    var set = AccessTools.Property(ai.GetType(), "CurrentTactic");
                    var sm = set == null ? null : set.GetSetMethod(true);
                    if (sm == null) continue;
                    sm.Invoke(ai, new[] { same });
                    gsx.Forced = pt; gsx.ForcedAt = DateTime.UtcNow;
                    changes++;
                }
            }
        }
        // v8: an allied army whose general is a living player's hero (another PC's army in Coop): never re-planned by us
        static bool HumanGeneral(object t)
        {
            try
            {
                var gen = G(t, "GeneralAgent");
                if (!Alive(gen)) return false;
                var co = G(gen, "Character") as TaleWorlds.CampaignSystem.CharacterObject;
                var hero = co == null ? null : co.HeroObject;
                return hero != null && GameRules.IsPlayer(hero);
            }
            catch { return false; }
        }
        static bool PlayerCommands(object t)
        {
            var mine = G(t, "IsPlayerTeam");
            if (!(mine is bool) || !(bool)mine) return false;
            var gen = G(t, "IsPlayerGeneral");
            var mt = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Mission");
            var mc = mt == null ? null : mt.GetProperty("Current", BindingFlags.Static | BindingFlags.Public);
            var m = mc == null ? null : mc.GetValue(null, null);
            var main = m == null ? null : G(m, "MainAgent");
            bool mainUp = Alive(main);
            return gen is bool && (bool)gen && mainUp;
        }
        static object G(object o, string name)
        {
            if (o == null) return null;
            try { var p = o.GetType().GetProperty(name); return p == null ? null : p.GetValue(o, null); } catch { return null; }
        }

        public static volatile bool Enabled = true;
        // v8: Studio rule "battleAi" (players' games read the rules from the server)
        static bool cFormations = true, cPlans = true, cOnePlan = true, cInstant = true, cShields = false;
        static float cSwing = 0.20f;
        static DateTime nextCfg = DateTime.MinValue;
        static void ReadCfg()
        {
            if (DateTime.UtcNow < nextCfg) return;
            nextCfg = DateTime.UtcNow.AddSeconds(2);
            try
            {
                if (GameRules.Off("battleAi")) { Enabled = false; return; }
                Enabled = true;
                var p = GameRules.Active("battleAi");
                if (p == null) { cFormations = cPlans = cOnePlan = cInstant = true; cShields = false; cSwing = 0.20f; return; }
                cFormations = Mj.B(p, "formations", true); cPlans = Mj.B(p, "plans", true); cOnePlan = Mj.B(p, "onePlan", true);
                cInstant = Mj.B(p, "instantReplan", true); cShields = Mj.B(p, "playerShields", false);
                cSwing = (float)Math.Max(0, Math.Min(100, Mj.N(p, "swingPercent", 20))) / 100f;
            }
            catch { }
        }
        static object Tac(object teamAi)
        {
            if (teamAi == null) return null;
            try { var p = AccessTools.Property(teamAi.GetType(), "CurrentTactic"); return p == null ? null : p.GetValue(teamAi, null); } catch { return null; }
        }
        static bool Alive(object agent)
        {
            if (agent == null) return false;
            try { var m = agent.GetType().GetMethod("IsActive", Type.EmptyTypes); var r = m == null ? null : m.Invoke(agent, null); return r is bool && (bool)r; } catch { return false; }
        }
        static float Share(float ratio) { return ratio < 0 ? -1 : ratio / (1f + ratio); }
        static DateTime nextStats = DateTime.MinValue;
        public static void Stats()
        {
            if (DateTime.UtcNow < nextStats) return;
            nextStats = DateTime.UtcNow.AddMinutes(1);
            if (changes > 0) { Log.W("Tactics: " + changes + " formation decision(s) in the last minute"); changes = 0; }
        }
    }
}

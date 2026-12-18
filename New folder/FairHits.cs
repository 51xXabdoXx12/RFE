// ============================================================================================================
//  FairHits.cs (v1, 10/12/2026) — tournaments: a sword that is far away on your own screen does not hurt you.
//
//  Ahmed (10/12): in tournaments a soldier hits the online player while, on the player's own screen, that soldier
//  is far away from him — and the player dies "from afar".
//  Why: in Coop's tournament the hit is decided on the PC that runs the ATTACKER (CoopTournamentController.
//  InterceptBlow -> NetworkApplyTournamentDamage). That PC sees the player where he was a moment ago (network
//  delay), so its soldier can hit a player who, on his own PC, has already stepped away. The player's PC then just
//  applies the blow (RegisterBlowPatch.RunOriginalRegisterBlow).
//
//  What this does, on the player's own PC, when a blow from another PC is about to be applied to HIS OWN character
//  (the main agent, or his horse while he rides it) in a tournament: a melee blow (not an arrow/throw, not a fall)
//  whose attacker, on this screen, stands farther than 4 m (6 m when either one is on a horse) is dropped. Normal
//  sword reach is 1.5–2.5 m, so a real hit is never dropped even with some delay; only "hits from afar" are.
//  Each such hit is counted and reported to the server ("FairHits[player]") with the distance.
//  SAFE START: by default it only MEASURES (the blow still lands; the report says "would drop"). Reason: Coop
//  applies the same blow on every PC; if only the victim's PC drops it, the others may still show him hurt or
//  knocked out (a "ghost"). With the numbers from real tournaments we decide; the Studio rule "fairHits"
//  (المعارك) has "drop" (off by default) to really drop them. Rule switched off -> nothing at all.
//  Only players' games, only tournaments, only hits on the player's own character.
//  v1 also measures HOW MUCH every blow on the player's own character takes in tournaments (Ahmed 10/12: players
//  hitting each other lose only 1–2 health per blow): the blow's damage, its raw force (BaseMagnitude), what the
//  armour took (AbsorbedByArmor) and the game's "damage to player" difficulty multiplier -> "FairHits[player]
//  tournament blows: ..." on the server. Read only.
// ============================================================================================================
using System;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class FairHits
    {
        public const string Version = "1";
        const float MaxFoot = 4f, MaxMounted = 6f;
        static PropertyInfo missionCurrent, agPos, agMain, agHasMount, agRider, agIsMount;
        static MethodInfo findAgent, getBehavior;
        static FieldInfo blowOwner, blowFall; static PropertyInfo blowMissile;
        static Type tournamentCtl;
        static int dropped; static double worst;
        static int blows; static double sumDmg, sumMag, sumArmor; static int minDmg = int.MaxValue, maxDmg; static string lastMult = "?";
        static FieldInfo bDmg, bMag, bArmor; static PropertyInfo mDmgToPlayer; static DateTime nextBlowReport = DateTime.MinValue;
        public static string Report;

        public static void TryPatch(Harmony h)
        {
            try
            {
                var rb = AccessTools.TypeByName("Missions.Agents.Patches.RegisterBlowPatch");
                var target = rb == null ? null : AccessTools.Method(rb, "RunOriginalRegisterBlow");
                var mT = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Mission");
                var aT = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Agent");
                var bT = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Blow");
                tournamentCtl = AccessTools.TypeByName("Missions.Tournaments.CoopTournamentController");
                if (target == null || mT == null || aT == null || bT == null || tournamentCtl == null) { Log.W("FairHits: Coop's tournament blow path not found, OFF"); return; }
                missionCurrent = mT.GetProperty("Current", BindingFlags.Static | BindingFlags.Public);
                findAgent = mT.GetMethod("FindAgentWithIndex", new[] { typeof(int) });
                foreach (var m in mT.GetMethods(BindingFlags.Instance | BindingFlags.Public))
                    if (m.Name == "GetMissionBehavior" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0) { getBehavior = m.MakeGenericMethod(tournamentCtl); break; }
                agPos = aT.GetProperty("Position"); agMain = aT.GetProperty("IsMainAgent"); agHasMount = aT.GetProperty("HasMount");
                agRider = aT.GetProperty("RiderAgent"); agIsMount = aT.GetProperty("IsMount");
                blowOwner = bT.GetField("OwnerId"); blowFall = bT.GetField("IsFallDamage"); blowMissile = bT.GetProperty("IsMissile");
                bDmg = bT.GetField("InflictedDamage"); bMag = bT.GetField("BaseMagnitude"); bArmor = bT.GetField("AbsorbedByArmor"); mDmgToPlayer = mT.GetProperty("DamageToPlayerMultiplier");
                if (missionCurrent == null || findAgent == null || getBehavior == null || agPos == null || agMain == null || blowOwner == null || blowMissile == null)
                { Log.W("FairHits: a game member was not found, OFF"); return; }
                h.Patch(target, new HarmonyMethod(typeof(FairHits).GetMethod("Pre", BindingFlags.Static | BindingFlags.Public)));
                Log.W("FairHits v" + Version + ": on (tournaments: melee blows from another PC on your own character from > " + MaxFoot + " m away on your screen are measured, dropped only with the rule's \"drop\")");
            }
            catch (Exception e) { Log.W("FairHits setup: " + (e.InnerException ?? e).Message); }
        }

        // prefix on RegisterBlowPatch.RunOriginalRegisterBlow(Agent agent, Blow blow, AttackCollisionData collisionData)
        public static bool Pre(object[] __args)
        {
            try
            {
                if (__args == null || __args.Length < 2 || __args[0] == null || __args[1] == null) return true;
                if (GameRules.Off("fairHits")) return true;
                var rule = GameRules.Active("fairHits");
                bool drop = rule != null && Mj.B(rule, "drop", false);
                var mission = missionCurrent.GetValue(null, null);
                if (mission == null || getBehavior.Invoke(mission, null) == null) return true;   // tournaments only
                var victim = __args[0]; var blow = __args[1];
                // the player's own character (or the horse he rides)
                object me = victim;
                bool victimIsMount = agIsMount != null && (bool)agIsMount.GetValue(victim, null);
                if (victimIsMount && agRider != null) me = agRider.GetValue(victim, null);
                if (me == null || !(bool)agMain.GetValue(me, null)) return true;
                try { Measure(mission, blow); } catch { }
                if ((bool)blowMissile.GetValue(blow, null)) return true;
                if (blowFall != null && (bool)blowFall.GetValue(blow)) return true;
                int owner = (int)blowOwner.GetValue(blow);
                if (owner < 0) return true;
                var attacker = findAgent.Invoke(mission, new object[] { owner });
                if (attacker == null) return true;
                var a = agPos.GetValue(attacker, null); var v = agPos.GetValue(victim, null);
                double dx = F(a, "x") - F(v, "x"), dy = F(a, "y") - F(v, "y"), dz = F(a, "z") - F(v, "z");
                double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                bool mounted = victimIsMount || (agHasMount != null && ((bool)agHasMount.GetValue(attacker, null) || (bool)agHasMount.GetValue(me, null)));
                if (dist <= (mounted ? MaxMounted : MaxFoot)) return true;
                dropped++; if (dist > worst) worst = dist;
                Report = "v" + Version + ": " + dropped + " hit(s) from afar " + (drop ? "dropped" : "seen (would drop; measuring only)") + " in tournaments, farthest " + Math.Round(worst, 1) + " m (last " + Math.Round(dist, 1) + " m" + (mounted ? ", on horse" : "") + ")";
                if (dropped <= 5) Log.W("FairHits: " + (drop ? "dropped" : "measured (not dropped)") + " a blow from " + Math.Round(dist, 1) + " m away on this screen (tournament" + (mounted ? ", on horse" : "") + ")");
                return !drop;
            }
            catch { return true; }   // anything unexpected: the blow goes through as before
        }

        // how much the blows on the player's own character take (tournaments), reported every 30 s while there are some
        static void Measure(object mission, object blow)
        {
            if (bDmg == null) return;
            int dmg = Convert.ToInt32(bDmg.GetValue(blow));
            double mag = bMag == null ? 0 : Convert.ToDouble(bMag.GetValue(blow)), arm = bArmor == null ? 0 : Convert.ToDouble(bArmor.GetValue(blow));
            blows++; sumDmg += dmg; sumMag += mag; sumArmor += arm; if (dmg < minDmg) minDmg = dmg; if (dmg > maxDmg) maxDmg = dmg;
            try { if (mDmgToPlayer != null) lastMult = Convert.ToDouble(mDmgToPlayer.GetValue(mission, null)).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); } catch { }
            var now = DateTime.UtcNow;
            if (now < nextBlowReport) return;
            nextBlowReport = now.AddSeconds(30);
            var r = "tournament blows on me: " + blows + ", damage avg " + Math.Round(sumDmg / blows, 1) + " (min " + minDmg + ", max " + maxDmg + "), raw force avg " + Math.Round(sumMag / blows, 1)
                + ", armour took avg " + Math.Round(sumArmor / blows, 1) + ", game 'damage to player' multiplier " + lastMult;
            Report = Report == null ? r : Report + " | " + r;
            Log.W("FairHits: " + r);
            blows = 0; sumDmg = sumMag = sumArmor = 0; minDmg = int.MaxValue; maxDmg = 0;
        }

        static double F(object v, string f)
        {
            if (v == null) return 0;
            var fi = v.GetType().GetField(f);
            return fi == null ? 0 : Convert.ToDouble(fi.GetValue(v));
        }
    }
}

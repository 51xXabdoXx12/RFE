// ============================================================================================================
//  PlayerHits.cs (v1, 15/12/2026) — how hard AI soldiers hit online players, and a Studio rule to set it.
//
//  Ahmed (15/12): AI soldiers kill online players very fast.
//  Why (from the game and Coop code + 15/12 logs):
//   - a blow is worked out on the PC that runs the ATTACKER. The game lowers damage on "the player" only for the
//     main agent of THAT PC (Mission.DamageToPlayerMultiplier / CombatDifficultyMultiplier), so an online player hit
//     by a soldier run on another PC never gets it — and on this server it is 1 anyway (Realistic; FairHits 15/12:
//     "game 'damage to player' multiplier 1");
//   - every soldier fights at the hardest Combat AI (BattleMix.HardAI -> Realistic) and on top of it the Studio
//     rule battleAi/siegeAi "skill" raises each AI soldier's level (strong = x1.4 + 0.05: better aim, blocks, timing).
//  What this does: a postfix on AgentApplyDamageModel.CalculateDamage (the one place every model goes through, on
//  every PC that works out a blow): when the victim is an online player's own hero (or the horse he rides) and the
//  attacker is NOT a player, the damage is multiplied by the Studio rule "playerHits" percent (المعارك). Every PC
//  works it out the same way (the rules reach every game), so the blow stays the same on all screens.
//  It also MEASURES (rule on or off, players' games): blows from AI on online players in field battles and sieges,
//  average damage before/after -> "PlayerHits[player]: ..." on the server every 60 s while there are blows.
// ============================================================================================================
using System;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace Aurelion.Core
{
    public static class PlayerHits
    {
        public const string Version = "1";
        public static string Report;
        static FieldInfo fVictim, fVictimRider, fAttacker, fAttackerRider, fAiCtl, fVictimMount;
        static int blows; static double sumIn, sumOut; static DateTime nextReport = DateTime.MinValue;
        static bool off;

        public static void TryPatch(Harmony h)
        {
            try
            {
                var model = AccessTools.TypeByName("TaleWorlds.MountAndBlade.ComponentInterfaces.AgentApplyDamageModel");
                var ai = AccessTools.TypeByName("TaleWorlds.MountAndBlade.AttackInformation");
                var m = model == null ? null : AccessTools.Method(model, "CalculateDamage");
                if (m == null || ai == null) { Log.W("PlayerHits: the game's damage step was not found, OFF"); return; }
                fVictim = ai.GetField("VictimAgentCharacter"); fVictimRider = ai.GetField("VictimRiderAgentCharacter");
                fAttacker = ai.GetField("AttackerAgentCharacter"); fAttackerRider = ai.GetField("AttackerRiderAgentCharacter");
                fAiCtl = ai.GetField("IsAttackerAIControlled"); fVictimMount = ai.GetField("IsVictimAgentMount");
                if (fVictim == null || fAttacker == null) { Log.W("PlayerHits: attack fields not found, OFF"); return; }
                h.Patch(m, null, new HarmonyMethod(typeof(PlayerHits).GetMethod("Post", BindingFlags.Static | BindingFlags.Public)));
                Log.W("PlayerHits v" + Version + ": on (blows from AI soldiers on online players: measured; scaled by the Studio rule \"playerHits\")");
            }
            catch (Exception e) { Log.W("PlayerHits setup: " + (e.InnerException ?? e).Message); }
        }

        static bool IsPlayerChar(object c)
        {
            var co = c as CharacterObject;
            if (co == null || !co.IsHero) return false;
            try { return GameRules.IsPlayer(co.HeroObject); } catch { return false; }
        }

        // postfix on AgentApplyDamageModel.CalculateDamage(in AttackInformation, in AttackCollisionData, float baseDamage) : float
        public static void Post(object[] __args, ref float __result)
        {
            if (off) return;
            try
            {
                if (__args == null || __args.Length < 1 || __args[0] == null || __result <= 0f) return;
                var a = __args[0];
                bool mount = fVictimMount != null && (bool)fVictimMount.GetValue(a);
                var victim = mount ? (fVictimRider == null ? null : fVictimRider.GetValue(a)) : fVictim.GetValue(a);
                if (!IsPlayerChar(victim)) return;
                var attacker = fAttacker.GetValue(a);
                if (IsPlayerChar(attacker) || (fAttackerRider != null && IsPlayerChar(fAttackerRider.GetValue(a)))) return;   // player vs player: untouched
                float before = __result;
                var r = GameRules.Active("playerHits");
                if (r != null)
                {
                    double pct = Mj.N(r, mount ? "horsePercent" : "percent", 100);
                    pct = Math.Max(5, Math.Min(300, pct));
                    __result = (float)(__result * pct / 100.0);
                }
                blows++; sumIn += before; sumOut += __result;
                var now = DateTime.UtcNow;
                if (now >= nextReport && blows > 0)
                {
                    nextReport = now.AddSeconds(60);
                    Report = "AI blows on online players: " + blows + ", damage avg " + (sumIn / blows).ToString("0.0") + " -> " + (sumOut / blows).ToString("0.0")
                           + (r == null ? " (rule playerHits off: unchanged)" : " (rule playerHits " + Mj.N(r, "percent", 100) + "%)");
                    blows = 0; sumIn = 0; sumOut = 0;
                }
            }
            catch (Exception e) { off = true; Log.W("PlayerHits: " + (e.InnerException ?? e).Message + " — OFF for this game"); }
        }
    }
}

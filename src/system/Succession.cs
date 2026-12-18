// ============================================================================================================
//  Succession.cs (v3, 14/12/2026: also from the rule aiKingdomFiefs (option throne), so the old "elections" rule can stay off. v2, 14/12/2026: only kingdoms ruled by the AI; a player's kingdom chooses as in the game. v1, 09/12/2026) — who may become a kingdom's ruler. Server only (the players' games never pick
//  a ruler; Coop sends them the result).
//
//  Studio rule "elections" (قواعد اللعب ← الممالك):
//    playerClans = false  →  a real player's clan is not a candidate for the throne of a kingdom that still has
//                            another AI clan able to rule. This covers every way Bannerlord and Coop pick a ruler:
//                            the election after a ruler dies (KingSelectionKingdomDecision), the clan that rules in
//                            the meantime (KillCharacterAction), abdication (Coop's KingdomManager patch) — all of
//                            them ask DiplomacyModel.IsClanEligibleToBecomeRuler(clan), which is what we answer.
//    playerClans = true   →  the game's own answer (players can win elections).
//  Rule off → the game's own answer.
//
//  Safety: a player's clan is only refused when the kingdom keeps at least one other AI clan that the game itself
//  finds eligible (not the current ruling clan, not a mercenary, not eliminated, with a living leader). Otherwise the
//  game's answer stands, so a kingdom is never left without a successor (Bannerlord would end such a kingdom).
//  Studio orders ("realm" op ruler / repair) set rulers directly and are not affected.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using CClan = TaleWorlds.CampaignSystem.Clan;
using CKingdom = TaleWorlds.CampaignSystem.Kingdom;

namespace Aurelion.Core
{
    public static class Succession
    {
        public const string Version = "1";
        [ThreadStatic] static bool inner;
        static int refused;
        static DateTime nextNote = DateTime.MinValue;

        public static int TryPatch(Harmony h)
        {
            try
            {
                var baseT = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.ComponentInterfaces.DiplomacyModel");
                if (baseT == null) { Log.W("Succession: DiplomacyModel not found, elections rule OFF"); return -1; }
                var post = new HarmonyMethod(typeof(Succession).GetMethod("EligiblePost", BindingFlags.Static | BindingFlags.Public)) { priority = Priority.Last };
                int n = 0;
                // every concrete model that answers IsClanEligibleToBecomeRuler(Clan) (the game's default and any mod's)
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type[] ts;
                    try { ts = asm.GetTypes(); } catch (ReflectionTypeLoadException ex) { ts = ex.Types; } catch { continue; }
                    foreach (var t in ts)
                    {
                        if (t == null || t.IsAbstract || !baseT.IsAssignableFrom(t)) continue;
                        var m = t.GetMethod("IsClanEligibleToBecomeRuler", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, new[] { typeof(CClan) }, null);
                        if (m == null || m.IsAbstract || m.ReturnType != typeof(bool)) continue;
                        h.Patch(m, null, post);
                        n++;
                        Log.W("Succession: " + t.FullName + ".IsClanEligibleToBecomeRuler patched");
                    }
                }
                if (n == 0) { Log.W("Succession: no IsClanEligibleToBecomeRuler implementation found, elections rule OFF"); return -1; }
                Log.W("Succession v" + Version + ": ready (" + n + " model(s))");
                return n;
            }
            catch (Exception e) { Log.W("Succession setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        // the game asks: may this clan become the ruler of its kingdom?
        public static void EligiblePost(object __instance, CClan __0, ref bool __result)
        {
            if (inner || !__result || __0 == null) return;
            try
            {
                if (!Life.Server) return;
                // v3 (14/12, Ahmed): the throne side is part of "aiKingdomFiefs" (option "throne", on); the old "elections"
                // rule still works the same way if someone turns it on
                var r = GameRules.Active("elections");
                var a = GameRules.Active("aiKingdomFiefs");
                bool byOld = r != null && !Life.Bo(r, "playerClans", false), byAi = a != null && Life.Bo(a, "throne", true);
                if (!byOld && !byAi) return;
                if (!KingdomRules.IsPlayerClanPublic(__0)) return;
                var k = __0.Kingdom;
                if (k == null) return;
                // v2 (14/12, Ahmed): only in a kingdom ruled by the AI; in a player's kingdom everything is as in the game
                if (k.RulingClan != null && KingdomRules.IsPlayerClanPublic(k.RulingClan)) return;
                if (!HasAiSuccessor(__instance, k, __0)) return;   // nobody else: the game's answer stands
                __result = false;
                refused++;
                if (DateTime.UtcNow >= nextNote)
                {
                    nextNote = DateTime.UtcNow.AddMinutes(10);
                    Log.W("Succession: " + __0.Name + " (player clan) is not a candidate for the throne of " + k.Name + " (AI kingdom; " + refused + " refusals so far)");
                }
            }
            catch { }
        }

        // another AI clan of the kingdom that the game itself finds eligible
        static bool HasAiSuccessor(object model, CKingdom k, CClan asked)
        {
            MethodInfo m = null;
            try { m = model.GetType().GetMethod("IsClanEligibleToBecomeRuler", new[] { typeof(CClan) }); } catch { }
            foreach (var c in k.Clans.ToList())
            {
                if (c == null || c == asked || c == k.RulingClan || c.IsEliminated) continue;
                try { if (c.IsUnderMercenaryService) continue; } catch { continue; }
                if (c.Leader == null || !c.Leader.IsAlive) continue;
                if (KingdomRules.IsPlayerClanPublic(c)) continue;
                bool ok = true;
                if (m != null)
                {
                    inner = true;
                    try { ok = (bool)m.Invoke(model, new object[] { c }); } catch { ok = false; }
                    finally { inner = false; }
                }
                if (ok) return true;
            }
            return false;
        }
    }
}

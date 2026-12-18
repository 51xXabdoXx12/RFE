// =====================================================================================
//  RenownRules.cs — سرعة اكتساب الشهرة (renownMultiplier)
//  كل شهرة بتتكسب في اللعبة بتعدّي على GainRenownAction، فبنعترضها ونضرب الرقم.
//  مثال: 0.5 = الشهرة بتتكسب بنص السرعة.  2 = ضعف السرعة.
// =====================================================================================
using System;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class RenownRules
    {
        public static void Install(Harmony h)
        {
            var t = Reflect.FindType("TaleWorlds.CampaignSystem.Actions.GainRenownAction", "GainRenownAction");
            if (t == null) { Log.W("RenownRules: GainRenownAction not found"); return; }
            int n = 0;
            foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var ps = m.GetParameters();
                if (m.Name == "ApplyInternal" && ps.Length >= 2 && ps[1].ParameterType == typeof(float))
                { h.Patch(m, prefix: new HarmonyMethod(typeof(RenownRules).GetMethod("Prefix", BindingFlags.Static | BindingFlags.Public))); n++; }
            }
            Log.W("RenownRules: patched " + n + " method(s)");
        }

        public static void Prefix(ref float __1)
        {
            if (__1 > 0 && Rules.RenownMultiplier != 1f) __1 *= Rules.RenownMultiplier;
        }
    }
}

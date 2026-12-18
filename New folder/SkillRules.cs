// =====================================================================================
//  SkillRules.cs — قواعد المهارات
//   1) حد أقصى للمهارة لفترة معينة (مثلاً 100 أول أسبوع من فتح السيرفر)
//   2) سرعة اكتساب الخبرة (xpMultiplier)
//  إزاي شغال؟ بنعترض دالتين في اللعبة (من غير ما نعدّل ملفاتها):
//   HeroDeveloper.AddSkillXp      : بتزوّد خبرة المهارة
//   HeroDeveloper.ChangeSkillLevel : بتغيّر مستوى المهارة
// =====================================================================================
using System;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class SkillRules
    {
        static PropertyInfo heroProp;      // HeroDeveloper.Hero
        static MethodInfo getSkillValue;   // Hero.GetSkillValue(SkillObject)

        public static void Install(Harmony h)
        {
            var dev = Reflect.FindType("TaleWorlds.CampaignSystem.CharacterDevelopment.HeroDeveloper", "HeroDeveloper");
            var hero = Reflect.FindType("TaleWorlds.CampaignSystem.Hero", "Hero");
            if (dev == null || hero == null) { Log.W("SkillRules: HeroDeveloper/Hero not found"); return; }
            heroProp = dev.GetProperty("Hero", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (var m in hero.GetMethods(BindingFlags.Instance | BindingFlags.Public))
                if (m.Name == "GetSkillValue" && m.GetParameters().Length == 1) { getSkillValue = m; break; }

            int n = 0;
            foreach (var m in dev.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var ps = m.GetParameters();
                if (m.Name == "AddSkillXp" && ps.Length >= 2 && ps[1].ParameterType == typeof(float))
                { h.Patch(m, prefix: new HarmonyMethod(typeof(SkillRules).GetMethod("AddXpPrefix", BindingFlags.Static | BindingFlags.Public))); n++; }
                else if (m.Name == "ChangeSkillLevel" && ps.Length >= 2 && ps[1].ParameterType == typeof(int))
                { h.Patch(m, prefix: new HarmonyMethod(typeof(SkillRules).GetMethod("ChangeLevelPrefix", BindingFlags.Static | BindingFlags.Public))); n++; }
            }
            Log.W("SkillRules: patched " + n + " method(s)");
        }

        static int Level(object developer, object skill)
        {
            if (heroProp == null || getSkillValue == null || developer == null || skill == null) return -1;
            var hero = heroProp.GetValue(developer, null);
            if (hero == null) return -1;
            return (int)getSkillValue.Invoke(hero, new[] { skill });
        }

        // false = امنع اللعبة إنها تكمّل (مفيش خبرة)
        public static bool AddXpPrefix(object __instance, object __0, ref float __1)
        {
            try
            {
                if (__1 > 0 && Rules.XpMultiplier != 1f) __1 *= Rules.XpMultiplier;
                if (__1 > 0 && Rules.SkillCapActiveNow && Level(__instance, __0) >= Rules.SkillCapMax) return false;
            }
            catch (Exception e) { Log.W("AddXpPrefix: " + e.Message); }
            return true;
        }

        public static bool ChangeLevelPrefix(object __instance, object __0, ref int __1)
        {
            try
            {
                if (__1 > 0 && Rules.SkillCapActiveNow)
                {
                    var lvl = Level(__instance, __0);
                    if (lvl >= 0 && lvl + __1 > Rules.SkillCapMax)
                    {
                        __1 = Rules.SkillCapMax - lvl;
                        if (__1 <= 0) return false;
                    }
                }
            }
            catch (Exception e) { Log.W("ChangeLevelPrefix: " + e.Message); }
            return true;
        }
    }

    public static class Reflect
    {
        public static Type FindType(string fullName, string shortName)
        {
            var t = AccessTools.TypeByName(fullName);
            if (t != null) return t;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!a.GetName().Name.StartsWith("TaleWorlds", StringComparison.OrdinalIgnoreCase)) continue;
                Type[] ts;
                try { ts = a.GetTypes(); } catch (ReflectionTypeLoadException e) { ts = e.Types; }
                foreach (var x in ts) if (x != null && x.Name == shortName) return x;
            }
            return null;
        }
    }
}

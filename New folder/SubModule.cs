// =====================================================================================
//  Aurelion.Core  —  الكود بتاعنا جوه مود Coop (على السيرفر وعند اللاعيبة)
//  ده "باب الدخول" للمود. اللعبة بتنادي الدوال اللي هنا لوحدها.
//  - OnSubModuleLoad : أول ما اللعبة تفتح  -> بنقرا الإعدادات ونركّب الترقيعات (Harmony)
//  - OnGameInitializationFinished : بعد ما الحملة تتحمّل -> بنطبّق أسعار السوق
//  - OnApplicationTick : كل فريم -> نظام إدارة اللاعبين (على السيرفر بس)
//  قواعد اللعب مش بتشتغل غير لما تتفعّل من صفحة "قواعد اللعب" (RulesGate).
//  لو هتضيف ميزة جديدة: اعمل ملف جديد في فولدر src، وناديه من هنا (شوف Custom.cs).
//  [AdminHost] — العلامة دي بيستخدمها الاستوديو عشان يعرف إن الملف ده الإصدار الجديد.
// =====================================================================================
using System;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Aurelion.Core
{
    public class SubModule : MBSubModuleBase
    {
        public static Harmony H;
        static bool rulesOn;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            try
            {
                Log.Start();
                Rules.Load();
                H = new Harmony("aurelion.core");
                rulesOn = RulesGate.Enabled;
                if (rulesOn) { SkillRules.Install(H); RenownRules.Install(H); }
                else Log.W("Rules are OFF (enable them from the Studio rules page)");
                Custom.Install(H);
                AdminHost.Start(H);
                Log.W("Aurelion.Core " + Rules.BuildVersion + " loaded");
            }
            catch (Exception e) { Log.W("OnSubModuleLoad failed: " + e); }
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);
            try { if (rulesOn) PriceRules.Apply(); Custom.OnGameReady(game); }
            catch (Exception e) { Log.W("OnGameInitializationFinished failed: " + e); }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            AdminHost.Tick();
        }
    }
}

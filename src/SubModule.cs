// =====================================================================================
//  Aurelion.Core  —  الكود بتاعنا جوه مود Coop (على السيرفر وعند اللاعيبة)
//  ده "باب الدخول" للمود. اللعبة بتنادي الدوال اللي هنا لوحدها.
//  - OnSubModuleLoad : أول ما اللعبة تفتح -> بنقرا الإعدادات ونجهز Harmony
//  - OnBeforeInitialModuleScreenSetAsRoot : بعد التحميل الأولي -> تشغيل الإدارة وترقيعات المعارك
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
        static bool rulesOn, hostStarted, hostStartAttempted;

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            Log.Start();
            try { Rules.Load(); }
            catch (Exception e) { Log.W("Rules load failed: " + e); }
            try { H = new Harmony("aurelion.core"); }
            catch (Exception e) { Log.W("Harmony initialization failed: " + e); return; }
            try { rulesOn = RulesGate.Enabled; }
            catch (Exception e) { Log.W("Rules gate failed: " + e); }
            if (rulesOn)
            {
                try { SkillRules.Install(H); } catch (Exception e) { Log.W("SkillRules install failed: " + e); }
                try { RenownRules.Install(H); } catch (Exception e) { Log.W("RenownRules install failed: " + e); }
            }
            else Log.W("Rules are OFF (enable them from the Studio rules page)");
            try { Custom.Install(H); } catch (Exception e) { Log.W("Custom install failed: " + e); }
            // AdminHost starts battle patches that reflect over Mission and Agent. Do not run them
            // during module loading: the game's animation action table may not be ready yet.
        }

        static void StartHostWhenReady()
        {
            if (hostStartAttempted || H == null) return;
            // Start may install several independent patches before failing. Never repeat a partial install.
            hostStartAttempted = true;
            try { AdminHost.Start(H); hostStarted = true; Log.W("Aurelion.Core " + Rules.BuildVersion + " loaded (after initial module load)"); }
            catch (Exception e) { Log.W("AdminHost start failed: " + e); }
        }

        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            StartHostWhenReady();
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);
            StartHostWhenReady(); // fallback for game modes without the initial-screen callback
            try { if (rulesOn) PriceRules.Apply(); } catch (Exception e) { Log.W("PriceRules apply failed: " + e); }
            try { Custom.OnGameReady(game); } catch (Exception e) { Log.W("Custom game-ready failed: " + e); }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            if (hostStarted) AdminHost.Tick();
        }
    }
}

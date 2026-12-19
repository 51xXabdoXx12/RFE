// =====================================================================================
//  system/UiKeep.cs — اللي فاضل من كود الواجهات بعد ما شيلنا تصميمنا من قوايم اللعبة (29/11)
//  كل قوايم اللعبة والكوب رجعت زي ما اللعبة بترسمها: مفيش بدايل شاشات، ولا تبديل قطع رسم، ولا ألوان، ولا خط على قوايم اللعبة.
//  30/11: رجعت شاشات البداية بس (التحميل، اختيار الشخصية، إنشاء الشخصية، الترحيب) في UiStart.cs وSlots.cs.
//  وفاضل كمان لوحة الأدمن (F10) في AdminClient.cs. باقي قوايم اللعبة زي ما اللعبة بترسمها.
//  والنسخة القديمة كلها محفوظة في C:\AurelionBackups\menus-reset-20261129
// =====================================================================================
using System;

namespace Aurelion.Core
{
    // بيتنادى كل فريم من AdminClient.Tick (عند اللاعب بس)
    public static class UiKeep
    {
        static int dev = -1;
        // أجهزة الفريق بس (ملف dev-tools.txt)
        public static bool Dev
        {
            get
            {
                if (dev < 0) { try { dev = System.IO.File.Exists(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Studio", "dev-tools.txt")) ? 1 : 0; } catch { dev = 0; } }
                return dev == 1;
            }
        }

        static bool escHooked, brushHooked; static DateTime fontTry = DateTime.MinValue, escTry = DateTime.MinValue;

        static readonly System.Collections.Generic.Dictionary<string, DateTime> uiErrors = new System.Collections.Generic.Dictionary<string, DateTime>();
        static void UiError(string name, Exception e)
        {
            var now = DateTime.UtcNow; DateTime next;
            if (uiErrors.TryGetValue(name, out next) && now < next) return;
            uiErrors[name] = now.AddMinutes(1);
            Log.W("UiKeep " + name + ": " + (e.InnerException ?? e).Message);
        }

        public static void Tick()
        {
            try { SlotsScreen.Tick(); } catch (Exception e) { UiError("SlotsScreen", e); }
            try { HeroCard.Tick(); } catch (Exception e) { UiError("HeroCard", e); }
            try { UiScreens.Tick(); } catch (Exception e) { UiError("UiScreens", e); }
            try { RealmUi.Tick(); } catch (Exception e) { UiError("RealmUi", e); }
            try
            {
                var bf = TaleWorlds.Engine.GauntletUI.UIResourceManager.BrushFactory;
                if (bf == null) return;
                if (!escHooked && DateTime.UtcNow >= escTry) { escTry = DateTime.UtcNow.AddSeconds(30); escHooked = UiEscape.Hook(); }
                if (!brushHooked) { brushHooked = true; bf.BrushChange += OnBrushChange; }
                // خط أوريليون على البراشات بتاعتنا بس (Aur.*) اللي بتستخدمها لوحة الأدمن وشاشات البداية. براشات اللعبة مش بتتلمس.
                if (!AurFont.Ready && TaleWorlds.ScreenSystem.ScreenManager.TopScreen != null)
                {
                    if (fontTry == DateTime.MinValue) fontTry = DateTime.UtcNow.AddSeconds(4);
                    else if (DateTime.UtcNow >= fontTry) { fontTry = DateTime.UtcNow.AddSeconds(2); AurFont.Ensure(); }
                }
            }
            catch (Exception e) { UiError("resources", e); }
        }

        static void OnBrushChange() { AurFont.Ready = false; fontTry = DateTime.MinValue; }
    }
}

// =====================================================================================
//  system/UiEscape.cs — قايمة Esc عند اللاعبين: بنشيل حفظ / حفظ باسم / تحميل / احفظ واخرج / خيارات الحملة
//  (الحفظ في السيرفر بس، والأزرار دي عند اللاعب إما مقفولة أو بتفتح حاجات ملهاش لازمة في الكوب).
//  بيشتغل بعد باتشات الكوب (Priority.Last) عشان زرار "Coop Options" يتحط الأول جنب "خيارات الحملة" وبعدين نشيلها.
//  المقارنة بالنص المترجم لنفس الـ TextObject بتاع اللعبة، فبتشتغل بأي لغة.
// =====================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.Localization;

namespace Aurelion.Core
{
    public static class UiEscape
    {
        static bool hooked, questsAttempted;
        static readonly string[] Ids = { "{=bV75iwKa}Save", "{=e0KdfaNe}Save As", "{=9NuttOBC}Load", "{=AbEh2y8o}Save And Exit", "{=PXT6aA4J}Campaign Options" };
        static int removedLogged;

        public static bool Hook()
        {
            if (hooked) return true;
            try
            {
                var h = new Harmony("aurelion.uiescape");
                if (!questsAttempted) { questsAttempted = true; HookQuests(h); }
                var map = AccessTools.TypeByName("SandBox.View.Map.MapScreen");
                var m = map == null ? null : AccessTools.Method(map, "GetEscapeMenuItems");
                if (m == null) { Log.W("UiEscape: MapScreen.GetEscapeMenuItems not found, Esc menu keeps every item; will retry"); return false; }
                var post = new HarmonyMethod(typeof(UiEscape), "Postfix") { priority = Priority.Last };
                h.Patch(m, postfix: post);
                hooked = true; // do not repeat a successfully installed filter
                try
                {
                    var vm = AccessTools.TypeByName("TaleWorlds.MountAndBlade.ViewModelCollection.EscapeMenu.EscapeMenuItemVM");
                    var rv = vm == null ? null : AccessTools.PropertySetter(vm, "ActionText");
                    if (rv != null) { h.Patch(rv, prefix: new HarmonyMethod(typeof(UiEscape), "ItemArabic")); Log.W("UiEscape: coop item names ready"); }
                    else Log.W("UiEscape: EscapeMenuItemVM.ActionText not found, coop items stay English");
                }
                catch (Exception e) { Log.W("UiEscape: coop item names failed: " + e.Message); }
                Log.W("UiEscape: Esc menu filter ready");
                return true;
            }
            catch (Exception e) { Log.W("UiEscape: hook failed: " + e.Message); return hooked; }
        }

        // ---- quests are closed for now (owner's decision 14/11): the map-bar button shows locked with a reason, the J key and every link do nothing
        static void HookQuests(Harmony h)
        {
            try
            {
                var t = AccessTools.TypeByName("SandBox.View.Map.Navigation.NavigationElements.QuestsNavigationElement");
                if (t == null) { Log.W("UiEscape: quests button not found, quests stay open"); return; }
                var perm = AccessTools.Method(t, "GetPermission");
                if (perm != null) h.Patch(perm, postfix: new HarmonyMethod(typeof(UiEscape), "QuestsPermission"));
                int n = 0;
                foreach (var m in AccessTools.GetDeclaredMethods(t))
                    if (m.Name == "OpenView" || m.Name == "GoToLink" || m.Name == "PrepareToOpenQuestsScreen" || m.Name == "OpenQuestsAction")
                    { h.Patch(m, prefix: new HarmonyMethod(typeof(UiEscape), "QuestsBlock")); n++; }
                var map = AccessTools.TypeByName("SandBox.View.Map.MapScreen");
                var oq = map == null ? null : AccessTools.Method(map, "OpenQuestsScreen");
                if (oq != null) { h.Patch(oq, prefix: new HarmonyMethod(typeof(UiEscape), "QuestsBlock")); n++; }
                Log.W("UiEscape: quests locked (" + n + " ways in closed)");
            }
            catch (Exception e) { Log.W("UiEscape: quests lock failed: " + e.Message); }
        }
        public static void QuestsPermission(ref TaleWorlds.CampaignSystem.NavigationPermissionItem __result)
        {
            __result = new TaleWorlds.CampaignSystem.NavigationPermissionItem(false, new TextObject(UiText.L("Quests are locked for now. They open soon.", "المهام مقفولة حالياً، هتفتح قريب.")));
        }
        public static bool QuestsBlock() { return false; }

        public static void ItemArabic(ref string value)
        {
            try
            {
                if (value == null || !UiText.Arabic) return;
                var t = value.Trim();
                if (t == "Coop Options") value = "إعدادات الأونلاين";
                else if (t == "Report Coop Bug") value = "بلّغ عن مشكلة";
                else if (t == "Invite Friends") value = "ادعي صحابك";
            }
            catch { }
        }

        public static void Postfix(object __result)
        {
            try
            {
                var list = __result as IList;
                if (list == null || list.Count == 0) return;
                var hide = new HashSet<string>(StringComparer.Ordinal);
                foreach (var id in Ids) { var s = new TextObject(id).ToString(); if (!string.IsNullOrEmpty(s)) hide.Add(s.Trim()); }
                var prop = AccessTools.Property(list[0].GetType(), "ActionText");
                if (prop == null) return;
                int n = 0;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var t = prop.GetValue(list[i], null) as string;
                    if (t != null && hide.Contains(t.Trim())) { list.RemoveAt(i); n++; }
                }
                if (UiText.Arabic && list.Count > 0)
                {
                    var fld = AccessTools.Field(list[0].GetType(), "_actionText");
                    var itemObj = AccessTools.Field(list[0].GetType(), "_itemObj");
                    for (int i = 0; i < list.Count; i++)
                    {
                        var t = prop.GetValue(list[i], null) as string;
                        if (t == null) continue;
                        string ar = null;
                        if (t.Trim() == "Coop Options") ar = "إعدادات الأونلاين";
                        else if (t.Trim() == "Report Coop Bug") ar = "بلّغ عن مشكلة";
                        if (ar == null) continue;
                        if (itemObj != null) itemObj.SetValue(list[i], new TextObject(ar));
                        if (prop.CanWrite) prop.SetValue(list[i], ar, null);
                        else if (fld != null) fld.SetValue(list[i], ar);
                    }
                }
                if (removedLogged++ < 2) Log.W("UiEscape: removed " + n + " items, " + list.Count + " left");
            }
            catch (Exception e) { if (removedLogged++ < 2) Log.W("UiEscape: " + e.Message); }
        }
    }
}

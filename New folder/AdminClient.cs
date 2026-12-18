// =====================================================================================
//  system/AdminClient.cs — لوحة الإدارة جوه اللعبة (على جهاز الأدمن)
//  ملف نظام: الاستوديو بيكتبه من جديد مع كل بناء. متعدّلش فيه — أي تعديل هيتمسح.
//
//  F10 أو !menu في الشات ← اللوحة بتسأل السيرفر "أنا أدمن؟" ← السيرفر بيبعت الصلاحيات واللاعيبة.
//  كل زرار بيبعت للسيرفر "!ui do <أمر>" والسيرفر بيتأكد من الصلاحية قبل ما ينفّذ.
//  الرسايل دي مش بتظهر في الشات لحد (لا عند الأدمن ولا عند غيره).
//  الشكل في GUI\Prefabs\AurelionAdmin.xml والألوان في GUI\Brushes\AurelionAdmin.xml (هوية أوريليون).
// =====================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.InputSystem;
using TaleWorlds.ScreenSystem;
using TaleWorlds.Engine.GauntletUI;

namespace Aurelion.Core
{
    public static class AdminClient
    {
        const string Marker = "\u0001AUR|";
        static Harmony harmony;
        static bool patched; static int patchTries;
        static object network; static MethodInfo sendAll; static ConstructorInfo msgCtor; static object globalChannel;
        static object chatService; static PropertyInfo isTyping;
        static object menu;            // AdminMenu (kept as object so the server never loads the UI types)
        static AdminMenuVM vm;
        static DateTime nextPatch = DateTime.MinValue, waitingSince = DateTime.MinValue;
        static int errors;

        public static void Start(Harmony h) { harmony = h; }

        public static void Tick()
        {
            try
            {
                if (!patched && DateTime.UtcNow >= nextPatch) { nextPatch = DateTime.UtcNow.AddSeconds(3); TryPatch(); }
                if (Input.InputManager == null) return;   // dedicated server: no keyboard
                if (menu != null) ((AdminMenu)menu).TickMenu();
                if (Input.IsKeyPressed(InputKey.F10) && !Typing())
                {
                    if (menu != null) Close();
                    else Request();
                }
                if (waitingSince != DateTime.MinValue && (DateTime.UtcNow - waitingSince).TotalSeconds > 8)
                { waitingSince = DateTime.MinValue; Toast("السيرفر مردّش. اتأكد إنك داخل السيرفر.", false); }
                errors = 0;
            }
            catch (Exception e)
            {
                if (++errors <= 5) Log.W("AdminClient.Tick: " + e);
                if (errors > 50) throw;
            }
        }

        static void TryPatch()
        {
            if (++patchTries > 400) { patched = true; return; }
            var cs = AccessTools.TypeByName("GameInterface.Services.Chat.ChatService");
            var m = cs == null ? null : AccessTools.Method(cs, "Receive");
            if (m == null || harmony == null) return;
            harmony.Patch(m, new HarmonyMethod(typeof(AdminClient).GetMethod("ReceivePrefix", BindingFlags.Static | BindingFlags.Public)));
            patched = true;
            Log.W("AdminClient: menu channel ready (F10)");
        }

        static bool Typing()
        {
            try
            {
                if (chatService == null) chatService = AdminHost.Resolve("GameInterface.Services.Chat.IChatService");
                if (chatService == null) return false;
                if (isTyping == null) isTyping = chatService.GetType().GetProperty("IsTyping");
                return isTyping != null && isTyping.GetValue(chatService, null) is bool && (bool)isTyping.GetValue(chatService, null);
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ talking to the server
        public static bool Send(string line)
        {
            try
            {
                if (network == null) network = AdminHost.Resolve("Common.Network.INetwork");
                if (network == null) { Toast("مش متوصل بالسيرفر.", false); return false; }
                if (sendAll == null)
                {
                    var it = AccessTools.TypeByName("Common.Network.INetwork");
                    sendAll = it.GetMethods().First(x => x.Name == "SendAll" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType.Name == "IMessage");
                    var mt = AccessTools.TypeByName("GameInterface.Services.Chat.Messages.NetworkSendChatMessage");
                    msgCtor = mt.GetConstructors().First(c => c.GetParameters().Length == 3);
                    globalChannel = Enum.Parse(msgCtor.GetParameters()[0].ParameterType, "Global");
                }
                sendAll.Invoke(network, new object[] { msgCtor.Invoke(new object[] { globalChannel, null, line }) });
                return true;
            }
            catch (Exception e) { Log.W("AdminClient.Send: " + (e.InnerException ?? e).Message); Toast("مقدرتش أبعت للسيرفر.", false); return false; }
        }

        public static void Do(string command) { Send("!ui do " + command); }

        static void Request()
        {
            if (Send("!ui hello")) { waitingSince = DateTime.UtcNow; Toast("بفتح لوحة الإدارة…", true); }
        }

        public static bool ReceivePrefix(object[] __args)
        {
            try
            {
                if (__args == null || __args.Length < 1) return true;
                var f = __args[0].GetType().GetField("Text");
                var text = f == null ? null : f.GetValue(__args[0]) as string;
                if (text == null || !text.StartsWith(Marker, StringComparison.Ordinal)) return true;
                var rest = text.Substring(Marker.Length);
                var bar = rest.IndexOf('|');
                var kind = bar < 0 ? rest : rest.Substring(0, bar);
                var json = bar < 0 ? "{}" : rest.Substring(bar + 1);
                Handle(kind, Mj.Parse(json) as Dictionary<string, object> ?? new Dictionary<string, object>());
                return false;   // menu traffic never shows in the chat
            }
            catch (Exception e) { Log.W("AdminClient.Receive: " + e); return false; }
        }

        static void Handle(string kind, Dictionary<string, object> d)
        {
            switch (kind)
            {
                case "denied":
                    waitingSince = DateTime.MinValue;
                    Toast("لوحة الإدارة للأدمنز بس.", false);
                    break;
                case "hello":
                    waitingSince = DateTime.MinValue;
                    if (vm == null) vm = new AdminMenuVM();
                    vm.LoadHello(d);
                    if (menu == null) { var m = new AdminMenu(vm); m.Open(); menu = m; }
                    break;
                case "players": if (vm != null) vm.LoadPlayers(d); break;
                case "result": if (vm != null) vm.ShowResult(Mj.B(d, "ok", false), Mj.S(d, "text", "")); else Toast(Mj.S(d, "text", ""), Mj.B(d, "ok", false)); break;
                case "bans": if (vm != null) vm.LoadBans(d); break;
                case "log": if (vm != null) vm.LoadLog(d); break;
            }
        }

        public static void Close()
        {
            if (menu == null) return;
            try { ((AdminMenu)menu).CloseMenu(); } catch (Exception e) { Log.W("AdminClient.Close: " + e.Message); }
            menu = null; vm = null;
        }

        public static void Toast(string text, bool ok)
        {
            try { InformationManager.DisplayMessage(new InformationMessage(text, ok ? Color.FromUint(0xFFE8B94E) : Color.FromUint(0xFFE56B6F))); } catch { }
        }
    }

    // ---------------------------------------------------------------- the window (same way Coop opens its chat)
    public class AdminMenu : GlobalLayer
    {
        readonly AdminMenuVM vm; GauntletLayer layer; object movie;
        public AdminMenu(AdminMenuVM vm) { this.vm = vm; }

        public void Open()
        {
            layer = new GauntletLayer("AurelionAdmin", 4100, false);
            movie = layer.LoadMovie("AurelionAdmin", vm);
            layer.InputRestrictions.SetInputRestrictions(true);
            Layer = layer;
            ScreenManager.AddGlobalLayer(this, true);
            layer.IsFocusLayer = true;
            ScreenManager.TrySetFocus(layer);
        }

        public void TickMenu()
        {
            if (layer == null) return;
            if (Input.IsKeyReleased(InputKey.Escape) && !vm.HasConfirm) { AdminClient.Close(); return; }
            if (!layer.IsFocusLayer && !vm.HasConfirm) { layer.IsFocusLayer = true; ScreenManager.TrySetFocus(layer); }
        }

        public void CloseMenu()
        {
            if (layer == null) return;
            try { layer.InputRestrictions.ResetInputRestrictions(); } catch { }
            try { layer.IsFocusLayer = false; ScreenManager.TryLoseFocus(layer); } catch { }
            try { var rm = layer.GetType().GetMethod("ReleaseMovie"); if (rm != null && movie != null) rm.Invoke(layer, new[] { movie }); } catch { }
            try { ScreenManager.RemoveGlobalLayer(this); } catch { }
            try { vm.OnFinalize(); } catch { }
            layer = null;
        }
    }

    // ---------------------------------------------------------------- small list items
    public class AdminRowVM : ViewModel
    {
        readonly Action<AdminRowVM> main, action;
        public string Key; public object Data;
        string title = "", sub = "", actionText = ""; bool selected, hasAction;
        public AdminRowVM(string key, string title, string sub, Action<AdminRowVM> main, string actionText, Action<AdminRowVM> action)
        { Key = key; this.title = title; this.sub = sub; this.main = main; this.actionText = actionText ?? ""; this.action = action; hasAction = action != null; }
        [DataSourceProperty] public string Title { get { return title; } set { if (value != title) { title = value; OnPropertyChangedWithValue<string>(value, "Title"); } } }
        [DataSourceProperty] public string Sub { get { return sub; } set { if (value != sub) { sub = value; OnPropertyChangedWithValue<string>(value, "Sub"); } } }
        [DataSourceProperty] public string ActionText { get { return actionText; } set { if (value != actionText) { actionText = value; OnPropertyChangedWithValue<string>(value, "ActionText"); } } }
        [DataSourceProperty] public bool IsSelected { get { return selected; } set { if (value != selected) { selected = value; OnPropertyChangedWithValue(value, "IsSelected"); } } }
        [DataSourceProperty] public bool HasAction { get { return hasAction; } set { if (value != hasAction) { hasAction = value; OnPropertyChangedWithValue(value, "HasAction"); } } }
        public void ExecuteMain() { if (main != null) main(this); }
        public void ExecuteAction() { if (action != null) action(this); }
    }

    // ---------------------------------------------------------------- everything the window shows
    public class AdminMenuVM : ViewModel
    {
        static readonly string[][] Skills = {
            new[]{"OneHanded","سلاح بإيد واحدة"}, new[]{"TwoHanded","سلاح بإيدين"}, new[]{"Polearm","الرماح"}, new[]{"Bow","القوس"}, new[]{"Crossbow","القوس المستعرض"},
            new[]{"Throwing","الرمي"}, new[]{"Riding","الفروسية"}, new[]{"Athletics","اللياقة"}, new[]{"Crafting","الحدادة"}, new[]{"Scouting","الاستطلاع"},
            new[]{"Tactics","التكتيك"}, new[]{"Roguery","اللصوصية"}, new[]{"Charm","الجاذبية"}, new[]{"Leadership","القيادة"}, new[]{"Trade","التجارة"},
            new[]{"Steward","الإدارة"}, new[]{"Medicine","الطب"}, new[]{"Engineering","الهندسة"} };
        const int PageSize = 9;

        HashSet<string> perms = new HashSet<string>();
        List<Dictionary<string, object>> allPlayers = new List<Dictionary<string, object>>();
        List<Dictionary<string, object>> settlements = new List<Dictionary<string, object>>();
        List<Dictionary<string, object>> kingdoms = new List<Dictionary<string, object>>();
        string selCid; int page, skillIdx, kingdomIdx; string selSettlement = "", selSettlementName = "";
        Action confirmAction;

        public AdminMenuVM()
        {
            Players = new MBBindingList<AdminRowVM>(); SettlementMatches = new MBBindingList<AdminRowVM>();
            Owned = new MBBindingList<AdminRowVM>(); Bans = new MBBindingList<AdminRowVM>(); LogLines = new MBBindingList<AdminRowVM>();
            tab = "players"; RefreshTabs();
        }

        // ------------------------------------------------ data from the server
        public void LoadHello(Dictionary<string, object> d)
        {
            var me = Mj.D(d, "me");
            perms = new HashSet<string>(L(me, "perms").Select(x => Convert.ToString(x)));
            var lv = Mj.S(me, "level", "");
            MeText = Mj.S(me, "name", "") + "  •  " + (lv == "admin" ? "أدمن كامل" : lv == "moderator" ? "مشرف" : lv == "observer" ? "مراقب" : "صلاحيات خاصة");
            settlements = L(d, "settlements").OfType<Dictionary<string, object>>().OrderBy(x => Mj.S(x, "name", "")).ToList();
            kingdoms = L(d, "kingdoms").OfType<Dictionary<string, object>>().OrderBy(x => Mj.S(x, "name", "")).ToList();
            RefreshPerms(); RefreshKingdom(); RefreshSkill(); FilterSettlements();
        }

        public void LoadPlayers(Dictionary<string, object> d)
        {
            allPlayers = L(d, "players").OfType<Dictionary<string, object>>().ToList();
            if (selCid != null && !allPlayers.Any(p => Mj.S(p, "controllerId", "") == selCid)) selCid = null;
            if (selCid == null && allPlayers.Count > 0) selCid = Mj.S(allPlayers[0], "controllerId", "");
            OnlineText = allPlayers.Count + " أونلاين";
            RefreshList(); RefreshSelected();
        }

        public void LoadBans(Dictionary<string, object> d)
        {
            Bans.Clear();
            foreach (var b in L(d, "bans").OfType<Dictionary<string, object>>().Reverse().Take(12))
            {
                var id = Mj.S(b, "controllerId", ""); var until = Mj.S(b, "until", "");
                Bans.Add(new AdminRowVM(id, (Mj.S(b, "name", "").Length > 0 ? Mj.S(b, "name", "") : id), (until.Length > 0 ? "لحد " + until : "نهائي") + "  •  " + Mj.S(b, "reason", "") + "  •  " + Mj.S(b, "by", ""), null,
                    "فك الحظر", r => Ask("فك الحظر عن " + r.Title + "؟", () => { AdminClient.Do("unban " + r.Key); AdminClient.Send("!ui bans"); })));
            }
            HasNoBans = Bans.Count == 0;
        }

        public void LoadLog(Dictionary<string, object> d)
        {
            LogLines.Clear();
            foreach (var h in L(d, "lines").OfType<Dictionary<string, object>>().Take(14))
            {
                var t = Mj.S(h, "time", ""); if (t.Length > 16) t = t.Substring(5, 11);
                var tn = Mj.S(h, "targetName", "");
                LogLines.Add(new AdminRowVM("", Mj.S(h, "byName", "") + "  ←  " + ActionAr(Mj.S(h, "action", "")) + (tn.Length > 0 ? "  —  " + tn : ""), t + "  •  " + Cut(Mj.S(h, "output", ""), 90), null, null, null));
            }
        }

        public void ShowResult(bool ok, string text)
        {
            ResultText = Cut(text.Replace("\n", "  "), 160); ResultOk = ok; HasResult = true;
            AdminClient.Toast(Cut(text, 120), ok);
        }

        // ------------------------------------------------ tabs
        string tab;
        void SetTab(string t) { tab = t; RefreshTabs(); if (t == "bans") AdminClient.Send("!ui bans"); if (t == "log") AdminClient.Send("!ui log"); if (t == "players") AdminClient.Send("!ui players"); }
        void RefreshTabs()
        {
            IsPlayersTab = tab == "players"; IsAnnounceTab = tab == "announce"; IsBansTab = tab == "bans"; IsLogTab = tab == "log"; IsServerTab = tab == "server";
        }
        public void ExecuteTabPlayers() { SetTab("players"); }
        public void ExecuteTabAnnounce() { SetTab("announce"); }
        public void ExecuteTabBans() { SetTab("bans"); }
        public void ExecuteTabLog() { SetTab("log"); }
        public void ExecuteTabServer() { SetTab("server"); }
        public void ExecuteClose() { AdminClient.Close(); }

        // sub-tabs of the player page
        string sub = "manage";
        public void ExecuteSub(string which) { sub = which; RefreshSub(); }
        void RefreshSub()
        {
            if (sub == "manage" && !CanManage) sub = CanEconomy ? "economy" : CanSkills ? "char" : CanTroops ? "army" : CanWorld ? "world" : "manage";
            IsSubManage = sub == "manage"; IsSubEconomy = sub == "economy"; IsSubChar = sub == "char"; IsSubArmy = sub == "army"; IsSubWorld = sub == "world";
        }
        public void ExecuteRefresh() { AdminClient.Send("!ui players"); if (tab == "bans") AdminClient.Send("!ui bans"); if (tab == "log") AdminClient.Send("!ui log"); }

        // ------------------------------------------------ players list
        void RefreshList()
        {
            var q = (SearchText ?? "").Trim();
            var list = allPlayers.Where(p => q.Length == 0 || Mj.S(p, "heroName", "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || Mj.S(p, "platformName", "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            var pages = Math.Max(1, (list.Count + PageSize - 1) / PageSize);
            if (page >= pages) page = pages - 1; if (page < 0) page = 0;
            Players.Clear();
            foreach (var p in list.Skip(page * PageSize).Take(PageSize))
            {
                var cid = Mj.S(p, "controllerId", "");
                var row = new AdminRowVM(cid, PName(p), Mj.S(p, "clan", "") + "  •  " + N(p, "gold") + (Mj.B(p, "isAdmin", false) ? "  •  أدمن" : ""), r => { selCid = r.Key; RefreshList(); RefreshSelected(); }, null, null);
                row.IsSelected = cid == selCid;
                Players.Add(row);
            }
            PageText = (page + 1) + " / " + pages; HasPages = pages > 1;
        }
        public void ExecutePrevPage() { page--; RefreshList(); }
        public void ExecuteNextPage() { page++; RefreshList(); }

        Dictionary<string, object> Sel { get { return selCid == null ? null : allPlayers.FirstOrDefault(p => Mj.S(p, "controllerId", "") == selCid); } }

        void RefreshSelected()
        {
            var p = Sel; HasSelected = p != null; HasNoSelected = p == null;
            if (p == null) { SelName = ""; return; }
            SelName = PName(p);
            SelLine1 = "العشيرة: " + Mj.S(p, "clan", "—") + "   •   المملكة: " + (Mj.S(p, "kingdom", "").Length > 0 ? Mj.S(p, "kingdom", "") : "مفيش") + "   •   مستوى العشيرة " + N(p, "tier");
            SelLine2 = "الفلوس " + N(p, "gold") + "   •   الشهرة " + N(p, "renown") + "   •   النفوذ " + N(p, "influence") + "   •   الجنود " + N(p, "troops") + "   •   الأسرى " + N(p, "prisoners");
            var muted = Mj.S(p, "muted", "");
            SelLine3 = "Steam: " + Mj.S(p, "platformName", "") + (Mj.S(p, "ip", "").Length > 0 ? "   •   IP " + Mj.S(p, "ip", "") : "") + "   •   بنج " + Mj.S(p, "ping", "") + "   •   تحذيرات " + Mj.S(p, "warnings", "0") + (muted.Length > 0 ? "   •   مكتوم (" + muted + ")" : "");
            Owned.Clear();
            var names = L(p, "settlements").Select(x => Convert.ToString(x)).ToList(); var ids = L(p, "settlementIds").Select(x => Convert.ToString(x)).ToList();
            for (int i = 0; i < names.Count && i < ids.Count && i < 6; i++)
                Owned.Add(new AdminRowVM(ids[i], names[i], "", null, "اسحبها", r => TakeSettlement(r.Key, r.Title)));
            HasOwned = Owned.Count > 0; HasNoOwned = !HasOwned;
            RefreshSkill();
        }

        string Target { get { return selCid ?? ""; } }
        void Run(string label, string command, bool confirm)
        {
            if (Sel == null) return;
            if (confirm) Ask(label + "  —  " + SelName + "؟", () => AdminClient.Do(command));
            else AdminClient.Do(command);
        }

        // ------------------------------------------------ admin
        public void ExecuteKick() { Run("طرد", "kick " + Target + " " + Reason(), true); }
        public void ExecuteBan() { Run("حظر نهائي", "ban " + Target + " " + Reason(), true); }
        public void ExecuteTempBan(string hours) { Run("حظر " + hours + " ساعة", "tban " + Target + " " + hours + " " + Reason(), true); }
        public void ExecuteWarn() { Run("تحذير", "warn " + Target + " " + Reason(), false); }
        public void ExecuteMute(string minutes) { Run("كتم", "mute " + Target + " " + minutes, false); }
        public void ExecuteUnmute() { Run("فك الكتم", "unmute " + Target, false); }
        public void ExecutePm() { if ((ReasonText ?? "").Trim().Length == 0) { ShowResult(false, "اكتب الرسالة في خانة السبب / الرسالة"); return; } Run("رسالة", "pm " + Target + " " + ReasonText.Trim(), false); }
        public void ExecuteUnstuck() { Run("فك العلقة", "unstuck " + Target, false); }
        public void ExecuteFree() { Run("فك الأسر", "free " + Target, false); }
        public void ExecuteGoto() { Run("روح له", "goto " + Target, false); }
        public void ExecuteBring() { Run("هاته عندك", "bring " + Target, true); }
        string Reason() { return (ReasonText ?? "").Trim(); }

        // ------------------------------------------------ economy
        public void ExecuteGold(string delta) { Run("فلوس " + delta, "gold " + Target + " " + delta, delta.StartsWith("-")); }
        public void ExecuteGoldZero() { Run("صفّر الفلوس", "gold " + Target + " 0", true); }
        public void ExecuteGoldCustom(string mode)
        {
            double v; var t = (AmountText ?? "").Trim().Replace(",", "");
            if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v < 0) { ShowResult(false, "اكتب مبلغ صحيح"); return; }
            var a = ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
            if (mode == "add") Run("زوّد " + a, "gold " + Target + " +" + a, false);
            else if (mode == "sub") Run("اخصم " + a, "gold " + Target + " -" + a, true);
            else Run("خلّي فلوسه " + a, "gold " + Target + " " + a, true);
        }
        public void ExecuteRenown(string delta) { Run("شهرة " + delta, "renown " + Target + " " + delta, delta.StartsWith("-")); }
        public void ExecuteInfluence(string delta) { Run("نفوذ " + delta, "influence " + Target + " " + delta, delta.StartsWith("-")); }

        // ------------------------------------------------ character
        void RefreshSkill()
        {
            if (skillIdx < 0) skillIdx = Skills.Length - 1; if (skillIdx >= Skills.Length) skillIdx = 0;
            var p = Sel; var cur = p == null ? 0 : Mj.N(Mj.D(p, "skills"), Skills[skillIdx][0], 0);
            SkillName = Skills[skillIdx][1] + "  (" + cur.ToString("0", CultureInfo.InvariantCulture) + ")";
        }
        public void ExecuteSkillPrev() { skillIdx--; RefreshSkill(); }
        public void ExecuteSkillNext() { skillIdx++; RefreshSkill(); }
        public void ExecuteSkillDelta(string delta)
        {
            var p = Sel; if (p == null) return;
            var cur = Mj.N(Mj.D(p, "skills"), Skills[skillIdx][0], 0); int d; int.TryParse(delta, out d);
            var nv = Math.Max(0, Math.Min(330, (int)cur + d));
            Run(Skills[skillIdx][1] + " = " + nv, "skill " + Target + " " + Skills[skillIdx][0] + " " + nv, d < 0);
        }
        public void ExecuteSkillSet()
        {
            int v; if (!int.TryParse((SkillLevelText ?? "").Trim(), out v) || v < 0 || v > 330) { ShowResult(false, "اكتب مستوى من 0 لـ 330"); return; }
            Run(Skills[skillIdx][1] + " = " + v, "skill " + Target + " " + Skills[skillIdx][0] + " " + v, false);
        }
        public void ExecuteSkillReset() { Run("صفّر كل المهارات", "skillreset " + Target, true); }
        public void ExecuteAttr() { Run("+1 نقطة صفات", "attr " + Target + " 1", false); }
        public void ExecuteFocus() { Run("+1 نقطة تركيز", "focus " + Target + " 1", false); }

        // ------------------------------------------------ army
        public void ExecuteTroopsAdd() { Run("ضيف جنود", "troops " + Target, false); }
        public void ExecuteTroopsClear() { Run("شيل كل الجنود", "troopsclear " + Target, true); }
        public void ExecuteTroopXp() { Run("+1000 خبرة للجنود", "troopxp " + Target + " 1000", false); }
        public void ExecutePrisonersAdd() { Run("ضيف أسرى", "prisoners " + Target, false); }
        public void ExecutePrisonersClear() { Run("شيل الأسرى", "prisonersclear " + Target, true); }

        // ------------------------------------------------ settlements / kingdoms
        void FilterSettlements()
        {
            var q = (SettlementSearch ?? "").Trim();
            SettlementMatches.Clear();
            foreach (var s in settlements.Where(x => q.Length == 0 || Mj.S(x, "name", "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).Take(5))
            {
                var row = new AdminRowVM(Mj.S(s, "id", ""), Mj.S(s, "name", ""), (Mj.S(s, "type", "") == "castle" ? "قلعة" : "مدينة") + "  •  " + Mj.S(s, "owner", ""),
                    r => { selSettlement = r.Key; selSettlementName = r.Title; SelectedSettlementText = r.Title; FilterSettlements(); }, null, null);
                row.IsSelected = row.Key == selSettlement;
                SettlementMatches.Add(row);
            }
        }
        public void ExecuteGiveSettlement() { if (selSettlement.Length == 0) { ShowResult(false, "اختار مدينة الأول"); return; } Run("ادّيله " + selSettlementName, "give " + Target + " " + selSettlement, true); }
        public void ExecuteMoveToSettlement() { if (selSettlement.Length == 0) { ShowResult(false, "اختار مدينة الأول"); return; } Run("انقل جيشه لـ " + selSettlementName, "tp " + Target + " " + selSettlement, false); }
        void TakeSettlement(string id, string name)
        {
            if (kingdoms.Count == 0) return;
            var k = kingdoms[Math.Max(0, Math.Min(kingdomIdx, kingdoms.Count - 1))];
            Run("اسحب " + name + " وادّيها لحاكم " + Mj.S(k, "name", ""), "take " + Target + " " + id + " " + Mj.S(k, "id", ""), true);
        }
        void RefreshKingdom()
        {
            if (kingdoms.Count == 0) { KingdomName = "—"; return; }
            if (kingdomIdx < 0) kingdomIdx = kingdoms.Count - 1; if (kingdomIdx >= kingdoms.Count) kingdomIdx = 0;
            KingdomName = Mj.S(kingdoms[kingdomIdx], "name", "");
        }
        public void ExecuteKingdomPrev() { kingdomIdx--; RefreshKingdom(); }
        public void ExecuteKingdomNext() { kingdomIdx++; RefreshKingdom(); }
        string KingdomId { get { return kingdoms.Count == 0 ? "" : Mj.S(kingdoms[kingdomIdx], "id", ""); } }
        public void ExecuteJoinKingdom() { Run("دخّله " + KingdomName, "kingdom " + Target + " " + KingdomId, true); }
        public void ExecuteVassal() { Run("خلّيه تابع لـ " + KingdomName, "vassal " + Target + " " + KingdomId, true); }
        public void ExecuteLeaveKingdom() { Run("طلّعه من مملكته", "leave " + Target, true); }

        // ------------------------------------------------ announce / server
        public void ExecuteAnnounce()
        {
            var t = (AnnounceText ?? "").Trim(); if (t.Length == 0) { ShowResult(false, "اكتب الإعلان الأول"); return; }
            AdminClient.Do("say " + t); AnnounceText = "";
        }
        public void ExecuteAnnouncePreset(string which)
        {
            var t = which == "rules" ? "التزموا بقواعد السيرفر — أي مخالفة هتتعاقب" : which == "event" ? "فيه حدث على السيرفر دلوقتي — تعالوا" : "السيرفر هيعمل ريستارت قريب — احفظوا شغلكم";
            AnnounceText = t;
        }
        public void ExecuteRestart(string minutes) { Ask("السيرفر هيقفل بعد " + minutes + " دقيقة (بعد تحذير للكل وحفظ). أكيد؟", () => AdminClient.Do("restart " + minutes)); }

        // ------------------------------------------------ confirm box
        void Ask(string text, Action yes) { ConfirmText = text; confirmAction = yes; HasConfirm = true; }
        public void ExecuteConfirmYes() { var a = confirmAction; confirmAction = null; HasConfirm = false; if (a != null) a(); }
        public void ExecuteConfirmNo() { confirmAction = null; HasConfirm = false; }
        public void ExecuteHideResult() { HasResult = false; }

        // ------------------------------------------------ permissions → visible sections
        void RefreshPerms()
        {
            CanKick = perms.Contains("kick"); CanBan = perms.Contains("ban"); CanChat = perms.Contains("chat"); CanAnnounce = perms.Contains("announce");
            CanRescue = perms.Contains("rescue"); CanMove = perms.Contains("move"); CanGold = perms.Contains("gold"); CanRenown = perms.Contains("renown");
            CanSkills = perms.Contains("skills"); CanTroops = perms.Contains("troops"); CanSettlements = perms.Contains("settlements"); CanKingdom = perms.Contains("kingdom");
            CanServer = perms.Contains("commands");
            CanManage = CanKick || CanBan || CanChat || CanRescue || CanMove;
            CanEconomy = CanGold || CanRenown; CanWorld = CanSettlements || CanKingdom || CanMove;
            RefreshSub();
        }

        // ------------------------------------------------ helpers
        static IEnumerable<object> L(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v is IEnumerable && !(v is string) ? ((IEnumerable)v).Cast<object>() : Enumerable.Empty<object>(); }
        static string N(Dictionary<string, object> p, string k) { return Mj.N(p, k, 0).ToString("N0", CultureInfo.InvariantCulture); }
        static string PName(Dictionary<string, object> p) { var h = Mj.S(p, "heroName", ""); var s = Mj.S(p, "platformName", ""); return h.Length > 0 ? h + (s.Length > 0 && s != h ? "  (" + s + ")" : "") : s; }
        static string Cut(string s, int n) { s = s ?? ""; return s.Length > n ? s.Substring(0, n) + "…" : s; }
        static string ActionAr(string a)
        {
            switch (a)
            {
                case "join": return "دخل"; case "leave": return "خرج"; case "kick": return "طرد"; case "ban": return "حظر"; case "unban": return "فك حظر";
                case "server-start": return "السيرفر اشتغل";
            }
            if (a.StartsWith("chat:")) return "!" + a.Substring(5);
            if (a.StartsWith("run:")) return a.Substring(4);
            if (a.StartsWith("denied:")) return "اتمنع !" + a.Substring(7);
            return a;
        }

        // ------------------------------------------------ bound properties
        string meText = "", onlineText = "", searchText = "", pageText = "", selName = "", l1 = "", l2 = "", l3 = "", amountText = "", reasonText = "", skillName = "", skillLevelText = "100",
               settlementSearch = "", selectedSettlementText = "اختار مدينة من القايمة", kingdomName = "", announceText = "", confirmText = "", resultText = "";
        bool isSubManage, isSubEconomy, isSubChar, isSubArmy, isSubWorld, hasNoSelected = true, hasNoOwned = true;
        [DataSourceProperty] public bool IsSubManage { get { return isSubManage; } set { B(ref isSubManage, value, "IsSubManage"); } }
        [DataSourceProperty] public bool IsSubEconomy { get { return isSubEconomy; } set { B(ref isSubEconomy, value, "IsSubEconomy"); } }
        [DataSourceProperty] public bool IsSubChar { get { return isSubChar; } set { B(ref isSubChar, value, "IsSubChar"); } }
        [DataSourceProperty] public bool IsSubArmy { get { return isSubArmy; } set { B(ref isSubArmy, value, "IsSubArmy"); } }
        [DataSourceProperty] public bool IsSubWorld { get { return isSubWorld; } set { B(ref isSubWorld, value, "IsSubWorld"); } }
        [DataSourceProperty] public bool HasNoSelected { get { return hasNoSelected; } set { B(ref hasNoSelected, value, "HasNoSelected"); } }
        [DataSourceProperty] public bool HasNoOwned { get { return hasNoOwned; } set { B(ref hasNoOwned, value, "HasNoOwned"); } }
        bool isPlayersTab, isAnnounceTab, isBansTab, isLogTab, isServerTab, hasSelected, hasPages, hasOwned, hasNoBans, hasConfirm, hasResult, resultOk,
             canKick, canBan, canChat, canAnnounce, canRescue, canMove, canGold, canRenown, canSkills, canTroops, canSettlements, canKingdom, canServer, canManage, canEconomy, canWorld;

        void S(ref string f, string v, string n) { v = v ?? ""; if (v != f) { f = v; OnPropertyChangedWithValue<string>(v, n); } }
        void B(ref bool f, bool v, string n) { if (v != f) { f = v; OnPropertyChangedWithValue(v, n); } }

        [DataSourceProperty] public string TitleText { get { return "لوحة الإدارة"; } }
        [DataSourceProperty] public string MeText { get { return meText; } set { S(ref meText, value, "MeText"); } }
        [DataSourceProperty] public string OnlineText { get { return onlineText; } set { S(ref onlineText, value, "OnlineText"); } }
        [DataSourceProperty] public string SearchText { get { return searchText; } set { var o = searchText; S(ref searchText, value, "SearchText"); if (o != searchText) { page = 0; RefreshList(); } } }
        [DataSourceProperty] public string PageText { get { return pageText; } set { S(ref pageText, value, "PageText"); } }
        [DataSourceProperty] public string SelName { get { return selName; } set { S(ref selName, value, "SelName"); } }
        [DataSourceProperty] public string SelLine1 { get { return l1; } set { S(ref l1, value, "SelLine1"); } }
        [DataSourceProperty] public string SelLine2 { get { return l2; } set { S(ref l2, value, "SelLine2"); } }
        [DataSourceProperty] public string SelLine3 { get { return l3; } set { S(ref l3, value, "SelLine3"); } }
        [DataSourceProperty] public string AmountText { get { return amountText; } set { S(ref amountText, value, "AmountText"); } }
        [DataSourceProperty] public string ReasonText { get { return reasonText; } set { S(ref reasonText, value, "ReasonText"); } }
        [DataSourceProperty] public string SkillName { get { return skillName; } set { S(ref skillName, value, "SkillName"); } }
        [DataSourceProperty] public string SkillLevelText { get { return skillLevelText; } set { S(ref skillLevelText, value, "SkillLevelText"); } }
        [DataSourceProperty] public string SettlementSearch { get { return settlementSearch; } set { var o = settlementSearch; S(ref settlementSearch, value, "SettlementSearch"); if (o != settlementSearch) FilterSettlements(); } }
        [DataSourceProperty] public string SelectedSettlementText { get { return selectedSettlementText; } set { S(ref selectedSettlementText, value, "SelectedSettlementText"); } }
        [DataSourceProperty] public string KingdomName { get { return kingdomName; } set { S(ref kingdomName, value, "KingdomName"); } }
        [DataSourceProperty] public string AnnounceText { get { return announceText; } set { S(ref announceText, value, "AnnounceText"); } }
        [DataSourceProperty] public string ConfirmText { get { return confirmText; } set { S(ref confirmText, value, "ConfirmText"); } }
        [DataSourceProperty] public string ResultText { get { return resultText; } set { S(ref resultText, value, "ResultText"); } }

        [DataSourceProperty] public bool IsPlayersTab { get { return isPlayersTab; } set { B(ref isPlayersTab, value, "IsPlayersTab"); } }
        [DataSourceProperty] public bool IsAnnounceTab { get { return isAnnounceTab; } set { B(ref isAnnounceTab, value, "IsAnnounceTab"); } }
        [DataSourceProperty] public bool IsBansTab { get { return isBansTab; } set { B(ref isBansTab, value, "IsBansTab"); } }
        [DataSourceProperty] public bool IsLogTab { get { return isLogTab; } set { B(ref isLogTab, value, "IsLogTab"); } }
        [DataSourceProperty] public bool IsServerTab { get { return isServerTab; } set { B(ref isServerTab, value, "IsServerTab"); } }
        [DataSourceProperty] public bool HasSelected { get { return hasSelected; } set { B(ref hasSelected, value, "HasSelected"); } }
        [DataSourceProperty] public bool HasPages { get { return hasPages; } set { B(ref hasPages, value, "HasPages"); } }
        [DataSourceProperty] public bool HasOwned { get { return hasOwned; } set { B(ref hasOwned, value, "HasOwned"); } }
        [DataSourceProperty] public bool HasNoBans { get { return hasNoBans; } set { B(ref hasNoBans, value, "HasNoBans"); } }
        [DataSourceProperty] public bool HasConfirm { get { return hasConfirm; } set { B(ref hasConfirm, value, "HasConfirm"); } }
        [DataSourceProperty] public bool HasResult { get { return hasResult; } set { B(ref hasResult, value, "HasResult"); } }
        [DataSourceProperty] public bool ResultOk { get { return resultOk; } set { B(ref resultOk, value, "ResultOk"); } }
        [DataSourceProperty] public bool CanKick { get { return canKick; } set { B(ref canKick, value, "CanKick"); } }
        [DataSourceProperty] public bool CanBan { get { return canBan; } set { B(ref canBan, value, "CanBan"); } }
        [DataSourceProperty] public bool CanChat { get { return canChat; } set { B(ref canChat, value, "CanChat"); } }
        [DataSourceProperty] public bool CanAnnounce { get { return canAnnounce; } set { B(ref canAnnounce, value, "CanAnnounce"); } }
        [DataSourceProperty] public bool CanRescue { get { return canRescue; } set { B(ref canRescue, value, "CanRescue"); } }
        [DataSourceProperty] public bool CanMove { get { return canMove; } set { B(ref canMove, value, "CanMove"); } }
        [DataSourceProperty] public bool CanGold { get { return canGold; } set { B(ref canGold, value, "CanGold"); } }
        [DataSourceProperty] public bool CanRenown { get { return canRenown; } set { B(ref canRenown, value, "CanRenown"); } }
        [DataSourceProperty] public bool CanSkills { get { return canSkills; } set { B(ref canSkills, value, "CanSkills"); } }
        [DataSourceProperty] public bool CanTroops { get { return canTroops; } set { B(ref canTroops, value, "CanTroops"); } }
        [DataSourceProperty] public bool CanSettlements { get { return canSettlements; } set { B(ref canSettlements, value, "CanSettlements"); } }
        [DataSourceProperty] public bool CanKingdom { get { return canKingdom; } set { B(ref canKingdom, value, "CanKingdom"); } }
        [DataSourceProperty] public bool CanServer { get { return canServer; } set { B(ref canServer, value, "CanServer"); } }
        [DataSourceProperty] public bool CanManage { get { return canManage; } set { B(ref canManage, value, "CanManage"); } }
        [DataSourceProperty] public bool CanEconomy { get { return canEconomy; } set { B(ref canEconomy, value, "CanEconomy"); } }
        [DataSourceProperty] public bool CanWorld { get { return canWorld; } set { B(ref canWorld, value, "CanWorld"); } }

        [DataSourceProperty] public MBBindingList<AdminRowVM> Players { get; set; }
        [DataSourceProperty] public MBBindingList<AdminRowVM> SettlementMatches { get; set; }
        [DataSourceProperty] public MBBindingList<AdminRowVM> Owned { get; set; }
        [DataSourceProperty] public MBBindingList<AdminRowVM> Bans { get; set; }
        [DataSourceProperty] public MBBindingList<AdminRowVM> LogLines { get; set; }
    }
}

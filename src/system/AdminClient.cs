// =====================================================================================
//  system/AdminClient.cs — لوحة الإدارة جوه اللعبة (على جهاز الأدمن)  — v14 (التصميم المعتمد)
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
using System.IO;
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
                try { UiKeep.Tick(); } catch (Exception se) { Log.W("UiKeep: " + se.Message); }   // 29/11: the game's menus are the game's own again; only the admin panel and the character choice (system/UiKeep.cs)
                if (menu != null) ((AdminMenu)menu).TickMenu();
                if (Input.IsKeyPressed(InputKey.F10) && Input.IsKeyDown(InputKey.LeftControl) && Input.IsKeyDown(InputKey.LeftShift) && PreviewAllowed())
                {
                    if (menu != null) Close(); else OpenPreview();
                }
                else if (Input.IsKeyPressed(InputKey.F10) && !Typing())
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
            if (Preview) return true;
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

        // ------------------------------------------------------------ offline preview of the menu (sample data, nothing is sent)
        public static bool Preview;
        static bool PreviewAllowed()
        {
            try
            {
                var module = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(AdminClient).Assembly.Location), "..", ".."));
                return File.Exists(Path.Combine(module, "aurelion", "preview.txt"));
            }
            catch { return false; }
        }
        static void OpenPreview()
        {
            Preview = true;
            var hello = "{\"me\":{\"name\":\"Ahmed Hafez\",\"level\":\"admin\",\"cid\":\"c1\",\"perms\":[\"view\",\"kick\",\"ban\",\"chat\",\"announce\",\"rescue\",\"move\",\"gold\",\"renown\",\"skills\",\"troops\",\"settlements\",\"kingdom\",\"commands\"]},\"settlements\":[],\"kingdoms\":[]}";
            var players = "{\"players\":["
                + "{\"controllerId\":\"c1\",\"heroName\":\"Ahmed Hafez\",\"platformName\":\"Ahmed Hafez\",\"clan\":\"أوريليون\",\"kingdom\":\"الإمبراطورية الشمالية\",\"tier\":4,\"gold\":128450,\"renown\":1240,\"influence\":312,\"troops\":186,\"prisoners\":9,\"ping\":\"22\",\"warnings\":\"0\",\"muted\":\"\",\"isAdmin\":true,\"settlements\":[\"إيكونيا\"],\"settlementIds\":[\"town_EN1\"]},"
                + "{\"controllerId\":\"c2\",\"heroName\":\"Ghuzid\",\"platformName\":\"Ghuzid\",\"clan\":\"الغزّي\",\"kingdom\":\"فلاندريا\",\"tier\":3,\"gold\":83450,\"renown\":900,\"influence\":120,\"troops\":140,\"prisoners\":2,\"ping\":\"48\",\"warnings\":\"1\",\"muted\":\"\",\"isAdmin\":false,\"settlements\":[],\"settlementIds\":[]},"
                + "{\"controllerId\":\"c3\",\"heroName\":\"Saif\",\"platformName\":\"Saif\",\"clan\":\"السيوف\",\"kingdom\":\"ستورجيا\",\"tier\":2,\"gold\":20100,\"renown\":410,\"influence\":40,\"troops\":77,\"prisoners\":0,\"ping\":\"71\",\"warnings\":\"0\",\"muted\":\"\",\"isAdmin\":false,\"settlements\":[],\"settlementIds\":[]},"
                + "{\"controllerId\":\"c4\",\"heroName\":\"Nour\",\"platformName\":\"Nour\",\"clan\":\"النور\",\"kingdom\":\"\",\"tier\":1,\"gold\":5400,\"renown\":150,\"influence\":0,\"troops\":31,\"prisoners\":0,\"ping\":\"64\",\"warnings\":\"0\",\"muted\":\"30 دقيقة\",\"isAdmin\":false,\"settlements\":[],\"settlementIds\":[]}"
                + "]}";
            Handle("hello", Mj.Parse(hello) as Dictionary<string, object> ?? new Dictionary<string, object>());
            Handle("players", Mj.Parse(players) as Dictionary<string, object> ?? new Dictionary<string, object>());
            var t0 = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var alerts = "{\"alerts\":[{\"time\":\"" + t0 + " 13:58:10\",\"kind\":\"gold\",\"target\":\"c2\",\"targetName\":\"Ghuzid\",\"title\":\"فلوس زادت 40,000 في دقيقة\",\"text\":\"من غير بيع ولا معركة — من 43,450 لـ 83,450\",\"fix\":\"gold c2 43450\"},"
                + "{\"time\":\"" + t0 + " 12:40:00\",\"kind\":\"ip\",\"target\":\"c3,c4\",\"targetName\":\"\",\"title\":\"لاعبين من نفس الـ IP\",\"text\":\"Saif و Nour داخلين من نفس الجهاز\"},"
                + "{\"time\":\"" + t0 + " 11:02:00\",\"kind\":\"troops\",\"target\":\"c3\",\"targetName\":\"Saif\",\"title\":\"جنود زادت 160 في دقيقة\",\"text\":\"من غير تجنيد في مدينة\"}],"
                + "\"rules\":[{\"name\":\"فلوس غريبة\",\"limit\":\"أكتر من 100,000 دينار في الدقيقة\",\"on\":true},{\"name\":\"شهرة غريبة\",\"limit\":\"أكتر من 300 في الدقيقة\",\"on\":true},{\"name\":\"جنود غريبة\",\"limit\":\"أكتر من 150 جندي في الدقيقة\",\"on\":true},{\"name\":\"نفس الـ IP\",\"limit\":\"أكتر من لاعب من نفس الجهاز\",\"on\":true},{\"name\":\"كود أدمن غلط\",\"limit\":\"3 محاولات غلط ← قفل 10 دقايق\",\"on\":true}]}";
            var log = "{\"lines\":[{\"time\":\"" + t0 + " 14:12:00\",\"byName\":\"Ahmed Hafez\",\"action\":\"chat:gold\",\"target\":\"c2\",\"targetName\":\"Ghuzid\",\"reason\":\"gold c2 +5000\",\"output\":\"✓\",\"ok\":true},"
                + "{\"time\":\"" + t0 + " 14:05:00\",\"byName\":\"Saif\",\"action\":\"chat:unstuck\",\"target\":\"c4\",\"targetName\":\"Nour\",\"reason\":\"unstuck c4\",\"output\":\"✓\",\"ok\":true},"
                + "{\"time\":\"" + t0 + " 13:59:00\",\"byName\":\"Saif\",\"action\":\"chat:mute\",\"target\":\"c4\",\"targetName\":\"Nour\",\"reason\":\"mute c4 30\",\"output\":\"✓\",\"ok\":true},"
                + "{\"time\":\"" + t0 + " 13:20:00\",\"byName\":\"Ahmed Hafez\",\"action\":\"chat:leave\",\"target\":\"c3\",\"targetName\":\"Saif\",\"reason\":\"leave c3 keep\",\"output\":\"✓\",\"ok\":true},"
                + "{\"time\":\"" + t0 + " 13:02:00\",\"byName\":\"Unknown\",\"action\":\"denied:ban\",\"target\":\"\",\"targetName\":\"\",\"reason\":\"ban c2\",\"output\":\"مرفوض\",\"ok\":false},"
                + "{\"time\":\"" + t0 + " 13:00:00\",\"byName\":\"Ahmed Hafez\",\"action\":\"chat:banner\",\"target\":\"\",\"targetName\":\"\",\"reason\":\"banner بطولة الساحة النهارده الساعة 9 بالليل في برافين.\",\"output\":\"✓\",\"ok\":true},"
                + "{\"time\":\"" + t0 + " 12:31:00\",\"byName\":\"\",\"action\":\"join\",\"target\":\"c2\",\"targetName\":\"Ghuzid\",\"reason\":\"\",\"output\":\"\",\"ok\":true}]}";
            var health = "{\"online\":4,\"known\":62,\"uptimeMin\":102,\"date\":\"Spring 12, 1084\",\"mode\":\"StoppablePlay\",\"frameMs\":16.4,\"alwaysTime\":true,\"timeFixes\":3,\"timeBlocked\":11,\"version\":9,\"bans\":6,\"tempBans\":2,\"alertsToday\":3,\"catchUp\":false,\"lastSave\":\"13:00\",\"lastSaveMin\":12,"
                + "\"admins\":[{\"name\":\"Ahmed Hafez\",\"level\":\"admin\",\"online\":true,\"perms\":14},{\"name\":\"Saif\",\"level\":\"moderator\",\"online\":true,\"perms\":7},{\"name\":\"Nour\",\"level\":\"observer\",\"online\":false,\"perms\":1}],"
                + "\"schedules\":[{\"id\":\"1\",\"next\":\"" + t0 + " 15:00:00\",\"every\":60,\"mode\":\"chat\",\"text\":\"ادخلوا الديسكورد عشان التحديثات والمسابقات.\",\"by\":\"Ahmed Hafez\"}]}";
            var bans = "{\"bans\":[{\"controllerId\":\"76561198000004412\",\"name\":\"Cheater_X\",\"reason\":\"تعديل فلوس ببرنامج\",\"by\":\"Ahmed Hafez\"},{\"controllerId\":\"76561198000000931\",\"name\":\"Spammer22\",\"reason\":\"إعلانات سيرفر تاني\",\"by\":\"Saif\",\"until\":\"" + DateTime.Now.AddHours(3).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "\"}]}";
            Handle("alerts", Mj.Parse(alerts) as Dictionary<string, object> ?? new Dictionary<string, object>());
            Handle("log", Mj.Parse(log) as Dictionary<string, object> ?? new Dictionary<string, object>());
            Handle("health", Mj.Parse(health) as Dictionary<string, object> ?? new Dictionary<string, object>());
            Handle("bans", Mj.Parse(bans) as Dictionary<string, object> ?? new Dictionary<string, object>());
            if (vm != null) vm.ShowResult(true, "معاينة: بيانات تجريبية، مفيش حاجة بتتبعت للسيرفر");
        }

        static void Request()
        {
            Preview = false;
            if (Send("!ui hello lite")) { waitingSince = DateTime.UtcNow; Toast("بفتح لوحة الإدارة…", true); }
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

        static bool asked;
        static void Handle(string kind, Dictionary<string, object> d)
        {
            switch (kind)
            {
                case "denied":
                    waitingSince = DateTime.MinValue;
                    Toast("لوحة الإدارة للأدمنز بس.", false);
                    break;
                case "hello":
                    asked = waitingSince != DateTime.MinValue; waitingSince = DateTime.MinValue;
                    if (vm == null) vm = new AdminMenuVM();
                    vm.LoadHello(d);
                    if (menu == null && asked) { var m = new AdminMenu(vm); m.Open(); menu = m; }
                    break;
                case "pin":
                    asked = waitingSince != DateTime.MinValue; waitingSince = DateTime.MinValue;
                    if (vm == null) vm = new AdminMenuVM();
                    vm.ShowPin(Mj.S(d, "name", ""), Mj.S(d, "error", ""), Mj.S(d, "locked", ""));
                    if (menu == null && asked) { var m = new AdminMenu(vm); m.Open(); menu = m; }
                    break;
                case "players": if (vm != null) vm.LoadPlayers(d); break;
                case "result": if (vm != null) vm.ShowResultU(Mj.B(d, "ok", false), Mj.S(d, "text", ""), Mj.B(d, "undo", false)); else Toast(Mj.S(d, "text", ""), Mj.B(d, "ok", false)); break;
                case "alerts": if (vm != null) vm.LoadAlerts(d); break;
                case "health": if (vm != null) vm.LoadHealth(d); break;
                case "banner": ShowBanner(Mj.S(d, "text", ""), Mj.S(d, "by", ""), (long)Mj.N(d, "nid", 0)); break;
                case "bans": if (vm != null) vm.LoadBans(d); break;
                case "log": if (vm != null) vm.LoadLog(d); break;
                case "world": if (vm != null) vm.LoadWorldPart(d); break;
            }
        }

        public static void Close()
        {
            if (menu == null) return;
            try { ((AdminMenu)menu).CloseMenu(); } catch (Exception e) { Log.W("AdminClient.Close: " + e.Message); }
            menu = null; vm = null; Preview = false;
        }

        // an announcement from the admins in the middle of every player's screen (the game's big notice), plus a gold line in the messages
        // v16: the same announcement can come twice (chat on the map + the 10 s report, which also works inside a battle):
        // shown once per id
        static readonly HashSet<long> shownNotices = new HashSet<long>();
        public static void ShowBanner(string text, string by, long id)
        {
            if (id > 0) { lock (shownNotices) { if (!shownNotices.Add(id)) return; if (shownNotices.Count > 200) shownNotices.Clear(); } }
            ShowBanner(text, by);
        }
        public static void ShowBanner(string text, string by)
        {
            if ((text ?? "").Trim().Length == 0) return;
            try
            {
                var tt = AccessTools.TypeByName("TaleWorlds.Localization.TextObject");
                var ctor = tt.GetConstructors().FirstOrDefault(c => c.GetParameters().Length >= 1 && c.GetParameters()[0].ParameterType == typeof(string));
                var ps = ctor.GetParameters(); var args = new object[ps.Length]; args[0] = "إعلان من الإدارة:  " + text;
                for (int i = 1; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
                var to = ctor.Invoke(args);
                var mi = AccessTools.TypeByName("TaleWorlds.Core.MBInformationManager");
                var m = mi == null ? null : mi.GetMethods(BindingFlags.Static | BindingFlags.Public).FirstOrDefault(x => x.Name == "AddQuickInformation" && x.GetParameters().Length >= 1 && x.GetParameters()[0].ParameterType == tt);
                if (m != null)
                {
                    var mp = m.GetParameters(); var a2 = new object[mp.Length]; a2[0] = to;
                    for (int i = 1; i < mp.Length; i++) a2[i] = mp[i].HasDefaultValue ? mp[i].DefaultValue : (mp[i].ParameterType.IsValueType ? Activator.CreateInstance(mp[i].ParameterType) : null);
                    if (mp.Length > 1 && mp[1].ParameterType == typeof(int)) a2[1] = 6000;   // stays a few seconds longer
                    m.Invoke(null, a2);
                }
            }
            catch (Exception e) { Log.W("AdminClient.Banner: " + (e.InnerException ?? e).Message); }
            try { InformationManager.DisplayMessage(new InformationMessage(UiText.L("[Server announcement]  ", "[إعلان من الإدارة]  ") + text, Color.FromUint(0xFFF7F2E0))); } catch { }
        }

        public static void Toast(string text, bool ok)
        {
            try { InformationManager.DisplayMessage(new InformationMessage(text, ok ? Color.FromUint(0xFFA9C4EC) : Color.FromUint(0xFFE56B6F))); } catch { }
        }
    }

    // ---------------------------------------------------------------- Aurelion skin: custom images inside the game UI (all reflection, never throws)
    // The image lives as a loose PNG in <module>\GUI\SpriteSheets\<file>; its sprite/part definitions are in GUI\Sprites\AurelionSpriteData.xml.
    // EnsureSprite() hands the PNG to the game's sprite category, and returns false (caller keeps the plain background) if anything is off.
    public static class AurelionSkin
    {
        static readonly Dictionary<string, int> fails = new Dictionary<string, int>(); public static string Status = "";
        static void Fail(string category) { int n; fails.TryGetValue(category, out n); fails[category] = n + 1; }
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        static Type T(string name) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { try { var t = a.GetType(name, false); if (t != null) return t; } catch { } } return null; }
        static object Static(Type t, string prop) { var p = t.GetProperty(prop, All); if (p != null) return p.GetValue(null, null); var f = t.GetField(prop, All); return f != null ? f.GetValue(null) : null; }
        static object Get(object o, string prop) { var p = o.GetType().GetProperty(prop, All); if (p != null) return p.GetValue(o, null); var f = o.GetType().GetField(prop, All); return f != null ? f.GetValue(o) : null; }

        static void Note(string s) { Status = s; try { Aurelion.Core.Log.W("Skin: " + s); } catch { } }

        static string Sig(MethodInfo m) { return m.Name + "(" + string.Join(", ", m.GetParameters().Select(x => x.ParameterType.Name).ToArray()) + ")"; }
        static bool Alive(object tex)
        {
            if (tex == null) return false;
            try { var v = Get(tex, "IsValid"); if (v is bool) return (bool)v; } catch { }
            return true;
        }

        // The engine's texture factory changed between game versions, so every overload is tried with arguments built from its parameter types.
        static object MakeEngineTexture(string dir, string file, string moduleName)
        {
            var tt = T("TaleWorlds.Engine.Texture");
            if (tt == null) { Note("Texture type missing"); return null; }
            var full = Path.Combine(dir, file);
            var rel1 = "../../Modules/" + moduleName + "/GUI/SpriteSheets/"; var rel2 = "Modules/" + moduleName + "/GUI/SpriteSheets/";
            var dirSep = dir + Path.DirectorySeparatorChar;
            var names = new[] { "CreateTextureFromPath", "LoadTextureFromPath", "CreateFromByteArray", "CreateFromMemory" };
            foreach (var m in tt.GetMethods(All)) if (m.IsStatic && names.Contains(m.Name)) Note("overload " + Sig(m));

            // easiest route: hand the PNG file bytes to the engine
            try
            {
                var bytes = File.ReadAllBytes(full);
                foreach (var m in tt.GetMethods(All))
                {
                    if (!m.IsStatic || m.Name != "CreateFromMemory") continue;
                    var ps0 = m.GetParameters();
                    if (ps0.Length < 1 || ps0[0].ParameterType != typeof(byte[])) continue;
                    var a0 = new object[ps0.Length]; a0[0] = bytes;
                    for (int i = 1; i < ps0.Length; i++) a0[i] = ps0[i].HasDefaultValue ? ps0[i].DefaultValue : (ps0[i].ParameterType.IsValueType ? Activator.CreateInstance(ps0[i].ParameterType) : null);
                    try { var r0 = m.Invoke(null, a0); Note("CreateFromMemory returned " + (r0 == null ? "null" : r0.GetType().Name + " valid=" + Alive(r0))); if (Alive(r0)) { Note("texture via " + Sig(m)); return r0; } } catch (Exception e0) { Note("memory try failed: " + (e0.InnerException ?? e0).Message); }
                }
            }
            catch (Exception e1) { Note("memory route failed: " + e1.Message); }

            foreach (var m in tt.GetMethods(All))
            {
                if (!m.IsStatic || m.Name != "CreateTextureFromPath") continue;
                var ps = m.GetParameters();
                var tries = new List<object[]>();
                if (ps.Length == 2 && ps[0].ParameterType == typeof(string) && ps[1].ParameterType == typeof(string))
                { tries.Add(new object[] { dirSep, file }); tries.Add(new object[] { rel1, file }); tries.Add(new object[] { rel2, file }); tries.Add(new object[] { dir, file }); }
                else if (ps.Length == 1 && ps[0].ParameterType == typeof(string)) { tries.Add(new object[] { full }); tries.Add(new object[] { rel1 + file }); }
                else if (ps.Length >= 1 && ps[0].ParameterType.Name == "PlatformFilePath")
                {
                    var fpT = ps[0].ParameterType; var dpT = T("TaleWorlds.Library.PlatformDirectoryPath"); var ftT = T("TaleWorlds.Library.PlatformFileType");
                    if (dpT != null && ftT != null)
                        foreach (var ft in Enum.GetValues(ftT))
                            foreach (var d in new[] { dir, rel1, rel2 })
                            {
                                try
                                {
                                    var dp = Activator.CreateInstance(dpT, new object[] { ft, d });
                                    var fp = Activator.CreateInstance(fpT, new object[] { dp, file });
                                    var args = new object[ps.Length]; args[0] = fp;
                                    for (int i = 1; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : (ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null);
                                    tries.Add(args);
                                } catch (Exception ec) { Note("path ctor failed: " + (ec.InnerException ?? ec).Message); }
                            }
                }
                foreach (var a in tries)
                {
                    try { var r = m.Invoke(null, a); if (Alive(r)) { Note("texture via " + Sig(m)); return r; } else Note("path route gave an invalid texture"); } catch (Exception e) { Note("try failed: " + (e.InnerException ?? e).Message); }
                }
            }
            // fallback: decode the PNG ourselves and hand raw pixels to the engine
            try
            {
                System.Reflection.Assembly drawing = null; try { drawing = System.Reflection.Assembly.Load("System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a"); } catch { }
                var bmpT = drawing == null ? null : drawing.GetType("System.Drawing.Bitmap"); var rectT = drawing == null ? null : drawing.GetType("System.Drawing.Rectangle");
                if (bmpT == null || rectT == null) { Note("System.Drawing missing"); return null; }
                var bmp = Activator.CreateInstance(bmpT, new object[] { full });
                int w = (int)Get(bmp, "Width"), h = (int)Get(bmp, "Height");
                var rect = Activator.CreateInstance(rectT, new object[] { 0, 0, w, h });
                var lb = bmpT.GetMethods().First(x => x.Name == "LockBits" && x.GetParameters().Length == 3 && x.GetParameters()[1].ParameterType.IsEnum && x.GetParameters()[2].ParameterType.IsEnum);
                var bd = lb.Invoke(bmp, new object[] { rect, Enum.ToObject(lb.GetParameters()[1].ParameterType, 1), Enum.ToObject(lb.GetParameters()[2].ParameterType, 2498570) });
                var scan0 = (IntPtr)Get(bd, "Scan0"); int stride = (int)Get(bd, "Stride");
                var buf = new byte[w * h * 4];
                for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(new IntPtr(scan0.ToInt64() + (long)y * stride), buf, y * w * 4, w * 4);
                bmpT.GetMethod("UnlockBits").Invoke(bmp, new object[] { bd });
                for (int i = 0; i < buf.Length; i += 4) { var b0 = buf[i]; buf[i] = buf[i + 2]; buf[i + 2] = b0; }   // BGRA -> RGBA
                foreach (var m in tt.GetMethods(All))
                {
                    if (!m.IsStatic || m.Name != "CreateFromByteArray") continue;
                    var ps = m.GetParameters();
                    if (ps.Length < 3 || ps[0].ParameterType != typeof(byte[])) continue;
                    var args = new object[ps.Length]; args[0] = buf; args[1] = w; args[2] = h;
                    for (int i = 3; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : (ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null);
                    try { var r = m.Invoke(null, args); if (Alive(r)) { Note("texture via raw pixels " + Sig(m)); return r; } } catch (Exception e) { Note("raw try failed: " + (e.InnerException ?? e).Message); }
                }
            }
            catch (Exception e) { Note("raw fallback failed: " + (e.InnerException ?? e).Message); }
            return null;
        }

        public static bool EnsureSprite(string category, string pngFile)
        {
            int failed; if (fails.TryGetValue(category, out failed) && failed >= 3) return false;
            try
            {
                var uiRes = T("TaleWorlds.Engine.GauntletUI.UIResourceManager");
                if (uiRes == null) { Fail(category); Note("UIResourceManager missing"); return false; }
                var sd = Static(uiRes, "SpriteData");
                if (sd == null) { Fail(category); Note("SpriteData null"); return false; }
                var cats = Get(sd, "SpriteCategories") as IDictionary;
                if (cats == null) { Fail(category); Note("categories null"); return false; }

                // if the game did not pick up our sprite xml by itself, load it ourselves and copy it in
                if (!cats.Contains(category))
                {
                    var sdType = sd.GetType();
                    var mine = Activator.CreateInstance(sdType, new object[] { "AurelionSpriteData" });
                    var depot = Static(uiRes, "UIResourceDepot");
                    var lm = sdType.GetMethod("LoadFromDepot", All);
                    if (lm == null || depot == null) { Fail(category); Note("cannot load sprite xml"); return false; }
                    lm.Invoke(mine, new object[] { depot });
                    foreach (var prop in new[] { "SpriteCategories", "SpriteParts", "Sprites" })
                    {
                        var src = Get(mine, prop) as IDictionary; var dst = Get(sd, prop) as IDictionary;
                        if (src == null || dst == null) continue;
                        foreach (DictionaryEntry de in src) dst[de.Key] = de.Value;
                    }
                    cats = Get(sd, "SpriteCategories") as IDictionary;
                    if (!cats.Contains(category)) { Fail(category); Note("category not found in xml"); return false; }
                }

                var cat = cats[category];
                var sheets = Get(cat, "SpriteSheets") as IList;
                if (sheets == null) { Fail(category); Note("no sheets list"); return false; }
                if (sheets.Count > 0)
                {   // already injected: make sure the texture is still alive
                    try { var tex0 = sheets[0]; var valid = Get(tex0, "IsValid"); if (valid is bool && (bool)valid) return true; } catch { }
                    sheets.Clear();
                }

                var asmPath = typeof(AurelionSkin).Assembly.Location;
                var module = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(asmPath), "..", ".."));
                var dir = Path.Combine(module, "GUI", "SpriteSheets");
                if (Path.IsPathRooted(pngFile)) { dir = Path.GetDirectoryName(pngFile); pngFile = Path.GetFileName(pngFile); }   // a picture saved on this computer (the hero card)
                if (!File.Exists(Path.Combine(dir, pngFile))) { Fail(category); Note("image missing: " + pngFile); return false; }

                var eng = MakeEngineTexture(dir, pngFile, Path.GetFileName(module));
                if (eng == null) { Fail(category); Note("texture could not be created"); return false; }

                try { var keep = eng.GetType().GetMethod("SetTextureAsAlwaysValid", All); if (keep != null) keep.Invoke(eng, null); } catch { }
                // every texture needs its own name: the engine keeps one image material per texture name, so nameless textures end up drawing each other
                try { var np = eng.GetType().GetProperty("Name", All); if (np != null && np.CanWrite) np.SetValue(eng, "aurelion_" + category, null); Note("name " + (np == null ? "?" : Convert.ToString(np.GetValue(eng, null)))); } catch (Exception en) { Note("name failed: " + (en.InnerException ?? en).Message); }
                var wrapType = T("TaleWorlds.Engine.GauntletUI.EngineTexture");
                var twoDType = T("TaleWorlds.TwoDimension.Texture");
                if (wrapType == null || twoDType == null) { Fail(category); Note("texture types missing"); return false; }
                var wrap = Activator.CreateInstance(wrapType, new object[] { eng });
                var tex = Activator.CreateInstance(twoDType, new object[] { wrap });
                sheets.Add(tex);
                var isLoaded = cat.GetType().GetProperty("IsLoaded", All);
                if (isLoaded != null) isLoaded.SetValue(cat, true, null);
                Note("ok " + category);
                return true;
            }
            catch (Exception e) { Fail(category); Note("failed: " + (e.InnerException != null ? e.InnerException.Message : e.Message)); return false; }
        }
    }

    // ---------------------------------------------------------------- the window (same way Coop opens its chat)
    // ScreenManager.RemoveGlobalLayer has a different signature between game builds: find it at run time, so closing never breaks.
    public static class AurLayers
    {
        public static void Remove(GlobalLayer g)
        {
            foreach (var m in typeof(ScreenManager).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static))
            {
                if (m.Name != "RemoveGlobalLayer") continue;
                var ps = m.GetParameters();
                if (ps.Length == 0 || !ps[0].ParameterType.IsAssignableFrom(g.GetType())) continue;
                var args = new object[ps.Length]; args[0] = g;
                for (int i = 1; i < ps.Length; i++)
                    args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : (ps[i].ParameterType == typeof(bool) ? (object)true : (ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null));
                m.Invoke(null, args); return;
            }
            throw new MissingMethodException("ScreenManager.RemoveGlobalLayer");
        }
    }

    public class AdminMenu : GlobalLayer
    {
        readonly AdminMenuVM vm; GauntletLayer layer; object movie;
        public AdminMenu(AdminMenuVM vm) { this.vm = vm; }

        AurAnim anim;
        public void Open()
        {
            try { vm.HasBg = AurelionSkin.EnsureSprite("aur_throne", "aur_throne_1.png"); } catch { vm.HasBg = false; }
            try { vm.HasUi = AurelionSkin.EnsureSprite("aur_ui", "aur_ui_1.png"); } catch { vm.HasUi = false; }
            try { AurFont.Ensure(); } catch (Exception e) { Log.W("Font: " + (e.InnerException ?? e).Message); }
            try
            {
                layer = new GauntletLayer("AurelionAdmin", 4100, false);
                movie = layer.LoadMovie("AurelionAdmin", vm);
                layer.InputRestrictions.SetInputRestrictions(true);
                Layer = layer;
                ScreenManager.AddGlobalLayer(this, true);
                layer.IsFocusLayer = true;
                ScreenManager.TrySetFocus(layer);
                try { anim = new AurAnim(layer, movie, vm); } catch (Exception e) { anim = null; Log.W("Anim off: " + (e.InnerException ?? e).Message); }
            }
            catch { Cleanup(false); throw; }
        }

        public void TickMenu()
        {
            if (layer == null) return;
            if (anim != null) { try { anim.Tick(); } catch (Exception e) { anim = null; Log.W("Anim off: " + (e.InnerException ?? e).Message); } }
            if (vm.Frame14()) { AdminClient.Close(); return; }
            if (!layer.IsFocusLayer && !vm.HasConfirm) { layer.IsFocusLayer = true; ScreenManager.TrySetFocus(layer); }
        }

        public void CloseMenu() { Cleanup(true); }

        void Cleanup(bool finalize)
        {
            if (layer == null) return;
            try { layer.InputRestrictions.ResetInputRestrictions(); } catch { }
            try { layer.IsFocusLayer = false; ScreenManager.TryLoseFocus(layer); } catch { }
            try { var rm = layer.GetType().GetMethod("ReleaseMovie"); if (rm != null && movie != null) rm.Invoke(layer, new[] { movie }); } catch { }
            try { AurLayers.Remove(this); } catch (Exception e) { Log.W("AdminMenu.Close layer: " + (e.InnerException ?? e).Message); }
            if (finalize) { try { vm.OnFinalize(); } catch { } }
            layer = null; movie = null; anim = null;
        }
    }

    // ---------------------------------------------------------------- Aurelion's own font (Cairo): atlases in GUI\SpriteSheets, metrics in GUI\AurelionFont
    // Registered the same way the Arabic mod registers its font (sprite named like the font + FontFactory.TryAddFontDefinition),
    // then every Aur.* brush is pointed at it. Runs before each time the menu opens (cheap when everything is already in place).
    public static class AurFont
    {
        static int tries;
        static readonly string[] Names = { "Aurelion-Regular", "Aurelion-SemiBold", "Aurelion-Bold" };
        static readonly string[] Cats = { "aur_font_regular", "aur_font_semibold", "aur_font_bold" };
        static readonly string[] SemiBrushes = { "Aur.Blue", "Aur.Accent", "Aur.Red", "Aur.BrandSmall", "Aur.BtnText", "Aur.TabText", "Aur.Chip", "Aur.PinError", "Aur.RowTitle" };
        static readonly string[] BoldBrushes = { "Aur.Gold", "Aur.Brand", "Aur.BrandC", "Aur.Caption", "Aur.PinTitle", "Aur.DialogTitle", "Aur.PinInput" };
        public static bool Ready;

        public static void Ensure()
        {
            Ready = false;
            if (tries >= 3) return;
            for (int i = 0; i < Cats.Length; i++)
                if (!AurelionSkin.EnsureSprite(Cats[i], Cats[i] + "_1.png")) { tries++; Log.W("Font: atlas not loaded: " + Cats[i]); return; }
            var ff = TaleWorlds.Engine.GauntletUI.UIResourceManager.FontFactory; var sd = TaleWorlds.Engine.GauntletUI.UIResourceManager.SpriteData;
            var bf = TaleWorlds.Engine.GauntletUI.UIResourceManager.BrushFactory;
            if (ff == null || sd == null || bf == null) { tries++; Log.W("Font: factory missing"); return; }
            var module = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(AurFont).Assembly.Location), "..", ".."));
            var dir = Path.Combine(module, "GUI", "AurelionFont");
            var fonts = new TaleWorlds.TwoDimension.Font[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                fonts[i] = Add(ff, sd, dir, Names[i]);
                if (fonts[i] == null) { tries++; Log.W("Font: could not register " + Names[i]); return; }
            }
            int n = 0;
            foreach (var br in bf.Brushes)
            {
                if (br == null || br.Name == null || !br.Name.StartsWith("Aur.", StringComparison.Ordinal)) continue;
                // v14 brushes say their weight in the name: ".B" = Bold, ".S" = SemiBold
                var f = fonts[2];   // every Aurelion line in the bold cut: the thinner cuts looked faint in the game (sizes and colours keep the hierarchy)
                if (br.Font == f) { n++; continue; }
                br.Font = f;
                foreach (var st in br.Styles) st.Font = f;
                n++;
            }
            Ready = true;
            if (!logged) { logged = true; Log.W("Font: Aurelion fonts ready (" + n + " brushes, sprite=" + (fonts[0].FontSprite != null) + ", chars=" + fonts[0].CharacterCount + ")"); }
        }
        static bool logged;

        static TaleWorlds.TwoDimension.Font Find(TaleWorlds.GauntletUI.FontFactory ff, string name)
        {
            foreach (var f in ff.GetFonts()) if (f != null && f.Name == name) return f;
            return null;
        }

        static TaleWorlds.TwoDimension.Font Add(TaleWorlds.GauntletUI.FontFactory ff, TaleWorlds.TwoDimension.SpriteData sd, string dir, string name)
        {
            var have = Find(ff, name);
            if (have != null) return have;
            if (!File.Exists(Path.Combine(dir, name + ".fnt"))) { Log.W("Font: file missing " + name + ".fnt"); return null; }
            foreach (var p in new[] { dir.Replace('\\', '/') + "/", dir + Path.DirectorySeparatorChar })
            {
                try { var ok = ff.TryAddFontDefinition(p, name, sd); Log.W("Font: TryAddFontDefinition(" + name + ") = " + ok); } catch (Exception e) { Log.W("Font: add failed: " + (e.InnerException ?? e).Message); }
                have = Find(ff, name);
                if (have != null) return have;
            }
            return null;
        }
    }

    // ---------------------------------------------------------------- motion (same numbers as the launcher): fade + slide in, slow zoom on the picture, breathing glows
    public class AurAnim
    {
        class Tw { public TaleWorlds.GauntletUI.BaseTypes.Widget W; public double Start, Dur; public float Dy; public bool Fade; public List<TaleWorlds.GauntletUI.BaseTypes.Widget> All; }
        const float BgW = 1422f, BgH = 800f;
        readonly TaleWorlds.GauntletUI.BaseTypes.Widget root; readonly AdminMenuVM vm;
        readonly TaleWorlds.GauntletUI.BaseTypes.Widget bg;
        readonly List<TaleWorlds.GauntletUI.BaseTypes.Widget> halos = new List<TaleWorlds.GauntletUI.BaseTypes.Widget>();
        readonly List<TaleWorlds.GauntletUI.BaseTypes.Widget> pulses = new List<TaleWorlds.GauntletUI.BaseTypes.Widget>();
        readonly List<TaleWorlds.GauntletUI.BaseTypes.Widget> dots = new List<TaleWorlds.GauntletUI.BaseTypes.Widget>();
        readonly List<Tw> tweens = new List<Tw>();
        DateTime last = DateTime.UtcNow; double t;
        string lastTab = null; bool lastConfirm, lastPin; int lastSerial; bool fadeOk = true; int lastCat; bool lastPalette, lastToast;

        static bool Live(string id) { return id == "AurGlow" || id == "AurLogoGlow" || id == "AurDotGlow"; }

        public AurAnim(GauntletLayer layer, object movie, AdminMenuVM vm)
        {
            this.vm = vm;
            TaleWorlds.GauntletUI.BaseTypes.Widget r = null;
            try
            {
                var mp = movie.GetType().GetProperty("Movie"); var mv = mp == null ? movie : mp.GetValue(movie, null);
                var rp = mv == null ? null : mv.GetType().GetProperty("RootWidget");
                if (rp != null) r = rp.GetValue(mv, null) as TaleWorlds.GauntletUI.BaseTypes.Widget;
            }
            catch { }
            if (r == null) r = layer.UIContext.Root;
            root = r;
            bg = Find("AurHero");
            foreach (var w in root.GetAllChildrenAndThisRecursive())
            {
                if (w.Id == "AurGlow") pulses.Add(w);
                else if (w.Id == "AurLogoGlow") halos.Add(w);
                else if (w.Id == "AurDotGlow") dots.Add(w);
            }
            lastTab = vm.CurTab; lastConfirm = vm.HasConfirm; lastPin = vm.IsPinScreen; lastSerial = vm.ResultSerial;
            Enter(Find("AurWin"), 0, 12f, true, 0.30);
            Log.W("Anim: ready (bg=" + (bg != null) + " halos=" + halos.Count + " pulses=" + pulses.Count + ")");
        }

        TaleWorlds.GauntletUI.BaseTypes.Widget Find(string id) { return root.FindChild(id, true); }

        void Enter(TaleWorlds.GauntletUI.BaseTypes.Widget w, double delay, float dy, bool fade, double dur)
        {
            if (w == null) return;
            tweens.RemoveAll(x => x.W == w);
            var tw = new Tw { W = w, Start = t + delay, Dur = dur, Dy = dy, Fade = fade && fadeOk };
            if (tw.Fade) tw.All = w.GetAllChildrenAndThisRecursive();
            tweens.Add(tw);
            Apply(tw, 0f);
        }

        void Apply(Tw tw, float e)
        {
            tw.W.PositionYOffset = tw.Dy * (1f - e);
            if (!tw.Fade || tw.All == null) return;
            try
            {
                for (int i = 0; i < tw.All.Count; i++)
                {
                    var w = tw.All[i];
                    if (Live(w.Id)) continue;
                    w.AlphaFactor = e;
                    var bw = w as TaleWorlds.GauntletUI.BaseTypes.BrushWidget;
                    if (bw != null) bw.Brush.GlobalAlphaFactor = e;
                }
            }
            catch (Exception ex) { fadeOk = false; tw.Fade = false; Log.W("Anim: fade off: " + ex.Message); }
        }

        static float Wave(double t, double period, double lo, double hi) { return (float)(lo + (hi - lo) * (0.5 - 0.5 * Math.Cos(2 * Math.PI * t / period))); }

        public void Tick()
        {
            var now = DateTime.UtcNow; var dt = (now - last).TotalSeconds; last = now;
            if (dt < 0) dt = 0; if (dt > 0.1) dt = 0.1;
            t += dt;

            // what changed since the last frame
            if (vm.CurTab != lastTab)
            {
                lastTab = vm.CurTab; Enter(Find("AurPage_" + lastTab), 0, 14f, false, 0.40);
                for (int i = 1; i <= 6; i++) Enter(Find("AurPage_" + lastTab + "_" + i), 0.05 * (i - 1), 14f, true, 0.42);   // cards come in one after the other
            }
            if (vm.CatSerial != lastCat) { lastCat = vm.CatSerial; Enter(Find("AurActs"), 0, 10f, true, 0.30); }
            if (vm.HasPalette != lastPalette) { lastPalette = vm.HasPalette; if (lastPalette) Enter(Find("AurPaletteCard"), 0, 10f, true, 0.24); }
            if (vm.HasToast != lastToast) { lastToast = vm.HasToast; if (lastToast) Enter(Find("AurToast"), 0, 16f, true, 0.32); }
            if (vm.HasConfirm != lastConfirm) { lastConfirm = vm.HasConfirm; if (lastConfirm) Enter(Find("AurConfirmCard"), 0, 10f, true, 0.24); }
            if (vm.IsPinScreen != lastPin)
            {
                lastPin = vm.IsPinScreen;
                if (lastPin) Enter(Find("AurPin"), 0, 14f, true, 0.40);
                else { Enter(Find("AurPage"), 0, 14f, true, 0.40); Enter(Find("AurHeader"), 0.04, -8f, true, 0.36); }
            }
            if (vm.ResultSerial != lastSerial) { lastSerial = vm.ResultSerial; Enter(Find("AurToast"), 0, 16f, true, 0.32); Enter(Find("AurBar"), 0, 0f, true, 1.2); }

            for (int i = tweens.Count - 1; i >= 0; i--)
            {
                var tw = tweens[i];
                var p = (t - tw.Start) / tw.Dur;
                if (p < 0) continue;
                if (p >= 1) { Apply(tw, 1f); tweens.RemoveAt(i); continue; }
                var q = 1.0 - p; Apply(tw, (float)(1.0 - q * q * q));
            }

            if (bg != null)
            {   // slow zoom in and out: 1.0 -> 1.07 in 28 seconds, like the launcher's main picture
                var s = 1.0 + 0.07 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * t / 56.0));
                bg.SuggestedWidth = (float)(BgW * s); bg.SuggestedHeight = (float)(BgH * s);
            }
            var ha = Wave(t, 5.2, 0.15, 0.60); for (int i = 0; i < halos.Count; i++) halos[i].AlphaFactor = ha;      // logo glow: 2.6 s each way
            var pa = Wave(t, 3.2, 0.35, 0.95); for (int i = 0; i < pulses.Count; i++) pulses[i].AlphaFactor = pa;   // primary button glow: 1.6 s each way
            var da = Wave(t, 2.2, 0.25, 0.90); for (int i = 0; i < dots.Count; i++) dots[i].AlphaFactor = da;       // online dot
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
    public partial class AdminMenuVM : ViewModel
    {
        static readonly string[][] Skills = {
            new[]{"OneHanded","سلاح بإيد واحدة"}, new[]{"TwoHanded","سلاح بإيدين"}, new[]{"Polearm","الرماح"}, new[]{"Bow","القوس"}, new[]{"Crossbow","القوس المستعرض"},
            new[]{"Throwing","الرمي"}, new[]{"Riding","الفروسية"}, new[]{"Athletics","اللياقة"}, new[]{"Crafting","الحدادة"}, new[]{"Scouting","الاستطلاع"},
            new[]{"Tactics","التكتيك"}, new[]{"Roguery","اللصوصية"}, new[]{"Charm","الجاذبية"}, new[]{"Leadership","القيادة"}, new[]{"Trade","التجارة"},
            new[]{"Steward","الإدارة"}, new[]{"Medicine","الطب"}, new[]{"Engineering","الهندسة"} };
        const int PageSize = 14;

        HashSet<string> perms = new HashSet<string>();
        List<Dictionary<string, object>> allPlayers = new List<Dictionary<string, object>>();
        List<Dictionary<string, object>> settlements = new List<Dictionary<string, object>>();
        List<Dictionary<string, object>> kingdoms = new List<Dictionary<string, object>>();
        string selCid; int page, skillIdx, kingdomIdx; string selSettlement = "", selSettlementName = "";
        Action confirmAction;
        // world page (every settlement and kingdom)
        const int WPage = 500, KPage = 100;
        List<WSet> wsets = new List<WSet>(); List<WKing> wkings = new List<WKing>();
        List<WSet> serverSets = new List<WSet>(); bool worldAsked;
        string wType = "all", selSet = "", selKing = ""; int wPage, kPage;

        public AdminMenuVM()
        {
            Players = new MBBindingList<AdminRowVM>(); SettlementMatches = new MBBindingList<AdminRowVM>();
            WorldSettlements = new MBBindingList<AdminRowVM>(); WorldKingdoms = new MBBindingList<AdminRowVM>();
            TroopMatches = new MBBindingList<AdminRowVM>(); ItemMatches = new MBBindingList<AdminRowVM>();
            Owned = new MBBindingList<AdminRowVM>(); Bans = new MBBindingList<AdminRowVM>(); LogLines = new MBBindingList<AdminRowVM>();
            Init14(); tab = "players"; RefreshTabs();
        }

        // ------------------------------------------------ data from the server
        public void ShowPin(string name, string error, string locked)
        {
            IsPinScreen = true; IsMainScreen = false; PinText = "";
            MeText = name;
            PinError = locked.Length > 0 && error.Length == 0 ? "مقفول لحد " + locked : error;
        }
        public void ExecutePinSubmit()
        {
            var c = (PinText ?? "").Trim();
            if (c.Length == 0) { PinError = "اكتب الكود"; return; }
            PinError = "بتأكد…"; AdminClient.Send("!ui pin " + c); PinText = "";
        }

        public void LoadHello(Dictionary<string, object> d)
        {
            IsPinScreen = false; IsMainScreen = true;
            var me = Mj.D(d, "me");
            perms = new HashSet<string>(L(me, "perms").Select(x => Convert.ToString(x)));
            myCid = Mj.S(me, "cid", "");
            var lv = Mj.S(me, "level", "");
            MeText = Mj.S(me, "name", "") + "  •  " + (lv == "admin" ? "أدمن كامل" : lv == "moderator" ? "مشرف" : lv == "observer" ? "مراقب" : "صلاحيات خاصة");
            settlements = L(d, "settlements").OfType<Dictionary<string, object>>().OrderBy(x => Mj.S(x, "name", "")).ToList();
            kingdoms = L(d, "kingdoms").OfType<Dictionary<string, object>>().OrderBy(x => Mj.S(x, "name", "")).ToList();
            RefreshPerms(); RefreshKingdom(); RefreshSkill(); FilterSettlements();
            LoadWorld(); LoadTroops(); LoadItems();
            AfterHello14(d);
        }

        public void LoadPlayers(Dictionary<string, object> d)
        {
            allPlayers = L(d, "players").OfType<Dictionary<string, object>>().ToList();
            if (selCid != null && !allPlayers.Any(p => Mj.S(p, "controllerId", "") == selCid)) selCid = null;
            if (selCid == null && allPlayers.Count > 0) selCid = Mj.S(allPlayers[0], "controllerId", "");
            OnlineText = allPlayers.Count + " أونلاين";
            RefreshList(); RefreshSelected(); RefreshWorldTarget();
            RefreshP14(); RefreshW14(); RefreshAlerts();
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
            RefreshBans14(d);
        }

        public void LoadLog(Dictionary<string, object> d)
        {
            LogLines.Clear();
            LoadLog14(d);
            foreach (var h in L(d, "lines").OfType<Dictionary<string, object>>().Take(14))
            {
                var t = Mj.S(h, "time", ""); if (t.Length > 16) t = t.Substring(5, 11);
                var tn = Mj.S(h, "targetName", "");
                if (LogLines.Count >= 14) continue;
                LogLines.Add(new AdminRowVM("", Mj.S(h, "byName", "") + "  ←  " + ActionAr(Mj.S(h, "action", "")) + (tn.Length > 0 ? "  —  " + tn : ""), t + "  •  " + Cut(Mj.S(h, "output", ""), 90), null, null, null));
            }
        }

        public int ResultSerial;
        public string CurTab { get { return tab; } }
        public void ShowResult(bool ok, string text)
        {
            ResultSerial++;
            ResultText = Cut(text.Replace("\n", "  "), 160); ResultOk = ok; HasResult = true; HasError = !ok;
            Toast14(ok, text);
        }

        // ------------------------------------------------ tabs
        string tab;
        void SetTab(string t) { tab = t; RefreshTabs(); if (t == "world") AdminClient.Send("!ui players"); if (t == "bans") AdminClient.Send("!ui bans"); if (t == "log") AdminClient.Send("!ui log"); if (t == "players") AdminClient.Send("!ui players"); }
        void RefreshTabs()
        {
            IsPlayersTab = tab == "players"; IsAnnounceTab = tab == "announce"; IsBansTab = tab == "bans"; IsLogTab = tab == "log"; IsServerTab = tab == "server"; IsWorldTab = tab == "world";
            Tab14();
        }
        public void ExecuteTabPlayers() { SetTab("players"); }
        public void ExecuteTabAnnounce() { SetTab("announce"); }
        public void ExecuteTabBans() { SetTab("bans"); }
        public void ExecuteTabLog() { SetTab("log"); }
        public void ExecuteTabServer() { SetTab("server"); }
        public void ExecuteTabWorld() { SetTab("world"); LoadWorld(); }
        public void ExecuteClose() { AdminClient.Close(); }

        // sub-tabs of the player page
        string sub = "manage";
        public void ExecuteSub(string which) { sub = which; RefreshSub(); }
        void RefreshSub()
        {
            if (sub == "manage" && !CanManage) sub = CanEconomy ? "economy" : CanSkills ? "char" : CanTroops ? "army" : CanWorld ? "world" : "manage";
            IsSubManage = sub == "manage"; IsSubEconomy = sub == "economy"; IsSubChar = sub == "char"; IsSubArmy = sub == "army"; IsSubBag = sub == "bag"; IsSubWorld = sub == "world";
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
            if (p == null) { SelName = ""; RefreshSel14(); return; }
            SelName = PName(p);
            SelLine1 = "العشيرة: " + Mj.S(p, "clan", "—") + "   •   المملكة: " + (Mj.S(p, "kingdom", "").Length > 0 ? Mj.S(p, "kingdom", "") : "مفيش") + "   •   مستوى العشيرة " + N(p, "tier");
            SelLine2 = "الفلوس " + N(p, "gold") + "   •   الشهرة " + N(p, "renown") + "   •   النفوذ " + N(p, "influence") + "   •   الجنود " + N(p, "troops") + "   •   الأسرى " + N(p, "prisoners");
            var muted = Mj.S(p, "muted", "");
            SelLine3 = "Steam: " + Mj.S(p, "platformName", "") + (Mj.S(p, "ip", "").Length > 0 ? "   •   IP " + Mj.S(p, "ip", "") : "") + "   •   بنج " + Mj.S(p, "ping", "") + "   •   تحذيرات " + Mj.S(p, "warnings", "0") + (muted.Length > 0 ? "   •   مكتوم (" + muted + ")" : "");
            Owned.Clear();
            var names = L(p, "settlements").Select(x => Convert.ToString(x)).ToList(); var ids = L(p, "settlementIds").Select(x => Convert.ToString(x)).ToList();
            for (int i = 0; i < names.Count && i < ids.Count; i++)
            {
                var ws = wsets.FirstOrDefault(x => x.Id == ids[i]);
                Owned.Add(new AdminRowVM(ids[i], names[i], ws == null ? "" : TypeAr(ws.Type), null, "اسحبها", r => TakeSettlement(r.Key, r.Title)));
                if (ws != null)
                    foreach (var v in wsets.Where(x => x.Type == "village" && x.Bound == ws.Name))
                        Owned.Add(new AdminRowVM(v.Id, "   ↳ " + v.Name, "قرية تابعة لـ " + ws.Name, null, null, null));
            }
            HasOwned = Owned.Count > 0; HasNoOwned = !HasOwned;
            RefreshSkill(); RefreshSel14();
        }

        string Target { get { return selCid ?? ""; } }
        void Run(string label, string command, bool confirm)
        {
            if (Sel == null) return;
            if (confirm) { Danger(label, "", false, (r, h) => AdminClient.Do(command)); HasModalReason = false; }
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
            var src = wsets.Count > 0 ? wsets : settlements.Select(x => new WSet { Id = Mj.S(x, "id", ""), Name = Mj.S(x, "name", ""), Type = Mj.S(x, "type", "town"), Owner = Mj.S(x, "owner", ""), Kingdom = "", KingdomId = "", Bound = "" }).ToList();
            foreach (var s in src.Where(x => q.Length == 0 || x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || (x.Owner ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).Take(150))
            {
                var row = new AdminRowVM(s.Id, s.Name, TypeAr(s.Type) + "  •  " + ((s.Owner ?? "").Length > 0 ? s.Owner : "—") + ((s.Kingdom ?? "").Length > 0 ? "  •  " + s.Kingdom : ""),
                    r => { selSettlement = r.Key; selSettlementName = r.Title; SelectedSettlementText = r.Title; FilterSettlements(); }, null, null);
                row.IsSelected = row.Key == selSettlement;
                SettlementMatches.Add(row);
            }
        }
        public void ExecuteGiveSettlement() { if (selSettlement.Length == 0) { ShowResult(false, "اختار مدينة الأول"); return; } Run("ادّيله " + selSettlementName, "give " + Target + " " + selSettlement, true); }
        public void ExecuteMoveToSettlement() { if (selSettlement.Length == 0) { ShowResult(false, "اختار مدينة الأول"); return; } Run("انقل جيشه لـ " + selSettlementName, "tp " + Target + " " + selSettlement, false); }
        void TakeSettlement(string id, string name)
        {
            var k = SelKing;
            if (k == null) { ShowResult(false, "اختار المملكة الأول من صفحة \"الممالك والمدن\""); SetTab("world"); return; }
            Run("اسحب " + name + " وادّيها لحاكم " + k.Name, "take " + Target + " " + id + " " + k.Id, true);
        }
        void RefreshKingdom()
        {
            if (kingdoms.Count == 0) { KingdomName = "—"; return; }
            if (kingdomIdx < 0) kingdomIdx = kingdoms.Count - 1; if (kingdomIdx >= kingdoms.Count) kingdomIdx = 0;
            KingdomName = Mj.S(kingdoms[kingdomIdx], "name", "");
        }
        public void ExecuteKingdomPrev() { kingdomIdx--; RefreshKingdom(); }
        public void ExecuteKingdomNext() { kingdomIdx++; RefreshKingdom(); }
        public void ExecuteOpenWorld() { SetTab("world"); LoadWorld(); }
        string KingdomId { get { return kingdoms.Count == 0 ? "" : Mj.S(kingdoms[kingdomIdx], "id", ""); } }
        public void ExecuteJoinKingdom() { Run("دخّله " + KingdomName, "kingdom " + Target + " " + KingdomId, true); }
        public void ExecuteVassal() { Run("خلّيه تابع لـ " + KingdomName, "vassal " + Target + " " + KingdomId, true); }
        public void ExecuteLeaveKingdom() { ExecuteKLeave(); }

        // ------------------------------------------------ world page: every settlement and kingdom
        public class WSet { public string Id, Type, Name, Owner, Kingdom, KingdomId, Bound; }
        public class WKing { public string Id, Name, Leader, LeaderId; public int Towns, Castles, Villages, Clans; }

        static object Pv(object o, string n)
        {
            if (o == null) return null;
            var t = o as Type ?? o.GetType(); var fl = BindingFlags.Public | BindingFlags.NonPublic | (o is Type ? BindingFlags.Static : BindingFlags.Instance);
            for (var c = t; c != null; c = c.BaseType)
            {
                var p = c.GetProperty(n, fl | BindingFlags.DeclaredOnly); if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o is Type ? null : o, null);
                var f = c.GetField(n, fl | BindingFlags.DeclaredOnly); if (f != null) return f.GetValue(o is Type ? null : o);
            }
            return null;
        }
        static string Sv(object o) { return o == null ? "" : o.ToString(); }
        static bool Bv(object o, string n) { var v = Pv(o, n); return v is bool && (bool)v; }

        // reads the world from the admin's own copy of the campaign: names come out in the game's language and nothing big goes over the chat
        void LoadWorld()
        {
            var sets = new List<WSet>(); var kings = new List<WKing>();
            try
            {
                var st = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Settlements.Settlement");
                var all = Pv(st, "All") as IEnumerable;
                if (all != null)
                    foreach (var s in all)
                    {
                        bool town = Bv(s, "IsTown"), castle = Bv(s, "IsCastle"), village = Bv(s, "IsVillage");
                        if (!town && !castle && !village) continue;
                        var oc = Pv(s, "OwnerClan"); var k = oc == null ? null : Pv(oc, "Kingdom");
                        var w = new WSet { Id = Sv(Pv(s, "StringId")), Name = Sv(Pv(s, "Name")), Type = town ? "town" : castle ? "castle" : "village",
                                           Owner = oc == null ? "" : Sv(Pv(oc, "Name")), Kingdom = k == null ? "" : Sv(Pv(k, "Name")), KingdomId = k == null ? "" : Sv(Pv(k, "StringId")) };
                        if (village) { var vc = Pv(s, "Village"); var b = vc == null ? null : Pv(vc, "Bound"); w.Bound = b == null ? "" : Sv(Pv(b, "Name")); }
                        if (w.Id.Length > 0) sets.Add(w);
                    }
                var kt = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Kingdom");
                var ka = Pv(kt, "All") as IEnumerable;
                if (ka != null)
                    foreach (var k in ka)
                    {
                        if (Bv(k, "IsEliminated")) continue;
                        var ld = Pv(k, "Leader"); var cl = Pv(k, "Clans") as IEnumerable;
                        kings.Add(new WKing { Id = Sv(Pv(k, "StringId")), Name = Sv(Pv(k, "Name")), Leader = ld == null ? "" : Sv(Pv(ld, "Name")), LeaderId = ld == null ? "" : Sv(Pv(ld, "StringId")),
                                              Clans = cl == null ? 0 : cl.Cast<object>().Count() });
                    }
            }
            catch (Exception e) { Log.W("AdminMenu.LoadWorld: " + (e.InnerException ?? e).Message); }

            if (kings.Count == 0)   // fall back to the server's list
                kings = kingdoms.Select(x => new WKing { Id = Mj.S(x, "id", ""), Name = Mj.S(x, "name", ""), Leader = Mj.S(x, "leader", ""), LeaderId = Mj.S(x, "leaderId", ""), Clans = (int)Mj.N(x, "clans", 0) }).ToList();
            if (sets.Count == 0)
            {
                sets = serverSets.ToList();
                if (sets.Count == 0 && !worldAsked) { worldAsked = true; AdminClient.Send("!ui world"); }
            }
            foreach (var k in kings)
            {
                k.Towns = sets.Count(x => x.KingdomId == k.Id && x.Type == "town");
                k.Castles = sets.Count(x => x.KingdomId == k.Id && x.Type == "castle");
                k.Villages = sets.Count(x => x.KingdomId == k.Id && x.Type == "village");
            }
            wsets = sets.OrderBy(x => x.Type == "town" ? 0 : x.Type == "castle" ? 1 : 2).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            wkings = kings.OrderByDescending(x => x.Towns + x.Castles).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            RefreshWorld(); RefreshKings(); RefreshWorldTarget(); FilterSettlements();
        }

        public void LoadWorldPart(Dictionary<string, object> d)
        {
            if ((int)Mj.N(d, "part", 0) == 0) serverSets.Clear();
            foreach (var it in L(d, "items").Select(x => Convert.ToString(x)))
            {
                var f = it.Split('\t'); if (f.Length < 6) continue;
                serverSets.Add(new WSet { Id = f[0], Type = f[1], Name = f[2], Owner = f[3], Kingdom = f[4], KingdomId = f[5], Bound = "" });
            }
            if ((int)Mj.N(d, "part", 0) + 1 >= (int)Mj.N(d, "parts", 1)) LoadWorld();
        }

        static string TypeAr(string t) { return t == "town" ? "مدينة" : t == "castle" ? "قلعة" : "قرية"; }
        WSet SelSet { get { return wsets.FirstOrDefault(x => x.Id == selSet); } }
        WKing SelKing { get { return wkings.FirstOrDefault(x => x.Id == selKing); } }

        void RefreshWorld()
        {
            var q = (WorldSearch ?? "").Trim();
            var list = wsets.Where(x => (wType == "all" || x.Type == wType) && (q.Length == 0 || x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                                        || x.Owner.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || x.Kingdom.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            var pages = Math.Max(1, (list.Count + WPage - 1) / WPage);
            if (wPage >= pages) wPage = pages - 1; if (wPage < 0) wPage = 0;
            WorldSettlements.Clear();
            foreach (var x in list.Skip(wPage * WPage).Take(WPage))
            {
                var sub = TypeAr(x.Type) + "  •  " + (x.Owner.Length > 0 ? x.Owner : "من غير صاحب") + (x.Kingdom.Length > 0 ? "  •  " + x.Kingdom : "");
                var row = new AdminRowVM(x.Id, x.Name, sub, r => { selSet = r.Key; RefreshWorld(); }, null, null);
                row.IsSelected = x.Id == selSet; WorldSettlements.Add(row);
            }
            WorldPageText = (wPage + 1) + " / " + pages;
            WorldHeader = "المدن والقلاع والقرى  (" + list.Count + (list.Count != wsets.Count ? " من " + wsets.Count : "") + ")";
            HasNoWorld = list.Count == 0;
            WAll = wType == "all"; WTown = wType == "town"; WCastle = wType == "castle"; WVillage = wType == "village";
            var s = SelSet;
            SelSetText = s == null ? "اختار مستوطنة من القايمة" : TypeAr(s.Type) + " " + s.Name + "  —  صاحبها: " + (s.Owner.Length > 0 ? s.Owner : "مفيش") + (s.Kingdom.Length > 0 ? "  •  " + s.Kingdom : "") + (s.Type == "village" && (s.Bound ?? "").Length > 0 ? "  •  تبع " + s.Bound : "");
            IsSelVillage = s != null && s.Type == "village";
            RefreshW14();
        }
        public void ExecuteWType(string t) { wType = t; wPage = 0; RefreshWorld(); }
        public void ExecuteWPrev() { wPage--; RefreshWorld(); }
        public void ExecuteWNext() { wPage++; RefreshWorld(); }

        void RefreshKings()
        {
            var pages = Math.Max(1, (wkings.Count + KPage - 1) / KPage);
            if (kPage >= pages) kPage = pages - 1; if (kPage < 0) kPage = 0;
            WorldKingdoms.Clear();
            foreach (var k in wkings.Skip(kPage * KPage).Take(KPage))
            {
                var row = new AdminRowVM(k.Id, k.Name, "الحاكم: " + (k.Leader.Length > 0 ? k.Leader : "—") + "  •  " + k.Towns + " مدينة  •  " + k.Castles + " قلعة  •  " + k.Clans + " عشيرة",
                    r => { selKing = r.Key; RefreshKings(); }, null, null);
                row.IsSelected = k.Id == selKing; WorldKingdoms.Add(row);
            }
            KingdomPageText = (kPage + 1) + " / " + pages;
            KingdomHeader = "الممالك  (" + wkings.Count + ")";
            var s = SelKing;
            SelKingText = s == null ? "اختار مملكة من القايمة" : s.Name + "  —  الحاكم: " + (s.Leader.Length > 0 ? s.Leader : "—");
            KingdomName = s == null ? "اختار من صفحة الممالك" : s.Name;
            RefreshK14();
        }
        public void ExecuteKPrev() { kPage--; RefreshKings(); }
        public void ExecuteKNext() { kPage++; RefreshKings(); }

        void RefreshWorldTarget()
        {
            var p = Sel;
            WorldTargetText = p == null ? "مفيش لاعيبة أونلاين" : PName(p) + "   •   " + (Mj.S(p, "kingdom", "").Length > 0 ? Mj.S(p, "kingdom", "") : "من غير مملكة");
        }
        void CyclePlayer(int d)
        {
            if (allPlayers.Count == 0) return;
            var i = allPlayers.FindIndex(p => Mj.S(p, "controllerId", "") == selCid);
            i = ((i < 0 ? 0 : i + d) % allPlayers.Count + allPlayers.Count) % allPlayers.Count;
            selCid = Mj.S(allPlayers[i], "controllerId", ""); RefreshList(); RefreshSelected(); RefreshWorldTarget();
        }
        public void ExecuteWTargetPrev() { CyclePlayer(-1); }
        public void ExecuteWTargetNext() { CyclePlayer(1); }

        bool NeedSet() { if (SelSet == null) { ShowResult(false, "اختار مستوطنة الأول"); return false; } return true; }
        bool NeedKing() { if (SelKing == null) { ShowResult(false, "اختار مملكة الأول"); return false; } return true; }
        public void ExecuteWGive()
        {
            if (!NeedSet()) return; var s = SelSet;
            if (s.Type == "village") { ShowResult(false, "القرية بتتبع " + (s.Bound ?? "المدينة بتاعتها") + ". ادّيه المدينة أو القلعة دي."); return; }
            Run("ادّيله " + s.Name, "give " + Target + " " + s.Id, true);
        }
        public void ExecuteWGoMe()
        {
            if (!NeedSet()) return;
            if (myCid.Length == 0) { ShowResult(false, "السيرفر مبعتش رقمك. اقفل اللوحة وافتحها تاني."); return; }
            AdminClient.Do("tp " + myCid + " " + SelSet.Id);
        }
        public void ExecuteWMove() { if (!NeedSet()) return; Run("انقل جيشه لـ " + SelSet.Name, "tp " + Target + " " + SelSet.Id, false); }
        public void ExecuteWToKingdom()
        {
            if (!NeedSet() || !NeedKing()) return; var s = SelSet; var k = SelKing;
            if (s.Type == "village") { ShowResult(false, "القرية بتتبع " + (s.Bound ?? "المدينة بتاعتها") + "."); return; }
            if (Sel == null) { ShowResult(false, "لازم يبقى فيه لاعب أونلاين"); return; }
            Ask("ادّي " + s.Name + " لحاكم " + k.Name + " (" + k.Leader + ")؟", () => AdminClient.Do("take " + Target + " " + s.Id + " " + k.Id));
        }
        public void ExecuteKJoin() { if (!NeedKing()) return; Run("دخّله مملكة " + SelKing.Name, "kingdom " + Target + " " + SelKing.Id, true); }
        public void ExecuteKVassal() { if (!NeedKing()) return; Run("خلّيه تابع لـ " + SelKing.Name, "vassal " + Target + " " + SelKing.Id, true); }
        public void ExecuteKLeave() { Leave("normal"); }
        public void ExecuteKLeaveWar() { Leave("war"); }
        public void ExecuteKLeaveAllWar() { Leave("allwar"); }
        public void ExecuteKLeaveBare() { Leave("bare"); }
        public void ExecuteKLeaveKeep() { Leave("keep"); }
        public void ExecuteWReload() { LoadWorld(); AdminClient.Send("!ui players"); ShowResult(true, "اتحدّثت القايمة: " + wsets.Count + " مستوطنة، " + wkings.Count + " مملكة"); }

        // ------------------------------------------------ troops of a chosen type (from the admin's own campaign)
        public class WTroop { public string Id, Name, Culture, CultureId, Kind; public int Tier; }
        List<WTroop> troops = new List<WTroop>(); List<string[]> cultures = new List<string[]>();
        int cultureIdx, tierSel, troopPage; string selTroop = "";
        const int TPage = 12, IPage = 12;
        static readonly HashSet<string> TroopOcc = new HashSet<string> { "Soldier", "Mercenary", "Bandit", "Gangster", "Guard", "CaravanGuard", "Outlaw", "Deserter" };

        void LoadTroops()
        {
            var list = new List<WTroop>();
            try
            {
                var ct = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CharacterObject");
                var all = Pv(ct, "All") as IEnumerable;
                if (all != null)
                    foreach (var c in all)
                    {
                        if (Bv(c, "IsHero")) continue;
                        var occ = Sv(Pv(c, "Occupation"));
                        if (occ.Length > 0 && !TroopOcc.Contains(occ)) continue;
                        var cul = Pv(c, "Culture");
                        int tier = 0; try { tier = Convert.ToInt32(Pv(c, "Tier")); } catch { }
                        if (tier < 1) continue;
                        var id = Sv(Pv(c, "StringId")); var name = Sv(Pv(c, "Name"));
                        if (id.Length == 0 || name.Length == 0 || id.StartsWith("_") || id.Contains("template") || id.Contains("tutorial")) continue;
                        var kind = Bv(c, "IsMounted") ? (Bv(c, "IsRanged") ? "فارس رامي" : "فارس") : (Bv(c, "IsRanged") ? "رامي" : "مشاة");
                        list.Add(new WTroop { Id = id, Name = name, Tier = tier, Culture = cul == null ? "من غير ثقافة" : Sv(Pv(cul, "Name")), CultureId = cul == null ? "none" : Sv(Pv(cul, "StringId")), Kind = kind });
                    }
            }
            catch (Exception e) { Log.W("AdminMenu.LoadTroops: " + (e.InnerException ?? e).Message); }
            troops = list.OrderBy(x => x.Culture).ThenBy(x => x.Tier).ThenBy(x => x.Name).ToList();
            cultures = new List<string[]> { new[] { "", "كل الثقافات" } };
            cultures.AddRange(troops.GroupBy(x => x.CultureId).Select(g => new[] { g.Key, g.First().Culture }).OrderBy(x => x[1]));
            RefreshTroops();
        }
        void RefreshTroops()
        {
            if (cultures.Count == 0) cultures.Add(new[] { "", "كل الثقافات" });
            cultureIdx = (cultureIdx % cultures.Count + cultures.Count) % cultures.Count;
            tierSel = (tierSel % 7 + 7) % 7;
            CultureName = cultures[cultureIdx][1]; TierText = tierSel == 0 ? "الكل" : "مستوى " + tierSel;
            var q = (TroopSearch ?? "").Trim(); var cid = cultures[cultureIdx][0];
            var list = troops.Where(x => (cid.Length == 0 || x.CultureId == cid) && (tierSel == 0 || x.Tier == tierSel) && (q.Length == 0 || x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            var pages = Math.Max(1, (list.Count + TPage - 1) / TPage);
            if (troopPage >= pages) troopPage = pages - 1; if (troopPage < 0) troopPage = 0;
            TroopMatches.Clear();
            foreach (var t in list.Skip(troopPage * TPage).Take(TPage))
            {
                var row = new AdminRowVM(t.Id, t.Name, "مستوى " + t.Tier + "  •  " + t.Kind + "  •  " + t.Culture, r => { selTroop = r.Key; RefreshTroops(); }, null, null);
                row.IsSelected = t.Id == selTroop; TroopMatches.Add(row);
            }
            TroopPageText = (troopPage + 1) + " / " + pages + (list.Count > 0 ? "  (" + list.Count + ")" : "");
            var s = troops.FirstOrDefault(x => x.Id == selTroop);
            SelTroopText = s == null ? (troops.Count == 0 ? "مش قادر أقرا أنواع الجنود من الحملة" : "اختار نوع جندي من القايمة") : s.Name + "  —  مستوى " + s.Tier + "  •  " + s.Kind + "  •  " + s.Culture;
        }
        public void ExecuteCulturePrev() { cultureIdx--; troopPage = 0; RefreshTroops(); }
        public void ExecuteCultureNext() { cultureIdx++; troopPage = 0; RefreshTroops(); }
        public void ExecuteTierPrev() { tierSel--; troopPage = 0; RefreshTroops(); }
        public void ExecuteTierNext() { tierSel++; troopPage = 0; RefreshTroops(); }
        public void ExecuteTroopPrev() { troopPage--; RefreshTroops(); }
        public void ExecuteTroopNext() { troopPage++; RefreshTroops(); }
        int CountFrom(string text, int max)
        {
            int n; if (!int.TryParse((text ?? "").Trim().Replace(",", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 1) { ShowResult(false, "اكتب العدد (رقم من 1 لـ " + max + ")"); return 0; }
            if (n > max) { ShowResult(false, "أقصى عدد في المرة " + max); return 0; }
            return n;
        }
        void TroopChange(int sign)
        {
            var t = troops.FirstOrDefault(x => x.Id == selTroop);
            if (t == null) { ShowResult(false, "اختار نوع الجندي الأول"); return; }
            var n = CountFrom(TroopCountText, 1000); if (n == 0) return;
            Run((sign > 0 ? "ضيف " : "شيل ") + n + " " + t.Name, "troopset " + Target + " " + t.Id + " " + (sign > 0 ? "+" : "-") + n, sign < 0);
        }
        public void ExecuteTroopGive() { TroopChange(1); }
        public void ExecuteTroopTake() { TroopChange(-1); }

        // ------------------------------------------------ items in the bag (from the admin's own campaign)
        public class WItem { public string Id, Name, Group, TypeAr; public int Value; }
        List<WItem> items = new List<WItem>(); string itemType = "all", selItem = ""; int itemPage;

        static string ItemGroup(string type, bool food, out string ar)
        {
            switch (type)
            {
                case "Horse": ar = "خيل"; return "horse";
                case "HorseHarness": ar = "سرج"; return "horse";
                case "OneHandedWeapon": ar = "سلاح بإيد"; return "weapon";
                case "TwoHandedWeapon": ar = "سلاح بإيدين"; return "weapon";
                case "Polearm": ar = "رمح"; return "weapon";
                case "Arrows": ar = "سهام"; return "weapon";
                case "Bolts": ar = "سهام مستعرض"; return "weapon";
                case "Shield": ar = "درع إيد"; return "weapon";
                case "Bow": ar = "قوس"; return "weapon";
                case "Crossbow": ar = "قوس مستعرض"; return "weapon";
                case "Thrown": ar = "رمي"; return "weapon";
                case "Sling": case "SlingStones": ar = "مقلاع"; return "weapon";
                case "HeadArmor": ar = "خوذة"; return "armor";
                case "BodyArmor": ar = "درع صدر"; return "armor";
                case "LegArmor": ar = "جزمة"; return "armor";
                case "HandArmor": ar = "جوانتي"; return "armor";
                case "Cape": ar = "عباية"; return "armor";
                case "ChestArmor": ar = "درع"; return "armor";
                case "Animal": ar = "مواشي"; return "goods";
                case "Goods": ar = food ? "أكل" : "بضاعة"; return food ? "food" : "goods";
            }
            ar = type; return "other";
        }
        void LoadItems()
        {
            var list = new List<WItem>();
            try
            {
                var it = AccessTools.TypeByName("TaleWorlds.Core.ItemObject");
                var all = Pv(AccessTools.TypeByName("TaleWorlds.Core.Items"), "All") as IEnumerable;
                if (all == null && it != null)
                {
                    var mgrT = AccessTools.TypeByName("TaleWorlds.ObjectSystem.MBObjectManager"); var mgr = Pv(mgrT, "Instance");
                    var gl = mgrT == null ? null : mgrT.GetMethods().FirstOrDefault(m => m.Name == "GetObjectTypeList" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
                    if (gl != null && mgr != null) all = gl.MakeGenericMethod(it).Invoke(mgr, null) as IEnumerable;
                }
                if (all != null)
                    foreach (var o in all)
                    {
                        var id = Sv(Pv(o, "StringId")); var name = Sv(Pv(o, "Name"));
                        if (id.Length == 0 || name.Length == 0 || id.StartsWith("_") || Bv(o, "NotMerchandise") && !Bv(o, "IsFood")) continue;
                        string ar; var g = ItemGroup(Sv(Pv(o, "Type")), Bv(o, "IsFood"), out ar);
                        if (g == "other") continue;
                        int v = 0; try { v = Convert.ToInt32(Pv(o, "Value")); } catch { }
                        list.Add(new WItem { Id = id, Name = name, Group = g, TypeAr = ar, Value = v });
                    }
            }
            catch (Exception e) { Log.W("AdminMenu.LoadItems: " + (e.InnerException ?? e).Message); }
            items = list.OrderBy(x => x.Group).ThenBy(x => x.Name).ToList();
            RefreshItems();
        }
        void RefreshItems()
        {
            var q = (ItemSearch ?? "").Trim();
            var list = items.Where(x => (itemType == "all" || x.Group == itemType) && (q.Length == 0 || x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            var pages = Math.Max(1, (list.Count + IPage - 1) / IPage);
            if (itemPage >= pages) itemPage = pages - 1; if (itemPage < 0) itemPage = 0;
            ItemMatches.Clear();
            foreach (var x in list.Skip(itemPage * IPage).Take(IPage))
            {
                var row = new AdminRowVM(x.Id, x.Name, x.TypeAr + "  •  " + x.Value.ToString("N0", CultureInfo.InvariantCulture) + " دينار", r => { selItem = r.Key; RefreshItems(); }, null, null);
                row.IsSelected = x.Id == selItem; ItemMatches.Add(row);
            }
            ItemPageText = (itemPage + 1) + " / " + pages;
            ITAll = itemType == "all"; ITFood = itemType == "food"; ITGoods = itemType == "goods"; ITWeapon = itemType == "weapon"; ITArmor = itemType == "armor"; ITHorse = itemType == "horse";
            var s = items.FirstOrDefault(x => x.Id == selItem);
            SelItemText = s == null ? (items.Count == 0 ? "مش قادر أقرا الحاجات من الحملة" : "اختار حاجة من القايمة  (" + list.Count + " نتيجة)") : s.Name + "  —  " + s.TypeAr + "  •  " + s.Value.ToString("N0", CultureInfo.InvariantCulture) + " دينار";
        }
        public void ExecuteItemType(string t) { itemType = t; itemPage = 0; RefreshItems(); }
        public void ExecuteItemPrev() { itemPage--; RefreshItems(); }
        public void ExecuteItemNext() { itemPage++; RefreshItems(); }
        void ItemChange(int sign)
        {
            var x = items.FirstOrDefault(i => i.Id == selItem);
            if (x == null) { ShowResult(false, "اختار الحاجة الأول"); return; }
            var n = CountFrom(ItemCountText, 10000); if (n == 0) return;
            Run((sign > 0 ? "حط " : "شيل ") + n + " " + x.Name, "itemset " + Target + " " + x.Id + " " + (sign > 0 ? "+" : "-") + n, sign < 0);
        }
        public void ExecuteItemGive() { ItemChange(1); }
        public void ExecuteItemTake() { ItemChange(-1); }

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
        void Ask(string text, Action yes) { ConfirmText = text; confirmAction = yes; HasConfirm = true; ConfirmTitle = "تأكيد"; HasDur = false; HasModalReason = false; }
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
            CanNotKingdom = !CanKingdom;
            CanManage = CanKick || CanBan || CanChat || CanRescue || CanMove;
            CanEconomy = CanGold || CanRenown; CanWorld = CanSettlements || CanKingdom || CanMove;
            RefreshSub(); RefreshCats();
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
        bool isPinScreen, isMainScreen = true; string pinText = "", pinError = "";
        [DataSourceProperty] public bool IsPinScreen { get { return isPinScreen; } set { B(ref isPinScreen, value, "IsPinScreen"); } }
        [DataSourceProperty] public bool IsMainScreen { get { return isMainScreen; } set { B(ref isMainScreen, value, "IsMainScreen"); } }
        [DataSourceProperty] public string PinText { get { return pinText; } set { S(ref pinText, value, "PinText"); } }
        [DataSourceProperty] public string PinError { get { return pinError; } set { S(ref pinError, value, "PinError"); } }
        string myCid = "";
        string cultureName = "", tierText = "", troopSearch = "", troopCountText = "10", troopPageText = "", selTroopText = "",
               itemSearch = "", itemCountText = "10", itemPageText = "", selItemText = "";
        bool isSubBag, hasError, itAll = true, itFood, itGoods, itWeapon, itArmor, itHorse;
        [DataSourceProperty] public string CultureName { get { return cultureName; } set { S(ref cultureName, value, "CultureName"); } }
        [DataSourceProperty] public string TierText { get { return tierText; } set { S(ref tierText, value, "TierText"); } }
        [DataSourceProperty] public string TroopSearch { get { return troopSearch; } set { var o = troopSearch; S(ref troopSearch, value, "TroopSearch"); if (o != troopSearch) { troopPage = 0; RefreshTroops(); } } }
        [DataSourceProperty] public string TroopCountText { get { return troopCountText; } set { S(ref troopCountText, value, "TroopCountText"); } }
        [DataSourceProperty] public string TroopPageText { get { return troopPageText; } set { S(ref troopPageText, value, "TroopPageText"); } }
        [DataSourceProperty] public string SelTroopText { get { return selTroopText; } set { S(ref selTroopText, value, "SelTroopText"); } }
        [DataSourceProperty] public string ItemSearch { get { return itemSearch; } set { var o = itemSearch; S(ref itemSearch, value, "ItemSearch"); if (o != itemSearch) { itemPage = 0; RefreshItems(); } } }
        [DataSourceProperty] public string ItemCountText { get { return itemCountText; } set { S(ref itemCountText, value, "ItemCountText"); } }
        [DataSourceProperty] public string ItemPageText { get { return itemPageText; } set { S(ref itemPageText, value, "ItemPageText"); } }
        [DataSourceProperty] public string SelItemText { get { return selItemText; } set { S(ref selItemText, value, "SelItemText"); } }
        [DataSourceProperty] public bool IsSubBag { get { return isSubBag; } set { B(ref isSubBag, value, "IsSubBag"); } }
        [DataSourceProperty] public bool HasError { get { return hasError; } set { B(ref hasError, value, "HasError"); } }
        [DataSourceProperty] public bool ITAll { get { return itAll; } set { B(ref itAll, value, "ITAll"); } }
        [DataSourceProperty] public bool ITFood { get { return itFood; } set { B(ref itFood, value, "ITFood"); } }
        [DataSourceProperty] public bool ITGoods { get { return itGoods; } set { B(ref itGoods, value, "ITGoods"); } }
        [DataSourceProperty] public bool ITWeapon { get { return itWeapon; } set { B(ref itWeapon, value, "ITWeapon"); } }
        [DataSourceProperty] public bool ITArmor { get { return itArmor; } set { B(ref itArmor, value, "ITArmor"); } }
        [DataSourceProperty] public bool ITHorse { get { return itHorse; } set { B(ref itHorse, value, "ITHorse"); } }
        [DataSourceProperty] public MBBindingList<AdminRowVM> TroopMatches { get; set; }
        [DataSourceProperty] public MBBindingList<AdminRowVM> ItemMatches { get; set; }
        string worldSearch = "", worldPageText = "", worldHeader = "", selSetText = "", kingdomPageText = "", kingdomHeader = "", selKingText = "", worldTargetText = "";
        bool isWorldTab, hasNoWorld, wAll = true, wTown, wCastle, wVillage, isSelVillage;
        [DataSourceProperty] public string WorldSearch { get { return worldSearch; } set { var o = worldSearch; S(ref worldSearch, value, "WorldSearch"); if (o != worldSearch) { wPage = 0; RefreshWorld(); } } }
        [DataSourceProperty] public string WorldPageText { get { return worldPageText; } set { S(ref worldPageText, value, "WorldPageText"); } }
        [DataSourceProperty] public string WorldHeader { get { return worldHeader; } set { S(ref worldHeader, value, "WorldHeader"); } }
        [DataSourceProperty] public string SelSetText { get { return selSetText; } set { S(ref selSetText, value, "SelSetText"); } }
        [DataSourceProperty] public string KingdomPageText { get { return kingdomPageText; } set { S(ref kingdomPageText, value, "KingdomPageText"); } }
        [DataSourceProperty] public string KingdomHeader { get { return kingdomHeader; } set { S(ref kingdomHeader, value, "KingdomHeader"); } }
        [DataSourceProperty] public string SelKingText { get { return selKingText; } set { S(ref selKingText, value, "SelKingText"); } }
        [DataSourceProperty] public string WorldTargetText { get { return worldTargetText; } set { S(ref worldTargetText, value, "WorldTargetText"); } }
        bool canNotKingdom;
        [DataSourceProperty] public bool CanNotKingdom { get { return canNotKingdom; } set { B(ref canNotKingdom, value, "CanNotKingdom"); } }
        [DataSourceProperty] public bool IsWorldTab { get { return isWorldTab; } set { B(ref isWorldTab, value, "IsWorldTab"); } }
        [DataSourceProperty] public bool HasNoWorld { get { return hasNoWorld; } set { B(ref hasNoWorld, value, "HasNoWorld"); } }
        [DataSourceProperty] public bool WAll { get { return wAll; } set { B(ref wAll, value, "WAll"); } }
        [DataSourceProperty] public bool WTown { get { return wTown; } set { B(ref wTown, value, "WTown"); } }
        [DataSourceProperty] public bool WCastle { get { return wCastle; } set { B(ref wCastle, value, "WCastle"); } }
        [DataSourceProperty] public bool WVillage { get { return wVillage; } set { B(ref wVillage, value, "WVillage"); } }
        [DataSourceProperty] public bool IsSelVillage { get { return isSelVillage; } set { B(ref isSelVillage, value, "IsSelVillage"); } }
        [DataSourceProperty] public MBBindingList<AdminRowVM> WorldSettlements { get; set; }
        [DataSourceProperty] public MBBindingList<AdminRowVM> WorldKingdoms { get; set; }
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
        [DataSourceProperty] public string SearchText { get { return searchText; } set { var o = searchText; S(ref searchText, value, "SearchText"); if (o != searchText) { page = 0; RefreshList(); RefreshP14(); } } }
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
        [DataSourceProperty] public string AnnounceText { get { return announceText; } set { S(ref announceText, value, "AnnounceText"); AnnPreviewUpdate(); } }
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
        bool hasBg, hasUi;
        [DataSourceProperty] public bool HasUi { get { return hasUi; } set { B(ref hasUi, value, "HasUi"); } }
        [DataSourceProperty] public bool HasBg { get { return hasBg; } set { B(ref hasBg, value, "HasBg"); } }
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
    // =====================================================================================
    //  v14: the approved design (Main.dc.html) — one list item type for every card, row and chip in the window
    // =====================================================================================
    public class AurVM : ViewModel
    {
        public string Key; public object Data;
        Action<AurVM> main, a, b, c;
        string title = "", sub = "", note = "", tag = "", time = "", initial = "", val = "", icon = "", aLabel = "", bLabel = "", cLabel = "";
        bool sel, danger, isNew, warn, ok, bad;
        float barW;
        public AurVM(string key, string title, Action<AurVM> main) { Key = key ?? ""; this.title = title ?? ""; this.main = main; }
        public AurVM WithSub(string s) { sub = s ?? ""; return this; }
        public AurVM WithNote(string s) { note = s ?? ""; return this; }
        public AurVM WithTag(string s) { tag = s ?? ""; return this; }
        public AurVM WithTime(string s) { time = s ?? ""; return this; }
        public AurVM WithValue(string s) { val = s ?? ""; return this; }
        public AurVM WithInitial(string s) { initial = s ?? ""; return this; }
        public AurVM WithIcon(string s) { icon = s ?? ""; return this; }
        public AurVM WithA(string label, Action<AurVM> act) { aLabel = label ?? ""; a = act; return this; }
        public AurVM WithB(string label, Action<AurVM> act) { bLabel = label ?? ""; b = act; return this; }
        public AurVM WithC(string label, Action<AurVM> act) { cLabel = label ?? ""; c = act; return this; }
        public AurVM Flags(bool isDanger, bool isNewOne) { danger = isDanger; isNew = isNewOne; return this; }
        public AurVM State(bool isOk, bool isWarn, bool isBad) { ok = isOk; warn = isWarn; bad = isBad; return this; }
        public AurVM Bar(float w) { barW = w; return this; }

        void P(string n) { OnPropertyChanged(n); }
        [DataSourceProperty] public string Title { get { return title; } set { if (value != title) { title = value; P("Title"); } } }
        [DataSourceProperty] public string Sub { get { return sub; } set { if (value != sub) { sub = value; P("Sub"); } } }
        [DataSourceProperty] public string Note { get { return note; } set { if (value != note) { note = value; P("Note"); P("HasNote"); } } }
        [DataSourceProperty] public string Tag { get { return tag; } set { if (value != tag) { tag = value; P("Tag"); P("HasTag"); } } }
        [DataSourceProperty] public string Time { get { return time; } }
        [DataSourceProperty] public string Value { get { return val; } }
        [DataSourceProperty] public string Initial { get { return initial; } }
        [DataSourceProperty] public string ALabel { get { return aLabel; } }
        [DataSourceProperty] public string BLabel { get { return bLabel; } }
        [DataSourceProperty] public string CLabel { get { return cLabel; } }
        [DataSourceProperty] public bool HasA { get { return a != null; } }
        [DataSourceProperty] public bool HasB { get { return b != null; } }
        [DataSourceProperty] public bool HasC { get { return c != null; } }
        [DataSourceProperty] public bool HasNote { get { return note.Length > 0; } }
        [DataSourceProperty] public bool IsShown { get { return title.Length > 0; } }
        [DataSourceProperty] public bool HasTag { get { return tag.Length > 0; } }
        [DataSourceProperty] public bool HasTime { get { return time.Length > 0; } }
        [DataSourceProperty] public bool IsSelected { get { return sel; } set { if (value != sel) { sel = value; P("IsSelected"); } } }
        [DataSourceProperty] public bool IsDanger { get { return danger; } }
        [DataSourceProperty] public bool IsSafe { get { return !danger; } }
        [DataSourceProperty] public bool IsNew { get { return isNew; } }
        [DataSourceProperty] public bool IsOk { get { return ok; } }
        [DataSourceProperty] public bool IsWarn { get { return warn; } }
        [DataSourceProperty] public bool IsBad { get { return bad; } }
        [DataSourceProperty] public bool IsPlain { get { return !ok && !warn && !bad; } }
        [DataSourceProperty] public float BarW { get { return barW; } }
        [DataSourceProperty] public bool IcUsers { get { return icon == "Users"; } }
        [DataSourceProperty] public bool IcCrown { get { return icon == "Crown"; } }
        [DataSourceProperty] public bool IcMega { get { return icon == "Mega"; } }
        [DataSourceProperty] public bool IcBan { get { return icon == "Ban"; } }
        [DataSourceProperty] public bool IcList { get { return icon == "List"; } }
        [DataSourceProperty] public bool IcAlert { get { return icon == "Alert"; } }
        [DataSourceProperty] public bool IcServer { get { return icon == "Server"; } }
        [DataSourceProperty] public bool IcShield { get { return icon == "Shield"; } }
        [DataSourceProperty] public bool IcMute { get { return icon == "Mute"; } }
        [DataSourceProperty] public bool IcChat { get { return icon == "Chat"; } }
        [DataSourceProperty] public bool IcKick { get { return icon == "Kick"; } }
        [DataSourceProperty] public bool IcClock { get { return icon == "Clock"; } }
        [DataSourceProperty] public bool IcGoto { get { return icon == "Goto"; } }
        [DataSourceProperty] public bool IcBring { get { return icon == "Bring"; } }
        [DataSourceProperty] public bool IcUnstuck { get { return icon == "Unstuck"; } }
        [DataSourceProperty] public bool IcChain { get { return icon == "Chain"; } }
        [DataSourceProperty] public bool IcEye { get { return icon == "Eye"; } }
        [DataSourceProperty] public bool IcCoin { get { return icon == "Coin"; } }
        [DataSourceProperty] public bool IcStar { get { return icon == "Star"; } }
        [DataSourceProperty] public bool IcBook { get { return icon == "Book"; } }
        [DataSourceProperty] public bool IcUndo { get { return icon == "Undo"; } }
        [DataSourceProperty] public bool IcSword { get { return icon == "Sword"; } }
        [DataSourceProperty] public bool IcGift { get { return icon == "Gift"; } }
        [DataSourceProperty] public bool IcCastle { get { return icon == "Castle"; } }
        [DataSourceProperty] public bool IcFlag { get { return icon == "Flag"; } }
        [DataSourceProperty] public bool IcOut { get { return icon == "Out"; } }
        [DataSourceProperty] public bool IcNote { get { return icon == "Note"; } }
        [DataSourceProperty] public bool IcCheck { get { return icon == "Check"; } }
        [DataSourceProperty] public bool IcSearch { get { return icon == "Search"; } }
        [DataSourceProperty] public bool IcClose { get { return icon == "Close"; } }
        [DataSourceProperty] public bool IcSave { get { return icon == "Save"; } }
        [DataSourceProperty] public bool IcRefresh { get { return icon == "Refresh"; } }
        public void ExecuteMain() { if (main != null) main(this); }
        public void ExecuteA() { if (a != null) a(this); }
        public void ExecuteB() { if (b != null) b(this); }
        public void ExecuteC() { if (c != null) c(this); }
    }

    public partial class AdminMenuVM
    {
        [DataSourceProperty] public MBBindingList<AurVM> PList { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> Stats { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> Cats { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> Acts { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> PAlerts { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> Feed { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> WRows { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> KRows { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> AnnList { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> BanRows { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> LogRows { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> AlertRows { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> RuleRows { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> Health { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> AdminRows { get; set; }
        [DataSourceProperty] public MBBindingList<AurVM> PaletteRows { get; set; }

        void Init14()
        {
            PList = new MBBindingList<AurVM>(); Stats = new MBBindingList<AurVM>(); Cats = new MBBindingList<AurVM>(); Acts = new MBBindingList<AurVM>();
            PAlerts = new MBBindingList<AurVM>(); Feed = new MBBindingList<AurVM>(); WRows = new MBBindingList<AurVM>(); KRows = new MBBindingList<AurVM>();
            AnnList = new MBBindingList<AurVM>(); BanRows = new MBBindingList<AurVM>(); LogRows = new MBBindingList<AurVM>(); AlertRows = new MBBindingList<AurVM>();
            RuleRows = new MBBindingList<AurVM>(); Health = new MBBindingList<AurVM>(); AdminRows = new MBBindingList<AurVM>(); PaletteRows = new MBBindingList<AurVM>();
            RefreshCats(); RefreshAnn(); RefreshForm();
        }

        // ------------------------------------------------ data the v14 pages keep
        List<Dictionary<string, object>> logAll = new List<Dictionary<string, object>>();
        List<Dictionary<string, object>> alertsAll = new List<Dictionary<string, object>>();
        List<Dictionary<string, object>> schedAll = new List<Dictionary<string, object>>();
        readonly HashSet<string> ignoredAlerts = new HashSet<string>();
        string myLevel = "";

        void AfterHello14(Dictionary<string, object> d)
        {
            var lv = Mj.S(Mj.D(d, "me"), "level", "");
            myLevel = lv; cat = "admin"; form = "";
            RoleText = lv == "admin" ? "أدمن" : lv == "moderator" ? "مشرف" : lv == "observer" ? "مراقب" : "صلاحيات خاصة";
            if (Mj.S(Mj.D(d, "me"), "name", "").Length > 0) MeName = Mj.S(Mj.D(d, "me"), "name", "");
            RefreshCats(); RefreshAnn();
            if (!AdminClient.Preview) { AdminClient.Send("!ui alerts"); AdminClient.Send("!ui log"); AdminClient.Send("!ui health"); }
        }

        // ================================================= header
        string roleText = "", meName = "", alertBadge = "", lastAction = "جاهز — اختار لاعب وابدأ";
        [DataSourceProperty] public string RoleText { get { return roleText; } set { S(ref roleText, value, "RoleText"); } }
        [DataSourceProperty] public string MeName { get { return meName; } set { S(ref meName, value, "MeName"); } }
        [DataSourceProperty] public string AlertBadge { get { return alertBadge; } set { S(ref alertBadge, value, "AlertBadge"); OnPropertyChanged("HasAlertBadge"); } }
        [DataSourceProperty] public bool HasAlertBadge { get { return alertBadge.Length > 0; } }
        [DataSourceProperty] public string LastAction { get { return lastAction; } set { S(ref lastAction, value, "LastAction"); } }
        bool isAlertsTab;
        [DataSourceProperty] public bool IsAlertsTab { get { return isAlertsTab; } set { B(ref isAlertsTab, value, "IsAlertsTab"); } }
        public void ExecuteTabAlerts() { SetTab("alerts"); }
        void Tab14()
        {
            IsAlertsTab = tab == "alerts";
            if (AdminClient.Preview) return;
            if (tab == "alerts") AdminClient.Send("!ui alerts");
            if (tab == "server" || tab == "announce") AdminClient.Send("!ui health");
            if (tab == "announce") AdminClient.Send("!ui log");
        }

        // ================================================= players: list with filters
        string pf = "all"; bool pfAll = true, pfOnline, pfMuted, pfSus; string susText = "مشبوهين", pCountText = "";
        [DataSourceProperty] public bool PFAll { get { return pfAll; } set { B(ref pfAll, value, "PFAll"); } }
        [DataSourceProperty] public bool PFOnline { get { return pfOnline; } set { B(ref pfOnline, value, "PFOnline"); } }
        [DataSourceProperty] public bool PFMuted { get { return pfMuted; } set { B(ref pfMuted, value, "PFMuted"); } }
        [DataSourceProperty] public bool PFSus { get { return pfSus; } set { B(ref pfSus, value, "PFSus"); } }
        [DataSourceProperty] public string SusText { get { return susText; } set { S(ref susText, value, "SusText"); } }
        [DataSourceProperty] public string PCountText { get { return pCountText; } set { S(ref pCountText, value, "PCountText"); } }
        public void ExecutePF(string f) { pf = f; RefreshP14(); }

        bool IsSus(Dictionary<string, object> p)
        {
            var cid = Mj.S(p, "controllerId", "");
            if (Mj.N(p, "warnings", 0) > 0) return true;
            return alertsAll.Any(a => Mj.S(a, "target", "") == cid && Recent(Mj.S(a, "time", ""), 24) && !ignoredAlerts.Contains(AlertKey(a)));
        }
        static bool Recent(string iso, double hours)
        {
            DateTime t; if (!DateTime.TryParseExact(iso, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) return false;
            return (DateTime.Now - t).TotalHours <= hours;
        }
        static string AlertKey(Dictionary<string, object> a) { return Mj.S(a, "time", "") + "|" + Mj.S(a, "kind", "") + "|" + Mj.S(a, "target", ""); }
        static string Initial(string name) { name = (name ?? "").Trim(); return name.Length == 0 ? "?" : name.Substring(0, 1).ToUpperInvariant(); }
        static string Hero(Dictionary<string, object> p) { var h = Mj.S(p, "heroName", ""); return h.Length > 0 ? h : Mj.S(p, "platformName", ""); }

        void RefreshP14()
        {
            PFAll = pf == "all"; PFOnline = pf == "online"; PFMuted = pf == "muted"; PFSus = pf == "sus";
            var q = (SearchText ?? "").Trim();
            int sus = allPlayers.Count(IsSus);
            SusText = sus > 0 ? "مشبوهين " + sus : "مشبوهين";
            var list = allPlayers.Where(p => q.Length == 0 || Hero(p).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || Mj.S(p, "platformName", "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                                             || Mj.S(p, "clan", "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || Mj.S(p, "controllerId", "").Contains(q))
                                 .Where(p => pf == "all" || pf == "online" || (pf == "muted" && Mj.S(p, "muted", "").Length > 0) || (pf == "sus" && IsSus(p))).ToList();
            PList.Clear();
            foreach (var p in list)
            {
                var cid = Mj.S(p, "controllerId", ""); var k = Mj.S(p, "kingdom", "");
                var muted = Mj.S(p, "muted", "").Length > 0; var s = IsSus(p);
                var row = new AurVM(cid, Hero(p), r => { selCid = r.Key; form = ""; RefreshForm(); RefreshList(); RefreshSelected(); RefreshP14(); })
                    .WithSub((Mj.S(p, "clan", "").Length > 0 ? "عشيرة " + Mj.S(p, "clan", "") : "") + (k.Length > 0 ? " · " + k : " · من غير مملكة") + (Mj.B(p, "isAdmin", false) ? " · إداري" : ""))
                    .WithValue(Mj.S(p, "ping", "").Length > 0 ? Mj.S(p, "ping", "") + "ms" : "—").WithInitial(Initial(Hero(p)))
                    .State(!muted && !s, s && !muted, muted);
                row.IsSelected = cid == selCid;
                PList.Add(row);
            }
            var known = AdminClient.Preview ? 62 : knownCount;
            PCountText = allPlayers.Count + " أونلاين" + (known > 0 ? " · " + known + " مسجّل" : "");
            OnlineText = "شغال · " + allPlayers.Count + " لاعب";
            HasNoPlayers = PList.Count == 0;
        }
        bool hasNoPlayers; int knownCount;
        [DataSourceProperty] public bool HasNoPlayers { get { return hasNoPlayers; } set { B(ref hasNoPlayers, value, "HasNoPlayers"); } }

        // ================================================= players: profile card
        string selInitial = "", selOnline = "", selWarn = "", selSub = "", selMuted = "", selNote = "", noteText = "";
        [DataSourceProperty] public string SelInitial { get { return selInitial; } set { S(ref selInitial, value, "SelInitial"); } }
        [DataSourceProperty] public string SelHero { get { return selHero; } set { S(ref selHero, value, "SelHero"); } }
        string selHero = "";
        [DataSourceProperty] public string SelOnline { get { return selOnline; } set { S(ref selOnline, value, "SelOnline"); } }
        [DataSourceProperty] public string SelWarn { get { return selWarn; } set { S(ref selWarn, value, "SelWarn"); OnPropertyChanged("HasSelWarn"); } }
        [DataSourceProperty] public bool HasSelWarn { get { return selWarn.Length > 0; } }
        [DataSourceProperty] public string SelMuted { get { return selMuted; } set { S(ref selMuted, value, "SelMuted"); OnPropertyChanged("HasSelMuted"); } }
        [DataSourceProperty] public bool HasSelMuted { get { return selMuted.Length > 0; } }
        [DataSourceProperty] public string SelSub { get { return selSub; } set { S(ref selSub, value, "SelSub"); } }
        [DataSourceProperty] public string SelNote { get { return selNote; } set { S(ref selNote, value, "SelNote"); } }
        [DataSourceProperty] public string NoteText { get { return noteText; } set { S(ref noteText, value, "NoteText"); } }

        static string Dur(double min)
        {
            if (min < 1) return "لسه داخل";
            var h = (int)(min / 60); var m = (int)(min % 60);
            return h > 0 ? h + "س " + m + "د" : m + "د";
        }

        void RefreshSel14()
        {
            var p = Sel;
            Stats.Clear();
            if (p == null) { SelHero = ""; SelInitial = ""; RefreshFeed(); return; }
            SelHero = Hero(p); SelInitial = Initial(Hero(p));
            SelOnline = "أونلاين · " + Dur(Mj.N(p, "onlineMin", 0));
            var w = (int)Mj.N(p, "warnings", 0); SelWarn = w > 0 ? "تحذير " + w : "";
            var mu = Mj.S(p, "muted", ""); SelMuted = mu.Length > 0 ? "مكتوم" + (mu == "دايم" ? "" : " لحد " + mu) : "";
            var k = Mj.S(p, "kingdom", "");
            SelSub = (Mj.S(p, "clan", "").Length > 0 ? "عشيرة " + Mj.S(p, "clan", "") : "من غير عشيرة") + " · " + (k.Length > 0 ? k : "من غير مملكة")
                     + (Mj.S(p, "platformName", "").Length > 0 && Mj.S(p, "platformName", "") != Hero(p) ? " · Steam: " + Mj.S(p, "platformName", "") : "")
                     + (Mj.B(p, "isPrisoner", false) ? " · أسير دلوقتي" : "");
            SelNote = Mj.S(p, "note", "").Length > 0 ? Mj.S(p, "note", "") : "مفيش ملاحظات على اللاعب ده.";
            // the four tiles
            var lastGold = logAll.FirstOrDefault(l => Mj.S(l, "target", "") == selCid && (Mj.S(l, "action", "") == "chat:gold" || Mj.S(l, "action", "") == "chat:starter") && Mj.B(l, "ok", false));
            var st = new List<AurVM>();
            st.Add(new AurVM("gold", "الدينار", null).WithValue(N(p, "gold")).WithNote(lastGold != null ? "آخر تعديل من الإدارة " + Hm(Mj.S(lastGold, "time", "")) : "مفيش تعديل من الإدارة"));
            st.Add(new AurVM("renown", "الشهرة · المستوى", null).WithValue(N(p, "renown") + " · " + N(p, "tier")).WithNote("نفوذ " + N(p, "influence")));
            st.Add(new AurVM("troops", "الجنود", null).WithValue(N(p, "troops")).WithNote(N(p, "prisoners") + " أسرى" + (Mj.N(p, "hp", 0) > 0 ? " · صحته " + N(p, "hp") : "")));
            var ids = L(p, "settlementIds").Select(x => Convert.ToString(x)).ToList();
            int tw = 0, cs = 0, vl = 0;
            foreach (var id in ids) { var s = wsets.FirstOrDefault(x => x.Id == id); var t = s == null ? (id.StartsWith("castle") ? "castle" : "town") : s.Type; if (t == "town") tw++; else if (t == "castle") cs++; else vl++; }
            vl += wsets.Count(x => x.Type == "village" && ids.Contains(x.Id) == false && ids.Any(i => { var b = wsets.FirstOrDefault(y => y.Id == i); return b != null && x.Bound == b.Name; }));
            st.Add(new AurVM("owned", "الممتلكات", null).WithValue(tw + " · " + cs + " · " + vl).WithNote("مدن · قلاع · قرى"));
            AddRtl(Stats, st, 4);
            RefreshFeed();
            if (form.Length > 0) RefreshForm();
        }
        // grids fill left to right; each row is reversed so the first item sits on the right (Arabic reading order)
        static void AddRtl(MBBindingList<AurVM> list, List<AurVM> items, int cols)
        {
            list.Clear();
            for (int i = 0; i < items.Count; i += cols)
            {
                var row = items.Skip(i).Take(cols).ToList(); row.Reverse();
                foreach (var x in row) list.Add(x);
            }
        }
        static string Hm(string iso) { return iso.Length >= 16 ? (iso.Substring(0, 10) == DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ? iso.Substring(11, 5) : iso.Substring(8, 2) + "/" + iso.Substring(5, 2) + " " + iso.Substring(11, 5)) : iso; }

        // the player's alerts + latest activity (the right column)
        bool hasPAlerts, hasNoFeed;
        [DataSourceProperty] public bool HasPAlerts { get { return hasPAlerts; } set { B(ref hasPAlerts, value, "HasPAlerts"); OnPropertyChanged("HasNoPAlerts"); } }
        [DataSourceProperty] public bool HasNoPAlerts { get { return !hasPAlerts; } }
        [DataSourceProperty] public bool HasNoFeed { get { return hasNoFeed; } set { B(ref hasNoFeed, value, "HasNoFeed"); } }
        void RefreshFeed()
        {
            PAlerts.Clear(); Feed.Clear();
            var p = Sel;
            if (p != null)
            {
                foreach (var a in alertsAll.Where(x => Mj.S(x, "target", "") == selCid && !ignoredAlerts.Contains(AlertKey(x))).Take(3))
                {
                    var key = AlertKey(a);
                    PAlerts.Add(new AurVM(key, Mj.S(a, "title", ""), null).WithSub(Cut(Mj.S(a, "text", ""), 110)).WithTime(Hm(Mj.S(a, "time", "")))
                        .WithA("راجع", r => SetTab("alerts")).WithB("تجاهل", r => { ignoredAlerts.Add(r.Key); RefreshFeed(); RefreshAlerts(); RefreshP14(); }));
                }
                var name = Hero(p);
                var items = new List<KeyValuePair<string, AurVM>>();
                foreach (var l in logAll.Where(x => Mj.S(x, "target", "") == selCid || (Mj.S(x, "targetName", "").Length > 0 && Mj.S(x, "targetName", "").StartsWith(name))).Take(12))
                {
                    var okL = Mj.B(l, "ok", false); var act = Mj.S(l, "action", "");
                    var txt = (act == "join" ? "دخل السيرفر" : act == "leave" ? "خرج من السيرفر" : Mj.S(l, "byName", "") + ": " + CmdAr(act, Mj.S(l, "reason", ""))) + (okL ? "" : " (ما اتنفذش)");
                    items.Add(new KeyValuePair<string, AurVM>(Mj.S(l, "time", ""), new AurVM("", txt, null).WithTime(Hm(Mj.S(l, "time", ""))).State(okL && act.StartsWith("chat:"), false, !okL)));
                }
                foreach (var a in alertsAll.Where(x => Mj.S(x, "target", "") == selCid).Take(6))
                    items.Add(new KeyValuePair<string, AurVM>(Mj.S(a, "time", ""), new AurVM("", "تنبيه: " + Mj.S(a, "title", ""), null).WithTime(Hm(Mj.S(a, "time", ""))).State(false, true, false)));
                foreach (var it in items.OrderByDescending(x => x.Key).Take(12)) Feed.Add(it.Value);
            }
            HasPAlerts = PAlerts.Count > 0; HasNoFeed = Feed.Count == 0;
        }

        // command names in Arabic for the log and the feed
        static string CmdAr(string action, string line)
        {
            var name = action.StartsWith("chat:") ? action.Substring(5) : action;
            var tk = (line ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Func<int, string> arg = i => tk.Length > i ? tk[i] : "";
            switch (name)
            {
                case "gold": return "فلوس " + arg(2);
                case "renown": return "شهرة " + arg(2);
                case "influence": return "نفوذ " + arg(2);
                case "skill": return "مهارة " + arg(2) + " = " + arg(3);
                case "skillreset": return "ريست المهارات";
                case "attr": return "نقط صفات +" + arg(2);
                case "focus": return "نقط تركيز +" + arg(2);
                case "troops": return "ضيف جنود";
                case "troopsclear": return "مسح الجنود";
                case "troopxp": return "خبرة للجنود";
                case "troopset": return "جنود " + arg(3);
                case "itemset": return "حاجات " + arg(3);
                case "prisoners": return "ضيف أسرى";
                case "prisonersclear": return "مسح الأسرى";
                case "starter": return "باقة لاعب جديد";
                case "kick": return "طرد";
                case "ban": return "حظر نهائي";
                case "tban": return "حظر " + arg(2) + " ساعة";
                case "banid": return "حظر برقم Steam";
                case "unban": return "فك حظر";
                case "warn": return "تحذير";
                case "mute": return "كتم " + (arg(2) == "0" ? "دايم" : arg(2) + " دقيقة");
                case "unmute": return "فك الكتم";
                case "pm": return "رسالة خاصة";
                case "say": return "إعلان شات";
                case "banner": return "إعلان بانر";
                case "adminsay": return "رسالة للإدارة";
                case "sched": return "إعلان مجدول";
                case "unsched": return "إلغاء إعلان مجدول";
                case "unstuck": return "فك العلقة";
                case "free": return "فك الأسر";
                case "tp": return "نقل لمدينة";
                case "goto": return "راح له";
                case "bring": return "جابه عنده";
                case "give": return "ادّاله مدينة";
                case "take": return "سحب مدينة";
                case "kingdom": return "دخّله مملكة";
                case "vassal": return "خلّاه تابع";
                case "leave": return "خروج من المملكة (" + LeaveAr(arg(2)) + ")";
                case "kwar": return "حرب بين مملكتين";
                case "kpeace": return "سلام بين مملكتين";
                case "note": return "ملاحظة";
                case "undo": return "تراجع";
                case "restart": return "ريستارت بعد " + arg(1) + " دقيقة";
                case "save": return "حفظ الحملة";
                case "cmd": return "أمر Coop " + arg(1);
                case "relations": return "شاف علاقاته";
            }
            if (action.StartsWith("leave-fix:")) return "ضبط العلاقات بعد الخروج";
            if (action.StartsWith("denied:")) return "اتمنع: " + CmdAr("chat:" + action.Substring(7), line);
            if (action == "pin" || action.StartsWith("pin")) return "الكود السري";
            return ActionAr(action);
        }
        static string LeaveAr(string m) { return m == "keep" ? "بإقطاعاته" : m == "war" ? "حرب مع مملكته" : m == "allwar" ? "حرب مع الكل" : m == "bare" ? "من غير أي حاجة" : "عادي"; }

        // ================================================= players: action categories + grid
        static readonly string[][] CatDefs = {
            new[] { "admin", "إدارة وعقوبات", "تحذير وكتم وطرد وحظر. الأوامر الخطيرة بتطلب تأكيد وسبب." },
            new[] { "move", "تنقّل وإنقاذ", "تتحرك عنده، تجيبه عندك، أو تفكّه من علقة أو أسر." },
            new[] { "res", "موارد ومهارات", "زوّد أو اخصم بالظبط. أي قيمة تقدر ترجع فيها من «تراجع»." },
            new[] { "army", "الجيش والشنطة", "جنود وخبرة وأسرى وحاجات في الشنطة." },
            new[] { "owned", "الممتلكات", "ادّي أو اسحب مدن وقلاع. القرية بتتبع مدينتها." },
            new[] { "kingdom", "المملكة", "دخول مملكة أو تبعية، وخمس طرق للخروج." } };
        string cat = "admin", catHint = "";
        public int CatSerial;
        [DataSourceProperty] public string CatHint { get { return catHint; } set { S(ref catHint, value, "CatHint"); } }

        class Act { public string Key, Label, Desc, Icon, Cat; public bool Danger, IsNew, Allowed; public Action Run; }

        List<Act> AllActs()
        {
            var l = new List<Act>();
            Action<string, string, string, string, string, bool, bool, bool, Action> add = (c, key, label, desc, icon, danger, isNew, allowed, run) =>
                l.Add(new Act { Cat = c, Key = key, Label = label, Desc = desc, Icon = icon, Danger = danger, IsNew = isNew, Allowed = allowed, Run = run });
            // إدارة وعقوبات
            add("admin", "warn", "تحذير", "رسالة رسمية + بيتعد في ملفه", "Shield", false, false, CanChat, () => OpenForm("warn"));
            add("admin", "mute", "كتم الشات", "لمدة تختارها", "Mute", false, false, CanChat, () => OpenForm("mute"));
            add("admin", "pm", "رسالة خاصة", "توصله هو بس", "Chat", false, false, CanChat, () => OpenForm("pm"));
            add("admin", "kick", "طرد", "يخرج من السيرفر دلوقتي", "Kick", true, false, CanKick, () => Danger("طرد", "هيخرج من السيرفر دلوقتي ويقدر يدخل تاني.", false, (r, h) => AdminClient.Do("kick " + Target + " " + r)));
            add("admin", "tban", "حظر مؤقت", "ساعة / يوم / أسبوع", "Clock", true, false, CanBan, () => Danger("حظر مؤقت", "هيتطرد ومش هيقدر يدخل لحد ما المدة تخلص.", true, (r, h) => AdminClient.Do("tban " + Target + " " + h + " " + r)));
            add("admin", "ban", "حظر نهائي", "برقم Steam64", "Ban", true, false, CanBan, () => Danger("حظر نهائي", "هيتطرد ومش هيدخل السيرفر تاني إلا لو حد فك الحظر.", false, (r, h) => AdminClient.Do("ban " + Target + " " + r)));
            // تنقّل وإنقاذ
            add("move", "goto", "روح له", "تتنقل جنب جيشه", "Goto", false, false, CanMove, () => Run("روح له", "goto " + Target, false));
            add("move", "bring", "هاته عندي", "جيشه ييجي جنبك", "Bring", false, false, CanMove, () => Danger("هاته عندي", "جيشه هيتنقل جنب جيشك على الخريطة.", false, (r, h) => AdminClient.Do("bring " + Target)));
            add("move", "unstuck", "فك العلقة", "لو جيشه علق في الخريطة", "Unstuck", false, false, CanRescue, () => Run("فك العلقة", "unstuck " + Target, false));
            add("move", "free", "فك الأسر", "يطلع من الأسر فوراً", "Chain", false, false, CanRescue, () => Run("فك الأسر", "free " + Target, false));
            add("move", "tp", "انقله لمدينة", "تختار المدينة من القايمة", "Castle", false, false, CanMove, () => OpenForm("tp"));
            add("move", "watch", watching.Length > 0 ? "وقّف المراقبة" : "راقبه", watching.Length > 0 ? "الكاميرا ترجع لجيشك (بتراقب " + watching + ")" : "الكاميرا تتابع جيشه من غير ما يعرف", "Eye", false, true, CanMove, () => Watch());
            // موارد ومهارات
            add("res", "gold", "فلوس", "زوّد / اخصم / حدد بالظبط", "Coin", false, false, CanGold, () => OpenForm("gold"));
            add("res", "renown", "شهرة", "زوّد أو اخصم", "Star", false, false, CanRenown, () => { resKind = "renown"; OpenForm("res"); });
            add("res", "influence", "نفوذ", "زوّد أو اخصم", "Crown", false, false, CanRenown, () => { resKind = "influence"; OpenForm("res"); });
            add("res", "skill", "مهارة ومستوى", "تختار المهارة والرقم", "Book", false, false, CanSkills, () => OpenForm("skill"));
            add("res", "attr", "نقط صفات وتركيز", "تزود النقط", "Star", false, false, CanSkills, () => OpenForm("attr"));
            add("res", "skillreset", "ريست المهارات", "يرجّع كل المهارات", "Undo", true, false, CanSkills, () => Danger("ريست المهارات", "كل مهاراته هترجع لأول مستوى. مفيش تراجع للأمر ده.", false, (r, h) => AdminClient.Do("skillreset " + Target)));
            // الجيش والشنطة
            add("army", "troops", "ضيف جنود", "النوع والعدد", "Users", false, false, CanTroops, () => OpenForm("troops"));
            add("army", "troopxp", "خبرة للجنود", "+1000 خبرة لكل الجيش", "Star", false, false, CanTroops, () => Run("خبرة للجنود", "troopxp " + Target + " 1000", false));
            add("army", "pris", "الأسرى", "ضيف أو حرر", "Chain", false, false, CanTroops, () => OpenForm("pris"));
            add("army", "starter", "باقة لاعب جديد", "فلوس + جنود + أكل بضغطة", "Gift", false, true, CanGold && CanTroops, () => Danger("باقة لاعب جديد", "5,000 دينار + جنود + 15 قمح. تقدر ترجع الفلوس من «تراجع».", false, (r, h) => AdminClient.Do("starter " + Target)));
            add("army", "items", "حاجات في الشنطة", "تختار الحاجة والعدد", "Gift", false, true, CanTroops, () => OpenForm("items"));
            add("army", "troopsclear", "امسح الجنود", "يفضّي الجيش", "Sword", true, false, CanTroops, () => Danger("امسح الجنود", "كل جنوده هيتشالوا. مفيش تراجع.", false, (r, h) => AdminClient.Do("troopsclear " + Target)));
            add("army", "prisclear", "امسح الأسرى", "يحررهم كلهم", "Chain", true, false, CanTroops, () => Danger("امسح الأسرى", "كل الأسرى اللي معاه هيتحرروا.", false, (r, h) => AdminClient.Do("prisonersclear " + Target)));
            // الممتلكات
            add("owned", "give", "ادّيله مدينة أو قلعة", "من صفحة الممالك والمدن", "Castle", false, false, CanSettlements, () => { SetTab("world"); LoadWorld(); });
            add("owned", "take", "اسحب ممتلكاته", "ترجع لحاكم مملكة تختارها", "Flag", true, false, CanSettlements, () => OpenForm("owned"));
            add("owned", "see", "شوف ممتلكاته", "مدنه وقلاعه وقراه", "Eye", false, true, true, () => OpenForm("owned"));
            // المملكة
            add("kingdom", "join", "دخّله مملكة", "عضو كامل", "Crown", false, false, CanKingdom, () => { kKind = "join"; OpenForm("kingdom"); });
            add("kingdom", "vassal", "خلّيه تابع", "تابع لمملكة", "Flag", false, false, CanKingdom, () => { kKind = "vassal"; OpenForm("kingdom"); });
            add("kingdom", "leave", "خروج عادي", "زي اللعبة: إقطاعاته ترجع للمملكة", "Out", true, false, CanKingdom, () => Leave("normal"));
            add("kingdom", "leavekeep", "خروج بإقطاعاته", "من غير حرب مع أي مملكة", "Out", true, false, CanKingdom, () => Leave("keep"));
            add("kingdom", "leavewar", "خروج + حرب مع مملكته", "بإقطاعاته · سلام مع الباقي", "Sword", true, false, CanKingdom, () => Leave("war"));
            add("kingdom", "leaveall", "خروج + حرب مع الكل", "بإقطاعاته", "Sword", true, false, CanKingdom, () => Leave("allwar"));
            add("kingdom", "leavebare", "خروج من غير أي حاجة", "من غير مملكة ولا إقطاعات ولا حروب", "Out", true, false, CanKingdom, () => Leave("bare"));
            add("kingdom", "rel", "علاقاته", "مين في حرب معاه دلوقتي", "Eye", false, true, CanKingdom, () => Run("علاقاته", "relations " + Target, false));
            return l;
        }
        // ---- watch a player: the admin's own map camera follows his army (local only, nothing is sent, he doesn't know)
        static string watching = "";
        void Watch()
        {
            try
            {
                var mpT = AccessTools.TypeByName("TaleWorlds.CampaignSystem.Party.MobileParty");
                object party = null;
                if (watching.Length > 0) { party = Pv(mpT, "MainParty"); watching = ""; }
                else
                {
                    var p = Sel; var pid = p == null ? "" : Mj.S(p, "partyId", "");
                    var all = Pv(mpT, "All") as IEnumerable;
                    if (all != null && pid.Length > 0) foreach (var x in all) if (Sv(Pv(x, "StringId")) == pid) { party = x; break; }
                    if (party == null) { ShowResult(false, "مش لاقي جيشه على الخريطة (لازم تكون جوه الحملة وهو يكون على الخريطة)."); return; }
                    watching = Hero(p);
                }
                var pb = Pv(party, "Party");
                var m = pb == null ? null : pb.GetType().GetMethod("SetAsCameraFollowParty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (m == null) { watching = ""; ShowResult(false, "اللعبة مش بتسمح بتحريك الكاميرا هنا."); return; }
                m.Invoke(pb, null);
                RefreshCats();
                if (watching.Length > 0) { AdminClient.Close(); AdminClient.Toast("بتراقب " + watching + " — افتح F10 ودوس «وقّف المراقبة» عشان ترجع لجيشك", true); }
                else ShowResult(true, "الكاميرا رجعت لجيشك");
            }
            catch (Exception e) { watching = ""; ShowResult(false, "المراقبة مش متاحة: " + (e.InnerException ?? e).Message); }
        }
        void Leave(string mode)
        {
            var p = Sel; if (p == null) return;
            if (Mj.S(p, "kingdom", "").Length == 0) { ShowResult(false, Hero(p) + " مش في مملكة."); return; }
            var k = Mj.S(p, "kingdom", "");
            string d;
            if (mode == "keep") d = "هيخرج من " + k + " ومعاه كل مدنه وقلاعه، وهيبقى في سلام مع كل الممالك (حتى " + k + "). النتيجة الحقيقية هتوصلك بعد ثواني.";
            else if (mode == "war") d = "هيخرج من " + k + " بإقطاعاته، ويبقى في حرب مع " + k + " بس وسلام مع كل الباقي.";
            else if (mode == "allwar") d = "هيخرج من " + k + " بإقطاعاته، ويبقى في حرب مع كل الممالك.";
            else if (mode == "bare") d = "هيخرج من " + k + " وإقطاعاته ترجع لحاكمها، ويبقى في سلام مع الكل.";
            else d = "هيخرج من " + k + " زي اللعبة العادية: إقطاعاته بترجع للمملكة.";
            Danger("خروج من المملكة — " + LeaveAr(mode), d, false, (r, h) => AdminClient.Do("leave " + Target + " " + mode));
        }

        void RefreshCats()
        {
            if (Cats == null) return;
            var acts = AllActs();
            if (!acts.Any(a => a.Cat == cat && a.Allowed)) { var f = CatDefs.FirstOrDefault(c => acts.Any(a => a.Cat == c[0] && a.Allowed)); if (f != null) cat = f[0]; }
            Cats.Clear();
            foreach (var c in CatDefs.Reverse())   // the strip is drawn left to right: last first, so the first category ends on the right
            {
                if (!acts.Any(a => a.Cat == c[0] && a.Allowed)) continue;
                var cc = c[0];
                var row = new AurVM(cc, c[1], r => { cat = r.Key; form = ""; CatSerial++; RefreshCats(); RefreshForm(); });
                row.IsSelected = cc == cat; Cats.Add(row);
            }
            var def = CatDefs.FirstOrDefault(c => c[0] == cat);
            CatHint = def == null ? "" : def[2];
            Acts.Clear();
            var mine = acts.Where(a => a.Cat == cat && a.Allowed).ToList();
            // the grid fills left to right: each row of three is reversed so the first command sits top-right
            for (int i = 0; i < mine.Count; i += 3)
            {
                var rowActs = mine.Skip(i).Take(3).ToList();
                while (rowActs.Count < 3) rowActs.Add(null);
                rowActs.Reverse();
                foreach (var a in rowActs)
                {
                    if (a == null) { Acts.Add(new AurVM("", "", null).Flags(false, false).WithIcon("")); continue; }
                    var run = a.Run;
                    Acts.Add(new AurVM(a.Key, a.Label, r => { if (Sel == null) { ShowResult(false, "اختار لاعب الأول"); return; } run(); }).WithSub(a.Desc).WithIcon(a.Icon).Flags(a.Danger, a.IsNew).State(true, false, false));
                }
            }
        }

        // ================================================= players: forms that open in place of the grid
        string form = "", resKind = "renown", kKind = "join", formTitle = "";
        bool isGrid = true, fGold, fRes, fSkill, fTroops, fItems, fTp, fKingdom, fMute, fMsg, fNote, fOwned, fPris, fAttr;
        [DataSourceProperty] public bool IsGrid { get { return isGrid; } set { B(ref isGrid, value, "IsGrid"); } }
        [DataSourceProperty] public bool HasForm { get { return !isGrid; } }
        [DataSourceProperty] public bool FGold { get { return fGold; } set { B(ref fGold, value, "FGold"); } }
        [DataSourceProperty] public bool FRes { get { return fRes; } set { B(ref fRes, value, "FRes"); } }
        [DataSourceProperty] public bool FSkill { get { return fSkill; } set { B(ref fSkill, value, "FSkill"); } }
        [DataSourceProperty] public bool FTroops { get { return fTroops; } set { B(ref fTroops, value, "FTroops"); } }
        [DataSourceProperty] public bool FItems { get { return fItems; } set { B(ref fItems, value, "FItems"); } }
        [DataSourceProperty] public bool FTp { get { return fTp; } set { B(ref fTp, value, "FTp"); } }
        [DataSourceProperty] public bool FKingdom { get { return fKingdom; } set { B(ref fKingdom, value, "FKingdom"); } }
        [DataSourceProperty] public bool FMute { get { return fMute; } set { B(ref fMute, value, "FMute"); } }
        [DataSourceProperty] public bool FMsg { get { return fMsg; } set { B(ref fMsg, value, "FMsg"); } }
        [DataSourceProperty] public bool FNote { get { return fNote; } set { B(ref fNote, value, "FNote"); } }
        [DataSourceProperty] public bool FOwned { get { return fOwned; } set { B(ref fOwned, value, "FOwned"); } }
        [DataSourceProperty] public bool FPris { get { return fPris; } set { B(ref fPris, value, "FPris"); } }
        [DataSourceProperty] public bool FAttr { get { return fAttr; } set { B(ref fAttr, value, "FAttr"); } }
        [DataSourceProperty] public string FormTitle { get { return formTitle; } set { S(ref formTitle, value, "FormTitle"); } }
        string msgBtn = "", resText = "", kFormBtn = "", ownKingText = "";
        [DataSourceProperty] public string MsgBtn { get { return msgBtn; } set { S(ref msgBtn, value, "MsgBtn"); } }
        [DataSourceProperty] public string ResText { get { return resText; } set { S(ref resText, value, "ResText"); } }
        [DataSourceProperty] public string KFormBtn { get { return kFormBtn; } set { S(ref kFormBtn, value, "KFormBtn"); } }
        [DataSourceProperty] public string OwnKingText { get { return ownKingText; } set { S(ref ownKingText, value, "OwnKingText"); } }

        void OpenForm(string f) { form = f; CatSerial++; if ((f == "owned" || f == "kingdom") && SelKing == null && wkings.Count > 0) { selKing = wkings[0].Id; RefreshKings(); } RefreshForm(); }
        public void ExecuteFormBack() { form = ""; CatSerial++; RefreshForm(); }
        void RefreshForm()
        {
            IsGrid = form.Length == 0; OnPropertyChanged("HasForm");
            FGold = form == "gold"; FRes = form == "res"; FSkill = form == "skill"; FTroops = form == "troops"; FItems = form == "items"; FTp = form == "tp";
            FKingdom = form == "kingdom"; FMute = form == "mute"; FMsg = form == "warn" || form == "pm"; FNote = form == "note"; FOwned = form == "owned"; FPris = form == "pris"; FAttr = form == "attr";
            var who = SelHero.Length > 0 ? " — " + SelHero : "";
            switch (form)
            {
                case "gold": FormTitle = "الفلوس" + who; break;
                case "res": FormTitle = (resKind == "renown" ? "الشهرة" : "النفوذ") + who; ResText = resKind == "renown" ? "شهرة" : "نفوذ"; break;
                case "skill": FormTitle = "المهارات" + who; break;
                case "troops": FormTitle = "ضيف / شيل جنود" + who; break;
                case "items": FormTitle = "حاجات في الشنطة" + who; break;
                case "tp": FormTitle = "انقله لمدينة" + who; break;
                case "kingdom": { FormTitle = (kKind == "join" ? "دخّله مملكة" : "خلّيه تابع لمملكة") + who; KFormBtn = kKind == "join" ? "دخّله المملكة" : "خلّيه تابع"; var kk = SelKing; OwnKingText = kk == null ? "مفيش ممالك" : kk.Name + (kk.Leader.Length > 0 ? "  (" + kk.Leader + ")" : ""); break; }
                case "mute": FormTitle = "كتم الشات" + who; break;
                case "warn": FormTitle = "تحذير رسمي" + who; MsgBtn = "ابعت التحذير"; break;
                case "pm": FormTitle = "رسالة خاصة" + who; MsgBtn = "ابعت الرسالة"; break;
                case "note": FormTitle = "ملاحظات الإدارة" + who; break;
                case "owned": { FormTitle = "ممتلكاته" + who; var k = SelKing; OwnKingText = k == null ? "مفيش ممالك" : k.Name + (k.Leader.Length > 0 ? "  (" + k.Leader + ")" : ""); break; }
                case "pris": FormTitle = "الأسرى" + who; break;
                case "attr": FormTitle = "نقط الصفات والتركيز" + who; break;
                default: FormTitle = ""; break;
            }
        }
        public void ExecuteMsgSend()
        {
            var t = Reason();
            if (form == "pm" && t.Length == 0) { ShowResult(false, "اكتب الرسالة الأول"); return; }
            if (form == "warn") Run("تحذير", "warn " + Target + " " + t, false); else Run("رسالة", "pm " + Target + " " + t, false);
            ReasonText = ""; form = ""; RefreshForm();
        }
        public void ExecuteResAdd() { ResChange(1); }
        public void ExecuteResSub() { ResChange(-1); }
        void ResChange(int sign)
        {
            double v; var t = (AmountText ?? "").Trim().Replace(",", "");
            if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v <= 0) { ShowResult(false, "اكتب رقم صحيح"); return; }
            var a = ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
            Run((resKind == "renown" ? "شهرة " : "نفوذ ") + (sign > 0 ? "+" : "-") + a, resKind + " " + Target + " " + (sign > 0 ? "+" : "-") + a, sign < 0);
        }
        public void ExecuteResQuick(string delta) { Run((resKind == "renown" ? "شهرة " : "نفوذ ") + delta, resKind + " " + Target + " " + delta, delta.StartsWith("-")); }
        public void ExecuteAttrAdd(string n) { Run("+" + n + " نقط صفات", "attr " + Target + " " + n, false); }
        public void ExecuteFocusAdd(string n) { Run("+" + n + " نقط تركيز", "focus " + Target + " " + n, false); }
        public void ExecuteKFormGo()
        {
            var k = SelKing; if (k == null) { ShowResult(false, "اختار المملكة الأول"); return; }
            if (kKind == "join") Run("دخّله مملكة " + k.Name, "kingdom " + Target + " " + k.Id, true); else Run("خلّيه تابع لـ " + k.Name, "vassal " + Target + " " + k.Id, true);
        }
        void AnnPreviewUpdate()
        {
            var t = (AnnounceText ?? "").Trim();
            AnnPreview = t.Length > 0 ? t : (at == "restart" ? "السيرفر هيعمل ريستارت بعد 10 دقايق. احفظوا أماكنكم وادخلوا مدينة." : "اكتب الإعلان وهيظهر هنا زي ما اللاعيبة هيشوفوه.");
        }
        public void ExecuteOwnKPrev() { CycleKing(-1); }
        public void ExecuteOwnKNext() { CycleKing(1); }
        void CycleKing(int d)
        {
            if (wkings.Count == 0) return;
            var i = wkings.FindIndex(k => k.Id == selKing); i = ((i < 0 ? 0 : i + d) % wkings.Count + wkings.Count) % wkings.Count;
            selKing = wkings[i].Id; RefreshKings(); RefreshForm();
        }
        public void ExecuteNotes() { form = "note"; NoteText = ""; RefreshForm(); }
        public void ExecuteSaveNote()
        {
            var t = (NoteText ?? "").Trim(); if (t.Length == 0) { ShowResult(false, "اكتب الملاحظة الأول"); return; }
            Run("ملاحظة", "note " + Target + " " + t, false); NoteText = ""; form = ""; RefreshForm();
        }

        // ================================================= world: settlements table + kingdoms
        string wGiveText = "ادّيله المستوطنة", kWarText = "", kOtherText = "", selKingName = "";
        bool kWarMode;
        [DataSourceProperty] public string WGiveText { get { return wGiveText; } set { S(ref wGiveText, value, "WGiveText"); } }
        [DataSourceProperty] public bool KWarMode { get { return kWarMode; } set { B(ref kWarMode, value, "KWarMode"); OnPropertyChanged("KNotWarMode"); } }
        [DataSourceProperty] public bool KNotWarMode { get { return !kWarMode; } }
        [DataSourceProperty] public string KWarText { get { return kWarText; } set { S(ref kWarText, value, "KWarText"); } }
        [DataSourceProperty] public string KOtherText { get { return kOtherText; } set { S(ref kOtherText, value, "KOtherText"); } }
        [DataSourceProperty] public string SelKingName { get { return selKingName; } set { S(ref selKingName, value, "SelKingName"); } }
        [DataSourceProperty] public string SelPlayerName { get { var p = Sel; return p == null ? "مفيش" : Hero(p); } }
        string kOther = "";

        void RefreshW14()
        {
            if (WRows == null) return;
            var q = (WorldSearch ?? "").Trim();
            var list = wsets.Where(x => (wType == "all" || x.Type == wType) && (q.Length == 0 || x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                                        || x.Owner.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || x.Kingdom.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            WRows.Clear();
            foreach (var x in list.Skip(wPage * WPage).Take(WPage))
            {
                var row = new AurVM(x.Id, x.Name, r => { selSet = r.Key; RefreshWorld(); })
                    .WithSub(TypeAr(x.Type)).WithNote(x.Type == "village" && (x.Bound ?? "").Length > 0 ? "↳ " + x.Bound : (x.Owner.Length > 0 ? x.Owner : "—")).WithTag(x.Kingdom.Length > 0 ? x.Kingdom : "—");
                row.IsSelected = x.Id == selSet; WRows.Add(row);
            }
            var s = SelSet; var p = Sel;
            WGiveText = s == null ? "اختار مستوطنة" : "ادّي «" + s.Name + "» لـ " + (p == null ? "اللاعب" : Hero(p));
            OnPropertyChanged("SelPlayerName");
        }

        const float KBarFull = 470f;
        void RefreshK14()
        {
            if (KRows == null) return;
            KRows.Clear();
            var live = LiveKingdoms14();
            var max = Math.Max(1, wkings.Count == 0 ? 1 : wkings.Max(k => k.Towns * 2 + k.Castles));
            foreach (var k in wkings.Skip(kPage * KPage).Take(KPage))
            {
                var wars = WarsOf(live, k.Id);
                var row = new AurVM(k.Id, k.Name, r => { selKing = r.Key; RefreshKings(); })
                    .WithSub("الحاكم: " + (k.Leader.Length > 0 ? k.Leader : "—") + " · " + k.Towns + " مدن · " + k.Castles + " قلاع · " + k.Clans + " عشيرة")
                    .WithTag(wars.Count == 0 ? "سلام" : "حرب مع " + wars.Count).WithNote(wars.Count == 0 ? "" : "حرب مع: " + string.Join("، ", wars.ToArray()))
                    .State(wars.Count == 0, false, wars.Count > 0).Bar(Math.Max(6f, KBarFull * (k.Towns * 2 + k.Castles) / (float)max));
                row.IsSelected = k.Id == selKing; KRows.Add(row);
            }
            var sk = SelKing; SelKingName = sk == null ? "اختار مملكة" : sk.Name;
            if (kOther == selKing) kOther = "";
            var o = wkings.FirstOrDefault(x => x.Id == kOther);
            KOtherText = o == null ? "اختار المملكة التانية" : o.Name;
            if (sk != null && o != null)
            {
                var a = live.FirstOrDefault(x => Sv(Pv(x, "StringId")) == sk.Id); var b = live.FirstOrDefault(x => Sv(Pv(x, "StringId")) == o.Id);
                KWarText = a == null || b == null ? "" : (AtWar14(a, b) ? "دلوقتي: حرب بين " + sk.Name + " و " + o.Name : "دلوقتي: سلام بين " + sk.Name + " و " + o.Name);
            }
            else KWarText = "";
        }
        static List<object> LiveKingdoms14()
        {
            var r = new List<object>();
            try { var ka = Pv(AccessTools.TypeByName("TaleWorlds.CampaignSystem.Kingdom"), "All") as IEnumerable; if (ka != null) foreach (var k in ka) if (!Bv(k, "IsEliminated")) r.Add(k); } catch { }
            return r;
        }
        static MethodInfo atWar14;
        static bool AtWar14(object a, object b)
        {
            try
            {
                if (atWar14 == null) atWar14 = AccessTools.TypeByName("TaleWorlds.CampaignSystem.FactionManager").GetMethod("IsAtWarAgainstFaction", BindingFlags.Static | BindingFlags.Public);
                var v = atWar14.Invoke(null, new[] { a, b }); return v is bool && (bool)v;
            }
            catch { return false; }
        }
        static List<string> WarsOf(List<object> live, string id)
        {
            var r = new List<string>(); var me = live.FirstOrDefault(x => Sv(Pv(x, "StringId")) == id); if (me == null) return r;
            foreach (var k in live) if (k != me && AtWar14(me, k)) r.Add(Sv(Pv(k, "Name")));
            return r;
        }
        public void ExecuteKWarOpen() { if (!NeedKing()) return; KWarMode = !KWarMode; if (KWarMode && kOther.Length == 0) CycleOther(1); RefreshK14(); }
        public void ExecuteKOtherPrev() { CycleOther(-1); }
        public void ExecuteKOtherNext() { CycleOther(1); }
        void CycleOther(int d)
        {
            var l = wkings.Where(k => k.Id != selKing).ToList(); if (l.Count == 0) return;
            var i = l.FindIndex(k => k.Id == kOther); i = ((i < 0 ? 0 : i + d) % l.Count + l.Count) % l.Count;
            kOther = l[i].Id; RefreshK14();
        }
        public void ExecuteKWar() { KWarPeace(true); }
        public void ExecuteKPeace() { KWarPeace(false); }
        void KWarPeace(bool war)
        {
            var a = SelKing; var b = wkings.FirstOrDefault(x => x.Id == kOther);
            if (a == null || b == null) { ShowResult(false, "اختار المملكتين الأول"); return; }
            Danger((war ? "إعلان حرب" : "سلام") + " — " + a.Name + " و " + b.Name, war ? "المملكتين هيبقوا في حرب. كل اللاعيبة هيشوفوا ده على الخريطة." : "المملكتين هيبقوا في سلام والحرب بينهم هتقف.", false,
                (r, h) => AdminClient.Do((war ? "kwar " : "kpeace ") + a.Id + " " + b.Id), true);
        }

        // ================================================= announcements
        string am = "banner", at = "now", annPreview = "";
        bool amChat, amBanner = true, amAdmins, atNow = true, at5, atHour, atRestart;
        [DataSourceProperty] public bool AMChat { get { return amChat; } set { B(ref amChat, value, "AMChat"); } }
        [DataSourceProperty] public bool AMBanner { get { return amBanner; } set { B(ref amBanner, value, "AMBanner"); } }
        [DataSourceProperty] public bool AMAdmins { get { return amAdmins; } set { B(ref amAdmins, value, "AMAdmins"); } }
        [DataSourceProperty] public bool ATNow { get { return atNow; } set { B(ref atNow, value, "ATNow"); } }
        [DataSourceProperty] public bool AT5 { get { return at5; } set { B(ref at5, value, "AT5"); } }
        [DataSourceProperty] public bool ATHour { get { return atHour; } set { B(ref atHour, value, "ATHour"); } }
        [DataSourceProperty] public bool ATRestart { get { return atRestart; } set { B(ref atRestart, value, "ATRestart"); } }
        [DataSourceProperty] public string AnnPreview { get { return annPreview; } set { S(ref annPreview, value, "AnnPreview"); } }
        [DataSourceProperty] public string AnnSendText { get { return at == "restart" ? "ابدأ عدّاد الريستارت" : at == "now" ? "ابعت الإعلان" : "جدول الإعلان"; } }
        bool hasNoAnn;
        [DataSourceProperty] public bool HasNoAnn { get { return hasNoAnn; } set { B(ref hasNoAnn, value, "HasNoAnn"); } }
        public void ExecuteAM(string m) { am = m; RefreshAnn(); }
        public void ExecuteAT(string t) { at = t; RefreshAnn(); }
        public void ExecuteAnnRefresh() { if (!AdminClient.Preview) { AdminClient.Send("!ui health"); AdminClient.Send("!ui log"); } }
        void RefreshAnn()
        {
            AMChat = am == "chat"; AMBanner = am == "banner"; AMAdmins = am == "admins";
            ATNow = at == "now"; AT5 = at == "5"; ATHour = at == "hour"; ATRestart = at == "restart";
            var t = (AnnounceText ?? "").Trim();
            AnnPreview = t.Length > 0 ? t : (at == "restart" ? "السيرفر هيعمل ريستارت بعد 10 دقايق. احفظوا أماكنكم وادخلوا مدينة." : "اكتب الإعلان وهيظهر هنا زي ما اللاعيبة هيشوفوه.");
            OnPropertyChanged("AnnSendText");
            if (AnnList == null) return;
            AnnList.Clear();
            foreach (var s in schedAll)
            {
                var every = Mj.N(s, "every", 0); var id = Mj.S(s, "id", "");
                var mode = Mj.S(s, "mode", "chat");
                AnnList.Add(new AurVM(id, Mj.S(s, "text", ""), null).WithTag("مجدول").WithTime(every > 0 ? "كل " + (every >= 60 && every % 60 == 0 ? (every / 60) + " ساعة" : every + " دقيقة") : "الساعة " + Hm(Mj.S(s, "next", "")))
                    .WithSub(Mj.S(s, "by", "") + " · " + (mode == "banner" ? "بانر" : mode == "admins" ? "إداريين" : "شات") + (every > 0 ? " · متكرر · الجاي " + Hm(Mj.S(s, "next", "")) : ""))
                    .State(true, false, false).WithA("الغي", r => Danger("إلغاء الإعلان المجدول", "الإعلان ده مش هيتبعت تاني.", false, (x, h) => { AdminClient.Do("unsched " + r.Key); Later(1.5, ExecuteAnnRefresh); })));
            }
            foreach (var l in logAll.Where(x => { var ac = Mj.S(x, "action", ""); return (ac == "chat:say" || ac == "chat:banner" || ac == "chat:adminsay" || ac == "sched") && Mj.B(x, "ok", false); }).Take(12))
            {
                var a = Mj.S(l, "action", ""); var line = Mj.S(l, "reason", "");
                string text, how;
                if (a == "sched") { text = Mj.S(l, "output", ""); how = line == "banner" ? "بانر" : line == "admins" ? "إداريين" : "شات"; }
                else { var sp = line.IndexOf(' '); text = sp < 0 ? "" : line.Substring(sp + 1); how = a == "chat:banner" ? "بانر" : a == "chat:adminsay" ? "إداريين" : "شات"; }
                AnnList.Add(new AurVM("", text, null).WithTag(how == "إداريين" ? "للإدارة" : "اتبعت").WithTime(Hm(Mj.S(l, "time", ""))).WithSub(Mj.S(l, "byName", "") + " · " + how).State(false, how == "إداريين", false));
            }
            HasNoAnn = AnnList.Count == 0;
        }
        public void ExecuteSendAnn()
        {
            var t = (AnnounceText ?? "").Trim().Replace("\n", " ");
            if (at == "restart")
            {
                Danger("عدّاد ريستارت", "السيرفر هيحذّر الكل ويقفل بعد 10 دقايق (بيحفظ الأول)." + (t.Length > 0 ? " وهيتبعت الإعلان كمان." : ""), false,
                    (r, h) => { if (t.Length > 0) AdminClient.Do((am == "banner" ? "banner " : "say ") + t); AdminClient.Do("restart 10"); }, true);
                return;
            }
            if (t.Length == 0) { ShowResult(false, "اكتب الإعلان الأول"); return; }
            if (at == "now") AdminClient.Do((am == "banner" ? "banner " : am == "admins" ? "adminsay " : "say ") + t);
            else AdminClient.Do("sched " + (at == "5" ? "5 0 " : "0 60 ") + am + " " + t);
            AnnounceText = ""; RefreshAnn();
            Later(1.5, ExecuteAnnRefresh);
        }

        // ================================================= bans
        string bansHeader = "", manualSteam = "";
        [DataSourceProperty] public string BansHeader { get { return bansHeader; } set { S(ref bansHeader, value, "BansHeader"); } }
        [DataSourceProperty] public string ManualSteam { get { return manualSteam; } set { S(ref manualSteam, value, "ManualSteam"); } }
        static string Mask(string id) { return id.Length >= 15 ? id.Substring(0, 7) + "••••" + id.Substring(id.Length - 4) : id; }
        void RefreshBans14(Dictionary<string, object> d)
        {
            BanRows.Clear(); int temp = 0, all = 0;
            foreach (var b in L(d, "bans").OfType<Dictionary<string, object>>().Reverse())
            {
                all++;
                var id = Mj.S(b, "controllerId", ""); var until = Mj.S(b, "until", ""); if (until.Length > 0) temp++;
                string left = "نهائي";
                DateTime u; if (until.Length > 0 && DateTime.TryParseExact(until, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out u))
                { var span = u - DateTime.Now; left = span.TotalMinutes <= 0 ? "خلص" : span.TotalHours < 24 ? "باقي " + Math.Max(1, (int)Math.Ceiling(span.TotalHours)) + " ساعة" : "باقي " + (int)Math.Ceiling(span.TotalDays) + " أيام"; }
                var name = Mj.S(b, "name", "").Length > 0 ? Mj.S(b, "name", "") : "—";
                BanRows.Add(new AurVM(id, name, null).WithSub(Mask(id)).WithNote(Mj.S(b, "reason", "").Length > 0 ? Mj.S(b, "reason", "") : "—").WithTag(Mj.S(b, "by", "")).WithTime(left)
                    .State(false, until.Length > 0, until.Length == 0)
                    .WithA("ارفع الحظر", r => Danger("فك الحظر — " + r.Title, "هيقدر يدخل السيرفر تاني.", false, (x, h) => { AdminClient.Do("unban " + r.Key); Later(1.2, () => AdminClient.Send("!ui bans")); })));
            }
            BansHeader = all + " حظر · " + temp + " مؤقت";
        }
        public void ExecuteBanId()
        {
            var id = (ManualSteam ?? "").Trim(); ulong tmp;
            if (id.Length < 15 || !ulong.TryParse(id, out tmp)) { ShowResult(false, "اكتب رقم Steam64 صحيح (17 رقم)"); return; }
            Danger("حظر برقم Steam64", "الرقم " + id + " مش هيقدر يدخل السيرفر" + (allPlayers.Any(p => Mj.S(p, "controllerId", "") == id) ? " وهيتطرد دلوقتي." : "."), false,
                (r, h) => { AdminClient.Do("banid " + id + " " + r); ManualSteam = ""; Later(1.2, () => AdminClient.Send("!ui bans")); }, true);
        }

        // ================================================= log
        string lf = "all"; bool lfAll = true, lfRes, lfKick, lfWorld, lfDenied;
        [DataSourceProperty] public bool LFAll { get { return lfAll; } set { B(ref lfAll, value, "LFAll"); } }
        [DataSourceProperty] public bool LFRes { get { return lfRes; } set { B(ref lfRes, value, "LFRes"); } }
        [DataSourceProperty] public bool LFKick { get { return lfKick; } set { B(ref lfKick, value, "LFKick"); } }
        [DataSourceProperty] public bool LFWorld { get { return lfWorld; } set { B(ref lfWorld, value, "LFWorld"); } }
        [DataSourceProperty] public bool LFDenied { get { return lfDenied; } set { B(ref lfDenied, value, "LFDenied"); } }
        public void ExecuteLF(string f) { lf = f; RefreshLog14(); }
        static readonly HashSet<string> ResCmds = new HashSet<string> { "gold", "renown", "influence", "skill", "skillreset", "attr", "focus", "troops", "troopsclear", "troopxp", "troopset", "itemset", "prisoners", "prisonersclear", "starter", "undo" };
        static readonly HashSet<string> KickCmds = new HashSet<string> { "kick", "ban", "tban", "banid", "unban", "warn", "mute", "unmute" };
        static readonly HashSet<string> WorldCmds = new HashSet<string> { "give", "take", "kingdom", "vassal", "leave", "kwar", "kpeace", "tp", "relations" };
        void LoadLog14(Dictionary<string, object> d)
        {
            logAll = L(d, "lines").OfType<Dictionary<string, object>>().ToList();
            RefreshLog14(); RefreshFeed(); RefreshAnn(); RefreshSel14Stats();
        }
        void RefreshSel14Stats() { if (Sel != null && Stats != null && Stats.Count > 0) RefreshSel14(); }
        void RefreshLog14()
        {
            LFAll = lf == "all"; LFRes = lf == "res"; LFKick = lf == "kick"; LFWorld = lf == "world"; LFDenied = lf == "denied";
            LogRows.Clear();
            foreach (var h in logAll)
            {
                var act = Mj.S(h, "action", ""); var nm = act.StartsWith("chat:") ? act.Substring(5) : act; var ok = Mj.B(h, "ok", false);
                if (lf == "res" && !ResCmds.Contains(nm)) continue;
                if (lf == "kick" && !KickCmds.Contains(nm) && act != "kick" && act != "ban") continue;
                if (lf == "world" && !WorldCmds.Contains(nm) && !act.StartsWith("leave-fix")) continue;
                if (lf == "denied" && ok && !act.StartsWith("denied") && !act.StartsWith("pin")) continue;
                LogRows.Add(new AurVM("", Mj.S(h, "byName", "").Length > 0 ? Mj.S(h, "byName", "") : "—", null).WithTime(Hm(Mj.S(h, "time", "")))
                    .WithSub(CmdAr(act, Mj.S(h, "reason", ""))).WithNote(Mj.S(h, "targetName", "").Length > 0 ? Mj.S(h, "targetName", "") : "—")
                    .WithTag(ok ? "✓ اتنفّذ" : act.StartsWith("denied") ? "✗ مرفوض" : "✗ فشل").State(ok, false, !ok));
                if (LogRows.Count >= 60) break;
            }
            HasNoLog = LogRows.Count == 0;
        }
        bool hasNoLog;
        [DataSourceProperty] public bool HasNoLog { get { return hasNoLog; } set { B(ref hasNoLog, value, "HasNoLog"); } }
        public void ExecuteLogRefresh() { if (!AdminClient.Preview) AdminClient.Send("!ui log"); }

        // ================================================= alerts (cheat detection)
        bool hasNoAlerts;
        [DataSourceProperty] public bool HasNoAlerts { get { return hasNoAlerts; } set { B(ref hasNoAlerts, value, "HasNoAlerts"); } }
        public void LoadAlerts(Dictionary<string, object> d)
        {
            alertsAll = L(d, "alerts").OfType<Dictionary<string, object>>().ToList();
            RuleRows.Clear();
            foreach (var r in L(d, "rules").OfType<Dictionary<string, object>>())
                RuleRows.Add(new AurVM("", Mj.S(r, "name", ""), null).WithSub(Mj.S(r, "limit", "")).WithTag(Mj.B(r, "on", false) ? "شغال" : "مقفول").State(Mj.B(r, "on", false), false, !Mj.B(r, "on", false)));
            RefreshAlerts(); RefreshFeed(); RefreshP14();
        }
        void RefreshAlerts()
        {
            AlertRows.Clear();
            foreach (var a in alertsAll.Where(x => !ignoredAlerts.Contains(AlertKey(x))))
            {
                var kind = Mj.S(a, "kind", ""); bool high = kind == "pin" || kind == "gold" || kind == "settlements" || kind == "ip";
                var tgt = Mj.S(a, "target", ""); var online = allPlayers.Any(p => Mj.S(p, "controllerId", "") == tgt);
                var row = new AurVM(AlertKey(a), Mj.S(a, "title", ""), null).WithTag(high ? "عالي" : "متوسط").WithTime(Hm(Mj.S(a, "time", "")))
                    .WithSub(Mj.S(a, "text", "")).WithNote(Mj.S(a, "targetName", "")).State(false, !high, high)
                    .WithC("تجاهل", r => { ignoredAlerts.Add(r.Key); RefreshAlerts(); RefreshFeed(); RefreshP14(); });
                var fix = Mj.S(a, "fix", "");
                if (fix.Length > 0 && (CanGold || CanRenown))
                    row.WithB("رجّع القيمة", r => Danger("رجّع القيمة", "القيمة هترجع زي ما كانت قبل التنبيه. تقدر تتراجع بعدها من «تراجع».", false, (x, h) => { AdminClient.Do(fix); ignoredAlerts.Add(r.Key); RefreshAlerts(); }, true));
                if (online) row.WithA("افتح اللاعب", r => { selCid = tgt; SetTab("players"); RefreshList(); RefreshSelected(); RefreshP14(); });
                AlertRows.Add(row);
                if (AlertRows.Count >= 40) break;
            }
            HasNoAlerts = AlertRows.Count == 0;
            var today = alertsAll.Count(x => Recent(Mj.S(x, "time", ""), 24) && !ignoredAlerts.Contains(AlertKey(x)));
            AlertBadge = today > 0 ? (today > 9 ? "9+" : today.ToString(CultureInfo.InvariantCulture)) : "";
        }
        public void ExecuteAlertsRefresh() { if (!AdminClient.Preview) AdminClient.Send("!ui alerts"); }

        // ================================================= server health
        string timeInfo = "", serverVer = "";
        bool alwaysTime = true;
        [DataSourceProperty] public string TimeInfo { get { return timeInfo; } set { S(ref timeInfo, value, "TimeInfo"); } }
        [DataSourceProperty] public bool AlwaysTimeOn { get { return alwaysTime; } set { B(ref alwaysTime, value, "AlwaysTimeOn"); OnPropertyChanged("AlwaysTimeOff"); } }
        [DataSourceProperty] public bool AlwaysTimeOff { get { return !alwaysTime; } }
        [DataSourceProperty] public string ServerVer { get { return serverVer; } set { S(ref serverVer, value, "ServerVer"); } }
        public void LoadHealth(Dictionary<string, object> d)
        {
            knownCount = (int)Mj.N(d, "known", 0);
            Health.Clear();
            var up = Mj.N(d, "uptimeMin", 0); var fm = Mj.N(d, "frameMs", 0); var al = (int)Mj.N(d, "alertsToday", 0);
            var date = Mj.S(d, "date", ""); var mode = Mj.S(d, "mode", "");
            var hl = new List<AurVM>();
            hl.Add(new AurVM("", "اللاعبين", null).WithValue(N(d, "online")).WithNote(knownCount + " مسجّل في السيرفر").State(true, false, false));
            hl.Add(new AurVM("", "زمن الفريم", null).WithValue(fm > 0 ? fm.ToString("0.0", CultureInfo.InvariantCulture) + " ms" : "—").WithNote(fm <= 0 ? "بيتقاس" : fm < 40 ? "السيرفر مرتاح" : fm < 100 ? "تقيل شوية" : "تقيل").State(fm > 0 && fm < 40, fm >= 40 && fm < 100, fm >= 100));
            var ls = Mj.S(d, "lastSave", ""); var lsm = Mj.N(d, "lastSaveMin", -1);
            hl.Add(new AurVM("", "آخر حفظ", null).WithValue(ls.Length > 0 ? ls : "—").WithNote(lsm < 0 ? "مش لاقي ملفات الحفظ" : "من " + Dur(lsm)).State(lsm >= 0 && lsm <= 15, lsm > 15, false));
            var stopped = mode.Length > 0 && mode.IndexOf("Play", StringComparison.OrdinalIgnoreCase) < 0;
            hl.Add(new AurVM("", "تاريخ الحملة", null).WithValue(date.Length > 0 ? date : "—").WithNote(stopped ? "الوقت واقف دلوقتي" : "الوقت شغال").State(!stopped, stopped, false));
            var cu = Mj.B(d, "catchUp", false);
            hl.Add(new AurVM("", "مزامنة الدخول", null).WithValue(cu ? "لاعب بيلحق" : "مفيش طابور").WithNote(cu ? "الوقت واقف لحد ما يخلص دخول" : "أي حد يدخل على طول").State(!cu, cu, false));
            hl.Add(new AurVM("", "تنبيهات النهارده", null).WithValue(al.ToString(CultureInfo.InvariantCulture)).WithNote(al == 0 ? "مفيش حاجة غريبة" : "راجعهم في التنبيهات").State(al == 0, al > 0, false));
            AddRtl(Health, hl, 3);
            AlwaysTimeOn = Mj.B(d, "alwaysTime", true);
            TimeInfo = AlwaysTimeOn ? "اللاعبين مايقدروش يوقفوه أو يغيروا سرعته. بيقف لوحده بس وقت دخول لاعب جديد لحد ما يلحق. (اتمنع " + N(d, "timeBlocked") + " طلب إيقاف · اتصلّح " + N(d, "timeFixes") + " مرة)"
                                    : "مقفول من الاستوديو: اللاعبين يقدروا يوقفوا الوقت ويسرّعوه زي Coop العادي.";
            ServerVer = "نظام الإدارة على السيرفر: إصدار " + N(d, "version") + "  ·  شغال من " + Dur(up);
            AdminRows.Clear();
            foreach (var a in L(d, "admins").OfType<Dictionary<string, object>>().OrderByDescending(x => Mj.B(x, "online", false)))
            {
                var lv = Mj.S(a, "level", "");
                AdminRows.Add(new AurVM("", Mj.S(a, "name", ""), null).WithSub((Mj.B(a, "online", false) ? "أونلاين · " : "أوفلاين · ") + N(a, "perms") + " صلاحية")
                    .WithTag(lv == "admin" ? "أدمن" : lv == "moderator" ? "مشرف" : "مراقب").State(Mj.B(a, "online", false), false, false));
            }
            schedAll = L(d, "schedules").OfType<Dictionary<string, object>>().ToList();
            RefreshAnn(); RefreshP14();
        }
        public void ExecuteSaveNow() { Danger("احفظ الحملة دلوقتي", "السيرفر هيعمل حفظ للحملة دلوقتي. ممكن يقف ثانية.", false, (r, h) => AdminClient.Do("save"), true); }
        public void ExecuteRestart10() { ExecuteRestart("10"); }
        public void ExecuteHealthRefresh() { if (!AdminClient.Preview) AdminClient.Send("!ui health"); }

        // ================================================= toast with undo + footer
        bool hasToast, toastOk = true, toastUndo; string toastText = ""; DateTime toastUntil = DateTime.MinValue;
        [DataSourceProperty] public bool HasToast { get { return hasToast; } set { B(ref hasToast, value, "HasToast"); } }
        [DataSourceProperty] public bool ToastOk { get { return toastOk; } set { B(ref toastOk, value, "ToastOk"); OnPropertyChanged("ToastBad"); } }
        [DataSourceProperty] public bool ToastBad { get { return !toastOk; } }
        [DataSourceProperty] public bool ToastUndo { get { return toastUndo; } set { B(ref toastUndo, value, "ToastUndo"); } }
        [DataSourceProperty] public string ToastText { get { return toastText; } set { S(ref toastText, value, "ToastText"); } }
        public void ShowResultU(bool ok, string text, bool canUndo)
        {
            ShowResult(ok, text);
            ToastUndo = canUndo && ok;
            if (ToastUndo) toastUntil = DateTime.UtcNow.AddSeconds(12);
        }
        void Toast14(bool ok, string text)
        {
            ToastText = Cut((text ?? "").Replace("\n", "  ·  "), 170); ToastOk = ok; ToastUndo = false; HasToast = true;
            toastUntil = DateTime.UtcNow.AddSeconds(ok ? 6 : 9);
            LastAction = "آخر أمر: " + Cut((text ?? "").Split('\n')[0], 90) + " · " + DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
        public void ExecuteUndo() { HasToast = false; AdminClient.Do("undo"); }
        public void ExecuteHideToast() { HasToast = false; }

        // ================================================= confirm with duration + reason
        string confirmTitle = "تأكيد", modalReason = "", durH = "24";
        bool hasDur, hasModalReason, d1h, d1d = true, d3d, d1w;
        [DataSourceProperty] public string ConfirmTitle { get { return confirmTitle; } set { S(ref confirmTitle, value, "ConfirmTitle"); } }
        [DataSourceProperty] public string ModalReason { get { return modalReason; } set { S(ref modalReason, value, "ModalReason"); } }
        [DataSourceProperty] public bool HasDur { get { return hasDur; } set { B(ref hasDur, value, "HasDur"); } }
        [DataSourceProperty] public bool HasModalReason { get { return hasModalReason; } set { B(ref hasModalReason, value, "HasModalReason"); } }
        [DataSourceProperty] public bool D1h { get { return d1h; } set { B(ref d1h, value, "D1h"); } }
        [DataSourceProperty] public bool D1d { get { return d1d; } set { B(ref d1d, value, "D1d"); } }
        [DataSourceProperty] public bool D3d { get { return d3d; } set { B(ref d3d, value, "D3d"); } }
        [DataSourceProperty] public bool D1w { get { return d1w; } set { B(ref d1w, value, "D1w"); } }
        public void ExecuteDur(string h) { durH = h; D1h = h == "1"; D1d = h == "24"; D3d = h == "72"; D1w = h == "168"; }
        // dangerous command: title, what will happen, optional duration chips, a reason box (shown to the player / kept in the log)
        void Danger(string title, string desc, bool timed, Action<string, string> run, bool noReason = false)
        {
            var p = Sel; var who = p == null ? "" : Hero(p);
            var reasonUsed = !noReason;
            Ask((who.Length > 0 && !noReason ? "الأمر ده هيتنفذ على " + who + " وهيتسجل باسمك في السجل. " : "") + desc, () => run((ModalReason ?? "").Trim(), durH));
            ConfirmTitle = title + (who.Length > 0 && !noReason ? " — " + who : "");
            HasDur = timed; HasModalReason = reasonUsed; ModalReason = ""; ExecuteDur("24");
        }

        // ================================================= Ctrl+K palette
        bool hasPalette; string paletteSearch = "";
        [DataSourceProperty] public bool HasPalette { get { return hasPalette; } set { B(ref hasPalette, value, "HasPalette"); } }
        [DataSourceProperty] public string PaletteSearch { get { return paletteSearch; } set { var o = paletteSearch; S(ref paletteSearch, value, "PaletteSearch"); if (o != paletteSearch) RefreshPalette(); } }
        public void ExecutePalette() { HasPalette = !HasPalette; if (HasPalette) { PaletteSearch = ""; RefreshPalette(); } }
        void RefreshPalette()
        {
            PaletteRows.Clear();
            var q = (PaletteSearch ?? "").Trim();
            var tabs = new[] { new[] { "players", "اللاعبين" }, new[] { "world", "الممالك والمدن" }, new[] { "announce", "الإعلانات" }, new[] { "bans", "المحظورين" }, new[] { "log", "السجل" }, new[] { "alerts", "التنبيهات" }, new[] { "server", "السيرفر" } };
            foreach (var t in tabs)
            {
                var tt = t[0];
                if ((tt == "server" && !CanServer) || (tt == "bans" && !CanBan) || (tt == "announce" && !CanAnnounce)) continue;
                if (q.Length > 0 && t[1].IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                PaletteRows.Add(new AurVM(tt, "افتح: " + t[1], r => { HasPalette = false; SetTab(r.Key); if (r.Key == "world") LoadWorld(); }).WithSub("صفحة").WithIcon("List"));
            }
            if (q.Length > 0)
                foreach (var p in allPlayers.Where(x => Hero(x).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || Mj.S(x, "platformName", "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).Take(4))
                    PaletteRows.Add(new AurVM(Mj.S(p, "controllerId", ""), "اختار: " + Hero(p), r => { HasPalette = false; selCid = r.Key; SetTab("players"); RefreshList(); RefreshSelected(); RefreshP14(); })
                        .WithSub("لاعب · " + (Mj.S(p, "clan", "").Length > 0 ? "عشيرة " + Mj.S(p, "clan", "") : "") + (Mj.S(p, "kingdom", "").Length > 0 ? " · " + Mj.S(p, "kingdom", "") : "")).WithIcon("Users"));
            var who = Sel == null ? "" : Hero(Sel);
            foreach (var a in AllActs().Where(x => x.Allowed))
            {
                if (q.Length > 0 && a.Label.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 && a.Desc.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var act = a; var catName = CatDefs.First(c => c[0] == act.Cat)[1];
                PaletteRows.Add(new AurVM(a.Key, a.Label + (who.Length > 0 ? " — " + who : ""), r => { HasPalette = false; SetTab("players"); cat = act.Cat; RefreshCats(); if (Sel == null) { ShowResult(false, "اختار لاعب الأول"); return; } act.Run(); })
                    .WithSub(catName + " · " + a.Desc).WithIcon(a.Icon).Flags(a.Danger, a.IsNew));
                if (PaletteRows.Count >= 9) break;
            }
        }

        // ================================================= keys + timers (called every frame by the menu)
        readonly List<KeyValuePair<DateTime, Action>> later14 = new List<KeyValuePair<DateTime, Action>>();
        void Later(double s, Action a) { later14.Add(new KeyValuePair<DateTime, Action>(DateTime.UtcNow.AddSeconds(s), a)); }
        public bool Frame14()   // true = close the menu
        {
            if (HasToast && DateTime.UtcNow >= toastUntil) HasToast = false;
            for (int i = later14.Count - 1; i >= 0; i--) if (later14[i].Key <= DateTime.UtcNow) { var a = later14[i].Value; later14.RemoveAt(i); try { a(); } catch (Exception e) { Log.W("AdminMenu later: " + e.Message); } }
            if (IsPinScreen) return Input.IsKeyReleased(InputKey.Escape);
            var ctrl = Input.IsKeyDown(InputKey.LeftControl) || Input.IsKeyDown(InputKey.RightControl);
            if (ctrl && Input.IsKeyPressed(InputKey.K)) ExecutePalette();
            if (Input.IsKeyReleased(InputKey.Escape))
            {
                if (HasPalette) { HasPalette = false; return false; }
                if (HasConfirm) { ExecuteConfirmNo(); return false; }
                if (form.Length > 0) { ExecuteFormBack(); return false; }
                if (KWarMode) { KWarMode = false; return false; }
                return true;
            }
            return false;
        }
    }

}

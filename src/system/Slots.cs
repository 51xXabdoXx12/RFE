// =====================================================================================
//  system/Slots.cs — شخصية واحدة لكل لاعب (30/11: نظام الشخصيتين اتشال)
//  الشخصية = رقم Steam بتاع اللاعب زي ما هو. أي دخول بـ"~2" (الخانة التانية القديمة) السيرفر بيرفضه.
//  السيرفر:  بوابة 4201 بتجاوب /slots?steam64= بملخص الشخصية.
//  اللاعب:   «العب» في اللانشر (أو زرار Join) بيفتح شاشة «شخصيتك» (GUI\Prefabs\AurSlots.xml): كارت واحد،
//            «ادخل العالم» لو الشخصية موجودة، أو «اعمل شخصية» (إنشاء الشخصية بتصميمنا) لو لسه مفيش.
// =====================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Aurelion.Core
{
    public static class Slots
    {
        public const string Suffix2 = "~2";
        // one character per player (30/11). The setter stays only so older code that reads admin-config.json still builds;
        // whatever it sets, the second slot stays off.
        public static int Max { get { return 1; } set { } }

        public static string ShortId(string cid)
        {
            if (cid == null) return null;
            return cid.EndsWith(Suffix2, StringComparison.Ordinal) ? cid.Substring(0, cid.Length - Suffix2.Length) : cid;
        }
        public static int SlotOf(string cid) { return cid != null && cid.EndsWith(Suffix2, StringComparison.Ordinal) ? 2 : 1; }

        // a dictionary keyed by this treats both slots of one player as the same key (admins, testers)
        public class SameIdComparer : IEqualityComparer<string>
        {
            public bool Equals(string a, string b) { return string.Equals(ShortId(a), ShortId(b), StringComparison.Ordinal); }
            public int GetHashCode(string s) { var k = ShortId(s); return k == null ? 0 : k.GetHashCode(); }
        }

        // ================================================================ server
        static Func<IEnumerable<string>> onlineIds;
        public static void InstallServer(Harmony h, Func<IEnumerable<string>> online)
        {
            onlineIds = online;
            try
            {
                var t = AccessTools.TypeByName("Coop.Core.Server.Connections.SteamBanList");
                var m = t == null ? null : AccessTools.Method(t, "IsBanned", new[] { typeof(string) });
                if (m == null) { Log.W("Slots: Coop join check not found, a second character can not be refused while the first is online"); return; }
                h.Patch(m, prefix: new HarmonyMethod(typeof(Slots), "JoinPrefix"));
                Log.W("Slots: ready (max " + Max + " characters per player)");
            }
            catch (Exception e) { Log.W("Slots: join check failed: " + (e.InnerException ?? e).Message); }
        }

        // Coop asks "is this player banned?" for every joiner, before it loads or creates the character.
        // Here: a ban on the Steam id covers both slots, slot 2 needs the feature on, and a slot is refused while the other is online.
        public static bool JoinPrefix(ref string controllerId, ref bool __result)
        {
            try
            {
                var full = controllerId;
                if (string.IsNullOrEmpty(full)) return true;
                var sid = ShortId(full);
                var tilde = sid.IndexOf('~');
                if (tilde >= 0) { __result = true; Log.W("Slots: refused unknown character slot " + full); return false; }
                if (full != sid && Max < 2) { __result = true; Log.W("Slots: refused " + full + " (second character is off)"); return false; }
                if (onlineIds != null)
                    foreach (var c in onlineIds())
                        if (c != null && c != full && ShortId(c) == sid)
                        {
                            __result = true;
                            Log.W("Slots: refused " + full + " because " + c + " (the same player) is online");
                            return false;
                        }
                controllerId = sid;   // the ban list itself is checked on the Steam id
                return true;
            }
            catch (Exception e) { Log.W("Slots: join check error: " + e.Message); return true; }
        }

        // /slots?steam64=… on the gateway: what each slot holds (from the server's own record of players)
        public static object Gateway(string steam64, Func<string, Dictionary<string, object>> knownOf, Func<string, bool> isOnline) { return Gateway(steam64, knownOf, isOnline, null); }
        // inWorldOf: 1 = the hero lives in the world the server runs now, 0 = it belonged to an earlier world, -1 = not known yet
        public static object Gateway(string steam64, Func<string, Dictionary<string, object>> knownOf, Func<string, bool> isOnline, Func<string, int> inWorldOf)
        {
            var r = new Dictionary<string, object>();
            r["max"] = Max;
            var list = new List<object>();
            if (!string.IsNullOrEmpty(steam64) && steam64.IndexOf('~') < 0)
                for (int s = 1; s <= Math.Max(1, Max); s++)
                {
                    var cid = s == 1 ? steam64 : steam64 + Suffix2;
                    var k = knownOf(cid);
                    var e = new Dictionary<string, object>();
                    e["slot"] = s; e["online"] = isOnline(cid);
                    bool named = k != null && Str(k, "heroName").Length > 0;
                    int here = inWorldOf == null ? -1 : inWorldOf(cid);
                    // a character from an earlier world (the server started a new campaign): the slot is free again, Coop would make a new hero anyway
                    if (named && here == 0) { e["exists"] = false; e["oldName"] = Str(k, "heroName"); list.Add(e); continue; }
                    e["exists"] = named;
                    if (k != null)
                        foreach (var f in new[] { "heroName", "culture", "cultureName", "level", "clan", "kingdom", "gold", "tier", "lastSeen", "renown", "troops" })
                        { object v; if (k.TryGetValue(f, out v) && v != null) e[f] = v; }
                    list.Add(e);
                }
            r["slots"] = list;
            return r;
        }
        static string Str(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }

        // ================================================================ player (client)
        static object provider;          // Coop's ControllerIdProvider (the id this game joins with)
        static string platformId;        // the Steam id as Coop read it
        static int chosen;               // 0 = not chosen yet, 1 / 2 = the slot for the next Join
        static bool joining;             // ActionConnect called by us after the choice
        static object connectVm;
        static object autoMod;           // Coop's mod when the launcher asked for an automatic join
        static bool autoAllow, autoAsked;
        public static string LastHost = "";
        public static int Chosen { get { return chosen; } }

        public static void InstallClient(Harmony h)
        {
            try
            {
                var pt = AccessTools.TypeByName("GameInterface.Services.Entity.ControllerIdProvider");
                var pm = pt == null ? null : AccessTools.Method(pt, "SetControllerAsPlatformId");
                var vt = AccessTools.TypeByName("GameInterface.Services.UI.CoopConnectMenuVM");
                var vm = vt == null ? null : AccessTools.Method(vt, "ActionConnect");
                if (pm == null || vm == null) { Log.W("Slots: Coop join not found, players join with one character"); return; }
                h.Patch(pm, postfix: new HarmonyMethod(typeof(Slots), "PlatformIdPostfix"));
                h.Patch(vm, prefix: new HarmonyMethod(typeof(Slots), "ConnectPrefix"));
                // "Play" in the launcher starts the game with /autoconnect: Coop joins by itself from the main menu,
                // so the choice is shown there first and Coop's own join waits for it
                var cm = AccessTools.TypeByName("Coop.CoopMod");
                var am = cm == null ? null : AccessTools.Method(cm, "TryAutoConnect");
                if (am != null) h.Patch(am, prefix: new HarmonyMethod(typeof(Slots), "AutoPrefix"));
                else Log.W("Slots: launcher auto-join not found, the choice shows only on the Join button");
                Log.W("Slots: character choice ready");
            }
            catch (Exception e) { Log.W("Slots: client hook failed: " + (e.InnerException ?? e).Message); }
        }

        public static void PlatformIdPostfix(object __instance)
        {
            try
            {
                provider = __instance;
                var id = Convert.ToString(Traverse.Create(__instance).Property("ControllerId").GetValue());
                platformId = ShortId(id);
                Apply();
            }
            catch (Exception e) { Log.W("Slots: id read failed: " + e.Message); }
        }

        static void Apply()
        {
            if (provider == null || string.IsNullOrEmpty(platformId)) return;
            var id = platformId;   // one character: always the Steam id itself
            var m = AccessTools.Method(provider.GetType(), "SetControllerId", new[] { typeof(string) });
            if (m != null) m.Invoke(provider, new object[] { id });
            else Traverse.Create(provider).Property("ControllerId").SetValue(id);
        }

        // Join pressed: first the character choice, then the real join with that slot
        public static bool ConnectPrefix(object __instance)
        {
            if (joining) return true;
            try
            {
                // Coop reads the Steam id again when the join starts (ValidateModuleState -> SetControllerAsPlatformId, patched above),
                // so here it is read from the same place only to ask the server what the two slots hold
                if (string.IsNullOrEmpty(platformId)) platformId = ShortId(SteamId());
                if (string.IsNullOrEmpty(platformId)) return true;   // no Steam id: plain join
                connectVm = __instance;
                var ip = Convert.ToString(Traverse.Create(__instance).Field("connectIP").GetValue()) ?? "";
                SlotsScreen.Open(platformId, HostOf(ip));
                return false;
            }
            catch (Exception e) { Log.W("Slots: choice screen failed, joining with the first character: " + e.Message); return true; }
        }

        static string SteamId()
        {
            try
            {
                var t = AccessTools.TypeByName("TaleWorlds.PlatformService.PlatformServices");
                var p = t == null ? null : t.GetProperty("UserId", BindingFlags.Public | BindingFlags.Static);
                return p == null ? null : Convert.ToString(p.GetValue(null, null));
            }
            catch { return null; }
        }

        static string HostOf(string address)
        {
            var a = (address ?? "").Trim();
            if (a.StartsWith("[")) { var e = a.IndexOf(']'); return e > 0 ? a.Substring(1, e - 1) : a; }
            var c = a.LastIndexOf(':');
            return c > 0 && a.IndexOf(':') == c ? a.Substring(0, c) : a;
        }

        public static bool AutoPrefix(object __instance)
        {
            try
            {
                if (autoAllow) return true;
                var tr = Traverse.Create(__instance);
                if (!tr.Field("isAutoConnect").GetValue<bool>() || tr.Field("_autoStarted").GetValue<bool>() || tr.Field("isServer").GetValue<bool>()) return true;
                var gsm = TaleWorlds.Core.GameStateManager.Current;
                if (gsm == null || !(gsm.ActiveState is TaleWorlds.MountAndBlade.InitialState)) return true;
                if (autoAsked) return false;   // the choice is on screen: Coop waits
                if (string.IsNullOrEmpty(platformId)) platformId = ShortId(SteamId());
                if (string.IsNullOrEmpty(platformId)) return true;
                var host = Convert.ToString(tr.Field("autoConnectConfiguration").Property("Address").GetValue());
                autoAsked = true; autoMod = __instance; connectVm = null;
                SlotsScreen.Open(platformId, HostOf(host));
                return false;
            }
            catch (Exception e)
            {
                // The chooser did not open. Let Coop's own auto-connect proceed on this and later frames.
                autoAllow = true; autoMod = null; menuReleased = true;
                Log.W("Slots: launcher join choice failed, joining with the first character: " + e.Message); return true;
            }
        }

        // ---- the game's main menu must not flash on the way in from the launcher's Play:
        // from the first frame of the main menu until the world loads, its buttons stay hidden (the choice / our loading cover the screen).
        // Shown again only when the player backs out of the choice, or a join fails and he is left on the menu.
        static int autoLaunch = -1; static bool menuReleased; static bool wasJoining; static DateTime menuSeen = DateTime.MinValue;
        static readonly List<TaleWorlds.Engine.GauntletUI.GauntletLayer> hiddenMenu = new List<TaleWorlds.Engine.GauntletUI.GauntletLayer>();
        public static bool AutoLaunch
        {
            get
            {
                if (autoLaunch < 0)
                {
                    autoLaunch = 0;
                    try { foreach (var a in Environment.GetCommandLineArgs()) if (string.Equals((a ?? "").Trim(), "/autoconnect", StringComparison.OrdinalIgnoreCase)) autoLaunch = 1; } catch { }
                }
                return autoLaunch == 1;
            }
        }
        // from the launcher's Play until the player is free on the main menu: our cover / loading screen stand in for the game's
        // the choice's hall was already on screen while the game finished loading: the choice opens without its entrance
        public static bool BootWaitShown;
        public static bool LaunchCover { get { return AutoLaunch && !menuReleased; } }
        public static void MenuGuard()
        {
            try
            {
                var top = ScreenManager.TopScreen;
                bool onMenu = top != null && top.GetType().Name == "GauntletInitialScreen" && TaleWorlds.CampaignSystem.Campaign.Current == null;
                if (wasJoining && !Joining && onMenu && !SlotsScreen.IsOpen) menuReleased = true;   // the join ended on the menu: let him use it
                wasJoining = Joining;
                if (onMenu && AutoLaunch && !menuReleased && !SlotsScreen.IsOpen && !Joining)
                {   // launcher start but nothing asked for the choice yet (Coop joins on its own): give it a moment, then show the menu
                    if (menuSeen == DateTime.MinValue) menuSeen = DateTime.UtcNow;
                    else if ((DateTime.UtcNow - menuSeen).TotalSeconds > 20) menuReleased = true;
                }
                else menuSeen = DateTime.MinValue;
                bool hide = onMenu && ((AutoLaunch && !menuReleased) || SlotsScreen.IsOpen || Joining);
                if (hide)
                {
                    foreach (var l in top.Layers)
                    {
                        var g = l as TaleWorlds.Engine.GauntletUI.GauntletLayer;
                        if (g == null || g.UIContext == null || g.UIContext.Root == null || !g.UIContext.Root.IsVisible) continue;
                        g.UIContext.Root.IsVisible = false; hiddenMenu.Add(g);
                    }
                }
                else if (hiddenMenu.Count > 0)
                {
                    foreach (var g in hiddenMenu) { try { if (g.UIContext != null && g.UIContext.Root != null) g.UIContext.Root.IsVisible = true; } catch { } }
                    hiddenMenu.Clear();
                }
            }
            catch (Exception e) { if (++guardErrors <= 2) Log.W("Slots: menu guard: " + e.Message); }
        }
        static int guardErrors;

        // the player closed the choice without picking: a launcher join is cancelled (he stays in the main menu)
        public static void Cancelled()
        {
            menuReleased = true;
            if (autoMod != null && !autoAllow)
            {
                try { Traverse.Create(autoMod).Field("_autoStarted").SetValue(true); } catch { }
                autoMod = null;
            }
        }

        // true from the moment a character is chosen until the player is back on the game's main menu: the loading screen
        // between them is ours; the one right after the TaleWorlds logo stays the game's
        public static bool Joining;
        public static bool ChooserOpen { get { return SlotsScreen.IsOpen; } }
        public static void Join(int slot)
        {
            Joining = true;
            try
            {
                chosen = 1;
                try { UiLoading.ResetProgress(); } catch { }
                Apply();
                Log.W("Slots: joining with character " + chosen);
                if (autoMod != null && connectVm == null) { autoAllow = true; autoMod = null; return; }   // Coop's own launcher join goes on next frame
                var vm = connectVm;
                if (vm == null) throw new InvalidOperationException("connect screen unavailable");
                var m = AccessTools.Method(vm.GetType(), "ActionConnect");
                if (m == null) throw new MissingMethodException("Coop ActionConnect");
                joining = true;
                m.Invoke(vm, null);
            }
            catch (Exception e)
            {
                Joining = false;
                Cancelled();
                Log.W("Slots: join failed; returned control to menu: " + (e.InnerException ?? e).Message);
            }
            finally { joining = false; }
        }
    }

    // ================================================================ the choice screen
    public class SlotsScreen : GlobalLayer
    {
        static SlotsScreen open;
        public static bool IsOpen { get { return open != null; } }
        readonly SlotsVM vm; GauntletLayer layer; object movie;
        SlotsScreen(SlotsVM vm) { this.vm = vm; }

        public static void Open(string steam64, string host)
        {
            if (open != null) return;
            AurelionSkin.EnsureSprite("aur_skin2", "aur_skin2_1.png");
            AurelionSkin.EnsureSprite("aur_bg_hall_dim", "aur_bg_hall_dim_1.png");
            AurelionSkin.EnsureSprite("aur_v5", "aur_v5_1.png");
            AurelionSkin.EnsureSprite("aur_cult5", "aur_cult5_1.png"); AurelionSkin.EnsureSprite("aur_cult6", "aur_cult6_1.png");
            AurelionSkin.EnsureSprite("aur_v6", "aur_v6_1.png"); AurelionSkin.EnsureSprite("aur_v6b", "aur_v6b_1.png");
            for (int k = 1; k <= 2; k++) if (HeroCard.HasPicture(k)) HeroCard.PicReady[k] = AurelionSkin.EnsureSprite("aur_hero" + k, HeroCard.PicForEngine(k));
            var vm = new SlotsVM();
            var s = new SlotsScreen(vm);
            open = s; // publish before acquiring input so Close can undo a partially opened screen
            try
            {
                s.layer = new GauntletLayer("AurelionSlots", 4000, false);
                s.movie = s.layer.LoadMovie(UiMotion.Movie("AurSlots"), vm);
                s.layer.InputRestrictions.SetInputRestrictions(true);
                s.Layer = s.layer;
                ScreenManager.AddGlobalLayer(s, true);
                s.layer.IsFocusLayer = true; ScreenManager.TrySetFocus(s.layer);
                Slots.LastHost = host ?? "";
                vm.Load(steam64, host);
            }
            catch { Close(); throw; }
        }

        DateTime leavingAt = DateTime.MinValue;
        public static void Tick()
        {
            Slots.MenuGuard();
            if (open == null) return;
            try
            {
                open.vm.Tick();
                if (open.leavingAt != DateTime.MinValue)
                {   // the join is on its way: this screen stays until the loading screen (or the world) is up, so the menu never shows between them
                    bool loading = false; try { loading = TaleWorlds.Engine.LoadingWindow.IsLoadingWindowActive; } catch { }
                    if (loading || TaleWorlds.CampaignSystem.Campaign.Current != null || (DateTime.UtcNow - open.leavingAt).TotalSeconds > 12) Close();
                    return;
                }
                if (open.vm.Done != 0)
                {
                    var d = open.vm.Done;
                    if (d > 0) { open.leavingAt = DateTime.UtcNow; open.vm.EnterText = UiText.L("Entering the realm", "داخلين العالم"); open.vm.Entering = true; Slots.Join(d); if (!Slots.Joining) Close(); }
                    else { Close(); Slots.Cancelled(); }
                }
                else if (TaleWorlds.InputSystem.Input.IsKeyReleased(TaleWorlds.InputSystem.InputKey.Escape)) { Close(); Slots.Cancelled(); }
            }
            catch (Exception e) { Log.W("Slots screen: " + e.Message + " (joining with the first character)"); Close(); Slots.Join(1); }   // never leave a launcher join waiting
        }

        static void Close()
        {
            var s = open; open = null; if (s == null) return;
            if (s.layer == null) { try { s.vm.OnFinalize(); } catch { } return; }
            try { s.layer.InputRestrictions.ResetInputRestrictions(); } catch { }
            try { s.layer.IsFocusLayer = false; ScreenManager.TryLoseFocus(s.layer); } catch { }
            try { if (s.movie != null) s.layer.ReleaseMovie((GauntletMovieIdentifier)s.movie); } catch { }
            try { AurLayers.Remove(s); } catch (Exception e) { Log.W("Slots screen close: " + e.Message); }
            try { s.vm.OnFinalize(); } catch { }
        }
    }

    // one ember of the screen's slow rising sparks
    public class EmberVM : ViewModel
    {
        float x, y, a, sz;
        public float BaseX, Speed, Drift, Phase, MaxA;
        [DataSourceProperty] public float X { get { return x; } set { if (value != x) { x = value; OnPropertyChangedWithValue(value, "X"); } } }
        [DataSourceProperty] public float Y { get { return y; } set { if (value != y) { y = value; OnPropertyChangedWithValue(value, "Y"); } } }
        [DataSourceProperty] public float A { get { return a; } set { if (value != a) { a = value; OnPropertyChangedWithValue(value, "A"); } } }
        [DataSourceProperty] public float S { get { return sz; } set { if (value != sz) { sz = value; OnPropertyChangedWithValue(value, "S"); } } }
    }

    public class PipVM : ViewModel
    {
        bool on; public PipVM(bool v) { on = v; }
        [DataSourceProperty] public bool On { get { return on; } set { if (value != on) { on = value; OnPropertyChangedWithValue(value, "On"); } } }
        [DataSourceProperty] public bool Off { get { return !on; } }
    }
    // one of the hero's best skills, drawn like the game's own skill card (icon strip offset picks the icon)
    public class SkillTileVM : ViewModel
    {
        public string Name { get; set; }
        [DataSourceProperty] public string SkillName { get { return Name; } }
        [DataSourceProperty] public string Value { get; set; }
        [DataSourceProperty] public float IconX { get; set; }
        [DataSourceProperty] public float IconX52 { get { return IconX / 44f * 52f; } }
        // v6 card: a 96 px bar, full at skill 300
        [DataSourceProperty] public float BarW { get { int v; int.TryParse(Value ?? "0", out v); return Math.Max(4f, Math.Min(96f, 96f * v / 300f)); } }
        [DataSourceProperty] public bool F1 { get; set; }
        [DataSourceProperty] public bool F2 { get; set; }
        [DataSourceProperty] public bool F3 { get; set; }
        [DataSourceProperty] public bool F4 { get; set; }
        [DataSourceProperty] public bool F5 { get; set; }
        [DataSourceProperty] public bool N1 { get { return !F1; } }
        [DataSourceProperty] public bool N2 { get { return !F2; } }
        [DataSourceProperty] public bool N3 { get { return !F3; } }
        [DataSourceProperty] public bool N4 { get { return !F4; } }
        [DataSourceProperty] public bool N5 { get { return !F5; } }
    }

    public class SlotCardVM : ViewModel
    {
        string name = "", line = "", kingdom = "", rank = "", gold = "", seen = "", art = "", empty = "", emptySub = "", action = "", kingdomL = "", rankL = "", goldL = "", seenL = "", badge = "", status = "", numeral = "", busyText = "";
        string shortLine = "", renownSub = "", ageShow = "—";
        string troops = "", renown = "", place = "", troopsL = "", renownL = "", placeL = "", tierText = "", stageNote = "", skillsTitle = "", noSkills = "", smallAction = "";
        bool filled, isEmpty, canEnter = true, busy, knownArt, unknownArt, big, pic1, pic2, hasSkills, ar;
        float alpha, y = 46, shineX = -400, flash, blink = 1, picW = 680, picH = 740, w = 390;
        public int Slot, Index;
        public Action<SlotCardVM> OnPick, OnSelect;
        public SlotCardVM(int slot) { Slot = slot; ar = UiText.Arabic; }
        public void ExecutePick() { if (canEnter && OnPick != null) OnPick(this); }
        // the small card: an empty slot starts a new lineage, a filled one comes to the front
        public void ExecuteCard() { if (isEmpty) ExecutePick(); else if (OnSelect != null) OnSelect(this); }
        void S(ref string f, string v, string n) { v = v ?? ""; if (v != f) { f = v; OnPropertyChangedWithValue(v, n); } }
        void B(ref bool f, bool v, string n) { if (v != f) { f = v; OnPropertyChangedWithValue(v, n); } }
        void F(ref float f, float v, string n) { if (Math.Abs(v - f) > 0.0005f) { f = v; OnPropertyChangedWithValue(v, n); } }
        [DataSourceProperty] public string Name { get { return name; } set { S(ref name, value, "Name"); } }
        [DataSourceProperty] public string Line { get { return line; } set { S(ref line, value, "Line"); } }
        [DataSourceProperty] public string Kingdom { get { return kingdom; } set { S(ref kingdom, value, "Kingdom"); } }
        [DataSourceProperty] public string Rank { get { return rank; } set { S(ref rank, value, "Rank"); } }
        [DataSourceProperty] public string Gold { get { return gold; } set { S(ref gold, value, "Gold"); } }
        [DataSourceProperty] public string Seen { get { return seen; } set { S(ref seen, value, "Seen"); } }
        [DataSourceProperty] public string Troops { get { return troops; } set { S(ref troops, value, "Troops"); } }
        [DataSourceProperty] public string Renown { get { return renown; } set { S(ref renown, value, "Renown"); } }
        [DataSourceProperty] public string Place { get { return place; } set { S(ref place, value, "Place"); } }
        [DataSourceProperty] public string KingdomL { get { return kingdomL; } set { S(ref kingdomL, value, "KingdomL"); } }
        [DataSourceProperty] public string RankL { get { return rankL; } set { S(ref rankL, value, "RankL"); } }
        [DataSourceProperty] public string GoldL { get { return goldL; } set { S(ref goldL, value, "GoldL"); } }
        [DataSourceProperty] public string SeenL { get { return seenL; } set { S(ref seenL, value, "SeenL"); } }
        [DataSourceProperty] public string TroopsL { get { return troopsL; } set { S(ref troopsL, value, "TroopsL"); } }
        [DataSourceProperty] public string RenownL { get { return renownL; } set { S(ref renownL, value, "RenownL"); } }
        [DataSourceProperty] public string PlaceL { get { return placeL; } set { S(ref placeL, value, "PlaceL"); } }
        [DataSourceProperty] public string TierText { get { return tierText; } set { S(ref tierText, value, "TierText"); } }
        [DataSourceProperty] public string StageNote { get { return stageNote; } set { S(ref stageNote, value, "StageNote"); } }
        [DataSourceProperty] public string SkillsTitle { get { return skillsTitle; } set { S(ref skillsTitle, value, "SkillsTitle"); } }
        [DataSourceProperty] public string NoSkillsText { get { return noSkills; } set { S(ref noSkills, value, "NoSkillsText"); } }
        [DataSourceProperty] public string SmallAction { get { return smallAction; } set { S(ref smallAction, value, "SmallAction"); } }
        [DataSourceProperty] public string CultureId { get { return art; } set { S(ref art, value, "CultureId"); } }
        [DataSourceProperty] public string Badge { get { return badge; } set { S(ref badge, value, "Badge"); } }
        [DataSourceProperty] public string Numeral { get { return numeral; } set { S(ref numeral, value, "Numeral"); } }
        [DataSourceProperty] public string Status { get { return status; } set { S(ref status, value, "Status"); } }
        [DataSourceProperty] public string BusyText { get { return busyText; } set { S(ref busyText, value, "BusyText"); } }
        [DataSourceProperty] public string EmptyTitle { get { return empty; } set { S(ref empty, value, "EmptyTitle"); } }
        [DataSourceProperty] public string EmptySub { get { return emptySub; } set { S(ref emptySub, value, "EmptySub"); } }
        [DataSourceProperty] public string ActionText { get { return action; } set { S(ref action, value, "ActionText"); } }
        [DataSourceProperty] public bool IsFilled { get { return filled; } set { B(ref filled, value, "IsFilled"); } }
        [DataSourceProperty] public bool IsEmpty { get { return isEmpty; } set { B(ref isEmpty, value, "IsEmpty"); } }
        [DataSourceProperty] public bool KnownArt { get { return knownArt; } set { B(ref knownArt, value, "KnownArt"); OnPropertyChanged("ArtNoPic"); OnPropertyChanged("SealNoPic"); } }
        [DataSourceProperty] public bool UnknownArt { get { return unknownArt; } set { B(ref unknownArt, value, "UnknownArt"); } }
        [DataSourceProperty] public bool CanEnter { get { return canEnter; } set { B(ref canEnter, value, "CanEnter"); } }
        [DataSourceProperty] public bool IsBusy { get { return busy; } set { B(ref busy, value, "IsBusy"); } }
        [DataSourceProperty] public bool IsBig { get { return big; } set { if (value != big) { big = value; OnPropertyChangedWithValue(value, "IsBig"); OnPropertyChangedWithValue(!value, "IsSmall"); OnPropertyChanged("SmallFilled"); OnPropertyChanged("SmallEmpty"); } } }
        [DataSourceProperty] public bool IsSmall { get { return !big; } }
        [DataSourceProperty] public bool SmallFilled { get { return !big && filled; } }
        [DataSourceProperty] public bool SmallEmpty { get { return !big && isEmpty; } }
        [DataSourceProperty] public bool Pic1 { get { return pic1; } set { B(ref pic1, value, "Pic1"); OnPropertyChanged("NoPic"); OnPropertyChanged("ArtNoPic"); OnPropertyChanged("SealNoPic"); } }
        [DataSourceProperty] public bool Pic2 { get { return pic2; } set { B(ref pic2, value, "Pic2"); OnPropertyChanged("NoPic"); OnPropertyChanged("ArtNoPic"); OnPropertyChanged("SealNoPic"); } }
        [DataSourceProperty] public bool NoPic { get { return !pic1 && !pic2; } }
        [DataSourceProperty] public bool ArtNoPic { get { return !pic1 && !pic2 && knownArt; } }
        [DataSourceProperty] public bool HasSkills { get { return hasSkills; } set { B(ref hasSkills, value, "HasSkills"); OnPropertyChanged("NoSkills"); } }
        [DataSourceProperty] public bool NoSkills { get { return !hasSkills; } }
        [DataSourceProperty] public bool IsAr { get { return ar; } }
        [DataSourceProperty] public bool IsEn { get { return !ar; } }
        [DataSourceProperty] public float PicW { get { return picW; } set { F(ref picW, value, "PicW"); } }
        [DataSourceProperty] public float PicH { get { return picH; } set { F(ref picH, value, "PicH"); } }
        [DataSourceProperty] public float W { get { return w; } set { F(ref w, value, "W"); } }
        [DataSourceProperty] public float Alpha { get { return alpha; } set { F(ref alpha, value, "Alpha"); } }
        [DataSourceProperty] public float Y { get { return y; } set { F(ref y, value, "Y"); } }
        [DataSourceProperty] public float ShineX { get { return shineX; } set { F(ref shineX, value, "ShineX"); } }
        [DataSourceProperty] public float Flash { get { return flash; } set { F(ref flash, value, "Flash"); } }
        [DataSourceProperty] public float Blink { get { return blink; } set { F(ref blink, value, "Blink"); } }
        string tierNum = "", lvL = "", lv = "", ageL = "", ageV = "", away = ""; float plusA = 1, plusS = 88;
        [DataSourceProperty] public string TierNum { get { return tierNum; } set { S(ref tierNum, value, "TierNum"); } }
        [DataSourceProperty] public string LvL { get { return lvL; } set { S(ref lvL, value, "LvL"); } }
        [DataSourceProperty] public string Lv { get { return lv; } set { S(ref lv, value, "Lv"); OnPropertyChanged("HasLv"); } }
        [DataSourceProperty] public string AgeL { get { return ageL; } set { S(ref ageL, value, "AgeL"); } }
        [DataSourceProperty] public string AgeV { get { return ageV; } set { S(ref ageV, value, "AgeV"); OnPropertyChanged("HasAge"); } }
        [DataSourceProperty] public bool HasLv { get { return lv.Length > 0; } }
        [DataSourceProperty] public bool HasAge { get { return ageV.Length > 0; } }
        // v6 (20/11): the slot tile's second line, the tier under renown, the age tile, and the seal when there is no picture at all
        [DataSourceProperty] public string Short { get { return shortLine; } set { S(ref shortLine, value, "Short"); } }
        [DataSourceProperty] public string RenownSub { get { return renownSub; } set { S(ref renownSub, value, "RenownSub"); } }
        [DataSourceProperty] public string AgeShow { get { return ageShow; } set { S(ref ageShow, value, "AgeShow"); } }
        [DataSourceProperty] public bool SealNoPic { get { return !pic1 && !pic2 && !knownArt; } }
        [DataSourceProperty] public string Away { get { return away; } set { S(ref away, value, "Away"); OnPropertyChanged("HasAway"); } }
        [DataSourceProperty] public bool HasAway { get { return away.Length > 0; } }
        [DataSourceProperty] public float PlusA { get { return plusA; } set { F(ref plusA, value, "PlusA"); } }
        [DataSourceProperty] public float PlusS { get { return plusS; } set { F(ref plusS, value, "PlusS"); } }
        public MBBindingList<PipVM> pips = new MBBindingList<PipVM>();
        public MBBindingList<SkillTileVM> skills = new MBBindingList<SkillTileVM>();
        [DataSourceProperty] public MBBindingList<PipVM> Pips { get { return pips; } }
        [DataSourceProperty] public MBBindingList<SkillTileVM> Skills { get { return skills; } }
    }

    // "مجلس النسب": the character choice. Everything that moves is driven from Tick (one call per frame):
    // the header settles, the cards rise one after the other, a slow light sweeps across each portrait,
    // embers drift up through the hall, and a pick flashes the card's seal before the join goes on.
    public class SlotsVM : ViewModel
    {
        string title = "", sub = "", back = "", foot = "", loading = "", loadingBase = "", kicker = "", liveText = "";
        bool isLoading = true, hasLive, noFront; string hint = "";
        float headA, headY = -16, bgX, bgY, pulse, spotA = 1, blink = 1;
        MBBindingList<SlotCardVM> cards = new MBBindingList<SlotCardVM>();
        MBBindingList<EmberVM> embers = new MBBindingList<EmberVM>();
        public int Done;    // >0: join with that slot, <0: closed
        volatile string reply; volatile bool replied; volatile string live;
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        double last, cardsAt = -1, pickAt = -1; SlotCardVM picked;
        // switching cards: both fade out (0.16 s), the layout changes while nothing shows, then both come back in (no jump)
        SlotCardVM switchTo; double switchAt = -1;
        readonly Random rnd = new Random();

        void Fs(ref float f, float v, string n) { if (Math.Abs(v - f) > 0.0005f) { f = v; OnPropertyChangedWithValue(v, n); } }
        void Ss(ref string f, string v, string n) { v = v ?? ""; if (v != f) { f = v; OnPropertyChangedWithValue(v, n); } }
        [DataSourceProperty] public string Title { get { return title; } set { Ss(ref title, value, "Title"); } }
        [DataSourceProperty] public string Sub { get { return sub; } set { Ss(ref sub, value, "Sub"); } }
        [DataSourceProperty] public string Kicker { get { return kicker; } set { Ss(ref kicker, value, "Kicker"); } }
        [DataSourceProperty] public string BackText { get { return back; } set { Ss(ref back, value, "BackText"); } }
        [DataSourceProperty] public string Foot { get { return foot; } set { Ss(ref foot, value, "Foot"); } }
        [DataSourceProperty] public string LoadingText { get { return loading; } set { Ss(ref loading, value, "LoadingText"); } }
        [DataSourceProperty] public string LiveText { get { return liveText; } set { Ss(ref liveText, value, "LiveText"); } }
        [DataSourceProperty] public bool HasLive { get { return hasLive; } set { if (value != hasLive) { hasLive = value; OnPropertyChangedWithValue(value, "HasLive"); } } }
        [DataSourceProperty] public bool IsLoading { get { return isLoading; } set { if (value != isLoading) { isLoading = value; OnPropertyChangedWithValue(value, "IsLoading"); } } }
        bool entering; float cometX, cometY, enterA; string enterText = "";
        [DataSourceProperty] public bool NoFront { get { return noFront; } set { if (value != noFront) { noFront = value; OnPropertyChangedWithValue(value, "NoFront"); } } }
        [DataSourceProperty] public string Hint { get { return hint; } set { Ss(ref hint, value, "Hint"); } }
        [DataSourceProperty] public bool Entering { get { return entering; } set { if (value != entering) { entering = value; OnPropertyChangedWithValue(value, "Entering"); } } }
        [DataSourceProperty] public string EnterText { get { return enterText; } set { Ss(ref enterText, value, "EnterText"); } }
        [DataSourceProperty] public float CometX { get { return cometX; } set { Fs(ref cometX, value, "CometX"); } }
        [DataSourceProperty] public float CometY { get { return cometY; } set { Fs(ref cometY, value, "CometY"); } }
        [DataSourceProperty] public float EnterA { get { return enterA; } set { Fs(ref enterA, value, "EnterA"); } }
        double enterAt = -1; readonly double head0 = Slots.BootWaitShown ? 6.0 : 0.0;
        float bgW = 2038.4f, bgH = 1164.8f, sealA, sealS = 42, sealR = -40, titleA, titleY = 22, subA, subY = 22, ringR; string footA = "", footB = ""; bool footPlain;
        [DataSourceProperty] public float BgW { get { return bgW; } set { Fs(ref bgW, value, "BgW"); } }
        [DataSourceProperty] public float BgH { get { return bgH; } set { Fs(ref bgH, value, "BgH"); } }
        [DataSourceProperty] public float SealA { get { return sealA; } set { Fs(ref sealA, value, "SealA"); } }
        [DataSourceProperty] public float SealS { get { return sealS; } set { Fs(ref sealS, value, "SealS"); } }
        [DataSourceProperty] public float SealR { get { return sealR; } set { Fs(ref sealR, value, "SealR"); } }
        [DataSourceProperty] public float TitleA { get { return titleA; } set { Fs(ref titleA, value, "TitleA"); } }
        [DataSourceProperty] public float TitleY { get { return titleY; } set { Fs(ref titleY, value, "TitleY"); } }
        [DataSourceProperty] public float SubA { get { return subA; } set { Fs(ref subA, value, "SubA"); } }
        [DataSourceProperty] public float SubY { get { return subY; } set { Fs(ref subY, value, "SubY"); } }
        [DataSourceProperty] public float RingR { get { return ringR; } set { Fs(ref ringR, value, "RingR"); } }
        [DataSourceProperty] public string FootA { get { return footA; } set { Ss(ref footA, value, "FootA"); } }
        [DataSourceProperty] public string FootB { get { return footB; } set { Ss(ref footB, value, "FootB"); } }
        [DataSourceProperty] public bool FootPlain { get { return footPlain; } set { if (value != footPlain) { footPlain = value; OnPropertyChangedWithValue(value, "FootPlain"); OnPropertyChanged("FootAr"); OnPropertyChanged("FootEn"); } } }
        // the reading language, for parts of the choice that are not inside a card (the players chip)
        [DataSourceProperty] public bool LangAr { get { return UiText.Arabic; } }
        [DataSourceProperty] public bool LangEn { get { return !UiText.Arabic; } }
        [DataSourceProperty] public bool FootAr { get { return !footPlain && UiText.Arabic; } }
        [DataSourceProperty] public bool FootEn { get { return !footPlain && !UiText.Arabic; } }
        [DataSourceProperty] public float HeadA { get { return headA; } set { Fs(ref headA, value, "HeadA"); } }
        [DataSourceProperty] public float HeadY { get { return headY; } set { Fs(ref headY, value, "HeadY"); } }
        [DataSourceProperty] public float BgX { get { return bgX; } set { Fs(ref bgX, value, "BgX"); } }
        [DataSourceProperty] public float BgY { get { return bgY; } set { Fs(ref bgY, value, "BgY"); } }
        [DataSourceProperty] public float Pulse { get { return pulse; } set { Fs(ref pulse, value, "Pulse"); } }
        [DataSourceProperty] public float SpotA { get { return spotA; } set { Fs(ref spotA, value, "SpotA"); } }
        [DataSourceProperty] public float Blink { get { return blink; } set { Fs(ref blink, value, "Blink"); } }
        [DataSourceProperty] public MBBindingList<SlotCardVM> Cards { get { return cards; } set { if (value != cards) { cards = value; OnPropertyChangedWithValue(value, "Cards"); } } }
        [DataSourceProperty] public MBBindingList<EmberVM> Embers { get { return embers; } set { if (value != embers) { embers = value; OnPropertyChangedWithValue(value, "Embers"); } } }
        public void ExecuteBack() { if (picked == null) Done = -1; }

        public void Load(string steam64, string host)
        {
            Title = UiText.L("Choose your character", "اختار شخصيتك");
            Sub = UiText.L("Your hero in the realm of Aurelion.", "بطلك في مملكة أوريليون.");
            Kicker = "AURELION  ·  BANNERLORD ONLINE";
            BackText = UiText.L("Back", "رجوع");
            Foot = UiText.L("Your choice applies to this join  ·  Esc to go back", "اختيارك بيتطبق على الدخول ده  ·  Esc للرجوع");
            FootA = UiText.L("Your choice applies to this join  ·", "اختيارك بيتطبق على الدخول ده  ·"); FootB = UiText.L("to go back", "للرجوع");
            loadingBase = UiText.L("Reading your character from the server", "بنقرا شخصيتك من السيرفر");
            LoadingText = loadingBase;
            var list = new MBBindingList<EmberVM>();
            for (int i = 0; i < EmbL.Length; i++) { var e = new EmberVM(); e.S = 24f * EmbS[i] / 5f; e.A = 0; list.Add(e); }
            Embers = list;
            Get("http://" + host + ":4201/slots?steam64=" + Uri.EscapeDataString(steam64), r => { reply = r; replied = true; });
            Get("http://" + host + ":4201/status", r =>
            {
                try
                {
                    var d = r == null ? null : Mj.Parse(r) as Dictionary<string, object>;
                    var n = (int)Mj.N(d, "players", -1);
                    if (n >= 0) live = UiText.L(n == 0 ? "The realm is quiet right now" : n + (n == 1 ? " player" : " players") + " in the realm now",
                        n == 0 ? "المملكة هادية دلوقتي" : n == 1 ? "لاعب واحد في المملكة دلوقتي" : n == 2 ? "لاعبين في المملكة دلوقتي" : n + (n <= 10 ? " لاعبين" : " لاعب") + " في المملكة دلوقتي");
                }
                catch { }
            });
        }

        static void Get(string url, Action<string> done)
        {
            var th = new Thread(() =>
            {
                string r = null;
                try
                {
                    var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                    req.Timeout = 4000; req.ReadWriteTimeout = 4000;
                    using (var resp = req.GetResponse())
                    using (var sr = new System.IO.StreamReader(resp.GetResponseStream(), System.Text.Encoding.UTF8)) r = sr.ReadToEnd();
                }
                catch { r = null; }
                try { done(r); } catch { }
            });
            th.IsBackground = true; th.Start();
        }

        void Respawn(EmberVM e, bool anywhere)
        {
            e.BaseX = (float)(rnd.NextDouble() * 2000 - 40);
            e.Y = anywhere ? (float)(rnd.NextDouble() * 1100) : 1100 + (float)(rnd.NextDouble() * 120);
            e.Speed = 14 + (float)(rnd.NextDouble() * 30);
            e.Drift = 8 + (float)(rnd.NextDouble() * 26);
            e.Phase = (float)(rnd.NextDouble() * 6.28);
            e.MaxA = 0.18f + (float)(rnd.NextDouble() * 0.42);
            e.S = 5 + (float)(rnd.NextDouble() * 11);
        }

        static readonly float[] EmbL = { 863, 348, 1239, 343, 1358, 1381, 295, 495, 411, 399 }, EmbS = { 3, 3, 6, 3, 3, 4, 6, 4, 5, 3 };
        static readonly float[] EmbD = { 14.6f, 13.6f, 8.7f, 8.9f, 8.0f, 11.7f, 11.5f, 11.3f, 11.7f, 11.4f }, EmbW = { 5.9f, 1.4f, 1.3f, 8.3f, 3.3f, 0.7f, 2.0f, 8.6f, 9.6f, 0.9f };
        static float Ease(double v) { var p = Clamp01(v); return 1 - (float)Math.Pow(1 - p, 3.2); }   // cubic-bezier(.2,.8,.2,1)
        static float InOut(double x) { return (float)(x < 0.5 ? 2 * x * x : 1 - Math.Pow(-2 * x + 2, 2) / 2); }
        static float Clamp01(double v) { return (float)(v < 0 ? 0 : v > 1 ? 1 : v); }
        static float EaseOut(double v) { var p = Clamp01(v); return 1 - (1 - p) * (1 - p) * (1 - p); }

        public void Tick()
        {
            var t = clock.Elapsed.TotalSeconds; var dt = Math.Min(0.1, Math.Max(0, t - last)); last = t;

            // the board: Ken Burns on the hall (60 s each way), the seal spins in, the title and its line rise
            var th = t + head0;   // the header, already in place when the hall was shown at start-up
            var tw = (double)UiMotion.Now;   // one clock with the start-up hall: the background and the embers carry on
            HeadA = EaseOut(th / 0.7); HeadY = -16 * (1 - HeadA);
            // the hall stands still: resizing a full-screen picture every frame re-lays the whole screen and made the cards stutter
            if (BgW != 1960f * 1.04f) { BgW = 1960f * 1.04f; BgH = 1120f * 1.04f; BgX = 0; BgY = 0; }
            { var k = Ease(th / 1.4); SealA = k; SealS = 70f * (0.6f + 0.4f * k); }
            { var k = Ease((th - 0.22) / 0.7); TitleA = k; TitleY = 22 * (1 - k); }
            { var k = Ease((th - 0.29) / 0.7); SubA = k; SubY = 22 * (1 - k); }
            Pulse = (float)(0.34 + 0.22 * Math.Sin(t * 1.6));
            SpotA = (float)(0.82 + 0.18 * Math.Sin(t * 0.7));
            Blink = (float)(0.6 + 0.4 * Math.Sin(t * 3.4));
            for (int i = 0; i < embers.Count && i < EmbL.Length; i++)
            {   // rise 760 px drifting 40 px right, fade in over the first 12 %
                var e = embers[i]; var p = (float)(((tw + EmbW[i]) % EmbD[i]) / EmbD[i]); var sz = EmbS[i];
                e.X = EmbL[i] + sz / 2f - e.S / 2f + 40f * p; e.Y = 1060f + sz / 2f - e.S / 2f - 760f * p;
                e.A = p < 0.12f ? 0.9f * p / 0.12f : 0.9f * (1 - (p - 0.12f) / 0.88f);
            }
            var l = live; if (l != null) { LiveText = l; HasLive = true; }

            if (IsLoading) LoadingText = loadingBase + new string('.', 1 + (int)(t * 2.2) % 3);
            CometX = (float)(Math.Cos(t * 2.4) * 58); CometY = (float)(Math.Sin(t * 2.4) * 58);
            if (Entering)
            {
                if (enterAt < 0) { enterAt = t; EnterText = UiText.L("Entering the realm", "داخلين العالم"); }
                EnterA = EaseOut((t - enterAt) / 0.5);
            }
            if (replied)
            {
                replied = false; IsLoading = false;
                Dictionary<string, object> d = null;
                try { d = reply == null ? null : Mj.Parse(reply) as Dictionary<string, object>; } catch { d = null; }
                Build(d); cardsAt = t;
            }
            if (switchTo != null)
            {
                var k = EaseOut((t - switchAt) / 0.16);
                foreach (var c in cards) { c.Alpha = Math.Min(c.Alpha, 1 - k); c.Y = -6 * k; }
                if (t - switchAt >= 0.16)
                {
                    var to = switchTo; switchTo = null;
                    foreach (var x in cards) { x.IsBig = ReferenceEquals(x, to); x.W = x.IsBig ? 1140 : 390; x.Alpha = 0; }
                    cardsAt = t;   // the big card comes in at once, the small one 0.14 s later
                }
            }
            else if (cardsAt >= 0)
                foreach (var c in cards)
                {
                    var start = c.IsBig ? Math.Max(cardsAt, 0.36) : Math.Max(cardsAt + 0.14, 0.50);
                    var p = Ease((t - start) / 0.7);
                    c.Alpha = p; c.Y = 22 * (1 - p);
                    var ph = ((t + c.Index * 1.9) % 9.0) / (9.0 * 0.55);   // the light crosses the stage every 9 s
                    c.ShineX = ph <= 1 ? (float)(-300 + ph * (c.IsBig ? 1240 : 780)) : -400;
                    c.Blink = Blink;
                    var q = Math.Cos(t * Math.PI / 2.0);   // the + breathes every 4 s
                    c.PlusA = (float)(0.775 - 0.225 * q); c.PlusS = (float)(88 * (1.02 - 0.02 * q));
                }
            if (picked != null)
            {
                var k = t - pickAt;
                picked.Flash = (float)(0.55 * Math.Max(0, 1 - k / 0.42));
                if (k >= 0.4 && Done == 0) Done = picked.Slot;
            }
        }

        void Select(SlotCardVM c)
        {
            if (picked != null || Done != 0 || c == null || c.IsBig) return;
            if (switchTo != null) return;
            switchTo = c; switchAt = clock.Elapsed.TotalSeconds;   // Tick fades both out, swaps them, and brings them back
        }

        void Pick(SlotCardVM c)
        {
            if (picked != null || Done != 0) return;
            picked = c; pickAt = clock.Elapsed.TotalSeconds; c.Flash = 0.55f;
        }

        static readonly Dictionary<string, string[]> CultureNames = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "empire", new[] { "Empire", "الإمبراطورية" } }, { "vlandia", new[] { "Vlandia", "فلانديا" } }, { "sturgia", new[] { "Sturgia", "ستورجيا" } },
            { "battania", new[] { "Battania", "باتانيا" } }, { "khuzait", new[] { "Khuzait", "الخوزايت" } }, { "aserai", new[] { "Aserai", "الأسيراي" } },
        };

        void Build(Dictionary<string, object> d)
        {
            const int max = 1;   // one character per player
            var info = new Dictionary<int, Dictionary<string, object>>();
            object so;
            if (d != null && d.TryGetValue("slots", out so) && so is IEnumerable)
                foreach (var o in (IEnumerable)so)
                {
                    var e = o as Dictionary<string, object>; if (e == null) continue;
                    int s = 1; try { s = Convert.ToInt32(e["slot"], CultureInfo.InvariantCulture); } catch { }
                    info[s] = e;
                }
            bool known = d != null;
            var made = new List<SlotCardVM>();
            for (int s = 1; s <= max; s++)
            {
                var c = new SlotCardVM(s); c.OnPick = Pick; c.OnSelect = Select;
                Dictionary<string, object> e; info.TryGetValue(s, out e);
                bool exists = e != null && Mj.B(e, "exists", false);
                bool online = e != null && Mj.B(e, "online", false);
                if (!known && s == 1) exists = true;   // without an answer the first character is still offered
                c.IsFilled = exists; c.IsEmpty = !exists;
                c.KingdomL = UiText.L("KINGDOM", "المملكة"); c.RankL = UiText.L("CLAN TIER", "رتبة العشيرة");
                c.GoldL = UiText.L("DENARS", "الدينارات"); c.SeenL = UiText.L("LAST PLAYED", "آخر دخول");
                c.Badge = UiText.L("YOUR CHARACTER", "شخصيتك");
                c.Numeral = "I";
                if (exists)
                {
                    c.Name = e == null ? UiText.L("Your character", "شخصيتك") : Mj.S(e, "heroName", UiText.L("Your character", "شخصيتك"));
                    var cid = e == null ? "" : Mj.S(e, "culture", "");
                    string[] cn; var cul = CultureNames.TryGetValue(cid, out cn) ? UiText.L(cn[0], cn[1]) : (e == null ? "" : Mj.S(e, "cultureName", ""));
                    var clan = e == null ? "" : Mj.S(e, "clan", "");
                    var kn = e == null ? "" : Mj.S(e, "kingdom", "");
                    string[] knn; if (kn.Length > 0 && CultureNames.TryGetValue(kn.Trim(), out knn)) kn = UiText.L(knn[0], knn[1]);   // the server sends the kingdom's English name
                    var clanPart = clan.Length > 0 ? UiText.L("Clan " + clan, "عشيرة " + clan) : cul;
                    c.Line = clanPart + "  ·  " + (kn.Length > 0 ? kn : UiText.L("no kingdom", "من غير مملكة"));
                    c.Away = e == null ? "" : Mj.S(e, "away", "");
                    bool knownCulture = CultureNames.ContainsKey(cid);
                    c.CultureId = knownCulture ? cid.ToLowerInvariant() : "default";   // the seal shows the Aurelion medallion for a modded people
                    c.KnownArt = knownCulture; c.UnknownArt = !knownCulture;
                    var k = kn;
                    c.Kingdom = k.Length > 0 ? k : UiText.L("None", "من غير مملكة");
                    var tier = e == null ? "" : Mj.S(e, "tier", "");
                    c.Rank = tier.Length > 0 ? tier : "";
                    double g = 0; try { g = e == null ? 0 : Convert.ToDouble(e.ContainsKey("gold") ? e["gold"] : 0, CultureInfo.InvariantCulture); } catch { }
                    c.Gold = e == null || !e.ContainsKey("gold") ? "" : g.ToString("N0", CultureInfo.InvariantCulture);
                    c.Seen = e == null ? "" : Ago(Mj.S(e, "lastSeen", ""));
                    if (c.Seen.Length > 0) c.Seen = UiText.L("Last played ", "آخر دخول ") + c.Seen;   // 28/11: one pill on the card
                    c.ActionText = UiText.L("Enter the realm", "ادخل العالم");
                    c.SmallAction = UiText.L("Show this character", "اعرض الشخصية دي");
                    Fill(c, s, e);
                }
                else
                {
                    c.EmptyTitle = UiText.L("Begin a new lineage", "ابدأ نسب جديد");
                    c.EmptySub = UiText.L("Choose a people, shape your hero and ride out.", "اختار شعب، شكّل بطلك واطلع.");
                    var old = e == null ? "" : Mj.S(e, "oldName", "");
                    if (old.Length > 0)
                    {
                        c.EmptySub = UiText.L(old + " lived in the previous world. The realm starts anew: shape a new hero here.", old + " كان في العالم القديم. المملكة بدأت من جديد: شكّل بطل جديد هنا.");
                        HeroCard.Forget(s);   // the picture and the numbers kept on this computer belong to that old hero
                    }
                    c.ActionText = UiText.L("Create a character", "اعمل شخصية");
                    c.SmallAction = c.ActionText;
                }
                if (online) { c.CanEnter = false; c.IsBusy = true; c.BusyText = UiText.L("ONLINE NOW", "أونلاين دلوقتي"); c.Status = UiText.L("This character is in the world right now", "الشخصية دي جوه العالم دلوقتي"); }
                made.Add(c);
            }
            if (!known) FootPlain = true;
            if (!known) Foot = UiText.L("The server did not answer: your character is shown as it was", "السيرفر مردّش: شخصيتك ظاهرة زي ما كانت");
            // one card, always the big one: the enter (or create) button sits under it
            SlotCardVM front = made.FirstOrDefault();
            foreach (var x in made) { x.IsBig = ReferenceEquals(x, front); x.W = x.IsBig ? 1140 : 390; }
            NoFront = front == null;
            Hint = UiText.L("No character yet. Create one to begin.", "مفيش شخصية لسه. اعمل شخصية عشان تبدأ.");
            if (UiText.Arabic) made.Reverse();
            var list = new MBBindingList<SlotCardVM>();
            for (int i = 0; i < made.Count; i++) { made[i].Index = UiText.Arabic ? made.Count - 1 - i : i; list.Add(made[i]); }
            Cards = list;
        }

        static readonly string[][] SkillNames = {
            new[] { "One Handed", "يد واحدة" }, new[] { "Two Handed", "يدين" }, new[] { "Polearm", "رماح" }, new[] { "Bow", "قوس" }, new[] { "Crossbow", "نشّاب" }, new[] { "Throwing", "رمي" },
            new[] { "Riding", "ركوب" }, new[] { "Athletics", "رياضة" }, new[] { "Smithing", "حدادة" }, new[] { "Scouting", "استطلاع" }, new[] { "Tactics", "تكتيك" }, new[] { "Roguery", "شقاوة" },
            new[] { "Charm", "جاذبية" }, new[] { "Leadership", "قيادة" }, new[] { "Trade", "تجارة" }, new[] { "Steward", "إدارة" }, new[] { "Medicine", "طب" }, new[] { "Engineering", "هندسة" } };
        static double Num(Dictionary<string, object> d, string k, double def)
        {
            object v; if (d == null || !d.TryGetValue(k, out v) || v == null) return def;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return def; }
        }
        static string Txt(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }

        // the hero card this computer kept from the last time in the world (picture, army, best skills) + what the server knows
        static void Fill(SlotCardVM c, int slot, Dictionary<string, object> e)
        {
            var me = HeroCard.Read(slot);
            bool pic = HeroCard.PicReady[slot == 2 ? 2 : 1];
            var serverName = e == null ? "" : Mj.S(e, "heroName", "");
            var cardName = Txt(me, "name");
            if (me != null && serverName.Length > 0 && cardName.Length > 0 && cardName != serverName) { me = null; pic = false; }   // a card of another hero (an earlier world)
            if (pic)
            {
                int pw, ph; HeroCard.PicSize(slot, out pw, out ph);
                if (pw > 0 && ph > 0) { c.PicH = 740; c.PicW = (float)Math.Round(pw * 740.0 / ph); }
                if (slot == 2) c.Pic2 = true; else c.Pic1 = true;
            }
            c.StageNote = pic ? UiText.L("Your real hero, his gear and his horse", "بطلك الحقيقي بعدّته وحصانه")
                              : UiText.L("Open your inventory once in the world and your hero shows here", "افتح الشنطة مرة جوه العالم وبطلك هيظهر هنا");
            int tier = (int)Num(e, "tier", Num(me, "tier", 0));
            c.TierText = UiText.L("CLAN TIER", "رتبة العشيرة");
            for (int i = 0; i < 6; i++) c.pips.Add(new PipVM(i < tier));
            int lv = (int)Num(me, "level", Num(e, "level", 0)), age = (int)Num(me, "age", 0);
            c.TierNum = tier.ToString(CultureInfo.InvariantCulture);
            c.LvL = UiText.L("LEVEL", "المستوى"); c.AgeL = UiText.L("AGE", "السن");
            c.Lv = lv > 0 ? lv.ToString(CultureInfo.InvariantCulture) : ""; c.AgeV = age > 0 ? age.ToString(CultureInfo.InvariantCulture) : "";
            c.Rank = lv > 0 ? (age > 0 ? UiText.L("Level " + lv + "  ·  Age " + age, "المستوى " + lv + "  ·  السن " + age) : UiText.L("Level " + lv, "المستوى " + lv)) : "";
            // nothing known yet is said in words, never a bare dash
            var notYet = UiText.L("Not yet", "لسه");
            double gold = Num(e, "gold", Num(me, "gold", -1));
            c.Gold = gold < 0 ? notYet : gold.ToString("N0", CultureInfo.InvariantCulture);
            int tr = (int)Num(me, "troops", Num(e, "troops", -1)), tl = (int)Num(me, "troopLimit", -1);
            c.Troops = tr < 0 ? notYet : tl > 0 ? UiText.L(tr + " / " + tl, tr + " من " + tl) : tr.ToString(CultureInfo.InvariantCulture);
            double rn = Num(me, "renown", Num(e, "renown", -1));
            c.Renown = rn < 0 ? notYet : rn.ToString("N0", CultureInfo.InvariantCulture);
            var place = Txt(me, "place");
            c.Place = place.Length == 0 ? notYet : (Num(me, "inPlace", 0) > 0 ? UiText.L("In ", "في ") : UiText.L("Near ", "جنب ")) + place;
            c.TroopsL = UiText.L("ARMY", "الجيش"); c.RenownL = UiText.L("RENOWN", "الشهرة"); c.PlaceL = UiText.L("LAST PLACE", "آخر مكان");
            c.SkillsTitle = UiText.L("BEST SKILLS", "أعلى مهاراته");
            object so;
            if (me != null && me.TryGetValue("skills", out so) && so is IEnumerable)
                foreach (var o in (IEnumerable)so)
                {
                    var k = o as Dictionary<string, object>; if (k == null) continue;
                    int i = (int)Num(k, "i", -1); if (i < 0 || i >= SkillNames.Length) continue;
                    int f = (int)Num(k, "f", 0);
                    c.skills.Add(new SkillTileVM { Name = UiText.L(SkillNames[i][0], SkillNames[i][1]), Value = ((int)Num(k, "v", 0)).ToString(CultureInfo.InvariantCulture), IconX = -44 * i, F1 = f >= 1, F2 = f >= 2, F3 = f >= 3, F4 = f >= 4, F5 = f >= 5 });
                }
            c.HasSkills = c.skills.Count > 0;
            var cid = e == null ? "" : Mj.S(e, "culture", "");
            string[] cn; var cul = CultureNames.TryGetValue(cid, out cn) ? UiText.L(cn[0], cn[1]) : (e == null ? "" : Mj.S(e, "cultureName", ""));
            var lvPart = lv > 0 ? UiText.L("Level " + lv, "المستوى " + lv) : "";
            c.Short = cul.Length > 0 && lvPart.Length > 0 ? cul + "  ·  " + lvPart : cul + lvPart;
            c.RenownSub = tier > 0 && rn >= 0 ? UiText.L("Tier " + tier, "الرتبة " + tier) : "";
            c.AgeShow = age > 0 ? age.ToString(CultureInfo.InvariantCulture) : notYet;
            c.NoSkillsText = UiText.L("Your best skills show here after your next time in the world", "أعلى مهاراتك هتظهر هنا بعد ما تدخل العالم المرة الجاية");
        }

        static string Ago(string iso)
        {
            DateTime t;
            if (!DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out t)) return UiText.L("not yet", "لسه");
            var span = DateTime.Now - t;
            if (span.TotalMinutes < 1) return UiText.L("just now", "دلوقتي");
            if (span.TotalMinutes < 60) { var m = (int)span.TotalMinutes; return UiText.L(m + " min ago", Ar(m, "دقيقة", "دقيقتين", "دقايق", "دقيقة")); }
            if (span.TotalHours < 24) { var h = (int)span.TotalHours; return UiText.L(h + (h == 1 ? " hour ago" : " hours ago"), Ar(h, "ساعة", "ساعتين", "ساعات", "ساعة")); }
            var d = (int)span.TotalDays; return UiText.L(d + (d == 1 ? " day ago" : " days ago"), Ar(d, "يوم", "يومين", "أيام", "يوم"));
        }
        // Egyptian Arabic counting: 1 -> "من ساعة", 2 -> "من ساعتين", 3..10 -> "من 3 ساعات", 11+ -> "من 11 ساعة"
        static string Ar(int n, string one, string two, string few, string many)
        {
            if (n <= 1) return "من " + one;
            if (n == 2) return "من " + two;
            return "من " + n + " " + (n <= 10 ? few : many);
        }
    }
}

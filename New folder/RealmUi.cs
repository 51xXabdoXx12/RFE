// =====================================================================================================================
//  system/RealmUi.cs  v1 (13/12/2026) — the Aurelion menu inside the game's kingdom and clan screens (players' games only).
//
//  Ahmed 13/12: the game's own screens stay exactly as the game draws them. We only ADD:
//    - on the kingdom screen: one more tab button "أوريليون" beside the game's tabs (in the free space of the header), which
//      opens our panel over the page area: Overview, Capital, Treasury & laws, Convoys, Fiefs, Roads, Offices;
//    - on the clan screen: a side rail on the right with our clan pages: Overview, Clan army, Caravans, Contracts.
//  Our panel is our identity (blue #80AEE8, bordeaux #5B0015, ivory #F7F2E0 on black), prefab GUI\Prefabs\AurelionRealm.xml.
//  A click on any of the game's tabs closes our panel (so the game's page shows again).
//  Data: RealmCommands.Client (the realm channel, every second on these screens). Orders: RealmCommands.Client.Order; the
//  server checks every order again (roles, money, sieges ...) and the result comes back as a message and on the panel.
//  Studio: rule realmCommands, param "menu" (on by default) hides the whole menu when false.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Aurelion.Core
{
    public static class RealmUi
    {
        public const string Version = "1";
        static RealmLayer gl; static RealmVM vm; static string screen = ""; static int errors;

        // every frame on players' games (AdminHost -> AdminClient.Tick -> here)
        public static void Tick()
        {
            if (Battle.ServerMode || errors > 5) return;
            try
            {
                var top = ScreenManager.TopScreen;
                string n = top == null ? "" : top.GetType().Name;
                string want = n == "GauntletKingdomScreen" ? "kingdom" : n == "GauntletClanScreen" ? "clan" : "";
                var r = GameRules.Active("realmCommands");
                if (r == null || !Mj.B(r, "menu", true)) want = "";
                if (want != screen) { Close(); screen = want; if (want.Length > 0) Open(top, want); }
                if (gl != null && vm != null) vm.Tick(top);
            }
            catch (Exception e) { errors++; Log.W("RealmUi: " + (e.InnerException ?? e).Message); try { Close(); } catch { } }
        }

        static void Open(object top, string which)
        {
            try { AurelionSkin.EnsureSprite("aur_v5", "aur_v5_1.png"); AurelionSkin.EnsureSprite("aur_v6", "aur_v6_1.png"); } catch { }
            try { AurFont.Ensure(); } catch { }
            vm = new RealmVM(which);
            gl = new RealmLayer(vm);
            gl.Open();
        }
        static void Close()
        {
            if (gl != null) { try { gl.CloseLayer(); } catch { } }
            gl = null; vm = null;
        }

        // reads a value from the game's screen view-model by name (property or field), used to see which game tab is open
        public static object Get(object o, string name)
        {
            if (o == null) return null;
            var t = o.GetType();
            while (t != null)
            {
                var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (p != null && p.GetIndexParameters().Length == 0) { try { return p.GetValue(o, null); } catch { return null; } }
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) { try { return f.GetValue(o); } catch { return null; } }
                t = t.BaseType;
            }
            return null;
        }
    }

    public class RealmLayer : GlobalLayer
    {
        readonly RealmVM vm; GauntletLayer layer; object movie;
        public RealmLayer(RealmVM vm) { this.vm = vm; }
        public void Open()
        {
            layer = new GauntletLayer("AurelionRealm", 300, false);
            movie = layer.LoadMovie("AurelionRealm", vm);
            // mouse only, and only where our widgets are: the game's screen under us keeps its clicks and keys
            layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.Mouse);
            Layer = layer;
            ScreenManager.AddGlobalLayer(this, true);
        }
        public void CloseLayer()
        {
            if (layer == null) return;
            try { layer.InputRestrictions.ResetInputRestrictions(); } catch { }
            try { var rm = layer.GetType().GetMethod("ReleaseMovie"); if (rm != null && movie != null) rm.Invoke(layer, new[] { movie }); } catch { }
            try { AurLayers.Remove(this); } catch (Exception e) { Log.W("RealmUi close: " + (e.InnerException ?? e).Message); }
            try { vm.OnFinalize(); } catch { }
            layer = null;
        }
    }

    // ------------------------------------------------------------------------------------------------ small view-models
    public class RealmIco : ViewModel
    {
        static readonly string[] Names = { "layers", "crown", "coin", "send", "castle", "terrain", "star", "clan", "troops", "inv", "handshake", "food", "shield", "warn", "flag", "clock", "kingdom", "scale" };
        string ico = "";
        public void SetIco(string v)
        {
            if (v == ico) return;
            var old = ico; ico = v ?? "";
            foreach (var n in Names) if (n == old || n == ico) OnPropertyChanged("Ic" + char.ToUpperInvariant(n[0]) + n.Substring(1));
        }
        [DataSourceProperty] public bool IcLayers { get { return ico == "layers"; } }
        [DataSourceProperty] public bool IcCrown { get { return ico == "crown"; } }
        [DataSourceProperty] public bool IcCoin { get { return ico == "coin"; } }
        [DataSourceProperty] public bool IcSend { get { return ico == "send"; } }
        [DataSourceProperty] public bool IcCastle { get { return ico == "castle"; } }
        [DataSourceProperty] public bool IcTerrain { get { return ico == "terrain"; } }
        [DataSourceProperty] public bool IcStar { get { return ico == "star"; } }
        [DataSourceProperty] public bool IcClan { get { return ico == "clan"; } }
        [DataSourceProperty] public bool IcTroops { get { return ico == "troops"; } }
        [DataSourceProperty] public bool IcInv { get { return ico == "inv"; } }
        [DataSourceProperty] public bool IcHandshake { get { return ico == "handshake"; } }
        [DataSourceProperty] public bool IcFood { get { return ico == "food"; } }
        [DataSourceProperty] public bool IcShield { get { return ico == "shield"; } }
        [DataSourceProperty] public bool IcWarn { get { return ico == "warn"; } }
        [DataSourceProperty] public bool IcFlag { get { return ico == "flag"; } }
        [DataSourceProperty] public bool IcClock { get { return ico == "clock"; } }
        [DataSourceProperty] public bool IcKingdom { get { return ico == "kingdom"; } }
        [DataSourceProperty] public bool IcScale { get { return ico == "scale"; } }
    }

    public class RealmNavVM : RealmIco
    {
        readonly Action<string> pick; public readonly string Id; string title; bool sel;
        public RealmNavVM(string id, string title, string ico, Action<string> pick) { Id = id; this.title = title; this.pick = pick; SetIco(ico); }
        [DataSourceProperty] public string Title { get { return title; } set { if (value != title) { title = value; OnPropertyChangedWithValue<string>(value, "Title"); } } }
        [DataSourceProperty] public bool IsSelected { get { return sel; } set { if (value != sel) { sel = value; OnPropertyChangedWithValue(value, "IsSelected"); } } }
        public void ExecuteSelect() { pick(Id); }
    }

    public class RealmKpiVM : RealmIco
    {
        public RealmKpiVM(string ico, string title, string value, string note) { SetIco(ico); Title = title; Value = value; Note = note; }
        [DataSourceProperty] public string Title { get; private set; }
        [DataSourceProperty] public string Value { get; private set; }
        [DataSourceProperty] public string Note { get; private set; }
    }

    public class RealmFieldVM : ViewModel
    {
        readonly Action<int> step; string value;
        public RealmFieldVM(string title, string value, Action<int> step, bool arrows) { Title = title; this.value = value; this.step = step; MinusText = arrows ? "‹" : "−"; PlusText = arrows ? "›" : "+"; }
        [DataSourceProperty] public string Title { get; private set; }
        [DataSourceProperty] public string MinusText { get; private set; }
        [DataSourceProperty] public string PlusText { get; private set; }
        [DataSourceProperty] public string ValueText { get { return value; } set { if (value != this.value) { this.value = value; OnPropertyChangedWithValue<string>(value, "ValueText"); } } }
        public void ExecuteMinus() { step(-1); }
        public void ExecutePlus() { step(1); }
    }

    public class RealmRowVM : ViewModel
    {
        readonly Action a1, a2, tog; bool chk; Action a3;
        public RealmRowVM With3(string text, Action act) { Act3Text = text ?? ""; a3 = act; return this; }
        [DataSourceProperty] public string Act3Text { get; private set; }
        [DataSourceProperty] public bool HasAct3 { get { return a3 != null && !string.IsNullOrEmpty(Act3Text); } }
        public void ExecuteAct3() { if (a3 != null) a3(); }
        public RealmRowVM(string title, string sub, string value, bool warn, string act1, Action a1, string act2, Action a2, Action toggle, bool isChecked)
        {
            Act3Text = "";
            Title = title ?? ""; Sub = sub ?? ""; Value = value ?? ""; IsWarn = warn; ActText = act1 ?? ""; Act2Text = act2 ?? "";
            this.a1 = a1; this.a2 = a2; tog = toggle; chk = isChecked;
        }
        [DataSourceProperty] public string Title { get; private set; }
        [DataSourceProperty] public string Sub { get; private set; }
        [DataSourceProperty] public string Value { get; private set; }
        [DataSourceProperty] public bool IsWarn { get; private set; }
        [DataSourceProperty] public bool IsPlain { get { return !IsWarn; } }
        [DataSourceProperty] public string ActText { get; private set; }
        [DataSourceProperty] public string Act2Text { get; private set; }
        [DataSourceProperty] public bool HasAct { get { return a1 != null && ActText.Length > 0; } }
        [DataSourceProperty] public bool HasAct2 { get { return a2 != null && Act2Text.Length > 0; } }
        [DataSourceProperty] public bool IsCheckable { get { return tog != null; } }
        [DataSourceProperty] public bool IsChecked { get { return chk; } }
        public void ExecuteAct() { if (a1 != null) a1(); }
        public void ExecuteAct2() { if (a2 != null) a2(); }
        public void ExecuteToggle() { if (tog != null) tog(); }
    }

    // ------------------------------------------------------------------------------------------------ the panel
    public class RealmVM : ViewModel
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        readonly string which; bool open; string page; int stamp = -1; string sig = ""; string gameSig = ""; bool dirty = true;
        bool ar = true;
        // form state kept between refreshes
        int fTax = -1, fGran = -1, fFood, fGold, fEscort = 40, fTarget, fClan, fGrant = 1000, fOrdKind, fOrdPlace, fOrdDays = 4, fFine = -1, fRel = -1, fInf = -1, fBig; bool fExpel; string offPick = "";
        readonly Dictionary<string, int> fGoods = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly HashSet<string> armyPick = new HashSet<string>(StringComparer.Ordinal);

        public RealmVM(string which)
        {
            this.which = which;
            ar = RealmText.Arabic;
            page = which == "kingdom" ? "overview" : "clan";
            Nav = new MBBindingList<RealmNavVM>(); Kpis = new MBBindingList<RealmKpiVM>(); Fields = new MBBindingList<RealmFieldVM>();
            Rows = new MBBindingList<RealmRowVM>(); Rows2 = new MBBindingList<RealmRowVM>(); Rows3 = new MBBindingList<RealmRowVM>();
            if (which == "kingdom")
            {
                AddNav("overview", "ui.overview", "layers"); AddNav("capital", "ui.capital", "crown"); AddNav("treasury", "ui.treasury", "coin"); AddNav("spend", "ui.spend", "coin");
                AddNav("war", "ui.war", "flag"); AddNav("players", "ui.players", "troops"); AddNav("convoys", "ui.convoys", "send"); AddNav("fiefs", "ui.fiefs", "castle"); AddNav("roads", "ui.roads", "terrain"); AddNav("offices", "ui.offices", "star"); AddNav("politics", "ui.politics", "scale"); AddNav("diplomacy", "ui.diplo", "kingdom"); AddNav("treaties", "ui.treaties", "handshake");
            }
            else
            {
                AddNav("clan", "ui.overview", "clan"); AddNav("army", "ui.army", "troops"); AddNav("caravans", "ui.caravans", "inv"); AddNav("contracts", "ui.contracts", "handshake");
            }
            TabText = T("ui.tab"); SealText = T("ui.tab");
            MarkNav();
        }
        void AddNav(string id, string key, string ico) { Nav.Add(new RealmNavVM(id, T(key), ico, Pick)); }
        string T(string key, params object[] a) { return RealmText.Get(key, ar, a); }

        // ---------------------------------------------------------------- bindings
        [DataSourceProperty] public MBBindingList<RealmNavVM> Nav { get; private set; }
        [DataSourceProperty] public MBBindingList<RealmKpiVM> Kpis { get; private set; }
        [DataSourceProperty] public MBBindingList<RealmFieldVM> Fields { get; private set; }
        [DataSourceProperty] public MBBindingList<RealmRowVM> Rows { get; private set; }
        [DataSourceProperty] public MBBindingList<RealmRowVM> Rows2 { get; private set; }
        [DataSourceProperty] public MBBindingList<RealmRowVM> Rows3 { get; private set; }
        string list3Title = "";
        [DataSourceProperty] public string List3Title { get { return list3Title; } set { if (value != list3Title) { list3Title = value; OnPropertyChangedWithValue<string>(value, "List3Title"); OnPropertyChanged("HasList3"); } } }
        [DataSourceProperty] public bool HasList3 { get { return list3Title.Length > 0 || Rows3.Count > 0; } }
        [DataSourceProperty] public bool IsKingdom { get { return which == "kingdom"; } }
        [DataSourceProperty] public bool IsClan { get { return which == "clan"; } }
        [DataSourceProperty] public bool IsOpen { get { return open; } set { if (value != open) { open = value; OnPropertyChangedWithValue(value, "IsOpen"); OnPropertyChangedWithValue(value && IsKingdom, "IsKingdomOpen"); OnPropertyChangedWithValue(value && IsClan, "IsClanOpen"); } } }
        [DataSourceProperty] public bool IsKingdomOpen { get { return open && IsKingdom; } }
        [DataSourceProperty] public bool IsClanOpen { get { return open && IsClan; } }
        string tabText = "", sealText = "", title = "", sub = "", notice = "", formTitle = "", primary = "", secondary = "", result = "", listTitle = "", list2Title = "", roleText = "";
        bool canPrimary, resultOk;
        [DataSourceProperty] public string TabText { get { return tabText; } set { if (value != tabText) { tabText = value; OnPropertyChangedWithValue<string>(value, "TabText"); } } }
        [DataSourceProperty] public string SealText { get { return sealText; } set { if (value != sealText) { sealText = value; OnPropertyChangedWithValue<string>(value, "SealText"); } } }
        [DataSourceProperty] public string Title { get { return title; } set { if (value != title) { title = value; OnPropertyChangedWithValue<string>(value, "Title"); } } }
        [DataSourceProperty] public string Sub { get { return sub; } set { if (value != sub) { sub = value; OnPropertyChangedWithValue<string>(value, "Sub"); } } }
        [DataSourceProperty] public string RoleText { get { return roleText; } set { if (value != roleText) { roleText = value; OnPropertyChangedWithValue<string>(value, "RoleText"); OnPropertyChanged("HasRole"); } } }
        [DataSourceProperty] public bool HasRole { get { return roleText.Length > 0; } }
        [DataSourceProperty] public string Notice { get { return notice; } set { if (value != notice) { notice = value; OnPropertyChangedWithValue<string>(value, "Notice"); OnPropertyChanged("HasNotice"); } } }
        [DataSourceProperty] public bool HasNotice { get { return notice.Length > 0; } }
        [DataSourceProperty] public string FormTitle { get { return formTitle; } set { if (value != formTitle) { formTitle = value; OnPropertyChangedWithValue<string>(value, "FormTitle"); } } }
        [DataSourceProperty] public bool HasFields { get { return Fields.Count > 0 || primary.Length > 0; } }
        [DataSourceProperty] public string PrimaryText { get { return primary; } set { if (value != primary) { primary = value; OnPropertyChangedWithValue<string>(value, "PrimaryText"); OnPropertyChanged("HasPrimary"); OnPropertyChanged("HasFields"); } } }
        [DataSourceProperty] public bool HasPrimary { get { return primary.Length > 0; } }
        [DataSourceProperty] public bool CanPrimary { get { return canPrimary; } set { if (value != canPrimary) { canPrimary = value; OnPropertyChangedWithValue(value, "CanPrimary"); } } }
        [DataSourceProperty] public string SecondaryText { get { return secondary; } set { if (value != secondary) { secondary = value; OnPropertyChangedWithValue<string>(value, "SecondaryText"); OnPropertyChanged("HasSecondary"); } } }
        [DataSourceProperty] public bool HasSecondary { get { return secondary.Length > 0; } }
        [DataSourceProperty] public string ResultText { get { return result; } set { if (value != result) { result = value; OnPropertyChangedWithValue<string>(value, "ResultText"); OnPropertyChanged("HasResultOk"); OnPropertyChanged("HasResultBad"); } } }
        [DataSourceProperty] public bool HasResultOk { get { return result.Length > 0 && resultOk; } }
        [DataSourceProperty] public bool HasResultBad { get { return result.Length > 0 && !resultOk; } }
        [DataSourceProperty] public string ListTitle { get { return listTitle; } set { if (value != listTitle) { listTitle = value; OnPropertyChangedWithValue<string>(value, "ListTitle"); OnPropertyChanged("HasList"); } } }
        [DataSourceProperty] public bool HasList { get { return listTitle.Length > 0 || Rows.Count > 0; } }
        [DataSourceProperty] public string List2Title { get { return list2Title; } set { if (value != list2Title) { list2Title = value; OnPropertyChangedWithValue<string>(value, "List2Title"); OnPropertyChanged("HasList2"); } } }
        [DataSourceProperty] public bool HasList2 { get { return list2Title.Length > 0 || Rows2.Count > 0; } }

        // ---------------------------------------------------------------- commands
        public void ExecuteToggle() { IsOpen = !open; if (open) { gameSig = GameTabs(lastTop); dirty = true; } }
        public void ExecuteClose() { IsOpen = false; }
        public void ExecutePrimary() { if (canPrimary) Do(true); }
        public void ExecuteSecondary() { Do(false); }
        void Pick(string id) { if (page != id) { page = id; offPick = ""; ResultText = ""; } MarkNav(); if (!open) { IsOpen = true; gameSig = GameTabs(lastTop); } dirty = true; }
        void MarkNav() { foreach (var n in Nav) n.IsSelected = n.Id == page; }

        // ---------------------------------------------------------------- tick
        object lastTop;
        public void Tick(object top)
        {
            lastTop = top;
            if (open)
            {   // a click on one of the game's own tabs closes our panel
                var g = GameTabs(top);
                if (g != gameSig) { gameSig = g; IsOpen = false; }
            }
            var st = RealmCommands.Client.ViewStamp;
            if (st != stamp) { stamp = st; dirty = true; var rt = RealmCommands.Client.LastResultText ?? ""; if (rt.Length > 0 && rt != result) { resultOk = RealmCommands.Client.LastResultOk; ResultText = rt; } }
            if (dirty && open) { dirty = false; try { Build(); } catch (Exception e) { Log.W("RealmUi build " + page + ": " + (e.InnerException ?? e).Message); } }
        }
        static string GameTabs(object top)
        {
            var ds = RealmUi.Get(top, "DataSource") ?? RealmUi.Get(top, "_dataSource");
            if (ds == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var n in new[] { "Clan", "Settlement", "Policy", "Army", "Diplomacy" })
            { var sv = RealmUi.Get(ds, n); var v = RealmUi.Get(sv, "Show"); sb.Append(v is bool && (bool)v ? '1' : '0'); }
            foreach (var n in new[] { "IsMembersSelected", "IsPartiesSelected", "IsFiefsSelected", "IsIncomeSelected" })
            { var v = RealmUi.Get(ds, n); sb.Append(v is bool && (bool)v ? '1' : '0'); }
            return sb.ToString();
        }

        // ---------------------------------------------------------------- data helpers
        static Dictionary<string, object> D(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v as Dictionary<string, object> : null; }
        static List<Dictionary<string, object>> L(Dictionary<string, object> d, string k)
        {
            object v; var l = d != null && d.TryGetValue(k, out v) ? v as List<object> : null;
            return l == null ? new List<Dictionary<string, object>>() : l.OfType<Dictionary<string, object>>().ToList();
        }
        static string S(Dictionary<string, object> d, string k) { return Mj.S(d, k, ""); }
        static int I(Dictionary<string, object> d, string k) { return (int)Math.Round(Mj.N(d, k, 0)); }
        static string Num(double v) { return ((long)Math.Round(v)).ToString("N0", CultureInfo.GetCultureInfo("en-US")); }
        Dictionary<string, object> Data { get { return RealmCommands.Client.LastData; } }
        bool Can(string order)
        {
            var o = Data == null ? null : (Data.ContainsKey("orders") ? Data["orders"] as List<object> : null);
            return o != null && o.Any(x => Convert.ToString(x, IC) == order);
        }
        bool ViewerIs(string role)
        {
            var d = Data; var l = d == null || !d.ContainsKey("roles") ? null : d["roles"] as List<object>;
            return l != null && l.Any(x => Convert.ToString(x, IC) == role);
        }
        static double Rule(string rule, string k, double def) { var r = GameRules.Active(rule); return r == null ? def : Mj.N(r, k, def); }

        // ---------------------------------------------------------------- building pages
        readonly List<RealmKpiVM> nk = new List<RealmKpiVM>(); readonly List<RealmFieldVM> nf = new List<RealmFieldVM>();
        readonly List<RealmRowVM> nr = new List<RealmRowVM>(), nr2 = new List<RealmRowVM>(), nr3 = new List<RealmRowVM>();
        string lt3 = "";
        RealmRowVM Last(List<RealmRowVM> l) { return l.Count == 0 ? null : l[l.Count - 1]; }
        void Third(List<RealmRowVM> l, string text, Action act) { var x = Last(l); if (x != null && !string.IsNullOrEmpty(text)) { x.With3(text, act); sb.Append("3").Append(text); } }
        readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();
        void K(string ico, string t, string v, string n) { nk.Add(new RealmKpiVM(ico, t, v, n)); sb.Append("k").Append(t).Append(v).Append(n); }
        void F(string t, string v, Action<int> step, bool arrows) { nf.Add(new RealmFieldVM(t, v, step, arrows)); sb.Append("f").Append(t).Append(v); }
        void R(List<RealmRowVM> to, string t, string s, string v, bool warn, string a1t, Action a1, string a2t, Action a2, Action tog, bool chk)
        { to.Add(new RealmRowVM(t, s, v, warn, a1t, a1, a2t, a2, tog, chk)); sb.Append("r").Append(t).Append(s).Append(v).Append(warn).Append(a1t).Append(a2t).Append(chk); }

        void Build()
        {
            nk.Clear(); nf.Clear(); nr.Clear(); nr2.Clear(); nr3.Clear(); lt3 = ""; sb.Length = 0;
            string notice = "", formT = "", prim = "", sec = "", lt = "", lt2 = ""; bool canP = false;
            var d = Data;
            var k = D(d, "kingdom"); var cv = D(d, "clanView");
            var roles = d == null || !d.ContainsKey("roles") ? new List<string>() : ((d["roles"] as List<object>) ?? new List<object>()).Select(x => Convert.ToString(x, IC)).ToList();
            RoleText = roles.Count == 0 ? "" : string.Join(" · ", roles.Select(x => T("role." + x)).ToArray());
            if (d == null) notice = T("ui.waiting");
            else if (IsKingdom)
            {
                if (k == null) notice = T("ui.nokingdom");
                else
                {
                    Title = T("ui.realm") + " — " + S(k, "name");
                    var store = D(k, "store");
                    Sub = T("ui.capital") + ": " + S(k, "capitalName") + "  ·  " + T("ui.treasuryV") + " " + Num(Mj.N(store, "treasury", 0)) + "  ·  " + T("ui.granaryV") + " " + Num(Mj.N(store, "food", 0));
                    KingdomPage(k, store, ref notice, ref formT, ref prim, ref sec, ref canP, ref lt, ref lt2);
                }
            }
            else
            {
                if (cv == null) notice = T("ui.waiting");
                else
                {
                    Title = T("ui.clan") + " — " + S(cv, "name");
                    Sub = (S(cv, "kingdom").Length > 0 ? S(cv, "kingdom") : (ar ? "من غير مملكة" : "No kingdom")) + "  ·  " + T("ui.tier") + " " + I(cv, "tier") + "  ·  " + Num(Mj.N(cv, "gold", 0)) + (ar ? " دينار" : " denars");
                    ClanPage(cv, ref notice, ref formT, ref prim, ref sec, ref canP, ref lt, ref lt2);
                }
            }
            sb.Append(notice).Append(formT).Append(prim).Append(sec).Append(canP).Append(lt).Append(lt2).Append(lt3);
            var s = sb.ToString();
            if (s == sig) return;   // nothing changed: keep the lists (no flicker, the scroll stays)
            sig = s;
            Kpis.Clear(); foreach (var x in nk) Kpis.Add(x);
            Fields.Clear(); foreach (var x in nf) Fields.Add(x);
            Rows.Clear(); foreach (var x in nr) Rows.Add(x);
            Rows2.Clear(); foreach (var x in nr2) Rows2.Add(x);
            Rows3.Clear(); foreach (var x in nr3) Rows3.Add(x);
            List3Title = lt3; OnPropertyChanged("HasList3");
            Notice = notice; FormTitle = formT; PrimaryText = prim; SecondaryText = sec; CanPrimary = canP; ListTitle = lt; List2Title = lt2;
            OnPropertyChanged("HasFields"); OnPropertyChanged("HasList"); OnPropertyChanged("HasList2");
        }

        void Send(string order, Dictionary<string, object> args)
        {
            if (!Can(order)) { resultOk = false; ResultText = T("ui.noOrder"); return; }
            RealmCommands.Client.Order(order, args); dirty = true;
        }
        void Do(bool primaryBtn)
        {
            var d = Data; var k = D(d, "kingdom"); var cv = D(d, "clanView");
            switch (page)
            {
                case "treasury":
                    if (!primaryBtn || k == null) return;
                    if (fTax >= 0 && fTax.ToString(IC) != S(k, "tax")) Send("realm.setTax", new Dictionary<string, object> { { "percent", fTax } });
                    if (fGran >= 0 && fGran.ToString(IC) != S(k, "granary")) Send("realm.setGranary", new Dictionary<string, object> { { "percent", fGran } });
                    break;
                case "convoys":
                    {
                        if (!primaryBtn || k == null) return;
                        var targets = Targets(k); if (targets.Count == 0) return;
                        var t = targets[Math.Max(0, Math.Min(fTarget, targets.Count - 1))];
                        var goods = string.Join(",", fGoods.Where(x => x.Value > 0).Select(x => x.Key + ":" + x.Value.ToString(IC)).ToArray());
                        Send("realm.sendConvoy", new Dictionary<string, object> { { "to", S(t, "id") }, { "food", fFood }, { "gold", fGold }, { "escort", fEscort }, { "goods", goods } });
                        fFood = 0; fGold = 0; fGoods.Clear();
                        break;
                    }
                case "politics":
                    if (primaryBtn) Send("realm.coup", new Dictionary<string, object>());
                    else Send("realm.callElection", new Dictionary<string, object>());
                    break;
                case "diplomacy":
                    if (k != null) DiploSend(k, primaryBtn);
                    break;
                case "war":
                    if (k == null) break;
                    if (primaryBtn) Send("realm.cancelOrders", new Dictionary<string, object>());
                    else Send("realm.clearTarget", new Dictionary<string, object>());
                    break;
                case "spend":
                    {
                        if (k == null) return;
                        if (!primaryBtn) { Send("realm.payGarrisons", new Dictionary<string, object>()); break; }
                        var cl = L(k, "clans"); if (cl.Count == 0) return;
                        var t = cl[Math.Max(0, Math.Min(fClan, cl.Count - 1))];
                        Send("realm.grant", new Dictionary<string, object> { { "clan", S(t, "id") }, { "gold", fGrant } });
                        break;
                    }
                case "army":
                    if (primaryBtn) Send("clan.gather", new Dictionary<string, object> { { "parties", string.Join(",", armyPick.ToArray()) } });
                    else Send("clan.release", new Dictionary<string, object>());
                    break;
                case "caravans":
                    if (primaryBtn) Send("clan.caravan", new Dictionary<string, object>());
                    break;
            }
            dirty = true;
        }

        // ---------------------------------------------------------------- 16/12: diplomacy (RealmDiplomacy.cs)
        int fDipK, fDipAct, fDipDays = 30, fDipGold = 500, fDipTgt; bool fDipSecret;
        static readonly string[] ActPeace = { "peace", "peaceWePay", "peaceTheyPay", "letter.threat", "letter.warn", "letter.insult", "letter.praise", "pay" };
        static readonly string[] ActCalm = { "trade", "nap", "alliance", "pact", "tribute", "pay", "war", "letter.threat", "letter.warn", "letter.praise", "letter.insult" };
        string[] Acts(Dictionary<string, object> o) { return Mj.B(o, "war", false) ? ActPeace : ActCalm; }
        static bool NeedsDays(string a) { return a == "trade" || a == "nap" || a == "alliance" || a == "pact" || a == "tribute" || a == "pay" || a == "peaceWePay" || a == "peaceTheyPay"; }
        static bool NeedsGold(string a) { return a == "tribute" || a == "pay" || a == "peaceWePay" || a == "peaceTheyPay"; }
        string RelLine(Dictionary<string, object> o)
        {
            var tr = ((o.ContainsKey("treaties") ? o["treaties"] as List<object> : null) ?? new List<object>()).Select(x => T("dip.type." + Convert.ToString(x, IC))).ToArray();
            int days = I(o, "days");
            return (Mj.B(o, "war", false) ? T("ui.atWar") : T("ui.atPeace")) + (days >= 0 ? " " + T("ui.since", days) : "")
                + " · " + T("ui.trust") + " " + I(o, "trust") + " · " + T("ui.theirGrudge") + " " + I(o, "theirGrudge") + " · " + T("ui.ourGrudge") + " " + I(o, "ourGrudge")
                + (tr.Length > 0 ? " · " + string.Join("، ", tr) : "") + (Mj.B(o, "neighbour", false) ? " · " + T("ui.border") : "");
        }
        void VotesRows(Dictionary<string, object> k, List<RealmRowVM> to)
        {
            foreach (var v in L(k, "votes"))
            {
                var id = S(v, "id"); var mine = S(v, "mine"); bool can = Can("realm.vote");
                R(to, "⚖ " + T("dip.what." + S(v, "what")) + " — " + S(v, "other"), T("ui.voteCount", I(v, "yes"), I(v, "no")) + (mine.Length > 0 ? " · " + T(mine == "yes" ? "ui.youYes" : "ui.youNo") : ""), I(v, "secs") + " " + T("ui.secs"), true,
                  can ? T("ui.voteYes") : "", () => Send("realm.vote", new Dictionary<string, object> { { "id", id }, { "yes", true } }),
                  can ? T("ui.voteNo") : "", () => Send("realm.vote", new Dictionary<string, object> { { "id", id }, { "yes", false } }), null, false);
            }
        }
        void DiploPage(Dictionary<string, object> k, ref string notice, ref string formT, ref string prim, ref string sec, ref bool canP, ref string lt, ref string lt2)
        {
            if (!Mj.B(k, "diploOn", false)) { notice = T("cmd.off"); return; }
            var rel = L(k, "rel"); var props = L(k, "props"); var tr = L(k, "treaties");
            K("flag", T("ui.enemies"), rel.Count(x => Mj.B(x, "war", false)).ToString(IC), "");
            K("handshake", T("ui.treaties"), tr.Count(x => Mj.B(x, "ours", false) && S(x, "type") != "truce").ToString(IC), "");
            K("scale", T("ui.reputation"), I(k, "reputation").ToString(IC), T("ui.repNote"));
            K("send", T("ui.offersIn"), props.Count(x => Mj.B(x, "in", false)).ToString(IC), "");
            if (rel.Count == 0) { notice = T("ui.none"); return; }
            fDipK = Math.Max(0, Math.Min(fDipK, rel.Count - 1));
            var o = rel[fDipK]; var acts = Acts(o);
            fDipAct = Math.Max(0, Math.Min(fDipAct, acts.Length - 1));
            var act = acts[fDipAct];
            bool court = Can("realm.propose") || Can("realm.letter") || Can("realm.declareWar");
            if (court)
            {
                formT = T("ui.dipForm");
                F(T("ui.kingdomT"), S(o, "name") + (Mj.B(o, "player", false) ? "  ♟" : "") + "  (" + S(o, "ruler") + ")", s => { fDipK = (fDipK + s + rel.Count) % rel.Count; fDipAct = 0; dirty = true; }, true);
                F(T("ui.dipAct"), T("dip.act." + act), s => { fDipAct = (fDipAct + s + acts.Length) % acts.Length; dirty = true; }, true);
                if (NeedsDays(act)) F(T("ui.daysT"), fDipDays + " " + T("ui.dayWord"), s => { fDipDays = Math.Max(5, Math.Min(120, fDipDays + 5 * s)); dirty = true; }, false);
                if (NeedsGold(act)) F(T("ui.goldDay"), Num(fDipGold), s => { fDipGold = Math.Max(100, Math.Min(5000, fDipGold + 100 * s)); dirty = true; }, false);
                if (act == "pact")
                {
                    var others = rel.Where(x => S(x, "id") != S(o, "id")).ToList();
                    if (others.Count > 0) { fDipTgt = Math.Max(0, Math.Min(fDipTgt, others.Count - 1)); F(T("ui.pactTarget"), S(others[fDipTgt], "name"), s => { fDipTgt = (fDipTgt + s + others.Count) % others.Count; dirty = true; }, true); }
                }
                if (act == "trade" || act == "nap" || act == "alliance") F(T("ui.secret"), T(fDipSecret ? "ui.yes" : "ui.no"), s => { fDipSecret = !fDipSecret; dirty = true; }, true);
                prim = T(act == "war" ? "ui.declareWar" : act.StartsWith("letter", StringComparison.Ordinal) ? "ui.sendLetter" : "ui.sendOffer");
                canP = act == "war" ? Can("realm.declareWar") : act.StartsWith("peace", StringComparison.Ordinal) ? Can("realm.makePeace") : act.StartsWith("letter", StringComparison.Ordinal) ? Can("realm.letter") : Can("realm.propose");
                if (act == "war" && Can("realm.declareWar"))
                {
                    var trs = ((o.ContainsKey("treaties") ? o["treaties"] as List<object> : null) ?? new List<object>()).Select(x => Convert.ToString(x, IC)).ToList();
                    sec = trs.Any(x => x == "nap" || x == "truce" || x == "alliance") ? T("ui.breakWar") : T("ui.forceWar");
                }
                else if (act.StartsWith("peace", StringComparison.Ordinal) && Can("realm.makePeace")) sec = T("ui.forcePeace");
            }
            // 1) every kingdom: our relation with it
            lt = T("ui.relations");
            for (int i = 0; i < rel.Count; i++)
            {
                var x = rel[i]; int idx = i;
                double ratio = Mj.N(x, "ratio", 1);
                R(nr, S(x, "name") + (Mj.B(x, "player", false) ? "  ♟" : "") + (idx == fDipK ? "  ◎" : ""), RelLine(x), "×" + ratio.ToString("0.0", IC), Mj.B(x, "war", false),
                  court ? T("ui.pick") : "", () => { fDipK = idx; fDipAct = 0; dirty = true; }, "", null, null, idx == fDipK);
            }
            // 2) offers (in: accept / refuse; out: waiting) and votes of the kingdom
            lt2 = T("ui.offers");
            foreach (var p in props)
            {
                var id = S(p, "id"); bool inc = Mj.B(p, "in", false);
                string what = T("dip.type." + S(p, "type")) + (S(p, "target").Length > 0 ? " ← " + S(p, "target") : "") + (I(p, "gold") > 0 ? " · " + Num(I(p, "gold")) + " " + T("ui.perDay") : "") + (I(p, "days") > 0 ? " · " + I(p, "days") + " " + T("ui.dayWord") : "");
                R(nr2, (inc ? "← " : "→ ") + S(p, "with"), what, I(p, "secs") / 60 + " " + T("ui.minutes"), inc,
                  inc && Can("realm.diploAnswer") ? T("ui.accept2") : "", () => Send("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", true } }),
                  inc && Can("realm.diploAnswer") ? T("ui.refuse") : "", () => Send("realm.diploAnswer", new Dictionary<string, object> { { "id", id }, { "yes", false } }), null, false);
            }
            VotesRows(k, nr2);
            if (nr2.Count == 0) R(nr2, T("ui.none"), "", "", false, "", null, "", null, null, false);
        }
        void DiploSend(Dictionary<string, object> k, bool primaryBtn)
        {
            var rel = L(k, "rel"); if (rel.Count == 0) return;
            var o = rel[Math.Max(0, Math.Min(fDipK, rel.Count - 1))]; var acts = Acts(o); var act = acts[Math.Max(0, Math.Min(fDipAct, acts.Length - 1))];
            var kid = S(o, "id");
            if (act == "war")
            {
                var a = new Dictionary<string, object> { { "k", kid } };
                var trs = ((o.ContainsKey("treaties") ? o["treaties"] as List<object> : null) ?? new List<object>()).Select(x => Convert.ToString(x, IC)).ToList();
                if (!primaryBtn) { if (trs.Any(x => x == "nap" || x == "truce" || x == "alliance")) a["break"] = true; else a["force"] = true; }   // the second button: break the oath (still voted) / force without a vote
                Send("realm.declareWar", a); return;
            }
            if (act.StartsWith("peace", StringComparison.Ordinal))
            {
                var a = new Dictionary<string, object> { { "k", kid }, { "days", fDipDays } };
                if (act == "peaceWePay") { a["pay"] = "we"; a["gold"] = fDipGold; } else if (act == "peaceTheyPay") { a["pay"] = "they"; a["gold"] = fDipGold; }
                if (!primaryBtn) a["force"] = true;
                Send("realm.makePeace", a); return;
            }
            if (!primaryBtn) return;
            if (act.StartsWith("letter.", StringComparison.Ordinal)) { Send("realm.letter", new Dictionary<string, object> { { "k", kid }, { "kind", act.Substring(7) } }); return; }
            var args = new Dictionary<string, object> { { "k", kid }, { "type", act }, { "days", fDipDays }, { "gold", fDipGold }, { "secret", fDipSecret } };
            if (act == "pact") { var others = rel.Where(x => S(x, "id") != kid).ToList(); if (others.Count == 0) return; args["target"] = S(others[Math.Max(0, Math.Min(fDipTgt, others.Count - 1))], "id"); }
            Send("realm.propose", args);
        }
        void TreatyPage(Dictionary<string, object> k, ref string notice, ref string lt, ref string lt2)
        {
            if (!Mj.B(k, "diploOn", false)) { notice = T("cmd.off"); return; }
            var tr = L(k, "treaties");
            lt = T("ui.ourTreaties");
            foreach (var t in tr.Where(x => Mj.B(x, "ours", false)).OrderBy(x => S(x, "type") == "truce").ThenBy(x => I(x, "left")))
            {
                var id = S(t, "id"); var type = S(t, "type");
                string with = S(t, "a") == S(k, "name") ? S(t, "b") : S(t, "a");
                string sub = (type == "tribute" ? T("ui.payer") + " " + S(t, "payer") + " · " + Num(I(t, "gold")) + " " + T("ui.perDay") + " · " : "") + (S(t, "target").Length > 0 ? T("ui.against") + " " + S(t, "target") + " · " : "") + I(t, "left") + " " + T("ui.daysLeft");
                R(nr, (Mj.B(t, "secret", false) ? "🔒 " : "") + T("dip.type." + type) + " — " + with, sub, "", false,
                  type != "truce" && Can("realm.cancelTreaty") ? T("ui.cancelTreaty") : "", () => Send("realm.cancelTreaty", new Dictionary<string, object> { { "id", id } }), "", null, null, false);
            }
            if (nr.Count == 0) R(nr, T("ui.none"), "", "", false, "", null, "", null, null, false);
            lt2 = T("ui.worldTreaties");
            foreach (var t in tr.Where(x => !Mj.B(x, "ours", false)))
                R(nr2, (Mj.B(t, "spied", false) ? "🕵 " : "") + T("dip.type." + S(t, "type")) + ": " + S(t, "a") + " — " + S(t, "b"), (S(t, "target").Length > 0 ? T("ui.against") + " " + S(t, "target") + " · " : "") + I(t, "left") + " " + T("ui.daysLeft"), "", Mj.B(t, "spied", false), "", null, "", null, null, false);
            if (nr2.Count == 0) R(nr2, T("ui.none"), "", "", false, "", null, "", null, null, false);
            lt3 = T("ui.dipHistory");
            foreach (var h in L(k, "dipHist"))
            {
                var al = ((h.ContainsKey("args") ? h["args"] as List<object> : null) ?? new List<object>()).Select(x => (object)Convert.ToString(x, IC)).ToArray();
                R(nr3, RealmText.Get(S(h, "key"), ar, al), I(h, "day") == 0 ? T("ui.today") : T("ui.daysAgo", I(h, "day")), "", false, "", null, "", null, null, false);
            }
        }

        List<Dictionary<string, object>> Targets(Dictionary<string, object> k)
        {
            var cap = S(k, "capital");
            return L(k, "fiefs").Where(f => S(f, "id") != cap).OrderBy(f => I(f, "foodDays")).ToList();
        }

        void KingdomPage(Dictionary<string, object> k, Dictionary<string, object> store, ref string notice, ref string formT, ref string prim, ref string sec, ref bool canP, ref string lt, ref string lt2)
        {
            var fiefs = L(k, "fiefs"); var convoys = L(store, "convoys");
            double treasury = Mj.N(store, "treasury", 0), food = Mj.N(store, "food", 0);
            int castleMin = (int)Rule("garrisons", "castleMin", 700), townMin = (int)Rule("garrisons", "townMin", 1500);
            switch (page)
            {
                case "overview":
                    {
                        int men = fiefs.Sum(x => I(x, "garrison")), under = fiefs.Count(x => I(x, "garrison") < (Mj.B(x, "castle", false) ? castleMin : townMin));
                        K("coin", T("ui.treasuryV"), Num(treasury), T("ui.taxV") + " " + (S(k, "tax").Length > 0 ? S(k, "tax") : "0") + "%");
                        K("food", T("ui.granaryV"), Num(food), T("ui.granaryLaw") + " " + (S(k, "granary").Length > 0 ? S(k, "granary") : "0") + "%");
                        K("crown", T("ui.capital"), S(k, "capitalName"), Mj.B(k, "capSiege", false) ? T("ui.siege") : T("ui.garrison") + " " + Num(Mj.N(k, "capGarrison", 0)));
                        K("shield", T("ui.garrison"), Num(men), under + (ar ? " تحت الحد الأدنى" : " below minimum"));
                        lt = T("ui.hungry");
                        foreach (var f in fiefs.Where(x => I(x, "foodDays") < 15 || Mj.B(x, "siege", false)).OrderBy(x => I(x, "foodDays")).Take(12))
                        {
                            var f2 = f; bool sg = Mj.B(f, "siege", false);
                            R(nr, S(f, "name"), (sg ? T("ui.siege") + " · " : "") + I(f, "foodDays") + " " + T("ui.days"), Num(I(f, "food")) + " " + T("ui.food"), true,
                              !sg && Can("realm.sendConvoy") ? T("ui.sendFood") : "", () => { var ts = Targets(k); fTarget = Math.Max(0, ts.FindIndex(y => S(y, "id") == S(f2, "id"))); fFood = Math.Min((int)food, 1000); Pick("convoys"); }, "", null, null, false);
                        }
                        if (nr.Count == 0) R(nr, T("ui.none"), "", "", false, "", null, "", null, null, false);
                        lt2 = T("ui.convoysLive");
                        foreach (var c in convoys) R(nr2, (Mj.B(c, "back", false) ? "↩ " : "→ ") + S(c, "to"), Num(I(c, "food")) + " " + T("ui.food") + " · " + Num(I(c, "gold")) + " " + T("ui.gold") + " · " + I(c, "men") + " " + T("ui.men"), S(c, "goods"), false, "", null, "", null, null, false);
                        var mine = L(k, "myOrders");
                        if (mine.Count > 0)
                        {
                            lt3 = T("ui.myOrders");
                            foreach (var mo in mine)
                            {   // v3: accept / refuse the order; pay / refuse the penalty
                                var mid = S(mo, "id"); var st = S(mo, "state"); bool can = Can("realm.orderAnswer");
                                string a1 = "", a2 = ""; Action x1 = null, x2 = null;
                                if (can && st == "on") { if (!Mj.B(mo, "accepted", false)) { a1 = T("ui.ordAccept"); x1 = () => Send("realm.orderAnswer", new Dictionary<string, object> { { "id", mid }, { "a", "accept" } }); } a2 = T("ui.refuse"); x2 = () => Send("realm.orderAnswer", new Dictionary<string, object> { { "id", mid }, { "a", "refuse" } }); }
                                if (can && st == "due") { a1 = T("ui.ordPay"); x1 = () => Send("realm.orderAnswer", new Dictionary<string, object> { { "id", mid }, { "a", "pay" } }); a2 = T("ui.defy"); x2 = () => Send("realm.orderAnswer", new Dictionary<string, object> { { "id", mid }, { "a", "defy" } }); }
                                string stT = st == "due" ? T("ui.st.due") : st == "defied" ? T("ui.st.defied") : Mj.B(mo, "accepted", false) ? T("ui.st.acc") : T("ui.st.on");
                                R(nr3, T("ord.k." + S(mo, "kind")) + " " + S(mo, "place") + " · " + stT, T("ui.from") + " " + S(mo, "by") + " · " + T("ui.penalty") + ": " + S(mo, "penalty"), T("ui.left") + " " + I(mo, "daysLeft") + " " + T("ui.days"), st != "on" || I(mo, "daysLeft") <= 1, a1, x1, a2, x2, null, false);
                            }
                        }
                        break;
                    }
                case "capital":
                    lt = T("ui.capital");
                    foreach (var f in fiefs.Where(x => !Mj.B(x, "castle", false)))
                    {
                        var id = S(f, "id"); bool cur = id == S(k, "capital"); bool sg = Mj.B(f, "siege", false);
                        R(nr, (cur ? "★ " : "") + S(f, "name"), S(f, "owner") + " · " + (ar ? "رخاء " : "prosperity ") + Num(I(f, "prosperity")) + " · " + T("ui.garrison") + " " + Num(I(f, "garrison")),
                          sg ? T("ui.siege") : "", sg, !cur && !sg && Can("realm.setCapital") ? T("ui.setCapital") : "", () => Send("realm.setCapital", new Dictionary<string, object> { { "s", id } }), "", null, null, false);
                    }
                    break;
                case "treasury":
                    {
                        if (fTax < 0) fTax = (int)Mj.ToD(S(k, "tax"), 0); if (fGran < 0) fGran = (int)Mj.ToD(S(k, "granary"), 0);
                        int maxTax = (int)Rule("realmCommands", "maxTax", 40), maxGran = (int)Rule("realmCommands", "maxGranary", 50);
                        K("coin", T("ui.treasuryV"), Num(treasury), ""); K("food", T("ui.granaryV"), Num(food), "");
                        formT = T("ui.treasury");
                        F(T("ui.taxV"), fTax + "%", s => { fTax = Math.Max(0, Math.Min(maxTax, fTax + s)); dirty = true; }, false);
                        F(T("ui.granaryLaw"), fGran + "%", s => { fGran = Math.Max(0, Math.Min(maxGran, fGran + s)); dirty = true; }, false);
                        prim = T("ui.apply"); canP = Can("realm.setTax");
                        break;
                    }
                case "players":
                    {
                        string[] kinds = { "rally", "defend", "siege", "patrol" };
                        fOrdKind = (fOrdKind % 4 + 4) % 4; var kind = kinds[fOrdKind];
                        var places = kind == "siege" ? L(k, "foes") : L(k, "ours");
                        K("warn", T("ui.penalty"), S(k, "ordPenalty"), "");
                        formT = T("ui.players");
                        F(T("ui.kind"), T("ord.k." + kind), x => { fOrdKind = (fOrdKind + x + 4) % 4; fOrdPlace = 0; dirty = true; }, true);
                        string placeId = "";
                        if (places.Count > 0)
                        {
                            fOrdPlace = (fOrdPlace % places.Count + places.Count) % places.Count;
                            placeId = S(places[fOrdPlace], "id");
                            F(T("ui.place"), S(places[fOrdPlace], "name"), x => { fOrdPlace = fOrdPlace + x; dirty = true; }, true);
                        }
                        F(T("ui.daysT"), fOrdDays.ToString(IC), x => { fOrdDays = Math.Max(2, Math.Min(10, fOrdDays + x)); dirty = true; }, false);
                        // the penalty is the giver's choice (within the Studio's caps); only the king can make it "out of the kingdom"
                        if (fFine < 0) { fFine = I(k, "ordFine"); fRel = I(k, "ordRel"); fInf = I(k, "ordInf"); }
                        int mxF = Math.Max(0, I(k, "ordMaxFine")), mxR = Math.Max(0, I(k, "ordMaxRel")), mxI = Math.Max(0, I(k, "ordMaxInf"));
                        F(T("ui.fine"), Num(fFine), x => { fFine = Math.Max(0, Math.Min(mxF, fFine + 1000 * x)); dirty = true; }, false);
                        F(T("ui.relDown"), fRel.ToString(IC), x => { fRel = Math.Max(0, Math.Min(mxR, fRel + 5 * x)); dirty = true; }, false);
                        F(T("ui.infDown"), fInf.ToString(IC), x => { fInf = Math.Max(0, Math.Min(mxI, fInf + 10 * x)); dirty = true; }, false);
                        // v3: what happens if he refuses to pay: the king decides then / out of the kingdom / out + war (king only)
                        bool kingHere = ViewerIs("king");
                        var bigs = new List<string> { "" }; if (Mj.B(k, "ordExpel", true)) bigs.Add("expel"); if (Mj.B(k, "ordWar", true)) bigs.Add("war");
                        fBig = (fBig % bigs.Count + bigs.Count) % bigs.Count;
                        if (kingHere) F(T("ui.bigPen"), T(bigs[fBig] == "war" ? "ord.big.war" : bigs[fBig] == "expel" ? "ord.big.expel" : "ord.big.ask"), x => { fBig = fBig + x; dirty = true; }, true);
                        bool can = Can("realm.orderPlayer") && placeId.Length > 0;
                        lt = T("ui.players");
                        foreach (var pl in L(k, "players"))
                        {
                            var hid = S(pl, "id"); var pid = placeId; var kd = kind; int dd = fOrdDays, ff = fFine, fr = fRel, fi = fInf; string fe = kingHere ? bigs[fBig] : "";
                            R(nr, (Mj.B(pl, "player", false) ? "♟ " : "") + S(pl, "name"), S(pl, "clan") + " · " + Num(I(pl, "men")) + " " + T("ui.men"), I(pl, "orders") > 0 ? I(pl, "orders") + " " + T("ui.ordersOn") : "", false,
                              can ? T("ui.order") : "", () => Send("realm.orderPlayer", new Dictionary<string, object> { { "hero", hid }, { "kind", kd }, { "s", pid }, { "days", dd }, { "fine", ff }, { "rel", fr }, { "inf", fi }, { "big", fe } }), "", null, null, false);
                        }
                        if (nr.Count == 0) R(nr, T("ui.none"), "", "", false, "", null, "", null, null, false);
                        lt2 = T("ui.ordersOn");
                        foreach (var po in L(k, "playerOrders"))
                        {
                            var oid = S(po, "id"); var st = S(po, "state");
                            string stT = st == "due" ? T("ui.st.due") : st == "defied" ? T("ui.st.defied") : Mj.B(po, "accepted", false) ? T("ui.st.acc") : T("ui.st.on");
                            string a1 = "", a2 = ""; Action x1 = null, x2 = null;
                            if (st == "defied")
                            {   // the king decides: expel / war; the marshal (or the king) can double the penalty or forgive
                                if (kingHere && Mj.B(k, "ordExpel", true) && Can("realm.orderPunish")) { a1 = T("ui.doExpel"); x1 = () => Send("realm.orderPunish", new Dictionary<string, object> { { "id", oid }, { "a", "expel" } }); }
                                if (kingHere && Mj.B(k, "ordWar", true) && Can("realm.orderPunish")) { a2 = T("ui.doWar"); x2 = () => Send("realm.orderPunish", new Dictionary<string, object> { { "id", oid }, { "a", "war" } }); }
                                if (a1.Length == 0 && Can("realm.orderPunish")) { a1 = T("ui.doDouble"); x1 = () => Send("realm.orderPunish", new Dictionary<string, object> { { "id", oid }, { "a", "double" } }); }
                                if (a2.Length == 0 && Can("realm.cancelPlayerOrder")) { a2 = T("ui.forgive"); x2 = () => Send("realm.cancelPlayerOrder", new Dictionary<string, object> { { "id", oid } }); }
                            }
                            else if (Can("realm.cancelPlayerOrder")) { a1 = st == "on" ? T("ui.cancel") : T("ui.forgive"); x1 = () => Send("realm.cancelPlayerOrder", new Dictionary<string, object> { { "id", oid } }); }
                            R(nr2, (Mj.B(po, "ai", false) ? "" : "♟ ") + S(po, "hero"), T("ord.k." + S(po, "kind")) + " " + S(po, "place") + " · " + S(po, "penalty") + " · " + stT, T("ui.left") + " " + I(po, "daysLeft") + " " + T("ui.days"), st != "on",
                              a1, x1, a2, x2, null, false);
                        }
                        break;
                    }
                case "politics":
                    {
                        int avg = I(k, "loyaltyAvg");
                        K("scale", T("ui.loyaltyAvg"), avg + "/100", avg < I(k, "electAt") ? T("ui.election") : "");
                        K("coin", T("ui.taxV"), I(k, "tax") + "%", "");
                        if (k.ContainsKey("coupShare")) K("flag", T("ui.yourSide"), I(k, "coupShare") + "%", "");
                        bool coup = Can("realm.coup") && k.ContainsKey("coupShare"), elect = Can("realm.callElection");
                        if (coup || elect) { formT = T("ui.politics"); prim = coup ? T("ui.coup") : ""; canP = coup; sec = elect ? T("ui.election") : ""; }
                        lt = Mj.B(k, "diploOn", false) ? "" : T("ui.diplomacy");
                        if (Mj.B(k, "diploOn", false)) { VotesRows(k, nr); if (nr.Count > 0) lt = T("ui.votes"); }
                        else foreach (var o in L(k, "kingdoms"))
                        {
                            var id = S(o, "id"); bool war = Mj.B(o, "war", false);
                            R(nr, S(o, "name"), (ar ? "قوة " : "strength ") + Num(I(o, "strength")), war ? T("ui.atWar") : T("ui.atPeace"), war,
                              war ? (Can("realm.makePeace") ? T("ui.makePeace") : "") : (Can("realm.declareWar") ? T("ui.declareWar") : ""),
                              () => Send(war ? "realm.makePeace" : "realm.declareWar", new Dictionary<string, object> { { "k", id } }), "", null, null, false);
                        }
                        var loy = L(k, "loyalty");
                        if (loy.Count > 0)
                        {
                            lt2 = T("ui.clansLoyalty");
                            foreach (var c in loy) R(nr2, S(c, "name") + (Mj.B(c, "player", false) ? "  ♟" : ""), T("ui.tier") + " " + I(c, "tier"), I(c, "loyalty") + "/100", I(c, "loyalty") < 35, "", null, "", null, null, false);
                        }
                        break;
                    }
                case "diplomacy": DiploPage(k, ref notice, ref formT, ref prim, ref sec, ref canP, ref lt, ref lt2); break;
                case "treaties": TreatyPage(k, ref notice, ref lt, ref lt2); break;
                case "war":
                    {
                        var enemies = ((k.ContainsKey("enemies") ? k["enemies"] as List<object> : null) ?? new List<object>()).Select(x => Convert.ToString(x, IC)).ToList();
                        var armies = L(k, "armies");
                        K("flag", T("ui.warTarget"), S(k, "warTargetName").Length > 0 ? S(k, "warTargetName") : "—", S(k, "warBy") == "ai" ? (ar ? "اختيار الذكاء الاصطناعي" : "chosen by the AI") : "");
                        K("kingdom", T("ui.enemies"), enemies.Count.ToString(IC), string.Join("، ", enemies.Take(3).ToArray()));
                        K("troops", T("ui.armies"), armies.Count.ToString(IC), Num(armies.Sum(x => I(x, "men"))) + " " + T("ui.men"));
                        K("shield", T("ui.freeLords"), I(k, "freeLords").ToString(IC), "");
                        if (enemies.Count == 0) notice = T("ui.noWar");
                        bool cmd = Can("realm.warTarget");
                        if (cmd) { formT = T("ui.warTarget") + ": " + (S(k, "warTargetName").Length > 0 ? S(k, "warTargetName") : "—"); sec = S(k, "warTarget").Length > 0 ? T("ui.clearTarget") : ""; prim = I(k, "warOrders") > 0 ? T("ui.cancelOrders") + " (" + I(k, "warOrders") + ")" : ""; canP = I(k, "warOrders") > 0; }
                        // 1) enemy strongholds: target / call an army
                        lt = T("ui.foes");
                        foreach (var f in L(k, "foes"))
                        {
                            var id = S(f, "id"); bool sg = Mj.B(f, "siege", false);
                            R(nr, (Mj.B(f, "castle", false) ? (ar ? "قلعة " : "Castle ") : "") + S(f, "name") + (id == S(k, "warTarget") ? "  ◎" : ""), S(f, "owner") + " · " + T("ui.defence") + " " + Num(I(f, "defence")),
                              sg ? T("ui.siege") : "", sg,
                              cmd ? T("ui.setTarget") : "", () => Send("realm.warTarget", new Dictionary<string, object> { { "s", id } }),
                              Can("realm.callArmy") ? T("ui.callArmy") : "", () => Send("realm.callArmy", new Dictionary<string, object> { { "s", id } }), null, false);
                        }
                        if (nr.Count == 0) R(nr, T("ui.none"), "", "", false, "", null, "", null, null, false);
                        // 2) our strongholds: patrol / rally / bandits, or defend / defence army when besieged
                        lt2 = T("ui.ours");
                        foreach (var f in L(k, "ours"))
                        {
                            var id = S(f, "id"); bool sg = Mj.B(f, "siege", false), border = Mj.B(f, "border", false);
                            string sub = T("ui.garrison") + " " + Num(I(f, "garrison")) + (border ? " · " + T("ui.border") : "") + (I(f, "orders") > 0 ? " · " + I(f, "orders") + " " + T("ui.ordersOn") : "");
                            if (sg)
                            {
                                R(nr2, S(f, "name"), sub, T("ui.siege"), true,
                                  Can("realm.defend") ? T("ui.defendIt") : "", () => Send("realm.defend", new Dictionary<string, object> { { "s", id } }),
                                  Can("realm.defenseArmy") ? T("ui.defArmy") : "", () => Send("realm.defenseArmy", new Dictionary<string, object> { { "s", id } }), null, false);
                            }
                            else
                            {
                                R(nr2, S(f, "name"), sub, "", false,
                                  Can("realm.patrol") ? T("ui.patrolIt") : "", () => Send("realm.patrol", new Dictionary<string, object> { { "s", id } }),
                                  Can("realm.rally") ? T("ui.rallyIt") : "", () => Send("realm.rally", new Dictionary<string, object> { { "s", id } }), null, false);
                                Third(nr2, Can("realm.hunt") ? T("ui.huntIt") : "", () => Send("realm.hunt", new Dictionary<string, object> { { "s", id } }));
                            }
                        }
                        // 3) our armies (besiege the target / disband) and enemy villages (raid)
                        lt3 = T("ui.ourArmies");
                        var tgt = S(k, "warTarget");
                        foreach (var a in armies)
                        {
                            var lid = S(a, "leaderId"); bool pl = Mj.B(a, "player", false);
                            R(nr3, "⚔ " + S(a, "leader"), I(a, "parties") + (ar ? " أحزاب · " : " parties · ") + Num(I(a, "men")) + " " + T("ui.men"), S(a, "to"), false,
                              !pl && tgt.Length > 0 && Can("realm.armySiege") ? T("ui.siegeTarget") : "", () => Send("realm.armySiege", new Dictionary<string, object> { { "army", lid }, { "s", tgt } }),
                              !pl && Can("realm.disbandArmy") ? T("ui.disband") : "", () => Send("realm.disbandArmy", new Dictionary<string, object> { { "army", lid } }), null, false);
                        }
                        foreach (var vl in L(k, "foeVillages"))
                        {
                            var id = S(vl, "id");
                            R(nr3, S(vl, "name"), S(vl, "owner"), "", false, Can("realm.raid") ? T("ui.raidIt") : "", () => Send("realm.raid", new Dictionary<string, object> { { "s", id } }), "", null, null, false);
                        }
                        break;
                    }
                case "spend":
                    {
                        K("coin", T("ui.treasuryV"), Num(treasury), "");
                        K("shield", T("ui.wagesWeek"), Num(Mj.N(k, "wagesWeek", 0)), "");
                        var cl = L(k, "clans");
                        formT = T("ui.grant");
                        if (cl.Count > 0)
                        {
                            fClan = Math.Max(0, Math.Min(fClan, cl.Count - 1));
                            var t = cl[fClan];
                            F(T("ui.clanT"), S(t, "name") + "  (" + T("ui.tier") + " " + I(t, "tier") + ")", s => { fClan = (fClan + s + cl.Count) % cl.Count; dirty = true; }, true);
                        }
                        F(T("ui.amount"), Num(fGrant), s => { fGrant = Math.Max(1000, Math.Min(Math.Max(1000, (int)treasury), fGrant + 1000 * s)); dirty = true; }, false);
                        prim = T("ui.giveGrant"); canP = Can("realm.grant") && cl.Count > 0 && treasury >= fGrant;
                        sec = Can("realm.payGarrisons") ? T("ui.payWeek") + " (" + Num(Mj.N(k, "wagesWeek", 0)) + ")" : "";
                        lt = T("ui.mercs");
                        foreach (var m in L(k, "mercs"))
                        {
                            var id = S(m, "id"); int cost = I(m, "cost");
                            R(nr, S(m, "name"), T("ui.tier") + " " + I(m, "tier") + " · " + Num(I(m, "men")) + " " + T("ui.men"), Num(cost), false,
                              Can("realm.hireMercs") && treasury >= cost ? T("ui.hire") : "", () => Send("realm.hireMercs", new Dictionary<string, object> { { "clan", id } }), "", null, null, false);
                        }
                        if (nr.Count == 0) R(nr, T("ui.none"), "", "", false, "", null, "", null, null, false);
                        break;
                    }
                case "convoys":
                    {
                        var ts = Targets(k);
                        if (ts.Count == 0) { notice = T("ui.none"); break; }
                        fTarget = Math.Max(0, Math.Min(fTarget, ts.Count - 1));
                        var t = ts[fTarget];
                        formT = T("ui.convoys");
                        F(T("ui.to"), S(t, "name") + "  (" + I(t, "foodDays") + " " + T("ui.days") + ")", s => { fTarget = (fTarget + s + ts.Count) % ts.Count; dirty = true; }, true);
                        F(T("ui.food"), Num(fFood), s => { fFood = Math.Max(0, Math.Min((int)food, fFood + 100 * s)); dirty = true; }, false);
                        F(T("ui.gold"), Num(fGold), s => { fGold = Math.Max(0, Math.Min((int)treasury, fGold + 500 * s)); dirty = true; }, false);
                        F(T("ui.escort"), fEscort + " " + T("ui.men"), s => { fEscort = Math.Max(20, Math.Min(500, fEscort + 10 * s)); dirty = true; }, false);
                        prim = T("ui.send"); canP = Can("realm.sendConvoy") && !Mj.B(k, "capSiege", false) && (fFood > 0 || fGold > 0 || fGoods.Values.Any(v => v > 0));
                        lt = T("ui.goods");
                        foreach (var g in L(k, "goods"))
                        {
                            var id = S(g, "id"); int have; fGoods.TryGetValue(id, out have); int stock = I(g, "stock");
                            R(nr, S(g, "name"), (ar ? "في السوق " : "in market ") + Num(stock) + " · " + Num(I(g, "price")) + (ar ? " للواحدة" : " each"), have > 0 ? "× " + have : "", false,
                              "+", () => { int h; fGoods.TryGetValue(id, out h); fGoods[id] = Math.Min(stock, h + 5); dirty = true; },
                              have > 0 ? "−" : "", () => { int h; fGoods.TryGetValue(id, out h); fGoods[id] = Math.Max(0, h - 5); dirty = true; }, null, have > 0);
                        }
                        lt2 = T("ui.convoysLive");
                        foreach (var c in convoys) R(nr2, (Mj.B(c, "back", false) ? "↩ " : "→ ") + S(c, "to"), Num(I(c, "food")) + " " + T("ui.food") + " · " + Num(I(c, "gold")) + " " + T("ui.gold") + " · " + I(c, "men") + " " + T("ui.men"), S(c, "goods"), false, "", null, "", null, null, false);
                        break;
                    }
                case "fiefs":
                    lt = T("ui.fiefs");
                    foreach (var f in fiefs.OrderBy(x => Mj.B(x, "castle", false)).ThenBy(x => S(x, "name")))
                    {
                        var fid = S(f, "id"); bool castle = Mj.B(f, "castle", false), sg = Mj.B(f, "siege", false); int g = I(f, "garrison"), min = castle ? castleMin : townMin, days = I(f, "foodDays");
                        R(nr, (castle ? (ar ? "قلعة " : "Castle ") : "") + S(f, "name"),
                          S(f, "owner") + " · " + T("ui.garrison") + " " + Num(g) + "/" + Num(min) + " · " + (days >= 999 ? "+" + Mj.N(f, "foodChange", 0).ToString("0.#", IC) : days + " " + T("ui.days")) + " · " + (ar ? "ولاء " : "loyalty ") + I(f, "loyalty"),
                          sg ? T("ui.siege") : (ar ? "رخاء " : "prosp. ") + Num(I(f, "prosperity")), sg || g < min || days < 10,
                          sg && Can("realm.defend") ? T("ui.defendIt") : "", () => Send("realm.defend", new Dictionary<string, object> { { "s", fid } }), "", null, null, false);
                    }
                    break;
                case "roads":
                    {
                        var roads = D(k, "roads");
                        lt = T("ui.supply");
                        foreach (var r in L(roads, "supply")) R(nr, S(r, "from") + "  →  " + S(r, "to"), S(r, "goods"), "", false, "", null, "", null, null, false);
                        lt2 = T("ui.trade");
                        foreach (var r in L(roads, "trade")) R(nr2, S(r, "from") + "  ⇄  " + S(r, "to"), S(r, "goods"), "", false, "", null, "", null, null, false);
                        if (nr.Count == 0 && nr2.Count == 0) notice = T("ui.none");
                        break;
                    }
                case "offices":
                    {
                        var offices = D(k, "offices") ?? new Dictionary<string, object>();
                        lt = T("ui.offices");
                        foreach (var o in RealmCommands.Offices)
                        {
                            var off = o; var who = S(offices, o);
                            R(nr, T("role." + o), who.Length > 0 ? who : T("ui.empty"), "", false,
                              Can("realm.appoint") ? T("ui.appoint") : "", () => { offPick = off; dirty = true; },
                              who.Length > 0 && Can("realm.dismiss") ? T("ui.dismiss") : "", () => Send("realm.dismiss", new Dictionary<string, object> { { "office", off } }), null, offPick == o);
                        }
                        if (offPick.Length > 0)
                        {
                            lt2 = T("ui.appoint") + ": " + T("role." + offPick);
                            foreach (var l in L(k, "lords"))
                            {
                                var hid = S(l, "id"); var off = offPick;
                                R(nr2, S(l, "name"), S(l, "clan"), "", false, T("ui.appoint"), () => { Send("realm.appoint", new Dictionary<string, object> { { "office", off }, { "hero", hid } }); offPick = ""; }, "", null, null, false);
                            }
                        }
                        break;
                    }
            }
        }

        string PState(Dictionary<string, object> p)
        {
            var st = S(p, "state");
            if (st.Length == 0) return Mj.B(p, "with", false) ? T("ui.following") : "";
            return st == "free" ? "" : T("ui.ps." + st);
        }
        void ClanPage(Dictionary<string, object> cv, ref string notice, ref string formT, ref string prim, ref string sec, ref bool canP, ref string lt, ref string lt2)
        {
            var parties = L(cv, "parties"); var cars = L(cv, "caravans");
            int carMax = I(cv, "carMax");
            bool leader = Can("clan.gather");
            switch (page)
            {
                case "clan":
                    K("coin", ar ? "خزانة العشيرة" : "Clan gold", Num(Mj.N(cv, "gold", 0)), ar ? "فلوس قائد العشيرة" : "the clan leader's gold");
                    K("star", T("ui.tier"), I(cv, "tier").ToString(IC), ar ? "كل مستوى بيزود قافلة" : "each tier adds a caravan");
                    K("inv", T("ui.caravans"), cars.Count + " / " + carMax, "");
                    K("kingdom", ar ? "المملكة" : "Kingdom", S(cv, "kingdom").Length > 0 ? S(cv, "kingdom") : "—", Mj.B(cv, "merc", false) ? (ar ? "مرتزقة" : "mercenary") : "");
                    lt = T("ui.army");
                    foreach (var p in parties) R(nr, S(p, "name"), I(p, "men") + " " + T("ui.men"), PState(p), S(p, "state") == "broken", "", null, "", null, null, false);
                    if (parties.Count == 0) R(nr, T("ui.none"), "", "", false, "", null, "", null, null, false);
                    break;
                case "army":
                    {
                        int men = parties.Where(x => armyPick.Contains(S(x, "id"))).Sum(x => I(x, "men"));
                        K("troops", T("ui.army"), Num(men), armyPick.Count + (ar ? " أحزاب مختارة" : " parties picked"));
                        formT = T("ui.army");
                        prim = T("ui.gather"); canP = leader && armyPick.Count > 0;
                        sec = Mj.B(cv, "gathered", false) && leader ? T("ui.release") : "";
                        lt = ar ? "اختار الأحزاب اللي هتمشي ورا القائد" : "Pick the parties that will follow the leader";
                        foreach (var p in parties)
                        {
                            var id = S(p, "id"); bool on = armyPick.Contains(id);
                            R(nr, S(p, "name"), I(p, "men") + " " + T("ui.men"), PState(p), S(p, "state") == "broken", "", null, "", null,
                              () => { if (!armyPick.Remove(id)) armyPick.Add(id); dirty = true; }, on);
                        }
                        if (parties.Count == 0) notice = T("ui.none");
                        break;
                    }
                case "caravans":
                    {
                        var town = S(cv, "town");
                        K("inv", T("ui.caravans"), cars.Count + " / " + carMax, "");
                        K("coin", T("ui.cost"), Num(Mj.N(cv, "carCost", 0)), "");
                        K("castle", T("ui.inTown"), town.Length > 0 ? town : "—", town.Length > 0 ? "" : (ar ? "ادخل مدينة عشان تطلع قافلة" : "enter a town to form one"));
                        formT = T("ui.caravans"); prim = T("ui.newCaravan");
                        canP = leader && town.Length > 0 && cars.Count < carMax && Mj.N(cv, "gold", 0) >= Mj.N(cv, "carCost", 0);
                        lt = T("ui.caravans");
                        foreach (var c in cars) R(nr, S(c, "name"), S(c, "home"), Num(I(c, "gold")) + (ar ? " دينار" : " denars"), false, "", null, "", null, null, false);
                        if (cars.Count == 0) R(nr, T("ui.none"), "", "", false, "", null, "", null, null, false);
                        break;
                    }
                case "contracts":
                    if (S(cv, "kingdom").Length > 0) { notice = Mj.B(cv, "merc", false) ? T("ui.mercFor") + " " + S(cv, "kingdom") : RealmText.Get("clan.inkingdom", ar); break; }
                    lt = T("ui.contracts");
                    notice = T("ui.contractHelp");
                    foreach (var o in L(cv, "offers"))
                    {
                        var id = S(o, "id");
                        var en = ((o.ContainsKey("enemies") ? o["enemies"] as List<object> : null) ?? new List<object>()).Select(x => Convert.ToString(x, IC)).ToArray();
                        string sub = T("ui.cKing", S(o, "ruler")) + " · " + (en.Length > 0 ? T("ui.cWar", string.Join("، ", en)) : T("ui.noWar")) + " · " + T("ui.cClans", I(o, "clans"), I(o, "cap") > 0 ? I(o, "cap").ToString(IC) : "∞") + " · " + T("ui.cStr", Num(I(o, "strength")));
                        R(nr, S(o, "name"), sub, T("ui.cPay", I(o, "pay")), false, leader ? T("ui.accept") : "", () => Send("clan.contract", new Dictionary<string, object> { { "kingdom", id } }), "", null, null, false);
                    }
                    if (nr.Count == 0) notice = T("ui.contractHelp") + "\n" + T("ui.noOffers");
                    break;
            }
        }
    }
}

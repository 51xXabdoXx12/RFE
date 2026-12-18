// =====================================================================================================================
//  system/RealmHerald.cs  v1 (16/12/2026) — Ahmed 16/12: the kingdoms' messages in the MIDDLE of the screen, not in the chat
//  line at the bottom left. Players' games only.
//
//  Every notice from the server (RealmCommands notes) has a kind:
//    center  the text in the middle of the screen (the game's own "quick information" strip), with the portrait of the
//            hero who speaks (a king, a marshal ...) when the server names him; also kept in the chat line for later.
//    letter  a letter window (title + text + one button), only on the campaign map, one at a time; it closes by itself
//            after letterSeconds (the text stays in the chat line).
//    ask     the same window with two buttons; each button sends an order back to the server (accept / refuse a treaty,
//            vote yes / no, accept / refuse the king's order, pay / refuse a penalty).
//    chat    the chat line only (convoys, treasury ...).
//  A notice without a kind gets one from its key (ord.* / war.* / dip.* / ev.* -> center, conv.* -> chat ...).
//  Every text is shown in the game's own language (RealmText: Arabic game -> Arabic, else English).
//  Windows wait while the player is in a battle / a menu and are shown on the map; one that waited more than 10 minutes
//  is dropped (its text is still in the chat line). Nothing here changes the game: it only shows text and sends orders.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Aurelion.Core
{
    public static class RealmHerald
    {
        public const string Version = "1";
        sealed class Pop { public string Title, Text, YesText, NoText, YesType, NoType; public Dictionary<string, object> YesArgs, NoArgs; public bool Ask; public DateTime At; public string From; }
        sealed class Mid { public string Text, From; public int Ms; }
        static readonly Queue<Mid> mids = new Queue<Mid>();
        static readonly List<Pop> pops = new List<Pop>();
        static readonly Queue<KeyValuePair<string, uint>> chat = new Queue<KeyValuePair<string, uint>>();
        static DateTime nextMid = DateTime.MinValue, nextPop = DateTime.MinValue;
        static bool popOpen; static int errors;

        static string KindOf(string key)
        {
            if (string.IsNullOrEmpty(key)) return "chat";
            if (key.StartsWith("conv.", StringComparison.Ordinal) || key.StartsWith("spend.", StringComparison.Ordinal) || key.StartsWith("tax.", StringComparison.Ordinal)
                || key.StartsWith("granary.", StringComparison.Ordinal) || key.StartsWith("clan.", StringComparison.Ordinal)) return "chat";
            if (key.StartsWith("ord.", StringComparison.Ordinal) || key.StartsWith("war.", StringComparison.Ordinal) || key.StartsWith("dip.", StringComparison.Ordinal)
                || key.StartsWith("ev.", StringComparison.Ordinal) || key.StartsWith("pol.", StringComparison.Ordinal) || key.StartsWith("cap.", StringComparison.Ordinal)
                || key.StartsWith("office.", StringComparison.Ordinal) || key.StartsWith("court.", StringComparison.Ordinal)) return "center";
            return "chat";
        }
        static bool Ar { get { return RealmText.Arabic; } }
        static string T(string key, params object[] a) { return RealmText.Get(key, Ar, a); }
        static Dictionary<string, object> Dict(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v as Dictionary<string, object> : null; }

        // a note from the server (RealmCommands.Client.Got, gateway thread)
        public static void Take(Dictionary<string, object> n)
        {
            var key = Mj.S(n, "key", "");
            var args = RealmCommands.Client.ArgsOf(n);
            var kind = Mj.S(n, "kind", "");
            if (kind.Length == 0) kind = KindOf(key);
            var from = Mj.S(n, "from", "");
            var text = RealmText.Get(key, Ar, args);
            if (text.Length == 0) return;
            // the chat line always keeps it (to read it again later)
            lock (chat) chat.Enqueue(new KeyValuePair<string, uint>((kind == "chat" ? "" : "✦ ") + text, kind == "letter" || kind == "ask" ? 0xFFF7D774u : kind == "center" ? 0xFFA9C4ECu : 0xFFF7F2E0u));
            if (kind == "center") { lock (mids) { if (mids.Count < 8) mids.Enqueue(new Mid { Text = text, From = from, Ms = Math.Min(9000, 2500 + text.Length * 45) }); } return; }
            if (kind != "letter" && kind != "ask") return;
            // a letter variant (dip.l.peace.2) uses the title / buttons of its base key (dip.l.peace.t / .y / .n)
            var bk = key; int dot = key.LastIndexOf('.'); int dummy;
            if (dot > 0 && int.TryParse(key.Substring(dot + 1), out dummy)) bk = key.Substring(0, dot);
            Func<string, string> X = suf => RealmText.Has(key + suf) ? key + suf : RealmText.Has(bk + suf) ? bk + suf : null;
            var title = X(".t") != null ? RealmText.Get(X(".t"), Ar, args) : T(kind == "ask" ? "herald.askTitle" : "herald.letterTitle");
            var p = new Pop { Title = title, Text = text, At = DateTime.UtcNow, From = from, Ask = kind == "ask" };
            var yes = Dict(n, "yes"); var no = Dict(n, "no");
            if (yes != null) { p.YesType = Mj.S(yes, "type", ""); p.YesArgs = Dict(yes, "args") ?? new Dictionary<string, object>(); }
            if (no != null) { p.NoType = Mj.S(no, "type", ""); p.NoArgs = Dict(no, "args") ?? new Dictionary<string, object>(); }
            p.YesText = X(".y") != null ? T(X(".y")) : T(p.Ask ? "herald.yes" : "herald.ok");
            p.NoText = X(".n") != null ? T(X(".n")) : T("herald.no");
            lock (pops) { if (pops.Count < 12) pops.Add(p); }
            // the letter also shows in the middle at once (the window itself waits for the map)
            lock (mids) { if (mids.Count < 8) mids.Enqueue(new Mid { Text = title, From = from, Ms = 2500 }); }
        }
        // the result of the player's own order (local)
        public static void Local(string text, bool ok)
        {
            if (string.IsNullOrEmpty(text)) return;
            lock (chat) chat.Enqueue(new KeyValuePair<string, uint>(text, ok ? 0xFFA9C4ECu : 0xFFE56B6Fu));
            lock (mids) { if (mids.Count < 8) mids.Enqueue(new Mid { Text = text, From = "", Ms = 2500 }); }
        }

        // every frame on the player's game (RealmCommands.Client.Tick, game thread)
        public static void Tick(string place)
        {
            if (errors > 30) return;
            try
            {
                lock (chat) while (chat.Count > 0) { var c = chat.Dequeue(); try { InformationManager.DisplayMessage(new InformationMessage(c.Key, Color.FromUint(c.Value))); } catch { } }
                var now = DateTime.UtcNow;
                if (now >= nextMid)
                {
                    Mid m = null; lock (mids) if (mids.Count > 0) m = mids.Dequeue();
                    if (m != null) { nextMid = now.AddMilliseconds(Math.Max(1800, m.Ms * 0.6)); ShowMid(m); }
                }
                bool onMap = place != null && place.StartsWith("MapState", StringComparison.Ordinal);
                if (popOpen || !onMap || now < nextPop) return;
                Pop p = null;
                lock (pops)
                {
                    pops.RemoveAll(x => (now - x.At).TotalMinutes > 10);
                    if (pops.Count > 0) { p = pops[0]; pops.RemoveAt(0); }
                }
                if (p == null) return;
                bool busyUi = false; try { busyUi = InformationManager.IsAnyInquiryActive(); } catch { }
                if (busyUi) { lock (pops) pops.Insert(0, p); nextPop = now.AddSeconds(3); return; }
                ShowPop(p);
            }
            catch (Exception e) { if (++errors <= 5) Log.W("RealmHerald: " + (e.InnerException ?? e).Message); }
        }

        static BasicCharacterObject Face(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return null;
            try { var h = TaleWorlds.CampaignSystem.Hero.Find(heroId); return h == null ? null : h.CharacterObject; } catch { return null; }
        }
        static void ShowMid(Mid m)
        {
            try { MBInformationManager.AddQuickInformation(new TextObject(m.Text, null), m.Ms, Face(m.From), null, ""); }
            catch (Exception e) { if (++errors <= 5) Log.W("RealmHerald center: " + (e.InnerException ?? e).Message); }
        }
        // the window's data, built by reflection: its constructor's last parameters are Func<ValueTuple<bool,string>>, and the
        // Studio's build (csc C# 5, .NET Framework 4) does not reference System.ValueTuple (build error 16/12)
        static InquiryData Inquiry(string title, string text, bool ask, string yesT, string noT, Action yes, Action no, float secs, Action timeout)
        {
            System.Reflection.ConstructorInfo best = null;
            foreach (var c in typeof(InquiryData).GetConstructors())
            {
                var ps = c.GetParameters();
                if (ps.Length >= 8 && ps[0].ParameterType == typeof(string) && ps[6].ParameterType == typeof(Action) && (best == null || ps.Length > best.GetParameters().Length)) best = c;
            }
            if (best == null) throw new InvalidOperationException("no InquiryData constructor");
            var pr = best.GetParameters(); var a = new object[pr.Length];
            for (int i = 0; i < pr.Length; i++) a[i] = pr[i].HasDefaultValue ? pr[i].DefaultValue : (pr[i].ParameterType.IsValueType ? Activator.CreateInstance(pr[i].ParameterType) : null);
            a[0] = title; a[1] = text; a[2] = true; a[3] = ask; a[4] = yesT; a[5] = noT; a[6] = yes; a[7] = no;
            for (int i = 8; i < pr.Length; i++)
            {
                var n = pr[i].Name ?? "";
                if (n == "soundEventPath") a[i] = "";
                else if (n == "expireTime" && pr[i].ParameterType == typeof(float)) a[i] = secs;
                else if (n == "timeoutAction" && pr[i].ParameterType == typeof(Action)) a[i] = timeout;
            }
            return (InquiryData)best.Invoke(a);
        }
        static void ShowPop(Pop p)
        {
            float secs = 90f; try { var r = GameRules.Active("realmCommands"); if (r != null) secs = (float)Math.Max(20, Math.Min(600, Mj.N(r, "letterSeconds", 90))); } catch { }
            Action close = () => { popOpen = false; nextPop = DateTime.UtcNow.AddSeconds(1.5); };
            Action yes = () => { close(); if (!string.IsNullOrEmpty(p.YesType)) RealmCommands.Client.Order(p.YesType, p.YesArgs); };
            Action no = () => { close(); if (!string.IsNullOrEmpty(p.NoType)) RealmCommands.Client.Order(p.NoType, p.NoArgs); };
            var who = "";
            try { var f = string.IsNullOrEmpty(p.From) ? null : TaleWorlds.CampaignSystem.Hero.Find(p.From); if (f != null) who = "\n\n— " + f.Name + (f.Clan != null && f.Clan.Kingdom != null && f.Clan.Kingdom.Leader == f ? ", " + T("herald.kingOf", f.Clan.Kingdom.Name.ToString()) : ""); } catch { }
            try
            {
                popOpen = true;
                InformationManager.ShowInquiry(Inquiry(p.Title, p.Text + who, p.Ask, p.YesText, p.NoText, yes, no, secs, close), false, false);
            }
            catch (Exception e) { popOpen = false; if (++errors <= 5) Log.W("RealmHerald window: " + (e.InnerException ?? e).Message); }
        }
    }
}

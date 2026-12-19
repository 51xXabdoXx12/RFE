// =====================================================================================
//  system/UiStart.cs — شاشات البداية بتصميم أوريليون (30/11)
//  من «العب» في اللانشر لحد ما اللاعب يدخل العالم بس، والباقي كله شاشات اللعبة زي ما هي:
//    - شاشة التحميل بتاعتنا (AurChooserWait في أول التشغيل، وAurLoadingWindow وإنت داخل العالم)
//    - اختيار الشخصية (شخصية واحدة لكل لاعب) في Slots.cs
//    - إنشاء الشخصية: الشعب، الحكاية، الشكل، الراية، الاسم، المراجعة (CharacterCreation*, FaceGen*, BannerEditor)
//    - رسالة الترحيب في نص الشاشة أول ما يوصل الخريطة (AurWelcome)
//  الشاشات في GUI\AurelionScreens، وبتتسجّل بالاسم من قايمة ثابتة (Allowed) بس: أي ملف تاني في الفولدر
//  (زي ملفات قديمة فاضلة عند لاعب من نسخة قديمة) بيتساب ومش بيتسجّل، فمفيش شاشة تانية من شاشات اللعبة بتتغيّر.
//  مصدر الكود القديم: C:\AurelionBackups\menus-reset-20261129 (UiCulture.cs / UiScreens.cs)
// =====================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Aurelion.Core
{

    static class UiText
    {
        public static bool Arabic
        {
            get
            {
                try { var l = TaleWorlds.Localization.MBTextManager.ActiveTextLanguage ?? ""; return l.IndexOf("arab", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("عرب", StringComparison.Ordinal) >= 0; }
                catch { return false; }
            }
        }
        public static string L(string en, string ar) { return Arabic ? ar : en; }
        public static void Walk(Widget w, Action<Widget> f)
        {
            if (w == null) return;
            f(w);
            for (int i = 0; i < w.ChildCount; i++) Walk(w.GetChild(i), f);
        }
        public static void Set(Widget w, string text)
        {
            var tw = w as TextWidget;
            if (tw != null && tw.Text != text) tw.Text = text ?? "";
        }
    }

    // ------------------------------------------------------------------ registering our start screens
    // The game looks a screen up by its name. Each name in Allowed is pointed at our file in GUI\AurelionScreens, and the game's
    // precompiled copy of the same name is dropped, so ours opens. Only these names: every other screen stays the game's own.
    public static class UiScreens
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        // the only screens we replace (and our own loading screens, which the game does not have)
        static readonly string[] Allowed =
        {
            "AurLoadingWindow", "AurLoadingWindowLite", "AurChooserWait", "AurChooserWaitLite",
            "CharacterCreationCultureStage", "CharacterCreationNarrativeStage", "CharacterCreationGainedProperties",
            "CharacterCreationOptionsStage", "CharacterCreationReviewStage", "CharacterCreationClanNamingStage",
            "FaceGen", "FaceGenBody", "FaceGenColorSelector", "FaceGenEyes", "FaceGenFace", "FaceGenGrid",
            "FaceGenHair", "FaceGenMouth", "FaceGenNose", "FaceGenProperty", "FaceGenTaint",
            "BannerEditor",
        };
        // every image these screens draw from: all must be ready before a screen is handed to the game
        static readonly string[] Sheets = { "aur_skin", "aur_v5", "aur_v6", "aur_v6b", "aur_cult5", "aur_cult6", "aur_load", "aur_bg_hall_dim" };
        static bool done; static int tries, errors; static DateTime next = DateTime.MinValue;
        static readonly List<string> registered = new List<string>();
        public static bool IsRegistered(string name) { return name != null && registered.Contains(name); }

        public static void Tick()
        {
            if (!done && DateTime.UtcNow >= next)
            {
                next = DateTime.UtcNow.AddSeconds(1);
                try { Register(); } catch (Exception e) { done = true; Log.W("UiScreens: not registered, the game's own screens stay: " + (e.InnerException ?? e).Message); }
            }
            if (registered.Count > 0) { try { ApplyDirection(); } catch (Exception e) { if (++errors <= 3) Log.W("UiScreens direction: " + e.Message); } }
            try { UiLoading.Tick(); } catch (Exception e) { if (++errors <= 3) Log.W("UiLoading: " + e.Message); }
            if (registered.Contains("CharacterCreationCultureStage")) { try { UiCulture.Tick(); } catch { } }
            if (registered.Contains("BannerEditor")) { try { UiBanner.Tick(); } catch { } }
            try
            {
                var top = ScreenManager.TopScreen;
                UiHerald.Tick(top != null && top.GetType().FullName == "SandBox.View.Map.MapScreen");
            }
            catch { }
        }

        // Safety switch: a screen named on its own line in Modules\Coop\aurelion\ui-off.txt is never replaced: the game's own one shows.
        static HashSet<string> off;
        public static bool IsOff(string name)
        {
            if (off == null)
            {
                var s = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    var f = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(UiScreens).Assembly.Location), "..", "..", "aurelion", "ui-off.txt"));
                    if (File.Exists(f))
                        foreach (var line in File.ReadAllLines(f)) { var n = line.Trim(); if (n.Length > 0 && !n.StartsWith("#")) s.Add(n); }
                    if (s.Count > 0) Log.W("UiScreens: switched off by ui-off.txt: " + string.Join(", ", new List<string>(s).ToArray()));
                }
                catch { }
                off = s;
            }
            return name != null && off.Contains(name);
        }

        static void Register()
        {
            var wf = UIResourceManager.WidgetFactory;
            if (wf == null) return;
            var module = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(UiScreens).Assembly.Location), "..", ".."));
            var dir = Path.Combine(module, "GUI", "AurelionScreens");
            if (!Directory.Exists(dir)) { done = true; Log.W("UiScreens: no Aurelion screens in this build"); return; }

            foreach (var c in Sheets)
                if (!AurelionSkin.EnsureSprite(c, c + "_1.png"))
                {
                    if (++tries >= 15) { done = true; Log.W("UiScreens: image " + c + " could not be loaded, the game's own screens stay"); }
                    return;   // sprite data registers a moment later: try again next second
                }

            // every allowed file must be there, be a real screen (not an old empty placeholder) and be valid XML; otherwise none is used
            var files = new List<string>();
            foreach (var name in Allowed)
            {
                if (IsOff(name)) continue;   // disabled screens need no override file
                var f = Path.Combine(dir, name + ".xml");
                if (!File.Exists(f)) { done = true; Log.W("UiScreens: " + name + ".xml is missing, the game's own screens stay"); return; }
                if (new FileInfo(f).Length < 1000) { done = true; Log.W("UiScreens: " + name + ".xml is an empty placeholder, the game's own screens stay"); return; }
                try { var x = new System.Xml.XmlDocument(); x.Load(f); }
                catch (Exception e) { done = true; Log.W("UiScreens: " + name + ".xml is not valid, the game's own screens stay: " + e.Message); return; }
                files.Add(f);
            }

            var paths = Fld(wf, "_customTypePaths") as IDictionary;
            var live = Fld(wf, "_liveCustomTypes") as IDictionary;
            var gen = wf.GeneratedPrefabContext;
            var genMap = Fld(gen, "_generatedPrefabs") as IDictionary;
            if (paths == null) { done = true; Log.W("UiScreens: prefab table not found in this game build, the game's own screens stay"); return; }

            var where = dir.Replace('\\', '/') + "/";
            foreach (var f in files)
            {
                var name = Path.GetFileNameWithoutExtension(f);
                if (IsOff(name)) continue;
                paths[name] = where;
                if (live != null && live.Contains(name)) live.Remove(name);
                if (genMap != null && genMap.Contains(name)) genMap.Remove(name);
                registered.Add(name);
            }
            // a precompiled game screen that holds one of our pieces (the narrative and review steps hold GainedProperties, the face
            // screen holds the FaceGen parts) is built from its file instead, so it shows our piece too
            int rebuilt = 0;
            if (genMap != null)
            {
                var keys = new List<string>();
                foreach (var k in genMap.Keys) { var ks = k as string; if (ks != null && !registered.Contains(ks)) keys.Add(ks); }
                foreach (var k in keys)
                {
                    try
                    {
                        var p = paths[k] as string;
                        if (p == null) continue;
                        var file = Path.Combine(p, k + ".xml");
                        if (!File.Exists(file)) continue;
                        var text = File.ReadAllText(file);
                        foreach (var r in registered)
                            if (text.IndexOf("<" + r + " ", StringComparison.Ordinal) >= 0 || text.IndexOf("<" + r + "/", StringComparison.Ordinal) >= 0 || text.IndexOf("<" + r + ">", StringComparison.Ordinal) >= 0)
                            {
                                genMap.Remove(k); if (live != null && live.Contains(k)) live.Remove(k); rebuilt++; break;
                            }
                    }
                    catch { }
                }
            }
            done = true;
            Log.W("UiScreens: " + registered.Count + " Aurelion start screens in use (" + string.Join(", ", registered.ToArray()) + "), " + rebuilt + " game screens now built from their files");
        }

        // ------------------------------------------------------------------ text direction
        // The boards are laid out left to right in every language. Text that starts at the left of its box in English starts at the
        // right of the same box in Arabic (only our own Aur.* brushes are touched).
        static readonly string[] StartBrushes = { "Aur.V5.Badge", "Aur.V5.Name", "Aur.V5.SecTitle", "Aur.V5.Ttl", "Aur.V5.Body2", "Aur.V5.OptText", "Aur.V5.Huge", "Aur.V5.FeatPos", "Aur.V5.FeatNeg", "Aur.V5.Line", "Aur.V5.Lbl", "Aur.V5.Rank", "Aur.UI.Title", "Aur.UI.Lab", "Aur.UI.Val", "Aur.UI.Body", "Aur.UI.Muted", "Aur.UI.Small",
            "Aur.UI.Tiny", "Aur.UI.Sh", "Aur.UI.SkillName", "Aur.UI.SkillVal", "Aur.UI.Row.Text", "Aur.UI.PopTitle", "Aur.UI.PopBody",
            "Aur.Cult.Desc", "Aur.Cult.Feat.Pos", "Aur.Cult.Feat.Neg", "Aur.Load.Chip", "Aur.Load.Law", "Aur.Load.Tip", "Aur.Load.Title", "Aur.Load.Desc",
            "Aur.V6.Hero", "Aur.V6.H1", "Aur.V6.H2", "Aur.V6.H3", "Aur.V6.Body", "Aur.V6.Text", "Aur.V6.Cap", "Aur.V6.Kick", "Aur.V6.Status", "Aur.V6.Chip", "Aur.V6.ChipB", "Aur.V6.Good", "Aur.V6.Bad", "Aur.V6.RowT", "Aur.V6.Val", "Aur.V6.H3L", "Aur.V6.Input", "Aur.V6.TextW", "Aur.V6.FgLbl" };
        static string directionFor;
        static void ApplyDirection()
        {
            string lang;
            try { lang = TaleWorlds.Localization.MBTextManager.ActiveTextLanguage ?? ""; } catch { return; }
            if (lang == directionFor) return;
            var bf = UIResourceManager.BrushFactory;
            if (bf == null) return;
            var a = UiText.Arabic ? TaleWorlds.TwoDimension.TextHorizontalAlignment.Right : TaleWorlds.TwoDimension.TextHorizontalAlignment.Left;
            int n = 0;
            foreach (var name in StartBrushes)
            {
                var b = bf.GetBrush(name);
                if (b == null || b.Name != name) continue;   // GetBrush falls back to a default brush for unknown names
                b.TextHorizontalAlignment = a; n++;
            }
            directionFor = lang;
            Log.W("UiScreens: text direction for '" + lang + "' -> " + a + " (" + n + " brushes)");
        }

        static object Fld(object o, string name)
        {
            if (o == null) return null;
            for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(name, All); if (f != null) return f.GetValue(o); }
            return null;
        }
    }

    // ------------------------------------------------------------------ culture select
    public static class UiCulture
    {
        // the design's elite line under each banner (the game has no such text): English, Arabic
        static readonly Dictionary<string, string[]> Elite = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "empire",   new[] { "Legionary · Cataphract", "الفيلق · الكاتافراكت" } },
            { "vlandia",  new[] { "Banner Knight",          "فارس الراية" } },
            { "sturgia",  new[] { "Ulfhednar · Druzhnik",   "الأولفهيدنار · الدروجينيك" } },
            { "battania", new[] { "Fian Champion",          "بطل الفيان" } },
            { "khuzait",  new[] { "Khan's Guard",           "حرس الخان" } },
            { "aserai",   new[] { "Faris · Mameluke",       "الفارس · المملوك" } },
        };
        // one short line under the raised banner (the game's own description is a long paragraph that would cover the warrior)
        static readonly Dictionary<string, string[]> Short = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "empire",   new[] { "Heirs of a crumbling empire: disciplined legions and armoured cataphracts.", "ورثة إمبراطورية بتتهاوى: فيالق منظمة وفرسان مدرّعين." } },
            { "vlandia",  new[] { "Feudal lords who win their wars at the tip of a couched lance.", "لوردات إقطاع بيكسبوا حروبهم بسن الرمح وهم على الخيل." } },
            { "sturgia",  new[] { "Hard warriors of the north, of the shield wall and the longship.", "محاربين الشمال القاسيين، أهل جدار الدروع والسفن الطويلة." } },
            { "battania", new[] { "Forest clans who strike from the trees and vanish again.", "قبايل الغابة، بيضربوا من بين الشجر ويختفوا تاني." } },
            { "khuzait",  new[] { "Steppe horse archers. Speed decides every battle they choose.", "رماة الخيل في السهوب. السرعة بتحسم كل معركة يختاروها." } },
            { "aserai",   new[] { "Desert merchants and riders who rule the caravan roads.", "تجار وفرسان الصحرا، أسياد طرق القوافل." } },
        };
        static DateTime next = DateTime.MinValue;
        static int errors;

        public static void Tick()
        {
            try { Animate(); } catch (Exception e) { if (++errors <= 3) Log.W("UiCulture anim: " + e.Message); kbW = null; }
            if (DateTime.UtcNow < next) return;
            next = DateTime.UtcNow.AddMilliseconds(250);
            try
            {
                var top = ScreenManager.TopScreen;
                var tn = top == null ? "" : top.GetType().Name;
                if (tn.IndexOf("CharacterCreation", StringComparison.Ordinal) < 0 && tn.IndexOf("FaceGen", StringComparison.Ordinal) < 0 && tn.IndexOf("Barber", StringComparison.Ordinal) < 0 && tn.IndexOf("BodyGenerator", StringComparison.Ordinal) < 0) return;
                foreach (var l in top.Layers)
                {
                    var gl = l as GauntletLayer;
                    if (gl != null && gl.UIContext != null) Fill(gl.UIContext.Root);
                }
            }
            catch (Exception e) { if (++errors <= 3) Log.W("UiCulture: " + e.Message); }
        }

        // v5 «اختار شعبك»: the record of the chosen people (the game has no such data): army style 1-5, its elite, how it plays
        static readonly Dictionary<string, int[]> Army = new Dictionary<string, int[]>(StringComparer.Ordinal)
        {   // cavalry, infantry, archers, economy
            { "empire", new[] { 4, 4, 3, 4 } }, { "vlandia", new[] { 5, 3, 3, 3 } }, { "sturgia", new[] { 2, 5, 2, 3 } },
            { "battania", new[] { 2, 4, 5, 2 } }, { "khuzait", new[] { 5, 2, 5, 3 } }, { "aserai", new[] { 4, 3, 3, 5 } },
        };
        // the board's line under the name, and the town each people starts near
        static readonly Dictionary<string, string[]> Line5 = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "vlandia",  new[] { "Heavy horse that breaks the ranks, and strong castles in the west.", "خيّالة تقيلة بتكسر الصفوف، وقلاع حصينة في الغرب." } },
            { "sturgia",  new[] { "Heavily armoured axemen who do not break in the snow.", "مشاة بدروع تقيلة وفأس، ورجالة ما بيتهزوش في التلج." } },
            { "empire",   new[] { "A disciplined, balanced army, and councils that give more influence than anyone.", "جيش منظم ومتوازن، ومجالس بتدّي نفوذ أكتر من أي حد." } },
            { "aserai",   new[] { "Desert merchants and riders: cheaper caravans and open roads.", "تجار الصحرا وفرسانها؛ قوافل أرخص وطرق مفتوحة." } },
            { "khuzait",  new[] { "Steppe horse archers. Speed decides every battle they choose.", "رماة الخيل في السهوب. السرعة بتحسم كل معركة بيختاروها." } },
            { "battania", new[] { "Forest hunters and ambushers: elite archers and heavy swords.", "صيادين الغابة وكماينها؛ رماة نخبة وسيوف تقيلة." } },
        };
        static readonly Dictionary<string, string[]> Town = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "vlandia", new[] { "Pravend", "براڤن" } }, { "sturgia", new[] { "Balgard", "بالتوكا" } }, { "empire", new[] { "Lycaron", "ليكارون" } },
            { "aserai", new[] { "Qasira", "قصار" } }, { "khuzait", new[] { "Makeb", "مكيب" } }, { "battania", new[] { "Marunath", "ماراثيا" } },
        };
        static readonly string[][] StepNames = { new[] { "People", "الشعب" }, new[] { "Family", "العيلة" }, new[] { "Childhood", "الطفولة" }, new[] { "Youth", "المراهقة" },
            new[] { "Adulthood", "الشباب" }, new[] { "Age", "السن" }, new[] { "Face", "الشكل" }, new[] { "Banner", "الراية" }, new[] { "Name", "الاسم" }, new[] { "Review", "المراجعة" } };

        // the board's motion: the portrait slides in and its picture drifts (22 s), the record follows, the meters grow, the ambient light fades in
        static Widget kbW, ambW, portW, infoW; static float kbBW = 640f, kbBH = 800f; static readonly Widget[] mfW = new Widget[4]; static int[] armyNow = { 0, 0, 0, 0 };
        static string animCid, goText = ""; static DateTime cidAt = DateTime.MinValue, kbStart = DateTime.UtcNow;
        static float E(float x) { if (x <= 0) return 0; if (x >= 1) return 1; return 1f - (float)Math.Pow(1 - x, 3.2); }
        static void SetA(Widget w, float a) { if (w == null) return; w.AlphaFactor = a; for (int i = 0; i < w.ChildCount; i++) SetA(w.GetChild(i), a); }
        static void Animate()
        {
            if (kbW == null) return;
            if (kbW.ParentWidget == null) { kbW = null; return; }
            float t = (float)(DateTime.UtcNow - kbStart).TotalSeconds;
            float ph = (t / 22f) % 2f; float e = ph < 1 ? ph : 2 - ph; e = e < 0.5f ? 2 * e * e : 1 - (float)Math.Pow(-2 * e + 2, 2) / 2;
            float sc = 1.04f + 0.10f * e;
            kbW.SuggestedWidth = kbBW * sc; kbW.SuggestedHeight = kbBH * sc; kbW.PositionXOffset = -12f * e * sc; kbW.PositionYOffset = 8f * e * sc;
            if (cidAt == DateTime.MinValue) return;
            float c = (float)(DateTime.UtcNow - cidAt).TotalSeconds;
            if (c > 2.4f) return;
            if (portW != null) { var k = E(c / 0.9f); SetA(portW, k); portW.PositionXOffset = -40f * (1 - k); }
            if (infoW != null) { var k = E((c - 0.15f) / 0.8f); SetA(infoW, k); infoW.PositionXOffset = 30f * (1 - k); }
            if (ambW != null) ambW.AlphaFactor = Math.Min(1f, c / 1.1f);
            for (int i = 0; i < 4; i++)
                if (mfW[i] != null) { var k = E((c - 0.3f - 0.1f * i) / 1.2f); mfW[i].SuggestedWidth = 313f * armyNow[i] / 5f * k; }
        }
        static readonly Dictionary<string, string[]> Way = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "empire",   new[] { "Disciplined legions", "فيالق منظمة", "Big armies and order", "الجيوش الكبيرة والنظام" } },
            { "vlandia",  new[] { "Heavy knights", "فرسان تقيلة", "The charge that ends a battle", "الهجمة اللي بتنهي المعركة" } },
            { "sturgia",  new[] { "The shield wall", "جدار الدروع", "Holding the line in the cold", "الصمود في الصف وفي البرد" } },
            { "battania", new[] { "Forest archers", "رماة الغابة", "Ambush and vanish", "الكمين والاختفا" } },
            { "khuzait",  new[] { "Horse archers", "رماة خيالة", "Speed and open steppe", "السرعة والسهوب المفتوحة" } },
            { "aserai",   new[] { "Riders and caravans", "فرسان وقوافل", "Trade and the desert roads", "التجارة وطرق الصحرا" } },
        };
        static void FillV5(Widget root)
        {
            string cid = null;
            UiText.Walk(root, c => { if (c.Id == "AurCultV5Key") { var p = c.GetType().GetProperty("CurrentCultureId"); if (p != null) cid = p.GetValue(c, null) as string; } });
            string[] e, sd, wy; int[] ar;
            var elite = cid != null && Elite.TryGetValue(cid, out e) ? UiText.L(e[0], e[1]) : "";
            var way = cid != null && Way.TryGetValue(cid, out wy) ? wy : null;
            if (cid == null || !Army.TryGetValue(cid, out ar)) ar = new[] { 0, 0, 0, 0 };
            string[] tw; var town = cid != null && Town.TryGetValue(cid, out tw) ? UiText.L(tw[0], tw[1]) : "";
            int nOf = cid == null ? -1 : UiLoading.CultureCount(cid);
            string capName = null;
            UiText.Walk(root, w =>
            {
                var i = w.Id;
                if (i == "AurCultV5Key") { if (!ReferenceEquals(w, kbW)) { kbBW = w.SuggestedWidth > 8f ? w.SuggestedWidth / 1.04f : 640f; kbBH = w.SuggestedHeight > 8f ? w.SuggestedHeight / 1.04f : 800f; } kbW = w; }   // 28/11: the picture keeps its own size (the culture stage now fills the screen)
                else if (i == "AurCuAmbBox") ambW = w;
                else if (i == "AurCultPort") portW = w;
                else if (i == "AurCultInfo") infoW = w;
                else if (i == "AurCultCapN") { var t = w as TextWidget; if (t != null) capName = t.Text; }
                else if (i != null && i.Length == 3 && i[0] == 'M' && i[1] == 'F' && i[2] >= '1' && i[2] <= '4') mfW[i[2] - '1'] = w;
            });
            goText = capName != null && capName.Trim().Length > 0 ? UiText.L("Confirm ", "تأكيد ") + capName.Trim() : UiText.L("Confirm", "تأكيد");
            if (cid != animCid) { animCid = cid; cidAt = DateTime.UtcNow; armyNow = ar; if (portW != null) SetA(portW, 0); if (infoW != null) SetA(infoW, 0); if (ambW != null) ambW.AlphaFactor = 0; }
            var labels = new[] { UiText.L("Cavalry", "خيّالة"), UiText.L("Infantry", "مشاة"), UiText.L("Archers", "رماة"), UiText.L("Economy", "اقتصاد") };
            UiText.Walk(root, w =>
            {
                var id = w.Id;
                if (id == null || !id.StartsWith("AurCultV5", StringComparison.Ordinal)) return;
                switch (id)
                {
                    case "AurCultV5Elite": UiText.Set(w, elite.Length > 0 ? UiText.L("Elite: ", "النخبة: ") + elite : ""); return;
                    case "AurCultV5Short": UiText.Set(w, cid != null && Line5.TryGetValue(cid, out sd) ? UiText.L(sd[0], sd[1]) : ""); return;
                    case "AurCultV5F1L": UiText.Set(w, UiText.L("STARTS NEAR", "بتبدأ جنب")); return;
                    case "AurCultV5F1V": UiText.Set(w, town); return;
                    case "AurCultV5F2L": UiText.Set(w, UiText.L("PLAYERS OF THEM NOW", "لاعيبة منهم دلوقتي")); return;
                    case "AurCultV5F2V": UiText.Set(w, cid == null ? "" : nOf > 0 ? nOf.ToString() : nOf == 0 ? UiText.L("None yet: be the first", "لسه محدش: كن الأول") : UiText.L("Counting...", "بنعدّ...")); return;
                    case "AurCultV5F3L": UiText.Set(w, UiText.L("ELITE", "النخبة")); return;
                    case "AurCultV5F3V": UiText.Set(w, elite); return;
                    case "AurCultV5Pick": UiText.Set(w, cid == null ? UiText.L("Choose a people from the paintings below", "اختار شعبك من اللوحات اللي تحت") : ""); return;
                    case "AurCultV5ArmyT": UiText.Set(w, UiText.L("THE ARMY", "طريقة الجيش")); return;
                    case "AurCultV5FeatT": UiText.Set(w, UiText.L("CULTURE FEATS (FROM THE GAME)", "مميزات الشعب (من اللعبة)")); return;
                }
                if (id.Length == 11 && (id[9] == 'L' || id[9] == 'V'))
                {
                    int i = id[10] - '1'; if (i < 0 || i > 3) return;
                    if (id[9] == 'L') UiText.Set(w, labels[i]);
                    else UiText.Set(w, ar[i] > 0 ? ar[i].ToString() : "");
                }
            });
        }
        // v6 creation header (21/11): the kind of step comes from the screen file, its place and the count from the game's own stage view model
        static readonly Dictionary<string, string[]> StageKind = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {   // step label, header title: English, Arabic
            { "culture", new[] { "People", "الشعب", "Choose your people", "اختار شعبك" } },
            { "story", new[] { "Your story", "حكايتك", "Your story", "حكايتك" } },
            { "face", new[] { "Face", "الشكل", "Your hero's face", "شكل البطل" } },
            { "banner", new[] { "Banner", "الراية", "Your clan's banner", "راية عشيرتك" } },
            { "name", new[] { "Name", "الاسم", "Your name and your clan's", "اسمك واسم عشيرتك" } },
            { "review", new[] { "Review", "المراجعة", "Review your hero before you enter", "راجع شخصيتك قبل ما تدخل" } },
            { "options", new[] { "Options", "الإعدادات", "Game options", "إعدادات اللعبة" } },
        };
        // 22/11: the stage number comes straight from the widget's bound int (IntText); its Text can not be trusted, since the
        // Arabic text mod rewrites digits (and int.TryParse never read them, so the step bar never showed)
        static System.Reflection.PropertyInfo pIntText;
        static int StageNum(TextWidget t)
        {
            try
            {
                if (pIntText == null) pIntText = typeof(TextWidget).GetProperty("IntText");
                if (pIntText != null && pIntText.CanRead) { var v = pIntText.GetValue(t, null); if (v is int) return (int)v; }
            }
            catch { }
            int n = 0; bool any = false;
            foreach (var ch in t.Text ?? "")
            {
                int d = ch >= '0' && ch <= '9' ? ch - '0' : ch >= '\u0660' && ch <= '\u0669' ? ch - '\u0660' : ch >= '\u06F0' && ch <= '\u06F9' ? ch - '\u06F0' : -1;
                if (d >= 0) { n = n * 10 + d; any = true; }
            }
            return any ? n : -1;
        }
        // second source: ask the character creation itself (state or its manager: GetIndexOfCurrentStage / GetTotalStagesCount)
        static bool stageLogged;
        static void StageFromGame(ref int idx, ref int tot)
        {
            try
            {
                var g = TaleWorlds.Core.Game.Current; if (g == null || g.GameStateManager == null) return;
                object st = g.GameStateManager.ActiveState; if (st == null) return;
                var cands = new List<object> { st };
                var pm = st.GetType().GetProperty("CharacterCreationManager");
                if (pm != null) { var m = pm.GetValue(st, null); if (m != null) cands.Add(m); }
                int i2 = -1, t2 = -1;
                foreach (var o in cands)
                {
                    var mi = o.GetType().GetMethod("GetIndexOfCurrentStage", Type.EmptyTypes);
                    var mt = o.GetType().GetMethod("GetTotalStagesCount", Type.EmptyTypes);
                    if (mi != null && i2 < 0) { var v = mi.Invoke(o, null); if (v is int) i2 = (int)v; }
                    if (mt != null && t2 < 0) { var v = mt.Invoke(o, null); if (v is int) t2 = (int)v; }
                }
                if (tot <= 0 && t2 > 0) tot = t2;
                if (idx < 0 && i2 >= 0) idx = i2;
                if (!stageLogged) { stageLogged = true; Log.W("UiCulture v6: step bar from the game (" + i2 + " of " + t2 + ")"); }
            }
            catch (Exception e) { if (!stageLogged) { stageLogged = true; Log.W("UiCulture v6: step count not found: " + e.Message); } }
        }
        static void FillV6(Widget root)
        {
            int idx = -1, tot = -1; string kind = null;
            UiText.Walk(root, w =>
            {
                var id = w.Id; if (id == null || !id.StartsWith("AurStage", StringComparison.Ordinal)) return;
                var t = w as TextWidget; if (t == null) return;
                if (id == "AurStageIdx") idx = StageNum(t);
                else if (id == "AurStageTot") tot = StageNum(t);
                else if (id == "AurStageKind") kind = (t.Text ?? "").Trim();
            });
            if (kind != null && (tot <= 0 || idx < 0)) StageFromGame(ref idx, ref tot);
            string[] k = null; if (kind != null) StageKind.TryGetValue(kind, out k);
            bool ar = UiText.Arabic;
            UiText.Walk(root, w =>
            {
                var id = w.Id; if (id == null || !id.StartsWith("Aur", StringComparison.Ordinal)) return;
                if (id == "AurAr") { if (w.IsVisible != ar) w.IsVisible = ar; return; }
                if (id == "AurEn") { if (w.IsVisible == ar) w.IsVisible = !ar; return; }
                if (id.Length == 8 && id.StartsWith("AurSeg", StringComparison.Ordinal))
                {
                    int i; if (!int.TryParse(id.Substring(6), out i)) return;
                    bool show = tot > 0 && i < tot && i < 12; if (w.IsVisible != show) w.IsVisible = show;
                    if (!show) return;
                    for (int c = 0; c < w.ChildCount; c++)
                    {
                        var ch = w.GetChild(c); if (ch == null) continue;
                        bool v = ch.Id == "D" ? i < idx : ch.Id == "N" ? i == idx : ch.Id == "W" ? i > idx : ch.IsVisible;
                        if (ch.IsVisible != v) ch.IsVisible = v;
                    }
                    return;
                }
                switch (id)
                {
                    case "AurStepTxt":
                        if (tot > 0 && idx >= 0) UiText.Set(w, UiText.L("Step " + (idx + 1) + " of " + tot, "الخطوة " + (idx + 1) + " من " + tot) + (k != null ? "  ·  " + UiText.L(k[0], k[1]) : ""));
                        else UiText.Set(w, " ");
                        return;
                    case "AurStageTitle": UiText.Set(w, k != null ? UiText.L(k[2], k[3]) : " "); return;
                    case "AurBack": UiText.Set(w, UiText.L("Back", "رجوع")); return;
                    case "AurCultChosen": UiText.Set(w, UiText.L("Chosen", "مختار")); return;
                    case "AurGpTraits": UiText.Set(w, UiText.L("TRAITS", "الصفات")); return;
                    case "AurGpAttr": UiText.Set(w, UiText.L("ATTRIBUTES AND SKILLS · the dots are focus", "القدرات والمهارات · النقط = التركيز")); return;
                    case "AurGpOther": UiText.Set(w, UiText.L("OTHER SKILLS", "مهارات تانية")); return;
                    case "AurRandName": UiText.Set(w, UiText.L("Random", "عشوائي")); return;
                    case "AurClanHead": UiText.Set(w, UiText.L("Your clan's name", "اسم عشيرتك")); return;   // 1.5.7 brought a new English line here
                    case "AurClanDesc": UiText.Set(w, UiText.L("Choose your clan's name. Your banner flies over it.", "اختار اسم عشيرتك، والراية دي هترفرف فوقه.")); return;   // "Choose your family name:" had no Arabic in 1.5.7
                    case "AurRevChoices": UiText.Set(w, UiText.L("YOUR CHOICES", "اختياراتك")); return;
                    case "AurCultEmptyT": UiText.Set(w, UiText.L("Choose your people", "اختار شعبك")); return;
                    case "AurCultEmptyS": UiText.Set(w, UiText.L("Pick one of the six paintings below to see its feats and where you start", "دوس على أي لوحة من الست اللي تحت عشان تشوف مميزاته ومكان بدايتك")); return;
                }
            });
        }
        static void Fill(Widget root)
        {
            FillV5(root);
            try { FillV6(root); } catch (Exception e) { if (++errors <= 3) Log.W("UiCulture v6: " + e.Message); }
            UiText.Walk(root, w =>
            {
                var id = w.Id;
                if (id == null || !id.StartsWith("AurCultSt", StringComparison.Ordinal) || id.Length != 10) return;
                int i = id[9] - '0'; if (i < 0 || i > 9) return;
                UiText.Set(w, UiText.L(StepNames[i][0], StepNames[i][1]));
            });
            UiText.Walk(root, w =>
            {
                var id = w.Id;
                if (id == null || !(id.StartsWith("AurNar", StringComparison.Ordinal) || id == "AurFaceHint")) return;
                if (id == "AurNarAttT") UiText.Set(w, UiText.L("Your abilities", "قدراتك"));
                else if (id == "AurNarAttS") UiText.Set(w, UiText.L("What this choice raises glows", "اللي الاختيار ده بيزوّده بينوّر"));
                else if (id == "AurFaceHint") UiText.Set(w, UiText.L("Drag to turn your hero · wheel to zoom · the buttons on the side randomize, reset and undo", "اسحب تلف بطلك · العجلة تقرّب · الزراير اللي على الجنب: عشوائي، صفّر، ورجّع"));
                else if (id == "AurNarHint") UiText.Set(w, UiText.L("Drag with the mouse to turn the scene · wheel to zoom", "اسحب بالماوس تلف المشهد · العجلة تقرّب"));
            });
            UiText.Walk(root, w =>
            {
                var id = w.Id;
                if (id == null || !id.StartsWith("AurCult", StringComparison.Ordinal)) return;
                if (id == "AurCultCard") Card(w);
                else if (id == "AurCultStep") UiText.Set(w, UiText.L("BEGIN A NEW LINEAGE", "ابدأ نسب جديد"));
                else if (id == "AurCultSub") UiText.Set(w, UiText.L("Click a people's seal to see its army and its feats", "دوس على ختم أي شعب عشان تشوف جيشه ومميزاته"));
                else if (id == "AurCultBack") UiText.Set(w, UiText.L("Back", "رجوع"));
                else if (id == "AurCultGo") UiText.Set(w, goText);
                else if (id == "AurCultFoot") UiText.Set(w, UiText.L("Where you start depends on your people · you can change everything before the review", "مكان البداية بيتحدد حسب شعبك · تقدر تغيّر كل حاجة قبل المراجعة"));
            });
        }

        static void Card(Widget card)
        {
            string cid = null; Widget elite = null, eliteOpen = null, hint = null, desc = null;
            UiText.Walk(card, c =>
            {
                var i = c.Id;
                if (i == "AurCultKey") { var p = c.GetType().GetProperty("CurrentCultureId"); if (p != null) cid = p.GetValue(c, null) as string; }
                else if (i == "AurElite") elite = c;
                else if (i == "AurEliteOpen") eliteOpen = c;
                else if (i == "AurHint") hint = c;
                else if (i == "AurCultDesc") desc = c;
            });
            string[] e;
            var line = cid != null && Elite.TryGetValue(cid, out e) ? UiText.L(e[0], e[1]) : "";
            UiText.Set(elite, line);
            UiText.Set(eliteOpen, line.Length > 0 ? UiText.L("ELITE · ", "النخبة · ") + line : "");
            string[] sd;
            UiText.Set(desc, cid != null && Short.TryGetValue(cid, out sd) ? UiText.L(sd[0], sd[1]) : "");
            UiText.Set(hint, UiText.L("HOVER TO RAISE THE BANNER", "مرّر الماوس علشان ترفع الراية"));
        }
    }

    // ------------------------------------------------------------------ loading screen
    public static class UiLoading
    {
        static bool hooked; static string ours; static DateTime menuSince = DateTime.MinValue; static int swapErrors;
        static readonly Random rnd = new Random();
        // only things that are true in this game: English, Arabic
        static readonly string[][] Tips =
        {
            new[] { "Raiding your own kingdom's villages costs you the trust of its lords.", "لو نهبت قرى مملكتك، لوردات المملكة هيخسروا ثقتهم فيك." },
            new[] { "An empty larder breaks morale fast. Always carry food.", "المخزن الفاضي بيكسر الروح المعنوية بسرعة. خلّي معاك أكل دايماً." },
            new[] { "Renown raises your clan's tier, and every tier lets you lead more parties.", "الشهرة بترفع رتبة عشيرتك، وكل رتبة بتسمحلك بفرق أكتر." },
            new[] { "Wounded men heal faster inside a town or a castle.", "الجرحى بيخفّوا أسرع جوه المدينة أو القلعة." },
            new[] { "This world is shared: what you take from it, another player loses.", "العالم ده مشترك: اللي بتاخده منه، لاعب تاني بيخسره." },
            new[] { "Ransom brokers in town taverns buy the prisoners you bring.", "سماسرة الفدية في حانات المدن بيشتروا منك الأسرى." },
            new[] { "A party dragging many prisoners moves slower on the map.", "الفرقة اللي معاها أسرى كتير بتمشي أبطأ على الخريطة." },
        };

        // called every tick once our screens are registered: the game built its loading screen before our module loaded,
        // so it is built again (once, while hidden) from our file. Coop keeps the same view model and its own texts.
        // the realm, live: how many players are in the world right now (gateway /status of the server being joined)
        public static volatile int LiveCount = -1; static volatile string live; static string liveShown; static GauntletLayer liveLayer; static DateTime liveAsked = DateTime.MinValue;
        static readonly Dictionary<string, int> cultures = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); static volatile bool culturesKnown;
        // how many players of this people are in the world now; -1 while the server has not said (older servers do not send it)
        public static int CultureCount(string cid)
        {
            AskLive();
            if (!culturesKnown || cid == null) return -1;
            lock (cultures) { int n; return cultures.TryGetValue(cid, out n) ? n : 0; }
        }
        static void AskLive()
        {
            var host = Slots.LastHost;
            if (string.IsNullOrEmpty(host) || (DateTime.UtcNow - liveAsked).TotalSeconds < 20) return;
            liveAsked = DateTime.UtcNow;
            var th = new System.Threading.Thread(() =>
            {
                try
                {
                    var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://" + host + ":4201/status");
                    req.Timeout = 3000; req.ReadWriteTimeout = 3000;
                    string r;
                    using (var resp = req.GetResponse())
                    using (var sr = new System.IO.StreamReader(resp.GetResponseStream(), System.Text.Encoding.UTF8)) r = sr.ReadToEnd();
                    var d = Mj.Parse(r) as Dictionary<string, object>;
                    var n = (int)Mj.N(d, "players", -1);
                    if (n > 0) LiveCount = n;
                    object co;
                    if (d != null && d.TryGetValue("cultures", out co) && co is Dictionary<string, object>)
                    {
                        lock (cultures)
                        {
                            cultures.Clear();
                            foreach (var kv in (Dictionary<string, object>)co) { try { cultures[kv.Key] = Convert.ToInt32(kv.Value, System.Globalization.CultureInfo.InvariantCulture); } catch { } }
                        }
                        culturesKnown = true;
                    }
                    if (n > 0) live = UiText.L("Aurelion · " + n + (n == 1 ? " player" : " players") + " in the realm now", (n == 1 ? "أوريليون · لاعب واحد في المملكة دلوقتي" : n == 2 ? "أوريليون · لاعبين في المملكة دلوقتي" : "أوريليون · " + n + (n <= 10 ? " لاعبين" : " لاعب") + " في المملكة دلوقتي"));
                }
                catch { }
            });
            th.IsBackground = true; th.Start();
        }

        // ---- the scenes (boards: Loading.dc.html, Chooser.dc.html). Every movement is timed by the real clock, so frames the game
        // skips never slow it down. AurMotionWidget calls Animate every drawn frame; without it the game's tick calls it.
        static Dictionary<string, Widget> ids; static string idsMode = "load"; static float idsSince; static int animErrors;
        static float lastAnim = -10f;
        static DateTime lastTick = DateTime.MinValue;

        // ---- progress of the join, read from Coop's own lines (before they are translated). Each step owns a slice of the bar;
        // steps that report a count ("33,814 packets remaining") fill their slice by that count, the others creep inside it.
        // Coop says "Entering campaign" BEFORE "Catching up to the host", so catching up is the last phase:
        // 100 % only when its packet count reaches zero (seen 20/11: all steps ticked while 67,336 packets were left).
        static int phase = -1; static float phaseFrac, phaseCreep, shown; static int countMax; static string lastLine = "";
        static readonly float[] PhLo = { 0f, 6f, 12f, 40f, 55f, 60f, 70f }, PhHi = { 6f, 12f, 40f, 55f, 60f, 70f, 99.5f };
        static readonly int[] PhStep = { 0, 1, 2, 2, 3, 3, 3 };   // which of the four steps a phase belongs to; all four tick only at 100 %
        public static void ResetProgress() { noteFor = -2; phase = -1; phaseFrac = 0; phaseCreep = 0; shown = 0; countMax = 0; lastLine = ""; }
        static bool Has(string s, string part) { return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }
        static int CountBefore(string s, string marker)
        {
            var cut = s.IndexOf(marker, StringComparison.Ordinal);
            if (cut <= 0) return -1;
            int e = cut - 1; while (e >= 0 && s[e] == ' ') e--;
            int b = e; while (b >= 0 && (char.IsDigit(s[b]) || s[b] == ',' || s[b] == '.')) b--;
            if (b >= e) return -1;
            int n; return int.TryParse(s.Substring(b + 1, e - b).Replace(",", "").Replace(".", ""), out n) ? n : -1;
        }
        static void Track(string t, string d)
        {
            try
            {
                var s = (t ?? "") + " | " + (d ?? "");
                if (s == lastLine) return; lastLine = s;
                int ph = -1, n = -1;
                if (Has(s, "Catching up")) { ph = 6; n = CountBefore(s, " packets remaining"); }
                else if (Has(s, "Entering campaign")) ph = 5;
                else if (Has(s, "Creating remote player heroes") || Has(s, "synced object lifetimes") || Has(s, "Sending your character")) ph = 4;
                else if (Has(s, "Loading Host Campaign") || Has(s, "Loading campaign save") || Has(s, "Loading host save data") || Has(s, "save data received")) ph = 3;
                else if (Has(s, "save packets remaining") || Has(s, "host save data") || Has(s, "Joining Coop Campaign") || Has(s, "server to load the campaign")) { ph = 2; n = CountBefore(s, " save packets remaining"); }
                else if (Has(s, "patches")) ph = 1;
                else if (Has(s, "Connecting")) ph = 0;
                if (ph < 0 || ph < phase) return;
                if (ph > phase) { phase = ph; phaseFrac = 0; phaseCreep = 0; countMax = 0; }
                if (n >= 0)
                {
                    if (n > countMax) countMax = n;
                    if (countMax > 0) phaseFrac = Math.Max(phaseFrac, 1f - (float)n / countMax);
                }
            }
            catch { }
        }
        static float Target(float dt)
        {
            if (TaleWorlds.CampaignSystem.Campaign.Current != null && phase >= 6 && countMax > 0 && phaseFrac >= 0.999f) return 100f;
            int p = Math.Max(0, phase);
            // inside a step with no count the bar creeps toward 70 % of its slice and never past it
            phaseCreep = Math.Min(0.7f, phaseCreep + dt * (0.7f - phaseCreep) / 12f);
            float f = countMax > 0 ? phaseFrac : Math.Max(phaseFrac, phaseCreep);
            return PhLo[p] + (PhHi[p] - PhLo[p]) * f;
        }

        static readonly string[][] Steps = { new[] { "Connection", "الاتصال" }, new[] { "Mods", "المودات" }, new[] { "World data", "بيانات العالم" }, new[] { "Your hero", "بطلك" } };
        // while the host save is unpacked the game itself stops drawing (FPS N/A) for up to half a minute: say so before it happens
        static int noteFor = -2;
        static void Note(Dictionary<string, Widget> d)
        {
            int k = phase == 3 ? 3 : phase == 6 ? 6 : 0;
            if (k == noteFor) return; noteFor = k;
            Widget w; if (!d.TryGetValue("AurLoadNote", out w)) return;
            if (k == 3) UiText.Set(w, UiText.L("Unpacking the world. The screen may freeze for up to a minute; that is normal, keep the game open.", "بنفك بيانات العالم. الشاشة ممكن تقف لحد دقيقة، ده طبيعي، ما تقفلش اللعبة."));
            else if (k == 6) UiText.Set(w, UiText.L("Catching up with what happened in the realm while you were away.", "بنلحق اللي حصل في المملكة وانت مش موجود."));
            else UiText.Set(w, UiText.L("Preparing the world and syncing your place with every other player. Keep the game open; the first entry takes a little longer.", "بنجهّز العالم وبنزامن مكانك مع باقي اللاعبين. ما تقفلش اللعبة؛ أول دخول بياخد وقت أطول شوية."));
        }
        static void Progress(Dictionary<string, Widget> d, float dt)
        {
            float target = Target(dt);
            if (target < shown) target = shown;
            shown += (target - shown) * Math.Min(1f, dt * 4f);
            if (target - shown < 0.05f) shown = target;
            Widget w;
            if (d.TryGetValue("AurLoadPct", out w)) UiText.Set(w, ((int)Math.Floor(shown)) + "%");
            if (d.TryGetValue("AurLoadFill", out w)) { var full = (w.ParentWidget != null && w.ParentWidget.SuggestedWidth > 8f) ? w.ParentWidget.SuggestedWidth : 400f; var want = Math.Max(10f, full * shown / 100f); if (Math.Abs(w.SuggestedWidth - want) > 0.25f) w.SuggestedWidth = want; }
            if (d.TryGetValue("AurLoadTitle", out w))
            {
                var tw = w as TextWidget;
                if (tw != null && string.IsNullOrEmpty(tw.Text)) tw.Text = UiText.L("Entering Aurelion", "داخلين عالم أوريليون");
            }
            int s = shown >= 99.9f ? 4 : PhStep[Math.Max(0, phase)];
            Note(d);
            for (int i = 0; i < 4; i++)
            {
                Widget ic, tx;
                if (!d.TryGetValue("AurStI" + i, out ic) || !d.TryGetValue("AurStT" + i, out tx)) continue;
                int state = i < s ? 2 : i == s ? 1 : 0;   // 0 waiting, 1 now, 2 done
                bool v6 = ic.SuggestedWidth >= 30f;   // v6 file: a 34 px circle for every step
                if (v6) { if (!ic.IsVisible) ic.IsVisible = true; var sp6 = Spr(ic, state == 2 ? "aur_v6\\step_done" : state == 1 ? "aur_v6\\step_now" : "aur_v6\\step_wait"); if (sp6 != null && ic.Sprite != sp6) ic.Sprite = sp6; }
                else
                {
                    if (ic.IsVisible != (state != 0)) ic.IsVisible = state != 0;
                    if (state != 0) { var sp = Spr(ic, state == 2 ? "aur_v5\\st_ok" : "aur_v5\\st_on"); if (sp != null && ic.Sprite != sp) ic.Sprite = sp; }
                    float mr = state != 0 ? 6 : 0; if (tx.MarginRight != mr) tx.MarginRight = mr;
                }
                var bw = tx as BrushWidget;
                if (bw != null && bw.Context != null)
                {
                    var br = bw.Context.GetBrush(state == 2 ? "Aur.L.StOk" : state == 1 ? "Aur.L.StOn" : "Aur.L.StDim");
                    if (br != null && bw.Brush != br) bw.Brush = br;
                }
                UiText.Set(tx, UiText.L(Steps[i][0], Steps[i][1]));
            }
        }
        static readonly Dictionary<string, TaleWorlds.TwoDimension.Sprite> sprites = new Dictionary<string, TaleWorlds.TwoDimension.Sprite>();
        static TaleWorlds.TwoDimension.Sprite Spr(Widget w, string name)
        {
            TaleWorlds.TwoDimension.Sprite s;
            if (sprites.TryGetValue(name, out s) && s != null) return s;
            try { s = w.Context.SpriteData.GetSprite(name); } catch { s = null; }
            sprites[name] = s; return s;
        }

        static float Ease(float x) { if (x <= 0) return 0; if (x >= 1) return 1; return 1f - (float)Math.Pow(1 - x, 3.2); }   // cubic-bezier(.2,.8,.2,1)
        static float InOut(float x) { return x < 0.5f ? 2 * x * x : 1 - (float)Math.Pow(-2 * x + 2, 2) / 2; }
        static void Alpha(Widget w, float a)
        {
            if (w == null) return;
            if (w.AlphaFactor != a) w.AlphaFactor = a;
            for (int i = 0; i < w.ChildCount; i++) Alpha(w.GetChild(i), a);
        }
        // the board's entrances: fade in while sliding (dx, dy) back to the place the file gives
        static void Enter(Dictionary<string, Widget> d, string id, float t, float delay, float dx, float dy, float baseX)
        {
            Widget w; if (!d.TryGetValue(id, out w)) return;
            float k = Ease((t - delay) / 0.7f);
            if (k >= 1f && w.AlphaFactor >= 1f && w.PositionYOffset == 0f && w.PositionXOffset == baseX) return;
            Alpha(w, k);
            w.PositionXOffset = baseX + dx * (1 - k);
            w.PositionYOffset = dy * (1 - k);
        }
        static void Ring(Dictionary<string, Widget> d, string id, float now)
        {
            Widget w; if (!d.TryGetValue(id, out w)) return;
            int f = (int)((now % 1.1f) / 1.1f * 24f) % 24;   // 22 frames a second: the ring turns smoothly
            var sp = Spr(w, "aur_v5\\ring_f" + f.ToString("00"));
            if (sp != null && w.Sprite != sp) w.Sprite = sp;
        }
        static void KenBurns(Widget w, float now, float period, float baseW, float baseH, float zoom, float dx, float dy)
        {
            if (w == null) return;
            // the picture stands still: resizing it every frame re-laid the whole loading screen and made it stutter
            float s = 1.04f;
            if (w.SuggestedWidth != baseW * s) { w.SuggestedWidth = baseW * s; w.SuggestedHeight = baseH * s; w.PositionXOffset = 0; w.PositionYOffset = 0; }
        }
        static void Embers(Dictionary<string, Widget> d, string px, float now, float[] dur, float[] delay)
        {
            Widget w;
            for (int i = 0; i < dur.Length; i++)
            {
                if (!d.TryGetValue(px + i, out w)) continue;
                float p = ((now + delay[i]) % dur[i]) / dur[i];
                w.PositionYOffset = -760f * p; w.PositionXOffset = 40f * p;
                w.AlphaFactor = p < 0.12f ? 0.9f * p / 0.12f : 0.9f * (1 - (p - 0.12f) / 0.88f);
            }
        }
        static readonly float[] EmbDur = { 13.9f, 11.1f, 10.8f, 10.6f, 14.9f, 7.1f, 8.5f, 9.6f, 8.9f, 7.7f, 15.0f, 13.1f };
        static readonly float[] EmbDel = { 12.9f, 8.8f, 9.2f, 2.1f, 14.5f, 7.9f, 3.6f, 8.9f, 4.4f, 9.8f, 12.6f, 7.7f };
        static readonly float[] WEmbDur = { 14.6f, 13.6f, 8.7f, 8.9f, 8.0f, 11.7f, 11.5f, 11.3f, 11.7f, 11.4f };
        static readonly float[] WEmbDel = { 5.9f, 1.4f, 1.3f, 8.3f, 3.3f, 0.7f, 2.0f, 8.6f, 9.6f, 0.9f };

        // a seal that grows into place and fades in (no turning: the interface turns widgets around a corner)
        static void Seal(Dictionary<string, Widget> d, string id, string shadowId, float t, float size, float shadow)
        {
            Widget w; float k = Ease(t / 1.4f);
            if (d.TryGetValue(id, out w) && (k < 1f || w.AlphaFactor < 1f || w.SuggestedWidth != size))
            { w.AlphaFactor = k; w.SuggestedWidth = w.SuggestedHeight = size * (0.6f + 0.4f * k); w.PositionYOffset = size * 0.2f * (1 - k); }
            if (shadowId != null && d.TryGetValue(shadowId, out w) && (k < 1f || w.AlphaFactor < 1f))
            { w.AlphaFactor = k; w.SuggestedWidth = w.SuggestedHeight = shadow * (0.6f + 0.4f * k); w.PositionYOffset = shadow * 0.2f * (1 - k); }
        }

        public static Dictionary<string, Widget> Index(Widget root)
        {
            var d = new Dictionary<string, Widget>(StringComparer.Ordinal);
            UiText.Walk(root, w => { if (!string.IsNullOrEmpty(w.Id) && w.Id.StartsWith("Aur", StringComparison.Ordinal) && !d.ContainsKey(w.Id)) d[w.Id] = w; });
            return d;
        }

        // a scene was built: its texts, and where its entrance starts. A scene replacing another one less than 1.5 s ago
        // starts already in place, so a screen that is rebuilt never plays its entrance twice.
        public static float Begin(Dictionary<string, Widget> d, string mode)
        {
            bool settled = UiMotion.Now - lastAnim < 1.5f;
            Widget w;
            if (mode == "load")
            {
                var tip = Tips[rnd.Next(Tips.Length)];
                if (d.TryGetValue("AurLoadLaw", out w)) UiText.Set(w, UiText.L("LAW OF THE REALM", "قانون المملكة"));
                noteFor = -2;
                if (d.TryGetValue("AurLoadNote", out w)) UiText.Set(w, UiText.Arabic ? "بنجهّز العالم وبنزامن مكانك مع باقي اللاعبين. ما تقفلش اللعبة؛ أول دخول بياخد وقت أطول شوية." : "Preparing the world and syncing your place with every other player. Keep the game open; the first entry takes a little longer.");
                if (d.TryGetValue("AurLoadTip", out w)) UiText.Set(w, UiText.L(tip[0], tip[1]));
                if (d.TryGetValue("AurLoadChip", out w)) UiText.Set(w, live ?? UiText.L("Aurelion · the realm awaits", "أوريليون · المملكة مستنياك"));
                AskLive();
            }
            else if (mode == "wait")
            {
                if (d.TryGetValue("AurWaitTitle", out w)) UiText.Set(w, UiText.L("Choose your character", "اختار شخصيتك"));
                if (d.TryGetValue("AurWaitSub", out w)) UiText.Set(w, UiText.L("Your character waits for you in the realm.", "شخصيتك مستنياك في المملكة."));
                Slots.BootWaitShown = true;
            }
            return settled ? 6f : 0f;
        }

        public static void Animate(Dictionary<string, Widget> d, string mode, float t, float dt)
        {
            float now = UiMotion.Now; lastAnim = now;
            Widget w;
            if (mode == "load")
            {
                if (d.TryGetValue("AurLoadBg", out w)) KenBurns(w, now, 50f, 1968f, 1128f, 0.08f, -0.015f, -0.01f);
                Embers(d, "AurLoadEmb", now, EmbDur, EmbDel);
                Ring(d, "AurLoadRing", now);
                Seal(d, "AurLoadSeal", "AurLoadSealSh", t, 118f, 180f);
                Enter(d, "AurLoadWm", t, 0.57f, 0, 22, -7);
                Enter(d, "AurLoadSub", t, 0.64f, 0, 22, -3);
                Enter(d, "AurLoadChipBox", t, 0f, 0, 22, 0);
                Enter(d, "AurLoadLeft", t, 0.5f, -40, 0, 0);
                Enter(d, "AurLoadRight", t, 0.5f, 40, 0, 0);
                Progress(d, Math.Min(dt, 0.25f));
                var l = live; if (l != null && d.TryGetValue("AurLoadChip", out w)) UiText.Set(w, l);
            }
            else if (mode == "wait")
            {
                // the hall stands still here, exactly as on the character choice that follows (one picture, no jump between them)
                Embers(d, "AurWaitEmb", now, WEmbDur, WEmbDel);
                Seal(d, "AurWaitSeal", null, t, 70f, 0);
                Enter(d, "AurWaitTitle", t, 0.22f, 0, 22, 0);
                Enter(d, "AurWaitSub", t, 0.29f, 0, 22, 0);
                Ring(d, "AurWaitRing", now);
                if (d.TryGetValue("AurWaitText", out w)) UiText.Set(w, UiText.L("Reading your characters from the server", "بنقرا شخصياتك من السيرفر") + new string('.', 1 + (int)(now * 2.2f) % 3));
            }
            else if (mode == "chooser")
            {
                Ring(d, "AurChRing0", now); Ring(d, "AurChRing1", now);
            }
        }

        public static void Tick()
        {
            if (!hooked) Hook();
            var now = DateTime.UtcNow;
            float dt = lastTick == DateTime.MinValue ? 0.016f : (float)Math.Min(0.25, (now - lastTick).TotalSeconds); lastTick = now;
            bool loading = false; try { loading = TaleWorlds.Engine.LoadingWindow.IsLoadingWindowActive; } catch { }
            // our pictures must stay on the graphics card while our screens are up; if anything dropped them, they come back now
            try
            {
                if (ours != null && loading && (now - spriteCheck).TotalSeconds > 0.5)
                {
                    spriteCheck = now;
                    AurelionSkin.EnsureSprite("aur_load", "aur_load_1.png"); AurelionSkin.EnsureSprite("aur_v5", "aur_v5_1.png"); AurelionSkin.EnsureSprite("aur_v6", "aur_v6_1.png");
                    if (ours == "AurChooserWait") AurelionSkin.EnsureSprite("aur_bg_hall_dim", "aur_bg_hall_dim_1.png");
                }
            }
            catch { }
            // without AurMotionWidget the game's tick moves what it can
            try
            {
                if (!UiMotion.Ready && ours != null && loading && ids != null)
                {
                    idsSince += dt;
                    Animate(ids, idsMode, idsSince, dt);
                }
            }
            catch (Exception e) { if (++animErrors <= 3) Log.W("UiLoading anim: " + e.Message); }
            // back on the game's main menu with no world: the next loading screen is the game's own again
            try
            {
                var top = TaleWorlds.ScreenSystem.ScreenManager.TopScreen;
                if (Slots.Joining && TaleWorlds.CampaignSystem.Campaign.Current == null && top != null && top.GetType().Name == "GauntletInitialScreen"
                    && !loading && !Slots.ChooserOpen)
                {
                    if (menuSince == DateTime.MinValue) menuSince = DateTime.UtcNow;
                    else if ((DateTime.UtcNow - menuSince).TotalSeconds > 5) { Slots.Joining = false; menuSince = DateTime.MinValue; }
                }
                else menuSince = DateTime.MinValue;
            }
            catch { }
        }
        static DateTime spriteCheck = DateTime.MinValue;

        static void Hook()
        {
            try { var ready = UiMotion.Ready; } catch { }
            hooked = true;
            try
            {
                var t = AccessTools.TypeByName("TaleWorlds.MountAndBlade.GauntletUI.GauntletDefaultLoadingWindowManager");
                var m = t == null ? null : AccessTools.Method(t, "TaleWorlds.Engine.ILoadingWindowManager.EnableLoadingWindow");
                if (m == null || SubModule.H == null) { Log.W("UiLoading: loading screen hook not found, no tips"); return; }
                SubModule.H.Patch(m, prefix: new HarmonyMethod(typeof(UiLoading), "BeforeEnable"), postfix: new HarmonyMethod(typeof(UiLoading), "OnEnable"));
                Log.W("UiLoading: tips ready");
            }
            catch (Exception e) { Log.W("UiLoading: tips hook failed: " + e.Message); }
            // Coop writes its loading lines in English only: Arabic players read them in Arabic (same meaning, nothing else changes)
            try
            {
                var li = AccessTools.TypeByName("GameInterface.Services.UI.Interfaces.LoadingInterface");
                var sm = li == null ? null : AccessTools.Method(li, "SetLoadingMessage", new[] { typeof(string), typeof(string) });
                if (sm == null) { Log.W("UiLoading: Coop loading text not found, it stays in English"); return; }
                SubModule.H.Patch(sm, prefix: new HarmonyMethod(typeof(UiLoading), "Translate"));
                Log.W("UiLoading: Coop loading text in the player's language");
            }
            catch (Exception e) { Log.W("UiLoading: Coop text hook failed: " + e.Message); }
        }

        static readonly Dictionary<string, string> Ar = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Connecting to Coop Server", "بنتصل بسيرفر أوريليون" },
            { "Connecting...", "بنتصل..." },
            { "Contacting the server...", "بنكلّم السيرفر..." },
            { "Contacting the host through Steam...", "بنكلّم السيرفر عن طريق ستيم..." },
            { "Connection attempt cancelled", "اتلغت محاولة الاتصال" },
            { "Stop Waiting", "كفاية انتظار" },
            { "Applying patches...", "بنجهّز اللعبة..." },
            { "Applying synced object lifetimes...", "بنظبط العالم..." },
            { "Joining Coop Campaign", "داخلين عالم أوريليون" },
            { "Loading Host Campaign", "بنحمّل عالم السيرفر" },
            { "Loading campaign save...", "بنحمّل العالم..." },
            { "Loading host save data...", "بنحمّل بيانات العالم..." },
            { "Preparing host save data...", "السيرفر بيجهّز بيانات العالم..." },
            { "Waiting for host save data...", "مستنيين بيانات العالم..." },
            { "Waiting for the server to load the campaign save...", "مستنيين السيرفر يحمّل العالم..." },
            { "Creating remote player heroes...", "بنجهّز أبطال اللاعيبة..." },
            { "Entering campaign...", "داخلين العالم..." },
            { "Catching up to the host...", "بنلحق بالسيرفر..." },
            { "Host save data received.", "وصلت بيانات العالم." },
            { "Sending your character to the host...", "بنبعت شخصيتك للسيرفر..." },
        };
        static string ToArabic(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var t = s.Trim(); string a;
            if (Ar.TryGetValue(t, out a)) return a;
            // "Catching up to the host... 33,814 packets remaining"
            const string catching = "Catching up to the host...";
            if (t.StartsWith(catching, StringComparison.Ordinal))
            {
                var rest = t.Substring(catching.Length).Trim();
                var cut = rest.IndexOf(" packets remaining", StringComparison.Ordinal);
                if (cut > 0) return "بنلحق بالسيرفر... فاضل " + rest.Substring(0, cut);
                return "بنلحق بالسيرفر...";
            }
            const string waiting = "Waiting for host save data...";
            if (t.StartsWith(waiting, StringComparison.Ordinal)) {
                var r = t.Substring(waiting.Length).Trim();
                var rp = r.IndexOf(" save packets remaining", StringComparison.Ordinal);
                if (rp > 0) return "بنستلم بيانات العالم... فاضل " + r.Substring(0, rp).Trim();
                return "مستنيين بيانات العالم... " + r;
            }
            var sp = t.IndexOf(" save packets remaining", StringComparison.Ordinal);
            if (sp > 0) return "بنستلم بيانات العالم... فاضل " + t.Substring(0, sp).Trim();
            return s;
        }
        public static void Translate(ref string titleText, ref string descriptionText)
        {
            Track(titleText, descriptionText);
            try { if (!UiText.Arabic) return; titleText = ToArabic(titleText); descriptionText = ToArabic(descriptionText); }
            catch { }
        }

        // just before a loading screen shows: ours when the player is going into (or is in) the world, the game's otherwise.
        // The movie is swapped while still hidden, so nothing flashes.
        public static void BeforeEnable(object __instance)
        {
            try
            {
                if (__instance == null) return;
                // into the world: our loading screen. From the launcher's Play until the choice opens: the choice's own hall,
                // so the game's logo is followed straight by the character choice. Anything else: the game's own.
                string want = null;
                if (Slots.Joining || TaleWorlds.CampaignSystem.Campaign.Current != null) want = "AurLoadingWindow";
                else if (Slots.LaunchCover && !Slots.ChooserOpen) want = "AurChooserWait";
                if (want != null && UiScreens.IsOff(want)) want = null;
                // our screen only once it is registered (and its file is a real one): otherwise the game's own stays
                if (want != null && !UiScreens.IsRegistered(UiMotion.Movie(want))) want = null;
                if (want == ours) return;
                var t = __instance.GetType();
                // 1.4.8 kept the loading movie in a "_movie" field; 1.5.7 keeps it only inside the layer (its movie list)
                var fl = AccessTools.Field(t, "_gauntletLayer"); var fm = AccessTools.Field(t, "_movie"); var fv = AccessTools.Field(t, "_loadingWindowViewModel");
                if (fl == null || fv == null) { if (++swapErrors <= 1) Log.W("UiLoading: the game's loading screen manager changed, its own loading screen stays"); return; }
                var layer = fl.GetValue(__instance) as GauntletLayer;
                var vm = fv.GetValue(__instance) as ViewModel;
                if (layer == null || vm == null) return;
                var old = fm != null ? fm.GetValue(__instance) as GauntletMovieIdentifier : LayerMovie(layer);
                if (want != null && !AurelionSkin.EnsureSprite("aur_v6", "aur_v6_1.png")) return;
                if (want == "AurLoadingWindow" && (!AurelionSkin.EnsureSprite("aur_load", "aur_load_1.png") || !AurelionSkin.EnsureSprite("aur_v5", "aur_v5_1.png"))) return;
                if (want == "AurChooserWait" && (!AurelionSkin.EnsureSprite("aur_bg_hall_dim", "aur_bg_hall_dim_1.png") || !AurelionSkin.EnsureSprite("aur_v5", "aur_v5_1.png"))) return;
                var fresh = layer.LoadMovie(want == null ? "LoadingWindow" : UiMotion.Movie(want), vm);   // built first: if it fails, the old one stays
                if (fresh == null) return;
                if (old != null) layer.ReleaseMovie(old);
                if (fm != null) fm.SetValue(__instance, fresh);
                current = fresh;
                ours = want;
                ids = null;
                Log.W("UiLoading: " + (want == null ? "the game's own loading screen" : want + (UiMotion.Ready ? "" : " (plain motion)")));
            }
            catch (Exception e) { if (++swapErrors <= 3) Log.W("UiLoading swap: " + (e.InnerException ?? e).Message); }
        }

        // the movie the loading layer shows now: the one we put there, otherwise the last one in the layer's own list
        static GauntletMovieIdentifier current;
        static System.Reflection.FieldInfo movieList;
        static GauntletMovieIdentifier LayerMovie(GauntletLayer layer)
        {
            GauntletMovieIdentifier last = null;
            try
            {
                if (movieList == null) movieList = AccessTools.Field(typeof(GauntletLayer), "_movieIdentifiers");
                var list = movieList == null ? null : movieList.GetValue(layer) as System.Collections.IEnumerable;
                if (list != null)
                    foreach (var o in list)
                    {
                        var m = o as GauntletMovieIdentifier;
                        if (m == null) continue;
                        if (ReferenceEquals(m, current)) return m;
                        last = m;
                    }
            }
            catch { }
            return last;
        }

        public static void OnEnable(object __instance)
        {
            try
            {
                if (ours == null || __instance == null) return;
                var f = AccessTools.Field(__instance.GetType(), "_gauntletLayer");
                var layer = f == null ? null : f.GetValue(__instance) as GauntletLayer;
                if (layer == null || layer.UIContext == null) return;
                liveLayer = layer; liveShown = null; AskLive();
                if (UiMotion.Ready) return;   // AurMotionWidget sets the texts and moves the scene itself
                ids = Index(layer.UIContext.Root);
                idsMode = ours == "AurChooserWait" ? "wait" : "load";
                idsSince = Begin(ids, idsMode);
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ the herald
    // When a player arrives on the map, a short card greets them by name under their culture's medallion: the date of the realm,
    // their clan and kingdom, and how many players are in the world right now. It slides in, the hairline opens from the centre,
    // and it leaves by itself after a few seconds. It never takes the mouse and shows once per arrival.
    public class HeraldVM : TaleWorlds.Library.ViewModel
    {
        float alpha, y, line; string kicker = "", title = "", line3 = "";
        [TaleWorlds.Library.DataSourceProperty] public float Alpha { get { return alpha; } set { if (value != alpha) { alpha = value; OnPropertyChangedWithValue(value, "Alpha"); } } }
        [TaleWorlds.Library.DataSourceProperty] public float Y { get { return y; } set { if (value != y) { y = value; OnPropertyChangedWithValue(value, "Y"); } } }
        [TaleWorlds.Library.DataSourceProperty] public float Line { get { return line; } set { if (value != line) { line = value; OnPropertyChangedWithValue(value, "Line"); } } }
        [TaleWorlds.Library.DataSourceProperty] public string Kicker { get { return kicker; } set { if (value != kicker) { kicker = value ?? ""; OnPropertyChangedWithValue(kicker, "Kicker"); } } }
        [TaleWorlds.Library.DataSourceProperty] public string Title { get { return title; } set { if (value != title) { title = value ?? ""; OnPropertyChangedWithValue(title, "Title"); } } }
        [TaleWorlds.Library.DataSourceProperty] public string Line3 { get { return line3; } set { if (value != line3) { line3 = value ?? ""; OnPropertyChangedWithValue(line3, "Line3"); } } }
        string p1 = ""; [TaleWorlds.Library.DataSourceProperty] public string P1 { get { return p1; } set { if (value != p1) { p1 = value ?? ""; OnPropertyChangedWithValue(p1, "P1"); OnPropertyChangedWithValue(p1.Length > 0, "HasP1"); } } }
        [TaleWorlds.Library.DataSourceProperty] public bool HasP1 { get { return p1.Length > 0; } }
        string p2 = ""; [TaleWorlds.Library.DataSourceProperty] public string P2 { get { return p2; } set { if (value != p2) { p2 = value ?? ""; OnPropertyChangedWithValue(p2, "P2"); OnPropertyChangedWithValue(p2.Length > 0, "HasP2"); } } }
        [TaleWorlds.Library.DataSourceProperty] public bool HasP2 { get { return p2.Length > 0; } }
        string p3 = ""; [TaleWorlds.Library.DataSourceProperty] public string P3 { get { return p3; } set { if (value != p3) { p3 = value ?? ""; OnPropertyChangedWithValue(p3, "P3"); OnPropertyChangedWithValue(p3.Length > 0, "HasP3"); } } }
        [TaleWorlds.Library.DataSourceProperty] public bool HasP3 { get { return p3.Length > 0; } }
    }
    public class UiHerald : GlobalLayer
    {
        static UiHerald open; static object shownFor; static DateTime readySince = DateTime.MinValue; static int errors;
        HeraldVM vm; GauntletLayer layer; object movie; DateTime start;
        const float In = 0.6f, LineFrom = 0.25f, LineTo = 1.2f, Hold = 5.4f, Out = 0.8f;

        // called every frame
        public static void Tick(bool onMap)
        {
            try
            {
                if (open != null)
                {
                    // a town menu, a conversation or any other screen takes the place: the welcome leaves at once instead of sitting on top of it
                    bool busy = !onMap;
                    try { var cc = TaleWorlds.CampaignSystem.Campaign.Current; if (cc == null || cc.CurrentMenuContext != null || (cc.ConversationManager != null && cc.ConversationManager.IsConversationInProgress)) busy = true; } catch { }
                    if (busy) open.Leave(); else open.Step();
                    return;
                }
                // team machines only (dev-tools marker): Ctrl+Shift+F8 shows the welcome again
                // (the keyboard is not ready during the first frames of the game: that threw "Object reference not set" at every start)
                try
                {
                    if (UiKeep.Dev && TaleWorlds.InputSystem.Input.IsKeyPressed(TaleWorlds.InputSystem.InputKey.F8)
                        && TaleWorlds.InputSystem.Input.IsKeyDown(TaleWorlds.InputSystem.InputKey.LeftControl) && TaleWorlds.InputSystem.Input.IsKeyDown(TaleWorlds.InputSystem.InputKey.LeftShift))
                        shownFor = null;
                }
                catch { }
                var c = TaleWorlds.CampaignSystem.Campaign.Current;
                if (c == null || !onMap) { readySince = DateTime.MinValue; return; }   // Hero.MainHero throws before a campaign exists (1.5.7)
                var h = TaleWorlds.CampaignSystem.Hero.MainHero;
                bool loading = false;
                try { loading = TaleWorlds.Engine.LoadingWindow.IsLoadingWindowActive; } catch { }
                bool menuOpen = false; try { menuOpen = c.CurrentMenuContext != null; } catch { }
                if (h == null || loading || menuOpen || ReferenceEquals(shownFor, c)) { readySince = DateTime.MinValue; return; }
                if (readySince == DateTime.MinValue) { readySince = DateTime.UtcNow; return; }
                if ((DateTime.UtcNow - readySince).TotalSeconds < 1.4) return;   // let the loading screen fade first
                shownFor = c; Show(h);
            }
            catch (Exception e) { if (++errors <= 2) Log.W("UiHerald: " + e.Message); Close(); }
        }

        static void Show(TaleWorlds.CampaignSystem.Hero h)
        {
            AurelionSkin.EnsureSprite("aur_v6", "aur_v6_1.png"); AurelionSkin.EnsureSprite("aur_cult6", "aur_cult6_1.png"); AurelionSkin.EnsureSprite("aur_load", "aur_load_1.png");
            var vm = new HeraldVM();
            bool ar = UiText.Arabic;
            string name = h.Name != null ? h.Name.ToString() : "";
            string date = "";
            try { date = TaleWorlds.CampaignSystem.CampaignTime.Now.ToString(); } catch { }
            vm.Kicker = (ar ? "أوريليون" : "AURELION") + (date.Length > 0 ? "  ·  " + date : "");
            vm.Title = ar ? "نوّرت المملكة يا " + name : "The realm greets you, " + name;
            var parts = new List<string>();
            if (h.Clan != null && h.Clan.Name != null) parts.Add(h.Clan.Name.ToString());
            if (h.Clan != null && h.Clan.Kingdom != null && h.Clan.Kingdom.Name != null) parts.Add(h.Clan.Kingdom.Name.ToString());
            else parts.Add(ar ? "من غير مملكة" : "no kingdom yet");
            int n = UiLoading.LiveCount;
            if (n > 0) parts.Add(ar ? (n == 1 ? "لاعب واحد أونلاين" : n == 2 ? "لاعبين أونلاين" : n + (n <= 10 ? " لاعبين" : " لاعب") + " أونلاين")
                                    : n + (n == 1 ? " player online" : " players online"));
            vm.Line3 = string.Join("  ·  ", parts.ToArray());
            // option ج: three pills (the culture, the clan and kingdom, the players online)
            try { vm.P1 = h.Culture != null && h.Culture.Name != null ? h.Culture.Name.ToString() : ""; } catch { }
            vm.P2 = string.Join("  ·  ", parts.GetRange(0, Math.Min(2, parts.Count)).ToArray());
            vm.P3 = parts.Count > 2 ? parts[2] : "";
            vm.Alpha = 0; vm.Y = -18; vm.Line = 0;
            var s = new UiHerald();
            s.vm = vm;
            s.layer = new GauntletLayer("AurelionHerald", 2500, false);
            s.movie = s.layer.LoadMovie("AurWelcome", vm);
            s.Layer = s.layer;
            ScreenManager.AddGlobalLayer(s, false);
            s.start = DateTime.UtcNow;
            open = s;
            // the medallion of the hero's culture (cultures without a medallion keep the Aurelion one)
            try
            {
                var cid = h.Culture != null ? h.Culture.StringId : null;
                var sd = UIResourceManager.SpriteData;
                var sp = cid == null || sd == null ? null : sd.GetSprite("aur_cult6\\bg_" + cid);   // the painting of the hero's culture (others keep the realm's picture)
                if (sp != null && s.layer.UIContext != null)
                    UiText.Walk(s.layer.UIContext.Root, w => { if (w.Id == "AurWPic") w.Sprite = sp; });
            }
            catch { }
            Log.W("UiHerald: welcome shown");
        }

        static float Ease(float t) { t = t < 0 ? 0 : (t > 1 ? 1 : t); return 1f - (1f - t) * (1f - t) * (1f - t); }
        // jump straight to the fade-out (once)
        void Leave()
        {
            var t = (float)(DateTime.UtcNow - start).TotalSeconds;
            if (t < Hold) start = DateTime.UtcNow.AddSeconds(-Hold);
            Step();
        }
        void Step()
        {
            var t = (float)(DateTime.UtcNow - start).TotalSeconds;
            if (t < Hold) { var a = Ease(t / In); vm.Alpha = a; vm.Y = -18f * (1f - a); }
            else { var a = Ease((t - Hold) / Out); vm.Alpha = 1f - a; vm.Y = -10f * a; }
            vm.Line = 560f * Ease((t - LineFrom) / (LineTo - LineFrom));
            if (t >= Hold + Out) Close();
        }

        static void Close()
        {
            var s = open; open = null; if (s == null) return;
            try { if (s.movie != null) s.layer.ReleaseMovie((GauntletMovieIdentifier)s.movie); } catch { }
            try { AurLayers.Remove(s); } catch (Exception e) { Log.W("UiHerald close: " + e.Message); }
            try { s.vm.OnFinalize(); } catch { }
        }
    }

    // ------------------------------------------------------------------ motion that follows the screen, not the game
    // While a loading screen is up the game's own tick can stop for seconds, but the interface is still drawn every frame.
    // This widget sits invisible inside our screens and moves its neighbours (by Id) from the interface's own update,
    // so the motion stays smooth whatever the game is doing. Mode: "load" (loading screen), "wait" (the choice being read
    // at start-up), "chooser" (the character choice).
    public class AurMotionWidget : Widget
    {
        public AurMotionWidget(UIContext context) : base(context) { }

        string mode = "load";
        public string Mode { get { return mode; } set { mode = value ?? "load"; } }

        Dictionary<string, Widget> ids; Widget scope; float since; int errors;

        protected override void OnLateUpdate(float dt)
        {
            base.OnLateUpdate(dt);
            try
            {
                var root = ParentWidget;
                if (root == null) return;
                if (ids == null || scope != root) { scope = root; ids = UiLoading.Index(root); since = UiLoading.Begin(ids, mode); }
                since += dt < 0 ? 0 : (dt > 0.1f ? 0.1f : dt);
                UiLoading.Animate(ids, mode, since, dt);
            }
            catch (Exception e) { if (++errors <= 3) Log.W("UiMotion " + mode + ": " + e.Message); }
        }
    }

    public static class UiMotion
    {
        // one clock for every Aurelion scene, so the background and the embers carry on across screens
        public static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        public static float Now { get { return (float)Clock.Elapsed.TotalSeconds; } }

        static int state;   // 0 unknown, 1 ready, -1 not available
        // true when the interface knows AurMotionWidget; our screens then carry it. Otherwise the plain variants load
        // ("...Lite") and the game's tick drives what it can.
        public static bool Ready
        {
            get
            {
                if (state == 0) state = Register() ? 1 : -1;
                return state == 1;
            }
        }
        public static string Movie(string name) { return Ready ? name : name + "Lite"; }

        static bool Register()
        {
            try
            {
                var t = typeof(AurMotionWidget);
                // the widget list the interface collected at start-up
                var infos = typeof(WidgetInfo).GetField("_widgetInfos", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                var dict = infos == null ? null : infos.GetValue(null) as System.Collections.IDictionary;
                if (dict != null && !dict.Contains(t)) { dict[t] = new WidgetInfo(t); Log.W("UiMotion: widget info added"); }
                var uiRes = typeof(UIResourceManager);
                var fp = uiRes == null ? null : uiRes.GetProperty("WidgetFactory", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var factory = fp == null ? null : fp.GetValue(null, null);
                if (factory == null) { Log.W("UiMotion: widget factory not found, screens use the plain motion"); return false; }
                var isB = factory.GetType().GetMethod("IsBuiltinType", new[] { typeof(string) });
                if (isB != null && (bool)isB.Invoke(factory, new object[] { t.Name })) { Log.W("UiMotion: ready"); return true; }
                var bf = factory.GetType().GetField("_builtinTypes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var bt = bf == null ? null : bf.GetValue(factory) as System.Collections.IDictionary;
                if (bt == null) { Log.W("UiMotion: widget list not found, screens use the plain motion"); return false; }
                bt[t.Name] = t;
                var ok = isB == null || (bool)isB.Invoke(factory, new object[] { t.Name });
                Log.W(ok ? "UiMotion: ready (registered)" : "UiMotion: registration did not hold, screens use the plain motion");
                return ok;
            }
            catch (Exception e) { Log.W("UiMotion: " + (e.InnerException ?? e).Message + " - screens use the plain motion"); return false; }
        }
    }



    // ------------------------------------------------------------------ the banner board (Banner.dc.html) on the game's banner editor
    // The game's editor stays (its emblem list, colours, size, the shield and the character); our buttons in BannerEditor.xml add
    // what it does not have: emblems by kind, arrangements of several emblems, moving/turning/mirroring, the background pattern,
    // three saved banners, the banner code, undo/redo, and whether a clan of this world already carries the same banner.
    // Every change rebuilds the banner from its code (Banner.Deserialize keeps the same object, so the game's screen, the shield
    // and character creation all see it) and asks the game's view to redraw the flag and the shield next frame.
    public static class UiBanner
    {
        static object view; static Widget root; static Dictionary<string, Widget> ids = new Dictionary<string, Widget>(StringComparer.Ordinal);
        static readonly HashSet<Widget> hooked = new HashSet<Widget>();
        static Widget grid; static int cat, gridCount = -1, preset, slot = -1, errors; static bool linked;
        static string lastCode, openCode, status = ""; static float ratio = 1f;
        static readonly List<string> undo = new List<string>(), redo = new List<string>();
        static string[] slots;
        static DateTime next = DateTime.MinValue;
        static bool Ar { get { return UiText.Arabic; } }
        static string L(string en, string ar) { return UiText.L(en, ar); }

        static object Fld(object o, string name)
        {
            for (var t = o == null ? null : o.GetType(); t != null; t = t.BaseType)
            { var f = t.GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic); if (f != null) return f.GetValue(o); }
            return null;
        }
        static void SetFld(object o, string name, object v)
        {
            for (var t = o == null ? null : o.GetType(); t != null; t = t.BaseType)
            { var f = t.GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic); if (f != null) { f.SetValue(o, v); return; } }
        }
        static object Prop(object o, string name)
        {
            if (o == null) return null;
            var p = o.GetType().GetProperty(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            return p == null ? null : p.GetValue(o, null);
        }

        // the game's BannerEditorView: inside character creation, or the clan screen's banner editor
        static object FindView()
        {
            var top = ScreenManager.TopScreen;
            if (top == null) return null;
            var tn = top.GetType().Name;
            if (tn.IndexOf("CharacterCreation", StringComparison.Ordinal) >= 0)
            {
                var stage = Fld(top, "_currentStageView");
                return stage == null ? null : Fld(stage, "_bannerEditorView");
            }
            if (tn == "GauntletBannerEditorScreen") return Fld(top, "_bannerEditorLayer");
            return null;
        }

        public static void Tick()
        {
            try
            {
                if (DateTime.UtcNow < next) return;
                next = DateTime.UtcNow.AddMilliseconds(90);
                var v = FindView();
                var layer = v == null ? null : Prop(v, "GauntletLayer") as GauntletLayer;
                var r = layer == null || layer.UIContext == null ? null : layer.UIContext.Root;
                var b = Banner(v);
                if (r == null || b == null) { if (view != null) Reset(); return; }
                if (!ReferenceEquals(v, view)) { Reset(); view = v; openCode = b.Serialize(); lastCode = openCode; LoadSlots(); }
                if (!ReferenceEquals(r, root) || !ids.ContainsKey("AurBnLeft")) Build(r);
                if (!ids.ContainsKey("AurBnLeft")) return;   // not our file (another mod's editor): nothing to do

                var code = b.Serialize();
                if (code != lastCode)
                {
                    // the game's own controls changed the emblem, a colour or the size: remember for undo, and keep our extra emblems with it
                    if (lastCode != null) { Push(undo, lastCode); redo.Clear(); }
                    if (linked && Follow(lastCode, code)) code = b.Serialize();
                    lastCode = code; Check();
                }
                var vm = Prop(v, "DataSource") as TaleWorlds.CampaignSystem.ViewModelCollection.BannerEditorVM;
                if (vm != null && !ReferenceEquals(paletteFor, vm)) { paletteFor = vm; FullPalette(vm); }
                if (grid != null && vm != null && vm.IconsList != null && gridCount != vm.IconsList.Count) { gridCount = vm.IconsList.Count; Filter(vm); }
                Show();
            }
            catch (Exception e) { if (++errors <= 3) Log.W("UiBanner: " + e.Message); }
        }

        // every colour of the game in both colour grids (character creation offers only the culture's few), ordered by shade;
        // the new swatches use the editor's own selection handlers, so picking one works exactly like the game's
        static object paletteFor;
        static void FullPalette(TaleWorlds.CampaignSystem.ViewModelCollection.BannerEditorVM vm)
        {
            try
            {
                if (vm.PrimaryColorList == null || vm.SigilColorList == null || vm.PrimaryColorList.Count == 0 || vm.SigilColorList.Count == 0) return;
                var a1 = Fld(vm.PrimaryColorList[0], "_onSelection") as Action<TaleWorlds.Core.ViewModelCollection.BannerEditor.BannerColorVM>;
                var a2 = Fld(vm.SigilColorList[0], "_onSelection") as Action<TaleWorlds.Core.ViewModelCollection.BannerEditor.BannerColorVM>;
                if (a1 == null || a2 == null) return;
                var all = new List<KeyValuePair<int, uint>>();
                // the palette is not public in this game version: read it by name
                var pp = typeof(TaleWorlds.Core.BannerManager).GetProperty("ColorPalette", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                var dict = pp == null ? null : pp.GetValue(null, null) as System.Collections.IEnumerable;
                if (dict == null) return;
                foreach (var o in dict)
                {
                    try
                    {
                        var key = (int)o.GetType().GetProperty("Key").GetValue(o, null);
                        var val = o.GetType().GetProperty("Value").GetValue(o, null);
                        var col = (uint)val.GetType().GetProperty("Color").GetValue(val, null);
                        all.Add(new KeyValuePair<int, uint>(key, col));
                    }
                    catch { }
                }
                all.Sort((x, y) => Shade(x.Value).CompareTo(Shade(y.Value)));
                Fill(vm.PrimaryColorList, all, a1);
                Fill(vm.SigilColorList, all, a2);
            }
            catch (Exception e) { if (++errors <= 6) Log.W("UiBanner palette: " + e.Message); }
        }
        static void Fill(TaleWorlds.Library.MBBindingList<TaleWorlds.Core.ViewModelCollection.BannerEditor.BannerColorVM> list, List<KeyValuePair<int, uint>> all, Action<TaleWorlds.Core.ViewModelCollection.BannerEditor.BannerColorVM> act)
        {
            var have = new HashSet<int>(); foreach (var c in list) have.Add(c.ColorID);
            var keep = new List<TaleWorlds.Core.ViewModelCollection.BannerEditor.BannerColorVM>(list);
            foreach (var kv in all) if (!have.Contains(kv.Key)) keep.Add(new TaleWorlds.Core.ViewModelCollection.BannerEditor.BannerColorVM(kv.Key, kv.Value, act));
            keep.Sort((x, y) => Shade(x.Color).CompareTo(Shade(y.Color)));
            list.Clear(); foreach (var c in keep) list.Add(c);
        }
        // greys first (dark to light), then the colours around the wheel, dark to light inside each step of hue
        static double Shade(uint c)
        {
            double r = ((c >> 16) & 255) / 255.0, g = ((c >> 8) & 255) / 255.0, b = (c & 255) / 255.0;
            double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn, h = 0;
            if (d < 0.08) return mx;   // grey
            if (mx == r) h = ((g - b) / d) % 6; else if (mx == g) h = (b - r) / d + 2; else h = (r - g) / d + 4;
            h = (h * 60 + 360) % 360;
            return 1 + Math.Floor(h / 15) + mx * 0.9;
        }

        static TaleWorlds.Core.Banner Banner(object v) { return v == null ? null : Prop(v, "Banner") as TaleWorlds.Core.Banner; }

        static void Reset()
        {
            view = null; root = null; ids.Clear(); hooked.Clear(); grid = null; cat = 0; gridCount = -1; preset = 0; slot = -1;
            linked = false; lastCode = null; openCode = null; undo.Clear(); redo.Clear(); status = "";
        }

        static void Build(Widget r)
        {
            root = r; ids.Clear(); grid = null;
            UiText.Walk(r, w =>
            {
                if (string.IsNullOrEmpty(w.Id)) return;
                if (w.Id == "IconsGrid") grid = w;
                if (w.Id.StartsWith("AurBn", StringComparison.Ordinal) && !ids.ContainsKey(w.Id)) ids[w.Id] = w;
            });
            foreach (var kv in ids)
            {
                var bw = kv.Value as ButtonWidget;
                if (bw == null || !kv.Key.StartsWith("AurBnB_", StringComparison.Ordinal) || hooked.Contains(bw)) continue;
                var act = kv.Key.Substring(7);
                bw.ClickEventHandlers.Add(w => { try { Do(act); } catch (Exception e) { if (++errors <= 6) Log.W("UiBanner " + act + ": " + e.Message); } });
                hooked.Add(bw);
            }
            gridCount = -1; Texts(); Check();
        }

        // ---- texts (English / Arabic)
        static void T(string id, string text) { Widget w; if (ids.TryGetValue("AurBnT_" + id, out w)) UiText.Set(w, text); }
        static readonly string[][] Cats =
        {
            new[] { "All", "الكل" }, new[] { "Animals", "حيوانات" }, new[] { "Plants", "نباتات" },
            new[] { "Crafted", "مصنوعات" }, new[] { "Signs", "رموز" }, new[] { "Shapes", "أشكال" },
        };
        static void Texts()
        {
            T("LTitle", L("Banner workshop", "ورشة الراية"));
            T("LSub", L("Arrange, move and keep your banners", "رتّب وحرّك واحفظ راياتك"));
            T("Arr", L("Arrangement", "الترتيب")); T("ArrN", L("the emblem repeats", "الشعار بيتكرر"));
            T("Lay1", L("One", "واحد")); T("Lay2", L("Pair", "اتنين متقابلين"));
            T("Lay3", L("Column", "تلاتة في عمود")); T("Lay4", L("Four corners", "أربع أركان"));
            T("Lay5", L("Large", "شعار كبير")); T("Lay6", L("Ring", "دايرة"));
            T("Move", L("Place", "المكان")); T("MoveN", L("all emblems together", "الشعارات كلها مع بعض"));
            T("Up", L("Up", "فوق")); T("Down", L("Down", "تحت")); T("Left", L("Left", "شمال")); T("Right", L("Right", "يمين"));
            T("RotL", L("Turn left", "لف شمال")); T("RotR", L("Turn right", "لف يمين"));
            T("Flip", L("Mirror", "اقلب")); T("Center", L("Centre", "في النص"));
            T("Pat", L("Background pattern", "نقشة الخلفية")); T("PatN", L("two colours", "بلونين"));
            T("PatPrev", ">"); T("PatNext", "<");
            T("Saved", L("My banners", "راياتي")); T("SavedN", L("kept on this computer", "محفوظة على جهازك"));
            T("Save", L("Save in this slot", "احفظ في الخانة")); T("Forget", L("Empty the slot", "فضّي الخانة"));
            T("Copy", L("Copy banner code", "انسخ كود الراية")); T("Paste", L("Paste a code", "الصق كود"));
            T("Tools", L("Tools", "أدوات"));
            T("Back", L("Back", "رجوع"));
            T("Undo", L("Undo", "رجّع")); T("Redo", L("Redo", "قدّم")); T("Random", L("Random", "عشوائي")); T("Reset", L("As it was", "زي الأول"));
            T("Hint", L("Turn the character with the mouse to see the banner on the flag and the shield",
                        "لف الشخصية بالماوس عشان تشوف الراية على العلم والدرع"));
        }

        // ---- emblems by kind: icon ids 1xx animals, 2xx plants, 3xx crafted, 4xx signs, 5xx shapes (Native banner_icons.xml)
        static int Kind(int id) { int k = id / 100; return k >= 1 && k <= 5 ? k : 0; }
        static void Filter(TaleWorlds.CampaignSystem.ViewModelCollection.BannerEditorVM vm)
        {
            var n = new int[6];
            for (int i = 0; i < vm.IconsList.Count; i++) { n[0]++; n[Kind(vm.IconsList[i].IconID)]++; }
            for (int c = 0; c < 6; c++) T("Cat" + c, (Ar ? Cats[c][1] : Cats[c][0]) + "\n" + n[c]);
            int shown = 0;
            for (int i = 0; i < grid.ChildCount && i < vm.IconsList.Count; i++)
            {
                bool on = cat == 0 || Kind(vm.IconsList[i].IconID) == cat;
                var w = grid.GetChild(i); if (w.IsVisible != on) w.IsVisible = on;
                if (on) shown++;
            }
            T("Count", Ar ? shown + " شعار" + (cat == 0 ? "" : " في " + Cats[cat][1]) : shown + " emblems" + (cat == 0 ? "" : " in " + Cats[cat][0].ToLowerInvariant()));
        }

        // ---- the banner as numbers: layer = mesh, colour, colour 2, size x, size y, x, y, stroke, mirror, degrees
        static List<int[]> Parse(string code)
        {
            var list = new List<int[]>();
            if (string.IsNullOrEmpty(code)) return list;
            var p = code.Split('.');
            for (int i = 0; i + 9 < p.Length; i += 10)
            {
                var a = new int[10];
                for (int k = 0; k < 10; k++) { int x; if (!int.TryParse(p[i + k], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out x)) return new List<int[]>(); a[k] = x; }
                list.Add(a);
            }
            return list;
        }
        static string Code(List<int[]> list)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var a in list)
                for (int k = 0; k < 10; k++) { if (sb.Length > 0) sb.Append('.'); sb.Append(a[k].ToString(System.Globalization.CultureInfo.InvariantCulture)); }
            return sb.ToString();
        }
        static int[] Copy(int[] a) { return (int[])a.Clone(); }
        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }

        // put a code on the banner the game is editing; the flag, the shield and the game's lists follow
        static void Apply(string code, bool remember)
        {
            var b = Banner(view);
            if (b == null || string.IsNullOrEmpty(code) || !TaleWorlds.Core.Banner.IsValidBannerCode(code)) return;
            var cur = b.Serialize();
            if (code == cur) return;
            if (remember) { Push(undo, cur); redo.Clear(); }
            b.Deserialize(code);
            var vm = Prop(view, "DataSource") as TaleWorlds.CampaignSystem.ViewModelCollection.BannerEditorVM;
            if (vm != null)
            {
                try
                {
                    var sz = (int)b.GetIconSize().x;
                    if (sz >= vm.MinIconSize && sz <= vm.MaxIconSize && vm.CurrentIconSize != sz) vm.CurrentIconSize = sz;   // the slider follows (same size, nothing changes)
                }
                catch { }
                try
                {
                    int icon = b.GetIconMeshId(), c1 = b.GetPrimaryColorId(), c2 = b.GetIconColorId();
                    foreach (var i in vm.IconsList) { bool s = i.IconID == icon; if (i.IsSelected != s) i.IsSelected = s; }
                    foreach (var c in vm.PrimaryColorList) { bool s = c.ColorID == c1; if (c.IsSelected != s) c.IsSelected = s; }
                    foreach (var c in vm.SigilColorList) { bool s = c.ColorID == c2; if (c.IsSelected != s) c.IsSelected = s; }
                }
                catch { }
                try { if (vm.BannerVM != null) vm.BannerVM.BannerCode = b.Serialize(); } catch { }
            }
            SetFld(view, "_refreshBannersNextFrame", true);
            SetFld(view, "_refreshCharacterAndShieldNextFrame", true);
            lastCode = b.Serialize(); Check();
        }
        static void Push(List<string> st, string code) { if (st.Count > 0 && st[st.Count - 1] == code) return; st.Add(code); if (st.Count > 40) st.RemoveAt(0); }

        // the game changed the main emblem (its picture, colour or size): the repeated emblems take the same change
        static bool Follow(string before, string after)
        {
            var a = Parse(before); var b = Parse(after);
            if (a.Count < 3 || b.Count != a.Count) return false;
            var m0 = a[1]; var m1 = b[1];
            if (m0[0] == m1[0] && m0[1] == m1[1] && m0[2] == m1[2] && m0[3] == m1[3]) return false;
            float k = m0[3] > 0 ? (float)m1[3] / m0[3] : 1f;
            for (int i = 2; i < b.Count; i++)
            {
                b[i][0] = m1[0]; b[i][1] = m1[1]; b[i][2] = m1[2];
                b[i][3] = Clamp((int)Math.Round(b[i][3] * k), 40, 1400); b[i][4] = Clamp((int)Math.Round(b[i][4] * k), 40, 1400);
            }
            var bn = Banner(view); if (bn == null) return false;
            bn.Deserialize(Code(b));
            SetFld(view, "_refreshBannersNextFrame", true); SetFld(view, "_refreshCharacterAndShieldNextFrame", true);
            return true;
        }

        static void Do(string act)
        {
            var b = Banner(view); if (b == null) return;
            var L0 = Parse(b.Serialize()); if (L0.Count < 2) return;
            var bg = L0[0]; var main = L0[1];
            if (act.StartsWith("Cat", StringComparison.Ordinal))
            {
                int c; if (int.TryParse(act.Substring(3), out c)) cat = Clamp(c, 0, 5);
                var vm = Prop(view, "DataSource") as TaleWorlds.CampaignSystem.ViewModelCollection.BannerEditorVM;
                if (vm != null && grid != null) Filter(vm);
                return;
            }
            if (act.StartsWith("Lay", StringComparison.Ordinal))
            {
                int p; if (!int.TryParse(act.Substring(3), out p)) return;
                Apply(Code(Arrange(bg, main, p)), true); preset = p; linked = p != 1 && p != 5; return;
            }
            if (act.StartsWith("Slot", StringComparison.Ordinal))
            {
                int s; if (!int.TryParse(act.Substring(4), out s)) return;
                slot = Clamp(s - 1, 0, 2);
                if (!string.IsNullOrEmpty(slots[slot])) { Apply(slots[slot], true); linked = false; preset = 0; }
                return;
            }
            switch (act)
            {
                case "Up": Shift(L0, 0, -40); break;
                case "Down": Shift(L0, 0, 40); break;
                case "Left": Shift(L0, -40, 0); break;
                case "Right": Shift(L0, 40, 0); break;
                case "Center": Shift(L0, 764 - main[5], 764 - main[6]); break;
                case "RotL": Turn(L0, -15); break;
                case "RotR": Turn(L0, 15); break;
                case "Flip": for (int i = 1; i < L0.Count; i++) L0[i][8] = L0[i][8] == 0 ? 1 : 0; Apply(Code(L0), true); break;
                case "PatPrev": case "PatNext":
                {
                    int m = bg[0] < 1 || bg[0] > 36 ? 1 : bg[0];
                    m = act == "PatNext" ? (m % 36) + 1 : ((m + 34) % 36) + 1;
                    bg[0] = m;
                    if (bg[2] == bg[1]) bg[2] = main[1] != bg[1] ? main[1] : bg[1];   // a pattern needs a second colour: the emblem's
                    Apply(Code(L0), true); break;
                }
                case "Save":
                    if (slot < 0) slot = Array.FindIndex(slots, x => string.IsNullOrEmpty(x)); if (slot < 0) slot = 0;
                    slots[slot] = b.Serialize(); SaveSlots(); break;
                case "Forget": if (slot >= 0) { slots[slot] = null; SaveSlots(); } break;
                case "Copy": status = Clip(b.Serialize()) ? L("Code copied", "اتنسخ الكود") : L("Copy is not available here", "النسخ مش متاح هنا"); stamp = DateTime.UtcNow; break;
                case "Paste":
                {
                    var t = (Clip() ?? "").Trim();
                    if (TaleWorlds.Core.Banner.IsValidBannerCode(t) && Parse(t).Count >= 2 && Parse(t).Count <= 9) { Apply(t, true); linked = false; preset = 0; }
                    else { status = L("No banner code on the clipboard", "مفيش كود راية منسوخ"); stamp = DateTime.UtcNow; }
                    break;
                }
                case "Undo": if (undo.Count > 0) { var c = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1); Push(redo, b.Serialize()); Apply(c, false); } break;
                case "Redo": if (redo.Count > 0) { var c = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1); Push(undo, b.Serialize()); Apply(c, false); } break;
                case "Random": Apply(TaleWorlds.Core.Banner.CreateRandomClanBanner(new Random().Next()).Serialize(), true); linked = false; preset = 0; break;
                case "Reset": Apply(openCode, true); linked = false; preset = 0; break;
            }
        }

        static void Shift(List<int[]> L0, int dx, int dy)
        {
            for (int i = 1; i < L0.Count; i++) { L0[i][5] = Clamp(L0[i][5] + dx, 0, 1528); L0[i][6] = Clamp(L0[i][6] + dy, 0, 1528); }
            Apply(Code(L0), true);
        }
        static void Turn(List<int[]> L0, int deg)
        {
            for (int i = 1; i < L0.Count; i++) L0[i][9] = ((L0[i][9] + deg) % 360 + 360) % 360;
            Apply(Code(L0), true);
        }

        // the arrangements: the main emblem first (the game edits it), the repeats after it
        static List<int[]> Arrange(int[] bg, int[] main, int p)
        {
            var list = new List<int[]> { Copy(bg) };
            int s = Math.Max(main[3], main[4]);
            Func<int, int, int, int, bool, int[]> at = (x, y, size, rot, mirror) =>
            {
                var a = Copy(main);
                float k = s > 0 ? (float)size / s : 1f;
                a[3] = Clamp((int)Math.Round(main[3] * k), 40, 1400); a[4] = Clamp((int)Math.Round(main[4] * k), 40, 1400);
                a[5] = x; a[6] = y; a[9] = ((rot % 360) + 360) % 360; a[8] = mirror ? 1 : 0; return a;
            };
            switch (p)
            {
                case 2: { int z = Math.Min(s, 400); list.Add(at(764 - 230, 764, z, 0, false)); list.Add(at(764 + 230, 764, z, 0, true)); break; }
                case 3: { int z = Math.Min(s, 330); list.Add(at(764, 764, z, 0, false)); list.Add(at(764, 764 - 380, z, 0, false)); list.Add(at(764, 764 + 380, z, 0, false)); break; }
                case 4: { int z = Math.Min(s, 330); list.Add(at(764 - 250, 764 - 250, z, 0, false)); list.Add(at(764 + 250, 764 - 250, z, 0, true)); list.Add(at(764 - 250, 764 + 250, z, 0, false)); list.Add(at(764 + 250, 764 + 250, z, 0, true)); break; }
                case 5: list.Add(at(764, 764, Clamp((int)(s * 1.6f), 300, 900), 0, false)); break;
                case 6:
                {
                    list.Add(at(764, 764, Math.Min(s, 360), 0, false));
                    for (int i = 0; i < 6; i++)
                    {
                        double a = Math.PI * 2 * i / 6 - Math.PI / 2;
                        list.Add(at(764 + (int)Math.Round(Math.Cos(a) * 470), 764 + (int)Math.Round(Math.Sin(a) * 470), 150, i * 60, false));
                    }
                    break;
                }
                default: list.Add(at(764, 764, s, 0, false)); break;
            }
            return list;
        }

        // ---- the clipboard (the game's own, found by name: absent on some builds)
        static bool Clip(string text)
        {
            try
            {
                var m = typeof(TaleWorlds.InputSystem.Input).GetMethod("SetClipboardText", new[] { typeof(string) });
                if (m == null) return false; m.Invoke(null, new object[] { text }); return true;
            }
            catch { return false; }
        }
        static string Clip()
        {
            try { var m = typeof(TaleWorlds.InputSystem.Input).GetMethod("GetClipboardText", Type.EmptyTypes); return m == null ? null : m.Invoke(null, null) as string; }
            catch { return null; }
        }

        // ---- three saved banners, one code per line, kept with the player's own files
        static string SlotFile { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aurelion", "banners.txt"); } }
        static void LoadSlots()
        {
            slots = new string[3];
            try
            {
                if (!System.IO.File.Exists(SlotFile)) return;
                var lines = System.IO.File.ReadAllLines(SlotFile);
                for (int i = 0; i < 3 && i < lines.Length; i++) { var t = lines[i].Trim(); slots[i] = TaleWorlds.Core.Banner.IsValidBannerCode(t) ? t : null; }
            }
            catch { }
        }
        static void SaveSlots()
        {
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SlotFile));
                System.IO.File.WriteAllLines(SlotFile, new[] { slots[0] ?? "", slots[1] ?? "", slots[2] ?? "" });
                status = L("Saved", "اتحفظت"); stamp = DateTime.UtcNow;
            }
            catch { status = L("Could not save", "ما اتحفظتش"); stamp = DateTime.UtcNow; }
        }

        // ---- does a clan of this world already carry this banner
        static DateTime stamp = DateTime.MinValue; static string clash = ""; static int clashLevel;
        static void Check()
        {
            clash = ""; clashLevel = 0;
            try
            {
                if (TaleWorlds.CampaignSystem.Campaign.Current == null) return;
                var b = Banner(view); if (b == null) return;
                var me = Parse(b.Serialize()); if (me.Count < 2) return;
                var own = TaleWorlds.CampaignSystem.Clan.PlayerClan;
                foreach (var c in TaleWorlds.CampaignSystem.Clan.All)
                {
                    if (c == null || c == own || c.Banner == null || ReferenceEquals(c.Banner, b)) continue;
                    var o = Parse(c.Banner.Serialize()); if (o.Count < 2) continue;
                    bool same = Code(o) == Code(me);
                    bool alike = o[1][0] == me[1][0] && o[1][1] == me[1][1] && o[0][1] == me[0][1];
                    if (same) { clashLevel = 2; clash = c.Name != null ? c.Name.ToString() : "?"; break; }
                    if (alike && clashLevel < 1) { clashLevel = 1; clash = c.Name != null ? c.Name.ToString() : "?"; }
                }
            }
            catch { }
        }

        static void Sel(string id, bool on) { Widget w; if (ids.TryGetValue("AurBnB_" + id, out w) && w is ButtonWidget && ((ButtonWidget)w).IsSelected != on) ((ButtonWidget)w).IsSelected = on; }
        static void Show()
        {
            var b = Banner(view); if (b == null) return;
            var L0 = Parse(lastCode ?? b.Serialize());
            for (int c = 0; c < 6; c++) Sel("Cat" + c, c == cat);
            for (int p = 1; p <= 6; p++) Sel("Lay" + p, p == preset);
            for (int s = 0; s < 3; s++)
            {
                bool full = slots != null && !string.IsNullOrEmpty(slots[s]);
                bool here = full && slots[s] == lastCode;
                T("Slot" + (s + 1), (Ar ? "خانة " : "Slot ") + (s + 1) + "\n" + (here ? L("on the banner", "على الراية") : full ? L("saved", "محفوظة") : L("empty", "فاضية")));
                Sel("Slot" + (s + 1), s == slot);
            }
            Widget w;
            if (ids.TryGetValue("AurBnB_Undo", out w) && w.IsEnabled != (undo.Count > 0)) w.IsEnabled = undo.Count > 0;
            if (ids.TryGetValue("AurBnB_Redo", out w) && w.IsEnabled != (redo.Count > 0)) w.IsEnabled = redo.Count > 0;
            if (ids.TryGetValue("AurBnB_Forget", out w) && w.IsEnabled != (slot >= 0 && slots != null && !string.IsNullOrEmpty(slots[slot]))) w.IsEnabled = slot >= 0 && slots != null && !string.IsNullOrEmpty(slots[slot]);
            if (L0.Count >= 2)
            {
                var m = L0[1]; int n = L0.Count - 1;
                T("Pos", Ar ? "المكان " + m[5] + " × " + m[6] + "   ·   لفّة " + m[9] + "°   ·   " + n + (n == 1 ? " شعار" : " شعارات")
                             : "Place " + m[5] + " x " + m[6] + "   ·   turn " + m[9] + "°   ·   " + n + (n == 1 ? " emblem" : " emblems"));
                int pat = L0[0][0];
                T("PatName", Ar ? "نقشة " + pat + " من 36" : "Pattern " + pat + " of 36");
            }
            string line; uint dot;
            if ((DateTime.UtcNow - stamp).TotalSeconds < 2.5 && status.Length > 0) { line = status; dot = 0x7FA6DCFF; }
            else if (clashLevel == 2) { line = Ar ? "عشيرة " + clash + " عندها نفس الراية بالظبط" : clash + " already carries this exact banner"; dot = 0xE56B6FFF; }
            else if (clashLevel == 1) { line = Ar ? "شبه راية " + clash + "، غيّر لون أو شعار" : "Close to " + clash + "'s banner: change a colour or the emblem"; dot = 0xE56B6FFF; }
            else { line = L("No clan in this world carries this banner", "محدش في العالم عنده الراية دي"); dot = 0x80AEE8FF; }
            T("Status", line);
            if (ids.TryGetValue("AurBnDotOk", out w))
            {
                var col = new TaleWorlds.Library.Color(((dot >> 24) & 255) / 255f, ((dot >> 16) & 255) / 255f, ((dot >> 8) & 255) / 255f, 1f);
                w.Color = col;
            }
        }
    }
}

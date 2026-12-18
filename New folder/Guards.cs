// ============================================================================================================
//  Guards.cs (v1, 15/12/2026) — players' games: three places that crashed or flooded on 15/12, held at the source.
//
//  1. Battle music (عبدالغني 21:53): MusicBattleMissionView's IMusicHandler.OnUpdated threw NullReference thousands of
//     times (3313 in the black box) on every frame of a battle; SafetyNet held it at the engine door until the flood
//     limit, then let it through and the game closed. Music is not needed for the battle: the first error is noted,
//     and the music update is skipped for the rest of that battle (it starts again in the next one).
//  2. UI attributes (ويز 22:48, عبدالغني 22:04/22:06, عواس 00:06 — minutes before their crashes): the game's prefab
//     loader (WidgetExtensions.SetWidgetAttributeFromString) threw NullReference inside Widget.FindChild for an
//     attribute that points at a child widget that is not there. The attribute is skipped (the widget keeps its
//     default) and each different case is written ONCE with the widget, attribute and value ->
//     "Guards[player]: UI attribute ..." on the server, so the screen file can be fixed.
//  3. Coop PvP encounter close (يوليوس 23:35): PvPInteractionClientHandler.ClosePvpEncounter threw NullReference on
//     PlayerEncounter.EncounteredBattle when there was no encounter left to close. Nothing to close -> skipped.
//  v3 (16/12, after the restart: 8 engine crashes of 5 players in 1.5 h, all the same place):
//  4. Arrows sticking into soldiers (الفاتح x3, Ioren, رايموند, عبدالغني, محمد الجزار): Coop's MissileHandler.TryApplyOutcome
//     (a hit that another PC sends) calls Agent.AttachWeaponToBone on a soldier that is already gone on this PC (killed /
//     removed / no body any more) -> the engine reads address 0x20 -> "access violation" -> the game closes at once (no
//     .NET error, nothing can catch it). Now the arrow is only stuck into a soldier that is still alive and has a body on
//     this PC; otherwise the arrow simply is not drawn on him (nothing else changes: the damage was already decided).
//  5. Hideout / encounter menus (عمار 11:29): PlayerEncounter.EncounteredBattle throws NullReference when there is no
//     encounter any more; Coop's hideout menu check (HideoutCampaignBehaviorPatch.CanJoinHideout) asked it every frame
//     -> 600+ errors a minute -> SafetyNet let it through -> crash. Now "no encounter" = no battle (null), and Coop's
//     hideout check answers "no" instead of throwing.
//  v4 (16/12 evening, all players' crashes since the 10:38 restart, read one by one):
//  6. A horse taken off the field while its rider is still on it (محمد الجزار 11:33 engine +0x5DE1CD, الفاتح 13:30
//     +0x32978B): Coop's "rout" message for a HORSE (PuppetRoutApplier -> BattleAgentFader -> Agent.FadeOut) removed the
//     horse on this PC while the rider (run by another PC, still alive here) sat on it -> the engine read the gone horse
//     next frame -> crash. Now a horse is never faded out from under a living rider (the rider's own fade-out with his
//     horse is not touched); the horse simply stays until its rider goes.
//  7. Conversation with someone who is not in the scene any more (Ioren 11:16, castle keep): the conversation asked the
//     engine for the speaker's current animation (CampaignMissionComponent.OnConversationPlay -> GetIdleAnimationId ->
//     Agent.GetCurrentActionType) on a speaker already gone -> crash. Now his animation/voice for that line is skipped
//     and the conversation goes on; the camera's "look at the speaker" (NullReference every frame) is skipped too.
//  8. Joining while a sally-out battle is on the map (الفاتح x3, عمار, عبد الغني, 4 server timeouts 12:16-13:20 = the
//     "stuck at 40 %" kicks): loading the campaign runs every map event's AfterLoad; a sally-out whose defender party is
//     no longer in a siege on this game (DefenderSide.LeaderParty.SiegeEvent == null) threw NullReference in
//     SiegeSallyOutEventComponent.UpdateMapEventSettlement, the loading step failed and was retried every tick ->
//     the load never finished. Now that one step is skipped for such an event (its settlement stays as the save has
//     it; the server finishes the battle) and the load goes on. All map event kinds are covered the same way.
//  v5 (17/12, the night of 16->17/12 with v3 still on the players' games):
//  9. The arrow crash came back once (22:51 his time, +0x32AAD7) and a twin of it showed (04:03, +0x6C5DB2 in
//     AttachWeaponToWeaponInSlot = an arrow stuck into a SHIELD): v3's checks (soldier alive, has a body, arrow object
//     there) all passed and the engine still read a gone part. Both come only from Coop's MissileHandler.TryApplyOutcome
//     (a hit worked out on ANOTHER PC, replayed here). Now, inside that replay, no arrow is stuck into a body or a
//     shield at all (only the picture: the hit, the damage and the death are applied as before). Arrows of this PC's
//     own shots stick as always.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class Guards
    {
        public const string Version = "5";
        static int arrowsSkipped; static MethodInfo agPtr, agActive; static PropertyInfo agVis, entPtr;

        // 4. arrows: stick it only into a living soldier that still has a body on this PC (reflection: Agent needs TaleWorlds.DotNet)
        public static bool AttachPre(object __instance, object[] __args)
        {
            try
            {
                if (inReplay > 0) return Skip("hit replayed from another PC");
                if (__instance == null) return Skip("no soldier");
                var t = __instance.GetType();
                if (agPtr == null) agPtr = t.GetMethod("GetPtr", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (agActive == null) agActive = t.GetMethod("IsActive", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (agVis == null) agVis = t.GetProperty("AgentVisuals", BindingFlags.Instance | BindingFlags.Public);
                if (agPtr != null && (UIntPtr)agPtr.Invoke(__instance, null) == UIntPtr.Zero) return Skip("soldier has no engine object");
                if (agActive != null && !(bool)agActive.Invoke(__instance, null)) return Skip("soldier not alive on this PC");
                if (agVis != null && agVis.GetValue(__instance, null) == null) return Skip("soldier has no body");
                var ent = __args != null && __args.Length > 1 ? __args[1] : null;
                if (ent == null) return Skip("no arrow object");
                if (entPtr == null) entPtr = ent.GetType().GetProperty("Pointer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (entPtr != null && (UIntPtr)entPtr.GetValue(ent, null) == UIntPtr.Zero) return Skip("arrow object gone");
                if (__args.Length > 2 && Convert.ToInt32(__args[2]) < 0) return Skip("no bone");
            }
            catch (Exception e) { return Skip("check failed: " + e.GetType().Name); }
            return true;
        }
        static bool Skip(string why)
        {
            arrowsSkipped++;
            if (arrowsSkipped == 1 || arrowsSkipped == 10 || arrowsSkipped == 100 || arrowsSkipped % 1000 == 0)
                lock (seen) if (Report == null) Report = "arrows not drawn on gone soldiers x" + arrowsSkipped + " (last: " + why + ") — a crash each before 16/12";
            return false;
        }
        // 5. PlayerEncounter.EncounteredBattle with no encounter: no battle
        public static Exception EncBattleFin(Exception __exception, ref TaleWorlds.CampaignSystem.MapEvents.MapEvent __result)
        {
            if (__exception is NullReferenceException) { __result = null; return null; }
            return __exception;
        }
        public static Exception BoolFalseFin(Exception __exception, ref bool __result)
        {
            if (__exception is NullReferenceException) { __result = false; return null; }
            return __exception;
        }
        public static string Report;
        static readonly HashSet<string> seen = new HashSet<string>();
        static object musicMission; static int musicErrors;

        public static void TryPatch(Harmony h)
        {
            var on = new List<string>();
            try
            {
                var mt = ByName("MusicBattleMissionView");
                MethodInfo mu = null;
                if (mt != null) foreach (var m in mt.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    if (m.Name.EndsWith("OnUpdated", StringComparison.Ordinal) && m.GetParameters().Length == 0) { mu = m; break; }
                if (mu != null)
                {
                    h.Patch(mu, new HarmonyMethod(typeof(Guards).GetMethod("MusicPre", BindingFlags.Static | BindingFlags.Public)), null, null,
                            new HarmonyMethod(typeof(Guards).GetMethod("MusicFin", BindingFlags.Static | BindingFlags.Public)));
                    on.Add("battle music");
                }
            }
            catch (Exception e) { Log.W("Guards music: " + (e.InnerException ?? e).Message); }
            try
            {
                var wt = AccessTools.TypeByName("TaleWorlds.GauntletUI.PrefabSystem.WidgetExtensions");
                var m = wt == null ? null : AccessTools.Method(wt, "SetWidgetAttributeFromString");
                if (m != null)
                {
                    h.Patch(m, null, null, null, new HarmonyMethod(typeof(Guards).GetMethod("AttrFin", BindingFlags.Static | BindingFlags.Public)));
                    on.Add("UI attributes");
                }
            }
            catch (Exception e) { Log.W("Guards UI: " + (e.InnerException ?? e).Message); }
            try
            {
                var pt = AccessTools.TypeByName("GameInterface.Services.MapEvents.Handlers.PvPInteractionClientHandler") ?? ByName("PvPInteractionClientHandler");
                var m = pt == null ? null : AccessTools.Method(pt, "ClosePvpEncounter");
                if (m != null)
                {
                    h.Patch(m, null, null, null, new HarmonyMethod(typeof(Guards).GetMethod("PvpFin", BindingFlags.Static | BindingFlags.Public)));
                    on.Add("PvP encounter close");
                }
            }
            catch (Exception e) { Log.W("Guards PvP: " + (e.InnerException ?? e).Message); }
            try
            {
                var hp = AccessTools.PropertySetter(typeof(TaleWorlds.CampaignSystem.Hero), "HitPoints");
                if (hp != null) { h.Patch(hp, new HarmonyMethod(typeof(Guards).GetMethod("HitPointsPre", BindingFlags.Static | BindingFlags.Public))); on.Add("hero health without character"); }
                var sh = AccessTools.TypeByName("Helpers.StringHelpers");
                var gc = sh == null ? null : AccessTools.Method(sh, "GetCharacterProperties");
                if (gc != null) { h.Patch(gc, null, null, null, new HarmonyMethod(typeof(Guards).GetMethod("CharTextFin", BindingFlags.Static | BindingFlags.Public))); on.Add("character text"); }
            }
            catch (Exception e) { Log.W("Guards hero: " + (e.InnerException ?? e).Message); }
            try
            {
                var am = AccessTools.Method(typeof(TaleWorlds.CampaignSystem.Army), "CheckPositionsForMapChangeAndUpdateIfNeeded");
                if (am != null) { h.Patch(am, new HarmonyMethod(typeof(Guards).GetMethod("ArmyMapPre", BindingFlags.Static | BindingFlags.Public))); on.Add("army with no leader while loading"); }
            }
            catch (Exception e) { Log.W("Guards army: " + (e.InnerException ?? e).Message); }
            try
            {
                var un = AccessTools.Method(typeof(TaleWorlds.CampaignSystem.Army), "UpdateName");
                if (un != null) { h.Patch(un, null, null, null, new HarmonyMethod(typeof(Guards).GetMethod("ArmyNameFin", BindingFlags.Static | BindingFlags.Public))); on.Add("army name"); }
                var ks = ByName("GauntletKingdomScreen");
                var kt = ks == null ? null : AccessTools.Method(ks, "OnFrameTick");
                if (kt != null) { h.Patch(kt, null, null, null, new HarmonyMethod(typeof(Guards).GetMethod("KingdomTickFin", BindingFlags.Static | BindingFlags.Public))); on.Add("kingdom screen"); }
            }
            catch (Exception e) { Log.W("Guards army name: " + (e.InnerException ?? e).Message); }
            try
            {
                var at = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Agent");
                MethodInfo aw = null;
                if (at != null) foreach (var m in at.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        if (m.Name == "AttachWeaponToBone" && m.GetParameters().Length == 4) { aw = m; break; }
                if (aw != null) { h.Patch(aw, new HarmonyMethod(typeof(Guards).GetMethod("AttachPre", BindingFlags.Static | BindingFlags.Public))); on.Add("arrows on gone soldiers"); }
            }
            catch (Exception e) { Log.W("Guards arrows: " + (e.InnerException ?? e).Message); }
            try
            {
                var eb = AccessTools.PropertyGetter(typeof(TaleWorlds.CampaignSystem.Encounters.PlayerEncounter), "EncounteredBattle");
                if (eb != null) { h.Patch(eb, null, null, null, new HarmonyMethod(typeof(Guards).GetMethod("EncBattleFin", BindingFlags.Static | BindingFlags.Public))); on.Add("encounter without battle"); }
                var ht = ByName("HideoutCampaignBehaviorPatch");
                var cj = ht == null ? null : AccessTools.Method(ht, "CanJoinHideout");
                if (cj != null && cj.ReturnType == typeof(bool)) { h.Patch(cj, null, null, null, new HarmonyMethod(typeof(Guards).GetMethod("BoolFalseFin", BindingFlags.Static | BindingFlags.Public))); on.Add("Coop hideout check"); }
            }
            catch (Exception e) { Log.W("Guards encounter: " + (e.InnerException ?? e).Message); }
            // v5-9: no arrows stuck into bodies or shields while a hit from another PC is replayed
            try
            {
                var mh = AccessTools.TypeByName("Missions.Missiles.Handlers.MissileHandler");
                var ta = mh == null ? null : AccessTools.Method(mh, "TryApplyOutcome");
                if (ta != null)
                {
                    h.Patch(ta, new HarmonyMethod(typeof(Guards).GetMethod("ReplayPre", BindingFlags.Static | BindingFlags.Public)), null, null,
                            new HarmonyMethod(typeof(Guards).GetMethod("ReplayFin", BindingFlags.Static | BindingFlags.Public)));
                    var at2 = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Agent");
                    int nw = 0;
                    if (at2 != null) foreach (var m in at2.GetMethods(BindingFlags.Instance | BindingFlags.Public))
                            if (m.Name == "AttachWeaponToWeapon") { h.Patch(m, new HarmonyMethod(typeof(Guards).GetMethod("AttachWeapPre", BindingFlags.Static | BindingFlags.Public))); nw++; }
                    on.Add("no arrows stuck from replayed hits" + (nw > 0 ? " (bodies + shields)" : " (bodies)"));
                }
            }
            catch (Exception e) { Log.W("Guards replay: " + (e.InnerException ?? e).Message); }
            // v4-6: horse faded out from under a living rider
            try
            {
                var at = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Agent");
                MethodInfo fo = null;
                if (at != null) foreach (var m in at.GetMethods(BindingFlags.Instance | BindingFlags.Public))
                        if (m.Name == "FadeOut" && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(bool) && m.GetParameters()[1].ParameterType == typeof(bool)) { fo = m; break; }
                if (fo != null)
                {
                    h.Patch(fo, new HarmonyMethod(typeof(Guards).GetMethod("FadePre", BindingFlags.Static | BindingFlags.Public)),
                            new HarmonyMethod(typeof(Guards).GetMethod("FadePost", BindingFlags.Static | BindingFlags.Public)));
                    on.Add("horse under a living rider");
                }
            }
            catch (Exception e) { Log.W("Guards horse: " + (e.InnerException ?? e).Message); }
            // v4-7: conversation speaker gone
            try
            {
                var cm = ByName("CampaignMissionComponent");
                MethodInfo cp = null;
                if (cm != null) foreach (var m in cm.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                        if (m.Name.EndsWith("OnConversationPlay", StringComparison.Ordinal) && m.GetParameters().Length == 5) { cp = m; break; }
                if (cp != null) { h.Patch(cp, new HarmonyMethod(typeof(Guards).GetMethod("ConvPlayPre", BindingFlags.Static | BindingFlags.Public))); on.Add("conversation speaker gone"); }
                var cv = ByName("MissionConversationCameraView");
                var ml = cv == null ? null : AccessTools.Method(cv, "MakeAgentLookToSpeaker");
                if (ml != null) { h.Patch(ml, null, null, null, new HarmonyMethod(typeof(Guards).GetMethod("LookFin", BindingFlags.Static | BindingFlags.Public))); on.Add("conversation camera"); }
            }
            catch (Exception e) { Log.W("Guards conversation: " + (e.InnerException ?? e).Message); }
            // v4-8: map events that can't find their settlement while the campaign loads
            try
            {
                var baseT = typeof(TaleWorlds.CampaignSystem.MapEvents.MapEventComponent);
                int n = 0;
                foreach (var t in baseT.Assembly.GetTypes())
                {
                    if (t == null || t.IsAbstract || !baseT.IsAssignableFrom(t)) continue;
                    var m = t.GetMethod("UpdateMapEventSettlement", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                    if (m == null || m.IsAbstract || m.GetMethodBody() == null) continue;
                    h.Patch(m, null, null, null, new HarmonyMethod(typeof(Guards).GetMethod("SettleFin", BindingFlags.Static | BindingFlags.Public)));
                    n++;
                }
                if (n > 0) on.Add("map events while loading x" + n);
            }
            catch (Exception e) { Log.W("Guards map events: " + (e.InnerException ?? e).Message); }
            Log.W("Guards v" + Version + ": " + (on.Count == 0 ? "nothing found" : string.Join(", ", on.ToArray())));
        }

        static Type ByName(string n)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] ts; try { ts = a.GetTypes(); } catch (ReflectionTypeLoadException e) { ts = e.Types; } catch { continue; }
                if (ts != null) foreach (var t in ts) if (t != null && t.Name == n) return t;
            }
            return null;
        }

        static void Note(string key, string text)
        {
            lock (seen)
            {
                if (seen.Count > 200 || !seen.Add(key)) return;
                Report = Report == null ? text : (Report.Length < 900 ? Report + " || " + text : Report);
            }
            Log.W("Guards: " + text);
        }

        static object CurrentMission()
        {
            try { var mt = AccessTools.TypeByName("TaleWorlds.MountAndBlade.Mission"); return mt == null ? null : mt.GetProperty("Current").GetValue(null, null); } catch { return null; }
        }

        // 1. music
        public static bool MusicPre()
        {
            return !(musicErrors >= 1 && musicMission != null && ReferenceEquals(musicMission, CurrentMission()));
        }
        public static Exception MusicFin(Exception __exception)
        {
            if (__exception == null) return null;
            var m = CurrentMission();
            if (!ReferenceEquals(m, musicMission)) { musicMission = m; musicErrors = 0; }
            musicErrors++;
            Note("music|" + __exception.GetType().Name, "battle music update broke (" + __exception.GetType().Name + "): music stops for this battle, the game goes on");
            return null;
        }

        // 2. UI attribute that points at a missing child widget
        public static Exception AttrFin(Exception __exception, object target, string name, string value)
        {
            if (__exception == null) return null;
            if (!(__exception is NullReferenceException)) return __exception;
            string id = "?", type = "?";
            try { type = target == null ? "null" : target.GetType().Name; id = Convert.ToString(Traverse.Create(target).Property("Id").GetValue()); } catch { }
            Note("attr|" + type + "|" + id + "|" + name + "|" + value, "UI attribute skipped: widget " + type + " '" + id + "' attribute " + name + "=\"" + value + "\" points at a widget that is not there");
            return null;
        }

        // 4. Coop "Hero_HitPoints_SetNetworkMessage" for a hero that reached the game without his CharacterObject
        //    (Coop: "Hero ... reached initialization without CharacterObject"): Hero.HitPoints threw NullReference on
        //    every health update of that hero (the 15/12 "SubscribeNetwork" error floods of غانو, Ioren, عبدالغني).
        //    Health can't be set on a hero with no character: the update is skipped (counted once).
        public static bool HitPointsPre(TaleWorlds.CampaignSystem.Hero __instance)
        {
            try
            {
                if (__instance != null && __instance.CharacterObject == null)
                {
                    Note("hp|" + __instance.StringId, "hero " + __instance.StringId + " has no character: health update skipped (Coop sent him without his CharacterObject)");
                    return false;
                }
            }
            catch { }
            return true;
        }
        // 5. the same broken heroes in texts (StringHelpers.GetCharacterProperties NullReference): empty text instead
        public static Exception CharTextFin(Exception __exception, ref TaleWorlds.Localization.TextObject __result)
        {
            if (__exception == null) return null;
            if (!(__exception is NullReferenceException)) return __exception;
            __result = new TaleWorlds.Localization.TextObject("", null);
            Note("chartext", "character text of a hero with missing parts: left empty (NullReference held)");
            return null;
        }

        // 6. 16/12: loading the campaign walks every kingdom army and reads its leader party; an army whose leader party is
        //    not on this game (an offline player's clan army) threw NullReference 600+ times a minute and the game closed
        //    on every join (حزم القرمزي 8x, شيبان القرمزي, SPARTA 15–16/12). Such an army is skipped while loading.
        public static bool ArmyMapPre(TaleWorlds.CampaignSystem.Army __instance)
        {
            try { if (__instance != null && __instance.LeaderParty == null) { Note("armynull", "an army with no leader party on this game skipped while loading (it used to crash the game)"); return false; } }
            catch { }
            return true;
        }

        // 7. 16/12: Coop sets an army's owner before its leader party is on this game -> Army.UpdateName NullReference
        //    (حزم القرمزي, sabarna 15/12 18:50, minutes before their crashes): the name waits for the next update.
        public static Exception ArmyNameFin(Exception __exception)
        {
            if (__exception == null) return null;
            if (!(__exception is NullReferenceException)) return __exception;
            Note("armyname", "army name not ready (its leader party is not on this game yet): skipped");
            return null;
        }
        // 8. 16/12: the kingdom screen threw NullReference every frame on such an army (4000+ errors, then the game closed)
        public static Exception KingdomTickFin(Exception __exception)
        {
            if (__exception == null) return null;
            if (!(__exception is NullReferenceException)) return __exception;
            Note("kingdomtick", "kingdom screen frame broke on a missing object (NullReference held, the screen stays open)");
            return null;
        }

        // ------------------------------------------------------------------ v5
        [ThreadStatic] static int inReplay;
        public static void ReplayPre() { inReplay++; }
        public static Exception ReplayFin(Exception __exception) { if (inReplay > 0) inReplay--; return __exception; }
        public static bool AttachWeapPre(object __instance)
        {
            if (inReplay > 0) return Skip("hit replayed from another PC (shield)");
            if (__instance == null || !Alive(__instance)) return Skip("soldier gone (shield)");
            return true;
        }
        // for other parts of the mod (Stragglers, OwnerSync): one line per key into this PC's report to the server
        public static void Tell(string key, string text) { Note(key, text); }

        // ------------------------------------------------------------------ v4
        static MethodInfo agIsMount, agRider, agIsActive2, agGetPtr2; static PropertyInfo agVis2;
        [ThreadStatic] static object fadingRider;
        static int horsesKept, convSkipped;
        static void AgentMembers(Type t)
        {
            if (agIsMount != null) return;
            agIsMount = AccessTools.PropertyGetter(t, "IsMount");
            agRider = AccessTools.PropertyGetter(t, "RiderAgent");
            agIsActive2 = t.GetMethod("IsActive", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            agGetPtr2 = t.GetMethod("GetPtr", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            agVis2 = t.GetProperty("AgentVisuals", BindingFlags.Instance | BindingFlags.Public);
        }
        // a soldier that is still really there on this PC: engine object, alive, has a body
        static bool Alive(object a)
        {
            if (a == null) return false;
            try
            {
                AgentMembers(a.GetType());
                if (agGetPtr2 != null && (UIntPtr)agGetPtr2.Invoke(a, null) == UIntPtr.Zero) return false;
                if (agIsActive2 != null && !(bool)agIsActive2.Invoke(a, null)) return false;
                if (agVis2 != null && agVis2.GetValue(a, null) == null) return false;
                return true;
            }
            catch { return false; }
        }
        // 6. Agent.FadeOut(hideInstantly, hideMount)
        public static bool FadePre(object __instance, object[] __args, out bool __state)
        {
            __state = false;
            try
            {
                if (__instance == null) return true;
                AgentMembers(__instance.GetType());
                bool isMount = agIsMount != null && (bool)agIsMount.Invoke(__instance, null);
                if (!isMount)
                {
                    // a rider fading out with his horse: the horse's own fade-out that follows is allowed
                    if (__args != null && __args.Length > 1 && __args[1] is bool && (bool)__args[1]) { fadingRider = __instance; __state = true; }
                    return true;
                }
                var rider = agRider == null ? null : agRider.Invoke(__instance, null);
                if (rider == null || ReferenceEquals(rider, fadingRider) || !Alive(rider)) return true;
                horsesKept++;
                if (horsesKept == 1 || horsesKept == 10 || horsesKept == 100 || horsesKept % 1000 == 0)
                    Note("horse|" + horsesKept, "horse not taken off the field from under its living rider x" + horsesKept + " (Coop rout of a mount) — an engine crash each before 16/12");
                return false;
            }
            catch { return true; }
        }
        public static void FadePost(bool __state) { if (__state) fadingRider = null; }

        // 7. conversation line with a speaker that is gone: skip his animation and voice for this line
        public static bool ConvPlayPre()
        {
            try
            {
                var c = TaleWorlds.CampaignSystem.Campaign.Current;
                var cm = c == null ? null : c.ConversationManager;
                object sp = cm == null ? null : (object)cm.SpeakerAgent;
                if (sp == null || Alive(sp)) return true;
                convSkipped++;
                Note("conv|" + Math.Min(convSkipped, 3), "conversation: the speaker is not in the scene any more — his animation and voice for this line skipped (it crashed the game before 16/12)");
                return false;
            }
            catch { return true; }
        }
        public static Exception LookFin(Exception __exception)
        {
            if (__exception == null) return null;
            if (!(__exception is NullReferenceException)) return __exception;
            Note("look", "conversation camera: someone in the conversation is gone (NullReference held)");
            return null;
        }

        // 8. a map event's settlement while the campaign loads
        public static Exception SettleFin(Exception __exception, object __instance)
        {
            if (__exception == null) return null;
            if (!(__exception is NullReferenceException)) return __exception;
            Note("settle|" + (__instance == null ? "?" : __instance.GetType().Name), (__instance == null ? "map event" : __instance.GetType().Name) + ": its settlement could not be found (NullReference) — skipped, the load goes on (this stopped joins at 40 % on 16/12)");
            return null;
        }

        // 3. Coop PvP encounter close with nothing to close
        public static Exception PvpFin(Exception __exception)
        {
            if (__exception == null) return null;
            if (!(__exception is NullReferenceException)) return __exception;
            Note("pvp", "PvP encounter close: there was no encounter left to close (NullReference) — skipped");
            return null;
        }
    }
}

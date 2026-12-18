// ============================================================================================================
//  Quiet.cs (v2, 09/12/2026: 3. when a player joins, Coop restores the list of heroes he met and looks each one up;
//  heroes that died since are not on his game any more, one error each (Nortos the Boar 40-80 times a join). The
//  player's copy of the list drops them first. v1, 08/12/2026) — the errors Coop logs thousands of times on the server for things that are not wrong
//  in our world. Each hook skips one message that could not be sent anyway (the object has no Coop id), so nothing
//  changes in the game; only the error spam stops. Counted and reported every 30 min.
//
//    1. Kingdom influence notifications for the server's own placeholder hero (main_hero, nobody plays him):
//       ~1,700 "Failed to get id for object Hero main_hero" an hour.
//    2. An army's target changed while the army itself (or its target) has no Coop id yet / any more
//       (created or disbanded in the same tick): ~300 an hour.
// ============================================================================================================
using System;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class Quiet
    {
        public const string Version = "2";
        static long skippedInfluence, skippedArmy, prunedMeetings;
        static DateTime nextReport = DateTime.MinValue;
        static FieldInfo fOm;
        static MethodInfo mContains;

        public static int TryPatch(Harmony h)
        {
            try
            {
                int n = 0;
                var on = Battle.FindType("GameInterface", "GameInterface.Services.UI.Notifications.Handlers.OtherNotificationsHandler");
                var ah = Battle.FindType("GameInterface", "GameInterface.Services.Armies.Handlers.ArmyHandler");
                if (on == null && ah == null) return 0;
                var m1 = on == null ? null : AccessTools.Method(on, "Handle_NotifyKingdomInfluenceChanged");
                if (m1 != null) { h.Patch(m1, new HarmonyMethod(typeof(Quiet).GetMethod("InfluencePre", BindingFlags.Static | BindingFlags.Public))); n++; }
                var m2 = ah == null ? null : AccessTools.Method(ah, "HandleArmyAiBehaviorObjectChanged");
                if (m2 != null) { h.Patch(m2, new HarmonyMethod(typeof(Quiet).GetMethod("ArmyPre", BindingFlags.Static | BindingFlags.Public))); n++; }
                var hm = Battle.FindType("GameInterface", "GameInterface.Services.Heroes.Handlers.HeroMeetingHandler");
                if (hm != null)
                    foreach (var m in hm.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (m.Name != "Handle" || m.GetParameters().Length != 1) continue;
                        if (m.GetParameters()[0].ParameterType.ToString().IndexOf("PlayerHeroChanged", StringComparison.Ordinal) < 0) continue;
                        h.Patch(m, new HarmonyMethod(typeof(Quiet).GetMethod("MeetingsPre", BindingFlags.Static | BindingFlags.Public))); n++;
                        break;
                    }
                Log.W("Quiet v" + Version + ": " + n + "/3 hooks (influence notes for main_hero, armies without a Coop id, met heroes who died)");
                return n == 0 ? -1 : n;
            }
            catch (Exception e) { Log.W("Quiet setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static object What(object payload)
        {
            if (payload == null) return null;
            var p = payload.GetType().GetProperty("What");
            return p == null ? null : p.GetValue(payload, null);
        }
        static object Field(object o, string name)
        {
            if (o == null) return null;
            var f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f == null ? null : f.GetValue(o);
        }

        public static bool InfluencePre(object __0)
        {
            try
            {
                var hero = Field(What(__0), "Hero") as TaleWorlds.CampaignSystem.Hero;
                if (hero != null && hero.StringId == "main_hero") { skippedInfluence++; Report(); return false; }
            }
            catch { }
            return true;
        }

        public static bool ArmyPre(object __instance, object __0)
        {
            try
            {
                var what = What(__0);
                var army = Field(what, "Army");
                var target = Field(what, "AiBehaviorObject");
                if (fOm == null) fOm = AccessTools.Field(__instance.GetType(), "objectManager");
                var om = fOm == null ? null : fOm.GetValue(__instance);
                if (om == null) return true;
                if (mContains == null) mContains = om.GetType().GetMethod("Contains", new[] { typeof(object) });
                if (mContains == null) return true;
                if (army == null || !(bool)mContains.Invoke(om, new[] { army }) || (target != null && !(bool)mContains.Invoke(om, new[] { target })))
                { skippedArmy++; Report(); return false; }
            }
            catch { }
            return true;
        }

        // player's game: before Coop restores "who has this player met", drop the heroes that are not alive here
        public static void MeetingsPre(object __instance)
        {
            try
            {
                var cmp = TaleWorlds.CampaignSystem.Campaign.Current;
                var data = Field(__instance, "heroMeetingData");
                if (cmp == null || data == null) return;
                var pp = data.GetType().GetProperty("PlayerLastMeetingTimes");
                var all = pp == null ? null : pp.GetValue(data, null) as System.Collections.IDictionary;
                if (all == null) return;
                var alive = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                foreach (var hh in cmp.AliveHeroes) if (hh != null && hh.StringId != null) { alive.Add("Hero_" + hh.StringId); alive.Add(hh.StringId); }
                foreach (var v in all.Values)
                {
                    var inner = v as System.Collections.IDictionary;
                    if (inner == null) continue;
                    var gone = new System.Collections.Generic.List<object>();
                    foreach (var k in inner.Keys) { var ks = k as string; if (ks != null && !alive.Contains(ks)) gone.Add(k); }
                    foreach (var k in gone) inner.Remove(k);
                    prunedMeetings += gone.Count;
                }
                if (prunedMeetings > 0) Log.W("Quiet: " + prunedMeetings + " met hero(es) no longer alive left out of the player's meeting list");
            }
            catch (Exception e) { Log.W("Quiet meetings: " + e.Message); }
        }

        static void Report()
        {
            if (DateTime.UtcNow < nextReport) return;
            if (nextReport != DateTime.MinValue) Log.W("Quiet: skipped " + skippedInfluence + " influence note(s) for main_hero and " + skippedArmy + " army target change(s) without a Coop id in the last 30 min");
            nextReport = DateTime.UtcNow.AddMinutes(30);
            skippedInfluence = skippedArmy = 0;
        }
    }
}

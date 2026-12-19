// ============================================================================================================
//  HeroBirthSync.cs (v1, 08/12/2026) — a hero created while players are online gets his CharacterObject on their
//  games right away.
//
//  Coop's server publishes "CharacterObjectChanged" when a hero gets his CharacterObject, but nothing listens to it,
//  so the players' games learn it only from NetworkInitializeNewHero, sent at the END of the hero's set-up. Every
//  message about him before that (hit points, the "was born" log entry, skills) hits a hero without a
//  CharacterObject on the players' games: ~4,000 errors in 5 hours on 08/12 ("Failed to get CharacterObject
//  Created_...", NullReferenceException in Hero.set_HitPoints / StringHelpers.GetCharacterProperties,
//  "reached initialization without CharacterObject"), and children who looked wrong (sex, age) until a re-join.
//
//  Fix (server): right after HeroCreator.CreateHero returns, the same NetworkInitializeNewHero Coop sends later is
//  sent once early, so each player's game attaches the CharacterObject (Coop's own repair in its handler) before
//  any other message about the new hero. Sent only when the hero, his CharacterObject and both equipments already
//  have Coop ids (otherwise Coop's normal message later does it, as before).
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using CHero = TaleWorlds.CampaignSystem.Hero;

namespace Aurelion.Core
{
    public static class HeroBirthSync
    {
        public const string Version = "3";   // v3 (09/12): finalizer on Hero.HitPoints (players' games): an NRE inside it keeps the value instead of failing Coop's message
        static object om, net; static MethodInfo tryGetId, sendAll; static ConstructorInfo ctor; static string[] order;
        static long sent, skipped; static readonly HashSet<CHero> sentIds = new HashSet<CHero>(); static DateTime nextReport = DateTime.MinValue;

        public static int TryPatch(Harmony h)
        {
            try
            {
                var hc = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.HeroCreator");
                var mt = Battle.FindType("GameInterface", "GameInterface.Services.Heroes.Messages.NetworkInitializeNewHero");
                if (hc == null || mt == null) return 0;
                ctor = mt.GetConstructors().FirstOrDefault(c => c.GetParameters().Length == 8);
                if (ctor == null) { Log.W("HeroBirthSync: NetworkInitializeNewHero changed shape, OFF"); return -1; }
                order = ctor.GetParameters().Select(p => p.Name).ToArray();
                int n = 0;
                foreach (var m in hc.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    if (m.ReturnType == typeof(CHero) && !m.IsGenericMethodDefinition)   // v2: every HeroCreator method that returns a new hero (notables, wanderers, children too)
                    { h.Patch(m, null, new HarmonyMethod(typeof(HeroBirthSync).GetMethod("CreatePost", BindingFlags.Static | BindingFlags.Public))); n++; }
                // v2, players' games: (a) a hero without his CharacterObject yet keeps his hit points without the game's
                // NullReferenceException (Hero.set_HitPoints reads CharacterObject.MaxHitPoints); (b) Coop's late repair in
                // NetworkInitializeNewHero is done quietly before Coop's handler logs it as an error.
                fHp = AccessTools.Field(typeof(CHero), "_hitPoints");
                var hpSet = AccessTools.PropertySetter(typeof(CHero), "HitPoints");
                // v3: the server still logged ~70 an hour of players' "Failed to apply Hero_HitPoints ... NullReferenceException at
                // Hero.set_HitPoints": the hero HAS a CharacterObject by then, but its max hit points read something not
                // there yet on that game (a hero met during its set-up). A finalizer keeps the server's value instead.
                if (fHp != null && hpSet != null) { h.Patch(hpSet, new HarmonyMethod(typeof(HeroBirthSync).GetMethod("HitPointsPre", BindingFlags.Static | BindingFlags.Public)) { priority = Priority.First }, null, null, new HarmonyMethod(typeof(HeroBirthSync).GetMethod("HitPointsFin", BindingFlags.Static | BindingFlags.Public))); n++; }
                var hh = Battle.FindType("GameInterface", "GameInterface.Services.Heroes.Handlers.HeroCreatorHandler");
                var hInit = hh == null ? null : AccessTools.Method(hh, "Handle_NetworkInitializeNewHero");
                if (hInit != null) { h.Patch(hInit, new HarmonyMethod(typeof(HeroBirthSync).GetMethod("InitPre", BindingFlags.Static | BindingFlags.Public))); n++; }
                Log.W("HeroBirthSync v" + Version + ": " + n + " HeroCreator hook(s) (new heroes get their CharacterObject on the players' games at once)");
                return n == 0 ? -1 : n;
            }
            catch (Exception e) { Log.W("HeroBirthSync setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static FieldInfo fHp, fCo;
        public static bool HitPointsPre(CHero __instance, int value)
        {
            if (Life.Server || __instance == null || __instance.CharacterObject != null) return true;
            try { fHp.SetValue(__instance, value); return false; }
            catch { return true; }   // let the original setter and its finalizer handle the value
        }

        static long hpKept;
        public static Exception HitPointsFin(Exception __exception, CHero __instance, int value)
        {
            if (__exception == null) return null;
            if (Life.Server || !(__exception is NullReferenceException) || __instance == null) return __exception;
            try { fHp.SetValue(__instance, value); } catch { return __exception; }
            hpKept++;
            if (hpKept == 1 || hpKept % 200 == 0) Log.W("HeroBirthSync: hit points kept for a hero not fully set up on this game (" + hpKept + " so far; was an error)");
            return null;
        }

        static MethodInfo omGetHero, omGetCo;
        public static void InitPre(object __0)
        {
            if (Life.Server || __0 == null) return;
            try
            {
                var what = __0.GetType().GetProperty("What").GetValue(__0, null);
                var heroId = what.GetType().GetField("HeroId").GetValue(what) as string;
                var coId = what.GetType().GetField("CharacterObjectId").GetValue(what) as string;
                if (heroId == null || coId == null) return;
                if (om == null) om = AdminHost.Resolve("GameInterface.Services.ObjectManager.IObjectManager");
                if (om == null) return;
                if (omGetHero == null)
                {
                    var it = om.GetType().GetInterfaces().First(i => i.FullName == "GameInterface.Services.ObjectManager.IObjectManager");
                    var g = it.GetMethods().First(m => m.Name == "TryGetObject" && m.IsGenericMethodDefinition && m.GetParameters()[0].ParameterType == typeof(string));
                    omGetHero = g.MakeGenericMethod(typeof(CHero));
                    omGetCo = g.MakeGenericMethod(typeof(TaleWorlds.CampaignSystem.CharacterObject));
                    fCo = AccessTools.Field(typeof(CHero), "_characterObject");
                }
                var a = new object[] { heroId, null };
                if (!(bool)omGetHero.Invoke(om, a) || a[1] == null) return;
                var hero = (CHero)a[1];
                if (hero.CharacterObject != null) return;
                var b = new object[] { coId, null };
                if (!(bool)omGetCo.Invoke(om, b) || b[1] == null) return;
                fCo.SetValue(hero, b[1]);
            }
            catch { }
        }

        static string Id(object o)
        {
            if (o == null) return null;
            var a = new object[] { o, null };
            return (bool)tryGetId.Invoke(om, a) ? a[1] as string : null;
        }

        public static void CreatePost(CHero __result)
        {
            if (__result == null || !Life.Server) return;
            try
            {
                if (om == null) om = AdminHost.Resolve("GameInterface.Services.ObjectManager.IObjectManager");
                if (net == null) net = AdminHost.Resolve("Common.Network.INetwork");
                if (om == null || net == null) return;
                if (tryGetId == null)
                {
                    var it = om.GetType().GetInterfaces().First(i => i.FullName == "GameInterface.Services.ObjectManager.IObjectManager");
                    tryGetId = it.GetMethods().First(m => m.Name == "TryGetId" && !m.IsGenericMethod && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(object));
                    var ni = net.GetType().GetInterfaces().First(i => i.FullName == "Common.Network.INetwork");
                    sendAll = ni.GetMethods().First(m => m.Name == "SendAll" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IMessage");
                }
                var hero = __result;
                lock (sentIds) { if (sentIds.Contains(hero)) return; }   // the outer HeroCreator call after the inner one: once is enough
                string heroId = Id(hero), coId = Id(hero.CharacterObject), beId = Id(hero.BattleEquipment), ceId = Id(hero.CivilianEquipment);
                if (heroId == null || coId == null || beId == null || ceId == null) { skipped++; Report(); return; }
                var empty = new TaleWorlds.Localization.TextObject("");
                var args = new object[order.Length];
                for (int i = 0; i < order.Length; i++)
                {
                    switch (order[i])
                    {
                        case "heroId": args[i] = heroId; break;
                        case "characterObjectId": args[i] = coId; break;
                        case "firstName": args[i] = hero.FirstName ?? empty; break;
                        case "name": args[i] = hero.Name ?? empty; break;
                        case "civilianEquipmentId": args[i] = ceId; break;
                        case "battleEquipmentId": args[i] = beId; break;
                        case "civilianEquipment": args[i] = hero.CivilianEquipment; break;
                        case "battleEquipment": args[i] = hero.BattleEquipment; break;
                        default: skipped++; return;
                    }
                }
                sendAll.Invoke(net, new[] { ctor.Invoke(args) });
                lock (sentIds) { if (sentIds.Count > 2000) sentIds.Clear(); sentIds.Add(hero); }
                sent++; Report();
            }
            catch (Exception e) { skipped++; Log.W("HeroBirthSync: " + (e.InnerException ?? e).Message); }
        }

        static void Report()
        {
            if (DateTime.UtcNow < nextReport) return;
            if (nextReport != DateTime.MinValue) Log.W("HeroBirthSync: last 30 min " + sent + " new hero(es) sent early with their CharacterObject, " + skipped + " left to Coop");
            nextReport = DateTime.UtcNow.AddMinutes(30);
            sent = skipped = 0;
        }
    }
}

// ============================================================================================================
//  OmCheck.cs (v1, 03/12/2026) — finds world objects Coop does not know (server).
//
//  The "ObjectManager" lines in the logs ("Failed to get network handle for object of type ...") mean Coop
//  had to send a change about an object it has no network id for, so the change did not reach the players.
//  Every 10 minutes this checks the objects players see the most and logs the ones Coop does not know:
//    - every town's market (TownMarketData; Coop registers them only once, when the campaign loads)
//    - every mobile party, every living hero, every clan
//  For a town market it also tells whether Coop holds a different (older) market object for that town.
//  It only reads; it changes nothing.
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class OmCheck
    {
        static DateTime next = DateTime.MinValue;
        static object om; static MethodInfo contains, tryGetObjGeneric; static Type tmdT;

        public static void Tick()
        {
            var now = DateTime.UtcNow;
            if (next == DateTime.MinValue) { next = now.AddMinutes(3); return; }
            if (now < next) return;
            next = now.AddMinutes(10);
            try
            {
                if (om == null)
                {
                    om = AdminHost.Resolve("GameInterface.Services.ObjectManager.IObjectManager");
                    if (om == null) return;
                    var it = om.GetType().GetInterfaces().FirstOrDefault(i => i.FullName == "GameInterface.Services.ObjectManager.IObjectManager");
                    if (it == null) { om = null; return; }
                    contains = it.GetMethods().FirstOrDefault(m => m.Name == "Contains" && m.GetParameters()[0].ParameterType == typeof(object));
                    tryGetObjGeneric = it.GetMethods().FirstOrDefault(m => m.Name == "TryGetObject" && m.IsGenericMethodDefinition && m.GetParameters()[0].ParameterType == typeof(string));
                }
                if (contains == null) return;
                var campT = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Campaign");
                var camp = campT == null ? null : campT.GetProperty("Current", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
                if (camp == null) return;

                // towns' markets
                var towns = AccessTools.Field(campT, "_towns").GetValue(camp) as IEnumerable;
                var missing = new List<string>(); int townCount = 0;
                if (towns != null)
                    foreach (var t in towns)
                    {
                        if (t == null) continue;
                        townCount++;
                        var md = AccessTools.Field(t.GetType(), "_marketData").GetValue(t);
                        if (md == null) continue;
                        if (tmdT == null) tmdT = md.GetType();
                        if ((bool)contains.Invoke(om, new[] { md })) continue;
                        var sid = Convert.ToString(t.GetType().GetProperty("StringId").GetValue(t, null));
                        var nm = Convert.ToString(t.GetType().GetProperty("Name").GetValue(t, null));
                        string other = "?";
                        if (tryGetObjGeneric != null)
                        {
                            var g = tryGetObjGeneric.MakeGenericMethod(tmdT);
                            var args = new object[] { sid, null };
                            var found = (bool)g.Invoke(om, args);
                            other = found ? (ReferenceEquals(args[1], md) ? "same" : "an older market object") : "nothing";
                        }
                        missing.Add(nm + " (" + sid + ", Coop holds " + other + ")");
                    }

                // parties, heroes, clans
                var parties = campT.GetProperty("MobileParties").GetValue(camp, null) as IEnumerable;
                var heroT = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Hero");
                var clanT = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Clan");
                var heroes = heroT == null ? null : heroT.GetProperty("AllAliveHeroes", BindingFlags.Static | BindingFlags.Public).GetValue(null, null) as IEnumerable;
                var clans = clanT == null ? null : clanT.GetProperty("All", BindingFlags.Static | BindingFlags.Public).GetValue(null, null) as IEnumerable;
                string ps = Count(parties), hs = Count(heroes), cs = Count(clans);
                Log.W("ObjectManager check: town markets " + (townCount - missing.Count) + "/" + townCount + " known"
                    + (missing.Count > 0 ? " (not known: " + string.Join("; ", missing.Take(8).ToArray()) + (missing.Count > 8 ? " +" + (missing.Count - 8) : "") + ")" : "")
                    + ", parties " + ps + ", heroes " + hs + ", clans " + cs);
            }
            catch (Exception e) { Log.W("ObjectManager check: " + (e.InnerException ?? e).Message); next = now.AddMinutes(30); }
        }

        // "known/total (not known: names)"
        static string Count(IEnumerable list)
        {
            if (list == null) return "?";
            int total = 0; var miss = new List<string>();
            foreach (var o in list)
            {
                if (o == null) continue;
                total++;
                if ((bool)contains.Invoke(om, new[] { o })) continue;
                // 12/12: an eliminated clan with nobody left in it (Created_189/200/216) was removed from Coop on purpose;
                // Bannerlord keeps it in Clan.All for the history. Not a problem: not counted as missing.
                try { var ep = o.GetType().GetProperty("IsEliminated"); if (ep != null && (bool)ep.GetValue(o, null)) { total--; continue; } } catch { }
                if (miss.Count < 6)
                {
                    string n = "?";
                    try { var p = o.GetType().GetProperty("StringId"); n = Convert.ToString(p.GetValue(o, null)); } catch { }
                    miss.Add(n);
                }
                else miss.Add(null);
            }
            var known = total - miss.Count;
            return known + "/" + total + (miss.Count > 0 ? " (not known: " + string.Join(", ", miss.Where(x => x != null).ToArray()) + (miss.Count > 6 ? " +" + (miss.Count - 6) : "") + ")" : "");
        }
    }
}

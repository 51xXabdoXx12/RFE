// =====================================================================================================================
//  system/RealmTrade.cs  v1 (13/12/2026) — the known roads of the kingdoms: supply lines and trade routes.
//  Studio rule "tradeRoutes" (الممالك). Server only; changes nothing in the game by itself: it draws the road network that
//  the next layers use (state convoys from the capital, trade agreements, embargo, raids on supply lines, the war brain
//  choosing what to cut) and that the twin / the menus / the live front map show.
//
//    supply lines   every kingdom: its capital -> each of its towns and castles (map distance)
//    trade routes   town A -> town B when A's villages make a good that B's villages do not make, the two kingdoms are
//                   not at war, and they are less than maxDistance apart; the perTown nearest per town are kept,
//                   each with the goods it carries
//  Rebuilt at start, every everyDays game days, and the day after a war / peace / fief change (event bus).
//  Written to Admin\state\realm-routes.json (names and ids).
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace Aurelion.Core
{
    public static class RealmTrade
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public sealed class Route { public string From = "", To = "", FromName = "", ToName = "", Kind = "", Kingdom = ""; public float Dist; public List<string> Goods = new List<string>(); }
        public static List<Route> Supply = new List<Route>();
        public static List<Route> Trade = new List<Route>();
        static bool subscribed, dirty = true, writePending; static double lastBuildDay = -999;
        static DateTime nextBuildAttempt = DateTime.MinValue, nextWriteAttempt = DateTime.MinValue;

        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            var r = GameRules.Active("tradeRoutes");
            if (r == null) return;
            if (!subscribed)
            {
                subscribed = true;
                RealmCore.On("war", e => dirty = true); RealmCore.On("peace", e => dirty = true);
                RealmCore.On("fiefOwner", e => dirty = true); RealmCore.On("capital", e => dirty = true);
                RealmCore.On("day", e =>
                {
                    var rr = GameRules.Active("tradeRoutes"); if (rr == null) return;
                    if (DateTime.UtcNow >= nextBuildAttempt && (dirty || e.Day - lastBuildDay >= Mj.N(rr, "everyDays", 7))) Build(rr, e.Day);
                });
            }
            if (lastBuildDay < -900 && DateTime.UtcNow >= nextBuildAttempt) { double day = 0; try { day = CampaignTime.Now.ToDays; } catch { } Build(r, day); }
            if (writePending && DateTime.UtcNow >= nextWriteAttempt)
            {
                nextWriteAttempt = DateTime.UtcNow.AddSeconds(30);
                if (Write(lastBuildDay)) writePending = false;
            }
        }

        static string Nm(Settlement s) { return s == null ? "" : s.Name.ToString(); }

        static void Build(Dictionary<string, object> r, double day)
        {
            nextBuildAttempt = DateTime.UtcNow.AddSeconds(30);
            try
            {
                float maxD = (float)Mj.N(r, "maxDistance", 150); int perTown = (int)Mj.N(r, "perTown", 3);
                var supply = new List<Route>(); var trade = new List<Route>();
                foreach (var k in Kingdom.All)
                {
                    if (k == null || k.IsEliminated) continue;
                    var ks = RealmCore.Kingdom(k.StringId);
                    var cap = ks == null || ks.Capital.Length == 0 ? null : Settlement.Find(ks.Capital);
                    if (cap == null) continue;
                    foreach (var t in k.Fiefs)
                    {
                        if (t == null || t.Settlement == null || t.Settlement == cap) continue;
                        supply.Add(new Route { From = cap.StringId, To = t.Settlement.StringId, FromName = Nm(cap), ToName = Nm(t.Settlement), Kind = "supply", Kingdom = k.StringId, Dist = cap.GetPosition2D.Distance(t.Settlement.GetPosition2D) });
                    }
                }
                var towns = Settlement.All.Where(s => s != null && s.IsTown && s.Town != null).ToList();
                var makes = new Dictionary<Settlement, HashSet<string>>();
                var names = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var t in towns)
                {
                    var set = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var v in t.BoundVillages)
                    {
                        var it = v == null || v.VillageType == null ? null : v.VillageType.PrimaryProduction;
                        if (it == null) continue;
                        set.Add(it.StringId); names[it.StringId] = it.Name.ToString();
                    }
                    makes[t] = set;
                }
                foreach (var a in towns)
                {
                    var pa = a.GetPosition2D; var cand = new List<Route>();
                    foreach (var b in towns)
                    {
                        if (a == b) continue;
                        float d = pa.Distance(b.GetPosition2D);
                        if (d > maxD) continue;
                        if (a.MapFaction != null && b.MapFaction != null && FactionManager.IsAtWarAgainstFaction(a.MapFaction, b.MapFaction)) continue;
                        var goods = makes[a].Where(x => !makes[b].Contains(x)).ToList();
                        if (goods.Count == 0) continue;
                        cand.Add(new Route { From = a.StringId, To = b.StringId, FromName = Nm(a), ToName = Nm(b), Kind = a.MapFaction == b.MapFaction ? "inner" : "foreign", Kingdom = a.MapFaction == null ? "" : a.MapFaction.StringId, Dist = d, Goods = goods.Select(x => names[x]).ToList() });
                    }
                    trade.AddRange(cand.OrderBy(x => x.Dist).Take(perTown));
                }
                Supply = supply; Trade = trade;
                lastBuildDay = day; dirty = false;
                writePending = true; nextWriteAttempt = DateTime.MinValue;
                Log.W("RealmTrade: roads rebuilt (day " + day.ToString("0.#", IC) + "): " + supply.Count + " supply line(s), " + trade.Count + " trade route(s) (" + trade.Count(x => x.Kind == "foreign") + " between kingdoms)");
            }
            catch (Exception e) { Log.W("RealmTrade: " + (e.InnerException ?? e).Message); }
        }

        static bool Write(double day)
        {
            Func<Route, object> J = x => new Dictionary<string, object> { { "from", x.From }, { "to", x.To }, { "fromName", x.FromName }, { "toName", x.ToName }, { "kind", x.Kind }, { "kingdom", x.Kingdom }, { "dist", Math.Round(x.Dist, 1) }, { "goods", x.Goods.Cast<object>().ToList() } };
            var d = new Dictionary<string, object> { { "day", Math.Round(day, 1) }, { "supply", Supply.Select(J).ToList() }, { "trade", Trade.Select(J).ToList() } };
            try
            {
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "realm-routes.json");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tmp = path + ".tmp"; File.WriteAllText(tmp, Jw.Write(d), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
                return true;
            }
            catch (Exception e) { Log.W("RealmTrade write: " + (e.InnerException ?? e).Message); return false; }
        }
    }
}

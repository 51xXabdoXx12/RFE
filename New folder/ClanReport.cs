// ============================================================================================================
//  ClanReport.cs (v1, 04/12/2026) — who lives on the map, clan by clan. Server only, read-only (changes nothing).
//
//  Ahmed (04:29): "هات لي الأحزاب اللي على الخريطة وتفاصيلها والعشائر اللي موجودة وكل عشيرة فيها كام قائد".
//  Written with the world census (every 30 min, first ~2 min after start) to
//    C:\ProgramData\Aurelion\Admin\state\clans.json
//  For each clan (Clan.All): id, name, kingdom, tier, type (kingdom / minor / mercenary / bandit / player),
//  leader, alive lords (Clan.AliveLords) split into adults / children / prisoners, companions, war parties
//  (Clan.WarPartyComponents) and their troops, fiefs, gold, eliminated.
//  Plus the whole world: alive / dead heroes, alive heroes by occupation (lords, wanderers, notables…).
//  One summary line goes to aurelion.log ("Clan report: …").
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Aurelion.Core
{
    public static class ClanReport
    {
        static readonly string StateDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state");

        static object P(object o, string name)
        {
            if (o == null) return null;
            try
            {
                PropertyInfo p;
                try { p = o.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public); }
                catch (AmbiguousMatchException) { p = o.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(x => x.Name == name && x.GetIndexParameters().Length == 0); }
                return p == null ? null : p.GetValue(o, null);
            }
            catch { return null; }
        }
        static bool B(object o, string name) { var v = P(o, name); return v is bool && (bool)v; }
        static int I(object o, string name) { var v = P(o, name); try { return v == null ? 0 : Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { return 0; } }
        static string S(object o, string name) { var v = P(o, name); return v == null ? "" : v.ToString(); }
        static int Count(object list) { var c = list as ICollection; if (c != null) return c.Count; var e = list as IEnumerable; return e == null ? 0 : e.Cast<object>().Count(); }
        static IEnumerable<object> Items(object list) { var e = list as IEnumerable; return e == null ? new object[0] : e.Cast<object>(); }
        static string J(string s)
        {
            if (s == null) return "\"\"";
            var sb = new StringBuilder("\"");
            foreach (var ch in s)
            {
                if (ch == '"' || ch == '\\') sb.Append('\\').Append(ch);
                else if (ch < ' ') sb.Append("\\u").Append(((int)ch).ToString("x4"));
                else sb.Append(ch);
            }
            return sb.Append('"').ToString();
        }
        static bool IsPlayerId(string id) { return id != null && id.StartsWith("Player", StringComparison.Ordinal); }

        public static void Write()
        {
            var ct = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Clan");
            var ht = Battle.FindType("TaleWorlds.CampaignSystem", "TaleWorlds.CampaignSystem.Hero");
            if (ct == null || ht == null) return;
            var all = ct.GetProperty("All", BindingFlags.Static | BindingFlags.Public).GetValue(null, null);
            if (Count(all) == 0) return;

            var rows = new List<string>();
            int clans = 0, eliminated = 0, lords = 0, adults = 0, kids = 0, comps = 0, wps = 0, playerClans = 0;
            long wpTroops = 0;
            var byType = new Dictionary<string, int[]>();   // type -> clans, alive lords, war parties
            foreach (var c in Items(all))
            {
                if (c == null) continue;
                clans++;
                bool elim = B(c, "IsEliminated"); if (elim) eliminated++;
                var leader = P(c, "Leader");
                bool player = IsPlayerId(S(leader, "StringId")) || Items(P(c, "AliveLords")).Any(h => IsPlayerId(S(h, "StringId")));
                string type = B(c, "IsBanditFaction") ? "bandit" : player ? "player" : B(c, "IsClanTypeMercenary") ? "mercenary" : B(c, "IsMinorFaction") ? "minor" : "kingdom";
                if (player) playerClans++;
                int a = 0, k = 0, pr = 0, alive = 0;
                foreach (var h in Items(P(c, "AliveLords")))
                {
                    alive++;
                    if (B(h, "IsChild")) k++; else a++;
                    if (B(h, "IsPrisoner")) pr++;
                }
                int cm = Count(P(c, "Companions"));
                int w = 0; long t = 0; int maxParty = 0;
                foreach (var wpc in Items(P(c, "WarPartyComponents")))
                {
                    var mp = P(wpc, "MobileParty"); if (mp == null) continue;
                    w++;
                    var n = I(P(mp, "MemberRoster"), "TotalManCount");
                    t += n; if (n > maxParty) maxParty = n;
                }
                if (!elim) { lords += alive; adults += a; kids += k; comps += cm; wps += w; wpTroops += t; }
                int[] bt; if (!byType.TryGetValue(type, out bt)) byType[type] = bt = new int[3];
                if (!elim) { bt[0]++; bt[1] += alive; bt[2] += w; }
                var kingdom = P(c, "Kingdom");
                rows.Add("    {\"id\": " + J(S(c, "StringId")) + ", \"name\": " + J(S(c, "Name")) + ", \"kingdom\": " + J(kingdom == null ? "" : S(kingdom, "Name"))
                    + ", \"type\": " + J(type) + ", \"tier\": " + I(c, "Tier") + ", \"eliminated\": " + (elim ? "true" : "false")
                    + ", \"leader\": " + J(leader == null ? "" : S(leader, "Name")) + ", \"leaderId\": " + J(leader == null ? "" : S(leader, "StringId"))
                    + ", \"aliveLords\": " + alive + ", \"adults\": " + a + ", \"children\": " + k + ", \"prisoners\": " + pr + ", \"companions\": " + cm
                    + ", \"warParties\": " + w + ", \"warPartyTroops\": " + t + ", \"biggestParty\": " + maxParty
                    + ", \"fiefs\": " + Count(P(c, "Fiefs")) + ", \"gold\": " + I(c, "Gold") + ", \"culture\": " + J(S(P(c, "Culture"), "StringId")) + "}");
            }

            var occ = new Dictionary<string, int>();
            int aliveHeroes = 0;
            foreach (var h in Items(ht.GetProperty("AllAliveHeroes", BindingFlags.Static | BindingFlags.Public).GetValue(null, null)))
            {
                aliveHeroes++;
                var o = S(h, "Occupation"); int n; occ.TryGetValue(o, out n); occ[o] = n + 1;
            }
            int dead = Count(ht.GetProperty("DeadOrDisabledHeroes", BindingFlags.Static | BindingFlags.Public).GetValue(null, null));

            var sb = new StringBuilder();
            sb.Append("{\r\n  \"updated\": ").Append(J(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))).Append(",\r\n");
            sb.Append("  \"heroes\": {\"alive\": ").Append(aliveHeroes).Append(", \"deadOrDisabled\": ").Append(dead).Append(", \"aliveByOccupation\": {")
              .Append(string.Join(", ", occ.OrderByDescending(x => x.Value).Select(x => J(x.Key) + ": " + x.Value).ToArray())).Append("}},\r\n");
            sb.Append("  \"totals\": {\"clans\": ").Append(clans).Append(", \"eliminated\": ").Append(eliminated).Append(", \"aliveLords\": ").Append(lords)
              .Append(", \"adults\": ").Append(adults).Append(", \"children\": ").Append(kids).Append(", \"companions\": ").Append(comps)
              .Append(", \"warParties\": ").Append(wps).Append(", \"warPartyTroops\": ").Append(wpTroops).Append(", \"playerClans\": ").Append(playerClans).Append("},\r\n");
            sb.Append("  \"byType\": {").Append(string.Join(", ", byType.Select(x => J(x.Key) + ": {\"clans\": " + x.Value[0] + ", \"aliveLords\": " + x.Value[1] + ", \"warParties\": " + x.Value[2] + "}").ToArray())).Append("},\r\n");
            sb.Append("  \"clans\": [\r\n").Append(string.Join(",\r\n", rows.ToArray())).Append("\r\n  ]\r\n}\r\n");

            Directory.CreateDirectory(StateDir);
            var f = Path.Combine(StateDir, "clans.json");
            File.WriteAllText(f + ".tmp", sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(f)) File.Delete(f);
            File.Move(f + ".tmp", f);
            Log.W("Clan report: " + (clans - eliminated) + " clans (" + eliminated + " eliminated), " + lords + " alive lords (" + adults + " adults, " + kids + " children), "
                + comps + " companions, " + wps + " war parties with " + wpTroops + " troops; heroes alive " + aliveHeroes + ", dead " + dead + " -> state\\clans.json");
        }
    }
}

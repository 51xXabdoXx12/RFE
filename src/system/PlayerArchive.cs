// ============================================================================================================
//  PlayerArchive.cs (v1, 10/12/2026) — the Studio's "شخصيات اللاعبين" page: every real player's character, alive
//  or dead, kept for good. Server only, read-only (nothing in the game is changed).
//
//  v2 (10/12, Ahmed: "live, every second"): every second the players' characters are read again and the file is
//  written when anything changed; the full walk over all heroes (alive, dead, disabled) that finds them runs every 10 s
//  (and at start), so the per-second part only touches the players' own heroes (a few dozen). For each
//  real player's hero (HeroGuard.IsRealPlayer: Coop's "Player<n>" heroes and the ones the Studio marked):
//    name, state (alive / prisoner / fugitive / dead), age, sex, level, gold, clan (tier, renown, influence, gold),
//    kingdom and if he rules it or leads his clan, fiefs, party size, where he is or who holds him, spouse,
//    children, top skills, death date; plus first seen / last seen / last seen online (this server).
//  File: Admin\state\players-archive.json. A character the game no longer has stays in the file ("gone": true).
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CHero = TaleWorlds.CampaignSystem.Hero;

namespace Aurelion.Core
{
    public static class PlayerArchive
    {
        public const string Version = "2";
        static DateTime next = DateTime.UtcNow.AddSeconds(20), nextScan = DateTime.MinValue;
        static readonly List<CHero> players = new List<CHero>();
        static readonly HashSet<string> present = new HashSet<string>(StringComparer.Ordinal);
        static string lastJson; static DateTime nextError = DateTime.MinValue;
        static Dictionary<string, Dictionary<string, object>> known;
        static string File_ { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "players-archive.json"); } }

        // AdminHost.Tick (server, game thread)
        public static void Tick()
        {
            var now = DateTime.UtcNow;
            if (now < next) return;
            next = now.AddSeconds(1);
            var cmp = TaleWorlds.CampaignSystem.Campaign.Current;
            if (cmp == null) return;
            try { Write(cmp); }
            catch (Exception e)
            {
                lastJson = null;
                if (now >= nextError) { nextError = now.AddMinutes(1); Log.W("PlayerArchive: " + (e.InnerException ?? e).Message); }   // at most once a minute
            }
        }

        static void Load()
        {
            var loaded = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            var f = File_;
            if (File.Exists(f))
            {
                var d = Mj.Parse(File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object>;
                object l;
                if (d == null || !d.TryGetValue("players", out l) || !(l is List<object>))
                    throw new InvalidDataException("invalid players archive; preserving the existing file");
                foreach (var o in (List<object>)l)
                {
                    var p = o as Dictionary<string, object>;
                    var id = p == null ? "" : Mj.S(p, "id", "");
                    if (id.Length > 0) loaded[id] = p;
                }
            }
            known = loaded;
        }

        static void Write(TaleWorlds.CampaignSystem.Campaign cmp)
        {
            if (known == null) Load();
            var stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            if (DateTime.UtcNow >= nextScan)
            {   // who are the players' heroes (all heroes, alive and dead): every 10 s
                var found = new List<CHero>();
                var foundIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var list in new IEnumerable<CHero>[] { cmp.AliveHeroes, cmp.DeadOrDisabledHeroes })
                    foreach (var h in list.ToList())
                        if (h != null && !string.IsNullOrEmpty(h.StringId) && HeroGuard.IsRealPlayer(h) && foundIds.Add(h.StringId)) found.Add(h);
                // Do not publish a partial scan if reading the campaign throws.
                players.Clear(); players.AddRange(found);
                present.Clear(); foreach (var id in foundIds) present.Add(id);
                nextScan = DateTime.UtcNow.AddSeconds(10);
            }
            var online = new HashSet<string>(StringComparer.Ordinal);
            try { foreach (var v in AdminHost.OnlineParties().Values) if (!string.IsNullOrEmpty(v)) online.Add(v.StartsWith("MobileParty_", StringComparison.Ordinal) ? v.Substring(12) : v); } catch { }
            int n = 0;
            foreach (var h in players)
            {
                if (h == null || string.IsNullOrEmpty(h.StringId)) continue;
                n++;
                Dictionary<string, object> d;
                if (!known.TryGetValue(h.StringId, out d)) { d = new Dictionary<string, object>(); d["id"] = h.StringId; d["firstSeen"] = stamp; known[h.StringId] = d; }
                Fill(d, h, online, stamp);
            }
            foreach (var kv in known) if (!present.Contains(kv.Key)) { kv.Value["gone"] = true; kv.Value["online"] = false; }
            var body = Jw.Write(known.Values.OrderBy(x => Mj.S(x, "name", "")).Cast<object>().ToList());
            if (body == lastJson) return;   // nothing changed this second: no write
            lastJson = body;
            var f = File_;
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            var text = "{\"at\":\"" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\",\"players\":" + body + "}";
            File.WriteAllText(f + ".tmp", text, new UTF8Encoding(false));
            // swap in one step, so the Studio reading every second never finds the file missing
            if (File.Exists(f)) File.Replace(f + ".tmp", f, null);
            else File.Move(f + ".tmp", f);
            if (!logged) { logged = true; Log.W("PlayerArchive v" + Version + ": " + n + " player character(s) in players-archive.json (updated every second when something changes)"); }
        }
        static bool logged;

        static void Fill(Dictionary<string, object> d, CHero h, HashSet<string> online, string stamp)
        {
            d["gone"] = false;
            d["lastSeen"] = stamp;
            S(d, "name", () => h.Name == null ? h.StringId : h.Name.ToString());
            S(d, "state", () => h.IsDead ? "dead" : h.IsPrisoner ? "prisoner" : h.IsFugitive ? "fugitive" : h.IsAlive ? "alive" : Convert.ToString(h.HeroState));
            S(d, "age", () => Math.Round(h.Age, 1));
            S(d, "female", () => h.IsFemale);
            S(d, "level", () => h.Level);
            S(d, "gold", () => h.Gold);
            var c = h.Clan;
            S(d, "clan", () => c == null ? "" : c.Name.ToString());
            S(d, "clanTier", () => c == null ? 0 : c.Tier);
            S(d, "renown", () => c == null ? 0 : Math.Round(c.Renown));
            S(d, "influence", () => c == null ? 0 : Math.Round(c.Influence));
            S(d, "clanLeader", () => c != null && c.Leader == h);
            S(d, "kingdom", () => c == null || c.Kingdom == null ? "" : c.Kingdom.Name.ToString());
            S(d, "ruler", () => c != null && c.Kingdom != null && c.Kingdom.RulingClan == c && c.Leader == h);
            S(d, "mercenary", () => c != null && c.IsUnderMercenaryService);
            S(d, "fiefs", () => c == null ? new List<object>() : c.Settlements.Where(s => s != null && (s.IsTown || s.IsCastle)).Select(s => (object)s.Name.ToString()).ToList());
            S(d, "troops", () => h.PartyBelongedTo == null || h.PartyBelongedTo.MemberRoster == null ? 0 : h.PartyBelongedTo.MemberRoster.TotalManCount);
            S(d, "where", () => h.CurrentSettlement != null ? h.CurrentSettlement.Name.ToString() : "");
            S(d, "heldBy", () => h.PartyBelongedToAsPrisoner == null ? "" : h.PartyBelongedToAsPrisoner.Name.ToString());
            S(d, "spouse", () => h.Spouse == null ? "" : h.Spouse.Name.ToString());
            S(d, "children", () => h.Children == null ? 0 : h.Children.Count);
            S(d, "died", () => h.IsDead ? h.DeathDay.ToString() : "");
            S(d, "skills", () =>
            {
                var all = TaleWorlds.CampaignSystem.Extensions.Skills.All;
                return all.Select(sk => new KeyValuePair<string, int>(sk.Name.ToString(), h.GetSkillValue(sk))).OrderByDescending(x => x.Value).Take(5).Select(x => (object)(x.Key + " " + x.Value)).ToList();
            });
            bool on = false;
            try { on = h.PartyBelongedTo != null && online.Contains(h.PartyBelongedTo.StringId); } catch { }
            d["online"] = on;
            if (on) d["lastOnline"] = stamp;
        }

        // one field: a failure keeps the last good value (a dead hero has no party, a gone clan has no name...)
        static void S(Dictionary<string, object> d, string k, Func<object> get)
        {
            try { d[k] = get(); } catch { }
        }
    }
}

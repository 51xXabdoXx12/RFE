// ============================================================================================================
//  OwnerSync.cs (v1, 17/12/2026) — every town and castle shows its REAL owner on every player's game.
//
//  Why (17/12, حزم القرمزي and his kingdom): a castle showed one owner on one player's game and another owner on his
//  friends' games (Kaysar Castle: the server and the twin say Northern Empire since the siege of 03:53–04:11 ended
//  without a capture). Coop changes a fief's owner on a player's game only when that game can find the new owner,
//  the OLD owner and the capturer by their Coop ids (SettlementOwnershipHandler: any of the three not found -> the
//  change is dropped without a word; 583 such "object misses" this night). After that the game keeps showing the
//  wrong owner until a restart, and its menus, its kingdom screen and its map colours follow the wrong owner.
//
//  What it does (v2, 17/12: every second instead of every minute, Ahmed — and nearly free for the server):
//  - server: the list "settlementId:clanId" of every town and castle is built on the game thread ONLY when an owner
//    changes (postfix on ChangeOwnerOfSettlementAction.ApplyInternal marks it dirty; checked once a second) and at least
//    every 30 s; it gets a version number. The gateway /owners?v=N answers from that ready text: {"v":N} when nothing
//    changed (a few bytes), the list only when it did. No game object is touched on the gateway thread.
//  - player's game: a background thread asks /owners?v=<last> every second. On the map (never in a battle or a
//    conversation), once a second, every town/castle whose owner differs from the server's is checked again 3 s later;
//    still different -> set to the server's owner exactly the way Coop itself does it (Town.OwnerClan inside Coop's
//    AllowedThread, map picture of the fief and its villages refreshed). The 3 s wait lets a change Coop is still
//    sending arrive first. Nothing is sent back to the server: only this game's picture is corrected.
//  - each correction goes to the server log: OwnerSync[player]: <fief> showed <clan>, server says <clan> — fixed.
//  Studio rule "ownerSync" (العالم) off -> nothing is done.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace Aurelion.Core
{
    public static class OwnerSync
    {
        public const string Version = "2";
        static volatile Dictionary<string, string> server;     // from the newest /owners (or /rules) answer
        static int fixedCount;
        static Type allowedThreadT;

        // ---------------------------------------------------------------- server
        static volatile string cacheText = "";
        static volatile int cacheVer;
        static volatile bool dirty = true;
        static DateTime nextBuild = DateTime.MinValue;
        static bool patched;
        public static void ServerPatch()
        {
            if (patched) return; patched = true;
            var h = new Harmony("aurelion.ownersync");
            try
            {
                var m = AccessTools.Method(typeof(TaleWorlds.CampaignSystem.Actions.ChangeOwnerOfSettlementAction), "ApplyInternal");
                if (m != null) { h.Patch(m, null, new HarmonyMethod(typeof(OwnerSync).GetMethod("ChangedPost"))); Log.W("OwnerSync v" + Version + ": owner changes watched (list rebuilt on change, players ask every second)"); }
                else Log.W("OwnerSync v" + Version + ": ChangeOwnerOfSettlementAction.ApplyInternal not found — list rebuilt every 30 s only");
            }
            catch (Exception e) { Log.W("OwnerSync patch: " + (e.InnerException ?? e).Message); }
        }
        public static void ChangedPost() { dirty = true; }
        // server game thread, every frame (cheap: returns at once unless dirty or 30 s passed)
        public static void ServerTick()
        {
            var now = DateTime.UtcNow;
            if (!dirty && now < nextBuild) return;
            if (dirty && now < nextBuild.AddSeconds(-29)) return;   // at most once a second
            dirty = false; nextBuild = now.AddSeconds(30);
            var t = ServerList();
            if (t != null && t != cacheText) { cacheText = t; cacheVer++; }
        }
        // gateway thread: only the ready text
        public static object Gateway(Dictionary<string, string> q)
        {
            var d = new Dictionary<string, object>();
            int v = cacheVer; d["v"] = v;
            string have; int hv;
            if (q == null || !q.TryGetValue("v", out have) || !int.TryParse(have, out hv) || hv != v) d["owners"] = cacheText;
            return d;
        }
        public static string Cached { get { return cacheText; } }

        public static string ServerList()
        {
            try
            {
                if (Campaign.Current == null) return null;
                var sb = new System.Text.StringBuilder();
                foreach (var s in Settlement.All)
                {
                    if (s == null || !s.IsFortification || s.Town == null || s.Town.OwnerClan == null) continue;
                    if (sb.Length > 0) sb.Append(';');
                    sb.Append(s.StringId).Append(':').Append(s.Town.OwnerClan.StringId);
                }
                return sb.ToString();
            }
            catch { return null; }
        }

        // ---------------------------------------------------------------- player's game
        public static void FromServer(object v)
        {
            try
            {
                var t = v as string;
                if (string.IsNullOrEmpty(t)) return;
                var d = new Dictionary<string, string>();
                foreach (var p in t.Split(';'))
                {
                    int i = p.IndexOf(':');
                    if (i > 0) d[p.Substring(0, i)] = p.Substring(i + 1);
                }
                if (d.Count > 0) server = d;
            }
            catch { }
        }

        // background thread on a player's game: ask the server every second (a few bytes unless an owner changed)
        static Thread poller;
        static int lastVer = -1;
        static void StartPoller()
        {
            if (poller != null) return;
            poller = new Thread(() =>
            {
                int fails = 0;
                while (true)
                {
                    try
                    {
                        Thread.Sleep(fails > 5 ? 10000 : 1000);
                        var host = Slots.LastHost;
                        if (string.IsNullOrEmpty(host) || !onMap) continue;
                        var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://" + host + ":4201/owners?v=" + lastVer);
                        req.Timeout = 4000; req.ReadWriteTimeout = 4000; req.Proxy = null; req.KeepAlive = true;
                        string text;
                        using (var resp = req.GetResponse())
                        using (var sr = new System.IO.StreamReader(resp.GetResponseStream(), System.Text.Encoding.UTF8)) text = sr.ReadToEnd();
                        var d = Mj.Parse(text) as Dictionary<string, object>;
                        if (d == null) { fails++; continue; }
                        fails = 0;
                        object ov;
                        if (d.TryGetValue("owners", out ov)) { FromServer(ov); lastVer = (int)Mj.N(d, "v", -1); }
                    }
                    catch { fails++; }
                }
            });
            poller.IsBackground = true; poller.Name = "AurelionOwners"; poller.Start();
        }
        static volatile bool onMap;
        static DateTime nextCheck = DateTime.MinValue;
        static readonly Dictionary<string, KeyValuePair<string, DateTime>> seenWrong = new Dictionary<string, KeyValuePair<string, DateTime>>();

        // game thread, from the client tick
        public static void Tick(string place)
        {
            try
            {
                if (Battle.ServerMode) return;
                onMap = place != null && place != "InitialState" && place != "menu" && place != "?" && place != "GameLoadingState" && place != "VideoPlaybackState";   // in the campaign (map, screens, battles)
                if (GameRules.Active("ownerSync") == null) return;
                StartPoller();
                var now = DateTime.UtcNow;
                if (now < nextCheck) return;
                nextCheck = now.AddSeconds(1);
                var d = server;
                if (d == null) return;
                if (place == null || !place.StartsWith("MapState", StringComparison.Ordinal)) return;
                var c = Campaign.Current;
                if (c == null || (c.ConversationManager != null && c.ConversationManager.IsConversationInProgress)) return;
                foreach (var kv in d)
                {
                    var s = Settlement.Find(kv.Key);
                    if (s == null || s.Town == null) continue;
                    var mine = s.Town.OwnerClan == null ? "" : s.Town.OwnerClan.StringId;
                    if (mine == kv.Value) { seenWrong.Remove(kv.Key); continue; }
                    KeyValuePair<string, DateTime> w;
                    if (!seenWrong.TryGetValue(kv.Key, out w) || w.Key != mine) { seenWrong[kv.Key] = new KeyValuePair<string, DateTime>(mine, now); continue; }
                    if ((now - w.Value).TotalSeconds < 3) continue;   // give Coop's own message 3 s to arrive
                    seenWrong.Remove(kv.Key);
                    Fix(s, kv.Value, mine);
                }
            }
            catch (Exception e) { Guards.Tell("ownerSyncErr", "owner check failed: " + (e.InnerException ?? e).GetType().Name); }
        }

        static void Fix(Settlement s, string clanId, string wasId)
        {
            var clan = Clan.FindFirst(x => x.StringId == clanId);
            if (clan == null) { Guards.Tell("ownerNoClan|" + s.StringId, s.Name + ": the server's owner clan " + clanId + " is not on this game — left as it is"); return; }
            IDisposable allowed = null;
            try
            {
                if (allowedThreadT == null) allowedThreadT = AccessTools.TypeByName("Common.Util.AllowedThread");
                if (allowedThreadT != null) allowed = Activator.CreateInstance(allowedThreadT) as IDisposable;
                s.Town.OwnerClan = clan;
                try { s.Party.SetVisualAsDirty(); } catch { }
                try { foreach (var v in s.BoundVillages) v.Settlement.Party.SetVisualAsDirty(); } catch { }
            }
            finally { if (allowed != null) allowed.Dispose(); }
            fixedCount++;
            var was = Clan.FindFirst(x => x.StringId == wasId);
            Guards.Tell("owner|" + s.StringId + "|" + clanId, s.Name + " showed " + (was == null ? wasId : was.Name.ToString()) + (was != null && was.Kingdom != null ? " (" + was.Kingdom.Name + ")" : "")
                + ", the server says " + clan.Name + (clan.Kingdom != null ? " (" + clan.Kingdom.Name + ")" : "") + " — fixed on this game (Coop had dropped the change)");
        }
    }
}

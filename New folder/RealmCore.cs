// =====================================================================================================================
//  system/RealmCore.cs  v2 (13/12/2026: the capital is the ruler's choice — an automatic capital is only temporary, marked
//  "auto", until the ruler (player or AI, RealmCommands.cs) chooses; Publish() for the other systems) — v1 (13/12/2026) — the foundation of the kingdoms system, step 1: event bus + state ledger.
//  Server only. Studio rule "realmCore" (قواعد اللعب ← الممالك).
//
//  1. EVENT BUS. One place that hears the campaign's events (Bannerlord's own CampaignEvents, on the server) and hands
//     them to every Aurelion system that asked for them (RealmCore.On("war", handler)). Later systems (treasury, economy,
//     war brain, politics, chronicle) never patch the same game event twice: they subscribe here.
//       war, peace, fiefOwner, battleEnd, heroKilled, clanKingdom, armyMade, armyGone, villageLooted, partyGone,
//       siegeStart, siegeEnd, kingdomMade, kingdomGone, rulerClan, clanGone, clanLeader, birth, day, hour
//     Every event: type, game day, a / b / c (ids), info (short text). Counted (report every 30 min) and the last 300 are
//     written to Admin\state\realm-events.json every minute (the twin and the Studio read it).
//  2. STATE LEDGER ("دفتر الدولة"). The server's memory for every kingdom and clan that the game itself does not keep:
//     kingdom: capital, treasury, granary (item -> amount), offices (office -> hero id), laws (law -> value)
//     clan:    treasury, loyalty to its kingdom (0..100)
//     Kept in Admin\state\realm-ledger.json with the campaign's id (a new campaign starts a new ledger; the old file is
//     kept as realm-ledger-<old id>.json). Saved every saveMinutes and after a change, written atomically (tmp + replace).
//     After every start and every 10 min it is checked against the campaign: new kingdoms/clans get an entry, ended ones
//     are marked, a kingdom with no capital (or one it lost) gets one (the ruling clan's home town if the kingdom holds it,
//     else its most prosperous town) — every change logged with its reason.
//  Step 1 changes NOTHING in the game: it only listens and keeps the books. The next steps (orders, treasury, ...) build
//  on it.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;

namespace Aurelion.Core
{
    public static class RealmCore
    {
        public const string Version = "2";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        // ============================================================ event bus
        public sealed class Ev
        {
            public string Type = "", A = "", B = "", C = "", Info = "";
            public double Day; public DateTime At;
        }
        static readonly Dictionary<string, List<Action<Ev>>> subs = new Dictionary<string, List<Action<Ev>>>(StringComparer.Ordinal);
        static readonly Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
        static readonly Queue<Ev> recent = new Queue<Ev>();
        static readonly Dictionary<string, DateTime> handlerErrQuiet = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        static int handlerErrors;

        // other Aurelion systems: RealmCore.On("fiefOwner", e => ...). "*" = every event.
        public static void On(string type, Action<Ev> handler)
        {
            if (string.IsNullOrEmpty(type) || handler == null) return;
            List<Action<Ev>> l;
            if (!subs.TryGetValue(type, out l)) { l = new List<Action<Ev>>(); subs[type] = l; }
            l.Add(handler);
        }

        public static void Publish(string type, string a, string b, string c, string info) { Pub(type, a, b, c, info); }
        public static readonly HashSet<string> WatchParties = new HashSet<string>(StringComparer.Ordinal);
        static void Pub(string type, string a, string b, string c, string info)
        {
            var e = new Ev { Type = type, A = a ?? "", B = b ?? "", C = c ?? "", Info = info ?? "", At = DateTime.UtcNow };
            try { e.Day = CampaignTime.Now.ToDays; } catch { }
            int n; counts.TryGetValue(type, out n); counts[type] = n + 1;
            if (type != "hour") { recent.Enqueue(e); while (recent.Count > 300) recent.Dequeue(); eventsDirty = true; }
            Deliver(type, e); Deliver("*", e);
        }

        static void Deliver(string key, Ev e)
        {
            List<Action<Ev>> l;
            if (!subs.TryGetValue(key, out l)) return;
            foreach (var h in l.ToArray())
            {
                try { h(e); }
                catch (Exception x)
                {
                    handlerErrors++;
                    var k = e.Type + "|" + (h.Method == null ? "?" : h.Method.Name);
                    DateTime q;
                    if (!handlerErrQuiet.TryGetValue(k, out q) || DateTime.UtcNow >= q)
                    {
                        handlerErrQuiet[k] = DateTime.UtcNow.AddMinutes(10);
                        Log.W("RealmCore: a handler of '" + e.Type + "' failed: " + (x.InnerException ?? x).Message);
                    }
                }
            }
        }

        static string Id(object o)
        {
            if (o == null) return "";
            try { var p = o.GetType().GetProperty("StringId"); var v = p == null ? null : p.GetValue(o, null) as string; return v ?? ""; } catch { return ""; }
        }
        static string Nm(object o)
        {
            if (o == null) return "";
            try { var p = o.GetType().GetProperty("Name"); var v = p == null ? null : p.GetValue(o, null); return v == null ? "" : v.ToString(); } catch { return ""; }
        }

        static object hookedCampaign; static readonly object owner = new object();

        static void Hook()
        {
            var cur = Campaign.Current;
            if (cur == null || ReferenceEquals(cur, hookedCampaign)) return;
            hookedCampaign = cur;
            int ok = 0, bad = 0;
            Action<string, Action> tryHook = (name, a) => { try { a(); ok++; } catch (Exception x) { bad++; Log.W("RealmCore: event " + name + " not hooked: " + (x.InnerException ?? x).Message); } };
            tryHook("war", () => CampaignEvents.WarDeclared.AddNonSerializedListener(owner, (f1, f2, d) => Pub("war", Id(f1), Id(f2), "", d.ToString())));
            tryHook("peace", () => CampaignEvents.MakePeace.AddNonSerializedListener(owner, (f1, f2, d) => Pub("peace", Id(f1), Id(f2), "", d.ToString())));
            tryHook("fiefOwner", () => CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(owner, (s, openToClaim, newOwner, oldOwner, capturer, d) =>
            {
                var nk = newOwner == null || newOwner.Clan == null || newOwner.Clan.Kingdom == null ? "" : newOwner.Clan.Kingdom.StringId;
                var ok2 = oldOwner == null || oldOwner.Clan == null || oldOwner.Clan.Kingdom == null ? "" : oldOwner.Clan.Kingdom.StringId;
                Pub("fiefOwner", Id(s), newOwner == null || newOwner.Clan == null ? "" : newOwner.Clan.StringId, oldOwner == null || oldOwner.Clan == null ? "" : oldOwner.Clan.StringId, d.ToString() + " " + ok2 + "->" + nk);
                FiefChanged(Id(s), ok2, nk);
                try
                {   // 15/12: a town / castle that changed hands with players involved is saved at once (Maintenance.SaveSoon)
                    bool players = GameRules.IsPlayer(capturer) || GameRules.IsPlayer(newOwner) || GameRules.IsPlayer(oldOwner);
                    if (!players && s != null) foreach (var mp in s.Parties) if (mp != null && mp.LeaderHero != null && GameRules.IsPlayer(mp.LeaderHero)) { players = true; break; }
                    if (players && s != null && (s.IsTown || s.IsCastle)) Maintenance.SaveSoon(s.Name + " " + d);
                }
                catch { }
            }));
            tryHook("battleEnd", () => CampaignEvents.MapEventEnded.AddNonSerializedListener(owner, me =>
            {
                if (me == null) return;
                string where = me.MapEventSettlement == null ? "" : me.MapEventSettlement.StringId;
                Pub("battleEnd", where, "", "", me.EventType.ToString() + " winner " + me.WinningSide.ToString());
            }));
            tryHook("heroKilled", () => CampaignEvents.HeroKilledEvent.AddNonSerializedListener(owner, (victim, killer, d, notify) =>
                Pub("heroKilled", Id(victim), Id(killer), victim == null || victim.Clan == null ? "" : victim.Clan.StringId, d.ToString())));
            tryHook("clanKingdom", () => CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(owner, (clan, oldK, newK, d, notify) =>
                Pub("clanKingdom", Id(clan), Id(oldK), Id(newK), d.ToString())));
            tryHook("armyMade", () => CampaignEvents.ArmyCreated.AddNonSerializedListener(owner, army =>
                Pub("armyMade", army == null ? "" : Id(army.LeaderParty), army == null ? "" : Id(army.Kingdom), "", "")));
            tryHook("armyGone", () => CampaignEvents.ArmyDispersed.AddNonSerializedListener(owner, (army, why, isPlayer) =>
                Pub("armyGone", army == null ? "" : Id(army.LeaderParty), army == null ? "" : Id(army.Kingdom), "", why.ToString())));
            tryHook("villageLooted", () => CampaignEvents.VillageLooted.AddNonSerializedListener(owner, v =>
                Pub("villageLooted", v == null ? "" : Id(v.Settlement), "", "", "")));
            tryHook("partyGone", () => CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(owner, (mp, by) =>
            {
                if (mp == null) return;
                string kind = mp.IsCaravan ? "caravan" : mp.IsLordParty ? "lord" : mp.IsBandit ? "bandit" : mp.IsVillager ? "villager" : "other";
                bool watched; lock (WatchParties) watched = WatchParties.Contains(mp.StringId);   // 16/12: a party an event watches (RealmEvents: warlord) is told even when it is a bandit party
                if (!watched && (kind == "bandit" || kind == "other")) { int n; counts.TryGetValue("partyGone:" + kind, out n); counts["partyGone:" + kind] = n + 1; return; }   // counted only (hundreds an hour)
                Pub("partyGone", Id(mp), Id(by), mp.ActualClan == null ? "" : mp.ActualClan.StringId, kind);
            }));
            tryHook("siegeStart", () => CampaignEvents.OnSiegeEventStartedEvent.AddNonSerializedListener(owner, se =>
                Pub("siegeStart", se == null ? "" : Id(se.BesiegedSettlement), "", "", "")));
            tryHook("siegeEnd", () => CampaignEvents.OnSiegeEventEndedEvent.AddNonSerializedListener(owner, se =>
                Pub("siegeEnd", se == null ? "" : Id(se.BesiegedSettlement), "", "", "")));
            tryHook("kingdomMade", () => CampaignEvents.KingdomCreatedEvent.AddNonSerializedListener(owner, k => { Pub("kingdomMade", Id(k), "", "", Nm(k)); reconcileSoon = true; }));
            tryHook("kingdomGone", () => CampaignEvents.KingdomDestroyedEvent.AddNonSerializedListener(owner, k => { Pub("kingdomGone", Id(k), "", "", Nm(k)); reconcileSoon = true; }));
            tryHook("rulerClan", () => CampaignEvents.RulingClanChanged.AddNonSerializedListener(owner, (k, c) => Pub("rulerClan", Id(k), Id(c), "", "")));
            tryHook("clanGone", () => CampaignEvents.OnClanDestroyedEvent.AddNonSerializedListener(owner, c => { Pub("clanGone", Id(c), "", "", Nm(c)); reconcileSoon = true; }));
            tryHook("clanLeader", () => CampaignEvents.OnClanLeaderChangedEvent.AddNonSerializedListener(owner, (oldL, newL) =>
                Pub("clanLeader", newL == null || newL.Clan == null ? "" : newL.Clan.StringId, Id(oldL), Id(newL), "")));
            tryHook("birth", () => CampaignEvents.OnGivenBirthEvent.AddNonSerializedListener(owner, (mother, kids, still) =>
                Pub("birth", Id(mother), mother == null || mother.Clan == null ? "" : mother.Clan.StringId, "", (kids == null ? 0 : kids.Count) + " child(ren), stillborn " + still)));
            tryHook("day", () => CampaignEvents.DailyTickEvent.AddNonSerializedListener(owner, () => Pub("day", "", "", "", "")));
            tryHook("hour", () => CampaignEvents.HourlyTickEvent.AddNonSerializedListener(owner, () => Pub("hour", "", "", "", "")));
            Log.W("RealmCore v" + Version + ": event bus on, " + ok + " game event(s) heard" + (bad > 0 ? ", " + bad + " not" : ""));
        }

        // ============================================================ state ledger
        public sealed class KState
        {
            public string Id = "", Name = "", Capital = "", CapitalWhy = "", CapitalBy = "";   // CapitalBy: auto (temporary) / ruler / ai / owner
            public double Treasury;
            public Dictionary<string, double> Granary = new Dictionary<string, double>(StringComparer.Ordinal);
            public Dictionary<string, string> Offices = new Dictionary<string, string>(StringComparer.Ordinal);
            public Dictionary<string, string> Laws = new Dictionary<string, string>(StringComparer.Ordinal);
            public bool Gone;
        }
        public sealed class CState
        {
            public string Id = "", Name = "", Kingdom = "";
            public double Treasury; public int Loyalty = 50; public bool Gone;
        }
        static readonly Dictionary<string, KState> ks = new Dictionary<string, KState>(StringComparer.Ordinal);
        static readonly Dictionary<string, CState> cls = new Dictionary<string, CState>(StringComparer.Ordinal);
        static string campaignId = ""; static bool loaded, dirty, eventsDirty, reconcileSoon;
        static DateTime nextSave = DateTime.MinValue, nextReconcile = DateTime.MinValue, nextEvents = DateTime.MinValue, nextReport = DateTime.UtcNow.AddMinutes(30), lastSaved = DateTime.MinValue;

        public static KState Kingdom(string id) { KState k; return id != null && ks.TryGetValue(id, out k) ? k : null; }
        public static CState ClanState(string id) { CState c; return id != null && cls.TryGetValue(id, out c) ? c : null; }
        public static void MarkDirty() { dirty = true; }

        static string StateDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state"); } }
        static string LedgerPath { get { return Path.Combine(StateDir, "realm-ledger.json"); } }

        static void Load()
        {
            loaded = true;
            try { campaignId = Campaign.Current.UniqueGameId ?? ""; } catch { campaignId = ""; }
            try
            {
                if (!File.Exists(LedgerPath)) { Log.W("RealmCore: no ledger yet, a new one is made for campaign " + campaignId); dirty = true; return; }
                var d = Mj.Parse(File.ReadAllText(LedgerPath, Encoding.UTF8)) as Dictionary<string, object>;
                var fileCampaign = Mj.S(d, "campaign", "");
                if (fileCampaign != campaignId)
                {
                    var keep = Path.Combine(StateDir, "realm-ledger-" + (fileCampaign.Length > 0 ? fileCampaign : "old") + ".json");
                    try { if (File.Exists(keep)) File.Delete(keep); File.Move(LedgerPath, keep); } catch { }
                    Log.W("RealmCore: the ledger belonged to campaign " + fileCampaign + ", this is " + campaignId + ": a new ledger is made (old one kept as " + Path.GetFileName(keep) + ")");
                    dirty = true; return;
                }
                var kd = Mj.D(d, "kingdoms");
                if (kd != null) foreach (var kv in kd)
                    {
                        var x = kv.Value as Dictionary<string, object>; if (x == null) continue;
                        var k = new KState { Id = kv.Key, Name = Mj.S(x, "name", ""), Capital = Mj.S(x, "capital", ""), CapitalWhy = Mj.S(x, "capitalWhy", ""), CapitalBy = Mj.S(x, "capitalBy", "auto"), Treasury = Mj.N(x, "treasury", 0), Gone = Mj.B(x, "gone", false) };
                        ReadNum(Mj.D(x, "granary"), k.Granary); ReadStr(Mj.D(x, "offices"), k.Offices); ReadStr(Mj.D(x, "laws"), k.Laws);
                        ks[k.Id] = k;
                    }
                var cd = Mj.D(d, "clans");
                if (cd != null) foreach (var kv in cd)
                    {
                        var x = kv.Value as Dictionary<string, object>; if (x == null) continue;
                        cls[kv.Key] = new CState { Id = kv.Key, Name = Mj.S(x, "name", ""), Kingdom = Mj.S(x, "kingdom", ""), Treasury = Mj.N(x, "treasury", 0), Loyalty = (int)Mj.N(x, "loyalty", 50), Gone = Mj.B(x, "gone", false) };
                    }
                Log.W("RealmCore: ledger loaded for campaign " + campaignId + ": " + ks.Count + " kingdom(s), " + cls.Count + " clan(s), saved " + Mj.S(d, "saved", "?"));
            }
            catch (Exception e) { Log.W("RealmCore: ledger could not be read (" + e.Message + "), a new one is made; the old file is kept"); try { File.Copy(LedgerPath, LedgerPath + ".bad", true); } catch { } dirty = true; }
        }
        static void ReadNum(Dictionary<string, object> s, Dictionary<string, double> t) { if (s != null) foreach (var kv in s) t[kv.Key] = Mj.ToD(kv.Value, 0); }
        static void ReadStr(Dictionary<string, object> s, Dictionary<string, string> t) { if (s != null) foreach (var kv in s) t[kv.Key] = kv.Value == null ? "" : kv.Value.ToString(); }

        static void Save()
        {
            var d = new Dictionary<string, object>();
            d["campaign"] = campaignId; d["version"] = Version; d["saved"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", IC) + "Z";
            try { d["day"] = Math.Round(CampaignTime.Now.ToDays, 2); } catch { }
            var kd = new Dictionary<string, object>();
            foreach (var k in ks.Values)
                kd[k.Id] = new Dictionary<string, object> { { "name", k.Name }, { "capital", k.Capital }, { "capitalWhy", k.CapitalWhy }, { "capitalBy", k.CapitalBy }, { "treasury", k.Treasury }, { "gone", k.Gone },
                    { "granary", k.Granary.ToDictionary(x => x.Key, x => (object)x.Value) }, { "offices", k.Offices.ToDictionary(x => x.Key, x => (object)x.Value) }, { "laws", k.Laws.ToDictionary(x => x.Key, x => (object)x.Value) } };
            d["kingdoms"] = kd;
            var cd = new Dictionary<string, object>();
            foreach (var c in cls.Values)
                cd[c.Id] = new Dictionary<string, object> { { "name", c.Name }, { "kingdom", c.Kingdom }, { "treasury", c.Treasury }, { "loyalty", c.Loyalty }, { "gone", c.Gone } };
            d["clans"] = cd;
            WriteAtomic(LedgerPath, Jw.Write(d));
            dirty = false; lastSaved = DateTime.UtcNow;
        }

        static void WriteAtomic(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
            }
            catch (Exception e) { Log.W("RealmCore: write " + Path.GetFileName(path) + ": " + e.Message); }
        }

        // the campaign is the truth: new kingdoms/clans get an entry, ended ones are marked, capitals are checked
        static void Reconcile(string why)
        {
            int newK = 0, newC = 0, goneK = 0, goneC = 0, caps = 0;
            foreach (var k in TaleWorlds.CampaignSystem.Kingdom.All)
            {
                if (k == null) continue;
                KState s;
                if (!ks.TryGetValue(k.StringId, out s)) { s = new KState { Id = k.StringId }; ks[k.StringId] = s; newK++; dirty = true; }
                var nm = Nm(k); if (s.Name != nm) { s.Name = nm; dirty = true; }
                if (k.IsEliminated) { if (!s.Gone) { s.Gone = true; goneK++; dirty = true; } continue; }
                if (s.Gone) { s.Gone = false; dirty = true; Log.W("RealmCore: " + s.Name + " is back"); }
                if (CheckCapital(k, s)) caps++;
            }
            foreach (var c in Clan.All)
            {
                if (c == null || c.IsBanditFaction) continue;
                CState s;
                if (!cls.TryGetValue(c.StringId, out s)) { s = new CState { Id = c.StringId }; cls[c.StringId] = s; newC++; dirty = true; }
                var nm = Nm(c); if (s.Name != nm) { s.Name = nm; dirty = true; }
                var kid = c.Kingdom == null ? "" : c.Kingdom.StringId; if (s.Kingdom != kid) { s.Kingdom = kid; dirty = true; }
                if (c.IsEliminated != s.Gone) { s.Gone = c.IsEliminated; if (s.Gone) goneC++; dirty = true; }
            }
            if (newK + newC + goneK + goneC + caps > 0 || why == "start")
                Log.W("RealmCore: ledger checked (" + why + "): " + ks.Count(x => !x.Value.Gone) + " kingdom(s) alive, " + cls.Count(x => !x.Value.Gone) + " clan(s); new " + newK + "/" + newC + ", ended " + goneK + "/" + goneC + ", capital(s) set " + caps);
        }

        // true when the capital changed
        static bool CheckCapital(TaleWorlds.CampaignSystem.Kingdom k, KState s)
        {
            if (s.Capital.Length > 0)
            {
                foreach (var t in k.Fiefs) if (t != null && t.IsTown && t.Settlement != null && t.Settlement.StringId == s.Capital) return false;
                // 14/12: just after a load Kingdom.Fiefs is still empty (the capitals the AI rulers chose at 06:40 were reset to
                // temporary ones at the 06:48 start): ask the town itself
                try { var st = TaleWorlds.CampaignSystem.Settlements.Settlement.Find(s.Capital); if (st != null && st.IsTown && st.MapFaction == k) return false; } catch { }
                if (k.Fiefs.Count == 0) return false;   // not known yet: keep the capital, the next check decides
            }
            string pick = "", why = "";
            try
            {
                var home = k.RulingClan == null ? null : k.RulingClan.HomeSettlement;
                if (home != null && home.IsTown && home.MapFaction == k) { pick = home.StringId; why = "the ruling clan's home town"; }
            }
            catch { }
            if (pick.Length == 0)
            {
                TaleWorlds.CampaignSystem.Settlements.Town best = null;
                foreach (var t in k.Fiefs) if (t != null && t.IsTown && (best == null || t.Prosperity > best.Prosperity)) best = t;
                if (best != null && best.Settlement != null) { pick = best.Settlement.StringId; why = "its most prosperous town"; }
            }
            if (pick == s.Capital) return false;
            var old = s.Capital;
            s.Capital = pick; s.CapitalWhy = pick.Length == 0 ? "no town left" : why; s.CapitalBy = "auto"; dirty = true;   // temporary until the ruler chooses
            Log.W("RealmCore: " + s.Name + " temporary capital " + (old.Length > 0 ? old + " -> " : "") + (pick.Length > 0 ? pick + " (" + why + "), until the ruler chooses" : "none (the kingdom holds no town)"));
            Pub("capital", s.Id, pick, old, s.CapitalWhy);
            return true;
        }

        static void FiefChanged(string settlement, string oldK, string newK)
        {
            if (string.IsNullOrEmpty(oldK)) return;
            KState s;
            if (ks.TryGetValue(oldK, out s) && s.Capital == settlement)
            {
                Pub("capitalLost", oldK, settlement, newK, "");
                Log.W("RealmCore: " + s.Name + " lost its capital " + settlement + (newK.Length > 0 ? " to " + newK : ""));
                reconcileSoon = true;
            }
        }

        // ============================================================ tick (AdminHost.Tick, server, game thread)
        public static void Tick()
        {
            if (!Battle.ServerMode) return;
            var r = GameRules.Active("realmCore");
            if (r == null) return;
            if (Campaign.Current == null) return;
            var now = DateTime.UtcNow;
            try
            {
                Hook();
                if (!loaded) { Load(); Reconcile("start"); nextReconcile = now.AddMinutes(10); }
                if (reconcileSoon || now >= nextReconcile) { reconcileSoon = false; nextReconcile = now.AddMinutes(10); Reconcile("check"); }
                double every = Math.Max(1, Math.Min(60, Mj.N(r, "saveMinutes", 5)));
                if (now >= nextSave && (dirty || (now - lastSaved).TotalMinutes >= 30)) { nextSave = now.AddMinutes(every); Save(); }
                if (eventsDirty && now >= nextEvents && Mj.B(r, "eventsFile", true)) { nextEvents = now.AddMinutes(1); eventsDirty = false; WriteEvents(); }
                if (now >= nextReport) { nextReport = now.AddMinutes(30); Report(); }
            }
            catch (Exception e) { Log.W("RealmCore tick: " + (e.InnerException ?? e).Message); }
        }

        static void WriteEvents()
        {
            var l = new List<object>();
            foreach (var e in recent)
                l.Add(new Dictionary<string, object> { { "t", e.Type }, { "day", Math.Round(e.Day, 2) }, { "at", e.At.ToString("HH:mm:ss", IC) }, { "a", e.A }, { "b", e.B }, { "c", e.C }, { "info", e.Info } });
            WriteAtomic(Path.Combine(StateDir, "realm-events.json"), Jw.Write(new Dictionary<string, object> { { "campaign", campaignId }, { "events", l } }));
        }

        static void Report()
        {
            var parts = counts.OrderByDescending(x => x.Value).Select(x => x.Key + " " + x.Value).ToArray();
            counts.Clear();
            var caps = string.Join(", ", ks.Values.Where(k => !k.Gone).Select(k => k.Name + ": " + (k.Capital.Length > 0 ? k.Capital : "-")).ToArray());
            Log.W("RealmCore: last 30 min events: " + (parts.Length > 0 ? string.Join(", ", parts) : "none") + (handlerErrors > 0 ? "; handler errors " + handlerErrors : "") + " | capitals: " + caps + " | ledger saved " + (lastSaved == DateTime.MinValue ? "never" : lastSaved.ToString("HH:mm", IC)));
            handlerErrors = 0;
        }
    }
}

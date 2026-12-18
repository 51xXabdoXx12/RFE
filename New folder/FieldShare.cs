// ============================================================================================================
//  FieldShare.cs (v1, 15/12/2026) — reinforcements by the troops each PC still has, like the game itself.
//
//  Ahmed (15/12): "the bigger army must keep spawning more, like the normal game — reinforcements that arrive
//  during the battle count too".
//  How Coop does it (read from Coop and the game, 15/12): at the start of a battle the server splits the battle size
//  (Coop mod-config battleSize, 500 here) between the sides and then between the PCs, by the troops each PC runs AT
//  THAT MOMENT. On each PC the game's own spawner then keeps that PC's side at its FIRST number for the whole battle
//  (MissionSpawnPhase.InitialSpawnedNumber: a wave comes when that many minus the living ones is big enough).
//  So when the troops of one PC are gone, its places stay empty; a PC with many troops left stays at its first number,
//  and troops that join later never raise anyone's number.
//  Live 15/12 aserai_castle_002: the attackers had 1159+ men (يوليوس alone 480) and the castle 974; after the AI lords
//  run on calma's PC died and عبد الغني left, the attackers had ~110 on the field and the castle 150–200.
//
//  What this does (Studio rule "fieldShare", المعارك, on by default):
//   - every player's game sends with its 10-second report, for the battle it is in: for each side, the troops it still
//     has there (waiting + alive on the field, its own and the AI it runs) and its current field number;
//   - the server adds up every PC of that battle and works out, like the game does for one PC:
//       side field = battle size x side troops left / all troops left   (the bigger side fields more)
//       PC field   = side field x PC troops left on that side / side troops left
//     and sends each PC its two numbers back;
//   - the PC sets its spawner's field number for each side to it (only the number of places — nobody is moved or
//     removed: if the number goes down, fewer come in the next wave; if it goes up, more come).
//  Nothing changes hands: each PC keeps running its own troops and the AI it was given.
//  Missing / old numbers, a PC that does not report, deployment, sally-outs, hideouts and tournaments: untouched.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class FieldShare
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------------ player's game
        static object spawnLogic, mission;
        static string key = "";
        static volatile int wantDef = -1, wantAtk = -1; static volatile string wantKey = ""; static DateTime wantAt = DateTime.MinValue;
        static int applied, lastDef = -1, lastAtk = -1;

        static object FindSpawnLogic(object m)
        {
            var bs = Traverse.Create(m).Property("MissionBehaviors").GetValue() as System.Collections.IEnumerable;
            if (bs != null) foreach (var b in bs) if (b != null && b.GetType().Name.IndexOf("BattleMissionAgentSpawnLogic", StringComparison.Ordinal) >= 0) return b;
            return null;
        }

        static string BattleKey(object m)
        {
            try
            {
                var scene = Convert.ToString(Traverse.Create(m).Property("SceneName").GetValue(), IC);
                var mp = TaleWorlds.CampaignSystem.Party.MobileParty.MainParty;
                var me = mp == null ? null : mp.MapEvent;
                if (me == null && mp != null && mp.Army != null && mp.Army.LeaderParty != null) me = mp.Army.LeaderParty.MapEvent;   // 16/12
                if (me == null) return "";
                var a = me.AttackerSide == null || me.AttackerSide.LeaderParty == null ? "" : Convert.ToString(me.AttackerSide.LeaderParty.Name, IC);
                var d = me.DefenderSide == null || me.DefenderSide.LeaderParty == null ? "" : Convert.ToString(me.DefenderSide.LeaderParty.Name, IC);
                if (me.IsSallyOut || me.IsHideoutBattle) return "";
                return scene + "|" + a + "|" + d;
            }
            catch { return ""; }
        }

        static object Phase(int side) { try { return Traverse.Create(spawnLogic).Property(side == 0 ? "DefenderActivePhase" : "AttackerActivePhase").GetValue(); } catch { return null; } }
        static int Active(int side)
        {
            try
            {
                var ctx = Traverse.Create(spawnLogic).Field("_battleSideSpawnContexts").GetValue() as Array;
                var c = ctx != null && ctx.Length > side ? ctx.GetValue(side) : null;
                return c == null ? 0 : Convert.ToInt32(Traverse.Create(c).Property("NumberOfActiveTroops").GetValue(), IC);
            }
            catch { return 0; }
        }
        static int PF(object ph, string f) { try { return ph == null ? 0 : Convert.ToInt32(Traverse.Create(ph).Field(f).GetValue(), IC); } catch { return 0; } }

        // called with the 10-second report (main thread): what this PC still has in its battle
        public static void ClientReport(Dictionary<string, object> d, string place)
        {
            try
            {
                if (GameRules.Off("fieldShare")) return;
                if (place == null || !place.StartsWith("mission Battle", StringComparison.Ordinal)) return;   // not during deployment
                var mt = Battle.FindType("TaleWorlds.MountAndBlade", "TaleWorlds.MountAndBlade.Mission");
                var m = mt == null ? null : Traverse.Create(mt).Property("Current").GetValue();
                if (m == null) return;
                if (!ReferenceEquals(m, mission)) { mission = m; spawnLogic = FindSpawnLogic(m); key = ""; lastDef = lastAtk = -1; }
                if (key.Length == 0) key = BattleKey(m);          // 16/12: the battle may not be on the party yet at the first report: try again
                if (spawnLogic == null) spawnLogic = FindSpawnLogic(m);
                if (spawnLogic == null || key.Length == 0) return;
                var f = new Dictionary<string, object>();
                f["key"] = key;
                for (int s = 0; s < 2; s++)
                {
                    var ph = Phase(s);
                    int left = PF(ph, "RemainingSpawnNumber") + Active(s);
                    f[s == 0 ? "dLeft" : "aLeft"] = left;
                    f[s == 0 ? "dField" : "aField"] = PF(ph, "InitialSpawnedNumber");
                }
                try
                {
                    var tot = Traverse.Create(spawnLogic).Field("_numberOfTroopsInTotal").GetValue() as int[];
                    if (tot != null && tot.Length >= 2) { f["dTotal"] = tot[0]; f["aTotal"] = tot[1]; }
                }
                catch { }
                d["field"] = f;
            }
            catch { }
        }

        // the server's answer (any thread)
        public static void TakeAnswer(Dictionary<string, object> ans)
        {
            try
            {
                var f = Mj.D(ans, "field"); if (f == null) return;
                wantKey = Mj.S(f, "key", ""); wantDef = (int)Mj.N(f, "def", -1); wantAtk = (int)Mj.N(f, "atk", -1); wantAt = DateTime.UtcNow;
            }
            catch { }
        }

        // every frame on the player's game (main thread): set the field numbers the server worked out
        static DateTime nextApply = DateTime.MinValue;
        public static void ClientTick(string place)
        {
            try
            {
                var now0 = DateTime.UtcNow; if (now0 < nextApply) return; nextApply = now0.AddSeconds(1);
                if (wantKey.Length == 0 || spawnLogic == null || wantKey != key) return;
                if ((DateTime.UtcNow - wantAt).TotalSeconds > 25) return;                       // old answer: leave it
                if (place == null || !place.StartsWith("mission Battle", StringComparison.Ordinal)) return;
                if (GameRules.Off("fieldShare")) return;
                for (int s = 0; s < 2; s++)
                {
                    int want = s == 0 ? wantDef : wantAtk;
                    if (want < 0) continue;
                    var ph = Phase(s); if (ph == null) continue;
                    int left = PF(ph, "RemainingSpawnNumber") + Active(s);
                    if (left <= 0) { if (s == 0) lastDef = want; else lastAtk = want; continue; }
                    int cur = PF(ph, "InitialSpawnedNumber");
                    int n = Math.Max(1, Math.Min(want, left));
                    if (n != cur) { Traverse.Create(ph).Field("InitialSpawnedNumber").SetValue(n); applied++; }
                    if (s == 0) lastDef = want; else lastAtk = want;
                }
            }
            catch { }
        }
        public static string ClientStatus() { return applied > 0 ? "fieldShare: " + applied + " change(s), now def " + lastDef + " / atk " + lastAtk : ""; }

        // ------------------------------------------------------------------ server
        sealed class Pc { public int DLeft, ALeft, DField, AField, DTotal, ATotal; public DateTime At; public string Name; }
        static readonly Dictionary<string, Dictionary<string, Pc>> battles = new Dictionary<string, Dictionary<string, Pc>>();
        static readonly object gate = new object();
        static int battleSize = -1; static DateTime sizeRead = DateTime.MinValue;
        static readonly Dictionary<string, DateTime> logged = new Dictionary<string, DateTime>();

        public static int BattleSize()
        {
            if (battleSize > 0 && (DateTime.UtcNow - sizeRead).TotalMinutes < 5) return battleSize;
            sizeRead = DateTime.UtcNow;
            try
            {
                var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "CoopData", "mod-config.json");
                if (File.Exists(f))
                {
                    // the file has // comments (Coop's own format): read the one number
                    var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(f), "\"battleSize\"\\s*:\\s*(\\d+)");
                    int v; if (m.Success && int.TryParse(m.Groups[1].Value, out v) && v >= 100 && v <= 2000) battleSize = v;
                }
            }
            catch { }
            return battleSize;
        }

        // from GatewayPerf: add this PC's numbers, answer with its field numbers
        public static void ServerTake(string cid, Dictionary<string, object> body, Dictionary<string, object> answer)
        {
            try
            {
                if (GameRules.Off("fieldShare")) return;
                var f = Mj.D(body, "field"); if (f == null) return;
                var k = Mj.S(f, "key", ""); if (k.Length == 0 || k.Length > 200) return;
                var me = new Pc { DLeft = (int)Mj.N(f, "dLeft", 0), ALeft = (int)Mj.N(f, "aLeft", 0), DField = (int)Mj.N(f, "dField", 0), AField = (int)Mj.N(f, "aField", 0), DTotal = (int)Mj.N(f, "dTotal", 0), ATotal = (int)Mj.N(f, "aTotal", 0), At = DateTime.UtcNow, Name = AdminHost.NameOf(cid) };
                Dictionary<string, Pc> pcs;
                int dTot = 0, aTot = 0, fieldNow = 0, n = 0, dIni = 0, aIni = 0;
                lock (gate)
                {
                    if (!battles.TryGetValue(k, out pcs)) battles[k] = pcs = new Dictionary<string, Pc>();
                    pcs[cid] = me;
                    var now = DateTime.UtcNow;
                    var old = new List<string>(); foreach (var kv in pcs) if ((now - kv.Value.At).TotalSeconds > 30) old.Add(kv.Key);
                    foreach (var o in old) pcs.Remove(o);
                    foreach (var p in pcs.Values) { dTot += Math.Max(0, p.DLeft); aTot += Math.Max(0, p.ALeft); fieldNow += p.DField + p.AField; n++; dIni = Math.Max(dIni, p.DTotal); aIni = Math.Max(aIni, p.ATotal); }
                    if (battles.Count > 60) { var gone = new List<string>(); foreach (var kv in battles) if (kv.Value.Count == 0) gone.Add(kv.Key); foreach (var g in gone) battles.Remove(g); }
                }
                if (dTot + aTot <= 0) return;
                int size = BattleSize(); if (size <= 0) size = Math.Max(200, fieldNow);
                // 16/12: a side that no reporting PC runs (its troops are on a game that does not report, e.g. a hung one):
                // its troops left are not known, so count it at its full starting number (the reporting side never gets
                // more than its fair part). Live 15/12 aserai_town_h: the defenders (2968) ran on a silent PC and the
                // attackers' PCs were given the whole 500.
                double dCount = dTot, aCount = aTot;
                if (dTot == 0 && dIni > 0) dCount = dIni;
                if (aTot == 0 && aIni > 0) aCount = aIni;
                // the game's own split: each side by the troops it has left, never more than it has
                double dSide = size * dCount / (dCount + aCount), aSide = size - dSide;
                if (dSide > dCount) { aSide += dSide - dCount; dSide = dCount; }
                if (aSide > aCount) { dSide = Math.Min(dCount, dSide + aSide - aCount); aSide = aCount; }
                int myD = dTot > 0 && me.DLeft > 0 ? Math.Max(1, (int)Math.Round(dSide * me.DLeft / dTot)) : 0;
                int myA = aTot > 0 && me.ALeft > 0 ? Math.Max(1, (int)Math.Round(aSide * me.ALeft / aTot)) : 0;
                var r = new Dictionary<string, object>(); r["key"] = k; r["def"] = myD; r["atk"] = myA;
                answer["field"] = r;
                // one line a minute per battle and PC, so it can be checked from the server
                var lk = k + "|" + cid; DateTime t;
                lock (gate) { if (logged.TryGetValue(lk, out t) && (DateTime.UtcNow - t).TotalSeconds < 60) return; logged[lk] = DateTime.UtcNow; if (logged.Count > 400) logged.Clear(); }
                Log.W("FieldShare[" + me.Name + "] " + k.Split('|')[0] + ": troops left def " + dTot + " / atk " + aTot + " (" + n + " PC(s), battle size " + size + ") -> side field def " + (int)Math.Round(dSide) + " / atk " + (int)Math.Round(aSide)
                      + " | this PC has def " + me.DLeft + " / atk " + me.ALeft + ", field " + me.DField + "/" + me.AField + " -> " + myD + "/" + myA);
            }
            catch (Exception e) { Log.W("FieldShare: " + (e.InnerException ?? e).Message); }
        }
    }
}

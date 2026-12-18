// ============================================================================================================
//  SallySmart.cs (v1, 17/12/2026) — server: a besieged town or castle rides out only when it makes sense.
//
//  Why (16-17/12): Bannerlord lets a garrison ride out (sally-out) every game hour while it is stronger than the
//  besiegers. With our big garrisons (Garrisons: towns 1500, castles 700) that happened again and again against the
//  same players: Tyal (1502 men against 379, 11 minutes, ended on one man out of reach), Kaysar (700, then the siege
//  lifted with nobody winning), 17 sally-outs on 16/12 alone — long, heavy battles. Ahmed: "riding out is good, but not
//  in every case; and when it rides out it must have a real plan".
//
//  What it does (prefix on SallyOutsCampaignBehavior.CheckForSettlementSallyOut, the game's hourly decision):
//  - the defenders ride out only when their strength (garrison + every defending party inside, the game's own
//    EstimatedStrength) is at least "ratio" times the besiegers' (default 2.5; Bannerlord's own bar is lower);
//  - once a fief rode out, it waits "cooldownHours" game hours before it may again (default 24): one decisive sortie,
//    not a sortie every hour;
//  - everything else is the game's own decision (it still needs its own reasons to ride out).
//  In the battle itself the sortie is a field battle: the field battle AI (Tactics + BattleAi "expert") picks its plan
//  by the strength of each side, as for any army.
//  Studio rule "sallySmart" (المعارك): ratio, cooldownHours. Off -> Bannerlord's rule.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Aurelion.Core
{
    public static class SallySmart
    {
        public const string Version = "1";
        static bool patched;
        static readonly Dictionary<string, double> lastSally = new Dictionary<string, double>(StringComparer.Ordinal);   // fief -> game hour
        static int blockedRatio, blockedCooldown, allowed;
        static DateTime nextReport = DateTime.MinValue;

        public static void ServerPatch()
        {
            if (patched) return; patched = true;
            try
            {
                var t = AccessTools.TypeByName("TaleWorlds.CampaignSystem.CampaignBehaviors.SallyOutsCampaignBehavior");
                var m = t == null ? null : AccessTools.Method(t, "CheckForSettlementSallyOut");
                if (m == null) { Log.W("SallySmart v" + Version + ": the game's sally-out decision not found — Bannerlord's rule stays"); return; }
                var h = new Harmony("aurelion.sallysmart");
                h.Patch(m, new HarmonyMethod(typeof(SallySmart).GetMethod("Pre")), new HarmonyMethod(typeof(SallySmart).GetMethod("Post")));
                Log.W("SallySmart v" + Version + ": on (garrisons ride out only when clearly stronger, then wait before the next sortie)");
            }
            catch (Exception e) { Log.W("SallySmart patch: " + (e.InnerException ?? e).Message); }
        }

        public static bool Pre(Settlement settlement, out bool __state)
        {
            __state = false;
            try
            {
                var r = GameRules.Active("sallySmart");
                if (r == null || settlement == null || settlement.SiegeEvent == null) return true;
                bool already = settlement.Party != null && settlement.Party.MapEvent != null;
                __state = !already;   // the postfix looks whether a sortie started from this call
                double now = CampaignTime.Now.ToHours;
                double cd = Math.Max(0, Math.Min(240, Mj.N(r, "cooldownHours", 24)));
                double last;
                if (lastSally.TryGetValue(settlement.StringId, out last) && now - last < cd) { blockedCooldown++; __state = false; Report(); return false; }
                float def = 0, att = 0;
                foreach (var p in settlement.Parties)
                    if (p != null && p.Party != null && p.MapFaction == settlement.MapFaction) def += p.Party.EstimatedStrength;
                foreach (var mp in MobileParty.All)
                    if (mp != null && mp.BesiegedSettlement == settlement && mp.Party != null) att += mp.Party.EstimatedStrength;
                double ratio = Math.Max(1, Math.Min(10, Mj.N(r, "ratio", 2.5)));
                if (att > 0 && def < att * ratio) { blockedRatio++; __state = false; Report(); return false; }
                return true;
            }
            catch { __state = false; return true; }
        }

        public static void Post(Settlement settlement, bool __state)
        {
            try
            {
                if (!__state || settlement == null || settlement.Party == null) return;
                var me = settlement.Party.MapEvent;
                if (me == null || !me.IsSallyOut) return;
                lastSally[settlement.StringId] = CampaignTime.Now.ToHours;
                allowed++;
                Log.W("SallySmart: " + settlement.Name + " rides out (next sortie possible in " + Mj.N(GameRules.Active("sallySmart"), "cooldownHours", 24).ToString("0", CultureInfo.InvariantCulture) + " game hours)");
            }
            catch { }
        }

        static void Report()
        {
            if (DateTime.UtcNow < nextReport) return;
            nextReport = DateTime.UtcNow.AddMinutes(30);
            Log.W("SallySmart: last 30 min: sorties " + allowed + ", held back as not strong enough " + blockedRatio + ", held back by the wait " + blockedCooldown);
            allowed = blockedRatio = blockedCooldown = 0;
        }
    }
}

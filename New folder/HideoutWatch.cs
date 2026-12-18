// =====================================================================================================================
//  system/HideoutWatch.cs  v1 (13/12/2026) — server only, logging only (changes nothing in the game).
//  Ahmed 13/12: "a player who loses inside a bandit hideout loses EVERYTHING when he comes out, not only the troops
//  that went in". Before changing how a hideout defeat works we need the facts of each case: this writes to
//  aurelion.log, for every hideout battle of a real player: his troops and prisoners when it started, the result,
//  and his troops / prisoners / gold 5 seconds after it ended (and whether he was taken prisoner).
//  Lines: "Hideout[player]: start ..." / "Hideout[player]: end ... lost N troops (of M), prisoner yes/no".
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;

namespace Aurelion.Core
{
    public static class HideoutWatch
    {
        public const string Version = "1";
        class Snap { public string Party, Who, Place; public int Men, Wounded, Prisoners, Gold; public DateTime EndAt = DateTime.MaxValue; public string Result = ""; }
        static readonly Dictionary<string, Snap> snaps = new Dictionary<string, Snap>(StringComparer.Ordinal);
        static bool hooked;

        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            if (!hooked)
            {
                hooked = true;
                try
                {
                    CampaignEvents.MapEventStarted.AddNonSerializedListener(typeof(HideoutWatch), Started);
                    CampaignEvents.MapEventEnded.AddNonSerializedListener(typeof(HideoutWatch), Ended);
                    Log.W("HideoutWatch v" + Version + ": watching players' hideout battles");
                }
                catch (Exception e) { Log.W("HideoutWatch: " + e.Message); }
            }
            if (snaps.Count == 0) return;
            var now = DateTime.UtcNow;
            foreach (var kv in snaps.ToList())
            {
                var s = kv.Value; if (now < s.EndAt) continue;
                snaps.Remove(kv.Key);
                var mp = MobileParty.All.FirstOrDefault(x => x != null && x.StringId == s.Party);
                if (mp == null) { Log.W("Hideout[" + s.Who + "]: end at " + s.Place + " (" + s.Result + "): his party is GONE (had " + s.Men + " men, " + s.Prisoners + " prisoners)"); continue; }
                var h = mp.LeaderHero;
                int men = mp.MemberRoster.TotalManCount, pr = mp.PrisonRoster.TotalManCount;
                bool prisoner = h != null && h.IsPrisoner;
                Log.W("Hideout[" + s.Who + "]: end at " + s.Place + " (" + s.Result + "): men " + s.Men + " -> " + men + " (lost " + Math.Max(0, s.Men - men) + "), wounded " + s.Wounded + " -> " + mp.MemberRoster.TotalWounded
                    + ", prisoners " + s.Prisoners + " -> " + pr + ", gold " + s.Gold + " -> " + (h == null ? 0 : h.Gold) + ", taken prisoner " + (prisoner ? "YES" : "no"));
            }
        }

        static MobileParty PlayerParty(MapEvent me)
        {
            try
            {
                foreach (var p in me.InvolvedParties)
                {
                    var mp = p == null ? null : p.MobileParty;
                    if (mp != null && mp.LeaderHero != null && GameRules.IsPlayer(mp.LeaderHero)) return mp;
                }
            }
            catch { }
            return null;
        }

        static void Started(MapEvent me, PartyBase a, PartyBase d)
        {
            try
            {
                if (me == null || !me.IsHideoutBattle) return;
                var mp = PlayerParty(me); if (mp == null) return;
                var s = new Snap { Party = mp.StringId, Who = mp.LeaderHero.Name.ToString(), Place = me.MapEventSettlement == null ? "?" : me.MapEventSettlement.Name.ToString(),
                    Men = mp.MemberRoster.TotalManCount, Wounded = mp.MemberRoster.TotalWounded, Prisoners = mp.PrisonRoster.TotalManCount, Gold = mp.LeaderHero.Gold };
                snaps[System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(me).ToString()] = s;
                Log.W("Hideout[" + s.Who + "]: start at " + s.Place + ": " + s.Men + " men (" + s.Wounded + " wounded), " + s.Prisoners + " prisoners, gold " + s.Gold);
            }
            catch (Exception e) { Log.W("HideoutWatch start: " + e.Message); }
        }

        static void Ended(MapEvent me)
        {
            try
            {
                if (me == null || !me.IsHideoutBattle) return;
                Snap s; if (!snaps.TryGetValue(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(me).ToString(), out s)) return;
                var mp = PlayerParty(me);
                string side = "?";
                try { side = mp == null ? "?" : (mp.MapEventSide != null && me.WinningSide == mp.MapEventSide.MissionSide ? "won" : "lost"); } catch { }
                s.Result = side + ", winner " + me.WinningSide;
                s.EndAt = DateTime.UtcNow.AddSeconds(5);
            }
            catch (Exception e) { Log.W("HideoutWatch end: " + e.Message); }
        }
    }
}

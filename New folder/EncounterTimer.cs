// =====================================================================================================================
//  system/EncounterTimer.cs  v1 (16/12/2026) — Ahmed 16/12: "a player who catches a party (or is caught) must not keep it
//  frozen in the menu while his armies gather or a castle falls. 30 seconds to choose — attack, surrender, leave — and when
//  the time is up the battle starts by itself. Not during a siege while the engines shoot: only when it is a real battle."
//  Players' games only. Studio rule "encounterTimer" (المعارك): seconds (30), conversations (on).
//
//  The clock runs only while ALL of this is true:
//    - this player's own party is IN a battle on the map (MainParty.MapEvent: not over, no winner yet, not a village raid,
//      not a hideout), and he is not a member of somebody else's army (the army's leader decides for it);
//    - he stands in the battle's decision menu: "encounter" (attack / send troops / surrender / leave), "army_encounter" or
//      the siege menu once the assault / sally battle exists. A siege where the engines are still shooting (no battle yet)
//      has NO clock;
//    - or (conversations) he is talking to the leader of a HOSTILE party he met on the map (Coop holds that party still
//      while they talk): the same clock; when it runs out the talk is closed and the encounter menu follows.
//  Messages in the middle of the screen at the start, 20, 10 and 5 seconds. At 0 the menu's own option is pressed, the
//  same as a click: "attack" (lead the assault in a siege), and when that is not possible (his hero is wounded ...) "send
//  troops". Leaving / surrendering stay his choice until the last second. A new battle or another menu starts a new clock.
//  v2 (18/12, Ahmed: "when I stand talking with an enemy to negotiate, it keeps counting and pulls us into battles we
//    don't want"): a conversation with the other side PAUSES the clock (no countdown, no forced end) for up to
//    talkSeconds (180). When the talk ends, the decision menu gets a FULL new clock. Only a talk longer than talkSeconds
//    (holding the other party still) starts the normal clock, and at its end the talk is closed as before.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;

namespace Aurelion.Core
{
    public static class EncounterTimer
    {
        public const string Version = "2";
        static object keyNow; static DateTime start; static int lastWarn = int.MaxValue; static bool fired; static int errors;
        static DateTime talkSince = DateTime.MinValue; static bool talkCounting, wasTalk;
        static readonly string[] BattleMenus = { "encounter", "army_encounter", "menu_siege_strategies" };
        static readonly string[] Press = { "attack", "army_attack_army", "menu_siege_strategies_lead_assault", "str_order_attack", "menu_siege_strategies_order_troops" };

        static string T(string k, params object[] a) { return RealmText.Get(k, RealmText.Arabic, a); }

        public static void Tick(string place)
        {
            if (Battle.ServerMode || errors > 20) return;
            try
            {
                var r = GameRules.Active("encounterTimer");
                if (r == null || place == null || !place.StartsWith("MapState", StringComparison.Ordinal)) { Reset(null); return; }
                int secs = (int)Math.Max(10, Math.Min(300, Mj.N(r, "seconds", 30)));
                var c = Campaign.Current; var mp = MobileParty.MainParty;
                if (c == null || mp == null) { Reset(null); return; }
                if (mp.Army != null && mp.Army.LeaderParty != mp) { Reset(null); return; }   // a member: the army's leader decides
                object key = null; bool talk = false;
                var me = mp.MapEvent;
                var mc = c.CurrentMenuContext;
                string menu = mc == null || mc.GameMenu == null ? "" : (mc.GameMenu.StringId ?? "");
                if (me != null && !me.IsFinalized && !me.HasWinner && !me.IsRaid && !me.IsHideoutBattle && Array.IndexOf(BattleMenus, menu) >= 0) key = me;
                else if (Mj.B(r, "conversations", true) && c.ConversationManager != null && c.ConversationManager.IsConversationInProgress)
                {
                    MobileParty other = null; try { other = PlayerEncounter.EncounteredMobileParty; } catch { }
                    if (other != null && other != mp && other.MapFaction != null && mp.MapFaction != null && FactionManager.IsAtWarAgainstFaction(other.MapFaction, mp.MapFaction))
                    { key = other; talk = true; }
                }
                // after a talk with an enemy the encounter menu of the same meeting keeps the same clock
                if (key == null) { Reset(null); talkSince = DateTime.MinValue; wasTalk = false; return; }
                // v2: a talk pauses the clock (up to talkSeconds); after the talk the menu gets a full new clock
                if (talk)
                {
                    if (talkSince == DateTime.MinValue) { talkSince = DateTime.UtcNow; talkCounting = false; }
                    wasTalk = true;
                    double talkMax = Math.Max(30, Math.Min(900, Mj.N(r, "talkSeconds", 180)));
                    if ((DateTime.UtcNow - talkSince).TotalSeconds < talkMax) { keyNow = key; start = DateTime.UtcNow; lastWarn = int.MaxValue; fired = false; return; }
                    if (!talkCounting) { talkCounting = true; keyNow = key; start = DateTime.UtcNow; lastWarn = int.MaxValue; fired = false; Center(T("enc.start", secs), 4000); return; }
                }
                else if (wasTalk)
                {
                    wasTalk = false; talkSince = DateTime.MinValue; talkCounting = false;
                    keyNow = key; start = DateTime.UtcNow; lastWarn = int.MaxValue; fired = false;   // full clock after the talk
                    Center(T("enc.start", secs), 4000);
                    return;
                }
                if (keyNow == null || (!ReferenceEquals(key, keyNow) && !(keyNow is MobileParty && me != null && SameMeeting(me, (MobileParty)keyNow))))
                {
                    keyNow = key; start = DateTime.UtcNow; lastWarn = int.MaxValue; fired = false;
                    Center(T("enc.start", secs), 4000);
                    return;
                }
                if (!ReferenceEquals(key, keyNow)) keyNow = key;   // talk -> menu of the same meeting: the clock goes on
                int left = secs - (int)(DateTime.UtcNow - start).TotalSeconds;
                foreach (var w in new[] { 20, 10, 5 })
                    if (left <= w && lastWarn > w && left > 0) { lastWarn = w; Center(T("enc.left", w), 2000); }
                if (left > 0 || fired) return;
                fired = true;
                if (talk)
                {
                    try { c.ConversationManager.EndConversation(); Log.W("EncounterTimer: the talk with an enemy ran out of time (" + secs + " s) and was closed"); } catch (Exception e) { Log.W("EncounterTimer: closing the talk: " + e.Message); }
                    fired = false; wasTalk = false; talkSince = DateTime.MinValue; talkCounting = false;
                    start = DateTime.UtcNow.AddSeconds(-secs);   // a talk held past talkSeconds + the clock: the menu that follows is pressed at once
                    return;
                }
                if (!PressBattle(mc)) { Log.W("EncounterTimer: time is up in menu " + menu + " but no battle option is open (wounded / no troops?)"); Center(T("enc.cannot"), 4000); }
            }
            catch (Exception e) { if (++errors <= 5) Log.W("EncounterTimer: " + (e.InnerException ?? e).Message); }
        }
        static bool SameMeeting(MapEvent me, MobileParty other)
        {
            try { return me.InvolvedParties.Any(p => p != null && p.MobileParty == other); } catch { return false; }
        }
        static void Reset(object k) { keyNow = k; fired = false; lastWarn = int.MaxValue; }

        // the menu's own option, the same as the player's click
        static bool PressBattle(TaleWorlds.CampaignSystem.GameState.MenuContext mc)
        {
            if (mc == null || mc.GameMenu == null) return false;
            var opts = mc.GameMenu.MenuOptions.ToList();
            foreach (var id in Press)
            {
                int i = opts.FindIndex(o => o != null && o.IdString == id);
                if (i < 0) continue;
                bool ok = false;
                try { ok = opts[i].GetConditionsHold(TaleWorlds.Core.Game.Current, mc) && opts[i].IsEnabled; } catch { }
                if (!ok) continue;
                Center(T("enc.go"), 2500);
                Log.W("EncounterTimer: time is up in " + mc.GameMenu.StringId + " -> " + id);
                mc.InvokeConsequence(i);
                return true;
            }
            return false;
        }
        static void Center(string text, int ms)
        {
            try { TaleWorlds.Core.MBInformationManager.AddQuickInformation(new TaleWorlds.Localization.TextObject(text, null), ms, null, null, ""); } catch { }
            try { TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(text, TaleWorlds.Library.Color.FromUint(0xFFF7D774u))); } catch { }
        }
    }
}

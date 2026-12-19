// ============================================================================================================
//  PartyHold.cs (v1, 09/12/2026) — the party screen no longer throws away what the player was doing.
//
//  Why: campaign time keeps running while a player has his party screen open (it is a multiplayer world). The
//  server keeps sending changes to that player's troops: xp, wounded healing, a troop count, "remove the empty
//  rows". Coop (PartyScreenRosterRefresher) tries to merge each one into the edits the player has not confirmed
//  yet; when it cannot (example: he upgraded all his recruits and xp for recruits arrives) it RESETS the screen,
//  his edits are gone ("Party updated. Pending changes reset."), and "remove empty rows" rebuilds the whole list.
//  Players saw: "I move or upgrade troops and the screen starts again".
//
//  What this does (players' games only): while a party screen is open, the server's changes to the rosters that
//  screen shows are held in order instead of being merged. The moment the screen closes (Done or Cancel; both
//  first put the rosters back as they were when the screen opened) they are applied in the same order, so the
//  player's game ends exactly where the server is. This is safe because on Done Coop sends the server only what
//  the player changed (now minus screen-open), and the server applies that to its own current rosters.
//  Rare cost: if troops really left the party while the screen was open, the server may answer "reopen the party
//  screen and try again" (Coop's own check) instead of applying edits that no longer fit.
//  Safety: a screen open over 5 minutes -> the held changes go through Coop's normal merge and holding stops for
//  that screen. A new change arriving after the screen closed applies the held ones first (order kept).
//  Studio rule "partyHold" (العالم): switched off there -> Coop's normal behaviour.
//  Counted and sent with the player's report every 10 s while there is something: the server's aurelion.log
//  gets "Party screen[name]: ...", including any reset Coop still did.
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Roster;

namespace Aurelion.Core
{
    public static class PartyHold
    {
        public const string Version = "2";
        const double MaxHoldSeconds = 300;

        class Held { public TroopRoster Roster; public CharacterObject Character; public Action<TroopRoster, CharacterObject> Apply; public bool ZeroCounts; }
        static readonly List<Held> queue = new List<Held>();
        static object holdLogic;            // the open screen's PartyScreenLogic the queue belongs to
        static object holdRefresher;        // Coop's refresher instance (for the 5-minute fallback)
        static DateTime heldSince;
        static bool expired;                // this screen passed 5 minutes: no more holding until it closes
        [ThreadStatic] static bool bypass;

        static MethodInfo mTryApply, mTryZero, mAllow, mRevoke, mLastState;
        static PropertyInfo pGameStateManager, pPartyLogic;
        static FieldInfo fMember, fPrisoner;
        static PropertyInfo pLeftOwner, pRightOwner;

        // counters for the report
        static int screens, heldTotal, appliedAtClose, viaCoop, coopResets, flushErrors;
        static double longestHold;
        public static string Report;

        public static int TryPatch(Harmony h)
        {
            try
            {
                var rt = Battle.FindType("GameInterface", "GameInterface.Services.Party.PartyScreenRosterRefresher");
                if (rt == null) return 0;
                foreach (var m in rt.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var ps = m.GetParameters();
                    if (m.Name == "TryApply" && m.ReturnType == typeof(bool) && ps.Length == 3 && ps[0].ParameterType == typeof(TroopRoster) && ps[1].ParameterType == typeof(CharacterObject)) mTryApply = m;
                    if (m.Name == "TryRemoveZeroCounts" && m.ReturnType == typeof(bool) && ps.Length == 1 && ps[0].ParameterType == typeof(TroopRoster)) mTryZero = m;
                }
                var notify = AccessTools.Method(rt, "NotifyPendingChangesReset");
                var at = Battle.FindType("Common", "Common.Util.AllowedThread");
                mAllow = at == null ? null : at.GetMethod("AllowThisThread", BindingFlags.Static | BindingFlags.Public);
                mRevoke = at == null ? null : at.GetMethod("RevokeThisThread", BindingFlags.Static | BindingFlags.Public);
                if (mTryApply == null || mTryZero == null || mAllow == null || mRevoke == null)
                {
                    Log.W("PartyHold: Coop's party screen code changed shape (TryApply " + (mTryApply != null) + ", TryRemoveZeroCounts " + (mTryZero != null) + ", AllowedThread " + (mAllow != null) + "), OFF");
                    return -1;
                }
                var st = BindingFlags.Static | BindingFlags.Public;
                h.Patch(mTryApply, new HarmonyMethod(typeof(PartyHold).GetMethod("ApplyPre", st)) { priority = Priority.First });
                h.Patch(mTryZero, new HarmonyMethod(typeof(PartyHold).GetMethod("ZeroPre", st)) { priority = Priority.First });
                if (notify != null) h.Patch(notify, new HarmonyMethod(typeof(PartyHold).GetMethod("NotifyPre", st)));
                Log.W("PartyHold v" + Version + ": on (server changes to an open party screen wait until it closes" + (notify == null ? "; Coop's reset message not found, not counted" : "") + ")");
                return 1;
            }
            catch (Exception e) { Log.W("PartyHold setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        static bool On()
        {
            return !GameRules.Server && !GameRules.Off("partyHold");
        }

        // Coop: one server change to one troop of a roster
        public static bool ApplyPre(object __instance, TroopRoster __0, CharacterObject __1, Action<TroopRoster, CharacterObject> __2, ref bool __result)
        {
            if (bypass) return true;
            try
            {
                bool known; var logic = OpenLogic(out known);
                if (!known) return true; // do not flush held changes into a screen whose state is unknown
                FlushIfClosed(logic);
                if (!On()) return true;
                if (logic == null || __0 == null || __1 == null || __2 == null || !OnScreen(logic, __0)) return true;
                if (!Hold(logic, __instance)) return true;
                queue.Add(new Held { Roster = __0, Character = __1, Apply = __2 });
                heldTotal++;
                __result = true;
                return false;
            }
            catch (Exception e) { Log.W("PartyHold apply: " + e.Message); return true; }
        }

        // Coop: "remove the empty rows" of a roster
        public static bool ZeroPre(object __instance, TroopRoster __0, ref bool __result)
        {
            if (bypass) return true;
            try
            {
                bool known; var logic = OpenLogic(out known);
                if (!known) return true; // do not flush held changes into a screen whose state is unknown
                FlushIfClosed(logic);
                if (!On()) return true;
                if (logic == null || __0 == null || !OnScreen(logic, __0)) return true;
                if (!Hold(logic, __instance)) return true;
                queue.Add(new Held { Roster = __0, ZeroCounts = true });
                heldTotal++;
                __result = true;
                return false;
            }
            catch (Exception e) { Log.W("PartyHold zero counts: " + e.Message); return true; }
        }

        // Coop is about to throw the player's edits away: counted (should stay 0 while holding works)
        public static void NotifyPre() { coopResets++; }

        // true = hold this change; false = let Coop handle it (holding stopped for this screen)
        static bool Hold(object logic, object refresher)
        {
            var now = DateTime.UtcNow;
            if (!ReferenceEquals(logic, holdLogic))
            {
                holdLogic = logic; heldSince = now; expired = false; screens++;
                // v2 (13/12): the loot / prisoners / ransom screens after a battle have troops on the LEFT side (the battle's
                // spoils, filled by the server). Holding changes there made the "now minus screen-open" difference wrong, so
                // players got other troops and lost some of theirs. Those screens are never held now: only the normal
                // party screen (nothing on the left when it opens) is.
                if (LeftHasTroops(logic)) { expired = true; lootScreens++; }
            }
            if (refresher != null) holdRefresher = refresher;
            if (expired) return false;
            if ((now - heldSince).TotalSeconds > MaxHoldSeconds)
            {
                expired = true;
                FlushThroughCoop();
                return false;
            }
            return true;
        }

        // every frame (Battle.ClientTick): the screen closed -> apply what was held
        public static void Tick()
        {
            if (mAllow == null) return;   // not set up (server, or Coop's code not loaded yet)
            if (queue.Count > 0 || holdLogic != null)
                try { bool known; var logic = OpenLogic(out known); if (known) FlushIfClosed(logic); } catch (Exception e) { Log.W("PartyHold tick: " + e.Message); }
            MakeReport();
        }

        static void FlushIfClosed(object logic)
        {
            if (holdLogic == null) return;
            if (logic != null && ReferenceEquals(logic, holdLogic) && On()) return;   // still open (and still wanted)
            var secs = (DateTime.UtcNow - heldSince).TotalSeconds;
            if (secs > longestHold) longestHold = secs;
            if (logic != null && ReferenceEquals(logic, holdLogic)) FlushThroughCoop();   // rule switched off while open
            else FlushDirect();
            holdLogic = null; holdRefresher = null; expired = false;
        }

        // screen closed: the rosters are back to the screen-open state -> replay the server's changes in order
        static void FlushDirect()
        {
            if (queue.Count == 0) return;
            // Keep the queue if Coop refuses to grant the required thread access.
            mAllow.Invoke(null, null);
            var items = queue.ToArray(); queue.Clear();
            try
            {
                foreach (var it in items)
                {
                    try
                    {
                        if (it.ZeroCounts) RemoveEmpty(it.Roster);
                        else it.Apply(it.Roster, it.Character);
                        appliedAtClose++;
                    }
                    catch (Exception e) { flushErrors++; if (flushErrors <= 5) Log.W("PartyHold: a held change failed to apply: " + (e.InnerException ?? e).Message); }
                }
            }
            finally { mRevoke.Invoke(null, null); }
        }

        // screen still open (5 minutes passed, or the rule was switched off): Coop's own merge, in order
        static void FlushThroughCoop()
        {
            if (queue.Count == 0) return;
            var rf = holdRefresher;
            // Keep the queue if Coop refuses to grant the required thread access.
            mAllow.Invoke(null, null);
            var items = queue.ToArray(); queue.Clear();
            bypass = true;
            try
            {
                foreach (var it in items)
                {
                    try
                    {
                        bool done = false;
                        if (rf != null)
                            done = it.ZeroCounts ? (bool)mTryZero.Invoke(rf, new object[] { it.Roster }) : (bool)mTryApply.Invoke(rf, new object[] { it.Roster, it.Character, it.Apply });
                        if (!done)
                        {
                            if (it.ZeroCounts) RemoveEmpty(it.Roster);
                            else it.Apply(it.Roster, it.Character);
                        }
                        viaCoop++;
                    }
                    catch (Exception e) { flushErrors++; if (flushErrors <= 5) Log.W("PartyHold: a held change failed through Coop: " + (e.InnerException ?? e).Message); }
                }
            }
            finally { bypass = false; mRevoke.Invoke(null, null); }
        }

        static MethodInfo mInitCache;
        static void RemoveEmpty(TroopRoster r)
        {
            r.RemoveZeroCounts();
            if (mInitCache == null) mInitCache = AccessTools.Method(typeof(TroopRoster), "InitializeCachedData");
            if (mInitCache != null) mInitCache.Invoke(r, null);
        }

        static void MakeReport()
        {
            if (Report != null) return;
            if (holdLogic != null) return;   // report after the screen closed
            if (screens == 0 && coopResets == 0 && flushErrors == 0) return;
            Report = "v" + Version + ": " + screens + " screen(s), " + heldTotal + " server change(s) held, " + appliedAtClose + " applied at close, "
                + viaCoop + " through Coop after 5 min, longest open " + Math.Round(longestHold) + " s, Coop resets " + coopResets + ", errors " + flushErrors + ", loot/trade screens not held " + lootScreens;
            lootScreens = 0;
            screens = heldTotal = appliedAtClose = viaCoop = coopResets = flushErrors = 0; longestHold = 0;
        }

        // the open party screen (also while a conversation started from it is on top), like Coop's GetOpenLogic
        static Type tPartyState; static FieldInfo fStates; static bool openWarned;
        static object OpenLogic(out bool known)
        {
            known = false;
            var game = TaleWorlds.Core.Game.Current;
            if (game == null) return null;
            if (pGameStateManager == null) pGameStateManager = game.GetType().GetProperty("GameStateManager");
            var gsm = pGameStateManager == null ? null : pGameStateManager.GetValue(game, null);
            if (gsm == null) return null;
            if (tPartyState == null)
            {
                tPartyState = AccessTools.TypeByName("TaleWorlds.CampaignSystem.GameState.PartyState");
                if (tPartyState == null) return null;
                pPartyLogic = tPartyState.GetProperty("PartyScreenLogic");
                foreach (var m in gsm.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
                    if (m.Name == "LastOrDefault" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0) { mLastState = m.MakeGenericMethod(tPartyState); break; }
                if (mLastState == null) fStates = AccessTools.Field(gsm.GetType(), "_gameStates");
                if (mLastState == null && fStates == null && !openWarned) { openWarned = true; Log.W("PartyHold: cannot see the game's screens (GameStateManager changed), holding stays off"); }
            }
            if (pPartyLogic == null) return null;
            object state = null;
            if (mLastState != null) state = mLastState.Invoke(gsm, null);
            else if (fStates != null)
            {
                var list = fStates.GetValue(gsm) as IList;
                if (list == null) return null;
                for (int i = list.Count - 1; i >= 0; i--) if (list[i] != null && tPartyState.IsInstanceOfType(list[i])) { state = list[i]; break; }
            }
            else return null;
            if (state == null) { known = true; return null; }
            var logic = pPartyLogic.GetValue(state, null);
            if (logic != null) known = true;
            return logic;
        }

        static int lootScreens;
        static bool LeftHasTroops(object logic)
        {
            try
            {
                var lt = logic.GetType();
                if (fMember == null) { fMember = AccessTools.Field(lt, "MemberRosters"); fPrisoner = AccessTools.Field(lt, "PrisonerRosters"); pLeftOwner = AccessTools.Property(lt, "LeftOwnerParty"); pRightOwner = AccessTools.Property(lt, "RightOwnerParty"); }
                // Unknown screen structure is not evidence that this is the safe, ordinary party screen.
                if (fMember == null || fPrisoner == null || pLeftOwner == null) return true;
                foreach (var f in new[] { fMember, fPrisoner })
                {
                    var arr = f.GetValue(logic) as IList;
                    if (arr == null || arr.Count == 0) return true;
                    var left = arr[0] as TroopRoster;
                    if (left == null || left.TotalManCount > 0) return true;
                }
                if (pLeftOwner.GetValue(logic, null) != null) return true;   // trade with another party (garrison, prisoners in a town)
            }
            catch { return true; }   // cannot tell: do not hold
            return false;
        }

        // the rosters Coop's baseline provider maps to the screen: the screen's own rosters and both parties' live ones
        static bool OnScreen(object logic, TroopRoster r)
        {
            var lt = logic.GetType();
            if (fMember == null) { fMember = AccessTools.Field(lt, "MemberRosters"); fPrisoner = AccessTools.Field(lt, "PrisonerRosters"); pLeftOwner = AccessTools.Property(lt, "LeftOwnerParty"); pRightOwner = AccessTools.Property(lt, "RightOwnerParty"); }
            if (In(fMember, logic, r) || In(fPrisoner, logic, r)) return true;
            foreach (var p in new[] { pLeftOwner, pRightOwner })
            {
                var party = p == null ? null : p.GetValue(logic, null) as TaleWorlds.CampaignSystem.Party.PartyBase;
                if (party != null && (ReferenceEquals(party.MemberRoster, r) || ReferenceEquals(party.PrisonRoster, r))) return true;
            }
            return false;
        }
        static bool In(FieldInfo f, object logic, TroopRoster r)
        {
            var arr = f == null ? null : f.GetValue(logic) as IList;
            if (arr == null) return false;
            foreach (var x in arr) if (ReferenceEquals(x, r)) return true;
            return false;
        }
    }
}

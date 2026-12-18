// ============================================================================================================
//  KingdomRules.cs (v7, 09/12/2026: the two player rules are separate and work together —
//    noPlayerConquest {allowJoin}: a real player may not START a siege of a town/castle; joining a siege that is already
//      running (an AI army's, a lord's) is allowed unless allowJoin is off.
//    noPlayerFiefs {vote, anyRoad, independentKeep}: vote = a player clan is not a candidate in the kingdom's vote on a
//      conquered fief; anyRoad = any other road (king's gift, barter, his own capture while in a kingdom) gives the fief
//      to the kingdom's ruler / strongest AI clan instead; independentKeep = a player with no kingdom keeps what he takes.
//      An owner change is never blocked any more: with no AI clan to take it, the player gets it (logged).
//  v6, 07/12/2026) — "التحكم في الممالك": protection and first-week rules for players' kingdoms.
//  Switched from the Studio rules page (rules-live.json, read by GameRules: master switch + each rule on/off +
//  always or a from/to window). Server and players' games both run this file: the server enforces, the players'
//  games grey out the menu options with the reason (the rules and the shield list come with /rules every 60 s).
//
//  Rules (keys in rules-live.json):
//  (v2, Ahmed 10:56: villages stay as in the game — raiding them, and the war a raid starts, are not touched.
//   Only towns and castles are controlled.)
//  1. offlineShield {hours 10, renewMinutes 30, siege, war}
//     A kingdom ruled by a real player (or an independent player clan) gets a shield when its LAST real player
//     goes offline: for "hours" nobody (AI or player) may besiege its towns/castles (siege)
//     or declare war on it (war). While any real player of that kingdom is online there is no shield.
//     Anti-abuse: a new 10 h only starts if they were online at least renewMinutes; a shorter visit keeps the old
//     clock running. Kept in Admin\state\kingdom-shield.json (survives the 6 h restarts).
//     AI kingdoms are never shielded.
//  2. aiVsPlayers {siege, war, attack, bandits}
//     The AI may not besiege towns/castles owned by a real player's clan, may not propose war against a player-ruled
//     kingdom or independent player clan, and (attack) AI parties may not attack real players' parties
//     (bandits: bandits too).
//  3. noPlayerKingdoms: real players cannot found a kingdom.
//  4. noPlayerConquest: real players cannot besiege towns or castles.
//  5. playerClanCap {max 4}: at most this many real players in one clan (joining and player marriage refused).
//     Companions and other heroes are not counted.
//  4b. noPlayerConquest, v5 (05/12 09:43, Ahmed: "every road to the same result"): a real player's clan gets NO town or
//     castle by any road, not only by its own siege: the kingdom's vote on a conquered fief (SettlementClaimantDecision)
//     never lists a player clan, and every owner change (ChangeOwnerOfSettlementAction.ApplyInternal: vote, king's
//     gift, barter, siege capture, rebellion…) that would hand a town or castle to a player's clan hands it instead to
//     the kingdom's ruler (or its strongest AI clan); with no AI kingdom to take it, the change does not happen.
//     Option "noGrants" (on by default). Villages follow their town or castle as in the game.
//     One-time job (Admin\fief-restore.json, run once per campaign): every town and castle goes back to the clan that
//     held it when the campaign started (or that clan's original kingdom's ruler if the clan left / is gone / is a
//     player's). Wars are not touched. A fief under siege or in a battle waits until it is free.
//  6. mercJoin (v4): when a player accepts mercenary service and Coop does not apply it, the server applies it
//     (v3 path). It now also respects the Coodsz limit of clans per kingdom (maxClansPerKingdom / countMercenaries),
//     so the two features never contradict each other. Off = Coop alone decides.
//  7. vassalJoin (v8, 10/12, Ahmed: "a mercenary who swears the oath becomes a vassal, always"): the player's game also
//     sends the oath to the server (/vassal). After 4 s the server checks: still a mercenary of that kingdom -> it makes
//     the clan a vassal (EndMercenaryServiceAction.EndByBecomingVassal, the same call Coop uses; the clan is already
//     counted in the kingdom, so the 12-clan limit is not asked again); already a vassal on the server but the player's
//     game still shows "mercenary" (Ramy 10/12 13:21: Coop refused "already belongs to kingdom") -> the server sends the
//     right state to every game (Coop's own NetworkClanMercenaryServiceChanged); no kingdom yet -> joins as vassal if
//     the kingdom has room (Coodsz limit) and the clan tier is high enough. Off = Coop alone decides.
//
//  Where (all checked in the 1.5.7 / Coop 0.1.8 DLLs on the server):
//  - AI: MobileParty.SetMoveBesiegeSettlement / SetMoveEngageParty (refused for AI parties)
//    and EncounterManager.StartSettlementEncounter / StartPartyEncounter (last guard: the party is put on hold).
//  - Players' sieges: Coop ServerSiegeEntryHandler.TryValidateEntry → false + reason (Coop sends the rejection).
//  - War: DeclareWarDecision.IsAllowed (players' proposals greyed; open decisions get cancelled by the game) and
//    Coop OfflineWarProtection.ShouldRefuse (AI proposals; our 10 h replace Coop's "while offline").
//  - Kingdoms: Coop KingdomHandler.CanCreateKingdomForClan (server) + DefaultKingdomCreationModel
//    .IsPlayerKingdomCreationPossible (the player's screen says why).
//  - Clans: Coop PlayerPartyInteractionHandler.CanJoinClan (no "join" option), ClanJoinRules.Apply (server guard),
//    PlayerMarriageRules.TryApply (marriage into a full clan refused).
//  - Players' menus: EncounterGameMenuBehavior.game_menu_town_town_besiege_on_condition → option shown greyed
//    with the reason.
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using CHero = TaleWorlds.CampaignSystem.Hero;
using CClan = TaleWorlds.CampaignSystem.Clan;
using CKingdom = TaleWorlds.CampaignSystem.Kingdom;
using CFaction = TaleWorlds.CampaignSystem.IFaction;
using CMobileParty = TaleWorlds.CampaignSystem.Party.MobileParty;
using CPartyBase = TaleWorlds.CampaignSystem.Party.PartyBase;
using CSettlement = TaleWorlds.CampaignSystem.Settlements.Settlement;
using CText = TaleWorlds.Localization.TextObject;

namespace Aurelion.Core
{
    public static class KingdomRules
    {
        public static volatile bool Server;
        static Harmony harm;
        static readonly HashSet<MethodBase> done = new HashSet<MethodBase>();
        static int hooked, wanted;

        // shielded unit (kingdom or independent clan StringId) -> UTC time the shield ends
        static volatile Dictionary<string, DateTime> shields = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        static string StateFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "kingdom-shield.json"); } }

        sealed class Unit
        {
            public string Id, Name;
            public bool Online;
            public DateTime StreakStart = DateTime.MinValue;   // when the current online stretch began
            public DateTime LastOnline = DateTime.MinValue;    // last time a player of it was seen online
            public DateTime OfflineSince = DateTime.MinValue;  // start of the shield clock (MinValue = no shield)
        }
        static readonly Dictionary<string, Unit> units = new Dictionary<string, Unit>(StringComparer.Ordinal);
        static bool loaded;
        static DateTime nextTick = DateTime.MinValue, nextSave = DateTime.MinValue;

        // ------------------------------------------------------------------------------------------------ rules
        static Dictionary<string, object> R(string key) { try { return GameRules.Active(key); } catch { return null; } }
        static bool P(Dictionary<string, object> r, string k, bool def) { return r != null && Mj.B(r, k, def); }
        static double N(Dictionary<string, object> r, string k, double def) { return r == null ? def : Mj.N(r, k, def); }

        // ------------------------------------------------------------------------------------------------ who is who
        static bool IsPlayer(CHero h) { try { return h != null && GameRules.IsPlayer(h); } catch { return false; } }
        static bool IsPlayerClan(CClan c)
        {
            if (c == null) return false;
            try
            {
                if (c.IsBanditFaction) return false;
                if (IsPlayer(c.Leader)) return true;
                foreach (var h in c.Heroes) if (IsPlayer(h)) return true;
            }
            catch { }
            return false;
        }
        static int PlayersIn(CClan c)
        {
            int n = 0;
            if (c == null) return 0;
            try { foreach (var h in c.Heroes) if (h != null && h.IsAlive && IsPlayer(h)) n++; } catch { }
            return n;
        }
        static bool IsPlayerParty(CMobileParty p)
        {
            if (p == null) return false;
            try
            {
                if (p.IsMainParty) return true;
                if (IsPlayer(p.LeaderHero)) return true;
                var a = p.Army; if (a != null && a.LeaderParty != null && a.LeaderParty != p && IsPlayer(a.LeaderParty.LeaderHero)) return true;
            }
            catch { }
            return false;
        }
        // the shield "unit" of a clan: its kingdom if a real player rules it, the clan itself if it is an independent player clan
        static string UnitIdOf(CClan c)
        {
            if (c == null) return null;
            try
            {
                var k = c.Kingdom;
                if (k != null) return IsPlayerClan(k.RulingClan) ? k.StringId : null;
                return IsPlayerClan(c) ? c.StringId : null;
            }
            catch { return null; }
        }
        static string UnitIdOfFaction(CFaction f)
        {
            if (f == null) return null;
            var k = f as CKingdom; if (k != null) return IsPlayerClan(k.RulingClan) ? k.StringId : null;
            var c = f as CClan; if (c != null) return UnitIdOf(c);
            return null;
        }
        static bool ShieldedUnit(string id, out double hoursLeft)
        {
            hoursLeft = 0;
            if (id == null) return false;
            DateTime until;
            if (!shields.TryGetValue(id, out until)) return false;
            var left = (until - DateTime.UtcNow).TotalHours;
            if (left <= 0) return false;
            hoursLeft = left;
            return true;
        }

        // ------------------------------------------------------------------------------------------------ decisions
        // is a hostile act (what = "siege" / "raid") against this settlement refused for this actor?
        // reason is in English first (every game font has it), Arabic second.
        static bool Refused(CSettlement s, CMobileParty actor, bool actorIsPlayer, string what, out string reason)
        {
            reason = null;
            bool join = what == "siege-join";                  // v3: joining an AI-led siege
            if (join) what = "siege";
            if (s == null || what != "siege") return false;   // v2: villages (raids) are left to the game
            try { if (!s.IsTown && !s.IsCastle) return false; } catch { return false; }
            CClan owner = null;
            try { owner = s.OwnerClan; } catch { }
            var sh = R("offlineShield");
            if (sh != null && P(sh, what, true))
            {
                double left;
                if (ShieldedUnit(UnitIdOf(owner), out left))
                {
                    reason = "Protected: its players are offline (" + Hm(left) + " left) — محمية: لاعيبتها أوفلاين (باقي " + HmAr(left) + ")";
                    return true;
                }
            }
            if (!actorIsPlayer)
            {
                var ai = R("aiVsPlayers");
                if (ai != null && P(ai, what, true) && IsPlayerClan(owner))
                {
                    bool bandit = false; try { bandit = actor != null && actor.IsBandit; } catch { }
                    if (!bandit || P(ai, "bandits", false)) { reason = "AI may not attack players' fiefs — الذكاء الاصطناعي ممنوع يهاجم أملاك اللاعيبة"; return true; }
                }
            }
            else
            {
                var nc = R("noPlayerConquest");
                if (nc != null && join && !P(nc, "allowJoin", true))
                { reason = "Not allowed yet: players may not take part in sieges — ممنوع دلوقتي: اللاعيبة ما يدخلوش حصار"; return true; }
                if (nc != null && !join)
                {
                    bool fort = false;
                    try { fort = s.IsTown || s.IsCastle; } catch { }
                    if (what == "siege" && fort)
                    { reason = "Not allowed yet: players may not start a siege (joining one that is running is allowed) — ممنوع دلوقتي: اللاعيبة ما يبدأوش حصار (الدخول في حصار شغال مسموح)"; return true; }
                }
            }
            return false;
        }
        static string Hm(double h) { var m = (int)Math.Ceiling(h * 60); return (m / 60) + "h " + (m % 60) + "m"; }
        static string HmAr(double h) { var m = (int)Math.Ceiling(h * 60); return (m / 60) + " ساعة و" + (m % 60) + " دقيقة"; }

        static bool WarRefused(CFaction target, CClan proposer, out string reason)
        {
            reason = null;
            if (target == null) return false;
            var sh = R("offlineShield");
            if (sh != null && P(sh, "war", true))
            {
                double left;
                if (ShieldedUnit(UnitIdOfFaction(target), out left))
                { reason = "Protected: its players are offline (" + Hm(left) + " left) — محمية: لاعيبتها أوفلاين (باقي " + HmAr(left) + ")"; return true; }
            }
            var ai = R("aiVsPlayers");
            if (ai != null && P(ai, "war", true) && proposer != null && !IsPlayerClan(proposer) && UnitIdOfFaction(target) != null)
            { reason = "AI may not declare war on players — الذكاء الاصطناعي ممنوع يعلن الحرب على اللاعيبة"; return true; }
            return false;
        }

        // ------------------------------------------------------------------------------------------------ patching
        static Type T(string asm, string name) { return Battle.FindType(asm, name); }
        static MethodInfo M(Type t, string name, int args)
        {
            if (t == null) return null;
            return t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .FirstOrDefault(m => m.Name == name && m.GetParameters().Length == args);
        }
        static void Hook(MethodInfo m, string prefix, string postfix, string what)
        {
            wanted++;
            if (m == null) { Log.W("KingdomRules: " + what + " not found, that check is OFF"); return; }
            lock (done) { if (done.Contains(m)) { hooked++; return; } done.Add(m); }
            try
            {
                harm.Patch(m,
                    prefix == null ? null : new HarmonyMethod(typeof(KingdomRules).GetMethod(prefix, BindingFlags.Static | BindingFlags.Public)) { priority = Priority.First },
                    postfix == null ? null : new HarmonyMethod(typeof(KingdomRules).GetMethod(postfix, BindingFlags.Static | BindingFlags.Public)) { priority = Priority.Last });
                hooked++;
            }
            catch (Exception e) { Log.W("KingdomRules: " + what + ": " + (e.InnerException ?? e).Message); }
        }

        public static int TryPatch(Harmony h)
        {
            try
            {
                harm = h;
                const string CS = "TaleWorlds.CampaignSystem";
                var mp = T(CS, "TaleWorlds.CampaignSystem.Party.MobileParty");
                var em = T(CS, "TaleWorlds.CampaignSystem.EncounterManager");
                var dwd = T(CS, "TaleWorlds.CampaignSystem.Election.DeclareWarDecision");
                var kcm = T(CS, "TaleWorlds.CampaignSystem.GameComponents.DefaultKingdomCreationModel");
                var egm = T(CS, "TaleWorlds.CampaignSystem.CampaignBehaviors.EncounterGameMenuBehavior");
                var see = T("Coop.Core", "Coop.Core.Server.Services.SiegeEvents.Handlers.ServerSiegeEntryHandler");
                var owp = T("GameInterface", "GameInterface.Services.Kingdoms.OfflineWarProtection");
                var kh = T("GameInterface", "GameInterface.Services.Kingdoms.Handlers.KingdomHandler");
                var cjr = T("GameInterface", "GameInterface.Services.Clans.ClanJoinRules");
                var ppi = T("GameInterface", "GameInterface.Services.MapEvents.PlayerPartyInteractions.PlayerPartyInteractionHandler");
                var pmr = T("GameInterface", "GameInterface.Services.Clans.PlayerMarriageRules");
                if (mp == null || em == null || dwd == null || see == null || owp == null || cjr == null) return 0;   // not all loaded yet

                Hook(M(mp, "SetMoveBesiegeSettlement", 2), "BesiegeMovePre", null, "AI siege orders");
                Hook(M(mp, "SetMoveEngageParty", 2), "EngageMovePre", null, "AI attack orders");
                Hook(M(em, "StartSettlementEncounter", 2), "SettlementEncounterPre", null, "settlement encounters");
                Hook(M(em, "StartPartyEncounter", 2), "PartyEncounterPre", null, "party encounters");
                Hook(M(see, "TryValidateEntry", 4), null, "SiegeEntryPost", "players' siege requests");
                Hook(M(dwd, "IsAllowed", 0), null, "WarAllowedPost", "war proposals");
                Hook(M(owp, "ShouldRefuse", 2), null, "ShouldRefusePost", "AI war proposals (Coop)");
                Hook(M(kh, "CanCreateKingdomForClan", 3), null, "CanCreateKingdomPost", "kingdom creation (server)");
                Hook(M(kcm, "IsPlayerKingdomCreationPossible", 1), null, "KingdomPossiblePost", "kingdom creation (player's screen)");
                Hook(M(ppi, "CanJoinClan", 1), null, "CanJoinClanPost", "clan join option");
                Hook(M(cjr, "Apply", 2), "ClanJoinApplyPre", null, "clan join (server)");
                Hook(M(pmr, "TryApply", 3), "MarriagePre", null, "player marriage into a clan");
                Hook(M(egm, "game_menu_town_town_besiege_on_condition", 1), null, "BesiegeMenuPost", "besiege menu");
                // v3: mercenary service (players' games send it to the server too; the server makes sure it is applied)
                var lcb = T(CS, "TaleWorlds.CampaignSystem.CampaignBehaviors.LordConversationsCampaignBehavior");
                Hook(M(lcb, "conversation_mercenary_player_accepts_lord_answer_on_consequence", 0), "MercAcceptPre", null, "mercenary accept (player asks)");
                Hook(M(lcb, "conversation_lord_mercenary_service_verify_accept_on_consequence", 0), "MercVerifyPre", null, "mercenary accept (lord offers)");
                var msh = T("GameInterface", "GameInterface.Services.Clans.Handlers.MercenaryServiceHandler");
                Hook(M(msh, "HandleRequestMercenaryService", 1), null, "MercCoopSeenPost", "mercenary requests (Coop, server)");
                // v8: the vassal oath (players' games send it to the server too)
                Hook(M(lcb, "conversation_player_is_accepted_as_a_vassal_on_consequence", 0), "VassalAcceptPre", null, "vassal oath (player)");
                // v5: no town / castle for a real player's clan by any road
                var cod = T(CS, "TaleWorlds.CampaignSystem.Election.SettlementClaimantDecision");
                Hook(M(cod, "DetermineInitialCandidates", 0), null, "ClaimCandidatesPost", "fief vote candidates");
                var coa = T(CS, "TaleWorlds.CampaignSystem.Actions.ChangeOwnerOfSettlementAction");
                Hook(M(coa, "ApplyInternal", 4), "OwnerChangePre", null, "fief owner changes");
                // v6: strong garrisons kept free (Admin\kingdom-revive.json "keepFree"): no wages, no food, lords do not take them
                Hook(M(T(CS, "TaleWorlds.CampaignSystem.GameComponents.DefaultPartyWageModel"), "GetTotalWage", 3), null, "FreeWagePost", "free garrison wages");
                Hook(M(T(CS, "TaleWorlds.CampaignSystem.GameComponents.DefaultSettlementFoodModel"), "CalculateTownFoodStocksChange", 3), null, "FreeFoodPost", "free garrison food");
                Hook(M(T(CS, "TaleWorlds.CampaignSystem.CampaignBehaviors.GarrisonTroopsCampaignBehavior"), "CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage", 1), null, "FreeLimitPost", "free garrison size");
                Log.W("KingdomRules v8: ready (" + hooked + "/" + wanted + " hooks: offline shield, AI vs players, no player sieges (joining allowed), no fiefs for players, player clan cap, vassal oath)");
                return 1;
            }
            catch (Exception e) { Log.W("KingdomRules setup: " + (e.InnerException ?? e).Message); return -1; }
        }

        // ------------------------------------------------------------------------------------------------ v5: no fiefs for players
        // v7 (09/12): the fief side is its own rule "noPlayerFiefs" (was the option noGrants of noPlayerConquest)
        static Dictionary<string, object> Fiefs() { return R("noPlayerFiefs"); }
        static bool NoGrants() { return Fiefs() != null; }
        static bool NoVote() { var f = Fiefs(); return f != null && P(f, "vote", true); }
        static bool NoOtherRoads() { var f = Fiefs(); return f != null && P(f, "anyRoad", true); }
        static bool IndependentKeep() { var f = Fiefs(); return f == null || P(f, "independentKeep", true); }
        // v8 (13/12, Ahmed): rule "aiKingdomFiefs" — only inside a kingdom ruled by the AI, a player's clan gets no town or
        // castle (not a candidate in the fief vote, no gift, his own captures go to the AI). In a kingdom ruled by a
        // player, and for a player with no kingdom, everything is as in the game. Works on its own (noPlayerFiefs off).
        static Dictionary<string, object> AiK() { return R("aiKingdomFiefs"); }
        static bool AiRuled(CKingdom k) { try { return k != null && !k.IsEliminated && k.RulingClan != null && !IsPlayerClan(k.RulingClan); } catch { return false; } }
        static bool NoVoteIn(CKingdom k) { var a = AiK(); return NoVote() || (a != null && P(a, "vote", true) && AiRuled(k)); }
        static bool NoRoadsIn(CKingdom k) { var a = AiK(); return NoOtherRoads() || (a != null && AiRuled(k)); }
        static bool Fort(CSettlement s) { try { return s != null && (s.IsTown || s.IsCastle); } catch { return false; } }

        // the AI hero who takes a fief instead of a player: the kingdom's ruler, else its strongest AI clan (not mercenary)
        static CHero AiHeir(CKingdom k)
        {
            if (k == null) return null;
            try
            {
                if (k.IsEliminated) return null;
                var rc = k.RulingClan;
                if (rc != null && !IsPlayerClan(rc) && rc.Leader != null && rc.Leader.IsAlive) return rc.Leader;
                CClan best = null;
                foreach (var c in k.Clans)
                {
                    if (c == null || c.IsEliminated || c.IsUnderMercenaryService || IsPlayerClan(c) || c.Leader == null || !c.Leader.IsAlive) continue;
                    if (best == null || c.Tier > best.Tier || (c.Tier == best.Tier && c.Renown > best.Renown)) best = c;
                }
                return best == null ? null : best.Leader;
            }
            catch { return null; }
        }

        // the kingdom's vote on a conquered fief: player clans are not candidates (if nobody else is left, the list stays
        // and the owner-change guard below hands the fief to the AI)
        public static void ClaimCandidatesPost(object __instance, ref IEnumerable<TaleWorlds.CampaignSystem.Election.DecisionOutcome> __result)
        {
            CKingdom dk = null; try { var kp = __instance == null ? null : __instance.GetType().GetProperty("Kingdom"); if (kp != null) dk = kp.GetValue(__instance, null) as CKingdom; } catch { }
            if (!Server || __result == null || !NoVoteIn(dk)) return;
            try
            {
                var all = __result.ToList();
                var keep = new List<TaleWorlds.CampaignSystem.Election.DecisionOutcome>();
                int cut = 0;
                foreach (var o in all)
                {
                    if (o == null) continue;
                    CClan c = null;
                    try
                    {
                        var pr = o.GetType().GetProperty("Clan");
                        if (pr != null) c = pr.GetValue(o, null) as CClan;
                        else { var fi = AccessTools.Field(o.GetType(), "Clan"); if (fi != null) c = fi.GetValue(o) as CClan; }
                    }
                    catch { }
                    if (c != null && IsPlayerClan(c)) { cut++; continue; }
                    keep.Add(o);
                }
                if (cut > 0 && keep.Count > 0) { __result = keep; Count("player clans taken off fief votes"); }
                else __result = all;   // already read once: hand back a list, not the spent generator
            }
            catch (Exception e) { Log.W("KingdomRules: fief vote: " + e.Message); }
        }

        // every road that hands a town or castle to a player's clan hands it to the AI instead
        public static bool OwnerChangePre(CSettlement settlement, ref CHero newOwner, CHero capturerHero)
        {
            if (!Server || restoring || newOwner == null || !Fort(settlement)) return true;
            try
            {
                if (!IsPlayerClan(newOwner.Clan)) return true;
                var k = newOwner.Clan.Kingdom;
                if (!NoOtherRoads())
                {   // only the "aiKingdomFiefs" rule can still apply: a player inside a kingdom ruled by the AI
                    if (k == null || !NoRoadsIn(k)) return true;
                }
                var who = newOwner.Name == null ? "?" : newOwner.Name.ToString();
                // v7: an independent player (no kingdom) keeps what he takes, unless the owner turned that off
                if (k == null)
                {
                    if (IndependentKeep()) return true;
                    var mf = settlement.MapFaction as CKingdom; if (mf != null && !IsPlayerClan(mf.RulingClan)) k = mf;
                }
                var heir = AiHeir(k);
                if (heir == null)
                {
                    // v7: never block an owner change (a refused change at the end of a siege can leave the battle hanging):
                    // with no AI clan to take it (a kingdom of players only), the player gets it
                    Count("fief grants to players let through");
                    Log.W("KingdomRules: " + settlement.Name + " goes to " + who + " (a real player): no AI clan in " + (k == null ? "his side" : k.Name.ToString()) + " to take it instead");
                    return true;
                }
                Log.W("KingdomRules: " + settlement.Name + " was going to " + who + " (a real player): goes to " + heir.Name + " (" + (heir.Clan == null ? "" : heir.Clan.Name.ToString()) + ") instead");
                try
                {
                    if (NoOtherRoads()) AdminHost.TellHero(newOwner, "No fiefs for players yet: " + settlement.Name + " goes to " + heir.Name + " — اللاعيبة مالهمش مدن ولا قلاع دلوقتي: " + settlement.Name + " راحت لـ " + heir.Name);
                    else AdminHost.TellHero(newOwner, "In a kingdom ruled by the AI, towns and castles go to its lords: " + settlement.Name + " goes to " + heir.Name + " — في مملكة بيحكمها الذكاء الاصطناعي المدن والقلاع لورداتها: " + settlement.Name + " راحت لـ " + heir.Name);
                }
                catch { }
                Count("fief grants to players redirected");
                newOwner = heir;
            }
            catch (Exception e) { Log.W("KingdomRules: owner change: " + e.Message); }
            return true;
        }

        // ---- one-time restore of every town and castle to its owner at the campaign start (Admin\fief-restore.json)
        static bool restoring;
        // Realm.cs (Studio kingdoms page): an owner's fief order passes the "no fiefs for players" guard like the restore does
        public static bool AdminBypass { get { return restoring; } set { restoring = value; } }
        public static bool IsPlayerClanPublic(CClan c) { return IsPlayerClan(c); }
        public static List<TaleWorlds.CampaignSystem.CharacterObject> TierTroopsPublic(TaleWorlds.CampaignSystem.CultureObject cul, int tmin, int tmax) { return TierTroops(cul, tmin, tmax); }
        static DateTime restoreNext = DateTime.MinValue, restoreGiveUp = DateTime.MaxValue;
        static Queue<string> restoreQueue; static Dictionary<string, object> restoreCfg;
        static int restoreMoved, restoreSame, restoreSkipped; static List<string> restoreWaiting = new List<string>();
        static string RestoreFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "fief-restore.json"); } }
        static string RestoreDone { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "fief-restore-done.json"); } }
        static void FiefRestoreTick(DateTime now)
        {
            if (now < restoreNext) return;
            restoreNext = now.AddSeconds(1);
            var cmp = TaleWorlds.CampaignSystem.Campaign.Current;
            if (cmp == null) return;
            if (restoreQueue == null)
            {
                restoreNext = now.AddSeconds(30);
                if (!File.Exists(RestoreFile)) return;
                var cfg = Mj.Parse(File.ReadAllText(RestoreFile, Encoding.UTF8)) as Dictionary<string, object>;
                if (cfg == null || !Mj.B(cfg, "run", false)) return;
                string id = ""; try { id = cmp.UniqueGameId ?? ""; } catch { }
                if (File.Exists(RestoreDone))
                {
                    var d = Mj.Parse(File.ReadAllText(RestoreDone, Encoding.UTF8)) as Dictionary<string, object>;
                    if (d != null && Mj.S(d, "campaign", "") == id && Mj.S(d, "job", "") == Mj.S(cfg, "job", "")) return;   // this job already ran on this campaign
                }
                restoreCfg = cfg;
                restoreQueue = new Queue<string>(Mj.D(cfg, "owners").Keys);
                restoreMoved = restoreSame = restoreSkipped = 0; restoreWaiting.Clear();
                restoreGiveUp = now.AddHours(2);
                Log.W("Fief restore: " + restoreQueue.Count + " towns and castles go back to their owners of the campaign start (job " + Mj.S(cfg, "job", "") + "), 3 per second; wars stay");
                restoreNext = now.AddSeconds(1);
                return;
            }
            for (int n = 0; n < 3 && restoreQueue.Count > 0; n++) RestoreOne(restoreQueue.Dequeue(), now);
            if (restoreQueue.Count > 0) return;
            if (restoreWaiting.Count > 0 && now < restoreGiveUp)
            {
                foreach (var w in restoreWaiting) restoreQueue.Enqueue(w);
                restoreWaiting.Clear();
                restoreNext = now.AddSeconds(30);   // under siege / in battle: try again in 30 s
                return;
            }
            string cid = ""; try { cid = cmp.UniqueGameId ?? ""; } catch { }
            var done = new Dictionary<string, object>();
            done["campaign"] = cid; done["job"] = Mj.S(restoreCfg, "job", ""); done["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            done["moved"] = restoreMoved; done["already"] = restoreSame; done["skipped"] = restoreSkipped; done["stillBusy"] = restoreWaiting.Count;
            try { Directory.CreateDirectory(Path.GetDirectoryName(RestoreDone)); File.WriteAllText(RestoreDone, Jw.Write(done), new UTF8Encoding(false)); } catch { }
            Log.W("Fief restore: done — " + restoreMoved + " moved back, " + restoreSame + " already with their owner, " + restoreSkipped + " skipped" + (restoreWaiting.Count > 0 ? ", " + restoreWaiting.Count + " still under siege (left)" : ""));
            restoreQueue = null; restoreNext = now.AddSeconds(30);
        }
        static void RestoreOne(string sid, DateTime now)
        {
            var s = CSettlement.Find(sid);
            if (s == null || !Fort(s)) { restoreSkipped++; Log.W("Fief restore: " + sid + " not found"); return; }
            try
            {
                if (s.SiegeEvent != null || (s.Party != null && s.Party.MapEvent != null)) { restoreWaiting.Add(sid); return; }
                var clanId = Mj.S(Mj.D(restoreCfg, "owners"), sid, "");
                var kingId = Mj.S(Mj.D(restoreCfg, "kingdoms"), sid, "");
                CClan oc = null; CKingdom ok = null;
                foreach (var c in CClan.All) if (c != null && c.StringId == clanId) { oc = c; break; }
                foreach (var k in CKingdom.All) if (k != null && k.StringId == kingId) { ok = k; break; }
                CHero to = null;
                if (oc != null && !oc.IsEliminated && !IsPlayerClan(oc) && oc.Leader != null && oc.Leader.IsAlive && (ok == null || oc.Kingdom == ok)) to = oc.Leader;
                else to = AiHeir(ok);
                if (to == null) { restoreSkipped++; Log.W("Fief restore: " + s.Name + ": no owner to give it back to, left as it is"); return; }
                if (s.OwnerClan == to.Clan) { restoreSame++; return; }
                var from = s.OwnerClan == null ? "-" : s.OwnerClan.Name.ToString();
                restoring = true;
                try { TaleWorlds.CampaignSystem.Actions.ChangeOwnerOfSettlementAction.ApplyByDefault(to, s); }
                finally { restoring = false; }
                restoreMoved++;
                Log.W("Fief restore: " + s.Name + ": " + from + " -> " + to.Clan.Name + (ok != null ? " (" + ok.Name + ")" : ""));
            }
            catch (Exception e) { restoreSkipped++; Log.W("Fief restore: " + sid + ": " + (e.InnerException ?? e).Message); }
        }

        // ---- one-time: bring a destroyed kingdom back (Admin\kingdom-revive.json) — v6, Ahmed 07/12: Battania + Marunath
        // { "run": true, "job": "...", "kingdom": "battania", "ruler": "clan_battania_1", "clans": [ ... ],
        //   "settlements": { "town_B1": "clan_battania_1" } }
        // The kingdom is re-activated (Kingdom.ReactivateKingdom; Coop syncs _isEliminated), its ruling clan is set and joins,
        // then its other clans that are without a kingdom join (ChangeKingdomAction.ApplyByJoinToKingdom, synced by Coop),
        // then the listed towns/castles go to those clans' leaders (ChangeOwnerOfSettlementAction.ApplyByDefault, synced).
        // A settlement under siege / in a battle is waited for (every 30 s, up to 2 h). Real players' clans are never touched.
        // Runs once per campaign + job: Admin\state\kingdom-revive-done.json. Every step goes to aurelion.log ("Kingdom revive: ...").
        static DateTime reviveNext = DateTime.MinValue, reviveGiveUp = DateTime.MinValue;
        static bool reviveWaitLogged;
        static string ReviveFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "kingdom-revive.json"); } }
        static string ReviveDone { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "kingdom-revive-done.json"); } }
        static void ReviveTick(DateTime now)
        {
            if (now < reviveNext) return;
            reviveNext = now.AddSeconds(30);
            var cmp = TaleWorlds.CampaignSystem.Campaign.Current;
            if (cmp == null || !File.Exists(ReviveFile)) return;
            var cfg = Mj.Parse(File.ReadAllText(ReviveFile, Encoding.UTF8)) as Dictionary<string, object>;
            if (cfg == null || !Mj.B(cfg, "run", false)) return;
            string gid = ""; try { gid = cmp.UniqueGameId ?? ""; } catch { }
            var job = Mj.S(cfg, "job", "");
            if (File.Exists(ReviveDone))
            {
                var d0 = Mj.Parse(File.ReadAllText(ReviveDone, Encoding.UTF8)) as Dictionary<string, object>;
                if (d0 != null && Mj.S(d0, "campaign", "") == gid && Mj.S(d0, "job", "") == job) return;   // already done
            }
            var kid = Mj.S(cfg, "kingdom", ""); var rid = Mj.S(cfg, "ruler", "");
            CKingdom k = null;
            foreach (var x in CKingdom.All) if (x != null && x.StringId == kid) { k = x; break; }
            CClan rc = FindClan(rid);
            var steps = new List<object>();
            if (k == null || rc == null || rc.IsEliminated || IsPlayerClan(rc) || rc.Leader == null || !rc.Leader.IsAlive)
            {
                Log.W("Kingdom revive: job " + job + " cannot run: kingdom " + kid + (k == null ? " not found" : "") + ", ruler clan " + rid + (rc == null ? " not found" : rc.IsEliminated ? " eliminated" : IsPlayerClan(rc) ? " is a player clan" : " has no living leader"));
                ReviveWriteDone(gid, job, "failed", steps); return;
            }
            // wait while a listed settlement is under siege or in a battle
            var sets = Mj.D(cfg, "settlements");
            foreach (var kv in sets)
            {
                var st = CSettlement.Find(kv.Key);
                if (st != null && (st.SiegeEvent != null || (st.Party != null && st.Party.MapEvent != null)))
                {
                    if (reviveGiveUp == DateTime.MinValue) reviveGiveUp = now.AddHours(2);
                    if (now < reviveGiveUp) { if (!reviveWaitLogged) { reviveWaitLogged = true; Log.W("Kingdom revive: " + st.Name + " is under siege / in a battle, waiting (checked every 30 s, up to 2 h)"); } return; }
                }
            }
            Log.W("Kingdom revive: job " + job + " starts: " + k.Name + " (was " + (k.IsEliminated ? "destroyed" : "active") + "), ruler " + rc.Name + " / " + rc.Leader.Name);
            // 1) kingdom alive again + its ruling clan
            if (k.IsEliminated) { k.ReactivateKingdom(); steps.Add("reactivated"); Log.W("Kingdom revive: " + k.Name + " is active again"); }
            if (rc.Kingdom != k)
            {
                if (rc.Kingdom != null) { Log.W("Kingdom revive: the ruler clan " + rc.Name + " is in " + rc.Kingdom.Name + " - it is not moved; job stopped"); ReviveWriteDone(gid, job, "ruler in another kingdom", steps); return; }
                k.RulingClan = rc;
                TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByJoinToKingdom(rc, k, default(TaleWorlds.CampaignSystem.CampaignTime), true);
                steps.Add("ruler joined " + rc.StringId);
            }
            if (k.RulingClan != rc) k.RulingClan = rc;
            Log.W("Kingdom revive: " + rc.Name + " rules " + k.Name + " (clan kingdom: " + (rc.Kingdom != null ? rc.Kingdom.Name.ToString() : "none") + ")");
            // 2) its other clans, only those without a kingdom
            object clansObj; cfg.TryGetValue("clans", out clansObj);
            var clanList = clansObj is IEnumerable && !(clansObj is string) ? (IEnumerable)clansObj : new object[0];
            foreach (var o in clanList)
            {
                var c = FindClan(Convert.ToString(o, CultureInfo.InvariantCulture));
                if (c == null || c == rc) continue;
                if (c.IsEliminated || IsPlayerClan(c)) { Log.W("Kingdom revive: " + c.Name + " skipped (" + (c.IsEliminated ? "eliminated" : "player clan") + ")"); continue; }
                if (c.Kingdom == k) continue;
                if (c.Kingdom != null) { Log.W("Kingdom revive: " + c.Name + " is in " + c.Kingdom.Name + " now - left there"); continue; }
                TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByJoinToKingdom(c, k, default(TaleWorlds.CampaignSystem.CampaignTime), false);
                steps.Add("joined " + c.StringId);
                Log.W("Kingdom revive: " + c.Name + " joined " + k.Name + (c.Kingdom == k ? "" : " (did not stick)"));
            }
            // 3) towns / castles
            foreach (var kv in sets)
            {
                var st = CSettlement.Find(kv.Key);
                var c = FindClan(Convert.ToString(kv.Value, CultureInfo.InvariantCulture));
                if (st == null || !Fort(st) || c == null || c.Leader == null || !c.Leader.IsAlive || IsPlayerClan(c)) { Log.W("Kingdom revive: " + kv.Key + " -> " + kv.Value + " skipped (settlement or clan not usable)"); continue; }
                if (st.OwnerClan == c) { Log.W("Kingdom revive: " + st.Name + " is already " + c.Name + "'s"); continue; }
                var from = st.OwnerClan == null ? "-" : st.OwnerClan.Name.ToString();
                restoring = true;
                try { TaleWorlds.CampaignSystem.Actions.ChangeOwnerOfSettlementAction.ApplyByDefault(c.Leader, st); }
                finally { restoring = false; }
                steps.Add(st.StringId + " -> " + c.StringId);
                Log.W("Kingdom revive: " + st.Name + ": " + from + " -> " + c.Name + " (" + (st.MapFaction != null ? st.MapFaction.Name.ToString() : "-") + ")");
            }
            // 4) garrisons: N troops of the culture's own lines, tier min..max, spread evenly over those troop types
            foreach (var kv in Mj.D(cfg, "garrisons"))
            {
                try
                {
                    var g = kv.Value as Dictionary<string, object>;
                    var st = CSettlement.Find(kv.Key);
                    if (g == null || st == null || st.Town == null) { Log.W("Kingdom revive: garrison " + kv.Key + " skipped"); continue; }
                    int add = (int)Mj.N(g, "add", 0), tmin = (int)Mj.N(g, "minTier", 4), tmax = (int)Mj.N(g, "maxTier", 6);
                    var cul = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<TaleWorlds.CampaignSystem.CultureObject>(Mj.S(g, "culture", ""));
                    if (cul == null) cul = st.Culture;
                    var pool = TierTroops(cul, tmin, tmax);
                    if (add <= 0 || pool.Count == 0) { Log.W("Kingdom revive: garrison " + st.Name + ": no troops of tier " + tmin + "-" + tmax + " for " + (cul != null ? cul.StringId : "-")); continue; }
                    if (st.Town.GarrisonParty == null) st.AddGarrisonParty();
                    var gp = st.Town.GarrisonParty;
                    if (gp == null) { Log.W("Kingdom revive: " + st.Name + " has no garrison party"); continue; }
                    int before = gp.MemberRoster.TotalManCount, each = add / pool.Count, rest = add - each * pool.Count;
                    var parts = new List<string>();
                    for (int i = 0; i < pool.Count; i++)
                    {
                        int n = each + (i < rest ? 1 : 0);
                        if (n <= 0) continue;
                        gp.MemberRoster.AddToCounts(pool[i], n);
                        parts.Add(n + " " + pool[i].Name + " (T" + pool[i].Tier + ")");
                    }
                    steps.Add("garrison " + st.StringId + " +" + add);
                    Log.W("Kingdom revive: " + st.Name + " garrison " + before + " -> " + gp.MemberRoster.TotalManCount + ": " + string.Join(", ", parts.ToArray()));
                }
                catch (Exception e) { Log.W("Kingdom revive: garrison " + kv.Key + ": " + (e.InnerException ?? e).Message); }
            }
            ReviveWriteDone(gid, job, "done", steps);
            Log.W("Kingdom revive: job " + job + " done - " + k.Name + ": " + k.Clans.Count + " clans, " + k.Settlements.Count + " settlements");
        }
        // every regular troop of the culture's two lines (basic + elite) with tier min..max
        static List<TaleWorlds.CampaignSystem.CharacterObject> TierTroops(TaleWorlds.CampaignSystem.CultureObject cul, int tmin, int tmax)
        {
            var res = new List<TaleWorlds.CampaignSystem.CharacterObject>();
            if (cul == null) return res;
            var seen = new HashSet<TaleWorlds.CampaignSystem.CharacterObject>();
            var q = new Queue<TaleWorlds.CampaignSystem.CharacterObject>();
            if (cul.BasicTroop != null) q.Enqueue(cul.BasicTroop);
            if (cul.EliteBasicTroop != null) q.Enqueue(cul.EliteBasicTroop);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (c == null || !seen.Add(c)) continue;
                if (!c.IsHero && c.Tier >= tmin && c.Tier <= tmax) res.Add(c);
                if (c.UpgradeTargets != null) foreach (var u in c.UpgradeTargets) q.Enqueue(u);
            }
            return res;
        }

        // keepFree: towns/castles whose garrison costs nothing (wages, food) and is not taken by lords passing by
        static volatile HashSet<string> freeSet = new HashSet<string>(StringComparer.Ordinal);
        static DateTime freeNext = DateTime.MinValue;
        static void FreeRefresh(DateTime now)
        {
            if (now < freeNext) return;
            freeNext = now.AddSeconds(30);
            var set = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                if (File.Exists(ReviveFile))
                {
                    var cfg = Mj.Parse(File.ReadAllText(ReviveFile, Encoding.UTF8)) as Dictionary<string, object>;
                    object fo; if (cfg != null && cfg.TryGetValue("keepFree", out fo) && fo is IEnumerable && !(fo is string))
                        foreach (var o in (IEnumerable)fo) { var id = Convert.ToString(o, CultureInfo.InvariantCulture); if (!string.IsNullOrEmpty(id)) set.Add(id); }
                }
            }
            catch { return; }
            if (set.Count != freeSet.Count || !set.SetEquals(freeSet)) Log.W("Kingdom revive: free garrisons (no wages / food / lords taking troops): " + (set.Count == 0 ? "none" : string.Join(", ", set.ToArray())));
            freeSet = set;
        }
        static bool IsFree(CSettlement s) { var f = freeSet; return Server && s != null && f.Count > 0 && f.Contains(s.StringId); }
        public static void FreeWagePost(CMobileParty mobileParty, bool includeDescriptions, ref TaleWorlds.CampaignSystem.ExplainedNumber __result)
        {
            try { if (mobileParty != null && mobileParty.IsGarrison && IsFree(mobileParty.CurrentSettlement)) __result = new TaleWorlds.CampaignSystem.ExplainedNumber(0f, includeDescriptions, null); } catch { }
        }
        public static void FreeFoodPost(TaleWorlds.CampaignSystem.Settlements.Town town, ref TaleWorlds.CampaignSystem.ExplainedNumber __result)
        {
            try
            {
                if (town == null || !IsFree(town.Settlement) || town.GarrisonParty == null) return;
                var per = Math.Max(1, TaleWorlds.CampaignSystem.Campaign.Current.Models.SettlementFoodModel.NumberOfMenOnGarrisonToEatOneFood);
                __result.Add((float)(town.GarrisonParty.Party.NumberOfAllMembers / per), new CText("Aurelion: garrison supplied"));
            }
            catch { }
        }
        public static void FreeLimitPost(CSettlement settlement, ref int __result)
        {
            try { if (IsFree(settlement) && settlement.Town != null && settlement.Town.GarrisonParty != null) __result = Math.Max(__result, settlement.Town.GarrisonParty.MemberRoster.TotalManCount); } catch { }
        }

        static CClan FindClan(string id) { if (string.IsNullOrEmpty(id)) return null; foreach (var c in CClan.All) if (c != null && c.StringId == id) return c; return null; }
        static void ReviveWriteDone(string gid, string job, string result, List<object> steps)
        {
            var done = new Dictionary<string, object>();
            done["campaign"] = gid; done["job"] = job; done["result"] = result; done["steps"] = steps;
            done["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            try { Directory.CreateDirectory(Path.GetDirectoryName(ReviveDone)); File.WriteAllText(ReviveDone, Jw.Write(done), new UTF8Encoding(false)); } catch { }
        }

        // ------------------------------------------------------------------------------------------------ AI (server)
        public static bool BesiegeMovePre(CMobileParty __instance, CSettlement settlement)
        {
            if (!Server) return true;
            try { string r; if (!IsPlayerParty(__instance) && Refused(settlement, __instance, false, "siege", out r)) { Count("ai siege orders"); return false; } } catch { }
            return true;
        }
        public static bool RaidMovePre(CMobileParty __instance, CSettlement settlement)
        {
            if (!Server) return true;
            try { string r; if (!IsPlayerParty(__instance) && Refused(settlement, __instance, false, "raid", out r)) { Count("ai raid orders"); return false; } } catch { }
            return true;
        }
        public static bool EngageMovePre(CMobileParty __instance, CMobileParty party)
        {
            if (!Server) return true;
            try { if (AttackRefused(__instance, party)) { Count("ai attack orders"); return false; } } catch { }
            return true;
        }
        static bool AttackRefused(CMobileParty attacker, CMobileParty target)
        {
            var ai = R("aiVsPlayers");
            if (ai == null || !P(ai, "attack", true) || attacker == null || target == null) return false;
            if (IsPlayerParty(attacker) || !IsPlayerParty(target)) return false;
            if (attacker.IsBandit && !P(ai, "bandits", false)) return false;
            return true;
        }
        public static bool SettlementEncounterPre(CMobileParty attackerParty, CSettlement settlement)
        {
            if (!Server || attackerParty == null || settlement == null) return true;
            try
            {
                if (IsPlayerParty(attackerParty)) return true;
                var b = Convert.ToString(attackerParty.DefaultBehavior);
                string what = b == "BesiegeSettlement" ? "siege" : null;
                if (what == null || attackerParty.TargetSettlement != settlement) return true;
                if (settlement.SiegeEvent != null && what == "siege") return true;   // a siege already running goes on
                string r;
                if (Refused(settlement, attackerParty, false, what, out r))
                {
                    try { attackerParty.SetMoveModeHold(); } catch { }
                    Count("ai " + what + " stopped at the gate");
                    return false;
                }
            }
            catch { }
            return true;
        }
        public static bool PartyEncounterPre(CPartyBase attackerParty, CPartyBase defenderParty)
        {
            if (!Server || attackerParty == null || defenderParty == null) return true;
            try
            {
                var a = attackerParty.MobileParty; var d = defenderParty.MobileParty;
                if (AttackRefused(a, d)) { try { a.SetMoveModeHold(); } catch { } Count("ai attacks stopped"); return false; }
            }
            catch { }
            return true;
        }

        // ------------------------------------------------------------------------------------------------ players (server)
        // v3 (04/12/2026): "no player conquest" stops a real player STARTING a siege of his own (Besiege, alone or as the
        // army leader). Joining a siege led by the AI (e.g. a mercenary / vassal following an AI army) is allowed: the AI
        // kingdom takes the fief, not the player. v2 refused Join too and left players frozen with their AI army at the castle.
        // The offline shield still covers both. Every refusal is written to aurelion.log and told to the player.
        public static void SiegeEntryPost(CMobileParty party, CSettlement settlement, object[] __args, ref string rejectionReason, ref bool __result)
        {
            if (!__result || !Server) return;
            try
            {
                string act = __args != null && __args.Length > 2 ? Convert.ToString(__args[2]) : "";
                bool joining = act == "Join" || FollowsAiArmy(party);
                string r;
                if (Refused(settlement, party, true, joining ? "siege-join" : "siege", out r))
                {
                    __result = false; rejectionReason = r; Count("player sieges refused");
                    string who = "?"; try { who = party.LeaderHero != null ? party.LeaderHero.Name.ToString() : party.Name.ToString(); } catch { }
                    string where = "?"; try { where = settlement.Name.ToString(); } catch { }
                    Log.W("KingdomRules: refused the siege " + (act.Length > 0 ? act : "entry") + " of " + who + " at " + where + ": " + r);
                    try { if (party.LeaderHero != null) AdminHost.TellHero(party.LeaderHero, r); } catch { }
                }
            }
            catch { }
        }
        // the party is in an army led by someone else who is not a real player
        static bool FollowsAiArmy(CMobileParty p)
        {
            try
            {
                var a = p == null ? null : p.Army;
                if (a == null || a.LeaderParty == null || a.LeaderParty == p) return false;
                return !IsPlayer(a.LeaderParty.LeaderHero);
            }
            catch { return false; }
        }
        public static void ShouldRefusePost(TaleWorlds.CampaignSystem.Election.KingdomDecision decision, ref bool __result)
        {
            if (!Server) return;
            try
            {
                var d = decision as TaleWorlds.CampaignSystem.Election.DeclareWarDecision;
                if (d == null) return;
                string r;
                bool ours = WarRefused(d.FactionToDeclareWarOn, d.ProposerClan, out r);
                if (R("offlineShield") != null) __result = ours;   // our 10 h replace Coop's "while nobody is online"
                else if (ours) __result = true;
                if (__result) Count("ai war proposals refused");
            }
            catch { }
        }
        public static void CanCreateKingdomPost(CClan clan, ref string reason, ref bool __result)
        {
            if (!__result || !Server) return;
            try
            {
                if (R("noPlayerKingdoms") != null && IsPlayerClan(clan))
                { __result = false; reason = "Founding kingdoms is closed for now — إنشاء الممالك مقفول دلوقتي"; Count("kingdoms refused"); }
            }
            catch { }
        }
        public static void CanJoinClanPost(object __instance, object[] __args, ref bool __result)
        {
            if (!__result || __instance == null || __args == null || __args.Length < 1 || __args[0] == null) return;
            try
            {
                var cap = R("playerClanCap"); if (cap == null) return;
                var max = (int)N(cap, "max", 4); if (max <= 0) return;
                // the session's two parties (Coop: this.TryGetParties(session, out initiator, out responder))
                var m = FindTryGetParties();
                if (m == null) return;
                var args = new object[] { __args[0], null, null };
                var ok = m.Invoke(m.IsStatic ? null : __instance, args);
                if (!(ok is bool) || !(bool)ok) return;
                var resp = args[2] as CPartyBase;
                var clan = resp != null && resp.LeaderHero != null ? resp.LeaderHero.Clan : null;
                if (clan != null && PlayersIn(clan) >= max) { __result = false; Count("clan joins hidden (clan full)"); }
            }
            catch { }
        }
        static MethodInfo tryGetParties; static bool tgpLooked;
        static MethodInfo FindTryGetParties()
        {
            if (tgpLooked) return tryGetParties;
            tgpLooked = true;
            var t = T("GameInterface", "GameInterface.Services.MapEvents.PlayerPartyInteractions.PlayerPartyInteractionHandler");
            tryGetParties = M(t, "TryGetParties", 3);
            return tryGetParties;
        }
        public static bool ClanJoinApplyPre(object[] __args)
        {
            if (!Server || __args == null || __args.Length < 2) return true;
            try
            {
                var hero = __args[0] as CHero; var clan = __args[1] as CClan;
                if (hero == null || clan == null || hero.Clan == clan || !IsPlayer(hero)) return true;
                var cap = R("playerClanCap"); if (cap == null) return true;
                var max = (int)N(cap, "max", 4);
                if (max > 0 && PlayersIn(clan) >= max)
                {
                    Log.W("KingdomRules: refused " + hero.Name + " joining " + clan.Name + " (" + PlayersIn(clan) + " real players, max " + max + ")");
                    try { AdminHost.TellHero(hero, "This clan is full (" + max + " real players) — العشيرة دي مليانة (" + max + " لاعيبة حقيقيين)"); } catch { }
                    return false;
                }
            }
            catch { }
            return true;
        }
        public static bool MarriagePre(object[] __args, ref bool __result)
        {
            if (!Server || __args == null || __args.Length < 2) return true;
            try
            {
                var a = __args[0] as CHero; var b = __args[1] as CHero;
                var cap = R("playerClanCap"); if (cap == null || a == null || b == null) return true;
                var max = (int)N(cap, "max", 4); if (max <= 0) return true;
                if (!IsPlayer(a) || !IsPlayer(b) || a.Clan == b.Clan) return true;
                // one of them moves into the other's clan: refuse if that clan would go over the cap
                if (PlayersIn(a.Clan) >= max || PlayersIn(b.Clan) >= max)
                {
                    Log.W("KingdomRules: refused the marriage of " + a.Name + " and " + b.Name + " (a clan already has " + max + " real players)");
                    try { var t = "The clan is full (" + max + " real players) — العشيرة مليانة (" + max + " لاعيبة حقيقيين)"; AdminHost.TellHero(a, t); AdminHost.TellHero(b, t); } catch { }
                    __result = false; return false;
                }
            }
            catch { }
            return true;
        }

        // ------------------------------------------------------------------------------------------------ both sides
        public static void WarAllowedPost(TaleWorlds.CampaignSystem.Election.DeclareWarDecision __instance, ref bool __result)
        {
            if (!__result || __instance == null) return;
            try { string r; if (WarRefused(__instance.FactionToDeclareWarOn, __instance.ProposerClan, out r)) __result = false; } catch { }
        }
        public static void KingdomPossiblePost(ref List<CText> explanations, ref bool __result)
        {
            try
            {
                if (R("noPlayerKingdoms") == null) return;
                __result = false;
                if (explanations == null) explanations = new List<CText>();
                explanations.Add(new CText("Founding kingdoms is closed for now — إنشاء الممالك مقفول دلوقتي", null));
            }
            catch { }
        }

        // ------------------------------------------------------------------------------------------------ players' menus
        public static void BesiegeMenuPost(TaleWorlds.CampaignSystem.GameMenus.MenuCallbackArgs args, ref bool __result)
        {
            if (!__result || args == null || Server) return;
            try
            {
                string r;
                var s = TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.EncounterSettlement ?? CSettlement.CurrentSettlement;
                if (Refused(s, CMobileParty.MainParty, true, "siege", out r)) { args.IsEnabled = false; args.Tooltip = new CText(r, null); }
            }
            catch { }
        }
        public static void RaidMenuPost(TaleWorlds.CampaignSystem.GameMenus.MenuCallbackArgs args, ref bool __result)
        {
            if (!__result || args == null || Server) return;
            try
            {
                string r;
                var s = TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.EncounterSettlement ?? CSettlement.CurrentSettlement;
                if (Refused(s, CMobileParty.MainParty, true, "raid", out r)) { args.IsEnabled = false; args.Tooltip = new CText(r, null); }
            }
            catch { }
        }

        // ------------------------------------------------------------------------------------------------ shield clock (server)
        public static void Tick(string adminDir)
        {
            Server = true;
            var now = DateTime.UtcNow;
            try { MercTick(now); } catch (Exception e) { Log.W("Mercenary: " + (e.InnerException ?? e).Message); }
            try { VassalTick(now); } catch (Exception e) { Log.W("Vassal: " + (e.InnerException ?? e).Message); }
            try { FiefRestoreTick(now); } catch (Exception e) { Log.W("Fief restore: " + (e.InnerException ?? e).Message); }
            try { ReviveTick(now); } catch (Exception e) { Log.W("Kingdom revive: " + (e.InnerException ?? e).Message); }
            try { FreeRefresh(now); } catch { }
            if (now < nextTick) return;
            nextTick = now.AddSeconds(5);
            if (!loaded) { loaded = true; Load(); }
            var sh = R("offlineShield");
            var hours = Math.Max(0, N(sh, "hours", 10));
            var renew = Math.Max(0, N(sh, "renewMinutes", 30));

            // who is online, unit by unit
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var onlineUnits = new HashSet<string>(StringComparer.Ordinal);
            var online = new HashSet<object>();
            try { foreach (var h in AdminHost.OnlinePlayerHeroes()) online.Add(h); } catch { }
            foreach (var kv in AdminHost.PlayerHeroes())
            {
                var h = kv.Value as CHero;
                if (h == null || !h.IsAlive) continue;
                var id = UnitIdOf(h.Clan);
                if (id == null) continue;
                seen.Add(id);
                Unit u;
                if (!units.TryGetValue(id, out u)) { u = new Unit { Id = id }; units[id] = u; }
                try { var k = h.Clan.Kingdom; u.Name = k != null ? k.Name.ToString() : h.Clan.Name.ToString(); } catch { }
                if (online.Contains(h)) onlineUnits.Add(id);
            }
            var list = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            foreach (var u in units.Values)
            {
                bool on = onlineUnits.Contains(u.Id);
                if (on)
                {
                    if (!u.Online) { u.Online = true; u.StreakStart = now; }
                    u.LastOnline = now;
                }
                else if (u.Online)
                {
                    u.Online = false;
                    var stayed = (u.LastOnline - u.StreakStart).TotalMinutes;
                    if (stayed >= renew) u.OfflineSince = u.LastOnline;   // a fresh shield; a shorter visit keeps the old clock
                    Log.W("KingdomRules: " + (u.Name ?? u.Id) + " has no player online now (stayed " + (int)stayed + " min); shield " +
                          (u.OfflineSince == DateTime.MinValue ? "none (online less than " + renew + " min)" : "until " + u.OfflineSince.AddHours(hours).ToLocalTime().ToString("dd/MM HH:mm", CultureInfo.InvariantCulture)));
                }
                if (!u.Online && seen.Contains(u.Id) && u.OfflineSince != DateTime.MinValue && sh != null)
                {
                    var until = u.OfflineSince.AddHours(hours);
                    if (until > now) list[u.Id] = until;
                }
            }
            shields = list;
            if (now >= nextSave) { nextSave = now.AddSeconds(30); Save(); }
        }

        static void Load()
        {
            try
            {
                if (!File.Exists(StateFile)) return;
                var d = Mj.Parse(File.ReadAllText(StateFile)) as Dictionary<string, object>;
                if (d == null) return;
                foreach (var kv in Mj.D(d, "units"))
                {
                    var e = kv.Value as Dictionary<string, object>; if (e == null) continue;
                    var u = new Unit { Id = kv.Key, Name = Mj.S(e, "name", kv.Key) };
                    u.LastOnline = Utc(Mj.S(e, "lastOnline", ""));
                    u.StreakStart = Utc(Mj.S(e, "streakStart", ""));
                    u.OfflineSince = Utc(Mj.S(e, "offlineSince", ""));
                    // the server was down or restarted while they were online: they went offline when last seen
                    if (Mj.B(e, "online", false) && u.LastOnline != DateTime.MinValue)
                    {
                        if ((u.LastOnline - u.StreakStart).TotalMinutes >= Math.Max(0, N(R("offlineShield"), "renewMinutes", 30))) u.OfflineSince = u.LastOnline;
                    }
                    units[u.Id] = u;
                }
                Log.W("KingdomRules: shield clocks loaded for " + units.Count + " player kingdom(s)/clan(s)");
            }
            catch (Exception e) { Log.W("KingdomRules: kingdom-shield.json: " + e.Message); }
        }
        static DateTime Utc(string s)
        {
            DateTime t;
            return !string.IsNullOrEmpty(s) && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t) ? t : DateTime.MinValue;
        }
        static string Iso(DateTime t) { return t == DateTime.MinValue ? "" : t.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture); }
        static void Save()
        {
            try
            {
                var d = new Dictionary<string, object>();
                d["time"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                var us = new Dictionary<string, object>();
                foreach (var u in units.Values)
                {
                    var e = new Dictionary<string, object>();
                    e["name"] = u.Name ?? u.Id; e["online"] = u.Online;
                    e["lastOnline"] = Iso(u.LastOnline); e["streakStart"] = Iso(u.StreakStart); e["offlineSince"] = Iso(u.OfflineSince);
                    DateTime until; e["shieldUntil"] = shields.TryGetValue(u.Id, out until) ? Iso(until) : "";
                    us[u.Id] = e;
                }
                d["units"] = us;
                lock (counts) d["counts"] = counts.ToDictionary(x => x.Key, x => (object)x.Value);
                var f = StateFile;
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                File.WriteAllText(f + ".tmp", Jw.Write(d), new UTF8Encoding(false));
                if (File.Exists(f)) File.Delete(f);
                File.Move(f + ".tmp", f);
            }
            catch { }
        }

        static readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        static void Count(string what) { lock (counts) { int n; counts.TryGetValue(what, out n); counts[what] = n + 1; } }

        // ------------------------------------------------------------------------------------------------ mercenary service (v3)
        // Ahmed 04/12: a player who accepts the lord's mercenary offer must join, always. Coop sends the request from the
        // conversation; on some PCs it never reached the server (ZAYD 17:43-17:54: the talk went back to the start, no join).
        // Now the player's game ALSO sends it to our gateway (/merc). The server waits 4 s for Coop's own request; if the clan
        // is still without a kingdom it applies the same action Coop's server handler uses (ChangeKingdomAction) and logs it.
        // The "lord offers service" branch is not handled by Coop at all: on the players' games it is skipped and done here.
        static DateTime mercCoopSeen = DateTime.MinValue;
        sealed class MercReq { public string Cid, Clan, Kingdom, Via; public int Award; public DateTime At; }
        static readonly List<MercReq> mercQueue = new List<MercReq>();
        static DateTime mercSentAt = DateTime.MinValue;

        // players' games
        public static void MercAcceptPre(object __instance)
        {
            if (Server) return;
            int award = 0;
            try { var m = __instance.GetType().GetMethod("GetMercenaryAwardFactor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); if (m != null) award = Convert.ToInt32(m.Invoke(__instance, null)); } catch { }
            MercSend("player-asks", award);
        }
        public static bool MercVerifyPre()
        {
            if (Server) return true;
            MercSend("lord-offers", 50);
            return false;   // the game's own version cannot work in Coop (it changes the kingdom only on this PC); the server does it
        }
        static void MercSend(string via, int award)
        {
            try
            {
                var now = DateTime.UtcNow;
                if ((now - mercSentAt).TotalSeconds < 3) return;
                mercSentAt = now;
                var clan = CClan.PlayerClan; var other = CHero.OneToOneConversationHero;
                var k = other != null && other.Clan != null ? other.Clan.Kingdom : null;
                if (clan == null || k == null) { Battle.AddDiag("MERC accept clicked without clan/kingdom", via); return; }
                var host = Slots.LastHost; var cid = Battle.MyControllerId();
                Battle.AddDiag("MERC accept clicked: " + clan.StringId + " -> " + k.StringId + " (" + via + ")", "award " + award);
                if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(cid)) return;
                var d = new Dictionary<string, object>();
                d["cid"] = cid; d["clan"] = clan.StringId; d["kingdom"] = k.StringId; d["award"] = award; d["via"] = via;
                var body = Jw.Write(d); var url = "http://" + host + ":4201/merc";
                var th = new System.Threading.Thread(() =>
                {
                    try
                    {
                        var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                        req.Method = "POST"; req.ServicePoint.Expect100Continue = false; req.KeepAlive = false; req.Timeout = 5000; req.ReadWriteTimeout = 5000; req.ContentType = "application/json";
                        var b = Encoding.UTF8.GetBytes(body); req.ContentLength = b.Length;
                        using (var st = req.GetRequestStream()) st.Write(b, 0, b.Length);
                        using (var resp = req.GetResponse()) { }
                    }
                    catch (Exception e) { Battle.AddDiag("MERC request to the server failed", e.Message); }
                });
                th.IsBackground = true; th.Start();
            }
            catch (Exception e) { Battle.AddDiag("MERC accept error", e.GetType().Name + ": " + e.Message); }
        }

        // server: Coop's own request arrived
        public static void MercCoopSeenPost()
        {
            if (!Server) return;
            mercCoopSeen = DateTime.UtcNow;
            Log.W("Mercenary: Coop's request arrived from a player's game");
        }

        // server, gateway thread: a request from a player's game (only from the address that player is connected from)
        public static object GatewayMerc(string body, string ip)
        {
            var r = new Dictionary<string, object>(); r["ok"] = false;
            try
            {
                var b = Mj.Parse(body ?? "") as Dictionary<string, object>;
                if (b == null) return r;
                var cid = Mj.S(b, "cid", "").Trim();
                if (cid.Length == 0 || cid.Length > 40) return r;
                var known = AdminHost.OnlineIp(cid);
                if (known.Length == 0 || known != ip) { Log.W("Mercenary: request for " + cid + " from " + ip + " ignored (player online from " + (known.Length > 0 ? known : "nowhere") + ")"); r["note"] = "not online from this address"; return r; }
                var q = new MercReq { Cid = cid, Clan = Mj.S(b, "clan", ""), Kingdom = Mj.S(b, "kingdom", ""), Via = Mj.S(b, "via", ""), Award = (int)Mj.N(b, "award", 0), At = DateTime.UtcNow };
                if (q.Award <= 0 || q.Award > 1000) q.Award = 50;
                lock (mercQueue) { if (mercQueue.Count < 50) mercQueue.Add(q); }
                Log.W("Mercenary: " + AdminHost.NameOf(cid) + " accepted service with kingdom " + q.Kingdom + " (" + q.Via + ", award " + q.Award + ")");
                r["ok"] = true;
            }
            catch (Exception e) { Log.W("Mercenary gateway: " + e.Message); }
            return r;
        }

        // server, game thread (Tick): apply what Coop did not
        static void MercTick(DateTime now)
        {
            List<MercReq> due = null;
            lock (mercQueue)
            {
                for (int i = mercQueue.Count - 1; i >= 0; i--)
                    if ((now - mercQueue[i].At).TotalSeconds >= 4) { if (due == null) due = new List<MercReq>(); due.Add(mercQueue[i]); mercQueue.RemoveAt(i); }
            }
            if (due == null) return;
            foreach (var q in due)
            {
                var who = AdminHost.NameOf(q.Cid);
                var hero = AdminHost.HeroOfController(q.Cid) as CHero;
                if (hero == null) { Log.W("Mercenary: " + who + ": his hero was not found"); continue; }
                var clan = hero.Clan;
                if (clan == null || clan.StringId != q.Clan) { Log.W("Mercenary: " + who + ": clan " + q.Clan + " is not his clan"); continue; }
                CKingdom k = null;
                foreach (var x in CKingdom.All) if (x != null && x.StringId == q.Kingdom) { k = x; break; }
                if (k == null || k.IsEliminated) { Log.W("Mercenary: " + who + ": kingdom " + q.Kingdom + " not found"); continue; }
                if (clan.Kingdom == k) { Log.W("Mercenary: " + clan.Name + " is in " + k.Name + " now (" + (clan.IsUnderMercenaryService ? "mercenary" : "vassal") + ") - Coop applied it"); continue; }
                if (GameRules.Active("mercJoin") == null) { Log.W("Mercenary: " + who + " -> " + k.Name + ": Coop did not apply it and the Studio rule «mercJoin» is off - left as it is"); continue; }
                string why = null;
                int capMax; bool capMercs; int inK;
                if (clan.Kingdom != null) why = "the clan is already in " + clan.Kingdom.Name;
                else if (KingdomFull(k, out capMax, out capMercs, out inK)) why = "the kingdom is full: " + inK + " of " + capMax + " clans (Coodsz maxClansPerKingdom" + (capMercs ? ", mercenaries counted" : "") + ")";
                else if (clan.Leader != hero) why = "only the clan leader can do this";
                else if (clan.Tier < Cmp().Models.ClanTierModel.MercenaryEligibleTier) why = "clan tier " + clan.Tier + " is too low";
                else if (clan.Settlements != null && clan.Settlements.Count > 0) why = "a clan that owns a settlement is not a mercenary";
                if (why != null)
                {
                    Log.W("Mercenary: " + who + " -> " + k.Name + " refused: " + why);
                    try { AdminHost.TellHero(hero, "Mercenary service refused: " + why + " — اتعمل رفض للانضمام كمرتزقة"); } catch { }
                    continue;
                }
                TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByJoinFactionAsMercenary(clan, k, default(TaleWorlds.CampaignSystem.CampaignTime), q.Award, true);
                if (clan.Kingdom == k)
                {
                    try { TaleWorlds.CampaignSystem.Actions.GainKingdomInfluenceAction.ApplyForJoiningFaction(hero, 5f); } catch { }
                    Log.W("Mercenary: " + who + " (" + clan.Name + ") joined " + k.Name + " as mercenary - applied by Aurelion (Coop's request " + ((now - mercCoopSeen).TotalSeconds < 30 ? "arrived but did not apply" : "never arrived") + ")");
                    try { AdminHost.TellHero(hero, "You now serve " + k.Name + " as a mercenary — انضميت كمرتزق مع " + k.Name); } catch { }
                }
                else Log.W("Mercenary: " + who + " -> " + k.Name + ": the join did not stick (clan kingdom: " + (clan.Kingdom != null ? clan.Kingdom.Name.ToString() : "none") + ")");
            }
        }
        // ------------------------------------------------------------------------------------------------ vassal oath (v8)
        sealed class VassalReq { public string Cid, Clan, Kingdom; public DateTime At; }
        static readonly List<VassalReq> vassalQueue = new List<VassalReq>();
        static DateTime vassalSentAt = DateTime.MinValue;

        // players' games: the oath was accepted (runs before Coop's own prefix, which still sends Coop's request)
        public static void VassalAcceptPre()
        {
            if (Server) return;
            try
            {
                var now = DateTime.UtcNow;
                if ((now - vassalSentAt).TotalSeconds < 3) return;
                vassalSentAt = now;
                var clan = CClan.PlayerClan; var other = CHero.OneToOneConversationHero;
                var k = other != null && other.Clan != null ? other.Clan.Kingdom : null;
                if (clan == null || k == null) { Battle.AddDiag("VASSAL oath without clan/kingdom", ""); return; }
                var host = Slots.LastHost; var cid = Battle.MyControllerId();
                Battle.AddDiag("VASSAL oath: " + clan.StringId + " -> " + k.StringId, clan.IsUnderMercenaryService ? "was mercenary here" : "no mercenary here");
                if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(cid)) return;
                var d = new Dictionary<string, object>();
                d["cid"] = cid; d["clan"] = clan.StringId; d["kingdom"] = k.StringId;
                var body = Jw.Write(d); var url = "http://" + host + ":4201/vassal";
                var th = new System.Threading.Thread(() =>
                {
                    try
                    {
                        var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                        req.Method = "POST"; req.ServicePoint.Expect100Continue = false; req.KeepAlive = false; req.Timeout = 5000; req.ReadWriteTimeout = 5000; req.ContentType = "application/json";
                        var b = Encoding.UTF8.GetBytes(body); req.ContentLength = b.Length;
                        using (var st = req.GetRequestStream()) st.Write(b, 0, b.Length);
                        using (var resp = req.GetResponse()) { }
                    }
                    catch (Exception e) { Battle.AddDiag("VASSAL request to the server failed", e.Message); }
                });
                th.IsBackground = true; th.Start();
            }
            catch (Exception e) { Battle.AddDiag("VASSAL oath error", e.GetType().Name + ": " + e.Message); }
        }

        // server, gateway thread (only from the address that player is connected from)
        public static object GatewayVassal(string body, string ip)
        {
            var r = new Dictionary<string, object>(); r["ok"] = false;
            try
            {
                var b = Mj.Parse(body ?? "") as Dictionary<string, object>;
                if (b == null) return r;
                var cid = Mj.S(b, "cid", "").Trim();
                if (cid.Length == 0 || cid.Length > 40) return r;
                var known = AdminHost.OnlineIp(cid);
                if (known.Length == 0 || known != ip) { Log.W("Vassal: request for " + cid + " from " + ip + " ignored (player online from " + (known.Length > 0 ? known : "nowhere") + ")"); r["note"] = "not online from this address"; return r; }
                var q = new VassalReq { Cid = cid, Clan = Mj.S(b, "clan", ""), Kingdom = Mj.S(b, "kingdom", ""), At = DateTime.UtcNow };
                lock (vassalQueue) { if (vassalQueue.Count < 50) vassalQueue.Add(q); }
                Log.W("Vassal: " + AdminHost.NameOf(cid) + " swore the oath to kingdom " + q.Kingdom);
                r["ok"] = true;
            }
            catch (Exception e) { Log.W("Vassal gateway: " + e.Message); }
            return r;
        }

        // server, game thread (Tick): 4 s after the oath, make sure the clan is a vassal and every game knows it
        static void VassalTick(DateTime now)
        {
            List<VassalReq> due = null;
            lock (vassalQueue)
            {
                for (int i = vassalQueue.Count - 1; i >= 0; i--)
                    if ((now - vassalQueue[i].At).TotalSeconds >= 4) { if (due == null) due = new List<VassalReq>(); due.Add(vassalQueue[i]); vassalQueue.RemoveAt(i); }
            }
            if (due == null) return;
            foreach (var q in due)
            {
                var who = AdminHost.NameOf(q.Cid);
                var hero = AdminHost.HeroOfController(q.Cid) as CHero;
                if (hero == null) { Log.W("Vassal: " + who + ": his hero was not found"); continue; }
                var clan = hero.Clan;
                if (clan == null || clan.StringId != q.Clan) { Log.W("Vassal: " + who + ": clan " + q.Clan + " is not his clan"); continue; }
                CKingdom k = null;
                foreach (var x in CKingdom.All) if (x != null && x.StringId == q.Kingdom) { k = x; break; }
                if (k == null || k.IsEliminated) { Log.W("Vassal: " + who + ": kingdom " + q.Kingdom + " not found"); continue; }
                if (clan.Kingdom == k && !clan.IsUnderMercenaryService)
                {
                    // a vassal on the server: Coop applied it now, or did it before and the player's game missed it
                    MercFlagToAll(clan, false);
                    Log.W("Vassal: " + who + " (" + clan.Name + ") is a vassal of " + k.Name + " on the server - the state was sent to every game");
                    try { AdminHost.TellHero(hero, "You are a vassal of " + k.Name + " — إنت دلوقتي تابع (قائد) في " + k.Name); } catch { }
                    continue;
                }
                if (GameRules.Active("vassalJoin") == null) { Log.W("Vassal: " + who + " -> " + k.Name + ": Coop did not apply it and the Studio rule «vassalJoin» is off - left as it is"); continue; }
                string why = null;
                int capMax; bool capMercs; int inK;
                if (clan.Leader != hero) why = "only the clan leader can swear the oath";
                else if (clan.Tier < Cmp().Models.ClanTierModel.VassalEligibleTier) why = "clan tier " + clan.Tier + " is too low (needs " + Cmp().Models.ClanTierModel.VassalEligibleTier + ")";
                else if (clan.Kingdom != null && clan.Kingdom != k) why = "the clan is in another kingdom (" + clan.Kingdom.Name + ")";
                else if (clan.Kingdom == null && KingdomFull(k, out capMax, out capMercs, out inK)) why = "the kingdom is full: " + inK + " of " + capMax + " clans (Coodsz maxClansPerKingdom" + (capMercs ? ", mercenaries counted" : "") + ")";
                if (why != null)
                {
                    Log.W("Vassal: " + who + " -> " + k.Name + " refused: " + why);
                    try { AdminHost.TellHero(hero, "Vassal oath refused: " + why + " — اتعمل رفض للتحويل لتابع"); } catch { }
                    continue;
                }
                bool wasMerc = clan.Kingdom == k;   // here: in this kingdom and still a mercenary
                if (wasMerc) TaleWorlds.CampaignSystem.Actions.EndMercenaryServiceAction.EndByBecomingVassal(clan);
                else TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByJoinToKingdom(clan, k, default(TaleWorlds.CampaignSystem.CampaignTime), true);
                if (clan.Kingdom == k && !clan.IsUnderMercenaryService)
                {
                    MercFlagToAll(clan, false);
                    try { TaleWorlds.CampaignSystem.Actions.GainKingdomInfluenceAction.ApplyForJoiningFaction(hero, 5f); } catch { }
                    Log.W("Vassal: " + who + " (" + clan.Name + ") is now a vassal of " + k.Name + (wasMerc ? " (was a mercenary)" : " (joined)") + " - applied by Aurelion");
                    try { AdminHost.TellHero(hero, "You are now a vassal of " + k.Name + " — بقيت تابع (قائد) في " + k.Name); } catch { }
                }
                else Log.W("Vassal: " + who + " -> " + k.Name + ": it did not stick (clan kingdom: " + (clan.Kingdom != null ? clan.Kingdom.Name.ToString() : "none") + ", mercenary " + clan.IsUnderMercenaryService + ")");
            }
        }

        // server: Coop's own message that sets a clan's "mercenary" flag on every player's game
        static object vOm, vNet; static MethodInfo vTryGetId, vSendAll; static ConstructorInfo vMercMsg;
        static void MercFlagToAll(CClan clan, bool merc)
        {
            try
            {
                if (vOm == null) vOm = AdminHost.Resolve("GameInterface.Services.ObjectManager.IObjectManager");
                if (vNet == null) vNet = AdminHost.Resolve("Common.Network.INetwork");
                if (vOm == null || vNet == null) { Log.W("Vassal: Coop's services not found, the state was not sent"); return; }
                if (vTryGetId == null)
                {
                    var it = vOm.GetType().GetInterfaces().First(i => i.FullName == "GameInterface.Services.ObjectManager.IObjectManager");
                    vTryGetId = it.GetMethods().First(m => m.Name == "TryGetId" && !m.IsGenericMethod && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(object));
                    var ni = vNet.GetType().GetInterfaces().First(i => i.FullName == "Common.Network.INetwork");
                    vSendAll = ni.GetMethods().First(m => m.Name == "SendAll" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "IMessage");
                }
                if (vMercMsg == null)
                {
                    var t = Battle.FindType("GameInterface", "GameInterface.Services.Clans.Messages.NetworkClanMercenaryServiceChanged");
                    vMercMsg = t == null ? null : t.GetConstructor(new[] { typeof(string), typeof(bool) });
                    if (vMercMsg == null) { Log.W("Vassal: NetworkClanMercenaryServiceChanged changed shape, the state was not sent"); return; }
                }
                var a = new object[] { clan, null };
                var id = (bool)vTryGetId.Invoke(vOm, a) ? a[1] as string : null;
                if (string.IsNullOrEmpty(id)) { Log.W("Vassal: no Coop id for clan " + clan.StringId); return; }
                vSendAll.Invoke(vNet, new object[] { vMercMsg.Invoke(new object[] { id, merc }) });
            }
            catch (Exception e) { Log.W("Vassal: sending the state failed: " + (e.InnerException ?? e).Message); }
        }

        static TaleWorlds.CampaignSystem.Campaign Cmp() { return TaleWorlds.CampaignSystem.Campaign.Current; }

        // v4 (05/12): the same limit Coodsz Server Tools puts on kingdoms (CoopData\DedicatedServer\coodsz-server-tools.json
        // "maxClansPerKingdom", "countMercenaries"), so our mercenary fallback never lets a clan into a kingdom that
        // Coodsz would refuse. 0 or no file = no limit. Re-read every 60 s.
        static DateTime coodszNext = DateTime.MinValue; static int coodszMax; static bool coodszMercs = true;
        static void CoodszLoad()
        {
            if (DateTime.UtcNow < coodszNext) return;
            coodszNext = DateTime.UtcNow.AddSeconds(60);
            try
            {
                var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "CoopData", "DedicatedServer", "coodsz-server-tools.json");
                if (!File.Exists(f)) { coodszMax = 0; return; }
                var d = Mj.Parse(File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object>;
                coodszMax = (int)Mj.N(d, "maxClansPerKingdom", 0);
                coodszMercs = Mj.B(d, "countMercenaries", true);
            }
            catch (Exception e) { Log.W("Mercenary: coodsz-server-tools.json: " + e.Message); }
        }
        internal static bool KingdomFull(CKingdom k, out int max, out bool mercs, out int count)
        {
            CoodszLoad();
            max = coodszMax; mercs = coodszMercs; count = 0;
            if (k == null || max <= 0) return false;
            foreach (var c in k.Clans)
            {
                if (c == null || c.IsEliminated) continue;
                if (!mercs && c.IsUnderMercenaryService) continue;
                count++;
            }
            return count >= max;
        }

        // ------------------------------------------------------------------------------------------------ gateway
        // server (gateway thread): the shields for players' games; client: take them in
        public static object GatewayState()
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in shields) d[kv.Key] = Iso(kv.Value);
            return d;
        }
        public static void ClientState(Dictionary<string, object> d)
        {
            if (Server || d == null) return;
            var m = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            foreach (var kv in d) { var t = Utc(Convert.ToString(kv.Value, CultureInfo.InvariantCulture)); if (t != DateTime.MinValue) m[kv.Key] = t; }
            shields = m;
        }
    }
}

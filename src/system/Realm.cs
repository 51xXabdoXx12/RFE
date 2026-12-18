// ============================================================================================================
//  Realm.cs (v3, 10/12/2026: orders war / peace {kingdom, other} between two AI-ruled kingdoms; v2, 09/12/2026: orders repair-preview / repair / repair-stop go to WorldRepair.cs; v1, 08/12/2026) — the Studio's kingdoms page: full picture of kingdoms, clans and fiefs, and the
//  owner's orders. Server only.
//
//  State (every 60 s, and right after an order): Admin\state\realm.json
//    kingdoms: id, name, culture, eliminated, ruler clan/hero, clans, fiefs, strength, wars
//    clans:    id, name, kingdom, leader, tier, mercenary, player, minor, eliminated, lords, fiefs
//    fiefs:    id, name, town/castle, owner clan, kingdom, culture, garrison (men, by tier 1..7), militia,
//              prosperity, food, keepFree, under siege
//    cultures: the main cultures (for new garrison troops)
//  Orders (Studio writes Admin\commands\*.json {"action":"realm","op":...}; AdminHost runs them on the game thread):
//    revive    {kingdom, clan}                    a destroyed kingdom comes back, ruled by that clan
//    dissolve  {kingdom}                          every AI clan leaves; the empty kingdom ends
//    create    via Coop's own command (coop.debug.kingdom.create), run from the Studio
//    move-clan {clan, kingdom ("" = none), as: vassal|mercenary}
//    ruler     {kingdom, clan}                    that clan (already in the kingdom) rules it
//    give-fief {fief, clan}                       a town/castle (with its villages) goes to that clan
//    garrison  {fief, mode: add|remove|set|retier, count, minTier, maxTier, culture}
//              add: +count troops of the culture's lines, tier min..max, spread evenly
//              remove: -count, lowest tiers first; set: add/remove to reach count
//              retier: every troop below minTier is replaced by the same number of min..max troops
//  Real players' clans are never moved, given to, or touched by "dissolve"; giving a fief to a player's clan is
//  refused unless "allowPlayer": true is in the order (KingdomRules' "no fiefs for players" stays in force).
// ============================================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CHero = TaleWorlds.CampaignSystem.Hero;
using CClan = TaleWorlds.CampaignSystem.Clan;
using CKingdom = TaleWorlds.CampaignSystem.Kingdom;
using CSettlement = TaleWorlds.CampaignSystem.Settlements.Settlement;
using CChar = TaleWorlds.CampaignSystem.CharacterObject;
using CCulture = TaleWorlds.CampaignSystem.CultureObject;

namespace Aurelion.Core
{
    public static class Realm
    {
        public const string Version = "4";
        static DateTime nextExport = DateTime.MinValue;
        static string StateFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "realm.json"); } }
        static string ReviveFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "kingdom-revive.json"); } }

        public static void Tick()
        {
            try { WorldRepair.Recover(); } catch (Exception e) { Log.W("Repair recovery: " + (e.InnerException ?? e).Message); }
            try { WorldRepair.Tick(); } catch (Exception e) { Log.W("Repair tick: " + (e.InnerException ?? e).Message); }
            var now = DateTime.UtcNow;
            if (now < nextExport) return;
            nextExport = now.AddSeconds(60);
            try { Export(); } catch (Exception e) { Log.W("Realm: realm.json: " + (e.InnerException ?? e).Message); }
        }

        static string Nm(object o) { try { return o == null ? "" : o.ToString(); } catch { return ""; } }
        static bool PlayerClan(CClan c) { return KingdomRules.IsPlayerClanPublic(c); }

        static HashSet<string> FreeList()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(ReviveFile)) return set;
                var cfg = Mj.Parse(File.ReadAllText(ReviveFile, Encoding.UTF8)) as Dictionary<string, object>;
                object fo; if (cfg != null && cfg.TryGetValue("keepFree", out fo) && fo is IEnumerable && !(fo is string))
                    foreach (var o in (IEnumerable)fo) set.Add(Convert.ToString(o, CultureInfo.InvariantCulture));
            }
            catch { }
            return set;
        }

        static void Export()
        {
            var cmp = TaleWorlds.CampaignSystem.Campaign.Current;
            if (cmp == null) return;
            var free = FreeList();
            var kingdoms = new List<object>(); var clans = new List<object>(); var fiefs = new List<object>();
            foreach (var k in CKingdom.All)
            {
                if (k == null) continue;
                var d = new Dictionary<string, object>();
                d["id"] = k.StringId; d["name"] = Nm(k.Name); d["culture"] = k.Culture == null ? "" : k.Culture.StringId;
                d["eliminated"] = k.IsEliminated;
                d["rulerClan"] = k.RulingClan == null ? "" : k.RulingClan.StringId;
                d["ruler"] = k.Leader == null ? "" : Nm(k.Leader.Name);
                d["clans"] = k.Clans.Where(c => c != null && !c.IsEliminated).Select(c => (object)c.StringId).ToList();
                d["fiefs"] = k.Settlements.Count(s => s != null && (s.IsTown || s.IsCastle));
                double str = 0; try { var sp = k.GetType().GetProperty("CurrentTotalStrength") ?? k.GetType().GetProperty("TotalStrength"); if (sp != null) str = Convert.ToDouble(sp.GetValue(k, null)); } catch { }
                d["strength"] = Math.Round(str);
                var wars = new List<object>();
                foreach (var o in CKingdom.All) { try { if (o != null && o != k && !o.IsEliminated && k.IsAtWarWith(o)) wars.Add(o.StringId); } catch { } }
                d["wars"] = wars;
                kingdoms.Add(d);
            }
            foreach (var c in CClan.All)
            {
                if (c == null || c.IsBanditFaction) continue;
                var d = new Dictionary<string, object>();
                d["id"] = c.StringId; d["name"] = Nm(c.Name); d["kingdom"] = c.Kingdom == null ? "" : c.Kingdom.StringId;
                d["leader"] = c.Leader == null ? "" : Nm(c.Leader.Name); d["leaderId"] = c.Leader == null ? "" : c.Leader.StringId;
                d["tier"] = c.Tier; d["mercenary"] = c.IsUnderMercenaryService; d["player"] = PlayerClan(c);
                bool minor = false; try { minor = c.IsMinorFaction; } catch { }
                d["minor"] = minor; d["eliminated"] = c.IsEliminated;
                d["culture"] = c.Culture == null ? "" : c.Culture.StringId;
                d["lords"] = c.Heroes.Count(h => h != null && h.IsAlive && !h.IsChild);
                d["fiefs"] = c.Settlements.Where(s => s != null && (s.IsTown || s.IsCastle)).Select(s => (object)s.StringId).ToList();
                clans.Add(d);
            }
            foreach (var s in CSettlement.All)
            {
                if (s == null || !(s.IsTown || s.IsCastle) || s.Town == null) continue;
                var d = new Dictionary<string, object>();
                d["id"] = s.StringId; d["name"] = Nm(s.Name); d["type"] = s.IsTown ? "town" : "castle";
                d["owner"] = s.OwnerClan == null ? "" : s.OwnerClan.StringId;
                d["kingdom"] = s.MapFaction is CKingdom ? ((CKingdom)s.MapFaction).StringId : "";
                d["culture"] = s.Culture == null ? "" : s.Culture.StringId;
                int men = 0; var tiers = new int[8];
                try
                {
                    var gp = s.Town.GarrisonParty;
                    if (gp != null)
                        foreach (var e in gp.MemberRoster.GetTroopRoster())
                        {
                            if (e.Character == null || e.Character.IsHero) continue;
                            men += e.Number; tiers[Math.Max(0, Math.Min(7, e.Character.Tier))] += e.Number;
                        }
                }
                catch { }
                d["garrison"] = men; d["tiers"] = tiers.Select(x => (object)x).ToList();
                double mil = 0, pro = 0, food = 0; try { mil = s.Militia; pro = s.Town.Prosperity; food = s.Town.FoodStocks; } catch { }
                d["militia"] = Math.Round(mil); d["prosperity"] = Math.Round(pro); d["food"] = Math.Round(food);
                d["keepFree"] = free.Contains(s.StringId);
                d["siege"] = s.SiegeEvent != null;
                fiefs.Add(d);
            }
            var cultures = new List<object>();
            foreach (var cu in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<CCulture>())
                if (cu != null && cu.IsMainCulture) cultures.Add(cu.StringId);
            var root = new Dictionary<string, object>();
            root["at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            root["kingdoms"] = kingdoms; root["clans"] = clans; root["fiefs"] = fiefs; root["cultures"] = cultures;
            var f = StateFile;
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(f + ".tmp", Jw.Write(root), new UTF8Encoding(false));
            if (File.Exists(f)) File.Delete(f);
            File.Move(f + ".tmp", f);
        }

        static CKingdom K(string id) { foreach (var k in CKingdom.All) if (k != null && k.StringId == id) return k; return null; }
        static CClan C(string id) { foreach (var c in CClan.All) if (c != null && c.StringId == id) return c; return null; }

        // ------------------------------------------------------------------------------------------------ orders
        public static string Run(Dictionary<string, object> c, out bool ok)
        {
            ok = false;
            if (TaleWorlds.CampaignSystem.Campaign.Current == null) return "الحملة مش شغالة";
            var op = Mj.S(c, "op", "");
            string r;
            switch (op)
            {
                case "revive": r = Revive(Mj.S(c, "kingdom", ""), Mj.S(c, "clan", ""), out ok); break;
                case "dissolve": r = Dissolve(Mj.S(c, "kingdom", ""), out ok); break;
                case "move-clan": r = MoveClan(Mj.S(c, "clan", ""), Mj.S(c, "kingdom", ""), Mj.S(c, "as", "vassal"), out ok); break;
                case "ruler": r = Ruler(Mj.S(c, "kingdom", ""), Mj.S(c, "clan", ""), out ok); break;
                case "give-fief": r = GiveFief(Mj.S(c, "fief", ""), Mj.S(c, "clan", ""), Mj.B(c, "allowPlayer", false), out ok); break;
                case "garrison": r = Garrison(c, out ok); break;
                case "war": r = War(Mj.S(c, "kingdom", ""), Mj.S(c, "other", ""), out ok); break;      // v3 (10/12)
                case "peace": r = Peace(Mj.S(c, "kingdom", ""), Mj.S(c, "other", ""), out ok); break;
                case "save-stats": r = SaveStats.Run(out ok); break;   // 10/12: what the save is made of (read only)
                case "repair-preview": r = WorldRepair.Preview(c, out ok); break;   // v2: «إصلاح العالم» (WorldRepair.cs)
                case "repair": r = WorldRepair.Start(c, out ok); break;
                case "repair-stop": r = WorldRepair.Stop(out ok); break;
                case "ages-resync": r = Life.ResyncAges(out ok); break;
                case "player-age":   // v4: the owner sets a real player's age (it becomes his chosen age, HeroAges v2)
                    {
                        double age = Mj.N(c, "age", double.NaN);
                        r = HeroAges.SetChosen(Mj.S(c, "hero", ""), age, Mj.B(c, "reset", false), out ok);
                        break;
                    }   // v3: every hero's birthday sent to the players again
                default: r = "أمر ممالك مش معروف: " + op; break;
            }
            Log.W("Realm: " + op + " -> " + r);
            nextExport = DateTime.MinValue;   // fresh realm.json at the next tick
            return r;
        }

        static string Revive(string kid, string cid, out bool ok)
        {
            ok = false;
            var k = K(kid); var rc = C(cid);
            if (k == null) return "المملكة مش موجودة: " + kid;
            if (rc == null || rc.IsEliminated) return "العشيرة مش موجودة أو انتهت: " + cid;
            if (PlayerClan(rc)) return "دي عشيرة لاعب، مش هتحكم مملكة من هنا";
            if (rc.Leader == null || !rc.Leader.IsAlive) return "العشيرة مالهاش قائد عايش";
            if (rc.Kingdom != null && rc.Kingdom != k) return rc.Name + " في مملكة تانية (" + rc.Kingdom.Name + "): انقلها الأول";
            if (k.IsEliminated) k.ReactivateKingdom();
            if (rc.Kingdom != k) TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByJoinToKingdom(rc, k, default(TaleWorlds.CampaignSystem.CampaignTime), true);
            k.RulingClan = rc;
            ok = !k.IsEliminated && rc.Kingdom == k;
            return ok ? "✓ " + k.Name + " رجعت، وبيحكمها " + rc.Name : "اللعبة ما قبلتش (المملكة " + (k.IsEliminated ? "لسه منتهية" : "شغالة") + "، العشيرة في " + (rc.Kingdom == null ? "مفيش" : rc.Kingdom.Name.ToString()) + ")";
        }

        // v3 (10/12): war and peace between two kingdoms from the Studio. The game's own actions (DeclareWarAction /
        // MakePeaceAction); Coop sends the change to every player. A kingdom ruled by a real player's clan is left to
        // its player (he decides his wars in the game).
        static string WarPeaceCheck(string kid, string oid, out CKingdom k, out CKingdom o)
        {
            k = K(kid); o = K(oid);
            if (k == null || k.IsEliminated) return "المملكة مش موجودة أو منتهية: " + kid;
            if (o == null || o.IsEliminated) return "المملكة التانية مش موجودة أو منتهية: " + oid;
            if (k == o) return "نفس المملكة";
            if (k.RulingClan != null && PlayerClan(k.RulingClan)) return k.Name + " بيحكمها لاعب: هو اللي بيقرر حروبه من اللعبة";
            if (o.RulingClan != null && PlayerClan(o.RulingClan)) return o.Name + " بيحكمها لاعب: هو اللي بيقرر حروبه من اللعبة";
            return null;
        }
        static string War(string kid, string oid, out bool ok)
        {
            ok = false; CKingdom k, o;
            var bad = WarPeaceCheck(kid, oid, out k, out o); if (bad != null) return bad;
            if (k.IsAtWarWith(o)) { ok = true; return k.Name + " و" + o.Name + " في حرب أصلاً"; }
            TaleWorlds.CampaignSystem.Actions.DeclareWarAction.ApplyByDefault(k, o);
            ok = k.IsAtWarWith(o);
            return ok ? "✓ " + k.Name + " أعلنت الحرب على " + o.Name : "اللعبة ما قبلتش إعلان الحرب";
        }
        static string Peace(string kid, string oid, out bool ok)
        {
            ok = false; CKingdom k, o;
            var bad = WarPeaceCheck(kid, oid, out k, out o); if (bad != null) return bad;
            if (!k.IsAtWarWith(o)) { ok = true; return k.Name + " و" + o.Name + " مش في حرب أصلاً"; }
            TaleWorlds.CampaignSystem.Actions.MakePeaceAction.Apply(k, o);
            ok = !k.IsAtWarWith(o);
            return ok ? "✓ سلام بين " + k.Name + " و" + o.Name : "اللعبة ما قبلتش السلام";
        }

        static string Dissolve(string kid, out bool ok)
        {
            ok = false;
            var k = K(kid);
            if (k == null) return "المملكة مش موجودة: " + kid;
            if (k.IsEliminated) return "المملكة منتهية أصلاً";
            int left = 0, kept = 0;
            foreach (var c in k.Clans.ToList())
            {
                if (c == null || c.IsEliminated) continue;
                if (PlayerClan(c)) { kept++; continue; }
                if (c.IsUnderMercenaryService) TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByLeaveKingdomAsMercenary(c, true);
                else TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByLeaveKingdom(c, true);
                left++;
            }
            ok = true;
            return "✓ " + left + " عشيرة خرجت من " + k.Name + (kept > 0 ? " (" + kept + " عشيرة لاعبين فضلت: انقلها بنفسك)" : "") + (k.IsEliminated ? "، والمملكة انتهت" : "، والمملكة هتنتهي لما تفضى");
        }

        static string MoveClan(string cid, string kid, string how, out bool ok)
        {
            ok = false;
            var c = C(cid);
            if (c == null || c.IsEliminated) return "العشيرة مش موجودة: " + cid;
            if (PlayerClan(c)) return "دي عشيرة لاعب: اللاعب بينضم بنفسه من اللعبة";
            var k = kid.Length == 0 ? null : K(kid);
            if (kid.Length > 0 && (k == null || k.IsEliminated)) return "المملكة مش موجودة أو منتهية: " + kid;
            if (c.Kingdom == k) { ok = true; return "العشيرة فيها أصلاً"; }
            if (c.Kingdom != null && c.Kingdom.RulingClan == c) return c.Name + " بتحكم " + c.Kingdom.Name + ": غيّر الحاكم الأول";
            if (c.Kingdom != null)
            {
                if (c.IsUnderMercenaryService) TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByLeaveKingdomAsMercenary(c, true);
                else TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByLeaveKingdom(c, true);
            }
            if (k != null)
            {
                if (how == "mercenary") TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByJoinFactionAsMercenary(c, k, default(TaleWorlds.CampaignSystem.CampaignTime), 50, true);
                else TaleWorlds.CampaignSystem.Actions.ChangeKingdomAction.ApplyByJoinToKingdom(c, k, default(TaleWorlds.CampaignSystem.CampaignTime), true);
            }
            ok = c.Kingdom == k;
            return ok ? "✓ " + c.Name + (k == null ? " بقت مستقلة" : " دخلت " + k.Name + (how == "mercenary" ? " كمرتزقة" : " كتابعة")) : "اللعبة ما قبلتش النقل";
        }

        static string Ruler(string kid, string cid, out bool ok)
        {
            ok = false;
            var k = K(kid); var c = C(cid);
            if (k == null || c == null) return "المملكة أو العشيرة مش موجودة";
            if (c.Kingdom != k) return c.Name + " مش في " + k.Name;
            if (c.IsUnderMercenaryService) return "المرتزقة ما بيحكموش";
            if (PlayerClan(c)) return "حكم لاعب لمملكة بيتعمل من اللعبة نفسها";
            k.RulingClan = c;
            ok = k.RulingClan == c;
            return ok ? "✓ " + c.Name + " بقت بتحكم " + k.Name : "اللعبة ما قبلتش";
        }

        static string GiveFief(string fid, string cid, bool allowPlayer, out bool ok)
        {
            ok = false;
            var s = CSettlement.Find(fid); var c = C(cid);
            if (s == null || !(s.IsTown || s.IsCastle)) return "مدينة/قلعة مش موجودة: " + fid;
            if (c == null || c.IsEliminated || c.Leader == null || !c.Leader.IsAlive) return "العشيرة مش موجودة أو مالهاش قائد";
            if (PlayerClan(c) && !allowPlayer) return "دي عشيرة لاعب، والقاعدة إن اللاعبين ما ياخدوش إقطاعيات";
            if (s.SiegeEvent != null || (s.Party != null && s.Party.MapEvent != null)) return s.Name + " تحت حصار أو في معركة دلوقتي، جرّب بعدين";
            if (s.OwnerClan == c) { ok = true; return "هي بتاعتها أصلاً"; }
            var from = s.OwnerClan == null ? "-" : s.OwnerClan.Name.ToString();
            KingdomRules.AdminBypass = true;
            try { TaleWorlds.CampaignSystem.Actions.ChangeOwnerOfSettlementAction.ApplyByDefault(c.Leader, s); }
            finally { KingdomRules.AdminBypass = false; }
            ok = s.OwnerClan == c;
            return ok ? "✓ " + s.Name + ": " + from + " ← " + c.Name : "اللعبة ما قبلتش";
        }

        static string Garrison(Dictionary<string, object> o, out bool ok)
        {
            ok = false;
            var s = CSettlement.Find(Mj.S(o, "fief", ""));
            if (s == null || s.Town == null) return "مدينة/قلعة مش موجودة";
            var mode = Mj.S(o, "mode", "add");
            int count = (int)Mj.N(o, "count", 0), tmin = (int)Mj.N(o, "minTier", 1), tmax = (int)Mj.N(o, "maxTier", 6);
            if (tmin < 1) tmin = 1; if (tmax > 7) tmax = 7; if (tmax < tmin) tmax = tmin;
            if (count < 0 || count > 20000) return "العدد لازم يبقى من 0 لـ 20000";
            var cul = TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObject<CCulture>(Mj.S(o, "culture", ""));
            if (cul == null) cul = s.Culture;
            if (s.Town.GarrisonParty == null) s.AddGarrisonParty();
            var gp = s.Town.GarrisonParty;
            if (gp == null) return "الحامية مش موجودة";
            var roster = gp.MemberRoster;
            int before = Men(gp);
            int added = 0, removed = 0;
            if (mode == "remove") removed = RemoveLowest(roster, count);
            else if (mode == "set") { int now = Men(gp); if (now > count) removed = RemoveLowest(roster, now - count); else added = Add(roster, cul, tmin, tmax, count - now); }
            else if (mode == "retier")
            {
                int low = 0;
                foreach (var e in roster.GetTroopRoster().ToList())
                    if (e.Character != null && !e.Character.IsHero && e.Character.Tier < tmin) { low += e.Number; roster.AddToCounts(e.Character, -e.Number); }
                removed = low; added = Add(roster, cul, tmin, tmax, low);
            }
            else added = Add(roster, cul, tmin, tmax, count);
            if (added < 0) return "مفيش جنود من التير " + tmin + "-" + tmax + " لثقافة " + (cul == null ? "-" : cul.StringId);
            ok = true;
            return "✓ حامية " + s.Name + ": " + before + " ← " + Men(gp) + " (+" + added + " / -" + removed + ", تير " + tmin + "-" + tmax + ", " + (cul == null ? "-" : cul.StringId) + ")";
        }
        static int Men(TaleWorlds.CampaignSystem.Party.MobileParty gp)
        {
            int n = 0;
            foreach (var e in gp.MemberRoster.GetTroopRoster()) if (e.Character != null && !e.Character.IsHero) n += e.Number;
            return n;
        }
        static int RemoveLowest(TaleWorlds.CampaignSystem.Roster.TroopRoster roster, int count)
        {
            int left = count;
            foreach (var e in roster.GetTroopRoster().Where(x => x.Character != null && !x.Character.IsHero).OrderBy(x => x.Character.Tier).ToList())
            {
                if (left <= 0) break;
                int n = Math.Min(left, e.Number);
                roster.AddToCounts(e.Character, -n);
                left -= n;
            }
            return count - left;
        }
        static int Add(TaleWorlds.CampaignSystem.Roster.TroopRoster roster, CCulture cul, int tmin, int tmax, int count)
        {
            if (count <= 0) return 0;
            var pool = KingdomRules.TierTroopsPublic(cul, tmin, tmax);
            if (pool.Count == 0) return -1;
            int each = count / pool.Count, rest = count - each * pool.Count;
            for (int i = 0; i < pool.Count; i++)
            {
                int n = each + (i < rest ? 1 : 0);
                if (n > 0) roster.AddToCounts(pool[i], n);
            }
            return count;
        }
    }
}

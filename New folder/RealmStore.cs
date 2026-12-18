// =====================================================================================================================
//  system/RealmStore.cs  v2 (14/12/2026: AI food convoys buy food with treasury gold when the granary is empty; any food
//  item delivered goes into the stores; AI escort never under minEscort)  v1 (13/12/2026) — the state's money and food, and the king's convoys. Studio rule "realmStore"
//  (الممالك). Server decides everything; the storage hook also runs on players' games so the town screen shows the same.
//
//  STORES. Towns and castles keep much more food (foodLimitPercent of the game's storage limit), so big garrisons and a
//  bad season do not starve them at once.
//  TREASURY (خزنة المملكة). Every game day each fief of the kingdom pays the realm tax (the king's "tax" law, %) of its
//  daily town tax: the gold leaves the fief owner's clan (the game's own gold action, so every player sees it) and goes
//  into the kingdom's treasury in the ledger.
//  GRANARY (مخزن الدولة, in the capital). Every game day each town of the kingdom whose food is rising and which holds
//  more than granaryFloor% of its storage gives the king's "granary" law (%) of that day's surplus to the state granary.
//  Up to granaryMax food. A reserve beside the treasury.
//  CONVOYS (قوافل الدولة). Order realm.sendConvoy {to, food, gold, goods, escort} — king, treasurer or steward:
//    - leaves from the capital (not while the capital is besieged) to a town or castle of the kingdom (not besieged);
//    - food from the granary, gold from the treasury, goods bought from the capital's market with treasury gold
//      ("grain:200,iron:50");
//    - escort: real soldiers taken from the capital's garrison (best first; the capital keeps at least capitalKeep);
//    - a real party on the map (the game's own custom party, Coop sends it to every player) carrying the cargo in its
//      own inventory: it can be attacked, and what the enemy takes is lost;
//    - on arrival: food into the town's stores (the rest into its market as grain), goods into the market, gold to the
//      fief owner, and the escort joins the garrison (escortJoins) — then the convoy is gone;
//    - if the target falls or is besieged on the way, the convoy turns back to the capital and returns everything;
//    - if it is destroyed, the king's realm is told what was lost.
//  AI rulers send food convoys by themselves to a fief that will run out of food in less than aiFoodDays (once per fief
//  at a time); player rulers are told instead.
//  Ledger: treasury + granary in realm-ledger.json (RealmCore). Convoys on the road: Admin\state\realm-convoys.json.
// =====================================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;
using Res = Aurelion.Core.RealmCommands.Res;
using Ctx = Aurelion.Core.RealmCommands.Ctx;

namespace Aurelion.Core
{
    public static class RealmStore
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static Dictionary<string, object> R() { return GameRules.Active("realmStore"); }
        static double P(Dictionary<string, object> r, string k, double d) { return r == null ? d : Mj.N(r, k, d); }

        // ------------------------------------------------------------ storage hook (server + players' games)
        static Harmony harmony; static bool patched;
        public static void Patch()
        {
            if (patched) return; patched = true;
            try
            {
                harmony = new Harmony("aurelion.realmstore");
                var m = typeof(Town).GetMethod("FoodStocksUpperLimit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (m == null) { Log.W("RealmStore: Town.FoodStocksUpperLimit not found"); return; }
                var hm = new HarmonyMethod(typeof(RealmStore).GetMethod("FoodLimitPost", BindingFlags.Static | BindingFlags.Public)); hm.priority = Priority.Last;
                harmony.Patch(m, null, hm);
                Log.W("RealmStore v" + Version + ": food storage hook on");
            }
            catch (Exception e) { Log.W("RealmStore hook: " + (e.InnerException ?? e).Message); }
        }
        public static void FoodLimitPost(ref int __result)
        {
            try { var r = R(); if (r == null) return; double p = P(r, "foodLimitPercent", 300); if (p > 0 && Math.Abs(p - 100) > 0.01) __result = (int)Math.Round(__result * p / 100.0); } catch { }
        }

        // ------------------------------------------------------------ convoys on the road
        public sealed class Convoy { public string Party = "", Kingdom = "", To = "", From = "", Issuer = ""; public bool Back, Arrived; public double Day; public int Food, Gold, Men; public string Goods = ""; }
        static readonly List<Convoy> convoys = new List<Convoy>();
        public static List<Convoy> Convoys { get { return convoys; } }
        static bool loaded, subscribed, dirty;
        static ItemObject grain;
        static ItemObject Grain() { if (grain == null) try { grain = MBObjectManager.Instance.GetObject<ItemObject>("grain"); } catch { } return grain; }

        static MobileParty FindParty(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var mp in MobileParty.All) if (mp != null && mp.StringId == id) return mp;
            return null;
        }
        static Convoy ConvoyOf(MobileParty mp) { if (mp == null) return null; var id = mp.StringId; return convoys.FirstOrDefault(c => c.Party == id); }

        public static void Tick()
        {
            if (!Battle.ServerMode || Campaign.Current == null) return;
            var r = R(); if (r == null) return;
            if (!loaded) { loaded = true; Load(); }
            if (!subscribed)
            {
                subscribed = true;
                RealmCore.On("day", e => Daily());
                CampaignEvents.AfterSettlementEntered.AddNonSerializedListener(owner, (mp, s, h) =>
                {
                    try { var c = ConvoyOf(mp); if (c != null && s != null && s.StringId == (c.Back ? c.From : c.To)) { c.Arrived = true; dirty = true; } } catch { }
                });
                CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(owner, (mp, by) =>
                {
                    try
                    {
                        var c = ConvoyOf(mp); if (c == null || c.Arrived) return;
                        convoys.Remove(c); dirty = true;
                        var k = Kingdom.All.FirstOrDefault(x => x.StringId == c.Kingdom);
                        var to = Settlement.Find(c.To);
                        if (!(c.Issuer ?? "").StartsWith("ai:", StringComparison.Ordinal)) RealmCommands.NotifyKingdom(k, "conv.lost", to == null ? c.To : to.Name.ToString(), c.Food.ToString(IC), c.Gold.ToString(IC));
                        Log.W("RealmStore: convoy of " + c.Kingdom + " to " + c.To + " destroyed" + (by == null ? "" : " by " + by.Name));
                        lostAt[c.Kingdom + "|" + c.To] = Today();   // 15/12: the AI learns: no new convoy on that road for a while
                    }
                    catch { }
                });
            }
            Road();
            if (dirty) { dirty = false; Save(); }
        }
        static readonly object owner = new object();

        // every few seconds: keep convoys moving, turn back when the target falls, deliver on arrival
        static DateTime nextRoad = DateTime.MinValue;
        static void Road()
        {
            var now = DateTime.UtcNow; if (now < nextRoad) return; nextRoad = now.AddSeconds(5);
            foreach (var c in convoys.ToList())
            {
                try
                {
                    var mp = FindParty(c.Party);
                    if (mp == null || !mp.IsActive) { convoys.Remove(c); dirty = true; continue; }
                    var to = Settlement.Find(c.To); var from = Settlement.Find(c.From);
                    var k = Kingdom.All.FirstOrDefault(x => x.StringId == c.Kingdom);
                    if (!c.Back && (to == null || to.MapFaction != k || to.IsUnderSiege))
                    {
                        c.Back = true; dirty = true;
                        if (!(c.Issuer ?? "").StartsWith("ai:", StringComparison.Ordinal)) RealmCommands.NotifyKingdom(k, "conv.back", to == null ? c.To : to.Name.ToString());
                    }
                    var dest = c.Back ? from : to;
                    if (dest == null || (c.Back && (dest.MapFaction != k || dest.IsUnderSiege))) { Disband(c, mp, null, k); continue; }
                    if (c.Arrived || mp.CurrentSettlement == dest || mp.GetPosition2D.Distance(dest.GetPosition2D) < 1.2f) { Deliver(c, mp, dest, k); continue; }
                    if (mp.MapEvent == null && mp.TargetSettlement != dest)
                    {
                        mp.Ai.SetDoNotMakeNewDecisions(true);
                        mp.SetMoveGoToSettlement(dest, MobileParty.NavigationType.Default, false);
                    }
                }
                catch (Exception e) { Log.W("RealmStore road: " + (e.InnerException ?? e).Message); }
            }
        }

        static void Deliver(Convoy c, MobileParty mp, Settlement s, Kingdom k)
        {
            convoys.Remove(c); dirty = true;
            int food = 0, gold = 0, men = 0; var goods = new List<string>();
            var ks = k == null ? null : RealmCore.Kingdom(k.StringId);
            try
            {
                var g = Grain();
                foreach (var el in mp.ItemRoster.ToList())
                {
                    var it = el.EquipmentElement.Item; int n = el.Amount;
                    if (it == null || n <= 0) continue;
                    mp.ItemRoster.AddToCounts(el.EquipmentElement, -n);
                    if (c.Back && ks != null)
                    {   // back home: food to the granary, goods to the capital market
                        if (it == g) { ks.Granary["food"] = Gran(ks) + n; food += n; continue; }
                        s.ItemRoster.AddToCounts(el.EquipmentElement, n); goods.Add(n + " " + it.Name); continue;
                    }
                    if ((it == g || it.IsFood) && s.Town != null)   // 14/12: any food bought for the convoy feeds the town
                    {
                        int room = Math.Max(0, s.Town.FoodStocksUpperLimit() - (int)s.Town.FoodStocks);
                        int put = Math.Min(room, n);
                        if (put > 0) s.Town.FoodStocks += put;
                        if (n - put > 0) s.ItemRoster.AddToCounts(el.EquipmentElement, n - put);
                        food += n; continue;
                    }
                    s.ItemRoster.AddToCounts(el.EquipmentElement, n); goods.Add(n + " " + it.Name);
                }
                gold = mp.PartyTradeGold;
                if (gold > 0)
                {
                    mp.PartyTradeGold = 0;
                    if (c.Back && ks != null) ks.Treasury += gold;
                    else
                    {
                        var oc = s.OwnerClan; var leader = oc == null ? null : oc.Leader;
                        if (leader != null) GiveGoldAction.ApplyBetweenCharacters(null, leader, gold, true);
                        else if (ks != null) ks.Treasury += gold;
                    }
                }
                var r = R();
                var garrison = s.Town == null ? null : s.Town.GarrisonParty;
                if (garrison != null && garrison.MemberRoster != null && (c.Back || Mj.B(r, "escortJoins", true)))
                {
                    foreach (var el in mp.MemberRoster.GetTroopRoster().ToList())
                    {
                        if (el.Character == null || el.Character.IsHero || el.Number <= 0) continue;
                        mp.MemberRoster.AddToCounts(el.Character, -el.Number, false, -el.WoundedNumber, 0, true, -1);
                        garrison.MemberRoster.AddToCounts(el.Character, el.Number, false, el.WoundedNumber, 0, true, -1);
                        men += el.Number;
                    }
                }
                if (ks != null) RealmCore.MarkDirty();
                if (!(c.Issuer ?? "").StartsWith("ai:", StringComparison.Ordinal)) RealmCommands.NotifyKingdom(k, c.Back ? "conv.home" : "conv.arrived", s.Name.ToString(), food.ToString(IC), gold.ToString(IC), men.ToString(IC));
                RealmCore.Publish("convoy", c.Kingdom, s.StringId, c.Back ? "back" : "arrived", food.ToString(IC));
                Log.W("RealmStore: convoy of " + c.Kingdom + (c.Back ? " back home at " : " arrived at ") + s.Name + ": " + food + " food, " + gold + " gold, " + men + " men" + (goods.Count > 0 ? ", " + string.Join(", ", goods.ToArray()) : ""));
            }
            catch (Exception e) { Log.W("RealmStore deliver: " + (e.InnerException ?? e).Message); }
            Disband(c, mp, s, k);
        }

        static void Disband(Convoy c, MobileParty mp, Settlement s, Kingdom k)
        {
            convoys.Remove(c); dirty = true;
            try { if (mp != null && mp.IsActive) DestroyPartyAction.Apply(null, mp); }
            catch (Exception e) { Log.W("RealmStore disband: " + (e.InnerException ?? e).Message); }
        }

        static double Gran(RealmCore.KState ks) { double v; return ks.Granary.TryGetValue("food", out v) ? v : 0; }

        // ------------------------------------------------------------ the order (game thread, through RealmCommands)
        public static Res SendConvoy(Ctx c)
        {
            var r = R();
            if (r == null || !Mj.B(r, "convoys", true)) return Res.N("cmd.off");
            var cap = c.K.Capital.Length == 0 ? null : Settlement.Find(c.K.Capital);
            if (cap == null || cap.Town == null || cap.MapFaction != c.Kingdom) return Res.N("conv.nocap");
            if (cap.IsUnderSiege) return Res.N("conv.capsiege", cap.Name.ToString());
            var to = Settlement.Find(c.S("to"));
            if (to == null || to.Town == null || to.MapFaction != c.Kingdom) return Res.N("cap.notown", to == null ? c.S("to") : to.Name.ToString());
            if (to == cap) return Res.N("conv.tocap");
            if (to.IsUnderSiege) return Res.N("cap.siege", to.Name.ToString());
            int maxOnRoad = (int)P(r, "maxConvoys", 6);
            if (convoys.Count(x => x.Kingdom == c.K.Id) >= maxOnRoad) return Res.N("conv.many", maxOnRoad.ToString(IC));

            int food = (int)Math.Max(0, c.N("food", 0)), gold = (int)Math.Max(0, c.N("gold", 0)), escort = (int)Math.Max(0, c.N("escort", P(r, "minEscort", 20)));
            if (food > Gran(c.K)) return Res.N("conv.nofood", food.ToString(IC), ((int)Gran(c.K)).ToString(IC));
            // goods bought from the capital market
            var buy = new List<KeyValuePair<ItemObject, int>>(); int cost = 0;
            foreach (var part in c.S("goods").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':'); int n;
                if (kv.Length != 2 || !int.TryParse(kv[1].Trim(), NumberStyles.Integer, IC, out n) || n <= 0) return Res.N("cmd.badarg", part);
                ItemObject it = null; try { it = MBObjectManager.Instance.GetObject<ItemObject>(kv[0].Trim()); } catch { }
                if (it == null) return Res.N("cmd.badarg", kv[0]);
                int have = cap.ItemRoster.GetItemNumber(it);
                if (have < n) return Res.N("conv.nogoods", it.Name.ToString(), have.ToString(IC), cap.Name.ToString());
                cost += cap.Town.GetItemPrice(it, null, false) * n;
                buy.Add(new KeyValuePair<ItemObject, int>(it, n));
            }
            if (gold + cost > c.K.Treasury) return Res.N("conv.nogold", (gold + cost).ToString(IC), ((int)c.K.Treasury).ToString(IC));
            if (food == 0 && gold == 0 && buy.Count == 0) return Res.N("conv.empty");
            int minE = (int)P(r, "minEscort", 20), maxE = (int)P(r, "maxEscort", 500);
            if (escort < minE || escort > maxE) return Res.N("conv.escort", minE.ToString(IC), maxE.ToString(IC));
            var cg = cap.Town.GarrisonParty;
            int keep = (int)P(r, "capitalKeep", 300);
            int healthy = cg == null || cg.MemberRoster == null ? 0 : cg.MemberRoster.GetTroopRoster().Where(e => e.Character != null && !e.Character.IsHero).Sum(e => e.Number - e.WoundedNumber);
            if (healthy - escort < keep) return Res.N("conv.noescort", escort.ToString(IC), Math.Max(0, healthy - keep).ToString(IC), cap.Name.ToString());

            // escort: the best healthy soldiers of the capital's garrison
            var roster = TroopRoster.CreateDummyTroopRoster();
            int left = escort;
            foreach (var el in cg.MemberRoster.GetTroopRoster().Where(e => e.Character != null && !e.Character.IsHero).OrderByDescending(e => e.Character.Tier).ToList())
            {
                if (left <= 0) break;
                int n = Math.Min(left, el.Number - el.WoundedNumber); if (n <= 0) continue;
                roster.AddToCounts(el.Character, n, false, 0, 0, true, -1);
                left -= n;
            }
            var name = new TaleWorlds.Localization.TextObject("{=!}" + RealmText.Get("conv.name", true) + " — " + c.Kingdom.Name);
            MobileParty mp = null;
            try
            {
                mp = CustomPartyComponent.CreateCustomPartyWithTroopRoster(cap.GatePosition, 1f, cap, name, c.Kingdom.RulingClan, roster, TroopRoster.CreateDummyTroopRoster(), null, "", "", 0f, false);
            }
            catch (Exception e) { Log.W("RealmStore: convoy party: " + (e.InnerException ?? e).Message); }
            if (mp == null) return Res.N("cmd.error");
            // only now take the men, food, gold and goods: the party exists
            foreach (var el in roster.GetTroopRoster().ToList()) cg.MemberRoster.AddToCounts(el.Character, -el.Number, false, 0, 0, true, -1);
            var g = Grain();
            if (food > 0 && g != null) { mp.ItemRoster.AddToCounts(g, food); c.K.Granary["food"] = Gran(c.K) - food; }
            foreach (var b in buy) { cap.ItemRoster.AddToCounts(b.Key, -b.Value); mp.ItemRoster.AddToCounts(b.Key, b.Value); }
            if (gold > 0) mp.PartyTradeGold = gold;
            c.K.Treasury -= gold + cost;
            mp.Ai.SetDoNotMakeNewDecisions(true);
            mp.SetMoveGoToSettlement(to, MobileParty.NavigationType.Default, false);
            var cv = new Convoy { Party = mp.StringId, Kingdom = c.K.Id, To = to.StringId, From = cap.StringId, Issuer = c.Issuer, Day = Today(), Food = food, Gold = gold, Men = escort, Goods = c.S("goods") };
            convoys.Add(cv); dirty = true;
            RealmCore.MarkDirty();
            RealmCore.Publish("convoy", c.K.Id, to.StringId, "sent", food.ToString(IC));
            // 15/12: the food bought in the capital's market counts in the message (before: "0 food" while the convoy carried food)
            int boughtFood = buy.Where(b => b.Key != null && b.Key.IsFood).Sum(b => b.Value);
            var foodTxt = (food + boughtFood).ToString(IC);
            // 16/12 (Ahmed: "stupid messages nobody understands"): the AI's own convoys are not told to the players any more
            // (1152 in two days); a player's convoy is told to his kingdom with what it really carries
            int goodsN = buy.Where(b => b.Key != null && !b.Key.IsFood).Sum(b => b.Value);
            if (!c.Ai) RealmCommands.NotifyKingdom(c.Kingdom, goodsN > 0 ? "conv.sent2" : "conv.sent", to.Name.ToString(), foodTxt, gold.ToString(IC), escort.ToString(IC), goodsN.ToString(IC));
            return Res.Y("conv.sent", to.Name.ToString(), foodTxt, gold.ToString(IC), escort.ToString(IC));
        }

        static double Today() { try { return CampaignTime.Now.ToDays; } catch { return 0; } }

        // ------------------------------------------------------------ daily: tax, granary, AI convoys, hunger notices
        static void Daily()
        {
            var r = R(); if (r == null) return;
            int taxGold = 0, granFood = 0, aiSent = 0;
            foreach (var k in Kingdom.All)
            {
                if (k == null || k.IsEliminated) continue;
                var ks = RealmCore.Kingdom(k.StringId); if (ks == null) continue;
                double tax = Law(ks, "tax"), gp = Law(ks, "granary");
                double gmax = P(r, "granaryMax", 30000), floor = P(r, "granaryFloor", 40);
                foreach (var t in k.Fiefs.ToList())
                {
                    if (t == null || t.Settlement == null) continue;
                    try
                    {
                        if (tax > 0 && Mj.B(r, "taxOn", true) && t.OwnerClan != null && t.OwnerClan.Leader != null)
                        {
                            int due = (int)(Campaign.Current.Models.SettlementTaxModel.CalculateTownTax(t, false).ResultNumber * tax / 100.0);
                            due = Math.Min(due, t.OwnerClan.Leader.Gold);
                            if (due > 0) { GiveGoldAction.ApplyBetweenCharacters(t.OwnerClan.Leader, null, due, true); ks.Treasury += due; taxGold += due; }
                        }
                        if (gp > 0 && Mj.B(r, "granaryOn", true) && t.IsTown && !t.Settlement.IsUnderSiege && Gran(ks) < gmax)
                        {
                            float change = Campaign.Current.Models.SettlementFoodModel.CalculateTownFoodStocksChange(t, false, false).ResultNumber;
                            if (change > 0 && t.FoodStocks > t.FoodStocksUpperLimit() * floor / 100.0)
                            {
                                int give = (int)Math.Min(gmax - Gran(ks), Math.Floor(change * gp / 100.0));
                                if (give > 0) { t.FoodStocks -= give; ks.Granary["food"] = Gran(ks) + give; granFood += give; }
                            }
                        }
                    }
                    catch { }
                }
                try { aiSent += Hunger(k, ks, r); } catch (Exception e) { Log.W("RealmStore hunger: " + e.Message); }
                RealmCore.MarkDirty();
            }
            Log.W("RealmStore day: " + taxGold + " gold of realm tax into treasuries, " + granFood + " food into state granaries, " + aiSent + " AI food convoy(s), " + convoys.Count + " convoy(s) on the road"
                + " | AI held back: " + skippedLost + " road lost lately, " + skippedDanger + " enemies too strong near the fief, " + skippedSmall + " too little food to send");
            skippedLost = skippedDanger = skippedSmall = 0;
        }
        // 15/12: what the AI learned and why it held back (in the day line)
        static readonly Dictionary<string, double> lostAt = new Dictionary<string, double>(StringComparer.Ordinal);
        static int skippedLost, skippedDanger, skippedSmall;
        // strength of enemy lords / armies / bandits close to a settlement (the escort must be able to get through)
        static float EnemyNear(Kingdom k, Settlement s, float radius)
        {
            float sum = 0;
            try
            {
                var at = s.GetPosition2D;
                foreach (var mp in MobileParty.All)
                {
                    if (mp == null || !mp.IsActive || mp.MapFaction == null || mp.MapFaction == k) continue;
                    if (!(mp.IsLordParty || mp.IsBandit) || mp.AttachedTo != null) continue;
                    if (!FactionManager.IsAtWarAgainstFaction(mp.MapFaction, k)) continue;
                    if (mp.GetPosition2D.Distance(at) > radius) continue;
                    sum += mp.Army != null && mp.Army.LeaderParty == mp ? mp.Army.Parties.Sum(x => x.MemberRoster.TotalHealthyCount) : mp.MemberRoster.TotalHealthyCount;
                }
            }
            catch { }
            return sum;
        }
        static double Law(RealmCore.KState ks, string law) { string v; double d; return ks.Laws.TryGetValue(law, out v) && double.TryParse(v, NumberStyles.Float, IC, out d) ? d : 0; }

        // a fief that will be out of food soon: AI ruler sends a convoy, a player ruler is told
        static int Hunger(Kingdom k, RealmCore.KState ks, Dictionary<string, object> r)
        {
            double days = P(r, "aiFoodDays", 10);
            var cap = Settlement.Find(ks.Capital);
            int sent = 0;
            foreach (var t in k.Fiefs.ToList())
            {
                if (t == null || t.Settlement == null || t.Settlement == cap || t.Settlement.IsUnderSiege) continue;
                float change = Campaign.Current.Models.SettlementFoodModel.CalculateTownFoodStocksChange(t, false, false).ResultNumber;
                if (change >= 0 || t.FoodStocks / -change >= days) continue;
                if (convoys.Any(x => x.Kingdom == ks.Id && x.To == t.Settlement.StringId)) continue;
                if (k.Leader != null && GameRules.IsPlayer(k.Leader))
                {
                    RealmCommands.NotifyKingdom(k, "conv.hungry", t.Settlement.Name.ToString(), ((int)(t.FoodStocks / -change)).ToString(IC));
                    continue;
                }
                if (!Mj.B(r, "aiConvoys", true) || k.Leader == null) continue;
                // 14/12 (live check 09:00: 10 fiefs at 0 food, granaries ~0, treasuries 85k–307k unused, and aiEscort 60 under
                // minEscort 100 so every AI convoy was refused): food from the granary first, the rest BOUGHT in the capital's
                // market with treasury gold above aiKeep; the escort is never under minEscort
                // 15/12 v2 (live 14/12: 116 AI convoys, 14 of them with almost nothing (<50 food), 21 destroyed on the same few roads
                // again and again — castle_B3 6 times, castle_B7 5 times — each time 100 garrison soldiers of the capital lost):
                //   - a convoy that was destroyed on its way to a fief: no new one there for lostCooldownDays (default 3)
                //   - an enemy host stronger than the escort near the fief: no convoy now (it would only be lost)
                //   - the cargo must be worth it: at least minCargo food (granary + bought), else nothing is sent
                //   - the escort grows with the danger around the fief (never under minEscort, never over maxEscort)
                double lost;
                if (lostAt.TryGetValue(ks.Id + "|" + t.Settlement.StringId, out lost) && Today() - lost < P(r, "lostCooldownDays", 3)) { skippedLost++; continue; }
                float danger = EnemyNear(k, t.Settlement, (float)P(r, "dangerRadius", 25));
                int baseEsc = (int)Math.Max(P(r, "aiEscort", 60), P(r, "minEscort", 20));
                int esc = (int)Math.Min(P(r, "maxEscort", 500), Math.Max(baseEsc, Math.Ceiling(danger * 1.3 / 3.0) * 3));
                if (danger > 0 && danger * 1.3 > P(r, "maxEscort", 500)) { skippedDanger++; continue; }   // too strong around it: wait
                int want = (int)Math.Max(100, -change * 20);
                int fromGran = (int)Math.Min(Gran(ks), want);
                var args = new Dictionary<string, object> { { "to", t.Settlement.StringId }, { "food", fromGran }, { "escort", esc } };
                int rest = want - fromGran, bought = 0;
                if (rest > 0 && cap != null && cap.ItemRoster != null && cap.Town != null && Mj.B(r, "aiBuyFood", true))
                {
                    double money = ks.Treasury - P(r, "aiKeep", 50000);
                    var parts = new List<string>(); int cost = 0;
                    foreach (var el in cap.ItemRoster.ToList())
                    {
                        if (rest <= 0) break;
                        var it = el.EquipmentElement.Item; if (it == null || !it.IsFood || el.Amount <= 0) continue;
                        int price = Math.Max(1, cap.Town.GetItemPrice(it, null, false));
                        int n = Math.Min(Math.Min(el.Amount, rest), (int)((money - cost) / price));
                        if (n <= 0) continue;
                        parts.Add(it.StringId + ":" + n.ToString(IC)); cost += n * price; rest -= n; bought += n;
                    }
                    if (parts.Count > 0) args["goods"] = string.Join(",", parts.ToArray());
                }
                if (fromGran + bought < P(r, "minCargo", 100)) { skippedSmall++; continue; }   // not worth soldiers on the road
                if (fromGran < 1) args["food"] = 0;
                var res = RealmCommands.Submit("realm.sendConvoy", "ai:" + k.StringId, k.Leader, args, true, false, "");
                if (res.Ok) sent++;
            }
            return sent;
        }

        // ------------------------------------------------------------ file (convoys on the road survive a restart)
        static string FilePath() { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Aurelion", "Admin", "state", "realm-convoys.json"); }
        static string Cid() { try { return Campaign.Current.UniqueGameId ?? ""; } catch { return ""; } }
        static void Save()
        {
            try
            {
                var d = new Dictionary<string, object> { { "campaign", Cid() }, { "convoys", convoys.Select(c => (object)new Dictionary<string, object> {
                    { "party", c.Party }, { "kingdom", c.Kingdom }, { "to", c.To }, { "from", c.From }, { "issuer", c.Issuer }, { "back", c.Back }, { "day", Math.Round(c.Day, 2) },
                    { "food", c.Food }, { "gold", c.Gold }, { "men", c.Men }, { "goods", c.Goods } }).ToList() } };
                var p = FilePath(); Directory.CreateDirectory(Path.GetDirectoryName(p));
                var tmp = p + ".tmp"; File.WriteAllText(tmp, Jw.Write(d), new UTF8Encoding(false));
                if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
            }
            catch { }
        }
        static void Load()
        {
            try
            {
                var p = FilePath(); if (!File.Exists(p)) return;
                var d = Mj.Parse(File.ReadAllText(p, Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null || Mj.S(d, "campaign", "") != Cid()) return;
                var l = d.ContainsKey("convoys") ? d["convoys"] as List<object> : null;
                if (l == null) return;
                foreach (var o in l)
                {
                    var x = o as Dictionary<string, object>; if (x == null) continue;
                    var c = new Convoy { Party = Mj.S(x, "party", ""), Kingdom = Mj.S(x, "kingdom", ""), To = Mj.S(x, "to", ""), From = Mj.S(x, "from", ""), Issuer = Mj.S(x, "issuer", ""), Back = Mj.B(x, "back", false), Day = Mj.N(x, "day", 0),
                        Food = (int)Mj.N(x, "food", 0), Gold = (int)Mj.N(x, "gold", 0), Men = (int)Mj.N(x, "men", 0), Goods = Mj.S(x, "goods", "") };
                    if (FindParty(c.Party) != null) convoys.Add(c);
                }
                Log.W("RealmStore: " + convoys.Count + " convoy(s) back on the road after the restart");
            }
            catch (Exception e) { Log.W("RealmStore load: " + e.Message); }
        }

        // ------------------------------------------------------------ for the menu
        public static object ViewOf(RealmCore.KState ks)
        {
            return new Dictionary<string, object> {
                { "treasury", (int)ks.Treasury }, { "food", (int)Gran(ks) },
                { "convoys", convoys.Where(c => c.Kingdom == ks.Id).Select(c => { var s = Settlement.Find(c.To); return (object)new Dictionary<string, object> {
                    { "to", s == null ? c.To : s.Name.ToString() }, { "back", c.Back }, { "food", c.Food }, { "gold", c.Gold }, { "men", c.Men }, { "goods", c.Goods } }; }).ToList() } };
        }
    }
}

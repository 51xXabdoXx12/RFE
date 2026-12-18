// ============================================================================================================
//  BattleSize.cs (v1, 16/12/2026) — players' games: the battle size is the SERVER's, not each player's own setting.
//
//  Why (16/12): the control panel sets Coop's battleSize (500 in the server's CoopData\mod-config.json). Coop uses that
//  number only for the troops split between the PCs when a battle starts. After that, each PC's own game spawner keeps
//  its side topped up with ITS OWN "Battle size" option (BannerlordConfig.GetRealBattleSize*). Players on 1000 (الفاتح,
//  SPARTA) ran up to 665 men + 267 horses on one PC (battle_terrain_032) — long freezes when the battle loads and the
//  heaviest battles in the crash list.
//
//  What this does: the server sends its battleSize with the rules (/rules, every 60 s and at join). On a player's game,
//  every place the game reads its battle size (field / siege / sally-out / naval) and Coop's own battle-size reader
//  answer the server's number, whatever the player picked in his options. Raising or lowering it in the control panel
//  works the same way for everyone (Coop itself keeps it between 200 and 1000). A battle that is already running keeps
//  its number; the next one uses the new one.
//  No number from the server yet (old server, not connected) -> the game's own setting, as before.
// ============================================================================================================
using System;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class BattleSize
    {
        public const string Version = "1";
        public static volatile int Server = 0;   // from GameRules.Fetch (the server's /rules answer)
        static int noted = -1;

        public static void TryPatch(Harmony h)
        {
            int n = 0;
            try
            {
                var cfg = AccessTools.TypeByName("TaleWorlds.MountAndBlade.BannerlordConfig");
                if (cfg != null)
                    foreach (var name in new[] { "GetRealBattleSize", "GetRealBattleSizeForSiege", "GetRealBattleSizeForSallyOut", "GetRealBattleSizeForNaval" })
                    {
                        var m = cfg.GetMethod(name, BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
                        if (m == null || m.ReturnType != typeof(int)) continue;
                        h.Patch(m, null, new HarmonyMethod(typeof(BattleSize).GetMethod("SizePost", BindingFlags.Static | BindingFlags.Public)));
                        n++;
                    }
                // Coop's own reader (it reads this PC's mod-config, 1000 when the file has no number)
                var bp = AccessTools.TypeByName("Missions.Battles.BattleSizeProvider");
                var gm = bp == null ? null : bp.GetMethod("GetBattleSize", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                if (gm != null && gm.ReturnType == typeof(int)) { h.Patch(gm, null, new HarmonyMethod(typeof(BattleSize).GetMethod("SizePost", BindingFlags.Static | BindingFlags.Public))); n++; }
                Log.W("BattleSize v" + Version + ": " + n + " battle-size readers follow the server's number");
            }
            catch (Exception e) { Log.W("BattleSize: " + (e.InnerException ?? e).Message); }
        }

        public static void SizePost(ref int __result)
        {
            var s = Server;
            if (s <= 0) return;
            if (s < 200) s = 200; if (s > 1000) s = 1000;   // Coop's own limits
            if (__result == s) return;
            if (noted != s) { noted = s; Log.W("BattleSize: this game's own setting " + __result + " -> the server's " + s); }
            __result = s;
        }

        // from GameRules.Fetch: the number the server sent (0 = none)
        public static void FromServer(object v)
        {
            try
            {
                if (v == null) return;
                var d = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                if (d >= 100 && d <= 2000) Server = (int)d;
            }
            catch { }
        }
    }
}

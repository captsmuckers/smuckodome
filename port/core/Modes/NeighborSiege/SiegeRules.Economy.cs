using System;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd buttons and money (card P4-NS-03): on_button 426-443, button_enabled 446-454,
    /// button_refused 457-463, _buy 1252-1267, _upg_cost 1271-1276, _upgrade 1279-1309, _money_tick 1312-1320,
    /// _damage 1439-1454, _tower_down 1457-1474, _brace 1478-1495. Engine calls go to s.Log (SgCall kinds in
    /// SiegeTypes.cs): _say, _led_tick, buttons.flash, _ammo, _unslot and the tower collider are calls, not code here.
    /// _sync_flags 1369-1385 is here too (SyncFlags): every buy, upgrade and the "set" op of the sessions call it.
    /// </summary>
    public static partial class SiegeRules
    {
        /// <summary>neighbor_siege.gd:421-422 _bkey</summary>
        public static string BKey(string bid) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:426-443 on_button: a press that passed reach, sight, team and rate.</summary>
        public static void OnButton(SgState s, int pid, string bid) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:446-454</summary>
        public static bool ButtonEnabled(SgState s, int pid, string bid) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:457-463 (buttons.flash calls)</summary>
        public static void ButtonRefused(SgState s, int pid, string bid, string why) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:1252-1267 _buy (team_of(pid) is s.Teams).</summary>
        public static bool Buy(SgState s, int t, int i, int pid) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:1271-1276 what upgrade i costs team t now (patches &lt; 0: the server count).</summary>
        public static int UpgCost(SgState? s, int t, int i, int patches = -1) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:1279-1309 _upgrade</summary>
        public static bool Upgrade(SgState s, int t, int i, int pid) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:1312-1320 _money_tick: allowance and the junk pile (global randi on a refill).</summary>
        public static void MoneyTick(SgState s, double dt, GodotGlobalRandom g) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:1439-1454 _damage. scoring.NameOf / IsBotId come from mode.gd.</summary>
        public static void Damage(SgState s, ModeScoring scoring, int t, double dmg, int by, bool quiet = false)
            => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:1457-1474 _tower_down</summary>
        public static void TowerDown(SgState s, ModeScoring scoring, int t, int by) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:1369-1385 _sync_flags: both cats' BaseFlags (bits 5 build, 6 reloading, 7 manned,
        /// 8-17 money, 18-25 HP, 26 reload, 27 spiked, 28 brace ready, 29-30 patches) and ArmFlags (bits 1-15 dist x10,
        /// 16-21 build seconds).</summary>
        public static void SyncFlags(SgState s) => throw new NotImplementedException("P4-NS-03");

        /// <summary>neighbor_siege.gd:1478-1495 _brace</summary>
        public static void Brace(SgState s, int t, int pid) => throw new NotImplementedException("P4-NS-03");
    }
}

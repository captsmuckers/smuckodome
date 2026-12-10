using System;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-18: the per-player rules that are not weapons: on_player_spawned 494-505, on_player_fell 508-509,
    /// _speed_fx 1266-1276, _downed_near 2939-2951, _revive_tick 2954-2964, _back_to_work 3991-4004. Golden:
    /// deadline_players/sessions (tools/port_export/deadline_players.gd, card P4-DL-11); gate: DeadlinePlayersTests.
    /// _players_tick 1200-1259, _use_tick 2930-2936, _ads_tick / _sprint_tick 1289-1319 are stubbed here but their golden
    /// comes with the weapons area (card P4-DL-21).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:494-505 (a late joiner mid-round is THE NEW HIRE on the balcony).</summary>
        public void OnPlayerSpawned(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:508-509</summary>
        public void OnPlayerFell(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:1266-1276 ADRENAL SHOT / the stink cloud as the body's speed x (Host.SetBoost; 1.0 = none,
        /// sent only when a boost was set before).</summary>
        public void SpeedFx(DlBody p, DlPlayer s, int b) => throw new NotImplementedException();

        /// <summary>game.gd:2939-2951 the downed teammate within REVIVE_R (0 = none).</summary>
        public int DownedNear(DlBody p) => throw new NotImplementedException();

        /// <summary>game.gd:2954-2964</summary>
        public void ReviveTick(int by, int pid, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3991-4004 back with the starting loadout (two randf_range for the spot).</summary>
        public void BackToWork(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:1200-1259 every player's tick (weapons area gate, card P4-DL-21).</summary>
        public void PlayersTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2930-2936 hold {use}: revive or board up (weapons area gate).</summary>
        public void UseTick(DlBody p, DlPlayer s, int b, int pressed, double dt) => throw new NotImplementedException();
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:345 _send_seed(pid): the level seed to one peer (engine: the mode's message).</summary>
        public virtual void SendSeed(int pid) { }
    }
}

using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using Audio = SmuckoDome.Game.Audio.AudioSystem;
using G = SmuckoDome.Core.TowerWars.LtwGrid;
using T = SmuckoDome.Core.TowerWars.LtwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// line_tower_wars.gd 4935-4992 _lab_sfx (P4-TW-29's lab): the sounds, counted on the host's own client side (TwSfx,
    /// AudioSystem.Tally). A GARAGE yard (zaps chain, paint, a wrench that stuns) of nail guns and jumper cables with a
    /// gap, two paint sprayers, all upgraded twice, research started; six gnomes and an ice cream truck at the gate; a
    /// payout. ok: research went, at least 3 launch sounds, a zap, a pop, a gold tick, a leak (the truck, put by the door),
    /// the truck's horn at the gate, the payout and the research finishing.
    /// </summary>
    public sealed partial class LtwMode
    {
        static readonly string[] SfxEvents = { "ltw_water", "ltw_impact", "ltw_fire", "ltw_zap", "ltw_toxic", "ltw_hit", "ltw_chain", "ltw_stun", "ltw_splash",
            "ltw_chill", "ltw_boing", "splash", "ltw_pop", "ltw_gold", "ltw_leak", "truck_horn", "ltw_income", "ltw_research" };
        int _sfxPhase;

        void LabSfx()
        {
            var m = M!;
            int li = LtwRules.LaneOfPid(m, 1);
            if (li < 0)
                return;
            var L = m.Lanes[li];
            if (_sfxPhase == 0)
            {
                if (_ltwT < 0.5)
                    return;
                _sfxPhase = 1;
                Audio.Tally.Clear();
                m.Clock = 560.0;   // (the ice cream truck is unlocked)
                L.Race = 2;        // GARAGE
                L.Gold = 99999.0;
                foreach (int row in new[] { 8, 11 })
                    foreach (int col in new[] { 1, 2, 3, 4, 6, 7, 8, 9 })
                        LtwRules.Build(m, li, row * G.Cols + col, LtwRules.KindFor(2, col % 2));
                LtwRules.Build(m, li, 14 * G.Cols + 3, LtwRules.KindFor(2, 2));
                LtwRules.Build(m, li, 14 * G.Cols + 7, LtwRules.KindFor(2, 2));
                foreach (int c in L.Towers.Keys())
                {
                    LtwRules.Upgrade(m, li, c, 0);
                    LtwRules.Upgrade(m, li, c, 0);
                }
                int k = LtwRules.KindFor(2, 2);
                LabM["research"] = LtwRules.Research(m, li, k);
                L.ResT[k] = 2.0;
                L.Gold = 0.0;
                for (int i = 0; i < 6; i++)
                    L.Queue.Add((T.CGnome, -1));
                L.Queue.Add((T.CTruck, -1));
                _labX["t0"] = _ltwT;
                return;
            }
            double t0 = _labX.Get("t0", 0.0);
            if (_ltwT - t0 > 4.0 && !_labX.ContainsKey("paid"))
            {
                _labX["paid"] = 1;
                m.IncomeT = 0.01;
            }
            foreach (var d in m.Creeps.Values())   // the truck (slow) goes near the door once it has honked at the gate
            {
                if (d.K == T.CTruck && !_labX.ContainsKey("moved") && _ltwT - _labX.Get("seen", _ltwT) > 1.0)
                {
                    _labX["moved"] = 1;
                    d.X = 0.0;
                    d.Z = T.DoorZ - 2.0;
                }
                else if (d.K == T.CTruck && !_labX.ContainsKey("seen"))
                    _labX["seen"] = _ltwT;
            }
            if (_ltwT - t0 > 40.0 || (_ltwT - t0 > 8.0 && m.Creeps.Count == 0 && L.Queue.Count == 0))
            {
                var sfx = new GdDict<string, object?>();
                long N(string e) => Audio.Tally.TryGetValue(e, out var n) ? n : 0;
                foreach (var e in SfxEvents)
                    sfx[e] = N(e);
                LabM["sfx"] = sfx;
                LabM["lives"] = L.Lives;
                long fired = N("ltw_water") + N("ltw_impact") + N("ltw_fire") + N("ltw_zap") + N("ltw_toxic");
                LabM["ok"] = (string)LabM["research"]! == "" && fired >= 3 && N("ltw_zap") >= 1 && N("ltw_pop") >= 1 && N("ltw_gold") >= 1
                    && N("ltw_leak") >= 1 && N("truck_horn") >= 1 && N("ltw_income") >= 1 && N("ltw_research") >= 1;
                Report();
            }
        }
    }
}

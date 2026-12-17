using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using Audio = SmuckoDome.Game.Audio.AudioSystem;
using G = SmuckoDome.Core.TowerWars.TltwGrid;
using T = SmuckoDome.Core.TowerWars.TltwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// team_line_tower_wars.gd 4158-4207 _lab_sfx (P4-TW-29's TLTW lab): the sounds, counted on the host's client side
    /// (TwSfx, AudioSystem.Tally): the host's yard builds the plan and starts research; four gnomes at half HP and the
    /// boss (tough enough to get in); a wave now, a payout in 2 s, a HELP A NEIGHBOR gift. ok: towers fire (>= 3), a pop,
    /// a gold tick, the leak alarm, the flamingo squeak, the boss's whistle, the wave, the payout, research done, the till.
    /// </summary>
    public sealed partial class TltwMode
    {
        static readonly string[] SfxEvents = { "ltw_water", "ltw_impact", "ltw_fire", "ltw_zap", "ltw_toxic", "ltw_hit", "ltw_splash", "splash", "ltw_pop",
            "ltw_gold", "ltw_leak", "ltw_flamingo", "whistle", "ltw_wave", "ltw_income", "ltw_research", "cash" };

        void LabSfx()
        {
            var m = M!;
            var s = TltwRules.SlotOfPid(m, 1);
            if (s == null)
                return;
            int L = s.L, t = L / G.MaxLanes;
            if (_labPhase == 0)
            {
                if (_labClk < 0.5)
                    return;
                _labPhase = 1;
                Audio.Tally.Clear();
                s.Gold = 99999.0;
                foreach (var it in TltwSetup.Plan())
                    TltwRules.Build(m, s, L, it.Row * G.Cols + it.Col, it.Role);
                LabM["research"] = TltwRules.Research(m, s, 2);
                s.ResT![2] = 1.0;
                for (int n = 0; n < 4; n++)
                    TltwRules.Queue(m, L, 0, 1, 0, 0.5);
                int boss = -1;
                for (int k = 0; k < T.Creeps.Length; k++)
                    if (T.Creeps[k].Boss && boss < 0)
                        boss = k;
                TltwRules.Queue(m, L, boss, 1, 0, 40.0);   // (tough enough to get in)
                m.WaveT = 0.0;
                TltwRules.WavesTick(m, 0.0);
                m.IncT = 2.0;
                LabM["gift"] = TltwRules.Hoa(m, s, t, 3);
                s.Gold = 0.0;
                _labX["t0"] = _labClk;
                _labX["fl0"] = m.Tlives[t];
                return;
            }
            double tt = _labClk - _labX.Get("t0", 0.0);
            if (tt > 120.0 || (tt > 6.0 && m.LaneN[L] == 0 && m.LaneQ[L].Count == 0 && m.Tlives[t] < _labX.Get("fl0", 0.0)))
            {
                long N(string e) => Audio.Tally.TryGetValue(e, out var v) ? v : 0;
                var sfx = new GdDict<string, object?>();
                foreach (var e in SfxEvents)
                    sfx[e] = N(e);
                LabM["sfx"] = sfx;
                LabM["flamingos_lost"] = (long)_labX.Get("fl0", 0.0) - m.Tlives[t];
                LabM["leaks_in_yard"] = m.LeaksIn.Get(s.Pid, 0);
                LabM["t"] = Math.Round(tt, 1);
                long fired = N("ltw_water") + N("ltw_impact") + N("ltw_fire") + N("ltw_zap") + N("ltw_toxic");
                LabM["ok"] = (string)LabM["research"]! == "" && (string)LabM["gift"]! == "" && fired >= 3 && N("ltw_pop") >= 1 && N("ltw_gold") >= 1
                    && N("ltw_leak") >= 1 && N("ltw_flamingo") >= 1 && N("whistle") >= 1 && N("ltw_wave") >= 1 && N("ltw_income") >= 1
                    && N("ltw_research") >= 1 && N("cash") >= 1;
                Finish();
            }
        }
    }
}

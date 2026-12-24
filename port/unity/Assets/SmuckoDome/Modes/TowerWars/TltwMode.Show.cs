using SmuckoDome.Core.TowerWars;
using Vec2 = System.Numerics.Vector2;
using G = SmuckoDome.Core.TowerWars.TltwGrid;
using T = SmuckoDome.Core.TowerWars.TltwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>--lab=tltw_show: the team game's shop window (LtwMode.Show.cs): every crew's towers at every level, every animal in turn.</summary>
    public sealed partial class TltwMode
    {
        double _showT;
        int _showK;

        void LabShow()
        {
            var m = M!;
            if (_labPhase == 0)
            {
                if (_labClk < 0.5)
                    return;
                _labPhase = 1;
                for (int L = 0; L < 2 * G.MaxLanes; L++)
                {
                    var s = m.Slots[L];
                    if (s == null)
                        continue;
                    s.Race = L % Races.N;
                    TltwRules.ResInit(s);
                    for (int j = 0; j < TltwRules.RaceSlots(s.Race); j++)
                    {
                        int k = TltwRules.KindFor(s.Race, j);
                        s.Res![k] = 2;
                        for (int i = 0; i < 5; i++)
                        {
                            int ci = (2 + j * 3) * G.Cols + new[] { 0, 1, 3, 5, 6 }[i];
                            s.Gold = 99999.0;
                            if (TltwRules.Build(m, s, L, ci, k) != "")
                                continue;
                            for (int up = 1; up < (i < 3 ? i + 1 : 4); up++)
                                TltwRules.Upgrade(m, s, L * G.N + ci, i == 4 ? 1 : 0);
                        }
                    }
                    s.Gold = 500.0;
                }
            }
            _showT -= 1.0 / 60.0;
            if (_showT > 0.0)
                return;
            _showT = 1.3;
            for (int L = 0; L < 2 * G.MaxLanes; L++)
            {
                if (m.Slots[L] == null)
                    continue;
                int k = (_showK + L * 3) % T.Creeps.Length;
                var d = LabPest(L, k, G.CellXz(L, 3) + new Vec2(0, -1.5f));
                if (d == null)
                    continue;
                d.Mx = 9e5;
                d.Hp = d.Mx * (_showK % 3 == 0 ? 0.45 : _showK % 3 == 1 ? 0.8 : 1.0);
            }
            _showK++;
        }
    }
}

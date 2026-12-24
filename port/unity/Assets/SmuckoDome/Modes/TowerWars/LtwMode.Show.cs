using SmuckoDome.Core.TowerWars;
using Vec2 = System.Numerics.Vector2;
using G = SmuckoDome.Core.TowerWars.LtwGrid;
using T = SmuckoDome.Core.TowerWars.LtwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>--lab=ltw_show: not a check, a shop window for pictures: five alleys, a crew each, its five rigs in five rows at levels 1, 2, 3 and
    /// both branches from left to right, and every animal in turn walking down between them, too tough to die.</summary>
    public sealed partial class LtwMode
    {
        double _showT;
        int _showK;

        void LabShow()
        {
            var m = M!;
            if (_labPhase == 0)
            {
                if (_ltwT < 0.5)
                    return;
                _labPhase = 1;
                foreach (var l in m.Lanes)
                {
                    l.Race = l.I % Races.N;
                    for (int s = 0; s < Races.Slots; s++)
                    {
                        int k = LtwRules.KindFor(l.Race, s);
                        l.Res[k] = 2;
                        for (int j = 0; j < 5; j++)
                        {
                            int c = (3 + s * 3) * G.Cols + 1 + j * 2;
                            l.Gold = 99999.0;
                            LtwRules.Build(m, l.I, c, k);
                            for (int up = 1; up < (j < 3 ? j + 1 : 4); up++)
                                LtwRules.Upgrade(m, l.I, c, j == 4 ? 1 : 0);
                        }
                    }
                    l.Gold = 500.0;
                }
            }
            _showT -= 1.0 / 60.0;
            if (_showT > 0.0)
                return;
            _showT = 1.1;
            foreach (var l in m.Lanes)
            {
                int k = (_showK + l.I * 4) % T.Creeps.Length;
                for (int n = 0; n < System.Math.Min(4, T.Creeps[k].N); n++)
                {
                    var d = LabPest(l.I, k, new Vec2((n % 2 - 0.5f) * 0.5f, (float)(T.GateZ + n * 0.55)));
                    d.Max = 4e5;
                    d.Hp = d.Max * (_showK % 3 == 0 ? 0.45 : _showK % 3 == 1 ? 0.8 : 1.0);
                }
                l.Lives = 20;
            }
            _showK++;
        }
    }
}

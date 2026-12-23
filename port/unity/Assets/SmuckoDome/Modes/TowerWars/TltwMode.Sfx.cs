using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using Audio = SmuckoDome.Game.Audio.AudioSystem;
using Vec3 = System.Numerics.Vector3;
using G = SmuckoDome.Core.TowerWars.TltwGrid;
using T = SmuckoDome.Core.TowerWars.TltwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// P4-TW-29 (TLTW): team_line_tower_wars.gd 2275-2361: the HOA board's whistle at a gate, a launch and a landing per
    /// shot (a stream: it lands at once), a pop where a pest died (not a leak: the server sends that alarm), and from the
    /// state: the payout, a new wave, our team losing flamingos, research done.
    /// </summary>
    public sealed partial class TltwMode
    {
        bool _sndReady;   // (the first pest packet after joining doesn't whistle for bosses already walking)
        bool _sndHave;
        int _sndInc, _sndWave, _sndFl;
        byte[] _sndRes = Array.Empty<byte>();

        /// <summary>team_line_tower_wars.gd 2334-2337 _in_my_yard (client).</summary>
        bool InMyYard(Vec3 at) => Cs.HasMe && Math.Abs(at.X - G.LaneX(Cs.MeL)) < G.Pitch * 0.5;

        /// <summary>team_line_tower_wars.gd 2340-2361 _state_sounds.</summary>
        void StateSounds()
        {
            if (!Cs.HasMe)
            {
                _sndHave = false;
                return;
            }
            int t = Cs.MeL / G.MaxLanes;
            int inc = Cs.IncT, wave = Cs.WaveN, fl = t * 9 < Cs.Team.Length ? Cs.Team[t * 9] : 0;
            var res = (byte[])Cs.MeRes.Clone();
            if (_sndHave && Cs.Pick < 0)
            {
                if (inc > _sndInc + 2)
                    TwSfx.Income();
                if (wave > _sndWave)
                    Audio.Ui("ltw_wave", 0.8);
                if (fl < _sndFl)
                    Audio.Ui("ltw_flamingo", 0.8);
                if (_sndRes.Length == res.Length)
                    for (int j = 0; j < res.Length; j++)
                        if (_sndRes[j] == 1 && res[j] == 2)
                            TwSfx.ResearchDone();
            }
            _sndHave = true;
            _sndInc = inc;
            _sndWave = wave;
            _sndFl = fl;
            _sndRes = res;
        }

        /// <summary>team_line_tower_wars.gd 2295-2307: each shot's launch and landing (the tower's stats at its level).</summary>
        void ShotSounds(int[] shots)
        {
            for (int j = 0; j < shots.Length / 2; j++)
            {
                int key = shots[j * 2] & 0xFFF, k = shots[j * 2] >> 12;
                if (!_cv.TryGetValue(shots[j * 2 + 1], out var tgt) || k <= 0 || k >= T.Towers.Count)
                    continue;
                var from = CellPos(key / G.N, key % G.N, 1.0);
                var u = TltwRules.Ts(k, UiOcc.Has(key) ? UiOcc[key][3] : 1);
                var at = Seen(tgt);
                TwSfx.Fire(from, u);
                var shot = RatShot.None;
                var mouth = SmuckoDome.Game.Space.GdSpace.ToUnity(from);
                if (_rigAt.TryGetValue(key, out var rig) && rig.Go != null && rig.L != null)
                {
                    rig.Fired(tgt.Id, SmuckoDome.Game.Space.GdSpace.ToUnity(at));
                    shot = rig.L.Shot;
                    mouth = rig.Muzzle;
                }
                _shots ??= new TwShots(transform, _rats);
                if (_shots.Count > TwShots.Max)
                    TwSfx.Hit(at, u);
                else
                    _shots.Fire(shot, mouth, tgt.Id, SmuckoDome.Game.Space.GdSpace.ToUnity(at), u, System.Math.Clamp(Vec3.Distance(from, at) / 14.0, 0.08, 0.3));
            }
        }
    }
}

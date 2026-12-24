using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;
using G = SmuckoDome.Core.TowerWars.LtwGrid;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// P4-TW-29 (LTW): the client's sounds and shots (line_tower_wars.gd 2296-2309 _state_sounds, 2663-2724 _projectile and
    /// its flight): your payout and finished research, a launch per shot in the pest packet and what the rig shoots flying to
    /// the pest (0.08-0.4 s, TwShots.cs), which sounds its special where it lands; over 80 in the air, the hit is at once.
    /// </summary>
    public sealed partial class LtwMode
    {
        bool _sndReady;   // (the first pest packet after joining doesn't honk for trucks already walking)
        int _sndCit = -1;
        int[] _sndRes = Array.Empty<int>();
        /// <summary>(labs) projectiles launched.</summary>
        public int ProjSeen;

        /// <summary>line_tower_wars.gd 2296-2309 _state_sounds: the payout (the income clock wrapping round), research done.</summary>
        void StateSounds()
        {
            int li = MyLaneUi();
            if (li < 0 || li >= Cl.Count || !Cl[li].Alive)
            {
                _sndCit = -1;
                return;
            }
            if (_sndCit >= 0 && CIt > _sndCit + 2 && CPick < 0)
                TwSfx.Income();
            _sndCit = CIt;
            var pk = Cl[li].Pk;
            int nk = LtwTables.Creeps.Length, ns = Races.Slots;
            var res = new int[pk.Length >= 2 * nk + ns ? ns : 0];
            for (int s = 0; s < res.Length; s++)
                res[s] = pk[2 * nk + s];
            if (res.Length == _sndRes.Length)
                for (int s = 0; s < res.Length; s++)
                    if (_sndRes[s] == 1 && res[s] == 2)
                        TwSfx.ResearchDone();
            _sndRes = res;
        }

        /// <summary>line_tower_wars.gd 2663-2694 _projectile: the rig turns and kicks, the launch sounds, the shot flies.</summary>
        void Projectile(int li, int c, int k, int id, Vec3 to)
        {
            var cc = G.CellCenter(c);
            var from = new Vec3((float)(LaneX(li, NLanes) + cc.X), 0.9f, cc.Y);
            var S = k > 0 && k < LtwTables.Towers.Count ? LtwRules.Stat(k, VisLvls[li][c]) : new GdDict<string, object?>();
            ProjSeen++;
            if (S.Count > 0)
                TwSfx.Fire(from, S);
            var shot = RatShot.None;
            var mouth = from.ToUnity();
            if (li < TNodes.Count && TNodes[li].TryGetValue(c, out var node) && node.R.L != null)
            {
                node.R.Fired(id, to.ToUnity());
                shot = node.R.L.Shot;
                mouth = node.R.Muzzle;
            }
            _shots ??= new TwShots(transform, _rats);
            if (_shots.Count > TwShots.Max)
            {
                if (S.Count > 0)
                    TwSfx.Hit(to, S);   // (too many in the air: it lands now)
                return;
            }
            _shots.Fire(shot, mouth, id, to.ToUnity(), S, Math.Clamp(Vec3.Distance(from, to) / 14.0, 0.08, 0.4));
        }
    }
}

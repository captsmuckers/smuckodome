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
    /// its flight): your payout and finished research, a launch per shot in the pest packet and a ball flying to the pest
    /// (a lob, 0.08-0.4 s) that sounds its special where it lands; over 80 in the air, the hit is at once.
    /// </summary>
    public sealed partial class LtwMode
    {
        bool _sndReady;   // (the first pest packet after joining doesn't honk for trucks already walking)
        int _sndCit = -1;
        int[] _sndRes = Array.Empty<int>();
        sealed class Proj { public GameObject? Go; public Vec3 From, To; public double T, Dur; public GdDict<string, object?> S = null!; }
        readonly List<Proj> _proj = new List<Proj>();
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

        /// <summary>line_tower_wars.gd 2663-2694 _projectile: the launch sound and a ball from the gadget to the pest.</summary>
        void Projectile(int li, int c, int k, Vec3 to)
        {
            var cc = G.CellCenter(c);
            var from = new Vec3((float)(LaneX(li, NLanes) + cc.X), 0.9f, cc.Y);
            var S = k > 0 && k < LtwTables.Towers.Count ? LtwRules.Stat(k, VisLvls[li][c]) : new GdDict<string, object?>();
            ProjSeen++;
            if (S.Count > 0)
                TwSfx.Fire(from, S);
            if (_proj.Count > 80)
            {
                if (S.Count > 0)
                    TwSfx.Hit(to + new Vec3(0, 0.4f, 0), S);   // (no ball to fly: it lands now)
                return;
            }
            var col = new Color(0.4f, 0.75f, 1.0f);
            float r = 0.09f;
            if (k > Races.Slots && S.Get("dt", null) is string dt)
            {
                var dc = Races.DtColor(dt);
                col = new Color(dc.R, dc.G, dc.B);
                r = TwSfx.Num(S.Get("splash", 0.0)) > 0.0 ? 0.15f : 0.1f;
            }
            GameObject? go = null;
            if (!Game.Roster.Dedicated)
            {
                go = Mats.Prim(PrimitiveType.Sphere);
                var colr = go.GetComponent<Collider>();
                if (colr != null)
                    DestroyImmediate(colr);   // (never in the physics, not even for a step)
                go.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(col);
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * r * 2f;
                go.transform.position = from.ToUnity();
            }
            _proj.Add(new Proj { Go = go, From = from, To = to + new Vec3(0, 0.4f, 0), Dur = Math.Clamp(Vec3.Distance(from, to) / 14.0, 0.08, 0.4), S = S });
        }

        /// <summary>line_tower_wars.gd 2710-2723: the balls fly (a lob) and land with their special.</summary>
        void ProjTick(double dt)
        {
            for (int j = _proj.Count - 1; j >= 0; j--)
            {
                var p = _proj[j];
                p.T += dt;
                double t = p.T / p.Dur;
                if (t >= 1.0)
                {
                    if (p.S.Count > 0)
                        TwSfx.Hit(p.To, p.S);   // lands: splash, chain, stun, chill, boing or a soft hit
                    if (p.Go != null)
                        Destroy(p.Go);
                    _proj.RemoveAt(j);
                    continue;
                }
                if (p.Go != null)
                    p.Go.transform.position = (Vec3.Lerp(p.From, p.To, (float)t) + new Vec3(0, (float)(Math.Sin(t * Math.PI) * 0.6), 0)).ToUnity();
            }
        }
    }
}

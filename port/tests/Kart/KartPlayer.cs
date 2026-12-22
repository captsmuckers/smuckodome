using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    /// <summary>A person driving, scripted: sees the road a moment late, decides eight times a second or so, holds keys (all or nothing) or
    /// a stick (never quite where it should be), presses the drift button a bit early or late, before or after steering. It reads the road
    /// and its own kart, nothing else.</summary>
    sealed class KartPlayer
    {
        readonly KartSim _s;
        readonly bool _stick;
        readonly Random _r;
        public bool Drifts = true, Tricks = true;
        /// <summary>The share of bends it thinks of drifting in, and of ramps it does a trick off.</summary>
        public double Nerve = 1.0;
        int _bend = -1;
        bool _dare = true;
        double _think, _steer, _off, _btnAt = -1.0, _btnOff = -1.0, _brake;
        bool _btn, _was;
        int _seg;
        readonly Queue<(double Go, double Nose, double Soon, double Ahead, double Tight)> _seen = new Queue<(double, double, double, double, double)>();

        public KartPlayer(KartSim s, bool stick, int seed)
        {
            _s = s;
            _stick = stick;
            _r = new Random(seed * 77 + (stick ? 1 : 0));
        }

        double R(double a, double b) => a + _r.NextDouble() * (b - a);

        public KartInput Drive(SimKart k)
        {
            var t = _s.T;
            var wp = t.Wp;
            var c = k.R.C;
            _seg = t.RoadDist(k.At).I;
            // a look at the road: where to go, and how it bends from here
            Vector2 On(double ahead) => t.AtLap(GdMath.FPosMod(k.R.S + ahead, t.LapLen));
            double look = 5.0 + k.Speed * 0.42;
            var to = (On(look) - k.At).Normalized();
            var v = new Vector2(k.Pose.V.X, k.Pose.V.Z);
            var way = v.LengthGd() > 3f ? v.Normalized() : k.Nose;
            double Turn(double d) => KartRace.RouteTurn(wp, _seg, k.At, 0.0, d);
            _seen.Enqueue((way.AngleTo(to), k.Nose.AngleTo(to), Turn(11.0), Turn(6.0 + k.Speed), Turn(16.0)));
            if (_seen.Count < 8)   // (an eighth of a second behind the road)
                return new KartInput { Thr = 1.0 };
            var s = _seen.Dequeue();
            double now = _s.Race.RaceT;
            _think -= KartSim.Dt;
            if (_think <= 0.0)
            {
                _think = R(0.08, 0.16);
                _off = R(-0.12, 0.12);
                double want;
                if (c.Drift)
                {
                    double into = s.Go * c.Dir;
                    want = c.Dir * KartHandling.DriftStickFor(c.Tune, into * 4.0 + s.Soon * c.Dir * 0.5);
                    if (!_stick)
                        want = want * c.Dir > 0.35 ? c.Dir : want * c.Dir < -0.45 ? -c.Dir : 0.0;
                    if (s.Soon * c.Dir < 0.15 && into < 0.12)
                        _btnOff = now + R(0.0, 0.1);
                    if (into < -0.5)
                        _btnOff = now;
                }
                else
                {
                    want = GdMath.Clamp(s.Nose * 3.0, -1.0, 1.0);
                    if (!_stick)
                        want = Math.Abs(s.Nose) < 0.06 ? 0.0 : Math.Sign(s.Nose);
                    if (_bend != _seg && Math.Abs(s.Ahead) < 0.3)
                    {
                        _bend = _seg;
                        _dare = Nerve >= 1.0 || _r.NextDouble() < Nerve;
                    }
                    if (Drifts && _dare && !_btn && _btnAt < 0.0 && c.Gnd && Math.Abs(s.Ahead) > 0.6 && Math.Abs(s.Soon) > 0.25 && s.Go * Math.Sign(s.Ahead) > 0.04)
                    {
                        _btnAt = now + R(0.0, 0.1);
                        _btnOff = now + 9.0;
                        want = Math.Sign(s.Ahead);
                    }
                    else if (_btn && !c.Drift)
                        _btnOff = now;
                }
                _steer = want;
                // (too fast for a bend it won't drift through: off the gas, or on the brakes)
                double need = Math.Abs(s.Tight) / 16.0 * k.Speed;
                _brake = c.Drift || need < KartHandling.GripRate(c.Tune, k.Speed, c.BaseTop) * 1.3 ? 1.0 : k.Speed > c.BaseTop ? -0.5 : 0.0;
            }
            if (_btnAt >= 0.0 && now >= _btnAt)
            {
                _btn = true;
                _btnAt = -1.0;
            }
            bool hop = false;
            if (Tricks && _dare && !c.Gnd && !c.Hop && c.Trick == 0 && c.AirT > 0.15 && !_btn)
                hop = true;
            if (_btn && _btnOff >= 0.0 && now >= _btnOff)
            {
                _btn = false;
                _btnOff = -1.0;
            }
            bool held = _btn || hop, pressed = held && !_was;
            _was = held;
            var raw = new Vector2((float)GdMath.Clamp(_stick ? _steer * 1.05 + _off * Math.Abs(_steer) : _steer, -1.0, 1.0), 0f);
            var ctl = KartRace.CtlFrom(raw, (_brake > 0.0 ? 2 : _brake < 0.0 ? 32 : 0) | (held ? 1 : 0), pressed ? 1 : 0, c.Tune);
            return KartInput.From(ctl);
        }
    }
}

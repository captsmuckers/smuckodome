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
        public bool Drifts = true, Tricks = true, Help;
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
            return KartHelp.Drive(_s.T, k.Pose, k.D, raw, (_brake > 0.0 ? 2 : _brake < 0.0 ? 32 : 0) | (held ? 1 : 0) | (Help ? KartHelp.Bit : 0), pressed ? 1 : 0, _s.Race.Tune, KartSim.Dt);
        }
    }

    /// <summary>Somebody who doesn't play games (the owner's sister, 2026-12-22): sees the road a third of a second late, turns twice as much as it takes,
    /// holds it too long, and now and then drifts because the button was there. Two of them: one who lifts when it's going wrong and turns back sooner,
    /// one who does neither (Wild).</summary>
    sealed class KartBeginner
    {
        readonly KartSim _s;
        readonly bool _keys, _wild;
        readonly Random _r;
        readonly double _late;
        public bool Help;
        double _hold, _steer, _drift;
        bool _was;
        readonly Queue<double> _seen = new Queue<double>();

        public KartBeginner(KartSim s, bool keys, int seed, bool wild)
        {
            (_s, _keys, _wild, _r) = (s, keys, wild, new Random(seed * 991 + (keys ? 1 : 0)));
            _late = 0.3 + 0.1 * _r.NextDouble();
        }

        public KartInput Drive(SimKart k)
        {
            var t = _s.T;
            int i = t.RoadDist(k.At).I;
            double s0 = GdMath.Lerp(t.Cum[i], t.Cum[i + 1], KartTrack.Seg(k.At, t.Wp[i], t.Wp[(i + 1) % t.Wp.Count]).T);
            var to = (t.AtLap(GdMath.FPosMod(s0 + 6.0 + k.Speed * (_wild ? 0.5 : 0.75), t.LapLen)) - k.At).Normalized();
            _seen.Enqueue(k.Nose.AngleTo(to));
            double saw = _seen.Count > _late * 60.0 ? _seen.Dequeue() : 0.0;
            _hold -= KartSim.Dt;
            if (_hold <= 0.0)
            {
                double want = GdMath.Clamp(saw * (_wild ? 5.0 : 3.0), -1.0, 1.0);
                _steer = Math.Abs(saw) < 0.07 ? 0.0 : _keys ? Math.Sign(saw) : want + (_r.NextDouble() - 0.5) * 0.3;
                _hold = _steer == 0.0 ? 0.1 : _wild ? 0.22 + 0.25 * _r.NextDouble() : 0.1 + 0.15 * _r.NextDouble();   // (it stays there)
                if (Math.Abs(_steer) > 0.8 && _r.NextDouble() < 0.06)
                    _drift = 0.5 + 0.8 * _r.NextDouble();
            }
            _drift -= KartSim.Dt;
            bool held = _drift > 0.0;
            bool lift = !_wild && Math.Abs(saw) > 0.45 && k.Speed > 9.0;
            int b = (lift ? 0 : 2) | (held ? 16 : 0) | (Help ? KartHelp.Bit : 0);
            var raw = new Vector2((float)GdMath.Clamp(_steer, -1.0, 1.0), 0f);
            var inp = KartHelp.Drive(t, k.Pose, k.D, raw, b, held && !_was ? 16 : 0, _s.Race.Tune, KartSim.Dt);
            _was = held;
            return inp;
        }
    }
}

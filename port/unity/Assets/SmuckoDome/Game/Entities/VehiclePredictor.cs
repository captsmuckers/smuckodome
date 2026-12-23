using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// S-VEH-PRED (PHASE4 6.4, design: kart_race.gd:1565-1760): client prediction of the vehicle you drive. The server owns
    /// every vehicle, but waiting a round trip to see your own turn feels like driving through syrup, so the driver's
    /// client steps its OWN vehicle locally with the same handling code and its own input the moment it's pressed,
    /// numbers every tick's input and sends it. The server plays those inputs back one per tick and answers (an ack) with
    /// where the vehicle really is after each one. The client compares that with where it had the vehicle after the same
    /// input (its history) and eases out the difference (a bump, a pie, a boost pad it missed); a big jump (respawn) is a
    /// snap.
    ///
    /// This is the mode-free half: the history, the reconcile, the stats (net_lab.gd's pred_err / pred_max / snaps). The
    /// mode owns the input message, the ack's extra fields (handling numbers) and the step itself:
    ///   client tick: <see cref="BeforeStep"/> (records the pose after the last input, reconciles a pending ack),
    ///   <see cref="NextSeq"/> -&gt; send the input with that seq -&gt; step the vehicle;
    ///   ack arrives: <see cref="Ack"/> (seq, position, rotation, velocity).
    /// </summary>
    public sealed class VehiclePredictor
    {
        /// <summary>kart_race.gd:1578 _seq.</summary>
        public int Seq { get; private set; }
        /// <summary>seq -&gt; (position, rotation, velocity) after that input (kart_race.gd _hist; kept 90 ticks).</summary>
        readonly Dictionary<int, (Vec3 P, Quat Q, Vec3 V)> _hist = new Dictionary<int, (Vec3, Quat, Vec3)>();
        readonly List<int> _keys = new List<int>();
        bool _ackNew, _put;
        int _ackSeq;
        Vec3 _ackP, _ackV;
        Quat _ackQ;

        /// <summary>kart_race.gd:1581 _pstat: reconciles, summed and max error, snaps.</summary>
        public int N, Snaps;
        public double Sum, Max;

        /// <summary>A snap: the error was over this (m), or over what the vehicle drives in SnapSecs. (4 m was those 0.3 s at the first karts' speed; at the
        /// new ones' 30 m/s it's 0.13 s, and any stutter of the connection was a snap.)</summary>
        public const double SnapErr = 4.0, SnapSecs = 0.3;
        /// <summary>The mode's: how far one gets from a place toward where a correction would put the vehicle, without going through anything (from,
        /// to; null: no matter). Asked for corrections of more than half a metre.</summary>
        public Func<Vec3, Vec3, Vec3>? Clear;
        /// <summary>The server put it somewhere else (respawned, rescued) and now it's there: the mode forgets what it was doing.</summary>
        public Action? Put;
        /// <summary>(tests) the last answer's error (m).</summary>
        public double Last { get; private set; }
        /// <summary>A snap to something slower than this (m/s): it was put there.</summary>
        public const double PutDown = 6.0;
        /// <summary>History length in ticks.</summary>
        public const int Keep = 90;

        /// <summary>kart_race.gd:1585-1596 _predict_on: start fresh on a new vehicle.</summary>
        public void Reset()
        {
            _hist.Clear();
            Seq = 0;
            _ackNew = _put = false;
        }

        /// <summary>The ack from the server: where the vehicle was after input `seq` (kart_race.gd:1705-1709 _c_ack).
        /// `put`: it's been put there since the last answer (respawned, rescued), however near.</summary>
        public void Ack(int seq, Vec3 p, Quat q, Vec3 v, bool put = false)
        {
            _put |= put;
            _ackSeq = seq;
            _ackP = p;
            _ackQ = q;
            _ackV = v;
            _ackNew = true;
        }

        /// <summary>kart_race.gd:1629-1634 (the start of _predict_step): remember where the last input left the vehicle, then
        /// reconcile a fresh ack. True when an ack was reconciled (the mode then applies its own extra fields first:
        /// call <see cref="TakeAck"/> instead if it needs them in between).</summary>
        public bool BeforeStep(IEntity v)
        {
            if (Seq > 0)
            {
                _hist[Seq] = (v.Position, v.Rotation, v.Velocity);
                _hist.Remove(Seq - Keep);
            }
            if (!_ackNew)
                return false;
            _ackNew = false;
            Reconcile(v);
            return true;
        }

        /// <summary>The next input's number (kart_race.gd:1636 _seq += 1).</summary>
        public int NextSeq() => ++Seq;

        static double YawOf(Quat q)
        {
            var f = -Vec3.Transform(GdVec.Back, q);
            return Math.Atan2(-f.X, -f.Z);
        }

        static double AngleDifference(double from, double to)
        {
            double d = GdMath.FMod(to - from, GdMath.TAU);
            return GdMath.FMod(2.0 * d, GdMath.TAU) - d;
        }

        /// <summary>kart_race.gd:1718-1756 _reconcile (the pose half): no history for the acked input = nothing to do;
        /// an error over 4 m = a snap (one while the vehicle settles in on joining doesn't count); else ease a
        /// quarter (under 1 m) or 0.6 of the error in now, and shift that input's history and the newer by the same.</summary>
        void Reconcile(IEntity v)
        {
            int s = _ackSeq;
            if (_put)
            {
                _put = false;
                There(v, _ackP, _ackQ.NormalizedGd(), _ackV);
                return;
            }
            if (!_hist.TryGetValue(s, out var h))
                return;
            _keys.Clear();
            foreach (var k in _hist.Keys)
                if (k < s)
                    _keys.Add(k);
            foreach (var k in _keys)
                _hist.Remove(k);
            var sp = _ackP;
            var sq = _ackQ.NormalizedGd();
            var sv = _ackV;
            var ep = sp - h.P;
            var evl = sv - h.V;
            double ey = AngleDifference(YawOf(h.Q), YawOf(sq));
            double e = ep.LengthGd();
            N += 1;
            Sum += e;
            Max = Math.Max(Max, e);
            Last = e;
            bool snap = e > Math.Max(SnapErr, sv.LengthGd() * SnapSecs);
            if (snap && Seq > 60)   // (one on joining, while the vehicle is still settling in, doesn't count)
                Snaps += 1;
            if (snap && sv.LengthGd() < PutDown)   // put somewhere (respawned, rescued): go there
            {
                There(v, sp, sq, sv);
                return;
            }
            // Something big while driving on: all of it at once, from where I am NOW. (Until 2026-12-22 this went where the server had me after that input, a lag
            // ago: at the new karts' 25 to 39 m/s that's over SnapErr behind again, so one stutter snapped me back four times a second for good.)
            double k2 = snap ? 1.0 : e < 1.0 ? 0.25 : 0.6;
            var cp = ep * (float)k2;
            if (Clear != null && cp.LengthGd() > 0.5)
            {
                // From where I am, and I stop at a wall in the way (what's left of the error comes with the next answers). Unless the server's vehicle has a free way there: then it's me
                // who's on the wrong side of it. (Until 2026-12-23 always from where the server had me: at the inside of a walled bend the straight line from there, a lag ago, to where
                // I am now cuts the wall, and a correction of a metre and a half put me back by up to twenty.)
                var to = v.Position + cp;
                var at = Clear(v.Position, to);
                if (Vec3.Distance(at, to) > 0.05f)
                {
                    var from = Clear(sp, to);
                    if (snap || Vec3.Distance(from, to) <= 0.05f)
                        at = from;
                }
                cp = at - v.Position;
            }
            var cv = evl * (float)k2;
            double cy = ey * k2;
            var rot = Quat.CreateFromAxisAngle(GdVec.Up, (float)cy);
            v.Rotation = Quat.Normalize(rot * v.Rotation);
            v.Position = v.Position + cp;
            (v as EntityBase)?.Corrected(cp.ToUnity());
            v.Velocity = v.Velocity + cv;
            _keys.Clear();
            foreach (var kk in _hist.Keys)
                if (kk >= s)   // (that input too: while none of mine arrive the server answers for the same one again and again, its vehicle a tick
                               // further each time, and each answer would put the whole of it on top once more)
                    _keys.Add(kk);
            foreach (var kk in _keys)
            {
                var hh = _hist[kk];
                _hist[kk] = (hh.P + cp, Quat.Normalize(rot * hh.Q), hh.V + cv);
            }
        }

        void There(IEntity v, Vec3 p, Quat q, Vec3 vel)
        {
            v.Position = p;
            v.Rotation = q;
            v.Velocity = vel;
            _hist.Clear();
            Put?.Invoke();
        }

        /// <summary>net_lab.gd / kart_race.gd:1760 lab_pred_stats.</summary>
        public (double Err, double Max, int Snaps, int Acks) Stats()
            => (GdMath.Snapped(Sum / Math.Max(1.0, N), 0.001), GdMath.Snapped(Max, 0.01), Snaps, N);
    }
}

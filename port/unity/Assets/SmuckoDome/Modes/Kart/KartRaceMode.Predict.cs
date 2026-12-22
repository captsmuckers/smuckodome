using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// P4-KART-21: own-kart prediction on a client (kart_race.gd:1565-1760) over S-VEH-PRED (<see cref="VehiclePredictor"/>).
    /// The server owns every kart, but a driver's client drives its OWN kart locally with the same handling (KartDrive)
    /// and its own input the moment it's pressed, numbers every tick's input and sends it (KartKinMsg). The server plays
    /// those back one per tick and answers with where the kart really is after each one (KartAckMsg, with the handling
    /// numbers it set: top speed, grip, a boost or spin-out the client didn't see coming). The predictor eases out the
    /// difference; a big jump (respawn) is a snap.
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>kart_race.gd:1576 _own: my kart (no longer a puppet: a local physics body, world colliders only).</summary>
        public VehicleBody? Own;
        /// <summary>kart_race.gd:1577 _pc: its handling state.</summary>
        public KartDriveState? Pc;
        public readonly VehiclePredictor Pred = new VehiclePredictor();
        int _pprevB;
        double _draft;
        readonly float[] _ack = new float[KartAckMsg.Len];
        bool _ackNew;

        /// <summary>A client predicts its own kart unless it is a --bot client (its input is the server's CPU brain).</summary>
        bool PredictsOwnKart() => !Game.IsServer && !(Game.Roster is Roster ro && ro.LocalBot);

        /// <summary>kart_race.gd:1585-1596 _predict_on.</summary>
        void PredictOn(VehicleBody v)
        {
            Own = v;
            v.MakeLocal(true);
            v.ModeOwnsStep = true;
            KartDrive.FitBody(v);
            v.Velocity = Vec3.Zero;
            v.AngularVelocity = Vec3.Zero;
            Pc = new KartDriveState(Tune.Top, Tune);
            System.Array.Clear(_was, 0, _was.Length);
            _driftOff = 0;
            Boosts.Clear();
            Pc.Locked = true;
            _seq0 = null;
            _gasT = -1.0;
            _upAt = 0;
            v.KartState = Pc;
            Pred.Reset();
            Pred.Put = PutBack;
            Pred.Clear = (from, to) => KartDrive.Clear(v, from, to);
            _ackNew = false;
        }

        /// <summary>kart_race.gd:1600-1620 _local_kin: this client's own input this tick (the sampler's frame: it already
        /// leaves out a window without focus and open menus).</summary>
        (Vec2 Raw, int B) LocalKin()
        {
            if (Gs.LastLocal is InputFrame f)
                return (f.Raw, (int)f.Held);
            return (Vec2.Zero, 0);
        }

        /// <summary>kart_race.gd:1623-1686 _predict_step.</summary>
        void PredictStep(VehicleBody v, double dt)
        {
            var pc = Pc!;
            if (_ackNew)
            {
                _ackNew = false;
                ApplyAck(v);
            }
            Pred.BeforeStep(v);
            var k = LocalKin();
            int seq = Pred.NextSeq();
            Game.Net.ToServer(new KartKinMsg { Seq = seq, Raw = k.Raw, B = k.B }, Delivery.UnreliableOrdered);
            int b = k.B;
            int pressed = b & ~_pprevB;
            _pprevB = b;
            UseLocal(pressed, k.Raw, b);
            StartMyself(seq, KartRace.CtlFrom(k.Raw, b, 0).Thr);
            var inp = KartHelp.Drive(T, KartDrive.At(v), pc, k.Raw, b, pressed, Tune, dt);
            // the pads: the server gives their boost and jump too; doing it here as well means no wait for it
            var vp = v.Position;
            if (T != null && !pc.Locked)
            {
                var hit = KartRace.TouchPads(T, pc.B, new Vec2(vp.X, vp.Z), vp.Y, dt);
                if (hit != KartRace.PadHit.None)
                    SmuckoDome.Game.Audio.AudioSystem.At("kart_boost", vp, 1.1, hit == KartRace.PadHit.Jump ? 1.35 : 1.15);
            }
            // a moving belt: as it runs when the server gets to this input
            pc.BeltK = T == null || !HazClockRuns ? 1.0 : T.BeltK(new Vec2(vp.X, vp.Z), _seq0 is double t0 ? t0 + seq / 60.0 : HazClock);
            _was[(seq - 1) % Was] = new Feat { Seq = seq - 1, Dir = pc.B.Drift ? pc.B.Dir : 0.0, Charge = pc.B.Charge };   // (as the server's ack has it)
            Boosts.Mine(seq - 1, pc.B.BoostT);
            KartDrive.Step(v, pc, inp, dt);
            foreach (var e in pc.Events)
            {
                switch (e.Name)
                {
                    case "tier": SmuckoDome.Game.Audio.AudioSystem.At("kart_charge", v.Position, 0.6, 0.9 + (int)e.K * 0.2); break;
                    case "boost": SmuckoDome.Game.Audio.AudioSystem.At("kart_boost", v.Position, 0.8 + (int)e.K * 0.2, 1.0); break;
                    case "hop": SmuckoDome.Game.Audio.AudioSystem.At("jump", v.Position, 0.45, 0.8); break;
                    case "chain": SmuckoDome.Game.Audio.AudioSystem.At("kart_charge", v.Position, 0.9, 1.5); break;
                    case "trick": SmuckoDome.Game.Audio.AudioSystem.At("whoosh", v.Position, 0.8, 1.3); break;
                    case "trick_land": SmuckoDome.Game.Audio.AudioSystem.At("kart_boost", v.Position, 1.0, 1.25); break;
                    case "wall": SmuckoDome.Game.Audio.AudioSystem.At("impact_light", v.Position, 0.5 + e.K * 0.6, 1.1); break;
                    case "land":
                        if (e.K > 0.35)
                            SmuckoDome.Game.Audio.AudioSystem.At("impact_light", v.Position, 0.4 + e.K * 0.4, 0.8);
                        break;
                }
            }
            pc.Events.Clear();
            v.NetFlags = KartRace.Flags(pc.B, true, _draft > 0.25, _draft);
            // my driver sits in my (predicted) kart, not where the snapshots last had them
            if (Game.PlayersByPeer.TryGetValue(Game.Net.MyId, out var me) && me is PlayerBody pb && pb.Valid)
            {
                var seatAt = v.Position + Vec3.Transform(v.Seat, v.Rotation);
                pb.Position = seatAt;
                pb.Rotation = v.Rotation;
                pb.TgtPos = seatAt;
                pb.TgtRot = v.Rotation;
            }
            PredLabFrame(v);
        }

        /// <summary>kart_race.gd:1705-1709 _c_ack.</summary>
        void OnAck(float[] a)
        {
            Array.Copy(a, _ack, KartAckMsg.Len);
            // the race time the server plays my input number 0 at, counting back a tick for each: a belt turns round, and the grid is let go, for both sides at the same input
            _seq0 = a[24] > NoTime ? a[24] - a[0] / 60.0 : (double?)null;
            _ackNew = true;
        }

        /// <summary>kart_race.gd:1718-1733 _reconcile, the handling half (the pose half is VehiclePredictor's).</summary>
        void ApplyAck(VehicleBody v)
        {
            var a = _ack;
            var pc = Pc!;
            pc.B.Top = a[14];
            pc.B.BaseTop = a[15];
            pc.AccelK = a[16];
            if (a[0] < _upAt && pc.SpinT <= 0.0)   // (that was still in the spin; since then I'm up, and the rule gives a push for it: KartRace.EffectTick)
            {
                pc.AccelK = KartRace.KickAccel;
                pc.B.Top *= KartRace.KickTop;
                pc.B.BaseTop *= KartRace.KickTop;
            }
            pc.GripK = a[17];
            pc.SteerK = a[18];
            // (an answer to an input from before the green doesn't hold me again)
            pc.Locked = a[19] > 0.5f && (pc.Locked || _seq0 == null);
            _draft = a[20];
            Spun((int)a[0], a[13]);
            Agree((int)a[0], a);
            Pred.Ack((int)a[0], new Vec3(a[1], a[2], a[3]), new Quat(a[4], a[5], a[6], a[7]), new Vec3(a[8], a[9], a[10]), (int)a[25] != _puts);
            _puts = (int)a[25];
        }

        /// <summary>
        /// Hit (2026-12-22): the server spun my kart round after input seq, `left` seconds of it to go then. I hear of it a lag late; it ends for me at the same input
        /// as for the server (it used to last its full time from when I heard: the server's kart had long driven off when mine came to), and what
        /// a hit takes, the boost and the drift, is gone at once.
        /// </summary>
        void Spun(int seq, double left)
        {
            var pc = Pc!;
            double now = left - (Pred.Seq - seq) / 60.0;
            if (left <= 0.0 || pc.SpinT > 0.0 || now < 0.5 / 60.0)
                return;
            pc.SpinT = now;
            _upAt = Pred.Seq + (int)Math.Ceiling(now * 60.0);
            pc.SpinW = KartHandling.SpinRate(left);   // (at its rate: it joins the server's turn, and comes out of it facing the same way)
            pc.B.BoostT = 0.0;
            pc.B.Stack = 0;
            Boosts.Lost(seq);
            EndDrift(seq);
        }

        void EndDrift(int seq)
        {
            var b = Pc!.B;
            b.Drift = false;
            b.Charge = 0.0;
            b.Lvl = 0;
            for (int i = 0; i < Was; i++)
                if (_was[i].Seq >= seq)
                    _was[i].Dir = _was[i].Charge = 0.0;
            _driftOff = 0;
        }

        /// <summary>Put back on the road: the server's kart starts over there, and so does mine (it kept its boost and its drift, and shot off with them).</summary>
        void PutBack()
        {
            Pc!.Clear();
            _upAt = 0;
            Boosts.Clear();
            Array.Clear(_was, 0, Was);
            _driftOff = 0;
        }

        /// <summary>What my kart's drift was after each input, to compare with what the server says it was.</summary>
        struct Feat { public int Seq; public double Dir, Charge; }
        const int Was = 128;
        readonly Feat[] _was = new Feat[Was];
        /// <summary>The same for its boost.</summary>
        public readonly KartBoostAgree Boosts = new KartBoostAgree();
        int _driftOff, _puts;
        /// <summary>The input a spin ends at.</summary>
        int _upAt;
        double? _seq0;
        /// <summary>In an answer: no race going, no time to tell.</summary>
        const double NoTime = -99.0;
        double _gasT = -1.0;

        /// <summary>
        /// The start, by myself (2026-12-22): told by the server's answers I was let go a lag late, with the kart then dragged after the server's, and the
        /// rocket start (or a flooded engine) came as a correction too. I know at what race time the server plays this input, so I'm let go
        /// at the very same one, with what my gas pedal earned; and my lights run by it, so I leave as they turn green.
        /// </summary>
        void StartMyself(int seq, double thr)
        {
            var pc = Pc!;
            if (!pc.Locked || !(_seq0 is double t0))
                return;
            double t = t0 + seq / 60.0;
            if (t < -0.5 / 60.0)
            {
                Start.Mine(-t);
                _gasT = thr <= 0.5 ? -1.0 : _gasT < 0.0 ? -t : _gasT;
                return;
            }
            Start.Set(0.0);
            pc.Locked = false;
            int start = KartRace.StartOf(_gasT);
            if (start > 0)
                pc.B.Give(Tune.StartT, Tune.StartPow);
            else if (start < 0)
                pc.B.BogT = KartRace.Bogged;
            _gasT = -1.0;
        }
        /// <summary>(tests) boosts and drifts the server had to correct.</summary>
        public int DriftFixes;
        public int BoostFixes => Boosts.Fixes;
        /// <summary>(tests) the number of the last input I played.</summary>
        public int PredSeq => Pred.Seq;

        /// <summary>The boost and the drift both sides worked out by themselves from the same input: where they still differ after a few
        /// answers (a slipstream, an item, a near miss, a lost message), mine becomes the server's, by the difference there was
        /// back then, so nothing jumps.</summary>
        void Agree(int seq, float[] a)
        {
            var b = Pc!.B;
            var h = _was[((seq % Was) + Was) % Was];
            if (h.Seq != seq || seq <= 0)
                return;
            double dt = Boosts.Theirs(seq, a[11]);
            if (dt != 0.0)
            {
                bool had = b.BoostT > 0.0;
                b.BoostT = Math.Max(0.0, b.BoostT + dt);
                if (dt > 0.0)
                    (b.BoostPow, b.Stack) = (had ? Math.Max(b.BoostPow, a[12]) : a[12], (int)a[23]);
            }
            _driftOff = a[21] != (float)h.Dir ? _driftOff + 1 : 0;
            if (_driftOff >= 4)
            {
                b.Drift = a[21] != 0f;
                if (b.Drift)
                    b.Dir = a[21];
                b.Charge = a[22];
                b.Lvl = b.Drift ? KartHandling.DriftLevel(b.Charge, b.Tune) : 0;
                for (int i = 0; i < Was; i++)
                    if (_was[i].Seq >= seq)
                        (_was[i].Dir, _was[i].Charge) = (a[21], a[22]);
                _driftOff = 0;
                DriftFixes++;
            }
            else if (b.Drift && h.Dir != 0.0 && a[21] == (float)h.Dir && Math.Abs(a[22] - h.Charge) > 0.05)
            {
                double dc = a[22] - h.Charge;
                b.Charge = Math.Max(0.0, b.Charge + dc);
                for (int i = 0; i < Was; i++)
                    if (_was[i].Seq >= seq)
                        _was[i].Charge += dc;
            }
        }

        /// <summary>kart_race.gd:1758-1760 lab_pred_stats.</summary>
        public GdDict<string, object?> LabPredStats()
        {
            var s = Pred.Stats();
            return new GdDict<string, object?> { ["pred_err"] = s.Err, ["pred_max"] = s.Max, ["snaps"] = (long)s.Snaps, ["acks"] = (long)s.Acks };
        }
    }
}

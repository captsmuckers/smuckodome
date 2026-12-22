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
        bool _drafting;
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
            Pc = KartDrive.NewState(BaseSpeed);
            Pc.Locked = true;
            v.KartState = Pc;
            Pred.Reset();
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
            var inp = KartInput.From(KartRace.CtlFrom(k.Raw, b, pressed));
            // boost pads: the server gives the boost too; doing it here as well means no wait for it
            var vp = v.Position;
            if (T != null && pc.PadCd <= 0.0 && !pc.Locked && T.OnPad(new Vec2(vp.X, vp.Z), vp.Y))
            {
                pc.B.BoostPow = KartRace.PadPow;
                pc.B.BoostT = Math.Max(pc.B.BoostT, KartRace.PadBoost);
                pc.PadCd = 0.6;
                SmuckoDome.Game.Audio.AudioSystem.At("kart_boost", vp, 1.1, 1.15);
            }
            pc.PadCd = Math.Max(0.0, pc.PadCd - dt);
            // a moving belt: where it will be running when the server gets to this input
            pc.BeltK = T == null || !HazClockRuns ? 1.0 : T.BeltK(new Vec2(vp.X, vp.Z), HazClock + (Game.Net is SmuckoDome.Net.FishNetFacade f ? Math.Min(0.15, f.RoundTrip * 0.5) : 0.0));
            KartDrive.Step(v, pc, inp, dt);
            foreach (var e in pc.Events)
            {
                switch (e.Name)
                {
                    case "tier": SmuckoDome.Game.Audio.AudioSystem.At("kart_charge", v.Position, 0.6, 0.9 + (int)e.K * 0.2); break;
                    case "boost": SmuckoDome.Game.Audio.AudioSystem.At("kart_boost", v.Position, 0.8 + (int)e.K * 0.2, 1.0); break;
                    case "wall": SmuckoDome.Game.Audio.AudioSystem.At("impact_light", v.Position, 0.5 + e.K * 0.6, 1.1); break;
                    case "land":
                        if (e.K > 0.35)
                            SmuckoDome.Game.Audio.AudioSystem.At("impact_light", v.Position, 0.4 + e.K * 0.4, 0.8);
                        break;
                }
            }
            pc.Events.Clear();
            v.NetFlags = KartRace.Flags(pc.B, true, _drafting);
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
            pc.GripK = a[17];
            pc.SteerK = a[18];
            pc.Locked = a[19] > 0.5f;
            _drafting = a[20] > 0.5f;
            if (a[11] > pc.B.BoostT + 0.15)   // a boost we didn't see coming (item, slipstream, rocket start)
            {
                pc.B.BoostT = a[11];
                pc.B.BoostPow = a[12];
            }
            if (a[13] > 0.0f && pc.SpinT <= 0.0)
                pc.SpinT = a[13];
            Pred.Ack((int)a[0], new Vec3(a[1], a[2], a[3]), new Quat(a[4], a[5], a[6], a[7]), new Vec3(a[8], a[9], a[10]));
        }

        /// <summary>kart_race.gd:1758-1760 lab_pred_stats.</summary>
        public GdDict<string, object?> LabPredStats()
        {
            var s = Pred.Stats();
            return new GdDict<string, object?> { ["pred_err"] = s.Err, ["pred_max"] = s.Max, ["snaps"] = (long)s.Snaps, ["acks"] = (long)s.Acks };
        }
    }
}

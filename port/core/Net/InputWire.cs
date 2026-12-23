using SmuckoDome.Core.Gd;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// The input message, client to server every tick (MessageIds.Input = 8; replaces game.gd:686
    /// <c>rpc_id(1, "_s_input_ex", m, r, aim, b, o, pc, d)</c>). Carries the newest frame and up to
    /// ServerInputQueue.Redundancy - 1 frames before it (newest first), each with its Seq (the client tick).
    /// Sent Delivery.Unreliable on stream 0: the server queue drops stale and duplicate frames by Seq, which
    /// replaces unreliable_ordered (game.gd:697). Every frame goes through <see cref="InputSanitize.FromWire"/>.
    /// </summary>
    public sealed class InputMsg : INetMessage
    {
        public readonly InputFrame[] Frames = new InputFrame[ServerInputQueue.Redundancy];
        public int Count;

        public void Write(NetWriter w)
        {
            w.Byte((byte)Count);
            for (int i = 0; i < Count; i++)
            {
                ref var f = ref Frames[i];
                w.Long(f.Seq);
                w.Vec2(f.Move);
                w.Vec2(f.Raw);
                w.Vec3(f.Aim);
                w.Int((int)f.Held);
                w.Int(f.PressCounters);
                w.Int(f.GrabFrames | (f.ThrowFrames << 8));   // game.gd:686 packed_d(): gd | td << 8
                bool cam = f.CamOrigin.IsFinite();
                w.Bool(cam);
                if (cam)
                    w.Vec3(f.CamOrigin);
            }
        }

        public void Read(NetReader r)
        {
            Count = r.Checked(r.Byte(), 49, Frames.Length);   // (49: a frame without a camera)
            for (int i = 0; i < Count; i++)
            {
                var f = new InputFrame();
                f.Seq = (uint)r.Long();
                f.Move = r.Vec2();
                f.Raw = r.Vec2();
                f.Aim = r.Vec3();
                f.Held = (Buttons)r.Int();
                f.PressCounters = r.Int();
                int d = r.Int();
                f.GrabFrames = d;    // masked by FromWire
                f.ThrowFrames = d >> 8;
                f.CamOrigin = r.Bool() ? r.Vec3() : GdVec.Inf;
                Frames[i] = f;
            }
        }
    }

    /// <summary>Server-side clean-up of a received input frame: game.gd:697-705 _s_input_ex.</summary>
    public static class InputSanitize
    {
        /// <summary>
        /// game.gd:701-704: m and r limited to length 1, aim normalized, pc masked to 20 bits, gd = d &amp; 255,
        /// td = (d &gt;&gt; 8) &amp; 255 (here: GrabFrames carries the whole d as sent, ThrowFrames d &gt;&gt; 8), the camera
        /// origin kept only when finite (player.gd:333-338 also ignores it further than CAM_ORIGIN_MAX from the body).
        /// Held is NOT masked: the GDScript stored b as sent (player.gd:323 masks it with button_mask per body).
        /// </summary>
        public static InputFrame FromWire(in InputFrame w)
        {
            var f = w;
            // (port: what isn't a number is no stick and no aim. LimitLength lets a NaN through, and the first Math.Sign of it threw in the server's tick)
            f.Move = Finite(w.Move) ? w.Move.LimitLength(1.0) : default;
            f.Raw = Finite(w.Raw) ? w.Raw.LimitLength(1.0) : default;
            f.Aim = w.Aim.IsFinite() ? w.Aim.Normalized() : default;
            f.PressCounters = w.PressCounters & 0xFFFFF;
            f.GrabFrames = w.GrabFrames & 255;
            f.ThrowFrames = w.ThrowFrames & 255;
            f.CamOrigin = w.CamOrigin.IsFinite() ? w.CamOrigin : GdVec.Inf;
            f.Human = true;   // only clients send input: the GDScript dict always had "r" here
            return f;
        }

        static bool Finite(System.Numerics.Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
    }

    /// <summary>The owner's own body state, server to that client only, every tick while the mode predicts
    /// (MessageIds.OwnState). Unreliable; stale ones are dropped by LastSeq. New code (tier 2 prediction).</summary>
    public sealed class OwnStateMsg : INetMessage
    {
        /// <summary>The last input the server applied (ServerInputQueue.LastApplied).</summary>
        public uint LastSeq;
        /// <summary>Prediction suspended (grab, carry, knock-down, vehicle, frozen, eliminated).</summary>
        public bool Suspended;
        /// <summary>The mover state, written by the body (its own field list, same order both ways).</summary>
        public byte[] State = new byte[0];
        public int StateLen;

        public void Write(NetWriter w)
        {
            w.Long(LastSeq);
            w.Bool(Suspended);
            w.VarInt(StateLen);
            for (int i = 0; i < StateLen; i++)
                w.Byte(State[i]);
        }

        public void Read(NetReader r)
        {
            LastSeq = (uint)r.Long();
            Suspended = r.Bool();
            StateLen = (int)r.VarInt();
            if (StateLen < 0 || StateLen > 512)
                throw new System.ArgumentException("bad own-state length");
            if (State.Length < StateLen)
                State = new byte[StateLen];
            for (int i = 0; i < StateLen; i++)
                State[i] = r.Byte();
        }
    }
}

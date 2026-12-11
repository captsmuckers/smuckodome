using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// What a player body's character plays, scripts/entities/player.gd with no engine in it:
    /// - _animate:2293-2322, the part before the model: the drawn speed (smoothed, capped at 12; 0 while seated), the
    ///   STILL_T timer.
    /// - _sound_tick:2714-2734: the velocity estimate the poses read, and the landing / impact check.
    /// - _animate_model:2444-2477: the clip and its speed.
    /// - _air_pose:2371-2380: the platformer jump / fall pose.
    /// - _play:2213-2219: a new clip blends in over 0.15 s; the speed scale is set every tick.
    /// The rig plays <see cref="Cur"/> at <see cref="SpeedScale"/>; until the rig lands, labs and tests read them.
    /// Godot runs this every physics tick on every peer that draws the body (player.gd:318 _animate(dt)).
    /// </summary>
    public sealed class PlayerAnim
    {
        public const double StillT = 0.15, Blend = 0.15;
        /// <summary>The Kenney character clips (character-*.glb).</summary>
        public static readonly string[] KenneyClips =
        {
            "idle", "walk", "sprint", "jump", "die", "attack-melee-right", "attack-kick-right", "attack-swing", "drive", "drive-left",
            "drive-right", "crouch", "crouch-walk", "pick-up", "interact-right", "holding-both", "holding-walk", "sit", "fall", "emote-yes",
        };
        /// <summary>player.gd:2174-2176: the clips that loop.</summary>
        public static readonly string[] Loops = { "idle", "walk", "sprint", "holding-both", "holding-walk", "sit", "drive", "fall", "crouch", "crouch-walk" };

        /// <summary>The flags the choice reads (net_flags 1 / 2 / 4 / 8 / 16 / 32 / 128 in Godot).</summary>
        public struct Flags
        {
            public bool Grab, Ko, Slap, Out, Seated, Climb, Platformer;
        }

        readonly HashSet<string> _has;
        public string Cur = "";
        public double SpeedScale = 1.0;
        /// <summary>How many times a clip was started (Godot _anim.play calls).</summary>
        public int Plays;
        /// <summary>A new clip starts: (name, blend seconds). The rig crossfades to it.</summary>
        public Action<string, double>? OnPlay;
        public double Speed;
        public Vec3 SndV;
        public double VStill;
        Vec3 _sndPos = new Vec3(float.PositiveInfinity);
        double _sndCd;
        Vec3 _lastPos = Vec3.Zero;

        public PlayerAnim(IEnumerable<string>? clips = null) => _has = new HashSet<string>(clips ?? KenneyClips);

        public bool Has(string n) => _has.Contains(n);

        /// <summary>player.gd:2213-2219 _play.</summary>
        public void Play(string n, double speed = 1.0)
        {
            if (!_has.Contains(n))
                return;
            SpeedScale = speed;
            if (n != Cur)
            {
                Cur = n;
                Plays++;
                OnPlay?.Invoke(n, Blend);
            }
        }

        /// <summary>
        /// player.gd:2714-2734 _sound_tick: the velocity from the position step (a step over 3 m is a teleport: zero).
        /// Returns the velocity change. impact: (where, dv) when slowing down hard (Audio.impact), at most every 0.15 s.
        /// </summary>
        public Vec3 SoundTick(double dt, Vec3 p, double minDv, out double impactDv)
        {
            impactDv = 0.0;
            if (float.IsPositiveInfinity(_sndPos.X))
            {
                _sndPos = p;
                return Vec3.Zero;
            }
            var step = p - _sndPos;
            _sndPos = p;
            if (step.Length() > 3.0f)   // teleported (respawn), not a hit
            {
                SndV = Vec3.Zero;
                return Vec3.Zero;
            }
            var v = step / (float)Math.Max(dt, 0.0001);
            var prev = SndV;
            SndV = v;
            _sndCd -= dt;
            double dv = (v - prev).Length();
            if (v.Length() < prev.Length() - 2.0 && dv > minDv && _sndCd <= 0.0)
            {
                _sndCd = 0.15;
                impactDv = dv;
            }
            return v - prev;
        }

        /// <summary>player.gd:2371-2380 _air_pose. ground: a ray 1.05 m down from the drawn body hits the level.</summary>
        public string AirPose(double vy, Func<bool> ground)
        {
            bool air = !ground();
            if ((!air || VStill > StillT) && vy < 2.0)
                return "";   // (not moving up or down for a bit: standing on something the ray can't see, see STILL_T)
            if (vy < -10.0)
                return "fall";
            return "jump";
        }

        /// <summary>
        /// One physics tick (player.gd _animate:2293-2322 then _animate_model:2444-2477). pos: the body's position this
        /// tick. ov: the "anim_override" meta (a mode's pose: Paintball's crouch, a lounge seat, the fitting lab).
        /// Returns the velocity change (_animate's sounds read it); impactDv as in <see cref="SoundTick"/>.
        /// </summary>
        public Vec3 Tick(double dt, Vec3 pos, Flags f, Func<bool> ground, string? ov, out double impactDv)
        {
            var dvel = SoundTick(dt, pos, 7.0, out impactDv);
            double spd = (pos - _lastPos).Length() / Math.Max(dt, 0.0001);
            _lastPos = pos;
            Speed = GdMath.Lerp(Speed, Math.Min(spd, 12.0), 0.15);
            if (f.Seated)
                Speed = 0.0;
            VStill = Math.Abs(SndV.Y) < 0.3 ? VStill + dt : 0.0;
            Choose(f, ground, ov);
            return dvel;
        }

        /// <summary>player.gd:2444-2477 _animate_model's choice.</summary>
        public void Choose(Flags f, Func<bool> ground, string? ov)
        {
            if (!string.IsNullOrEmpty(ov))   // screenshot tests (lobby --lab=fitting --fit-anim=...), a mode's pose
            {
                Play(ov!);
                return;
            }
            double vy = SndV.Y;
            string air = f.Platformer ? AirPose(vy, ground) : "";
            if (f.Ko)
                Play("die");
            else if (f.Seated)
                Play(Has("drive") ? "drive" : "sit");
            else if (f.Slap)
                Play("attack-melee-right", 1.6);
            else if (f.Climb)
                Play("holding-both");   // climbing or mantling: ClimbPose poses the limbs over this
            else if (f.Platformer && air != "")
                Play(air);   // platformer feel: one jump pose for the whole hop; "fall" only on a long drop
            else if (vy > 1.8 && !f.Platformer)
                Play("jump");
            else if (vy < -3.0 && !f.Platformer)
                Play("fall");
            else if (f.Grab)
            {
                bool hw = Has("holding-walk");
                if (hw && Speed > 0.5)
                    Play("holding-walk", GdMath.Clamp(Speed / 2.5, 0.6, 1.6));
                else
                    Play("holding-both", hw ? 1.0 : GdMath.Clamp(Speed / 3.0, 0.4, 1.4));
            }
            else if (Speed > 3.8)
                Play("sprint", GdMath.Clamp(Speed / 5.5, 0.7, 1.4));
            else if (Speed > 0.5)
                Play("walk", GdMath.Clamp(Speed / 2.5, 0.6, 1.6));
            else
                Play("idle");
        }
    }
}

using System;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>The looks and warnings of what hunts you (Core KartHunters.cs): the missile with a face and the beeps that speed up,
    /// the gunship and its searchlight, the circles on the road with something coming down into them, the safe, the sticky bomb,
    /// the smoke. The warnings are all things in the world: light, sound, a shape on the road.</summary>
    public sealed partial class KartThingsView
    {
        static readonly Color Hot = new Color(2.6f, 0.16f, 0.06f), Warm = new Color(2.4f, 0.9f, 0.12f);

        // ------------------------------------------------------------------ CLINGY

        void MakeMissile(KartThing t, Look l)
        {
            var g = KartWeaponArt.Shape(l.T, "clingy", KartWeaponArt.Clingy);
            g.transform.localScale = Vector3.one * 1.75f;
            l.Turn = g.transform;
            if (t.Vel.LengthSquared() > 0.1f)
                l.T.rotation = Quaternion.LookRotation(t.Vel.ToUnity());
            foreach (bool inner in new[] { false, true })
            {
                var f = Piece(l, KartKit.Flame, KartKit.Light, new Vector3(0, 0, -0.85f), inner ? new Vector3(0.9f, 1f, 0.9f) : new Vector3(1.7f, 1.9f, 1.7f));
                f.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                KartKit.Tint(f, inner ? new Color(3f, 2.6f, 1.2f) : new Color(2.6f, 0.8f, 0.1f));
            }
            var beam = Piece(l, KartKit.Beam, KartKit.Light, Vector3.zero, Vector3.zero);   // 2: from its eyes to whoever it wants
            KartKit.Tint(beam, new Color(1.6f, 0.05f, 0.03f));
            KartKit.Tint(Piece(l, KartKit.Ball, KartKit.Light, Vector3.zero, Vector3.zero), Hot);   // 3: the glow behind them
            KartKit.Tint(Piece(l, KartKit.Ring, KartKit.Light, Vector3.zero, Vector3.zero), Hot);   // 4: the ring round them
        }

        void FrameMissile(KartThing t, Look l, float dt)
        {
            Glide(t, l, dt);
            var v = t.Vel.ToUnity();
            if (v.sqrMagnitude > 0.1f)
                l.T.rotation = Quaternion.Slerp(l.T.rotation, Quaternion.LookRotation(v), 1f - Mathf.Exp(-14f * dt));
            l.Turn!.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_v.Clock * 9f + l.Seed) * 14f);   // (it wags)
            l.Next -= dt;
            if (l.Next <= 0f)
            {
                l.Next = 0.03f;
                _v.Smoke(l.T.position - l.T.forward * 1.5f, Vector3.up * 0.6f - l.T.forward * 2f, _v.R(0.8f, 1.3f), new Color(1f, 0.86f, 0.84f, 0.65f), 0.7f);
            }
            var o = t.Lost ? null : _v.M.KartOf(t.Target);
            for (int i = 2; i < 5; i++)
                l.Parts[i].enabled = o != null;
            if (o == null)
                return;
            var there = KartLook.Drawn(o);   // (the kart as it's drawn, not where the last tick left it)
            var to = there.position;
            float d = Vector3.Distance(to, l.T.position), near = Mathf.Clamp01(1f - (d - 3f) / 42f);
            // the beeps: twice a second far off, a stutter at the end
            l.Beep += dt / Mathf.Lerp(0.55f, 0.07f, Mathf.Pow(near, 1.4f));
            if (l.Beep >= 1f)
            {
                l.Beep = 0f;
                KartMix.At("kart_lock", to.ToGd(), t.Target == _v.M.MyPid ? 1.0 : 0.45, 0.9 + 0.45 * near);
            }
            float on = Calm.On ? 0.75f : l.Beep < 0.45f ? 1f : 0.25f;   // (the beeps are for the ears only)
            var nose = l.T.position + l.T.forward * 0.8f;
            var way = to + Vector3.up * 0.4f - nose;
            var b = l.Parts[2].transform;
            b.position = nose;
            if (way.sqrMagnitude > 0.01f)
                b.rotation = Quaternion.LookRotation(way);
            b.localScale = new Vector3(0.05f, 0.05f, way.magnitude) * 1f;
            KartKit.Tint(l.Parts[2], Calm.Glow(l.Parts[2], new Color(1.5f, 0.05f, 0.03f) * (0.35f + 0.65f * near) * on, true));
            var glow = l.Parts[3].transform;
            glow.position = to - there.rotation * Vector3.forward * 1.5f + Vector3.up * 0.35f;
            glow.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.5f, near) * (0.75f + 0.35f * on);
            KartKit.Tint(l.Parts[3], Calm.Glow(l.Parts[3], Hot * (0.18f + 0.5f * near) * on, true));
            var ring = l.Parts[4].transform;
            ring.position = to + Vector3.down * 0.3f;
            ring.rotation = Lay(to);
            ring.localScale = Vector3.one * Mathf.Lerp(2.9f, 1.5f, near);
            KartKit.Tint(l.Parts[4], Calm.Glow(l.Parts[4], Hot * (0.4f + 0.6f * near) * on, true));
        }

        /// <summary>A thing the server steers: drawn after where it's said to be, without the steps.</summary>
        void Glide(KartThing t, Look l, float dt)
        {
            var at = t.Pos.ToUnity();
            l.At = l.At == Vector3.zero || (at - l.At).sqrMagnitude > 64f ? at : Vector3.Lerp(l.At + t.Vel.ToUnity() * dt, at, 1f - Mathf.Exp(-12f * dt));
            l.T.position = l.At;
        }

        // ------------------------------------------------------------------ TOP DOG TAX

        static Mesh? _shaft;
        /// <summary>The searchlight's shaft: 1 long down from the origin, 1 round its foot.</summary>
        static Mesh Shaft => _shaft != null ? _shaft : _shaft = ArtMesh.Lathe(new[] { new Vector2(1f, -1f), new Vector2(0.09f, 0f) }, 22, "searchlight");

        void MakeShip(KartThing t, Look l)
        {
            var hull = new GameObject("hull").transform;
            hull.SetParent(l.T, false);
            l.Turn = hull;
            float blades = 1.64f;
            foreach (var part in KartWeaponArt.Make(hull, "gunship", 8f).GetComponentsInChildren<Transform>())
                if (part.name.StartsWith("Blade_001", StringComparison.Ordinal))   // (the pack's own)
                {
                    l.Rotor = part;
                    blades = hull.InverseTransformPoint(part.position).y + 0.1f;
                }
            if (l.Rotor == null)
            {
                l.Rotor = KartWeaponArt.Shape(hull, "rotor", KartWeaponArt.Rotor).transform;
                l.Rotor.localScale = Vector3.one * 7.2f;
                l.Rotor.localPosition = Vector3.up * 1.62f;
            }
            KartKit.Tint(Piece(l, KartKit.Disc, KartKit.Clear, Vector3.up * blades, Vector3.one * 3.5f), new Color(0.7f, 0.75f, 0.8f, 0.16f));   // 0: the blur of the blades
            l.Parts[0].transform.SetParent(hull, false);
            Piece(l, Shaft, KartKit.Light, Vector3.zero, Vector3.zero);          // 1: the beam
            Piece(l, KartKit.Disc, KartKit.Light, Vector3.zero, Vector3.zero);   // 2: its pool
            Piece(l, KartKit.Ring, KartKit.Light, Vector3.zero, Vector3.zero);
            foreach (float s in new[] { -1f, 1f })   // 4, 5: its lights
                KartKit.Tint(Piece(l, KartKit.Ball, KartKit.Solid, new Vector3(s * 0.85f, 0.1f, 0.4f), Vector3.one * 0.3f), s < 0f ? new Color(4f, 0.1f, 0.1f) : new Color(0.1f, 4f, 0.2f));
            l.Loop = AudioSystem.LoopPlayer(l.T.gameObject, "kart_rotor", -60.0);
        }

        void FrameShip(KartThing t, Look l, float dt)
        {
            Glide(t, l, dt);
            var v = t.Vel.ToUnity();
            var flat = new Vector3(v.x, 0f, v.z);
            if (flat.sqrMagnitude > 4f)
                l.T.rotation = Quaternion.Slerp(l.T.rotation, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-3.5f * dt));
            l.Turn!.localRotation = Quaternion.Euler(Mathf.Clamp(flat.magnitude * 0.9f, 0f, 17f), 0f, Mathf.Sin(_v.Clock * 1.7f) * 4f);
            l.Rotor!.Rotate(l.Turn.up, 1500f * dt, Space.World);
            if (l.Loop != null)
            {
                l.Loop.volume = (float)(0.5 * Volumes.Gain("SFX"))   /* (the engines are quiet: it needn't shout) */;
                l.Loop.pitch = 0.95f + 0.1f * Mathf.Sin(_v.Clock * 0.8f);
            }
            bool one = Calm.On || Mathf.Repeat(_v.Clock, 0.7f) < 0.35f, two = Calm.On || !one;   // (its lamps blink by turns; calm: both burn)
            l.Parts[4].enabled = one;
            l.Parts[5].enabled = two;
            var o = _v.M.KartOf(t.Target);
            bool lit = o != null && t.Age > 0.8 && !t.Lost;
            for (int i = 1; i < 4; i++)
                l.Parts[i].enabled = lit;
            if (!lit)
                return;
            // the light swings over to a new leader, it doesn't jump
            var want = KartLook.Drawn(o).position + Vector3.down * 0.35f;
            l.Spot = l.Spot == Vector3.zero ? want : Vector3.Lerp(l.Spot, want, 1f - Mathf.Exp(-9f * dt));
            var lamp = l.T.position + l.T.rotation * new Vector3(0f, -0.9f, 1.6f);
            var way = l.Spot - lamp;
            var sh = l.Parts[1].transform;
            sh.position = lamp;
            sh.rotation = Quaternion.FromToRotation(Vector3.down, way.normalized);
            sh.localScale = new Vector3(2.1f, way.magnitude, 2.1f);
            KartKit.Tint(l.Parts[1], new Color(0.34f, 0.32f, 0.22f));
            foreach (int i in new[] { 2, 3 })
            {
                var p = l.Parts[i].transform;
                p.position = l.Spot + Vector3.up * 0.12f;
                p.rotation = Lay(l.Spot);
                p.localScale = Vector3.one * 2.2f;
            }
            KartKit.Tint(l.Parts[2], new Color(0.6f, 0.56f, 0.38f));
            KartKit.Tint(l.Parts[3], new Color(1.5f, 1.35f, 0.8f));
        }

        // ------------------------------------------------------------------ circles on the road

        void MakeStrike(KartThing t, Look l)
        {
            l.T.rotation = Lay(l.T.position);
            float r = (float)t.R;
            KartKit.Tint(Piece(l, KartKit.Disc, KartKit.Clear, Vector3.up * 0.1f, Vector3.one * r), new Color(0.32f, 0.01f, 0f, 0.55f));
            Piece(l, KartKit.Disc, KartKit.Light, Vector3.up * 0.12f, Vector3.zero);   // 1: it fills up
            Piece(l, KartKit.Ring, KartKit.Light, Vector3.up * 0.14f, Vector3.one * r);
            for (int i = 0; i < 4; i++)   // four marks round it, like a gun sight
            {
                var m = Piece(l, KartKit.Beam, KartKit.Light, Vector3.zero, new Vector3(0.28f, 0.03f, 0.9f));
                m.transform.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
                m.transform.localPosition = m.transform.localRotation * Vector3.forward * (r * 0.82f) + Vector3.up * 0.15f;
            }
            bool safe = t.Kind == "safedrop";
            l.Turn = new GameObject("falling").transform;
            l.Turn.SetParent(_v.Root, false);
            l.Extra = l.Turn.gameObject;
            if (safe)
                KartWeaponArt.Make(l.Turn, "safe", 2.1f).transform.localPosition = Vector3.up * 1f;
            else
            {
                var b = KartWeaponArt.Shape(l.Turn, "bomb", KartWeaponArt.Bomb);
                b.transform.localScale = Vector3.one * 1.7f;
                b.transform.localRotation = Quaternion.LookRotation(Vector3.down);
                KartMix.At("kart_whistle", t.Pos, 0.8, 1.15);
            }
            l.Turn.position = l.T.position + Vector3.up * 40f;
        }

        void FrameStrike(KartThing t, Look l, float dt)
        {
            bool safe = t.Kind == "safedrop";
            float u = Mathf.Clamp01((float)(t.Age / t.Life)), r = (float)t.R, on = Calm.On ? 0.9f * Calm.Level(l, 1f) : Mathf.Repeat(u * u * 9f, 1f) < 0.6f ? 1f : 0.45f;   // (up once, steady till it lands)
            l.Parts[1].transform.localScale = Vector3.one * (r * u);
            KartKit.Tint(l.Parts[1], (safe ? Warm : Hot) * ((0.28f + 0.3f * u) * (Calm.On ? on : 1f)));
            for (int i = 2; i < 7; i++)
                KartKit.Tint(l.Parts[i], (safe ? Warm : Hot) * on);
            if (safe)   // (a shadow, darker and darker)
                KartKit.Tint(l.Parts[0], new Color(0f, 0f, 0f, 0.35f + 0.5f * u));
            float left = (float)(t.Life - t.Age), h = safe ? 26f * left * left + 13f * left : 24f * left;
            l.Turn!.position = l.T.position + Vector3.up * Mathf.Max(0f, h);
            l.Turn.rotation = safe ? Quaternion.Euler(Mathf.Sin(left * 7f) * 12f * left, left * 130f, Mathf.Sin(left * 9f) * 10f * left) : Quaternion.Euler(0f, _v.Clock * 500f, 0f);
        }

        // ------------------------------------------------------------------ HEAVY SAVINGS

        void MakeSafe(KartThing t, Look l)
        {
            var tilt = Lay(l.T.position);
            l.T.rotation = tilt * Quaternion.Euler(0f, l.Seed * 50f, 4f);
            KartWeaponArt.Make(l.T, "safe", 2.1f).transform.localPosition = Vector3.up * 0.95f;
            KartKit.Tint(Piece(l, Blob, KartKit.Clear, Vector3.up * 0.08f, Vector3.one * 1.9f), new Color(0.03f, 0.03f, 0.04f, 0.75f));   // broken road
            KartKit.Tint(Piece(l, KartKit.Ring, KartKit.Light, Vector3.up * 0.12f, Vector3.one * (float)t.R), Warm * 0.6f);
            for (int i = 0; i < 7; i++)
            {
                var d = Quaternion.Euler(0f, i * 51f + _v.R(-20f, 20f), 0f) * Vector3.forward;
                _v.Smoke(l.T.position + d, d * _v.R(3f, 6f) + Vector3.up * _v.R(0.5f, 2f), _v.R(1.2f, 2f), new Color(0.75f, 0.7f, 0.63f, 0.7f), 0.8f);
            }
        }

        void FrameSafe(KartThing t, Look l, float dt)
        {
            float a = (float)t.Age, left = (float)(t.Life - t.Age);
            l.T.position = t.Pos.ToUnity() + Vector3.up * (a < 0.3f ? Mathf.Sin(a / 0.3f * Mathf.PI) * 0.35f : 0f) + Vector3.down * Mathf.Max(0f, 0.6f - left) * 3f;   // (a bounce; at the end the road swallows it)
        }

        /// <summary>It blew open: gold and money everywhere.</summary>
        void Payout(Vector3 at)
        {
            _v.Glow(KartKit.Ball, at + Vector3.up, Quaternion.identity, Vector3.one, Vector3.one * 5f, new Color(2.4f, 1.8f, 0.3f), new Color(0.2f, 0.1f, 0f), 0.25f);
            _v.Glow(KartKit.Ring, at + Vector3.up * 0.2f, Quaternion.identity, Vector3.one, Vector3.one * (float)KartRace.SafeOpenR, new Color(2.4f, 1.7f, 0.2f), Color.black, 0.45f);
            for (int i = 0; i < 26; i++)
            {
                var g = i % 3 == 0 ? KartWeaponArt.Shape(_v.Root, "gold bar", k => k.Box(Vector3.zero, new Vector3(0.22f, 0.12f, 0.42f), new Color(1f, 0.72f, 0.1f)), false)
                    : KartWeaponArt.Shape(_v.Root, "bank note", k => k.Box(Vector3.zero, new Vector3(0.24f, 0.02f, 0.5f), new Color(0.35f, 0.85f, 0.4f)), false);
                g.transform.position = at + Vector3.up;
                _v.Fling(g, new Vector3(_v.R(-6f, 6f), _v.R(5f, 12f), _v.R(-6f, 6f)), _v.R(1f, 1.7f));
            }
        }

        // ------------------------------------------------------------------ PASS IT ON

        void MakeSticky(KartThing t, Look l)
        {
            l.Turn = new GameObject("bundle").transform;
            l.Turn.SetParent(l.T, false);
            KartWeaponArt.Make(l.Turn, "sticky", 0.95f);
            KartKit.Tint(Piece(l, KartKit.Ball, KartKit.Light, Vector3.up * 0.1f, Vector3.one), Hot);
            Piece(l, KartKit.Ring, KartKit.Light, Vector3.zero, Vector3.zero);
            l.Spot = t.From.ToUnity();
            l.Holder = t.Target;
        }

        void FrameSticky(KartThing t, Look l, float dt)
        {
            if (l.Holder != t.Target)
            {
                l.Holder = t.Target;   // (it jumps over)
                l.Spot = l.At;   // (where it was drawn last: T is back on the thing's own place by now)
                l.Jump = 0f;
            }
            l.Jump = Mathf.Min(1f, l.Jump + dt * 4f);
            var k = _v.M.KartOf(t.Target);
            var seat = k != null ? _v.On(t.Target, k, new Vector3(0f, 1.55f, -0.2f)) : new Pose(t.Pos.ToUnity() + Vector3.up, l.T.rotation);
            var on = seat.position;
            l.T.position = Vector3.Lerp(l.Spot, on, l.Jump) + Vector3.up * (Mathf.Sin(l.Jump * Mathf.PI) * 1.4f);
            l.At = l.T.position;
            l.T.rotation = seat.rotation;
            float left = Mathf.Max(0f, (float)(t.Life - t.Age)), u = 1f - left / (float)KartRace.StickyFuse;
            l.Beep += dt / Mathf.Lerp(0.6f, 0.08f, u);
            if (l.Beep >= 1f)
            {
                l.Beep = 0f;
                KartMix.At("dl_tick", l.T.position.ToGd(), t.Target == _v.M.MyPid ? 1.1 : 0.55, 0.9 + 0.7 * u);
            }
            float f = Calm.On ? 0.5f : l.Beep < 0.4f ? 1f : 0f;   // (it swells and reddens as it burns down; it ticks for the ears only)
            l.Turn!.localScale = Vector3.one * (1f + 0.28f * f * (0.4f + u) + 0.35f * u);
            l.Turn.localRotation = Quaternion.Euler(0f, _v.Clock * 90f, 0f);
            l.Parts[0].transform.localScale = Vector3.one * (1.1f + 0.8f * u) * (0.6f + 0.5f * f);
            KartKit.Tint(l.Parts[0], Hot * ((0.12f + 0.5f * u) * (0.25f + 0.75f * f)));
            var ring = l.Parts[1].transform;   // how far it will reach, on the road, in the last two seconds
            var under = k != null ? KartLook.Drawn(k).position + Vector3.down * 0.3f : on + Vector3.down * 1.85f;
            ring.position = under;
            ring.rotation = Lay(under);
            ring.localScale = Vector3.one * (float)KartRace.BlastR;
            float reach = Calm.Level(l, left < 2f ? 1f : 0f);
            l.Parts[1].enabled = reach > 0.01f;
            KartKit.Tint(l.Parts[1], Hot * (Calm.On ? 0.8f * reach : 0.4f + 0.6f * f));
            if (!Calm.On && l.Jump >= 1f && _v.R(0f, 1f) < dt * 20f)
                _v.Glow(KartKit.Star, l.T.position + Vector3.up * 0.55f, Quaternion.LookRotation(Vector3.up), Vector3.one * 0.35f, Vector3.one * 0.1f, new Color(3f, 2f, 0.6f), new Color(1f, 0.3f, 0f), 0.1f);
        }

        // ------------------------------------------------------------------ SMOKE SHOW

        const int Puffs = 22;

        void MakeSmoke(KartThing t, Look l)
        {
            for (int i = 0; i < Puffs; i++)
                Piece(l, Tracks.SoftPuff.Quad, KartKit.Smoke, Vector3.zero, Vector3.zero);
            var can = KartWeaponArt.Make(l.T, "smoke", 0.6f);
            can.transform.localPosition = Vector3.up * 0.2f;
            can.transform.localRotation = Quaternion.Euler(0f, l.Seed * 60f, 90f);
        }

        /// <summary>Drawn puffs in layers: a low bank of big ones, smaller ones boiling up out of it, all drifting a little; thinner right in front
        /// of the camera (you lose the road, not the picture).</summary>
        void FrameSmoke(KartThing t, Look l, float dt)
        {
            float a = (float)t.Age, left = (float)(t.Life - t.Age), grow = 1f - Mathf.Exp(-a * 4.5f), fade = Mathf.Clamp01(left / 1.6f), r = (float)t.R;
            var eye = UnityEngine.Camera.main;
            float day = KartKit.Daylight;
            for (int i = 0; i < Puffs; i++)
            {
                float q = i * 2.4f + l.Seed, life = Mathf.Repeat(a * (0.16f + 0.02f * (i % 5)) + i * 0.37f, 1f);
                bool low = i < 12;
                float d = r * 0.86f * Mathf.Sqrt((i % 12 + 0.4f) / 12f) * (low ? 1f : 0.62f);
                float up = low ? 0.85f + 0.15f * Mathf.Sin(_v.Clock * 0.9f + q) : 1.2f + 2.1f * life;
                var tr = l.Parts[i].transform;
                float drift = 0.35f * Mathf.Sin(_v.Clock * 0.6f + q * 1.7f);
                float size = (low ? 1.55f + 0.25f * Mathf.Sin(q * 3f) : Mathf.Lerp(0.9f, 1.6f, life)) * grow * (0.75f + 0.25f * fade);
                // (never into the road: a flat picture cut off by it shows a straight edge)
                tr.localPosition = new Vector3((Mathf.Cos(q) * d + drift) * grow, Mathf.Max(up * grow, size * 0.86f), (Mathf.Sin(q) * d - drift * 0.6f) * grow);
                Tracks.SoftPuff.Face(tr, i * 47f + _v.Clock * (i % 2 == 0 ? 9f : -7f));
                tr.localScale = new Vector3(size, size, 1f);
                float see = low ? 0.93f : 0.9f * Mathf.Min(1f, Mathf.Min(life * 5f, 3f * (1f - life)));
                if (eye != null)
                    see *= Mathf.Lerp(0.25f, 1f, Mathf.Clamp01((Vector3.Distance(eye.transform.position, tr.position) - 2f) / 4f));
                float g = (0.78f + 0.2f * (up / 3f) + 0.05f * Mathf.Sin(q * 5f)) * day;
                KartKit.Tint(l.Parts[i], new Color(g, g * 0.98f, Mathf.Min(1f, g * 1.05f), see * fade));
            }
        }
    }
}

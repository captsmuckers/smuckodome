using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>The looks of the ridiculous ones (Core KartRiot.cs): zombies on the road and on your back, the police car and the lane
    /// it lights up, the ball going round, the arms truck.</summary>
    public sealed partial class KartThingsView
    {
        // ------------------------------------------------------------------ DEAD WEIGHT

        void MakeZombie(KartThing t, Look l)
        {
            int kinds = 0;
            while (kinds < 8 && Models.Load("deadline/zombie_" + kinds) != null)
                kinds++;
            var z = new GameObject("zombie");
            z.transform.SetParent(l.T, false);
            if (kinds > 0 && Models.Place(z.transform, "deadline/zombie_" + t.Id % kinds, Vector3.zero, Quaternion.identity, new Vector3(0f, 1.85f, 0f), false) is { } body)
            {
                l.Zed = body.GetComponentInChildren<Animator>();
                if (l.Zed != null && l.Zed.runtimeAnimatorController == null)
                    l.Zed = null;
            }
            else
                KartWeaponArt.Shape(z.transform, "zombie", KartWeaponArt.Zombie).transform.localScale = Vector3.one * 1.75f;
            l.Turn = z.transform;
            l.T.rotation = Quaternion.Euler(0f, l.Seed * 60f, 0f);
            l.Next = _v.R(0.5f, 3f);
            // (something sickly under it, so it shows on a dark road)
            KartKit.Tint(Piece(l, KartKit.Disc, KartKit.Light, Vector3.up * 0.08f, Vector3.one * 0.95f), new Color(0.1f, 0.32f, 0.03f));
            KartKit.Tint(Piece(l, KartKit.Ring, KartKit.Light, Vector3.up * 0.09f, Vector3.one * 1.0f), new Color(0.3f, 0.95f, 0.1f));
            for (int i = 0; i < 2; i++)
                _v.Smoke(l.T.position + Vector3.up * 0.3f, Vector3.up * 1.5f, 1.2f, new Color(0.42f, 0.55f, 0.3f, 0.6f));
        }

        /// <summary>Its next move (ThirdPartySetup.ZedClips' states: walk0.., bite0.., idle0..), this zombie's own version of it.</summary>
        static void Move(Look l, string what)
        {
            if (l.Zed == null || l.Move == what)
                return;
            l.Move = what;
            int n = 0;
            while (n < 12 && l.Zed.HasState(0, Animator.StringToHash(what + n)))
                n++;
            if (n > 0)
                l.Zed.CrossFadeInFixedTime(what + (int)(l.Seed * 7f) % n, 0.2f, 0, l.Seed * 0.1f);
        }

        void FrameZombie(KartThing t, Look l, float dt)
        {
            l.Next -= dt;
            if (l.Next <= 0f)
            {
                l.Next = _v.R(2.5f, 5f);
                KartMix.At("dl_groan", t.Pos, 0.6, _v.R(0.9f, 1.15f));
            }
            var k = t.Target != 0 ? _v.M.KartOf(t.Target) : null;
            l.Parts[0].enabled = l.Parts[1].enabled = k == null;
            l.Parts[0].transform.rotation = l.Parts[1].transform.rotation = Lay(l.T.position);   // (its light lies on the slope)
            if (k != null)
            {
                // hanging on behind, on its stomach, bouncing along
                l.Jump = Mathf.Min(1f, l.Jump + dt * 5f);
                var at = k.transform.TransformPoint(new Vector3(0.12f * Mathf.Sin(l.Seed), 0.12f + 0.07f * Mathf.Abs(Mathf.Sin(_v.Clock * 17f + l.Seed)), -1.55f));
                l.T.position = Vector3.Lerp(l.T.position, at, Mathf.Max(l.Jump, 1f - Mathf.Exp(-20f * dt)));
                l.T.rotation = Quaternion.Slerp(l.T.rotation, k.transform.rotation * Quaternion.Euler(38f, Mathf.Sin(_v.Clock * 9f + l.Seed) * 14f, 0f), 1f - Mathf.Exp(-14f * dt));
                Move(l, "bite");
                return;
            }
            Glide(t, l, dt);
            var v = t.Vel.ToUnity();
            v.y = 0f;
            if (v.sqrMagnitude > 0.05f)
                l.T.rotation = Quaternion.Slerp(l.T.rotation, Quaternion.LookRotation(v), 1f - Mathf.Exp(-5f * dt));
            float left = (float)(t.Life - t.Age);
            if (left < 1f)
                l.T.position += Vector3.down * (1f - left) * 1.6f;   // (back where it came from)
            if (l.Zed != null)
                Move(l, v.sqrMagnitude > 0.05f ? "walk" : "idle");
            else
                l.Turn!.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_v.Clock * 5f + l.Seed) * 9f);
        }

        // ------------------------------------------------------------------ SNITCH

        static readonly Color CopRed = new Color(3f, 0.08f, 0.08f), CopBlue = new Color(0.08f, 0.25f, 3.4f);

        void MakePolice(KartThing t, Look l)
        {
            Stand(l, KartWeaponArt.Make(l.T, "police", 4.6f));
            foreach (float s in new[] { -1f, 1f })   // 0, 1: the lamps; 2, 3: their light on the road, down its lane
                Piece(l, KartKit.Ball, KartKit.Light, new Vector3(0.45f * s, 1.75f, 0f), Vector3.one * 0.9f);
            foreach (float s in new[] { -1f, 1f })
                Piece(l, KartKit.Beam, KartKit.Light, new Vector3(0.6f * s, 0.12f, 2.2f), new Vector3(1.1f, 0.02f, 15f));
            foreach (float s in new[] { -1f, 1f })   // 4, 5: headlights
                KartKit.Tint(Piece(l, KartKit.Ball, KartKit.Light, new Vector3(0.7f * s, 0.65f, 2.2f), Vector3.one * 0.5f), new Color(1.6f, 1.5f, 1.1f));
            l.Loop = AudioSystem.LoopPlayer(l.T.gameObject, "kart_siren", -60.0);
        }

        /// <summary>Its wheels on the ground: the holder's middle is the model's.</summary>
        static void Stand(Look l, GameObject g)
        {
            float low = float.MaxValue;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
                low = Mathf.Min(low, r.bounds.min.y);
            g.transform.position += Vector3.up * (l.T.position.y - low + 0.03f);
            l.Turn = g.transform;
        }

        void Steer(KartThing t, Look l, float dt)
        {
            Glide(t, l, dt);
            var v = t.Vel.ToUnity();
            if (v.sqrMagnitude > 0.5f)
                l.T.rotation = Quaternion.Slerp(l.T.rotation, Quaternion.LookRotation(v), 1f - Mathf.Exp(-9f * dt));
        }

        void FramePolice(KartThing t, Look l, float dt)
        {
            Steer(t, l, dt);
            bool red = Mathf.Repeat(_v.Clock, 0.36f) < 0.18f;
            float hot = Mathf.Repeat(_v.Clock, 0.09f) < 0.06f ? 1f : 0.45f;
            KartKit.Tint(l.Parts[0], red ? CopRed * hot : Color.black);
            KartKit.Tint(l.Parts[1], red ? Color.black : CopBlue * hot);
            KartKit.Tint(l.Parts[2], (red ? CopRed : CopBlue * 0.3f) * 0.3f);
            KartKit.Tint(l.Parts[3], (red ? CopRed * 0.3f : CopBlue) * 0.3f);
            if (l.Loop != null)
                l.Loop.volume = (float)(0.42 * Volumes.Gain("SFX"));
        }

        // ------------------------------------------------------------------ BALL AND CHAIN

        void MakeBall(KartThing t, Look l)
        {
            l.Turn = KartWeaponArt.Shape(l.T, "iron ball", KartWeaponArt.IronBall).transform;
            l.Turn.localScale = Vector3.one * 1.35f;
            var chain = KartWeaponArt.Shape(l.T, "ball chain", k => k.Chain(Vector3.zero, 2.5f, new Color(0.62f, 0.68f, 0.76f), 0.24f));
            l.Rotor = chain.transform;
            KartKit.Tint(Piece(l, KartKit.Ring, KartKit.Light, Vector3.zero, Vector3.one * (float)(KartRace.BallAt + 0.6)), new Color(0.9f, 0.16f, 0.08f));
        }

        void FrameBall(KartThing t, Look l, float dt)
        {
            var k = _v.M.KartOf(t.Target);
            var mid = k != null ? k.transform.position : t.Pos.ToUnity();
            l.T.position = mid;
            var o = KartRace.BallOff(t.Age);
            var off = new System.Numerics.Vector3(o.X, 0.35f, o.Y).ToUnity();
            var pole = mid + Vector3.up * 1.05f;
            l.Turn!.position = mid + off;
            l.Turn.Rotate(0f, 400f * dt, 260f * dt);
            l.Rotor!.position = pole;
            l.Rotor.rotation = Quaternion.FromToRotation(Vector3.down, (mid + off - pole).normalized);
            l.Parts[0].transform.position = mid + Vector3.down * 0.3f;
            l.Parts[0].transform.rotation = Lay(mid);
            l.Next -= dt;
            if (l.Next <= 0f)
            {
                l.Next = (float)KartRace.BallTurn * 0.5f;
                KartMix.At("whoosh", t.Pos, 0.8, 0.75);
            }
        }

        // ------------------------------------------------------------------ the arms truck

        void MakeTruck(KartThing t, Look l)
        {
            Stand(l, KartWeaponArt.Make(l.T, "truck", 5.4f));
            // what it's selling: a rack across the back with one of each kind, under the four lamps
            KartWeaponArt.Shape(l.T, "truck rack", k =>
            {
                var c = new Color(0.98f, 0.66f, 0.06f);
                foreach (float s in new[] { -1.15f, 1.15f })
                    k.Rod(new Vector3(s, 0.9f, -2.7f), new Vector3(s, 3.5f, -2.7f), 0.08f, c, -1f, 7);
                k.Rod(new Vector3(-1.4f, 3.45f, -2.7f), new Vector3(1.4f, 3.45f, -2.7f), 0.1f, c, -1f, 8);
                k.Box(new Vector3(0f, 0.95f, -2.75f), new Vector3(2.5f, 0.16f, 0.7f), c);
            });
            for (int i = 0; i < 4; i++)
            {
                float x = -1.05f + 0.7f * i;
                var w = KartWeaponArt.Hanging(l.T, (KartClass)i, 0.95f);
                w.transform.localPosition = new Vector3(x, 2.35f, -2.75f);
                KartKit.Tint(Piece(l, KartKit.Ball, KartKit.Solid, new Vector3(x, 3.45f, -2.85f), Vector3.one * 0.36f), KartWeaponArt.Of((KartClass)i) * 1.3f);
            }
            Piece(l, KartKit.Ring, KartKit.Light, Vector3.up * 0.12f, Vector3.one * 3.2f);   // 4: come and get it
            foreach (float s in new[] { -1f, 1f })   // 5, 6: its beacons
                Piece(l, KartKit.Ball, KartKit.Light, new Vector3(0.7f * s, 2.35f, 0.7f), Vector3.one * 0.7f);
            l.Next = 2.2f;
            l.Loop = AudioSystem.LoopPlayer(l.T.gameObject, "veh_engine_big", -60.0);
        }

        void FrameTruck(KartThing t, Look l, float dt)
        {
            Steer(t, l, dt);
            bool on = Mathf.Repeat(_v.Clock, 0.5f) < 0.25f;
            var amber = new Color(2.6f, 1.2f, 0.05f);
            KartKit.Tint(l.Parts[4], amber * (on ? 0.7f : 0.3f));
            KartKit.Tint(l.Parts[5], on ? amber : Color.black);
            KartKit.Tint(l.Parts[6], on ? Color.black : amber);
            if (l.Loop != null)
                l.Loop.volume = (float)(0.35 * Volumes.Gain("SFX"));
            l.Next -= dt;
            if (l.Next <= 0f)
            {
                l.Next = 1.6f;   // (iron rolling about in the back; no horn: the owner can't stand them)
                KartMix.At("veh_rattle", t.Pos, 1.1, _v.R(0.75f, 0.95f));
            }
        }

        // ------------------------------------------------------------------ how they go

        /// <summary>A zombie flies off in a heap, a wrecked police car rolls over, the ball breaks loose.</summary>
        void Leave(KartThing t, string how, Look l)
        {
            if (t.Kind == "lilith")
            {
                LilithLeaves(l);
                return;
            }
            if (l.Turn == null || how == "fade" || (t.Kind != "zombie" && t.Kind != "police" && t.Kind != "ball"))
            {
                if (t.Kind == "truck" || t.Kind == "police")
                    for (int i = 0; i < 5; i++)
                        _v.Smoke(l.T.position + Vector3.up * 0.7f, new Vector3(_v.R(-3f, 3f), 2f, _v.R(-3f, 3f)), 2.2f, new Color(0.85f, 0.83f, 0.8f, 0.7f), 0.9f);
                return;
            }
            var v = new Vector3(_v.R(-4f, 4f), _v.R(6f, 9f), _v.R(-4f, 4f)) + Vector3.ClampMagnitude(t.Vel.ToUnity(), 16f) * 0.4f;
            _v.Fling(l.Turn.gameObject, v, t.Kind == "police" ? 1.4f : 1.2f);
            if (t.Kind != "zombie")
                return;
            KartMix.At("dl_zdeath", t.Pos, 0.8, 1.1);
            if (how == "splat")
                for (int i = 0; i < 6; i++)
                    _v.Smoke(l.T.position + Vector3.up, new Vector3(_v.R(-4f, 4f), _v.R(1f, 4f), _v.R(-4f, 4f)), _v.R(0.6f, 1.2f), new Color(0.35f, 0.62f, 0.16f, 0.85f), 0.6f);
        }
    }

    public sealed partial class KartArmsView
    {
        // ------------------------------------------------------------------ BIGGER PROBLEM

        GameObject? _tank;
        AudioSource? _tankLoop;
        float _tankAge, _dustT, _recoil;

        /// <summary>The kart is a tank: it swells up out of a cloud of smoke with the kart gone from sight, and pops back again.</summary>
        void Tank(bool on, float dt)
        {
            if (on != (_tank != null))
            {
                for (int i = 0; i < 9; i++)
                    _v.Smoke(Tr.position + Vector3.up * 0.6f, new Vector3(_v.R(-4f, 4f), _v.R(1f, 4f), _v.R(-4f, 4f)), _v.R(1.4f, 2.4f), new Color(0.9f, 0.88f, 0.82f, 0.8f), 0.7f);
                if (on)
                {
                    _tank = KartWeaponArt.Make(_root, "tank", 3.9f);
                    float low = float.MaxValue;
                    foreach (var r in _tank.GetComponentsInChildren<Renderer>())
                        low = Mathf.Min(low, r.bounds.min.y);
                    _tank.transform.position += Vector3.up * (Tr.position.y - 0.4f - low);
                    if (Models.Load("kart/item/tank") != null && Body.Data.TryGetValue("color", out var cv) && cv is System.Collections.IList cl && cl.Count >= 3)
                    {
                        // in its driver's color
                        var paint = new Color(Convert.ToSingle(cl[0]), Convert.ToSingle(cl[1]), Convert.ToSingle(cl[2]));
                        foreach (var r in _tank.GetComponentsInChildren<Renderer>())
                            KartKit.Tint(r, Color.Lerp(paint, new Color(0.5f, 0.5f, 0.45f), 0.25f), paint * 0.1f);
                    }
                    _tankLoop = AudioSystem.LoopPlayer(_tank, "veh_engine_big", -60.0);
                    _tankAge = 0f;
                }
                else
                {
                    Object.Destroy(_tank);
                    _tank = null;
                }
                foreach (Transform c in _root)
                    if (_tank == null || c != _tank.transform)
                        c.gameObject.SetActive(!on);
                _flicker = true;
                KartShown(!on);
            }
            if (_tank == null)
                return;
            _tankAge += dt;
            float u = Mathf.Min(1f, _tankAge * 4f), swell = u < 1f ? 1f + 0.25f * Mathf.Sin(u * Mathf.PI) - (1f - u) * 0.8f : 1f;
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 4f);
            _tank.transform.localScale = Vector3.one * swell;
            _tank.transform.localRotation = Quaternion.Euler(-7f * _recoil + Mathf.Sin(_v.Clock * 31f) * 0.5f, 0f, Mathf.Sin(_v.Clock * 23f) * 0.6f);
            if (_tankLoop != null)
            {
                _tankLoop.volume = (float)(0.45 * Volumes.Gain("SFX"));
                _tankLoop.pitch = 0.8f + Mathf.Clamp(_vel.magnitude, 0f, 18f) * 0.03f;
            }
            _dustT -= dt;
            if (_dustT <= 0f && _vel.magnitude > 3f)
            {
                _dustT = 0.06f;
                foreach (float s in new[] { -0.95f, 0.95f })
                    _v.Smoke(Tr.TransformPoint(new Vector3(s, -0.3f, -1.5f)), Vector3.up * 1.3f - Tr.forward * 1.5f, _v.R(0.7f, 1.2f), new Color(0.6f, 0.55f, 0.48f, 0.55f), 0.6f);
            }
        }

        /// <summary>The cannon.</summary>
        void Shell(bool back)
        {
            if (_tank == null)
                return;   // (that press made the tank)
            _recoil = 1f;
            var d = Tr.forward * (back ? -1f : 1f);
            var m = Tr.position + Vector3.up * 1.05f + d * 2.6f;
            _v.Flash(m, d, 2.6f);
            for (int i = 0; i < 7; i++)
                _v.Smoke(m + d * _v.R(0f, 1.4f), d * _v.R(2f, 8f) + new Vector3(_v.R(-2f, 2f), 1f, _v.R(-2f, 2f)), _v.R(1f, 1.9f), new Color(0.9f, 0.87f, 0.82f, 0.7f), 0.7f);
        }
    }

    public static partial class KartWeaponArt
    {
        static void Tank(KartKit k)
        {
            Color a = new Color(0.45f, 0.58f, 0.26f), b = new Color(0.34f, 0.45f, 0.2f);
            foreach (float s in new[] { -0.3f, 0.3f })
            {
                k.Box(V(s, -0.13f, 0f), V(0.17f, 0.24f, 0.98f), Dark, null, 0.07f);
                for (int i = 0; i < 5; i++)
                    k.Rod(V(s + Mathf.Sign(s) * 0.07f, -0.15f, -0.36f + 0.18f * i), V(s + Mathf.Sign(s) * 0.1f, -0.15f, -0.36f + 0.18f * i), 0.08f, Steel, -1f, 10);
                k.Box(V(s, 0.01f, 0f), V(0.2f, 0.04f, 1f), b);
            }
            k.Box(V(0, 0.0f, 0f), V(0.5f, 0.2f, 0.9f), a, null, 0.05f);
            k.Turn(V(0, 0.09f, -0.06f), Vector3.up, a, 14, P(0.25f, 0f), P(0.23f, 0.14f), P(0.14f, 0.2f));
            k.Rod(V(0, 0.17f, 0.1f), V(0, 0.19f, 0.62f), 0.045f, b);
            k.Rod(V(0, 0.19f, 0.58f), V(0, 0.19f, 0.68f), 0.065f, Dark);
            k.Rod(V(0.09f, 0.26f, -0.1f), V(0.09f, 0.32f, -0.1f), 0.07f, Red);
        }

        static void Police(KartKit k)
        {
            Color black = new Color(0.1f, 0.1f, 0.13f);
            k.Box(V(0, 0.0f, 0f), V(0.44f, 0.15f, 1f), black, null, 0.04f);
            k.Box(V(0, 0.01f, 0.0f), V(0.45f, 0.13f, 0.36f), Bone, null, 0.02f);
            k.Box(V(0, 0.13f, -0.05f), V(0.38f, 0.15f, 0.44f), new Color(0.3f, 0.42f, 0.52f), null, 0.05f);
            k.Box(V(0, 0.21f, -0.05f), V(0.36f, 0.03f, 0.34f), Bone, null, 0.01f);
            k.Box(V(-0.08f, 0.25f, -0.05f), V(0.14f, 0.05f, 0.07f), Red);
            k.Box(V(0.08f, 0.25f, -0.05f), V(0.14f, 0.05f, 0.07f), Blue);
            foreach (float x in new[] { -0.21f, 0.21f })
                foreach (float z in new[] { -0.31f, 0.32f })
                    k.Rod(V(x - 0.04f, -0.08f, z), V(x + 0.04f, -0.08f, z), 0.09f, Dark, -1f, 12);
            foreach (float x in new[] { -0.15f, 0.15f })
                k.Box(V(x, 0.02f, 0.5f), V(0.09f, 0.05f, 0.03f), Brass);
        }

        /// <summary>The arms truck where no pack has one.</summary>
        static void Truck(KartKit k)
        {
            Color a = new Color(0.45f, 0.58f, 0.26f);
            k.Box(V(0, 0.02f, 0.3f), V(0.42f, 0.2f, 0.36f), a, null, 0.04f);
            k.Box(V(0, 0.17f, 0.2f), V(0.4f, 0.18f, 0.22f), new Color(0.3f, 0.42f, 0.52f), null, 0.04f);
            k.Box(V(0, 0.27f, 0.2f), V(0.42f, 0.03f, 0.26f), a);
            k.Box(V(0, 0.0f, -0.2f), V(0.44f, 0.16f, 0.58f), a * 0.85f, null, 0.03f);
            foreach (float x in new[] { -0.2f, 0.2f })
                foreach (float z in new[] { -0.3f, 0.32f })
                    k.Rod(V(x - 0.05f, -0.1f, z), V(x + 0.05f, -0.1f, z), 0.115f, Dark, -1f, 12);
        }

        /// <summary>A crate that can't quite hold them: green arms out between the boards.</summary>
        static void Crate(KartKit k)
        {
            var skin = new Color(0.45f, 0.7f, 0.32f);
            for (int i = 0; i < 4; i++)
                foreach (var (f, r) in new[] { (Vector3.forward, 0f), (Vector3.back, 0f), (Vector3.left, 90f), (Vector3.right, 90f) })
                    k.Box(f * 0.36f + V(0, -0.36f + 0.24f * i, 0), V(0.8f, 0.13f, 0.06f), Wood * (0.8f + 0.08f * (i % 3)), Quaternion.Euler(0, r, i % 2 == 0 ? 2f : -2f), 0.01f);
            k.Box(V(0, 0, 0), V(0.66f, 0.8f, 0.66f), Black);
            for (int i = 0; i < 5; i++)
            {
                var o = Quaternion.Euler(0, i * 72 + 20, 0) * Vector3.forward;
                var a = o * 0.33f + V(0, -0.12f + 0.24f * (i % 3), 0);
                var b = a + o * 0.26f + Vector3.up * 0.1f;
                k.Rod(a, b, 0.055f, skin, 0.045f, 7);
                for (int q = -1; q <= 1; q++)
                    k.Rod(b, b + o * 0.1f + Vector3.up * 0.05f + Vector3.Cross(o, Vector3.up) * (0.05f * q), 0.02f, skin, 0.012f, 5);
            }
            k.Add(KartKit.Ball, Matrix4x4.TRS(V(0, 0.5f, 0), Quaternion.identity, V(0.36f, 0.4f, 0.36f)), skin);
            foreach (float s in new[] { -1f, 1f })
                k.Add(KartKit.Ball, Matrix4x4.TRS(V(0.08f * s, 0.55f, -0.16f), Quaternion.identity, Vector3.one * 0.09f), new Color(1f, 0.95f, 0.3f));
        }

        /// <summary>An iron ball with spikes, about 1 across.</summary>
        public static void IronBall(KartKit k)
        {
            var iron = new Color(0.27f, 0.29f, 0.35f);
            k.Add(KartKit.Ball, Matrix4x4.Scale(Vector3.one * 0.8f), iron);
            foreach (var d in new[] { V(1, 0, 0), V(-1, 0, 0), V(0, 1, 0), V(0, -1, 0), V(0, 0, 1), V(0, 0, -1), V(1, 1, 1), V(-1, 1, 1), V(1, -1, 1), V(1, 1, -1), V(-1, -1, 1), V(-1, 1, -1), V(1, -1, -1), V(-1, -1, -1) })
                k.Rod(d.normalized * 0.36f, d.normalized * 0.58f, 0.085f, Steel, 0.004f, 6);
        }

        /// <summary>A zombie where no pack has one, 1 high, its feet at the origin, arms out ahead.</summary>
        public static void Zombie(KartKit k)
        {
            Color skin = new Color(0.45f, 0.7f, 0.32f), shirt = new Color(0.5f, 0.32f, 0.42f), legs = new Color(0.27f, 0.3f, 0.42f);
            foreach (float s in new[] { -0.09f, 0.09f })
            {
                k.Rod(V(s, 0, 0.02f * Mathf.Sign(s)), V(s, 0.42f, 0), 0.07f, legs, -1f, 8);
                k.Rod(V(s * 2f, 0.72f, 0), V(s * 1.8f, 0.7f + s, 0.36f), 0.05f, skin, -1f, 7);
            }
            k.Box(V(0, 0.58f, 0), V(0.34f, 0.36f, 0.2f), shirt, Quaternion.Euler(8, 0, 4), 0.05f);
            k.Add(KartKit.Ball, Matrix4x4.TRS(V(0.03f, 0.89f, 0.05f), Quaternion.identity, V(0.25f, 0.28f, 0.25f)), skin);
            foreach (float s in new[] { -1f, 1f })
                k.Add(KartKit.Ball, Matrix4x4.TRS(V(0.03f + 0.055f * s, 0.92f, 0.16f), Quaternion.identity, Vector3.one * 0.06f), new Color(1f, 0.95f, 0.3f));
            k.Box(V(0.03f, 0.82f, 0.16f), V(0.11f, 0.04f, 0.04f), Black);
        }
    }
}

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

        /// <summary>Ours, not a pack's: green, big-headed, all of it by joints (KartWeaponArt.ZedAt) moved slowly here.</summary>
        void MakeZombie(KartThing t, Look l)
        {
            int kind = t.Id % 3;
            var z = new GameObject("zombie").transform;
            z.SetParent(l.T, false);
            l.Turn = z;
            for (int i = 0; i < KartWeaponArt.ZedAt.Length; i++)
            {
                var g = i == 0 ? KartWeaponArt.Shape(z, "zed torso " + kind, k => KartWeaponArt.ZedTorso(k, kind)) : i == 1 ? KartWeaponArt.Shape(z, "zed head " + kind, k => KartWeaponArt.ZedHead(k, kind))
                    : i < 4 ? KartWeaponArt.Shape(z, "zed arm " + kind, k => KartWeaponArt.ZedArm(k, kind)) : KartWeaponArt.Shape(z, "zed leg", KartWeaponArt.ZedLeg);
                g.transform.localPosition = KartWeaponArt.ZedAt[i];
                l.Wheels.Add(g.transform);
            }
            l.T.rotation = Quaternion.Euler(0f, l.Seed * 60f, 0f);
            l.Next = _v.R(0.5f, 3f);
            // (something sickly under it, so it shows on a dark road)
            KartKit.Tint(Piece(l, KartKit.Disc, KartKit.Light, Vector3.up * 0.08f, Vector3.one * 0.95f), new Color(0.1f, 0.32f, 0.03f));
            KartKit.Tint(Piece(l, KartKit.Ring, KartKit.Light, Vector3.up * 0.09f, Vector3.one * 1.0f), new Color(0.3f, 0.95f, 0.1f));
            for (int i = 0; i < 2; i++)
                _v.Smoke(l.T.position + Vector3.up * 0.3f, Vector3.up * 1.5f, 1.2f, new Color(0.42f, 0.55f, 0.3f, 0.6f));
        }

        /// <summary>One slow shamble (walk 0..1), or strung out behind a kart (hang 0..1). Nothing in it is quicker than about once a second.</summary>
        void Shamble(Look l, float walk, float hang)
        {
            float p = _v.Clock * 4.6f + l.Seed, s = Mathf.Sin(p), slow = Mathf.Sin(_v.Clock * 1.7f + l.Seed);
            void Set(int i, Vector3 up, Vector3 down) => l.Wheels[i].localRotation = Quaternion.Slerp(Quaternion.Euler(up), Quaternion.Euler(down), hang);
            Set(0, new Vector3(12f + 2f * slow, 3f * s * walk, 4f * s * walk), new Vector3(-6f, 0f, 3f * slow));
            Set(1, new Vector3(4f + 3f * slow, 6f * slow, -14f - 3f * s * walk), new Vector3(-58f + 4f * slow, 9f * slow, 0f));
            Set(2, new Vector3(-84f + 5f * slow, 8f, 0f), new Vector3(-168f, 10f, 0f));
            Set(3, new Vector3(-66f - 5f * slow, -8f, 0f), new Vector3(-168f, -10f, 0f));
            Set(4, new Vector3(24f * s * walk, 0f, 0f), new Vector3(9f + 7f * slow, 0f, -5f));
            Set(5, new Vector3(-24f * s * walk, 0f, 0f), new Vector3(9f - 7f * slow, 0f, 5f));
            l.Turn!.localPosition = Vector3.up * (0.03f * Mathf.Abs(s) * walk * (1f - hang));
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
                // it has the kart by the tail and is dragged along flat, feet last; it swings out a little in the bends, slowly
                if (l.Holder != t.Target)
                {
                    l.Holder = t.Target;
                    l.Spot = l.At == Vector3.zero ? l.T.position : l.At;   // (from where it stood)
                }
                l.Jump = Mathf.Min(1f, l.Jump + dt * 4f);
                float e = l.Jump * l.Jump * (3f - 2f * l.Jump);
                var kart = KartLook.Drawn(k);   // (drawn: a tick's place is up to 40 cm off it)
                var rot = kart.rotation * Quaternion.Euler(0f, 5f * Mathf.Sin(_v.Clock * 2.2f + l.Seed), 0f) * Quaternion.Euler(80f, 0f, 0f);
                var at = KartLook.Spot(k, new Vector3(0f, 0.12f, -1.0f)).position + rot * new Vector3(0f, -1.95f, 0f);
                l.T.position = Vector3.Lerp(l.Spot, at, e);
                l.T.rotation = Quaternion.Slerp(l.T.rotation, rot, e >= 1f ? 1f : 1f - Mathf.Exp(-(6f + 20f * e) * dt));
                Shamble(l, 0f, e);
                l.Beep -= dt;
                if (l.Beep <= 0f)
                {
                    l.Beep = 0.09f;   // (his heels raise dust)
                    _v.Smoke(l.T.position + Vector3.up * 0.1f, Vector3.up * 0.8f, 0.7f, new Color(0.6f, 0.56f, 0.5f, 0.45f), 0.5f);
                }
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
            l.Jump = Mathf.MoveTowards(l.Jump, 0f, dt * 4f);
            l.Seen = Mathf.MoveTowards(l.Seen, v.sqrMagnitude > 0.05f ? 1f : 0f, dt * 2.5f);
            Shamble(l, l.Seen, l.Jump);
        }

        // ------------------------------------------------------------------ SNITCH

        static readonly Color CopRed = new Color(3f, 0.08f, 0.08f), CopBlue = new Color(0.08f, 0.25f, 3.4f);

        void MakePolice(KartThing t, Look l)
        {
            var body = Rolling(l, "pursuit wagon", KartWeaponArt.CopWheels, i => i < 2 ? "cop wheel" : "cop wheel big", i => i < 2 ? KartWeaponArt.CopFront : KartWeaponArt.CopRear);
            KartWeaponArt.Shape(body, "pursuit wagon", KartWeaponArt.CopTrim);
            KartWeaponArt.Shape(body, "pursuit paint", KartWeaponArt.CopPaint).GetComponent<Renderer>().sharedMaterial = Lacquer;
            foreach (float s in new[] { -1f, 1f })   // 0, 1: the lamps on its roof; 2, 3: their light on the road, down its lane
                Piece(l, KartKit.Ball, KartKit.Light, new Vector3(0.27f * s, 1.84f, -0.1f), Vector3.one * 0.5f);
            foreach (float s in new[] { -1f, 1f })
                Piece(l, KartKit.Beam, KartKit.Light, new Vector3(0.6f * s, 0.12f, 2.2f), new Vector3(1.1f, 0.02f, 15f));
            foreach (float s in new[] { -1f, 1f })   // 4, 5: headlights
                KartKit.Tint(Piece(l, KartKit.Ball, KartKit.Light, new Vector3(0.42f * s, 0.95f, 1.66f), Vector3.one * 0.34f), new Color(1.3f, 1.15f, 0.75f));
            l.Loop = AudioSystem.LoopPlayer(l.T.gameObject, "kart_siren", -60.0);
        }

        /// <summary>A body with wheels of its own to turn (front pair first).</summary>
        static Transform Rolling(Look l, string name, (Vector3 At, float R, float W)[] wheels, Func<int, string> id, Func<int, Action<KartKit>> make)
        {
            var body = new GameObject(name).transform;
            body.SetParent(l.T, false);
            l.Turn = body;
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = KartWeaponArt.Shape(body, id(i), make(i)).transform;
                w.localPosition = wheels[i].At;
                l.Wheels.Add(w);
            }
            return body;
        }

        /// <summary>Its wheels roll as fast as it goes and the front ones turn into the bend; the body leans out of it a little.</summary>
        void Roll(KartThing t, Look l, (Vector3 At, float R, float W)[] wheels, float dt, float lean)
        {
            float v = t.Vel.ToUnity().magnitude, turn = dt > 0f ? Vector3.SignedAngle(l.Spot, l.T.forward, Vector3.up) / dt : 0f;
            l.Spot = l.T.forward;
            l.Seen = Mathf.Lerp(l.Seen, Mathf.Clamp(turn, -90f, 90f), 1f - Mathf.Exp(-2.5f * dt));
            l.Beep = Mathf.Repeat(l.Beep + v * dt, 1000f);
            for (int i = 0; i < l.Wheels.Count; i++)
                l.Wheels[i].localRotation = Quaternion.Euler(0f, i < 2 ? l.Seen * 0.3f : 0f, 0f) * Quaternion.Euler(Mathf.Repeat(l.Beep / wheels[i].R * Mathf.Rad2Deg, 360f), 0f, 0f);
            l.Turn!.localRotation = Quaternion.Euler(0f, 0f, l.Seen * lean);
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
            Roll(t, l, KartWeaponArt.CopWheels, dt, 0.06f);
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
            var mid = k != null ? KartLook.Drawn(k).position : t.Pos.ToUnity();
            l.T.position = mid;
            var o = KartRace.BallOff(t.Age);
            var off = new System.Numerics.Vector3(o.X, 0.35f, o.Y).ToUnity();
            off *= Mathf.Max(0.35f, (float)_v.M.Ray((mid + Vector3.up * 0.5f).ToGd(), (mid + Vector3.up * 0.5f + off * 1.2f).ToGd()));   // (a wall in the way: the chain gives)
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
            var body = Rolling(l, "arms truck", KartWeaponArt.TruckWheels, _ => "truck wheel", _ => KartWeaponArt.TruckWheel);
            KartWeaponArt.Shape(body, "arms truck", KartWeaponArt.TruckBody);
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
                Piece(l, KartKit.Ball, KartKit.Light, new Vector3(0.6f * s, 2.12f, 0.94f), Vector3.one * 0.5f);
            l.Next = 2.2f;
            l.Loop = AudioSystem.LoopPlayer(l.T.gameObject, "veh_engine_big", -60.0);
        }

        void FrameTruck(KartThing t, Look l, float dt)
        {
            Steer(t, l, dt);
            Roll(t, l, KartWeaponArt.TruckWheels, dt, 0.04f);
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
        readonly List<Renderer> _inside = new List<Renderer>();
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
                    _tank = new GameObject("tank");
                    _tank.transform.SetParent(_root, false);
                    _tank.transform.position = Tr.position + Tr.up * -0.4f;
                    KartWeaponArt.Shape(_tank.transform, "tank iron", KartWeaponArt.TankIron);
                    var hull = KartWeaponArt.Shape(_tank.transform, "tank paint", KartWeaponArt.TankPaint).GetComponent<Renderer>();
                    var paint = new Color(0.5f, 0.6f, 0.26f);
                    if (Body.Data.TryGetValue("color", out var cv) && cv is System.Collections.IList cl && cl.Count >= 3)   // in its driver's color
                        paint = new Color(Convert.ToSingle(cl[0]), Convert.ToSingle(cl[1]), Convert.ToSingle(cl[2]));
                    KartKit.Tint(hull, Color.Lerp(paint, Color.white, 0.06f), paint * 0.12f);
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
                // (whoever drives it is inside: nobody hangs out of it when it goes over a jump)
                foreach (var r in _inside)
                    if (r != null)
                        r.forceRenderingOff = false;
                _inside.Clear();
                if (on && _v.M.Game.PlayersByPeer.TryGetValue(_pid, out var who) && who is PlayerBody pb && pb.Valid)
                    foreach (var r in pb.GetComponentsInChildren<Renderer>(true))
                        if (!r.forceRenderingOff)
                        {
                            r.forceRenderingOff = true;
                            _inside.Add(r);
                        }
            }
            if (_tank == null)
                return;
            _tankAge += dt;
            float u = Mathf.Min(1f, _tankAge * 4f), swell = u < 1f ? 1f + 0.25f * Mathf.Sin(u * Mathf.PI) - (1f - u) * 0.8f : 1f;
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 4f);
            _tank.transform.localScale = Vector3.one * swell;
            _tank.transform.localRotation = Quaternion.Euler(-7f * _recoil, 0f, 0f);   // (it kicks when it fires; it doesn't shiver)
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
            var m = Tr.position + Tr.up * 0.82f + d * 2.0f;
            _v.Flash(m, d, 2.6f);
            for (int i = 0; i < 7; i++)
                _v.Smoke(m + d * _v.R(0f, 1.4f), d * _v.R(2f, 8f) + new Vector3(_v.R(-2f, 2f), 1f, _v.R(-2f, 2f)), _v.R(1f, 1.9f), new Color(0.9f, 0.87f, 0.82f, 0.7f), 0.7f);
        }
    }

    public static partial class KartWeaponArt
    {


        /// <summary>A crate that can't quite hold them: green arms out between the boards.</summary>
        static void Crate(KartKit k)
        {
            var skin = Rot;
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
            // two of them look out, one each way
            k.Sub(q => ZedHead(q, 1), V(-0.13f, 0.34f, 0.1f)).Sub(q => ZedHead(q, 0), V(0.15f, 0.4f, -0.12f), 180f);
        }

        /// <summary>An iron ball with spikes, about 1 across.</summary>
        public static void IronBall(KartKit k)
        {
            var iron = new Color(0.27f, 0.29f, 0.35f);
            k.Add(KartKit.Ball, Matrix4x4.Scale(Vector3.one * 0.8f), iron);
            foreach (var d in new[] { V(1, 0, 0), V(-1, 0, 0), V(0, 1, 0), V(0, -1, 0), V(0, 0, 1), V(0, 0, -1), V(1, 1, 1), V(-1, 1, 1), V(1, -1, 1), V(1, 1, -1), V(-1, -1, 1), V(-1, 1, -1), V(1, -1, -1), V(-1, -1, -1) })
                k.Rod(d.normalized * 0.36f, d.normalized * 0.58f, 0.085f, Steel, 0.004f, 6);
        }

    }
}

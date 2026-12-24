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
    /// <summary>The looks of the ridiculous ones (Core KartRiot.cs): the police car and the lane it lights up, the ball
    /// going round on its chain; the tank a kart turns into.</summary>
    public sealed partial class KartThingsView
    {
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
            // LARGE: red and blue by turns, for whoever drives right behind them
            if (!Calm.On)
            {   // (red, blue, red, blue; and each of them stutters)
                bool red = Mathf.Repeat(_v.Clock, 0.36f) < 0.18f;
                float hot = Mathf.Repeat(_v.Clock, 0.09f) < 0.06f ? 1f : 0.45f;
                KartKit.Tint(l.Parts[0], red ? CopRed * hot : Color.black);
                KartKit.Tint(l.Parts[1], red ? Color.black : CopBlue * hot);
                KartKit.Tint(l.Parts[2], (red ? CopRed : CopBlue * 0.3f) * 0.3f);
                KartKit.Tint(l.Parts[3], (red ? CopRed * 0.3f : CopBlue) * 0.3f);
            }
            else
            {
            // (both lamps burn, red and blue side by side: they don't take turns)
            KartKit.Tint(l.Parts[0], Calm.Glow(l.Parts[0], CopRed * 0.8f, true));
            KartKit.Tint(l.Parts[1], Calm.Glow(l.Parts[1], CopBlue * 0.8f, true));
            KartKit.Tint(l.Parts[2], Calm.Glow(l.Parts[2], CopRed * 0.25f, true));
            KartKit.Tint(l.Parts[3], Calm.Glow(l.Parts[3], CopBlue * 0.25f, true));
            }
            if (l.Loop != null)
                l.Loop.volume = (float)(0.42 * Volumes.Gain("SFX"));
        }

        // ------------------------------------------------------------------ BALL AND CHAIN

        /// <summary>One link's place on the chain (m), and how many there are with the ball all the way out.</summary>
        const float LinkStep = 0.27f;

        void MakeBall(KartThing t, Look l)
        {
            l.Turn = KartWeaponArt.Shape(l.T, "iron ball", KartWeaponArt.IronBall).transform;
            l.Turn.localScale = Vector3.one * 1.35f;
            KartKit.Tint(Piece(l, KartKit.Ring, KartKit.Light, Vector3.zero, Vector3.one * (float)(KartRace.BallAt + 0.6)), new Color(0.9f, 0.16f, 0.08f));
            for (int i = 0; i < 12; i++)
            {
                var k = KartWeaponArt.Shape(l.T, "chain link", KartWeaponArt.ChainLink).transform;
                k.gameObject.SetActive(false);
                l.Wheels.Add(k);
            }
            l.Seen = 1f;
        }

        /// <summary>The ball is where Core has it (KartRace.BallOff, round the kart); its chain is taut from the swivel on the kart's hoop to the ring on the ball, whatever
        /// the kart does. Where a wall's in the way the ball comes in and the swivel takes up the slack.</summary>
        void FrameBall(KartThing t, Look l, float dt)
        {
            var k = _v.M.KartOf(t.Target);
            var mid = k != null ? KartLook.Drawn(k).position : t.Pos.ToUnity();
            l.T.position = mid;
            var o = KartRace.BallOff(t.Age);
            var off = new System.Numerics.Vector3(o.X, 0.35f, o.Y).ToUnity();
            float free = Mathf.Max(0.35f, (float)_v.M.Ray((mid + Vector3.up * 0.5f).ToGd(), (mid + Vector3.up * 0.5f + off * 1.2f).ToGd()));
            l.Seen = Mathf.Min(free, Mathf.MoveTowards(l.Seen, 1f, dt * 2.5f));   // (in at once, out again gently)
            var ball = mid + off * l.Seen;
            if (l.Extra == null && _v.Karts.TryGetValue(t.Target, out var arms))
                l.Extra = arms.Hoop();
            var swivel = l.Extra != null ? l.Extra.transform.Find("swivel") : null;
            var hub = swivel != null ? swivel.position : mid + Vector3.up * KartWeaponArt.HoopTop.y;
            var way = (ball - hub).normalized;
            if (swivel != null)
                swivel.rotation = Quaternion.LookRotation(way, Vector3.up);
            l.Turn!.position = ball;
            l.Turn.rotation = Quaternion.FromToRotation(Vector3.up, -way) * Quaternion.Euler(0f, _v.Clock * 140f, 0f);   // (its ring to the chain; it spins on it)
            Vector3 a = hub + way * KartWeaponArt.EyeAt, b = ball - way * (KartWeaponArt.BallRing * 1.35f);
            float len = Vector3.Distance(a, b);
            // (as many links as keep them near their own size; a new count only when they'd bunch up or stretch by a fifth, so they don't hop to and fro)
            if (l.Holder < 2 || len / (l.Holder - 1) < LinkStep * 0.8f || len / (l.Holder - 1) > LinkStep * 1.2f)
                l.Holder = Mathf.Clamp(Mathf.RoundToInt(len / LinkStep) + 1, 2, l.Wheels.Count);
            var along = Quaternion.FromToRotation(Vector3.up, way);
            for (int i = 0; i < l.Wheels.Count; i++)
            {
                var g = l.Wheels[i];
                bool on = i < l.Holder;
                if (g.gameObject.activeSelf != on)
                    g.gameObject.SetActive(on);
                if (!on)
                    continue;
                g.SetPositionAndRotation(Vector3.Lerp(a, b, i / (l.Holder - 1f)), along * Quaternion.Euler(0f, i % 2 * 90f, 0f));
                g.localScale = new Vector3(1f, len / (l.Holder - 1) / LinkStep, 1f);
            }
            l.Parts[0].transform.position = mid + Vector3.down * 0.3f;
            l.Parts[0].transform.rotation = Lay(mid);
            l.Next -= dt;
            if (l.Next <= 0f)
            {
                l.Next = (float)KartRace.BallTurn * 0.5f;
                KartMix.At("whoosh", t.Pos, 0.8, 0.75);
            }
        }

        // ------------------------------------------------------------------ how they go

        /// <summary>A wrecked police car rolls over, the ball breaks loose.</summary>
        void Leave(KartThing t, string how, Look l)
        {
            if (t.Kind == "lilith")
            {
                LilithLeaves(l);
                return;
            }
            if (l.Turn == null || how == "fade" || (t.Kind != "police" && t.Kind != "ball"))
            {
                if (t.Kind == "police")
                    for (int i = 0; i < 5; i++)
                        _v.Smoke(l.T.position + Vector3.up * 0.7f, new Vector3(_v.R(-3f, 3f), 2f, _v.R(-3f, 3f)), 2.2f, new Color(0.85f, 0.83f, 0.8f, 0.7f), 0.9f);
                return;
            }
            var v = new Vector3(_v.R(-4f, 4f), _v.R(6f, 9f), _v.R(-4f, 4f)) + Vector3.ClampMagnitude(t.Vel.ToUnity(), 16f) * 0.4f;
            _v.Fling(l.Turn.gameObject, v, t.Kind == "police" ? 1.4f : 1.2f);
        }
    }

    public sealed partial class KartArmsView
    {
        // ------------------------------------------------------------------ BIGGER PROBLEM

        GameObject? _tank;
        AudioSource? _tankLoop;
        readonly List<Renderer> _inside = new List<Renderer>();
        float _tankAge, _dustT, _recoil;

        /// <summary>The hoop the ball's chain hangs on, bolted to this kart (it goes with the ball: KartThingsView). Its "swivel" turns to the ball.</summary>
        public GameObject Hoop()
        {
            var g = KartWeaponArt.Shape(_root, "ball hoop", KartWeaponArt.BallHoop);
            KartWeaponArt.Shape(g.transform, "swivel", KartWeaponArt.BallSwivel).transform.localPosition = KartWeaponArt.HoopTop;
            return g;
        }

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
                _flicker = true;
                foreach (Transform c in _root)
                    if (_tank == null || c != _tank.transform)
                        c.gameObject.SetActive(!on);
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
            float u = Mathf.Min(1f, _tankAge * (Calm.On ? 2f : 4f)), swell = u < 1f ? 1f + 0.25f * Mathf.Sin(u * Mathf.PI) - (1f - u) * 0.8f : 1f;
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 4f);
            _tank.transform.localScale = Vector3.one * (swell * KartRace.TankSize);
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
                foreach (float s in new[] { -0.55f, 0.55f })
                    _v.Smoke(Tr.TransformPoint(new Vector3(s, -0.3f, -1.05f)), Vector3.up * 1.3f - Tr.forward * 1.5f, _v.R(0.7f, 1.2f), new Color(0.6f, 0.55f, 0.48f, 0.55f), 0.6f);
            }
        }

        /// <summary>The cannon.</summary>
        void Shell(bool back)
        {
            if (_tank == null)
                return;   // (that press made the tank)
            _recoil = 1f;
            var d = Tr.forward * (back ? -1f : 1f);
            var m = Tr.position + Tr.up * 0.4f + d * 1.35f;
            _v.Flash(m, d, 2.1f, _root);
            for (int i = 0; i < 7; i++)
                _v.Smoke(m + d * _v.R(0f, 1.4f), d * _v.R(2f, 8f) + new Vector3(_v.R(-2f, 2f), 1f, _v.R(-2f, 2f)), _v.R(1f, 1.9f), new Color(0.9f, 0.87f, 0.82f, 0.7f), 0.7f);
        }
    }

    public static partial class KartWeaponArt
    {


        /// <summary>An iron ball with spikes, about 1 across.</summary>
        public static void IronBall(KartKit k)
        {
            var iron = new Color(0.27f, 0.29f, 0.35f);
            k.Add(KartKit.Ball, Matrix4x4.Scale(Vector3.one * 0.8f), iron);
            foreach (var d in new[] { V(1, 0, 0), V(-1, 0, 0), V(0, 1, 0), V(0, -1, 0), V(0, 0, 1), V(0, 0, -1), V(1, 1, 1), V(-1, 1, 1), V(1, -1, 1), V(1, 1, -1), V(-1, -1, 1), V(-1, 1, -1), V(1, -1, -1), V(-1, -1, -1) })
                if (d.y < 0.9f)
                    k.Rod(d.normalized * 0.36f, d.normalized * 0.58f, 0.085f, Steel, 0.004f, 6);
            k.Rod(V(0, 0.34f, 0), V(0, 0.46f, 0), 0.12f, Steel, 0.09f, 10);   // (on top: where the chain goes)
            k.Link(V(0, BallRing - 0.03f, 0), Quaternion.identity, 0.19f, 0.22f, 0.035f, Steel, 12, 6);
        }

        /// <summary>The middle of the ring on the ball (before it's made bigger); of the eye on the swivel; the top of the hoop the swivel sits on.</summary>
        public const float BallRing = 0.56f, EyeAt = 0.27f;
        public static readonly Vector3 HoopTop = new Vector3(0f, 1.22f, -0.24f);

        /// <summary>One link, its middle at the origin, along y.</summary>
        public static void ChainLink(KartKit k) => k.Link(Vector3.zero, Quaternion.identity, 0.2f, 0.36f, 0.036f, new Color(0.62f, 0.68f, 0.76f), 10, 6);

        /// <summary>What the chain hangs on: a roll hoop over the driver, bolted to the frame either side of the seat, stayed at the back.</summary>
        public static void BallHoop(KartKit k)
        {
            var c = new Color(0.98f, 0.66f, 0.06f);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 foot = V(0.5f * s, -0.12f, -0.42f), side = V(0.52f * s, 0.78f, -0.31f), shoulder = V(0.36f * s, HoopTop.y - 0.1f, -0.23f);
                k.Rod(foot, side, 0.05f, c, -1f, 9).Rod(side, shoulder, 0.05f, c, -1f, 9).Rod(shoulder, HoopTop + V(0.1f * s, -0.05f, 0f), 0.05f, c, -1f, 9);
                k.Add(KartKit.Ball, Matrix4x4.TRS(side, Quaternion.identity, Vector3.one * 0.1f), c).Add(KartKit.Ball, Matrix4x4.TRS(shoulder, Quaternion.identity, Vector3.one * 0.1f), c);
                k.Rod(V(0.42f * s, 0f, -0.95f), V(0.51f * s, 0.66f, -0.33f), 0.035f, Steel, -1f, 7);
                k.Box(foot, V(0.16f, 0.06f, 0.2f), Dark, null, 0.02f).Box(V(0.42f * s, 0f, -0.95f), V(0.13f, 0.05f, 0.13f), Dark, null, 0.02f);
            }
            k.Rod(HoopTop + V(0, -0.1f, 0), HoopTop + V(0, 0.02f, 0), 0.13f, Dark, 0.11f, 14);
        }

        /// <summary>The swivel on top of it: a drum that turns, an arm out of it, an eye at its end. It looks along +z.</summary>
        public static void BallSwivel(KartKit k)
        {
            k.Add(KartKit.Ball, Matrix4x4.Scale(Vector3.one * 0.26f), Steel);
            k.Rod(V(0, 0, 0.08f), V(0, 0, EyeAt - 0.09f), 0.06f, Dark, 0.05f, 10);
            k.Link(V(0, 0, EyeAt - 0.02f), Quaternion.Euler(90f, 0f, 0f), 0.2f, 0.22f, 0.04f, Gold, 14, 6);
        }

    }
}

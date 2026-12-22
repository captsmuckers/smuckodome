using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The rest of NEON CITY's cast, stand-ins on Core's slots: the cat-headed DJ over the dance floor, the croupier on his wheel,
    /// gamblers, bouncers, the lounge's host, police drones, alley cats.</summary>
    public sealed partial class NeonView
    {
        Transform? _dj, _djArm, _croupier, _host;
        readonly List<(Transform T, float Seed)> _gamblers = new List<(Transform, float)>();
        readonly List<(Transform T, Transform Beam)> _drones = new List<(Transform, Transform)>();
        KartHazard? _jackpot;

        void CastLooks()
        {
            if (!Draws)
                return;
            // the DJ: a cat's head of light on a big black helmet, one arm on the decks and one in the air
            _dj = Node("dj");
            _dj.localPosition = U(NeonTrack.DanceFloor, 4.6);
            _dj.localScale = Vector3.one * 1.5f;
            var m = new ToyMesh().Lathe(new Vector3(0, 0, 0), C.Dark, new[] { (0.22f, 0f), (0.24f, 0.4f), (0.3f, 0.85f), (0.12f, 1.02f), (0f, 1.04f) }, 14, null, 0.75f).Ball(new Vector3(0, 1.36f, 0), 0.42f, C.Black, 0.9f);
            foreach (float s in new[] { -1f, 1f })
                m.Lathe(new Vector3(s * 0.25f, 1.6f, 0), C.Black, new[] { (0.16f, 0f), (0f, 0.36f) }, 4, Quaternion.Euler(0, 0, -s * 14f)).Ball(new Vector3(s * 0.42f, 1.34f, 0), 0.14f, C.Purple);
            m.Rod(new Vector3(-0.3f, 0.82f, 0), new Vector3(-0.42f, 0.5f, 0.45f), 0.08f, C.Dark).Ball(new Vector3(-0.42f, 0.5f, 0.47f), 0.1f, C.White);
            m.Box(new Vector3(0, 0.42f, 0.62f), new Vector3(1.5f, 0.1f, 0.5f), C.Grey).Put(_dj, "dj");
            var glow = new Heap();
            foreach (float s in new[] { -1f, 1f })
            {
                glow.Box(Tube(1), new Vector3(s * 0.17f, 1.42f, 0.37f), new Vector3(0.16f, 0.1f, 0.06f), Quaternion.Euler(0, s * 18f, s * 20f));
                for (int k = 0; k < 2; k++)
                    glow.Box(Tube(0), new Vector3(s * 0.32f, 1.24f + 0.09f * k, 0.32f), new Vector3(0.3f, 0.025f, 0.025f), Quaternion.Euler(0, s * 30f, s * (k * 16f - 8f)));
                glow.Box(Tube(0), new Vector3(s * 0.25f, 1.76f, 0.11f), new Vector3(0.05f, 0.24f, 0.03f), Quaternion.Euler(0, 0, s * 14f)).Box(Tube(2), new Vector3(s * 0.42f, 0.49f, 0.62f), new Vector3(0.4f, 0.04f, 0.4f));
            }
            glow.Box(Tube(0), new Vector3(0, 1.28f, 0.41f), Vector3.one * 0.06f).Put(_dj, "cat's face");
            _djArm = Node("arm", _dj);
            _djArm.localPosition = new Vector3(0.3f, 0.85f, 0);
            new ToyMesh().Rod(Vector3.zero, new Vector3(0.12f, 0.62f, 0), 0.08f, C.Dark).Ball(new Vector3(0.12f, 0.68f, 0), 0.11f, C.White).Put(_djArm, "arm");

            // the croupier, on the turret of the wheel, with a rake twice his height
            _croupier = GridlockView.Person(Root, 41, C.Wine, false, null);
            if (_croupier != null)
            {
                _croupier.localPosition = U(NeonTrack.Wheel, 3.15);
                _croupier.localScale = Vector3.one * 1.35f;
                new ToyMesh().Rod(new Vector3(0.34f, 0.2f, 0.35f), new Vector3(0.34f, 3.2f, 0.9f), 0.03f, C.Gold).Box(new Vector3(0.34f, 3.25f, 0.92f), new Vector3(0.7f, 0.08f, 0.22f), C.Gold).Put(_croupier, "rake");
            }

            // gamblers at the machines, round the way out most of all; bouncers, two at each big door
            _jackpot = T.Hazards.Find(x => x.Id == "jackpot");
            int room = T.Rooms.FindIndex(r => r.Id == "casino"), n = 0, at = 0;
            foreach (var (p, d) in AlongWalls(room, 1.5, 2.6))
            {
                at++;
                var q = p + d * 2.75f;
                if (at % 4 == 0 || at % 5 == 1 || RockMesh.Hash(at, 1, 7711) < 0.5f || RoadDist(q) < W * 0.5 + 1.6 || n >= 26)
                    continue;
                if (GridlockView.Person(Root, 300 + at, null, at % 7 == 0) is Transform g)
                {
                    g.localPosition = U(q);
                    g.localRotation = Turned(-d);
                    _gamblers.Add((g, n++ * 1.7f));
                }
            }
            foreach (var o in T.Openings)
            {
                if (!o.Id.EndsWith("_in", StringComparison.Ordinal))
                    continue;
                foreach (var (p, s) in new[] { (o.A, 1f), (o.B, -1f) })
                    if (GridlockView.Person(Root, 61, C.Black, false, null) is Transform g)
                    {
                        bool casino = o.Id.StartsWith("casino", StringComparison.Ordinal);
                        var q = p + V(s * 1.0, casino ? 1.5 : -1.5);
                        if (RoadDist(q) < W * 0.5 + 1.2)
                            q = p + V(-s * 0.4, casino ? 1.5 : -1.5);
                        g.localPosition = U(q);
                        g.localRotation = Turned(V(s * 0.5, casino ? 1 : -1));
                        g.localScale = new Vector3(1.6f, 1.2f, 1.5f);
                        new ToyMesh().Rod(new Vector3(-0.24f, 1.1f, 0.2f), new Vector3(0.24f, 1.0f, 0.26f), 0.09f, C.Black).Rod(new Vector3(0.24f, 1.1f, 0.2f), new Vector3(-0.24f, 1.02f, 0.3f), 0.09f, C.Black).Box(new Vector3(0, 1.57f, 0.21f), new Vector3(0.3f, 0.07f, 0.05f), C.Black).Put(g, "folded arms");
                    }
            }
            // the lounge's host, by the curtain
            var ends = Lounge().FindAll(x => x.Out == Vec2.Zero);
            if (ends.Count > 0)
            {
                var d = Vec2.Normalize(ends[0].B - ends[0].A);
                _host = GridlockView.Person(Root, 52, C.Purple, false, C.Black);
                if (_host != null)
                {
                    _host.localPosition = U(ends[0].A + new Vec2(-d.Y, d.X) * (float)(LoungeHalf - 0.7) + d * 1.2f);
                    _host.localRotation = Turned(-d);
                }
            }
            // police drones on their rounds; cats on the shop roofs
            var cone = Mats.Unlit(new Color(0.65f, 0.8f, 1f, 0.28f), "neon_drone_beam", true, true);
            cone.SetTexture("_BaseMap", Pic("neon_drone_beam", 64, (x, y) =>
            {
                float across = Mathf.Abs((x + 0.5f) / 32f - 1f), along = 1f - (y + 0.5f) / 64f, k = Mathf.Clamp01(1f - across / (0.1f + 0.9f * along));
                return new Color(1f, 1f, 1f, k * (1f - 0.7f * along));
            }));
            for (int k = 0; k < 3; k++)
            {
                var g = Node("police drone");
                new ToyMesh().Lathe(new Vector3(0, -0.12f, 0), C.Navy, new[] { (0.2f, 0f), (0.6f, 0.1f), (0.5f, 0.24f), (0.15f, 0.34f) }, 14).Rod(new Vector3(-0.9f, 0.1f, 0), new Vector3(0.9f, 0.1f, 0), 0.05f, C.Silver).Rod(new Vector3(0, 0.1f, -0.9f), new Vector3(0, 0.1f, 0.9f), 0.05f, C.Silver).Put(g, "drone", false);
                new Heap().Box(Glows("siren_red", 3f, 0.1f, 0.1f), new Vector3(-0.2f, 0.28f, 0), new Vector3(0.26f, 0.12f, 0.2f)).Box(Glows("siren_blue", 0.1f, 0.4f, 3.4f), new Vector3(0.2f, 0.28f, 0), new Vector3(0.26f, 0.12f, 0.2f)).Put(g, "siren");
                if (RockMesh.Put(Root, "drone's light", SoftPuff.Quad, cone, false) is GameObject b)
                    _drones.Add((g, b.transform));
            }
            int cats = 0;
            for (int k = 3; k < _houses.Count && cats < 5; k += 5)
            {
                var b = _houses[k];
                if (!b.Front || b.Wide < 6.0)
                    continue;
                cats++;
                var g = Node("alley cat");
                g.localPosition = U(b.P + b.Face * (float)(b.Deep * 0.5 + 0.35) + new Vec2(-b.Face.Y, b.Face.X) * 1.6f, ShopHigh + 0.15);
                g.localRotation = Turned(b.Face);
                g.localScale = Vector3.one * 1.5f;
                var c = new ToyMesh().Ball(new Vector3(0, 0.2f, 0), 0.19f, C.Black, 1.2f).Ball(new Vector3(0, 0.5f, 0.08f), 0.14f, C.Black).Rod(new Vector3(0, 0.1f, -0.15f), new Vector3(0.3f, 0.05f, -0.1f), 0.035f, C.Black);
                foreach (float s in new[] { -1f, 1f })
                    c.Lathe(new Vector3(s * 0.08f, 0.58f, 0.08f), C.Black, new[] { (0.05f, 0f), (0f, 0.12f) }, 4);
                c.Put(g, "cat", false);
                new Heap().Box(Glows("cat_eye", 2.2f, 2.4f, 0.3f), new Vector3(-0.055f, 0.52f, 0.2f), new Vector3(0.05f, 0.035f, 0.03f)).Box(Glows("cat_eye", 2.2f, 2.4f, 0.3f), new Vector3(0.055f, 0.52f, 0.2f), new Vector3(0.05f, 0.035f, 0.03f)).Put(g, "eyes");
            }
        }

        void CastFrame(double t)
        {
            float beat = Mathf.Abs(Mathf.Sin((float)t * Mathf.PI * 2f * 0.5f * 2f));
            if (_dj != null && _djArm != null)
            {
                _dj.localRotation = Quaternion.Euler(6f * beat, (float)(t * 20.0 % 360.0), 0);
                _djArm.localRotation = Quaternion.Euler(-24f * beat, 0, 14f * beat);
            }
            if (_croupier != null)
                _croupier.localRotation = Quaternion.Euler(0, (float)(t * 14.0 % 360.0), 0);
            // (it pays out: arms... knees: those nearest go down after the coins)
            bool pays = _jackpot != null && _jackpot.At(t).S != KartHazardState.Idle;
            foreach (var (g, seed) in _gamblers)
            {
                bool near = pays && (g.localPosition - U(_jackpot!.A)).sqrMagnitude < 260f;
                var e = g.localEulerAngles;
                g.localRotation = Quaternion.Euler(near ? 52f + 8f * Mathf.Sin((float)t * 9f + seed) : 5f * Mathf.Max(0f, Mathf.Sin((float)t * 1.7f + seed)), e.y, 0);
            }
            for (int k = 0; k < _drones.Count; k++)
            {
                var (g, beam) = _drones[k];
                float a = (float)t * 0.3f + k * 2.1f;
                var mid = k == 0 ? U(V(0, -30), 13.0) : U(NeonTrack.RingC, 14.0);
                g.localPosition = mid + (k == 0 ? new Vector3(6f * Mathf.Sin(a * 1.7f), Mathf.Sin(a * 3f), 26f * Mathf.Sin(a)) : new Vector3(Mathf.Cos(a) * 21f, Mathf.Sin(a * 3f), Mathf.Sin(a) * 21f));
                g.localRotation = Quaternion.Euler(8f, a * 90f, 0);
                var way = new Vector3(0.3f * Mathf.Sin(a * 4f), -1f, 0.3f * Mathf.Cos(a * 3f)).normalized;
                beam.localPosition = g.localPosition + way * 7f;
                SoftPuff.Lay(beam, Root.TransformDirection(-way), 2.6f, 7f);
            }
        }
    }
}

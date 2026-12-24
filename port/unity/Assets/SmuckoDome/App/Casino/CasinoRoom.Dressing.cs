using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>What stands and hangs in the casino's rooms (2026-12-23): potted palms, the turning fan, the stage's curtains, boards, footlights and
    /// mirror ball, the stairs with their runner, the High Rollers' frame, the framed prints. Visual only, built in code.</summary>
    public static partial class CasinoRoom
    {
        /// <summary>A room point as a mesh built round the room's middle has it (Unity).</summary>
        static Vector3 U(float x, float y, float z) => new Vector3(x, y, -z);

        // ------------------------------------------------------------------ palms

        /// <summary>A palm in a glazed pot, 1.9 m tall.</summary>
        static void Palm(Transform m, Vec3 at, float yaw, float k = 1f)
        {
            if (!Bld.Draws)
                return;
            var pot = Made("pot", () => ArtMesh.Lathe(new[] { new Vector2(0.17f, 0f), new Vector2(0.19f, 0.03f), new Vector2(0.17f, 0.06f), new Vector2(0.24f, 0.22f), new Vector2(0.265f, 0.36f), new Vector2(0.25f, 0.44f),
                new Vector2(0.27f, 0.46f), new Vector2(0.28f, 0.5f), new Vector2(0.245f, 0.5f), new Vector2(0.235f, 0.44f) }, 28, "pot"));
            var g = Part(m, "palm", pot, RoomMat("pot", new Rgba(0.055f, 0.10f, 0.095f), 0.16f), at);
            g.transform.localScale = Vector3.one * k;
            var leaves = Part(m, "palm", PalmMesh(), RoomMat("palm", new Rgba(0.13f, 0.30f, 0.10f), 0.55f), at + new Vec3(0, 0.44f * k, 0));
            leaves.GetComponent<MeshRenderer>().sharedMaterials = new[] { RoomMat("palm", new Rgba(0.13f, 0.30f, 0.10f), 0.55f), RoomMat("palm stem", new Rgba(0.24f, 0.20f, 0.09f), 0.8f), RoomMat("soil", new Rgba(0.05f, 0.035f, 0.025f), 1f) };
            leaves.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            leaves.transform.localScale = Vector3.one * k;
        }

        static Mesh PalmMesh() => Made("palm", () =>
        {
            var v = new List<Vector3>();
            var leaf = new List<int>();
            var stem = new List<int>();
            var soil = new List<int>();
            void Tri(List<int> t, Vector3 a, Vector3 b, Vector3 c)   // (both sides: a leaf is thin)
            {
                foreach (bool back in new[] { false, true })
                {
                    int i = v.Count;
                    v.Add(a); v.Add(back ? c : b); v.Add(back ? b : c);
                    t.AddRange(new[] { i, i + 1, i + 2 });
                }
            }
            for (int f = 0; f < 13; f++)
            {
                float a = f * 137.5f * Mathf.Deg2Rad, tall = 1.45f - f * 0.055f, reach = 0.28f + f * 0.045f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = new Vector3(-dir.z, 0, dir.x);
                Vector3 At(float u) => dir * (0.05f + reach * (u * 0.55f + u * u * 1.15f)) + Vector3.up * (tall * (1f - (1f - u) * (1f - u)) - 0.62f * u * u * u * (0.5f + f * 0.05f));
                const int N = 15;
                for (int i = 0; i < N; i++)
                {
                    var p = At(i / (float)N);
                    var q = At((i + 1) / (float)N);
                    float w = 0.011f * (1f - i / (N + 2f));
                    Tri(stem, p - side * w, p + side * w, q);
                    Tri(stem, p + Vector3.up * w, p - Vector3.up * w, q);
                    if (i < 5)
                        continue;
                    float u = (i - 5) / (float)(N - 5), ln = 0.36f * Mathf.Sin(Mathf.PI * (0.22f + 0.72f * u)) + 0.05f;
                    var on = (q - p).normalized;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        // a leaflet: out, forward and hanging a little, folded along its middle
                        var o = side * s;
                        var tip = p + o * ln * 0.82f + on * ln * 0.55f + Vector3.down * ln * 0.34f;
                        var mid = p + o * ln * 0.42f + on * ln * 0.24f + Vector3.up * 0.012f;
                        var wide = on * 0.026f;
                        Tri(leaf, p, mid - wide, mid + wide);
                        Tri(leaf, mid - wide, tip, mid + wide);
                    }
                }
            }
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f, b = (i + 1) * Mathf.PI / 8f;
                Tri(soil, Vector3.zero, new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * 0.24f, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.24f);
            }
            var me = new Mesh { name = "palm", subMeshCount = 3 };
            me.SetVertices(v);
            me.SetTriangles(leaf, 0);
            me.SetTriangles(stem, 1);
            me.SetTriangles(soil, 2);
            me.RecalculateNormals();
            me.RecalculateBounds();
            return me;
        });

        // ------------------------------------------------------------------ the fan

        /// <summary>The ceiling fan over the wheel: five wide blades on a brass motor, a globe under it; it turns.</summary>
        static void CeilingFan(Transform m)
        {
            var at = Wheel + new Vec3(0, 4.55f, 0);
            Part(m, "fan rod", RodMesh, BrassMat, at + new Vec3(0, 0.1f, 0)).transform.localScale = new Vector3(0.022f, CeilH - at.Y - 0.1f, 0.022f);
            Part(m, "fan globe", Made("fan globe", () => ArtMesh.Lathe(new[] { new Vector2(0.02f, -0.2f), new Vector2(0.09f, -0.185f), new Vector2(0.15f, -0.13f), new Vector2(0.165f, -0.06f), new Vector2(0.14f, 0f) }, 24, "globe")), BulbMat, at + new Vec3(0, -0.13f, 0));
            var hub = Part(m, "Fan", Made("fan hub", () => ArtMesh.Lathe(new[] { new Vector2(0.13f, -0.14f), new Vector2(0.17f, -0.11f), new Vector2(0.17f, -0.07f), new Vector2(0.23f, -0.04f), new Vector2(0.24f, 0.05f), new Vector2(0.19f, 0.1f),
                new Vector2(0.08f, 0.13f), new Vector2(0.05f, 0.2f) }, 28, "hub")), BrassMat, at);
            var blade = Made("fan blade", () =>
            {
                var j = new Joinery();
                // (flat, z up: a blade widening outward, in three lengths; turned to lie down below)
                for (int i = 0; i < 3; i++)
                    j.Bar(0, new Vector3(-0.105f - i * 0.018f, 0.42f + i * 0.36f, -0.008f), new Vector3(0.105f + i * 0.018f, 0.42f + (i + 1) * 0.36f, 0.010f), 0.006f, true);
                for (int i = 0; i < 3; i++)
                    j.Face(0, new Vector3(-0.105f - i * 0.018f, 0.42f + i * 0.36f, -0.008f), new Vector3(0.105f + i * 0.018f, 0.42f + i * 0.36f, -0.008f), new Vector3(0.105f + i * 0.018f, 0.42f + (i + 1) * 0.36f, -0.008f),
                        new Vector3(-0.105f - i * 0.018f, 0.42f + (i + 1) * 0.36f, -0.008f), Vector3.back, 1f, true);
                j.Bar(1, new Vector3(-0.035f, 0.18f, -0.014f), new Vector3(0.035f, 0.56f, 0.018f), 0.008f);
                j.Face(1, new Vector3(-0.035f, 0.18f, -0.014f), new Vector3(0.035f, 0.18f, -0.014f), new Vector3(0.035f, 0.56f, -0.014f), new Vector3(-0.035f, 0.56f, -0.014f), Vector3.back);
                return j.Make("fan blade");
            });
            for (int k = 0; k < 5; k++)
            {
                var b = Part(m, "fan blade", blade, WoodMat(MainLook), default);
                b.GetComponent<MeshRenderer>().sharedMaterials = new[] { WoodMat(MainLook), BrassMat };
                b.transform.SetParent(hub.transform, false);
                b.transform.localPosition = Vector3.zero;
                b.transform.localRotation = Quaternion.Euler(0, k * 72f, 0) * Quaternion.Euler(0, 0, 11f) * Quaternion.Euler(90f, 0, 0);   // (its pitch: it moves air)
            }
            hub.AddComponent<SlowTurn>().Set(85f, 40f);
        }

        // ------------------------------------------------------------------ the stage

        /// <summary>The karaoke stage: a boarded floor on a panelled front, footlights along its edge, velvet either side and a swag across, the microphone
        /// and the mirror ball with its flecks of light. (Its collider: Corners.)</summary>
        static void StageLook(Transform m)
        {
            if (!Bld.Draws)
                return;
            float x0 = Stage.X - StageSize.X * 0.5f, x1 = Stage.X + StageSize.X * 0.5f, zf = Stage.Z + StageSize.Z * 0.5f, zb = -L.Half.Y, h = StageSize.Y;
            var wood = WoodMat(MainLook);
            var both = new[] { wood, BrassMat };
            // the boards, laid front to back
            var boards = Made("stage boards", () =>
            {
                var j = new Joinery();
                for (int i = 0; i < 10; i++)
                    j.Bar(0, new Vector3(-1.5f + i * 0.3f, -(zf + 0.03f - zb) * 0.5f, 0), new Vector3(-1.5f + i * 0.3f + 0.297f, (zf + 0.03f - zb) * 0.5f, 0.02f), 0.004f, true);
                return j.Make("boards");
            });
            var front = Made("stage front", () =>
            {
                var j = new Joinery();
                j.Bar(0, new Vector3(-1.5f, 0, 0), new Vector3(1.5f, h - 0.02f, 0.015f), 0.001f);
                j.Bar(0, new Vector3(-1.5f, 0, 0), new Vector3(1.5f, 0.06f, 0.04f), 0.012f);
                j.Bar(1, new Vector3(-1.5f, h - 0.035f, 0), new Vector3(1.5f, h + 0.022f, 0.05f), 0.014f);
                for (int i = 0; i < 4; i++)
                    j.Bar(0, new Vector3(-1.5f + i * 0.75f + 0.06f, 0.095f, 0), new Vector3(-1.5f + (i + 1) * 0.75f - 0.06f, h - 0.075f, 0.035f), 0.022f);
                return j.Make("stage front");
            });
            foreach (float s in new[] { -1f, 1f })
            {
                var b = Part(m, "stage", boards, wood, new Vec3(Stage.X + s * 1.5f, h, (zf + 0.03f + zb) * 0.5f));
                b.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                var f = Part(m, "stage", front, wood, new Vec3(Stage.X + s * 1.5f, 0, zf));
                f.transform.localRotation = Quaternion.LookRotation(new Vec3(0, 0, 1).ToUnity(), Vector3.up);
                f.GetComponent<MeshRenderer>().sharedMaterials = both;
                var e = Part(m, "stage", front, wood, new Vec3(s < 0 ? x0 : x1, 0, Stage.Z));   // (the ends)
                e.transform.localRotation = Quaternion.LookRotation(new Vec3(s, 0, 0).ToUnity(), Vector3.up);
                e.transform.localScale = new Vector3(StageSize.Z / 3f, 1f, 1f);
                e.GetComponent<MeshRenderer>().sharedMaterials = both;
            }
            // footlights either side of the step
            var shell = Made("footlight", () => ArtMesh.Lathe(new[] { new Vector2(0.085f, 0f), new Vector2(0.09f, 0.02f), new Vector2(0.075f, 0.06f), new Vector2(0.04f, 0.09f), new Vector2(0.012f, 0.1f) }, 16, "footlight"));
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                {
                    var p = new Vec3(Stage.X + s * (1.25f + i * 0.46f), h + 0.09f, zf - 0.07f);
                    var g = Part(m, "footlight", shell, BrassMat, p);
                    g.transform.localRotation = Quaternion.LookRotation(Vector3.up, new Vec3(0, 0.15f, 1f).ToUnity());   // (its back to the room, its mouth to the stage)
                    var b = Part(m, "footlight", RodMesh, BulbMat, p);
                    b.transform.localRotation = Quaternion.LookRotation(Vector3.up, new Vec3(0, 0.15f, -1f).ToUnity());
                    b.transform.localScale = new Vector3(0.07f, 0.008f, 0.07f);
                }
            // the curtains
            var velvet = RoomMat("room velvet", new Rgba(0.60f, 0.07f, 0.10f), 0.75f);
            foreach (float s in new[] { -1f, 1f })
            {
                var g = Part(m, "curtain", CurtainMesh(), velvet, new Vec3(Stage.X + s * (StageSize.X * 0.5f - 0.5f), h, zb + 0.3f));
                g.transform.localRotation = Quaternion.LookRotation(new Vec3(0, 0, 1).ToUnity(), Vector3.up);
                g.transform.localScale = new Vector3(s, 1f, 1f);   // (tied back towards its own side)
                Part(m, "curtain", Made("tie", () => Shapes.Torus(0.15f, 0.185f, 28, 8)), BrassMat, new Vec3(Stage.X + s * (StageSize.X * 0.5f - 0.27f), h + 1.25f, zb + 0.3f)).transform.localScale = new Vector3(1f, 1.6f, 0.8f);
            }
            var swag = Part(m, "curtain", SwagMesh(), velvet, new Vec3(Stage.X, h + 4.0f, zb + 0.42f));
            swag.transform.localRotation = Quaternion.LookRotation(new Vec3(0, 0, 1).ToUnity(), Vector3.up);
            var rod = Part(m, "curtain", RodMesh, BrassMat, new Vec3(x0 - 0.12f, h + 4.06f, zb + 0.36f));
            rod.transform.localRotation = Quaternion.Euler(0, 0, -90f);
            rod.transform.localScale = new Vector3(0.035f, StageSize.X + 0.24f, 0.035f);
            // the microphone
            var mic = new Vec3(Stage.X, h + 0.02f, Stage.Z + 0.3f);
            Part(m, "mic", Made("mic foot", () => ArtMesh.Lathe(new[] { new Vector2(0.17f, 0f), new Vector2(0.17f, 0.018f), new Vector2(0.13f, 0.035f), new Vector2(0.03f, 0.05f), new Vector2(0.018f, 0.1f) }, 28, "mic foot")), IronMat, mic);
            Part(m, "mic", RodMesh, BrassMat, mic + new Vec3(0, 0.05f, 0)).transform.localScale = new Vector3(0.012f, 1.32f, 0.012f);
            var head = Part(m, "mic", Made("mic head", () => ArtMesh.Lathe(new[] { new Vector2(0.018f, -0.15f), new Vector2(0.024f, -0.02f), new Vector2(0.034f, 0f), new Vector2(0.036f, 0.012f), new Vector2(0.040f, 0.03f), new Vector2(0.038f, 0.06f), new Vector2(0.024f, 0.082f),
                new Vector2(0.006f, 0.09f) }, 20, "mic head")), RoomMat("mic steel", new Rgba(0.55f, 0.55f, 0.58f), 0.3f, 0.7f), mic + new Vec3(0, 1.42f, 0));
            head.transform.localRotation = Quaternion.LookRotation(Vector3.up, new Vec3(0, 0.75f, -1f).ToUnity());   // (its head to the singer, at the back)
            MirrorBall(m, new Vec3(Stage.X, h + 3.35f, Stage.Z + 0.75f), 0.3f);
        }

        /// <summary>The step up to the stage (its middle on the floor).</summary>
        public static void StageStep(Transform t, Vec3 at)
        {
            var b = new KitBuilder(t, at, default, "stage step");
            b.Box(WoodMat(MainLook), new Vec3(2.0f, 0.2f, 0.5f), new Vec3(0, 0.1f, 0), 0.02f);
            b.Box(BrassMat, new Vec3(2.0f, 0.02f, 0.03f), new Vec3(0, 0.192f, 0.24f), 0.008f);
            b.Done();
        }

        /// <summary>A velvet curtain 1.1 m wide at the top, 4 m long, gathered at the hip and falling free under it; deep folds. (z out)</summary>
        static Mesh CurtainMesh() => Made("curtain", () => Folds(64, 16, (u, v) =>
        {
            float y = 4f * (1f - v), tie = Mathf.Exp(-Mathf.Pow((y - 1.25f) / 0.62f, 2f)), low = y < 1.25f ? Mathf.Clamp01((1.25f - y) / 1.25f) : 0f;
            float wide = Mathf.Lerp(1.0f, 0.24f, tie) * (1f - low * 0.42f), off = Mathf.Lerp(0f, -0.23f, Mathf.Max(tie, low * 0.7f));
            float depth = Mathf.Lerp(0.055f, 0.085f, tie);
            return new Vector3(off + (u - 0.5f) * wide, y, Mathf.Sin(u * Mathf.PI * 2f * 8f) * depth + Mathf.Sin(u * 21f + 1.3f) * 0.012f);
        }));

        /// <summary>The swag across the stage: five scallops of velvet hanging from the rod.</summary>
        static Mesh SwagMesh() => Made("swag", () => Folds(90, 10, (u, v) =>
        {
            float w = StageSize.X, k = u * 5f, f = k - Mathf.Floor(k), dip = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(f * 2f - 1f, 2f)));
            return new Vector3((u - 0.5f) * w, 0.1f - v * (0.26f + 0.36f * dip), 0.05f + 0.10f * dip * Mathf.Sin(v * Mathf.PI * 0.9f) + 0.018f * Mathf.Sin(v * 26f) * dip + 0.02f * Mathf.Cos(f * Mathf.PI * 2f * 3f) * (1f - dip * 0.5f));
        }));

        /// <summary>A cloth: nu x nv cells, both sides drawn.</summary>
        static Mesh Folds(int nu, int nv, Func<float, float, Vector3> at)
        {
            var v = new Vector3[(nu + 1) * (nv + 1) * 2];
            int half = v.Length / 2, k = 0;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                    v[j * (nu + 1) + i] = v[half + j * (nu + 1) + i] = at(i / (float)nu, j / (float)nv);
            var t = new int[nu * nv * 12];
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1;
                    foreach (int x in new[] { a, c, b, b, c, d })
                        t[k++] = x;
                    foreach (int x in new[] { a, b, c, b, d, c })
                        t[k++] = half + x;
                }
            var m = new Mesh { name = "cloth", vertices = v, triangles = t };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A mirror ball: little flat mirrors, some of them catching a lamp; it turns, and its flecks go round the room.</summary>
        static void MirrorBall(Transform m, Vec3 at, float r)
        {
            Part(m, "ball rod", RodMesh, IronMat, at + new Vec3(0, r, 0)).transform.localScale = new Vector3(0.008f, CeilH - at.Y - r, 0.008f);
            var mesh = Made("mirror ball", () =>
            {
                var j = new Joinery();
                uint h = 2166136261;
                float Rnd() { h = (h ^ 0x9e37u) * 16777619u; return (h >> 8 & 0xffff) / 65535f; }
                const int Rows = 17;
                for (int a = 0; a < Rows; a++)
                {
                    float la = (a + 0.5f) / Rows * Mathf.PI - Mathf.PI * 0.5f, dl = Mathf.PI / Rows * 0.46f;
                    int n = Mathf.Max(5, Mathf.RoundToInt(Mathf.Cos(la) * Rows * 2f));
                    for (int b = 0; b < n; b++)
                    {
                        float lo = b * Mathf.PI * 2f / n, dn = Mathf.PI / n * 0.92f;
                        Vector3 S(float x, float y) => new Vector3(Mathf.Cos(x) * Mathf.Cos(y), Mathf.Sin(x), Mathf.Cos(x) * Mathf.Sin(y));
                        var c = S(la, lo);
                        // (each a hair out of true, as they are glued)
                        var tilt = Quaternion.Euler((Rnd() - 0.5f) * 9f, (Rnd() - 0.5f) * 9f, (Rnd() - 0.5f) * 9f);
                        Vector3 T(Vector3 p) => c + tilt * (p - c);
                        j.Face(Rnd() < 0.13f ? 1 : 0, T(S(la - dl, lo - dn)), T(S(la - dl, lo + dn)), T(S(la + dl, lo + dn)), T(S(la + dl, lo - dn)), c);
                    }
                }
                return j.Make("mirror ball");
            });
            var g = Part(m, "DiscoBall", mesh, IronMat, at);
            g.transform.localScale = Vector3.one * r;
            g.GetComponent<MeshRenderer>().sharedMaterials = new[] { RoomMat("ball glass", new Rgba(0.62f, 0.66f, 0.74f), 0.12f, 0.22f), RoomMat("ball glint", new Rgba(1f, 0.86f, 0.70f), 0.2f, 0f, 1.5f) };
            var core = Part(m, "ball core", Made("ball core", () => ArtMesh.Lathe(new[] { new Vector2(0f, -0.96f), new Vector2(0.5f, -0.82f), new Vector2(0.83f, -0.48f), new Vector2(0.96f, 0f), new Vector2(0.83f, 0.48f), new Vector2(0.5f, 0.82f), new Vector2(0f, 0.96f) }, 20, "core")), IronMat, at);
            core.transform.localScale = Vector3.one * r;
            // (dull glass: at 0.75 a mirror that faced the lamp lit up for a fifth of a second and the bloom made a flash of it. What glints are its own lit tiles.)
            g.AddComponent<SlowTurn>().Set(16f, 2f);   // (calm: barely turning, its facets and flecks of light don't glitter past)
            var f = new GameObject("flecks");
            f.transform.SetParent(m, false);
            f.AddComponent<BallFlecks>().Set(g.transform, C.ToUnity(), new Vector3(L.Half.X, CeilH, L.Half.Y));
        }

        // ------------------------------------------------------------------ the stairs

        /// <summary>The stairs over their ramp: closed treads and risers with a red runner held by brass rods, panelled sides, turned posts and a wooden rail.
        /// A tread's edge is where the ramp is, so nobody's feet sink in.</summary>
        static void StairsLook(Transform m)
        {
            if (!Bld.Draws)
                return;
            const int N = 14;
            float rise = (float)L.LandingY, ln = RampZ1 - RampZ0, dy = rise / N, dz = ln / N, hx = RampX, run = 1.0f;
            var wood = WoodMat(MainLook);
            var red = RoomMat("room runner", new Rgba(0.40f, 0.035f, 0.055f), 0.95f);
            var gold = RoomMat("carpet line", new Rgba(0.60f, 0.43f, 0.19f), 0.9f);
            var mesh = Made("stairs", () =>
            {
                var j = new Joinery();
                var back = new Vector3(0, 0, 1f);    // (Godot +z, down the... the foot of the stairs is at the smaller z: they face north, Unity +z)
                for (int i = 0; i < N; i++)
                {
                    float y0 = dy * i, y1 = y0 + dy, z0 = RampZ0 + dz * i, z1 = z0 + dz;
                    void Strip(int sub, float a, float b, float up)
                    {
                        j.Face(sub, U(a, y0, z0 - up), U(b, y0, z0 - up), U(b, y1 + up, z0 - up), U(a, y1 + up, z0 - up), back);
                        j.Face(sub, U(a, y1 + up, z0 - up), U(b, y1 + up, z0 - up), U(b, y1 + up, z1 - up), U(a, y1 + up, z1 - up), Vector3.up);
                    }
                    Strip(0, -hx, -run, 0f); Strip(0, run, hx, 0f);
                    Strip(1, -run + 0.05f, run - 0.05f, 0.012f);
                    Strip(2, -run, -run + 0.05f, 0.012f); Strip(2, run - 0.05f, run, 0.012f);
                    // the sides, down to the floor
                    foreach (float s in new[] { -1f, 1f })
                        j.Face(0, U(s * hx, 0, z0), U(s * hx, 0, z1), U(s * hx, y1, z1), U(s * hx, y1, z0), new Vector3(s, 0, 0));
                }
                return j.Make("stairs");
            });
            var g = Part(m, "stairs", mesh, wood, default);
            g.GetComponent<MeshRenderer>().sharedMaterials = new[] { wood, red, gold };
            for (int i = 1; i < N; i++)
            {
                var r = Part(m, "stair rod", RodMesh, BrassMat, new Vec3(-run - 0.06f, dy * i + 0.018f, RampZ0 + dz * i - 0.018f));
                r.transform.localRotation = Quaternion.Euler(0, 0, -90f);
                r.transform.localScale = new Vector3(0.011f, run * 2f + 0.12f, 0.011f);
            }
            // the landing's front and sides, its carpet
            float lx = hx + 0.5f, lz0 = RampZ1, lz1 = L.Half.Y;
            var land = Part(m, "landing", Made("landing", () =>
            {
                var j = new Joinery();
                j.Face(0, U(-lx, rise + 0.003f, lz0), U(lx, rise + 0.003f, lz0), U(lx, rise + 0.003f, lz1), U(-lx, rise + 0.003f, lz1), Vector3.up);
                j.Face(1, U(-run + 0.05f, rise + 0.014f, lz0 - 0.012f), U(run - 0.05f, rise + 0.014f, lz0 - 0.012f), U(run - 0.05f, rise + 0.014f, lz1), U(-run + 0.05f, rise + 0.014f, lz1), Vector3.up);
                foreach (float s in new[] { -1f, 1f })
                    j.Face(2, U(s * (run - 0.05f), rise + 0.014f, lz0 - 0.012f), U(s * run, rise + 0.014f, lz0 - 0.012f), U(s * run, rise + 0.014f, lz1), U(s * (run - 0.05f), rise + 0.014f, lz1), Vector3.up);
                return j.Make("landing");
            }), wood, default);
            land.GetComponent<MeshRenderer>().sharedMaterials = new[] { wood, red, gold };
            // the landing's sides and the two bits of front beside the stairs, panelled
            foreach (float s in new[] { -1f, 1f })
                foreach (var (len, at, into) in new[] { (lz1 - lz0, new Vec3(s * lx, 0, (lz0 + lz1) * 0.5f), new Vec3(s, 0, 0)), (lx - hx, new Vec3(s * (hx + lx) * 0.5f, 0, lz0), new Vec3(0, 0, -1)) })
                {
                    var side = Part(m, "landing", Made("landing side " + len.ToString("0.00"), () =>
                    {
                        var j = new Joinery();
                        float h = len * 0.5f, e = Mathf.Min(0.12f, len * 0.2f);
                        Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
                        j.Bar(0, V(-h, 0, 0), V(h, rise, 0.012f), 0.001f, true);
                        j.Bar(0, V(-h, 0, 0), V(h, 0.18f, 0.045f), 0.015f);
                        j.Bar(0, V(-h, rise - 0.12f, 0), V(h, rise + 0.003f, 0.05f), 0.018f);
                        foreach (var (y0, y1) in new[] { (0.28f, 1.12f), (1.26f, rise - 0.22f) })
                            j.Bar(0, V(-h + e, y0, 0), V(h - e, y1, 0.035f), 0.026f, true);
                        return j.Make("landing side");
                    }), wood, at);
                    side.transform.localRotation = Quaternion.LookRotation(into.ToUnity(), Vector3.up);
                }
            // rails: a newel at the foot, posts up the slope, a round wooden rail
            var post = Made("stair post", () => ArtMesh.Lathe(new[] { new Vector2(0.032f, 0f), new Vector2(0.032f, 0.1f), new Vector2(0.018f, 0.13f), new Vector2(0.026f, 0.3f), new Vector2(0.030f, 0.42f), new Vector2(0.016f, 0.62f), new Vector2(0.022f, 0.78f), new Vector2(0.022f, 0.95f) }, 12, "post"));
            var newel = Made("stair newel", () => ArtMesh.Lathe(new[] { new Vector2(0.085f, 0f), new Vector2(0.085f, 0.18f), new Vector2(0.065f, 0.21f), new Vector2(0.05f, 0.4f), new Vector2(0.06f, 0.7f), new Vector2(0.045f, 0.9f), new Vector2(0.075f, 0.95f), new Vector2(0.075f, 1.02f), new Vector2(0.05f, 1.04f) }, 20, "newel"));
            var knob = Made("knob", () => ArtMesh.Lathe(new[] { new Vector2(0.03f, 0f), new Vector2(0.06f, 0.03f), new Vector2(0.075f, 0.075f), new Vector2(0.06f, 0.12f), new Vector2(0.03f, 0.142f), new Vector2(0.004f, 0.15f) }, 20, "knob"));
            float slope = MathF.Sqrt(ln * ln + rise * rise);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (hx + 0.05f);
                for (int i = 0; i < 9; i++)
                {
                    float u = (i + 0.5f) / 9f;
                    Part(m, "stair post", post, BrassMat, new Vec3(x, rise * u - 0.02f, RampZ0 + ln * u));
                }
                foreach (var (y, z) in new[] { (0f, RampZ0 - 0.08f), (rise, RampZ1 + 0.02f) })
                {
                    Part(m, "newel", newel, wood, new Vec3(x, y, z));
                    Part(m, "newel", knob, BrassMat, new Vec3(x, y + 1.04f, z));
                }
                var rail = Part(m, "stair rail", RodMesh, wood, new Vec3(x, 0.95f, RampZ0));
                rail.transform.localRotation = Quaternion.FromToRotation(Vector3.up, U(0, rise, ln).normalized);
                rail.transform.localScale = new Vector3(0.042f, slope, 0.042f);
            }
        }

        // ------------------------------------------------------------------ frames

        /// <summary>A frame of moulded wood with a brass slip, w x h m inside, on a wall (its opening's middle, the room's side).</summary>
        static GameObject Frame(Transform m, Vec3 at, Vec3 into, float w, float h, float wide = 0.09f, float deep = 0.06f, Dressing? look = null)
        {
            var mesh = Made("frame " + w + " " + h + " " + wide + " " + deep, () =>
            {
                var j = new Joinery();
                float x = w * 0.5f, y = h * 0.5f;
                Vector3 V(float a, float b, float c) => new Vector3(a, b, c);
                foreach (var (sub, o, i, z, cut) in new[] { (0, wide, wide * 0.36f, deep, wide * 0.3f), (0, wide * 0.36f, wide * 0.16f, deep * 0.72f, wide * 0.08f), (1, wide * 0.16f, 0f, deep * 0.6f, wide * 0.06f) })
                {
                    j.Bar(sub, V(-x - o, y + i, 0), V(x + o, y + o, z), cut); j.Bar(sub, V(-x - o, -y - o, 0), V(x + o, -y - i, z), cut);
                    j.Bar(sub, V(-x - o, -y - i, 0), V(-x - i, y + i, z), cut, true); j.Bar(sub, V(x + i, -y - i, 0), V(x + o, y + i, z), cut, true);
                }
                return j.Make("frame");
            });
            var g = Part(m, "frame", mesh, BrassMat, at);
            g.transform.localRotation = Quaternion.LookRotation(into.ToUnity(), Vector3.up);
            g.GetComponent<MeshRenderer>().sharedMaterials = new[] { WoodMat(look ?? MainLook), BrassMat };
            return g;
        }

        /// <summary>One of the eight prints (0..7) in its frame.</summary>
        static void Print(Transform m, int which, Vec3 at, Vec3 into, float h, Dressing look)
        {
            if (!Bld.Draws)
                return;
            float w = h * 0.75f;
            Frame(m, at, into, w, h, 0.07f, 0.05f, look);
            var mesh = Made("print " + which + " " + h, () =>
            {
                // (seen from the front, +z: its left is +x)
                float u0 = (which % 4) / 4f, v0 = which < 4 ? 0.5f : 0f;
                var me = new Mesh
                {
                    name = "print", vertices = new[] { new Vector3(w * 0.5f, -h * 0.5f, 0), new Vector3(-w * 0.5f, -h * 0.5f, 0), new Vector3(-w * 0.5f, h * 0.5f, 0), new Vector3(w * 0.5f, h * 0.5f, 0) },
                    normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
                    uv = new[] { new Vector2(u0, v0), new Vector2(u0 + 0.25f, v0), new Vector2(u0 + 0.25f, v0 + 0.5f), new Vector2(u0, v0 + 0.5f) }, triangles = new[] { 0, 2, 1, 0, 3, 2 },
                };
                me.RecalculateTangents();
                me.RecalculateBounds();
                return me;
            });
            var g = Part(m, "print", mesh, Drawn("room_prints", new Rgba(1, 1, 1), 0.7f), at + into * 0.015f);
            g.transform.localRotation = Quaternion.LookRotation(into.ToUnity(), Vector3.up);
        }

        /// <summary>A name's place on the High Rollers board: a dark field in a brass frame.</summary>
        public static void NamePlate(Transform t, Vec3 at, float w, float h)
        {
            var b = new KitBuilder(t, at, default, "name plate");
            b.Box(CasinoKit.Leather(new Rgba(0.20f, 0.045f, 0.04f)), new Vec3(w, h, 0.03f), new Vec3(0, 0, 0.008f), 0.004f);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Box(CasinoKit.Brass, new Vec3(w + 0.05f, 0.05f, 0.045f), new Vec3(0, s * h * 0.5f, 0.02f), 0.012f);
                b.Box(CasinoKit.Brass, new Vec3(0.05f, h, 0.045f), new Vec3(s * w * 0.5f, 0, 0.02f), 0.012f);
                foreach (float u in new[] { -1f, 1f })
                    b.Ball(CasinoKit.Brass, 0.028f, new Vec3(s * w * 0.5f, u * h * 0.5f, 0.042f), 0.7f, 16);
            }
            b.Done();
        }

        /// <summary>The High Rollers board: black slate in a heavy frame with a brass slip, a picture lamp over it.</summary>
        static void BoardLook(Transform m)
        {
            if (!Bld.Draws)
                return;
            var at = HighRollers + new Vec3(0, 1.9f, 0);
            var into = new Vec3(0, 0, 1);
            var slate = Part(m, "HighRollers", Made("slate", () =>
            {
                var j = new Joinery();
                j.Bar(0, new Vector3(-BoardW * 0.5f - 0.02f, -BoardH * 0.5f - 0.02f, -0.18f), new Vector3(BoardW * 0.5f + 0.02f, BoardH * 0.5f + 0.02f, 0.03f), 0.001f);
                return j.Make("slate");
            }), RoomMat("slate", new Rgba(0.028f, 0.036f, 0.033f), 0.72f), at);
            slate.transform.localRotation = Quaternion.LookRotation(into.ToUnity(), Vector3.up);
            Frame(m, at + new Vec3(0, 0, -0.18f), into, BoardW, BoardH, 0.17f, 0.27f);
            var lamp = Part(m, "board lamp", RodMesh, BrassMat, at + new Vec3(-0.75f, BoardH * 0.5f + 0.3f, 0.32f));
            lamp.transform.localRotation = Quaternion.Euler(0, 0, -90f);
            lamp.transform.localScale = new Vector3(0.05f, 1.5f, 0.05f);
            var tube = Part(m, "board lamp", RodMesh, BulbMat, at + new Vec3(-0.7f, BoardH * 0.5f + 0.268f, 0.305f));
            tube.transform.localRotation = Quaternion.Euler(0, 0, -90f);
            tube.transform.localScale = new Vector3(0.028f, 1.4f, 0.028f);
            foreach (float s in new[] { -0.5f, 0.5f })
            {
                var arm = Part(m, "board lamp", RodMesh, BrassMat, at + new Vec3(s, BoardH * 0.5f + 0.1f, 0.03f));
                arm.transform.localRotation = Quaternion.FromToRotation(Vector3.up, U(0, 0.2f, 0.29f).normalized);
                arm.transform.localScale = new Vector3(0.012f, 0.35f, 0.012f);
            }
        }

        /// <summary>The High Rollers board's slate (m).</summary>
        public const float BoardW = 4.2f, BoardH = 2.2f;
    }

    /// <summary>Turns its object about its own up axis, evenly (degrees a second; the second is with Reduce flashing).</summary>
    public sealed class SlowTurn : MonoBehaviour
    {
        float _speed, _calm;

        public void Set(float speed, float calm) => (_speed, _calm) = (speed, calm);

        void Update() => transform.Rotate(0f, (SmuckoDome.Game.Feel.Flashing.Reduced ? _calm : _speed) * Time.deltaTime, 0f, Space.Self);
    }

    /// <summary>The mirror ball's flecks: faint spots of light on the room's walls, floor and ceiling, going round with the ball. One mesh, no lights.</summary>
    public sealed class BallFlecks : MonoBehaviour
    {
        const int N = 56;
        Transform _ball = null!;
        Vector3 _mid, _half;
        readonly Vector3[] _dir = new Vector3[N], _v = new Vector3[N * 4];
        Mesh? _mesh;

        public void Set(Transform ball, Vector3 mid, Vector3 half)
        {
            _ball = ball;
            _mid = mid;
            _half = half;
            for (int i = 0; i < N; i++)
            {
                float y = 0.42f - 1.15f * (i + 0.5f) / N, a = i * 2.399963f;   // (evenly round: a spiral, more down than up)
                float r = Mathf.Sqrt(1f - y * y);
                _dir[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            var t = new int[N * 6];
            for (int i = 0; i < N; i++)
                for (int k = 0; k < 6; k++)
                    t[i * 6 + k] = i * 4 + new[] { 0, 1, 2, 0, 2, 3 }[k];
            _mesh = new Mesh { name = "flecks", vertices = _v, triangles = t, bounds = new Bounds(mid + Vector3.up * half.y * 0.5f, new Vector3(half.x, half.y * 0.5f, half.z) * 2f) };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Unlit(new Color(1f, 0.82f, 0.62f, 0.03f), "flecks", true, true);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void LateUpdate()
        {
            if (_mesh == null || _ball == null)
                return;
            var from = _ball.localPosition - _mid;
            var turn = _ball.localRotation;
            for (int i = 0; i < N; i++)
            {
                var d = turn * _dir[i];
                float tx = ((d.x > 0 ? _half.x : -_half.x) - from.x) / d.x, tz = ((d.z > 0 ? _half.z : -_half.z) - from.z) / d.z, ty = ((d.y > 0 ? _half.y : 0f) - from.y) / d.y;
                float t = Mathf.Min(Mathf.Abs(tx), Mathf.Min(Mathf.Abs(ty), Mathf.Abs(tz)));
                var n = t == Mathf.Abs(ty) ? Vector3.up * -Mathf.Sign(d.y) : t == Mathf.Abs(tx) ? Vector3.right * -Mathf.Sign(d.x) : Vector3.forward * -Mathf.Sign(d.z);
                // (a small square mirror's spot: longer the flatter it falls; a hand's breadth off the wall, clear of its panels)
                var p = _mid + from + d * t + n * (n.y > 0.5f ? 0.012f : 0.1f);
                float s = 0.03f + 0.005f * t;
                var a = Vector3.ProjectOnPlane(d, n);
                a = a.sqrMagnitude > 1e-4f ? a.normalized : Vector3.right;
                var b = Vector3.Cross(n, a) * s;
                a *= Mathf.Min(s / Mathf.Max(0.25f, -Vector3.Dot(d, n)), s * 3f);
                _v[i * 4] = p - a - b; _v[i * 4 + 1] = p + a - b; _v[i * 4 + 2] = p + a + b; _v[i * 4 + 3] = p - a + b;
            }
            _mesh.vertices = _v;
        }

        void OnDestroy()
        {
            if (_mesh != null)
                Destroy(_mesh);
        }
    }
}

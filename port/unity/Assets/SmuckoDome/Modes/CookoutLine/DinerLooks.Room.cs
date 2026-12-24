using System.Collections.Generic;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using R = SmuckoDome.Core.Modes.CookoutLine.CookRules;

namespace SmuckoDome.Modes.CookoutLine
{
    /// <summary>
    /// The room the game stands in (this game's own, no other has it: CookoutLineMode.Configure puts it into GameSets.Table): four walls close
    /// round the field, tiles and big windows with the street at night behind them, booths under the windows, a counter with stools along both
    /// sides, one neon cup in a window. No ceiling: the players' camera is over it. The walls are drawn from inside only, so a camera
    /// that has backed out through one still sees the game. Nothing is solid.
    /// </summary>
    public static partial class DinerLooks
    {
        const float WallX = 19.3f, WallZ = 13.7f, WallHigh = 4.7f;
        static readonly Color Vinyl = new Color(0.05f, 0.33f, 0.31f), Trim = new Color(0.5f, 0.51f, 0.53f);

        public static void Set(SetStage s)
        {
            s.Common(new SetStage.Style { Ground = "set/tiles", Tile = 2.4f, Tint = new Color(0.47f, 0.43f, 0.36f), Lift = 0.75f, Wall = LowWall });
            foreach (var b in s.Boxes)   // (a floor nobody has polished: no lamp lies on it as a white patch)
                if (b.Size.x > 30f && b.Size.z > 20f && b.R.enabled)
                    b.R.material.SetFloat("_Smoothness", 0.12f);
            // where the field ends: a strip of worn brass in the floor
            s.Solid.M = Matrix4x4.identity;
            foreach (float e in Two)
            {
                s.Solid.Box(V(0, 0.012, e * 9.8), V(29.7, 0.012, 0.09), new Color(0.72f, 0.5f, 0.16f), 0f);
                s.Solid.Box(V(e * 14.8, 0.012, 0), V(0.09, 0.012, 19.6), new Color(0.72f, 0.5f, 0.16f), 0f);
            }
            var tiles = new SetMesh();      // the walls' tiles
            var walls = new SetMesh();      // everything flat on them
            foreach (var (half, off, yaw, side) in new[] { (WallX, WallZ, 180f, false), (WallX, WallZ, 0f, false), (WallZ, WallX, 270f, true), (WallZ, WallX, 90f, true) })
            {
                var to = Matrix4x4.Rotate(Quaternion.Euler(0, yaw, 0)) * Matrix4x4.Translate(V(0, 0, -off));   // (x along the wall, z into the room)
                Side(s, tiles, walls, to, half, side, yaw == 180f);
            }
            OneSided(s, tiles, "diner tiles", "set/tiles", new Color(0.78f, 0.7f, 0.54f));
            var back = new Material(Mats.VertexLit()) { name = "diner walls" };
            back.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            walls.Done(s.Root, "diner walls", back, false);
            // between the field and the walls: old brown lino, the light doesn't get there
            var lino = new SetMesh();
            void Lino(float x0, float x1, float z0, float z1) => lino.Quad(V(x0, 0.006, z0), V(x1, 0.006, z0), V(x1, 0.006, z1), V(x0, 0.006, z1), Vector3.up, Color.white, new Vector2(x0, z0) / 2.4f, new Vector2(x1, z1) / 2.4f);
            Lino(-WallX, WallX, 10.05f, WallZ);
            Lino(-WallX, WallX, -WallZ, -10.05f);
            Lino(-WallX, -15.05f, -10.05f, 10.05f);
            Lino(15.05f, WallX, -10.05f, 10.05f);
            OneSided(s, lino, "diner lino", "set/tiles", new Color(0.15f, 0.12f, 0.1f));
            Street(s);
        }

        static void OneSided(SetStage s, SetMesh m, string name, string surface, Color tint)
        {
            var src = Game.World.Dress.Surface(surface);
            var mat = src != null ? new Material(src) { name = name } : Mats.Lit(tint, name);
            if (src != null)
                mat.SetColor("_BaseColor", tint);
            m.Done(s.Root, name, mat, false);
        }

        /// <summary>The field's wall, exactly as thick and as high as it's solid: padded vinyl between a dark foot and a steel cap.</summary>
        static void LowWall(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            var (len, h, _) = s.Along(b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.7f));
            s.Solid.Box(V(0, 0.08, 0), V(len, 0.16, 0.17), Black * 1.5f, 0.01f);
            for (int i = 0; i < n; i++)
                s.Solid.Box(V((i + 0.5f - n * 0.5f) * len / n, 0.16f + (h - 0.3f) * 0.5f, 0), V(len / n - 0.015f, h - 0.3f, 0.19), (i % 6 == 5 ? Cream * 0.62f : Vinyl) * s.Rand(0.82f, 1.05f), 0.05f);
            s.Solid.Box(V(0, h - 0.06f, 0), V(len, 0.12, 0.2), Trim, 0.025f);
        }

        static void Side(SetStage s, SetMesh tiles, SetMesh walls, Matrix4x4 to, float half, bool counter, bool behind)
        {
            tiles.M = walls.M = s.Solid.M = s.Glow.M = to;
            void Tile(float x0, float x1, float y0, float y1) => tiles.Quad(V(x0, y0, 0), V(x1, y0, 0), V(x1, y1, 0), V(x0, y1, 0), Vector3.forward, Color.white, new Vector2(x0, y0) / 1.6f, new Vector2(x1, y1) / 1.6f);
            void Flat(float x0, float x1, float y0, float y1, float z, Color c) => walls.Quad(V(x0, y0, z), V(x1, y0, z), V(x1, y1, z), V(x0, y1, z), Vector3.forward, c);
            const float Low = 1.35f, High = 3.7f;
            int n = Mathf.RoundToInt(half * 2f / 4.3f);
            float bay = half * 2f / n;
            Flat(-half, half, 0f, 0.14f, 0.03f, Black);
            Flat(-half, half, 0.14f, 1.0f, 0.02f, Vinyl * 0.55f);
            for (int i = 0; i < n * 6; i++)
                Flat(-half + (i + 0.46f) * bay / 6f, -half + (i + 0.54f) * bay / 6f, 0.16f, 0.98f, 0.03f, Trim * 0.6f);
            Flat(-half, half, 1.0f, 1.09f, 0.04f, Trim);
            Tile(-half, half, 1.09f, Low);
            Tile(-half, half, High, WallHigh);
            Flat(-half, half, WallHigh - 0.42f, WallHigh - 0.3f, 0.02f, new Color(0.5f, 0.09f, 0.06f));
            walls.Quad(V(-half, WallHigh, 0.06), V(half, WallHigh, 0.06), V(half, WallHigh, -0.12), V(-half, WallHigh, -0.12), Vector3.up, Trim * 0.8f);
            Flat(-half, half, WallHigh - 0.1f, WallHigh, 0.06f, Trim * 0.8f);
            for (int i = 0; i < n; i++)
            {
                float x = -half + (i + 0.5f) * bay, w = bay * 0.5f - 0.5f;
                bool open = !counter || i % 2 == 1;   // (over the counter every second bay is shelves)
                Tile(x - bay * 0.5f, x - w, Low, High);
                Tile(x + w, x + bay * 0.5f, Low, High);
                if (open)
                {
                    foreach (float e in Two)
                        Flat(x + e * w - 0.05f, x + e * w + 0.05f, Low, High, 0.05f, Trim);
                    Flat(x - 0.035f, x + 0.035f, Low, High, 0.04f, Trim * 0.8f);
                    Flat(x - w, x + w, High - 0.05f, High + 0.05f, 0.05f, Trim);
                    Flat(x - w, x + w, 2.95f, 3.0f, 0.04f, Trim * 0.8f);
                    walls.Quad(V(x - w, Low, 0), V(x + w, Low, 0), V(x + w, Low, 0.24), V(x - w, Low, 0.24), Vector3.up, Trim * 1.1f);
                    Flat(x - w, x + w, Low - 0.08f, Low, 0.24f, Trim);
                    // a blind, half down, and crooked
                    float d = 0.25f + 0.35f * H(i, behind ? 3 : 4), sag = 0.12f * (H(i, 5) - 0.5f);
                    for (int k = 0; k * 0.09f < d; k++)
                        walls.Quad(V(x - w + 0.05f, High - 0.12f - k * 0.09f - sag, 0.02), V(x + w - 0.05f, High - 0.12f - k * 0.09f + sag, 0.02), V(x + w - 0.05f, High - 0.05f - k * 0.09f + sag, 0.03), V(x - w + 0.05f, High - 0.05f - k * 0.09f - sag, 0.03), Vector3.forward, new Color(0.52f, 0.46f, 0.34f) * (0.75f + 0.25f * H(k, i)));
                }
                else
                {
                    Tile(x - w, x + w, Low, High);
                    for (int k = 0; k < 3; k++)   // (plates, cups, tins)
                    {
                        float y = 1.75f + k * 0.62f;
                        Flat(x - w, x + w, y - 0.04f, y, 0.3f, Trim * 0.9f);
                        walls.Quad(V(x - w, y, 0), V(x + w, y, 0), V(x + w, y, 0.3), V(x - w, y, 0.3), Vector3.up, Trim * 0.8f);
                        for (int j = 0; j < 9; j++)
                        {
                            float px = x - w + 0.18f + j * (w * 2f - 0.36f) / 8f, ph = 0.16f + 0.24f * H(j + k * 9, i), pw = 0.09f + 0.05f * H(j, k + i);
                            var c = H(j, k * 3 + i) < 0.5f ? White * 0.8f : H(j, k + 9) < 0.5f ? Trim : new Color(0.45f, 0.2f, 0.08f);
                            walls.Quad(V(px - pw, y, 0.24), V(px + pw, y, 0.24), V(px + pw, y + ph, 0.24), V(px - pw, y + ph, 0.24), Vector3.forward, c);
                            walls.Quad(V(px - pw, y + ph, 0.24), V(px + pw, y + ph, 0.24), V(px + pw, y + ph, 0.06), V(px - pw, y + ph, 0.06), Vector3.up, c * 0.8f);
                        }
                    }
                }
                // a lamp on the pier
                float lx = x + bay * 0.5f;
                if (i < n - 1)
                {
                    Flat(lx - 0.05f, lx + 0.05f, 2.5f, 3.0f, 0.03f, Trim);
                    walls.Quad(V(lx - 0.17f, 2.95, 0.05), V(lx + 0.17f, 2.95, 0.05), V(lx + 0.09f, 3.25, 0.05), V(lx - 0.09f, 3.25, 0.05), Vector3.forward, new Color(0.55f, 0.42f, 0.2f));
                    if ((i + (behind ? 0 : 1)) % 4 != 3)   // (some have had no bulb for a while)
                        s.Glow.Quad(V(lx - 0.15f, 2.9, 0.06), V(lx + 0.15f, 2.9, 0.06), V(lx + 0.15f, 2.95, 0.06), V(lx - 0.15f, 2.95, 0.06), Vector3.forward, new Color(2.2f, 1.35f, 0.55f));
                }
                if (counter)
                    continue;
                // a booth under the window: two benches back to back with the next ones, a table on one leg (no higher than the field's own wall:
                // whoever looks down over that sees over these)
                if (behind && Mathf.Abs(Mathf.Abs(x) - (float)R.BeltX) < 3f || Mathf.Abs(x) > WallX - 2.6f)
                    continue;
                foreach (float e in Two)
                {
                    s.Solid.Box(V(x + e * 1.12f, 0.24, 0.85), V(0.55, 0.46, 1.5), Vinyl * 0.7f, 0.06f);
                    s.Solid.Box(V(x + e * 1.42f, 0.67, 0.85), V(0.18, 0.95, 1.5), (i % 2 == 0 ? Vinyl : Cream * 0.6f) * 0.85f, 0.06f);
                    s.Solid.Box(V(x + e * 1.42f, 1.15, 0.85), V(0.2, 0.04, 1.52), Trim, 0.01f);
                }
                s.Solid.Turn(V(x, 0, 0.9), new[] { (0.24f, 0f, Trim), (0.05f, 0.05f, Trim), (0.05f, 0.7f, Trim) }, 10);
                s.Solid.Box(V(x, 0.74, 0.82), V(1.0, 0.07, 1.4), Trim, 0.02f);
                s.Solid.Box(V(x, 0.782, 0.82), V(0.94, 0.012, 1.34), Cream * 0.62f, 0f);
                s.Solid.Box(V(x + 0.1f, 0.85, 0.3), V(0.1, 0.14, 0.12), Trim, 0.02f);
                if (H(i, 8) < 0.6f)   // (somebody left)
                {
                    s.Solid.Turn(V(x - 0.2f, 0.79, 1.0), new[] { (0.05f, 0f, White), (0.17f, 0.015f, White), (0.17f, 0.022f, White), (0f, 0.012f, White) }, 14);
                    s.Solid.Turn(V(x + 0.22f, 0.79, 1.1), new[] { (0.045f, 0f, White), (0.055f, 0.1f, White), (0.045f, 0.1f, White), (0.045f, 0.07f, new Color(0.1f, 0.05f, 0.02f)), (0f, 0.07f, new Color(0.1f, 0.05f, 0.02f)) }, 10);
                }
            }
            if (counter)
            {
                // the counter for those who only drink coffee; the hatch's own guests stand beyond its end
                float a = to.MultiplyVector(Vector3.right).z > 0f ? 1f : -1f, x0 = -1.2f, x1 = 12.6f, mid = a * (x0 + x1) * 0.5f, len = x1 - x0;
                s.Solid.Box(V(mid, 0.5, 0.85), V(len, 1.0, 0.6), Vinyl * 0.6f, 0.02f);
                for (int i = 0; i < 46; i++)
                    s.Solid.Box(V(mid + (i + 0.5f - 23f) * len / 46f, 0.52, 1.16), V(0.16, 0.86, 0.02), Trim * 0.8f, 0.006f);
                s.Solid.Box(V(mid, 1.04, 0.9), V(len + 0.1f, 0.08, 0.85), Trim, 0.025f);
                s.Solid.Box(V(mid, 1.084, 0.88), V(len, 0.01, 0.72), new Color(0.34f, 0.3f, 0.25f), 0f);
                for (int i = 0; i < 9; i++)
                {
                    float x = mid + (i + 0.5f - 4.5f) * len / 9f;
                    s.Solid.Turn(V(x, 0, 1.75), new[] { (0.22f, 0f, Trim), (0.2f, 0.04f, Trim), (0.05f, 0.07f, Trim), (0.05f, 0.66f, Trim), (0.21f, 0.68f, Trim), (0.21f, 0.73f, Trim), (0.23f, 0.74f, new Color(0.45f, 0.07f, 0.05f)), (0.23f, 0.8f, new Color(0.45f, 0.07f, 0.05f)), (0.19f, 0.84f, new Color(0.45f, 0.07f, 0.05f)), (0f, 0.85f, new Color(0.45f, 0.07f, 0.05f)) }, 14);
                    if (i % 3 == 0)   // coffee
                    {
                        s.Solid.Box(V(x, 1.3, 0.7), V(0.42, 0.42, 0.36), Trim * 0.9f, 0.03f);
                        s.Solid.Turn(V(x, 1.52, 0.7), new[] { (0.1f, 0f, Black), (0.13f, 0.05f, new Color(0.09f, 0.045f, 0.02f)), (0.12f, 0.14f, new Color(0.09f, 0.045f, 0.02f)), (0.07f, 0.2f, Trim), (0f, 0.21f, Black) }, 12);
                    }
                    else if (i % 3 == 1)   // yesterday's pie, under glass once
                    {
                        s.Solid.Turn(V(x, 1.09, 0.75), new[] { (0.12f, 0f, Trim), (0.03f, 0.03f, Trim), (0.03f, 0.14f, Trim), (0.24f, 0.16f, Trim), (0.24f, 0.18f, Trim), (0.2f, 0.18f, Crust * 0.7f), (0.21f, 0.25f, Crust * 0.75f), (0f, 0.27f, Crust * 0.6f) }, 16);
                    }
                }
            }
            if (behind)   // the one neon: a cup, still steaming
            {
                var c = new Color(3.2f, 0.75f, 0.35f);
                var o = V((n / 2) * bay, 2.45, 0.12);   // (the corner window: the orders hang before the others)
                void Tube(params Vector2[] p)
                {
                    for (int i = 0; i + 1 < p.Length; i++)
                        s.Glow.Bar(o + V(p[i].x, p[i].y, 0), o + V(p[i + 1].x, p[i + 1].y, 0), 0.045f, c);
                }
                Vector2 P(float x, float y) => new Vector2(x, y);
                Tube(P(-0.5f, 0.1f), P(0.4f, 0.1f), P(0.34f, -0.35f), P(0.2f, -0.5f), P(-0.3f, -0.5f), P(-0.44f, -0.35f), P(-0.5f, 0.1f));
                Tube(P(0.4f, 0f), P(0.62f, -0.02f), P(0.66f, -0.18f), P(0.56f, -0.3f), P(0.36f, -0.3f));
                Tube(P(-0.62f, -0.6f), P(0.55f, -0.6f));
                c = new Color(0.5f, 1.9f, 2.0f);
                foreach (float x in new[] { -0.25f, 0.0f, 0.22f })
                    Tube(P(x, 0.22f), P(x + 0.07f, 0.34f), P(x - 0.04f, 0.48f), P(x + 0.04f, 0.62f));
            }
            tiles.M = walls.M = s.Solid.M = s.Glow.M = Matrix4x4.identity;
        }

        /// <summary>Behind the glass: wet asphalt, a few cars that have seen better days, lamps, a town asleep.</summary>
        static void Street(SetStage s)
        {
            s.Floor("set/asphalt", 6f, new Color(0.3f, 0.3f, 0.34f), -0.06f, 90f);
            int k = 0;
            foreach (var (x, z, yaw) in new[] { (-13f, 19.5f, 80f), (-5f, 20.5f, 97f), (5.5f, 19.8f, 86f), (15f, 21f, 94f), (-25.5f, 4f, 10f), (25.5f, -2f, 174f), (-6f, -20f, 92f), (9f, -20.5f, 84f) })
            {
                var paint = new[] { new Color(0.34f, 0.07f, 0.05f), new Color(0.14f, 0.24f, 0.3f), new Color(0.42f, 0.38f, 0.28f), new Color(0.12f, 0.2f, 0.13f) }[k % 4];
                s.Solid.M = Matrix4x4.identity;
                s.Solid.Wreck(V(x, -0.05, z), V(1.85, 1.45, 4.5), yaw, paint, s.Rng, 0.02f, true);
                s.Puddle(V(x + 2.4f, -0.045, z - 1.2f * Mathf.Sign(z)), 2.6f);
                k++;
            }
            foreach (var (x, z) in new[] { (-9f, 17.6f), (9.5f, 17.6f), (-23.3f, -5f), (23.3f, 6f), (1f, -17.6f) })
            {
                s.Solid.M = Matrix4x4.identity;
                s.Solid.Turn(V(x, -0.05, z), new[] { (0.16f, 0f, Dark), (0.12f, 0.3f, Dark), (0.06f, 0.4f, Dark), (0.05f, 4.6f, Dark), (0.22f, 4.64f, Dark), (0.2f, 4.7f, Dark), (0f, 4.95f, Dark) }, 10);
                s.Lamp(V(x, 4.58, z), V(0.3, 0.08, 0.3), new Color(3f, 1.8f, 0.7f));
                s.Stain("street light", new Color(0.55f, 0.36f, 0.16f, 0.4f), V(x, -0.044, z + Mathf.Sign(z) * 0.6f), 5.5f, 0.3f);
            }
            s.Town(52f, 120f, 46, -2f, 14f, 34f, new Color(1.0f, 1.02f, 1.2f));
        }
    }
}

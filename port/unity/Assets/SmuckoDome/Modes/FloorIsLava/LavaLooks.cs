using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// THE FLOOR IS LAVA in a foundry (2026-12-23): seven halls over one another, everything in them two and a half times too big for the
    /// people climbing it. Drawing only: the tower, its colliders, ways and hashes are Core's (<see cref="LavaBuild"/>). A record names a model of
    /// the old house; here the name says which machine of the works stands there (<see cref="KindOf"/>), and it is built to the record's size, so
    /// that what is seen is what one bumps into. All of a floor's things are one mesh.
    /// </summary>
    public static class LavaLooks
    {
        // ------------------------------------------------------------------ a hall's colours, by theme (LavaProcgen.Themes; 7: the roof)

        sealed class Hall
        {
            public string Wall = "", Floor = "", Room = "";
            public Color WallTint, FloorTint, Paint, Second, Lamp;
        }

        static readonly Hall[] Halls =
        {
            new Hall { Room = "loading dock", Wall = "set/concrete", WallTint = new Color(0.9f, 0.82f, 0.7f), Floor = "set/concrete", FloorTint = new Color(0.95f, 0.9f, 0.84f), Paint = new Color(0.72f, 0.42f, 0.06f), Second = new Color(0.24f, 0.27f, 0.3f), Lamp = new Color(1f, 0.82f, 0.55f) },
            new Hall { Room = "smelter", Wall = "set/brick", WallTint = new Color(0.44f, 0.42f, 0.46f), Floor = "set/plate", FloorTint = new Color(1.0f, 0.92f, 0.86f), Paint = new Color(0.30f, 0.11f, 0.07f), Second = new Color(0.16f, 0.15f, 0.16f), Lamp = new Color(1f, 0.88f, 0.74f) },
            new Hall { Room = "pattern shop", Wall = "set/concrete", WallTint = new Color(0.66f, 0.92f, 0.84f), Floor = "set/planks", FloorTint = new Color(1.35f, 1.2f, 1.0f), Paint = new Color(0.08f, 0.40f, 0.34f), Second = new Color(0.62f, 0.40f, 0.18f), Lamp = new Color(1f, 0.92f, 0.76f) },
            new Hall { Room = "boiler room", Wall = "set/tiles", WallTint = new Color(0.24f, 0.36f, 0.42f), Floor = "set/tiles", FloorTint = new Color(0.27f, 0.31f, 0.35f), Paint = new Color(0.12f, 0.24f, 0.42f), Second = new Color(0.62f, 0.38f, 0.12f), Lamp = new Color(0.85f, 0.94f, 1f) },
            new Hall { Room = "the boss's floor", Wall = "set/planks", WallTint = new Color(1.1f, 0.68f, 0.5f), Floor = "set/planks", FloorTint = new Color(1.0f, 0.72f, 0.52f), Paint = new Color(0.36f, 0.06f, 0.07f), Second = new Color(0.30f, 0.17f, 0.09f), Lamp = new Color(1f, 0.78f, 0.5f) },
            new Hall { Room = "parts store", Wall = "set/concrete", WallTint = new Color(0.78f, 0.84f, 0.6f), Floor = "set/concrete", FloorTint = new Color(0.8f, 0.84f, 0.76f), Paint = new Color(0.25f, 0.32f, 0.12f), Second = new Color(0.66f, 0.30f, 0.08f), Lamp = new Color(1f, 0.95f, 0.78f) },
            new Hall { Room = "crane loft", Wall = "set/rust", WallTint = new Color(1.1f, 1.0f, 0.95f), Floor = "set/plate", FloorTint = new Color(1.15f, 1.1f, 1.05f), Paint = new Color(0.55f, 0.24f, 0.07f), Second = new Color(0.32f, 0.33f, 0.36f), Lamp = new Color(1f, 0.85f, 0.6f) },
            new Hall { Room = "roof", Wall = "set/rust", WallTint = Color.white, Floor = "set/asphalt", FloorTint = new Color(0.8f, 0.8f, 0.85f), Paint = new Color(0.4f, 0.2f, 0.1f), Second = new Color(0.3f, 0.3f, 0.33f), Lamp = new Color(1f, 0.8f, 0.55f) },
        };

        static readonly Color Black = new Color(0.035f, 0.035f, 0.04f), Iron = new Color(0.13f, 0.13f, 0.145f), Steel = new Color(0.40f, 0.41f, 0.44f), Bright = new Color(0.62f, 0.63f, 0.66f), Rust = new Color(0.34f, 0.16f, 0.08f),
            Brass = new Color(0.68f, 0.46f, 0.15f), Copper = new Color(0.62f, 0.28f, 0.12f), Hazard = new Color(0.92f, 0.60f, 0.04f), Wood = new Color(0.44f, 0.28f, 0.15f), Sack = new Color(0.52f, 0.43f, 0.28f), White = new Color(0.8f, 0.79f, 0.74f), Red = new Color(0.62f, 0.07f, 0.05f), Leather = new Color(0.25f, 0.09f, 0.06f);
        static readonly Color Ember = new Color(2.6f, 0.85f, 0.14f), LampGlass = new Color(2.2f, 1.75f, 1.1f);
        static readonly float[] Two = { -1f, 1f };
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        static float H(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.55f, 1f);

        // ------------------------------------------------------------------ what a model of the old house is here

        public static string KindOf(string m)
        {
            bool Has(params string[] a)
            {
                foreach (var x in a)
                    if (m.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                return false;
            }
            if (m.StartsWith("rug:", StringComparison.Ordinal)) return "mark";
            if (m == "cord" || m == "chain") return "chain";
            if (m == "pegboard") return "tools";
            if (Has("Light_Chandelier")) return "wheel";
            if (Has("Light_Ceiling", "lantern_hanging", "lamp_hang")) return "bell";
            if (Has("lamp", "Light_Floor", "Light_Stand", "lantern", "candle")) return "lamp";
            if (Has("shelf_large", "floor_wood")) return "plank";
            if (Has("towelrail")) return "grate";
            if (Has("CabinetUpper", "kitchencabinet")) return "duct";
            if (Has("oven", "stove", "washer", "dryer", "WashingMachine", "fireplace")) return "furnace";
            if (Has("fridge")) return "switchgear";
            if (Has("tractor", "car_", "car/truck", "car/suv", "car/van", "car/delivery")) return "wagon";
            if (Has("tire")) return "coil";
            if (Has("PropaneTank")) return "tank";
            if (Has("barrel", "keg", "Can_", "can", "Bottle", "bucket", "jar", "pot_", "bowl", "Bathroom_Towel", "bin")) return "drum";
            if (Has("brick")) return "ingots";
            if (Has("pillow", "cushion", "towel")) return "sacks";
            if (Has("book_set", "furniture/books", "kitchen/pan_")) return "plates";
            if (Has("shelf-tall", "shelves", "bookcaseOpen", "Bookshelf", "Shelf_", "shelf_B", "bookcaseClosedWide")) return "rack";
            if (Has("bookcase", "Drawer", "cabinet", "dresser", "hutch", "NightStand", "sideTableDrawers", "Kitchen_", "kitchenSink")) return "locker";
            if (Has("couch", "armchair", "lounge", "Ottoman", "rocking")) return "seat";
            if (Has("bed")) return "flask";
            if (Has("workbench", "desk", "table", "kitchenBar")) return "bench";
            if (Has("stool", "chair")) return "anvil";
            if (Has("clock")) return "gauge";
            if (Has("toolbox")) return "toolbox";
            if (Has("bear", "tank", "robot", "duck", "doll", "globe", "skateboard")) return "gear";
            if (Has("plant", "cactus", "mirror", "mannequin", "coat-rack", "umbrella")) return "pipes";
            if (Has("television", "computer", "radio", "microwave", "speaker")) return "panel";
            if (Has("cone")) return "cone";
            return "crate";
        }

        // ------------------------------------------------------------------ one hall's things

        /// <summary>The floor's records (LavaBuild.Commit's), each at its own place and size.</summary>
        public static void Furnish(Transform node, LavaBuild b, int k)
        {
            if (!Build.Draws || b.Layout == null || k < 0 || k >= b.Layout.Floors.Count)
                return;
            SetMesh m = new SetMesh(), lit = new SetMesh();
            var hall = Halls[Mathf.Clamp(b.Order[k], 0, 7)];
            double bas = LB.B(k);
            int n = 0;
            foreach (var r in b.Layout.Floors[k].Recs)
            {
                if (r.F == "prop" && r.W.HasValue && r.H.HasValue && r.D.HasValue)
                    Thing(m, lit, hall, r.M ?? "", r.X, bas + (r.Y ?? 0.0), r.Z, r.W.Value, r.H.Value, r.D.Value, r.Yaw ?? 0.0, n++, false);
                if (r.Parts != null)
                    foreach (var p in r.Parts)
                        if (p.W > 0.0 && p.H > 0.0 && p.D > 0.0)
                            Thing(m, lit, hall, p.M, p.X, bas + p.Y, p.Z, p.W, p.H, p.D, p.Yaw, n++);
            }
            m.M = lit.M = Matrix4x4.identity;
            m.Done(node, "hall " + k);
            lit.Done(node, "hall lamps " + k, GlowMat(), false, true);
            LavaDecor.Drawn += n;
        }

        /// <summary>One model of a hand-built room (the Classic tower, or a floor the generator gave up on): the machine that stands for it here.</summary>
        public static bool Model(Transform node, string name, Vec3 pos, Vec3 fit, double yaw, int theme)
        {
            if (!Build.Draws)
                return false;
            SetMesh m = new SetMesh(), lit = new SetMesh();
            Thing(m, lit, Halls[Mathf.Clamp(theme, 0, 7)], name, pos.X, pos.Y, pos.Z, fit.X, fit.Y, fit.Z, yaw, name.Length + (int)(pos.X * 3f) + 40);
            if (m.Done(node, "machine") == null)
                return false;
            lit.Done(node, "machine lamps", GlowMat(), false, true);
            return true;
        }

        /// <summary>A block of a hand-built room (its foot, its size): what such a shape is in the works. False: too thin, or turned; it stays a block.</summary>
        public static bool Block(Transform node, GameObject g, Vec3 pos, Vec3 size, Vec3 rot, int theme)
        {
            float w = size.X, h = size.Y, d = size.Z;
            if (!Build.Draws || rot != Vec3.Zero || Mathf.Min(w, d) < 0.35f || h < 0.08f)
                return false;
            int seed = (int)Mathf.Abs(pos.X * 7f + pos.Z * 13f + h * 3f);
            string kind;
            if (theme == 7)
                kind = Mathf.Min(w, d) > 2f ? "vat" : h > 2f ? "stack" : "duct";
            else if (h < 0.4f)
                kind = "plank";
            else if (h >= 2.1f && Mathf.Max(w, d) < h)
                kind = Mathf.Min(w, d) < 0.95f ? "rack" : seed % 2 == 0 ? "locker" : "switchgear";
            else
                kind = h > 1.3f && Mathf.Min(w, d) > 1f && seed % 3 == 0 ? "furnace" : "crate";
            SetMesh m = new SetMesh(), lit = new SetMesh();
            m.M = lit.M = Matrix4x4.TRS((pos - new Vec3(0, h * 0.5f, 0)).ToUnity(), Quaternion.Euler(0, d > w * 1.3f ? 90f : 0f, 0), Vector3.one);
            Make(m, lit, Halls[Mathf.Clamp(theme, 0, 7)], kind, d > w * 1.3f ? d : w, h, d > w * 1.3f ? w : d, seed);
            if (m.Done(node, "machine") == null)
                return false;
            lit.Done(node, "machine lamps", GlowMat(), false, true);
            if (g.GetComponent<MeshRenderer>() is MeshRenderer r)
                r.enabled = false;
            return true;
        }

        /// <summary>A plain block of a hand-built room keeps its colour, but as painted steel.</summary>
        public static void Tone(GameObject g, Vector3 size, Color c)
        {
            if (!Build.Draws || g == null || Mathf.Min(Mathf.Abs(size.x), Mathf.Min(Mathf.Abs(size.y), Mathf.Abs(size.z))) < 0.15f)
                return;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            var t = Color.HSVToRGB(h, s * 0.8f, v * 0.7f);
            if (!SmuckoDome.Game.World.Dress.Skin(g, "set/plate", 1.6f, t * 1.8f) && g.GetComponent<MeshRenderer>() is MeshRenderer r)
                r.sharedMaterial = Mats.Shared(t);
        }

        static Material? _glow;
        static Material GlowMat() => _glow != null ? _glow : _glow = Mats.VertexUnlit(Color.white, "foundry lamps");

        static void Thing(SetMesh m, SetMesh lit, Hall hall, string model, double x, double y, double z, double w, double h, double d, double yaw, int seed, bool stand = true)
        {
            w = Math.Max(w, 0.05); h = Math.Max(h, 0.02); d = Math.Max(d, 0.05);
            var at = new Vec3((float)x, (float)y, (float)z).ToUnity();
            m.M = lit.M = Matrix4x4.TRS(at, GdSpace.EulerDegToUnity(new Vec3(0, (float)yaw, 0)), Vector3.one);   // (its foot in the middle; the front looks along -z)
            string kind = KindOf(model);
            // (the striped edge says "here one can stand": only things with a body have it, a lamp that is there for looks has none)
            Make(m, lit, hall, !stand && (kind == "bell" || kind == "wheel") ? "shade" : kind, (float)w, (float)h, (float)d, seed);
        }

        /// <summary>A machine w wide, h high, d deep, standing on the origin of m.M, its front along -z.</summary>
        static void Make(SetMesh m, SetMesh lit, Hall hall, string kind, float w, float h, float d, int seed)
        {
            float s = Mathf.Min(w, Mathf.Min(h, d)), e = Mathf.Clamp(s * 0.1f, 0.01f, 0.09f);   // (the thickness of its frame)
            Color paint = Color.Lerp(seed % 3 == 0 ? hall.Second : hall.Paint, Black, H(seed, 1) * 0.25f), dark = paint * 0.62f;
            switch (kind)
            {
                case "mark":   // a painted bay on the floor
                {
                    float t = Mathf.Min(0.14f, s < 0.1f ? Mathf.Min(w, d) * 0.06f : 0.14f);
                    foreach (float q in Two)
                    {
                        m.Box(V(0, 0.012, q * (d * 0.5f - t)), V(w, 0.012, t), Hazard * 0.8f, 0f);
                        m.Box(V(q * (w * 0.5f - t), 0.012, 0), V(t, 0.012, d), Hazard * 0.8f, 0f);
                    }
                    break;
                }
                case "chain":
                {
                    float l = Mathf.Clamp(w * 2.4f, 0.12f, 0.3f);
                    int n = Mathf.Max(1, Mathf.RoundToInt(h / (l * 0.8f)));
                    for (int i = 0; i < n; i++)
                    {
                        var q = Quaternion.Euler(0, i % 2 * 90f, 0);
                        float cy = (i + 0.5f) * h / n;
                        foreach (float a in Two)
                        {
                            m.Box(V(0, cy, 0) + q * V(a * l * 0.24f, 0, 0), V(l * 0.16f, h / n * 1.15f, l * 0.16f), Iron * 1.8f, 0f, q);
                            m.Box(V(0, cy + a * h / n * 0.5f, 0), V(l * 0.62f, l * 0.16f, l * 0.16f), Iron * 1.8f, 0f, q);
                        }
                    }
                    break;
                }
                case "tools":
                    m.Box(V(0, h * 0.5f, 0), V(w, h, d), hall.Second * 0.7f, 0.01f);
                    for (int i = 0; i < 9; i++)
                    {
                        float x = -w * 0.42f + w * 0.84f * i / 8f, l = h * Mathf.Lerp(0.35f, 0.7f, H(i, seed));
                        m.Box(V(x, h * 0.9f - l * 0.5f, -d), V(w * 0.02f, l, d), i % 2 == 0 ? Bright : Wood, 0f);
                        m.Box(V(x, h * 0.9f - (i % 3 == 0 ? 0 : l), -d), V(w * 0.06f, h * 0.09f, d * 1.2f), i % 3 == 1 ? Red : Steel, 0.005f);
                    }
                    break;
                case "wheel":   // a spoked wheel on edge chains: a round deck
                    Deck(m, w, h, d, true);
                    m.Turn(V(0, 0, 0), new[] { (0.12f * w, h * 0.55f, Iron), (0.16f * w, h * 0.7f, Brass), (0.16f * w, h * 0.9f, Brass) }, 12);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        Bell(m, lit, hall, V(Mathf.Cos(a) * w * 0.4f, h * 0.25f, Mathf.Sin(a) * d * 0.4f), w * 0.07f, h * 0.45f);
                    }
                    break;
                case "bell":
                {
                    float r = Mathf.Min(w, d) * 0.5f;
                    Deck(m, w, h, d, Mathf.Abs(w - d) < 0.1f * w);
                    Bell(m, lit, hall, V(0, 0, 0), r * 0.82f, h * 0.86f);
                    break;
                }
                case "shade":
                    Bell(m, lit, hall, V(0, 0, 0), Mathf.Min(w, d) * 0.48f, h);
                    break;
                case "lamp":
                    m.Turn(Vector3.zero, new[] { (w * 0.5f, 0f, Iron), (w * 0.5f, h * 0.03f, Iron), (w * 0.09f, h * 0.06f, Steel), (w * 0.07f, h * 0.78f, Steel), (w * 0.16f, h * 0.8f, Iron) }, 10);
                    lit.Turn(V(0, h * 0.8f, 0), new[] { (w * 0.2f, 0f, LampGlass), (w * 0.24f, h * 0.05f, LampGlass), (w * 0.2f, h * 0.14f, LampGlass) }, 10);
                    m.Turn(V(0, h * 0.94f, 0), new[] { (w * 0.34f, 0f, Hazard), (w * 0.1f, h * 0.06f, Hazard), (0f, h * 0.06f, Hazard) }, 10);
                    break;
                case "plank":
                case "grate":
                    Deck(m, w, h, d, false, kind == "grate");
                    break;
                case "duct":
                    m.Box(V(0, h * 0.5f, 0), V(w, h, d), Steel, e * 0.4f);
                    for (int i = 0; i < 3; i++)
                        m.Box(V((i - 1) * w * 0.33f, h * 0.5f, 0), V(e, h * 1.012f, d * 1.012f), Steel * 0.6f, 0f);
                    for (int i = 0; i < 6; i++)
                        m.Box(V(0, h * (0.22f + i * 0.11f), -d * 0.5f), V(w * 0.5f, h * 0.035f, 0.03f), Black, 0f, Quaternion.Euler(-30f, 0, 0));
                    break;
                case "furnace":
                {
                    m.Box(V(0, h * 0.5f, 0), V(w * 0.99f, h * 0.98f, d * 0.98f), Iron * 1.35f, e);
                    foreach (float q in new[] { 0.035f, 0.965f })
                        m.Box(V(0, h * q, 0), V(w, h * 0.07f, d), paint, e * 0.4f);
                    float r = Mathf.Min(w, h) * 0.3f, cy = h * 0.46f, f = -d * 0.5f;
                    Round(m, V(0, cy, f), r, 0.05f + d * 0.03f, Steel, 14);
                    Round(lit, V(0, cy, f - d * 0.034f - 0.05f), r * 0.66f, 0.01f, Ember, 14);
                    for (int i = -2; i <= 2; i++)   // (bars before the fire)
                        m.Box(V(i * r * 0.27f, cy, f - d * 0.04f - 0.07f), V(r * 0.09f, r * 1.4f, 0.03f), Black, 0f);
                    Round(m, V(w * 0.33f, h * 0.84f, f), Mathf.Min(w, h) * 0.07f, 0.05f, White, 10);
                    m.Box(V(w * 0.33f, h * 0.855f, f - 0.055f), V(0.012f + w * 0.006f, h * 0.05f, 0.01f), Red, 0f, Quaternion.Euler(0, 0, 40f));
                    m.Bar(V(-w * 0.4f, h * 0.84f, f - 0.06f), V(-w * 0.05f, h * 0.84f, f - 0.06f), Mathf.Max(0.02f, e * 0.6f), Brass);
                    Rivets(m, w, h, d, Steel);
                    break;
                }
                case "switchgear":
                    m.Box(V(0, h * 0.5f, 0), V(w, h, d), paint, e * 0.5f);
                    for (int i = 0; i < 3; i++)
                        Round(m, V((i - 1) * w * 0.27f, h * 0.84f, -d * 0.5f), w * 0.1f, 0.04f, White, 10);
                    for (int i = 0; i < 2; i++)
                    {
                        m.Box(V(0, h * (0.24f + i * 0.29f), -d * 0.5f), V(w * 0.84f, h * 0.26f, 0.04f), dark, 0.01f);
                        m.Bar(V(w * 0.3f, h * (0.2f + i * 0.29f), -d * 0.5f - 0.07f), V(w * 0.3f, h * (0.28f + i * 0.29f), -d * 0.5f - 0.07f), Mathf.Max(0.03f, w * 0.05f), Red);
                    }
                    lit.Box(V(-w * 0.3f, h * 0.73f, -d * 0.5f - 0.01f), V(w * 0.08f, w * 0.08f, 0.02f), new Color(0.2f, 1.3f, 0.35f), 0f);
                    lit.Box(V(-w * 0.14f, h * 0.73f, -d * 0.5f - 0.01f), V(w * 0.08f, w * 0.08f, 0.02f), new Color(1.5f, 0.5f, 0.08f), 0f);
                    break;
                case "wagon":
                {
                    bool lz = d >= w;
                    float L = lz ? d : w, W = lz ? w : d;
                    var keep = m.M;
                    m.M = lit.M = keep * Matrix4x4.Rotate(Quaternion.Euler(0, lz ? 0f : 90f, 0));
                    float wh = Mathf.Min(h * 0.17f, L * 0.1f);
                    m.Box(V(0, wh * 1.5f, 0), V(W * 0.8f, wh * 0.9f, L * 0.98f), Iron * 1.4f, 0.03f);
                    foreach (float a in Two)
                        foreach (float b in new[] { -0.36f, -0.2f, 0.2f, 0.36f })
                            Side(m, V(a * W * 0.42f, wh, b * L), wh, W * 0.1f, Steel, 14);
                    // the tub: ribs, a lip, and what it carries heaped to the brim
                    float y0 = wh * 2f, y1 = h * 0.94f;
                    m.Box(V(0, (y0 + y1) * 0.5f, 0), V(W * 0.96f, y1 - y0, L * 0.96f), paint, 0.06f);
                    int n = Mathf.Max(3, Mathf.RoundToInt(L / 0.9f));
                    for (int i = 0; i <= n; i++)
                        m.Box(V(0, (y0 + y1) * 0.5f, -L * 0.48f + L * 0.96f * i / n), V(W, y1 - y0, 0.09f), dark, 0.02f);
                    foreach (float a in Two)
                    {
                        m.Box(V(a * (W * 0.5f - 0.06f), y1, 0), V(0.12f, 0.16f, L), Steel, 0.02f);
                        m.Box(V(0, y1, a * (L * 0.5f - 0.06f)), V(W, 0.16f, 0.12f), Steel, 0.02f);
                        m.Box(V(0, wh * 1.6f, a * L * 0.49f), V(W * 0.5f, wh * 0.7f, 0.1f), Hazard, 0.02f);
                    }
                    for (int i = 0; i < 26; i++)
                    {
                        float g = Mathf.Lerp(0.3f, 0.62f, H(i, seed + 2));
                        m.Box(V((H(i, 1) - 0.5f) * W * 0.78f, h - g * 0.42f, (H(i, 2) - 0.5f) * L * 0.86f), V(g, g * 0.8f, g), Color.Lerp(Rust, Iron * 1.6f, H(i, 3)), g * 0.18f, Quaternion.Euler(0, H(i, 4) * 90f, 0));
                    }
                    m.M = lit.M = keep;
                    break;
                }
                case "coil":   // coils of wire rod lying on one another
                {
                    float r = Mathf.Min(w, d) * 0.5f;
                    int n = Mathf.Max(1, Mathf.RoundToInt(w / d)), up = Mathf.Max(1, Mathf.RoundToInt(h / (r * 0.8f)));
                    for (int j = 0; j < n; j++)
                        for (int i = 0; i < up; i++)
                        {
                            float t = h / up;
                            var c = i % 2 == 0 ? Copper : Steel;
                            m.Turn(V((j + 0.5f - n * 0.5f) * w / n, i * t, 0), new[] { (r * 0.55f, t * 0.05f, c * 0.6f), (r * 0.9f, 0f, c * 0.6f), (r, t * 0.12f, c), (r * 0.96f, t * 0.3f, c * 0.75f), (r, t * 0.5f, c), (r * 0.96f, t * 0.7f, c * 0.75f), (r, t * 0.88f, c), (r * 0.9f, t, c), (r * 0.55f, t * 0.97f, c), (r * 0.5f, t * 0.5f, Black) }, 16);
                        }
                    break;
                }
                case "tank":
                case "drum":
                {
                    float r = Mathf.Min(w, d) * 0.5f;
                    var c = kind == "tank" ? hall.Paint : seed % 4 == 0 ? Red : seed % 4 == 1 ? hall.Second : seed % 4 == 2 ? Steel : hall.Paint;
                    if (kind == "tank")
                    {
                        m.Turn(Vector3.zero, new[] { (r * 0.8f, 0f, Iron), (r * 0.8f, h * 0.06f, Iron), (r * 0.96f, h * 0.1f, c), (r, h * 0.2f, c), (r, h * 0.34f, c), (r * 1.0f, h * 0.35f, Brass), (r * 1.0f, h * 0.39f, Brass), (r, h * 0.4f, c), (r, h * 0.76f, c), (r * 0.86f, h * 0.88f, c), (r * 0.5f, h * 0.95f, c), (r * 0.2f, h * 0.97f, Brass), (r * 0.2f, h, Brass), (0f, h, Brass) }, 18);
                        Round(m, V(0, h * 0.6f, -r), r * 0.26f, 0.06f, White, 12);
                        m.Bar(V(r * 0.55f, h * 0.05f, -r * 0.8f), V(r * 0.55f, h * 0.8f, -r * 0.8f), Mathf.Max(0.03f, r * 0.09f), Copper);
                        break;
                    }
                    m.Turn(Vector3.zero, new[] { (r * 0.95f, 0f, c * 0.6f), (r, h * 0.03f, c * 0.6f), (r * 0.96f, h * 0.07f, c), (r * 0.96f, h * 0.31f, c), (r, h * 0.335f, c * 1.2f), (r * 0.96f, h * 0.36f, c), (r * 0.96f, h * 0.64f, c), (r, h * 0.665f, c * 1.2f), (r * 0.96f, h * 0.69f, c), (r * 0.96f, h * 0.95f, c), (r, h * 0.97f, c * 1.2f), (r * 0.97f, h, c * 1.2f), (r * 0.88f, h * 0.975f, c * 0.6f), (0f, h * 0.975f, c * 0.6f) }, 16);
                    m.Turn(V(r * 0.5f, h * 0.97f, 0), new[] { (r * 0.12f, 0f, Bright), (r * 0.12f, h * 0.03f, Bright), (0f, h * 0.03f, Bright) }, 8);
                    break;
                }
                case "raft":   // boards on sealed drums: it floats, and it carries you
                {
                    float r = h * 0.3f;
                    int n = Mathf.Max(2, Mathf.RoundToInt(w / 0.8f));
                    for (int i = 0; i < n; i++)
                    {
                        var was = m.M;
                        m.M = was * Matrix4x4.TRS(V(-w * 0.5f + w * (i + 0.5f) / n, r, -d * 0.48f), Quaternion.Euler(90f, 0, 0), Vector3.one);
                        var c = i % 2 == 0 ? Red : hall.Paint;
                        m.Turn(Vector3.zero, new[] { (0f, 0f, c), (r, 0f, c), (r * 0.95f, d * 0.05f, c), (r, d * 0.32f, c * 1.2f), (r * 0.95f, d * 0.36f, c), (r, d * 0.62f, c * 1.2f), (r * 0.95f, d * 0.66f, c), (r, d * 0.96f, c), (0f, d * 0.96f, c) }, 12);
                        m.M = was;
                    }
                    int b = Mathf.Max(4, Mathf.RoundToInt(d / 0.2f));
                    foreach (float a in Two)
                        m.Box(V(a * w * 0.36f, h * 0.7f, 0), V(0.1f, h * 0.2f, d * 0.98f), Wood * 0.6f, 0.005f);
                    for (int i = 0; i < b; i++)
                        m.Box(V(0, h * 0.9f, -d * 0.5f + d * (i + 0.5f) / b), V(w * (1f - H(i, seed) * 0.03f), h * 0.2f, d / b * 0.88f), Color.Lerp(Wood, Wood * 0.65f, H(i, seed + 1)), 0.01f);
                    break;
                }
                case "trough":
                    m.Box(V(0, h * 0.4f, 0), V(w * 0.94f, h * 0.8f, d * 0.9f), Steel * 0.8f, h * 0.12f);
                    m.Box(V(0, h * 0.92f, 0), V(w, h * 0.16f, d), hall.Paint, 0.02f);
                    m.Box(V(0, h * 0.985f, 0), V(w * 0.86f, h * 0.035f, d * 0.8f), Black * 1.6f, 0f);
                    foreach (float a in Two)
                        m.Box(V(a * w * 0.49f, h * 0.7f, 0), V(0.08f, h * 0.2f, d * 0.4f), Iron, 0.02f);
                    break;
                case "vat":   // the tank on the roof: ribs, and round its top the edge that says one can stand there
                {
                    m.Box(V(0, h * 0.5f, 0), V(w * 0.96f, h * 0.99f, d * 0.96f), Rust * 1.2f, 0.03f);
                    foreach (float q in new[] { 0.06f, 0.36f, 0.66f })
                        m.Box(V(0, h * q, 0), V(w, 0.12f, d), Steel * 0.8f, 0.02f);
                    foreach (float a in Two)
                        foreach (float b in Two)
                            m.Box(V(a * (w * 0.5f - 0.07f), h * 0.5f, b * (d * 0.5f - 0.07f)), V(0.14f, h, 0.14f), Steel * 0.7f, 0.01f);
                    Deck(m, w, h, d, false);
                    break;
                }
                case "stack":   // a chimney, its mouth still warm
                    m.Box(V(0, h * 0.5f, 0), V(w * 0.96f, h * 0.99f, d * 0.96f), new Color(0.26f, 0.12f, 0.09f), 0.02f);
                    for (int i = 0; i < 6; i++)
                        m.Box(V(0, h * (0.08f + i * 0.15f), 0), V(w * 0.985f, h * 0.035f, d * 0.985f), new Color(0.17f, 0.085f, 0.07f), 0f);
                    m.Box(V(0, h - 0.09f, 0), V(w, 0.18f, d), Iron * 1.4f, 0.02f);
                    lit.Box(V(0, h + 0.002f, 0), V(w * 0.6f, 0.01f, d * 0.7f), Ember * 0.5f, 0f);
                    break;
                case "ingots":
                {
                    int rows = Mathf.Max(1, Mathf.RoundToInt(w / Mathf.Max(0.35f, d * 0.42f)));
                    var metal = new[] { Bright, Copper, Brass, Steel * 1.1f }[seed % 4];
                    for (int i = 0; i < rows; i++)
                    {
                        float x = (i + 0.5f - rows * 0.5f) * w / rows, a = w / rows * 0.49f, t = a * 0.78f;
                        foreach (float f in Two)
                        {
                            m.Quad(V(x - a, 0, f * d * 0.5f), V(x + a, 0, f * d * 0.5f), V(x + t, h, f * d * 0.46f), V(x - t, h, f * d * 0.46f), V(0, 0.2f, f), metal * 0.85f);
                            m.Quad(V(x + f * a, 0, -d * 0.5f), V(x + f * a, 0, d * 0.5f), V(x + f * t, h, d * 0.46f), V(x + f * t, h, -d * 0.46f), V(f, 0.2f, 0), metal * 0.7f);
                        }
                        m.Quad(V(x - t, h, -d * 0.46f), V(x + t, h, -d * 0.46f), V(x + t, h, d * 0.46f), V(x - t, h, d * 0.46f), Vector3.up, metal);
                        m.Box(V(x, h * 0.99f, 0), V(t * 1.2f, 0.02f, d * 0.4f), metal * 0.75f, 0f);
                    }
                    break;
                }
                case "sacks":
                {
                    int n = Mathf.Max(1, Mathf.RoundToInt(w / Mathf.Max(d, 0.6f)) + 1);
                    for (int i = 0; i < n; i++)
                    {
                        float x = (i + 0.5f - n * 0.5f) * w / n;
                        var c = Color.Lerp(Sack, Sack * 0.7f, H(i, seed));
                        m.Box(V(x, h * 0.5f, 0), V(w / n * 0.98f, h, d * 0.92f), c, h * 0.3f);
                        m.Box(V(x, h * 0.5f, 0), V(w / n * 0.8f, h * 0.7f, d), c * 0.9f, h * 0.2f);
                        m.Box(V(x, h * 0.99f, 0), V(w / n * 0.5f, 0.015f, d * 0.3f), hall.Paint, 0f);
                    }
                    break;
                }
                case "plates":
                {
                    int n = Mathf.Clamp(Mathf.RoundToInt(h / 0.11f), 2, 12);
                    for (int i = 0; i < n; i++)
                        m.Box(V((H(i, seed) - 0.5f) * w * 0.05f, (i + 0.5f) * h / n, (H(i, seed + 1) - 0.5f) * d * 0.05f), V(w * 0.95f, h / n * 0.86f, d * 0.95f), Color.Lerp(i % 3 == 0 ? Rust : Steel, Iron, H(i, 5) * 0.4f), 0.008f);
                    break;
                }
                case "rack":
                {
                    int n = Mathf.Clamp(Mathf.RoundToInt(h / 1.15f), 2, 6);
                    m.Box(V(0, h * 0.5f, d * 0.46f), V(w * 0.98f, h, d * 0.06f), dark, 0f);
                    foreach (float a in Two)
                        foreach (float b in Two)
                            m.Box(V(a * (w * 0.5f - e * 0.5f), h * 0.5f, b * (d * 0.5f - e * 0.5f)), V(e, h, e), paint, 0f);
                    for (int i = 0; i <= n; i++)
                        m.Box(V(0, Mathf.Clamp(h * i / n, e * 0.5f, h - e * 0.5f), 0), V(w, e, d), paint, 0.005f);
                    for (int i = 0; i < n; i++)
                    {
                        int c = Mathf.Max(2, Mathf.RoundToInt(w / 0.75f));
                        float y0 = h * i / n + (i == 0 ? e : e * 0.5f), room = h / n - e;
                        for (int j = 0; j < c; j++)
                        {
                            float g = H(i * 7 + j, seed + 3), x = -w * 0.5f + e + (w - e * 2) * (j + 0.5f) / c, bw = (w - e * 2) / c * 0.84f, bh = room * Mathf.Lerp(0.45f, 0.85f, H(j, i + seed));
                            if (g < 0.12f)
                                continue;
                            if (g < 0.6f)   // (a bin with its label)
                            {
                                m.Box(V(x, y0 + bh * 0.5f, -d * 0.02f), V(bw, bh, d * 0.84f), g < 0.3f ? hall.Second : g < 0.45f ? Red * 0.8f : Steel, 0.01f);
                                m.Box(V(x, y0 + bh * 0.6f, -d * 0.445f), V(bw * 0.5f, bh * 0.25f, 0.012f), White * 0.8f, 0f);
                            }
                            else if (g < 0.8f)
                                m.Turn(V(x, y0, -d * 0.05f), new[] { (bw * 0.42f, 0f, Copper), (bw * 0.42f, bh, Copper), (bw * 0.2f, bh, Black), (0f, bh, Black) }, 9);
                            else
                                for (int q = 0; q < 3; q++)
                                    m.Box(V(x, y0 + (q + 0.5f) * bh * 0.3f, -d * 0.03f), V(bw * (1f - q * 0.14f), bh * 0.27f, d * 0.7f), Bright * 0.8f, 0.01f);
                        }
                    }
                    break;
                }
                case "locker":
                {
                    m.Box(V(0, h * 0.5f, 0), V(w, h, d), paint, e * 0.4f);
                    int c = Mathf.Max(1, Mathf.RoundToInt(w / Mathf.Max(h * 0.45f, 0.9f))), r = Mathf.Max(1, Mathf.RoundToInt(h / Mathf.Max(w * 1.1f, 1.3f)));
                    if (w > h * 1.2f)
                        r = 3;   // (low and wide: drawers)
                    for (int i = 0; i < c; i++)
                        for (int j = 0; j < r; j++)
                        {
                            float dw = w * 0.94f / c, dh = h * 0.9f / r, x = -w * 0.47f + dw * (i + 0.5f), y = h * 0.06f + dh * (j + 0.5f), f = -d * 0.5f;
                            m.Box(V(x, y, f), V(dw * 0.94f, dh * 0.94f, 0.05f), Color.Lerp(paint, Color.white, 0.07f), 0.012f);
                            m.Box(V(x + (w > h * 1.2f ? 0f : dw * 0.36f), y, f - 0.06f), w > h * 1.2f ? V(dw * 0.34f, 0.05f, 0.05f) : V(0.05f, dh * 0.2f, 0.05f), Bright, 0.01f);
                            if (dh > 1.2f)
                                for (int q = 0; q < 4; q++)
                                    m.Box(V(x - dw * 0.05f, y + dh * (0.3f + q * 0.035f), f - 0.03f), V(dw * 0.5f, dh * 0.012f, 0.012f), Black, 0f);
                        }
                    m.Box(V(0, h * 0.02f, 0), V(w * 1.0f, h * 0.04f, d), Iron, 0f);
                    break;
                }
                case "seat":   // cracked leather, brass nails
                {
                    float arm = Mathf.Min(w * 0.17f, 0.5f), back = d * 0.28f, sh = h * 0.5f;
                    m.Box(V(0, sh * 0.5f + h * 0.03f, 0), V(w * 0.96f, sh * 0.94f, d * 0.94f), Leather * 0.7f, h * 0.05f);
                    m.Box(V(0, h * 0.56f, d * 0.5f - back * 0.5f), V(w, h * 0.88f, back), Leather, h * 0.09f);
                    int n = Mathf.Max(1, Mathf.RoundToInt((w - arm * 2) / 1.6f));
                    for (int i = 0; i < n; i++)
                        m.Box(V(-w * 0.5f + arm + (w - arm * 2) * (i + 0.5f) / n, sh + h * 0.05f, -back * 0.45f), V((w - arm * 2) / n * 0.97f, h * 0.16f, d - back), Leather * 1.35f, h * 0.055f);
                    foreach (float a in Two)
                    {
                        m.Box(V(a * (w * 0.5f - arm * 0.5f), h * 0.36f, 0), V(arm, h * 0.68f, d), Leather, h * 0.08f);
                        for (int i = 0; i < 6; i++)
                            m.Box(V(a * (w * 0.5f - arm * 0.5f), h * (0.12f + i * 0.09f), -d * 0.5f), V(0.05f, 0.05f, 0.03f), Brass, 0.01f);
                    }
                    break;
                }
                case "flask":   // a casting mould: an iron box of black sand, the metal set in it still warm
                    m.Box(V(0, h * 0.44f, 0), V(w * 0.94f, h * 0.88f, d * 0.94f), Iron * 1.3f, 0.02f);
                    foreach (float a in Two)
                    {
                        m.Box(V(a * (w * 0.5f - 0.07f), h * 0.5f, 0), V(0.14f, h, d), paint, 0.02f);
                        m.Box(V(0, h * 0.5f, a * (d * 0.5f - 0.07f)), V(w, h, 0.14f), paint, 0.02f);
                        foreach (float b in Two)
                            m.Box(V(a * w * 0.5f, h * 0.55f, b * d * 0.3f), V(0.16f, h * 0.2f, 0.3f), Steel, 0.03f);
                    }
                    m.Box(V(0, h * 0.93f, 0), V(w * 0.9f, h * 0.1f, d * 0.9f), Black * 1.6f, 0f);
                    lit.Box(V(0, h * 0.982f, 0), V(w * 0.1f, 0.012f, d * 0.6f), Ember * 0.45f, 0f);
                    lit.Box(V(0, h * 0.982f, d * 0.12f), V(w * 0.5f, 0.012f, d * 0.05f), Ember * 0.45f, 0f);
                    break;
                case "bench":
                {
                    float top = Mathf.Min(0.24f, h * 0.14f), leg = Mathf.Clamp(Mathf.Min(w, d) * 0.12f, 0.08f, 0.3f);
                    m.Box(V(0, h - top * 0.5f, 0), V(w, top, d), hall.Second, 0.02f);
                    m.Box(V(0, h - top * 1.2f, 0), V(w * 0.96f, top * 0.5f, d * 0.96f), Iron, 0f);
                    foreach (float a in Two)
                        foreach (float b in Two)
                            m.Box(V(a * (w * 0.5f - leg * 0.7f), (h - top) * 0.5f, b * (d * 0.5f - leg * 0.7f)), V(leg, h - top, leg), paint, 0.015f);
                    m.Box(V(0, h * 0.2f, 0), V(w * 0.94f, 0.08f, d * 0.9f), paint, 0.01f);
                    // (under it no room to hide: crates of castings)
                    m.Box(V(-w * 0.2f, h * 0.2f + h * 0.25f, d * 0.05f), V(w * 0.36f, h * 0.46f, d * 0.74f), Wood, 0.02f);
                    m.Box(V(w * 0.22f, h * 0.2f + h * 0.19f, d * 0.05f), V(w * 0.38f, h * 0.36f, d * 0.7f), Rust, 0.03f);
                    m.Box(V(0, h * 0.5f, d * 0.44f), V(w * 0.92f, h * 0.8f, 0.05f), dark, 0f);
                    break;
                }
                case "anvil":
                {
                    m.Turn(Vector3.zero, new[] { (Mathf.Min(w, d) * 0.49f, 0f, Wood * 0.8f), (Mathf.Min(w, d) * 0.45f, h * 0.45f, Wood), (0f, h * 0.45f, Wood * 1.3f) }, 12);
                    m.Turn(V(0, h * 0.1f, 0), new[] { (Mathf.Min(w, d) * 0.495f, 0f, Iron), (Mathf.Min(w, d) * 0.495f, h * 0.06f, Iron) }, 12);
                    m.Box(V(0, h * 0.52f, 0), V(w * 0.62f, h * 0.14f, d * 0.6f), Iron * 1.6f, 0.03f);
                    m.Box(V(0, h * 0.67f, 0), V(w * 0.36f, h * 0.2f, d * 0.36f), Iron * 1.6f, 0.02f);
                    m.Box(V(0, h * 0.88f, 0), V(w * 0.98f, h * 0.24f, d * 0.8f), Steel, 0.04f);
                    break;
                }
                case "gauge":
                {
                    m.Box(V(0, h * 0.4f, 0), V(w * 0.8f, h * 0.8f, d * 0.8f), paint, e * 0.4f);
                    m.Box(V(0, h * 0.03f, 0), V(w, h * 0.06f, d), Iron, 0.02f);
                    m.Box(V(0, h * 0.88f, 0), V(w, h * 0.24f, d * 0.9f), dark, e * 0.6f);
                    float r = Mathf.Min(w, h * 0.24f) * 0.42f;
                    Round(m, V(0, h * 0.88f, -d * 0.45f), r, 0.06f, Brass, 16);
                    Round(m, V(0, h * 0.88f, -d * 0.45f - 0.03f), r * 0.86f, 0.05f, White, 16);
                    m.Box(V(r * 0.2f, h * 0.88f + r * 0.25f, -d * 0.45f - 0.09f), V(r * 0.1f, r * 0.8f, 0.02f), Red, 0f, Quaternion.Euler(0, 0, 40f));
                    foreach (float a in Two)
                        m.Bar(V(a * w * 0.22f, h * 0.08f, -d * 0.42f), V(a * w * 0.22f, h * 0.76f, -d * 0.42f), w * 0.08f, Copper);
                    break;
                }
                case "toolbox":
                    m.Box(V(0, h * 0.42f, 0), V(w * 0.98f, h * 0.84f, d * 0.94f), Red, e);
                    m.Box(V(0, h * 0.62f, 0), V(w, h * 0.06f, d), Steel, 0.004f);
                    m.Bar(V(0, h * 0.95f, -d * 0.3f), V(0, h * 0.95f, d * 0.3f), h * 0.1f, Iron);
                    break;
                case "gear":
                {
                    float r = Mathf.Min(w, d) * 0.42f;
                    int up = Mathf.Max(1, Mathf.RoundToInt(h / (r * 0.9f)));
                    for (int i = 0; i < up; i++)
                    {
                        float q = r * (1f - i * 0.16f), y = h * i / up, t = h / up;
                        m.Turn(V(0, y, 0), new[] { (q * 0.84f, 0f, Steel * 0.7f), (q * 0.9f, t * 0.1f, Steel), (q * 0.9f, t * 0.9f, Steel), (q * 0.8f, t, Bright * 0.8f), (q * 0.3f, t, Steel * 0.8f), (0f, t, Black) }, 16);
                        for (int k = 0; k < 10; k++)
                        {
                            var rot = Quaternion.Euler(0, k * 36f + i * 18f, 0);
                            m.Box(V(0, y + t * 0.5f, 0) + rot * V(0, 0, q), V(q * 0.26f, t * 0.8f, q * 0.3f), Steel, 0.01f, rot);
                        }
                    }
                    break;
                }
                case "pipes":
                {
                    float r = Mathf.Min(w, d) * 0.5f;
                    m.Turn(Vector3.zero, new[] { (r, 0f, Iron), (r, h * 0.04f, Iron), (r * 0.3f, h * 0.06f, Iron) }, 12);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 1.57f + 0.4f, l = h * Mathf.Lerp(0.72f, 1f, H(i, seed));
                        m.Turn(V(Mathf.Cos(a) * r * 0.36f, h * 0.03f, Mathf.Sin(a) * r * 0.36f), new[] { (r * 0.24f, 0f, i % 2 == 0 ? Copper : Steel), (r * 0.24f, l - h * 0.03f, i % 2 == 0 ? Copper : Steel), (r * 0.15f, l - h * 0.03f, Black), (0f, l - h * 0.08f, Black) }, 9);
                    }
                    break;
                }
                case "panel":
                    m.Box(V(0, h * 0.5f, 0), V(w, h, d), Iron * 1.6f, e);
                    for (int i = 0; i < 2; i++)
                        Round(m, V((i - 0.5f) * w * 0.42f, h * 0.62f, -d * 0.5f), Mathf.Min(w * 0.17f, h * 0.26f), 0.04f, White, 12);
                    for (int i = 0; i < 5; i++)
                        m.Box(V((i - 2) * w * 0.16f, h * 0.2f, -d * 0.5f), V(w * 0.08f, h * 0.12f, 0.05f), i % 2 == 0 ? Red : Brass, 0.008f);
                    break;
                case "cone":
                    m.Box(V(0, h * 0.03f, 0), V(w, h * 0.06f, d), Black, 0.01f);
                    m.Turn(Vector3.zero, new[] { (w * 0.38f, h * 0.06f, Hazard), (w * 0.27f, h * 0.35f, Hazard), (w * 0.27f, h * 0.35f, White), (w * 0.18f, h * 0.6f, White), (w * 0.18f, h * 0.6f, Hazard), (w * 0.06f, h, Hazard), (0f, h, Hazard) }, 12);
                    break;
                default:   // a crate: planks, corner irons
                {
                    var c = seed % 3 == 0 ? hall.Paint : Wood;
                    m.Box(V(0, h * 0.5f, 0), V(w * 0.96f, h * 0.97f, d * 0.96f), c * 0.6f, 0f);
                    int n = Mathf.Clamp(Mathf.RoundToInt(h / 0.42f), 2, 7);
                    for (int i = 0; i < n; i++)
                    {
                        float y = h * (i + 0.5f) / n;
                        m.Box(V(0, y, 0), V(w * 0.985f, h / n * 0.88f, d * 0.985f), Color.Lerp(c, c * 0.72f, H(i, seed)), 0.008f);
                    }
                    int tn = Mathf.Clamp(Mathf.RoundToInt(w / 0.45f), 2, 8);
                    for (int i = 0; i < tn; i++)
                        m.Box(V(-w * 0.48f + w * 0.96f * (i + 0.5f) / tn, h * 0.985f, 0), V(w * 0.96f / tn * 0.9f, h * 0.03f, d * 0.97f), Color.Lerp(c * 1.15f, c * 0.8f, H(i, seed + 4)), 0f);
                    foreach (float a in Two)
                        foreach (float b in Two)
                            m.Box(V(a * (w * 0.5f - e), h * 0.5f, b * (d * 0.5f - e)), V(e * 2f, h, e * 2f), Iron * 1.5f, 0.006f);
                    break;
                }
            }
        }

        /// <summary>A platform that hangs or juts out: steel, its rim striped, so that one sees at once where one can stand.</summary>
        static void Deck(SetMesh m, float w, float h, float d, bool round, bool open = false)
        {
            float t = Mathf.Min(h, 0.16f), y = h - t * 0.5f;
            if (round)
            {
                float r = Mathf.Min(w, d) * 0.5f;
                m.Turn(V(0, h - t, 0), new[] { (0f, 0f, Iron), (r * 0.96f, 0f, Iron) }, 16);
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f, b = a + Mathf.PI / 8f;
                    Vector3 P(float q, float yy, float g) => V(Mathf.Cos(g) * q, yy, Mathf.Sin(g) * q);
                    m.Quad(P(r, h - t, a), P(r, h - t, b), P(r, h, b), P(r, h, a), P(1, 0, (a + b) * 0.5f), i % 2 == 0 ? Hazard : Black);
                    m.Quad(P(r * 0.88f, h, a), P(r * 0.88f, h, b), P(r, h, b), P(r, h, a), Vector3.up, i % 2 == 0 ? Hazard : Black);
                    m.Quad(P(0f, h, a), P(r * 0.88f, h, a), P(r * 0.88f, h, b), P(0f, h, b), Vector3.up, Steel * (i % 2 == 0 ? 0.9f : 0.8f));
                }
                return;
            }
            m.Box(V(0, y, 0), V(w * 0.97f, t * 0.9f, d * 0.94f), open ? Iron : Steel * 0.85f, 0.005f);
            if (open)
                for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(w / 0.22f), 3, 24); i++)
                    m.Box(V(-w * 0.47f + w * 0.94f * (i + 0.5f) / Mathf.Clamp(Mathf.RoundToInt(w / 0.22f), 3, 24), h - 0.02f, 0), V(0.07f, 0.045f, d * 0.94f), Steel, 0f);
            int n = Mathf.Max(3, Mathf.RoundToInt(w / 0.3f)), q2 = Mathf.Max(1, Mathf.RoundToInt(d / 0.3f));
            foreach (float a in Two)
            {
                for (int i = 0; i < n; i++)
                    m.Box(V(-w * 0.5f + w * (i + 0.5f) / n, y, a * (d * 0.5f - 0.03f)), V(w / n, t, 0.06f), i % 2 == 0 ? Hazard : Black, 0f);
                for (int i = 0; i < q2; i++)
                    m.Box(V(a * (w * 0.5f - 0.03f), y, -d * 0.5f + d * (i + 0.5f) / q2), V(0.062f, t * 1.01f, d / q2), i % 2 == 0 ? Black : Hazard, 0f);
            }
        }

        /// <summary>A foundry lamp: an iron shade, a warm glass that burns evenly.</summary>
        static void Bell(SetMesh m, SetMesh lit, Hall hall, Vector3 at, float r, float h)
        {
            m.Turn(at, new[] { (r * 0.94f, h * 0.06f, Iron), (r, 0f, hall.Paint), (r * 0.9f, h * 0.35f, hall.Paint), (r * 0.42f, h * 0.7f, hall.Paint), (r * 0.26f, h * 0.76f, Iron), (r * 0.26f, h, Iron) }, 14);
            lit.Turn(at, new[] { (0f, h * 0.12f, LampGlass), (r * 0.7f, h * 0.12f, LampGlass), (r * 0.6f, h * 0.3f, LampGlass) }, 14);
        }

        /// <summary>A disc on a front: its axis along z, thick t, towards -z.</summary>
        static void Round(SetMesh m, Vector3 at, float r, float t, Color c, int sides)
        {
            var was = m.M;
            m.M = was * Matrix4x4.TRS(at, Quaternion.Euler(-90f, 0, 0), Vector3.one);
            m.Turn(Vector3.zero, new[] { (r, 0f, c * 0.7f), (r, t * 0.8f, c), (r * 0.93f, t, c), (0f, t, c) }, sides);
            m.M = was;
        }

        /// <summary>A wheel: its axis along x.</summary>
        static void Side(SetMesh m, Vector3 at, float r, float t, Color c, int sides)
        {
            var was = m.M;
            m.M = was * Matrix4x4.TRS(at, Quaternion.Euler(0, 0, 90f), Vector3.one);
            m.Turn(V(0, -t * 0.5f, 0), new[] { (0f, 0f, c * 0.6f), (r * 0.7f, 0f, c * 0.6f), (r, t * 0.1f, c), (r, t * 0.9f, c), (r * 0.7f, t, c * 0.6f), (0f, t, c * 0.6f) }, sides);
            m.M = was;
        }

        static void Rivets(SetMesh m, float w, float h, float d, Color c)
        {
            for (int i = 0; i < 5; i++)
                foreach (float y in new[] { 0.035f, 0.965f })
                    m.Box(V(-w * 0.42f + w * 0.21f * i, h * y, -d * 0.5f), V(0.05f, 0.05f, 0.035f), c, 0.01f);
        }

        // ------------------------------------------------------------------ what lies about loose (LavaRules.Kinds, by their names there)

        static string LooseKind(string name) => name switch
        {
            "Sofa" or "Loveseat" or "Bed" => "raft", "Bathtub" => "trough", "Coffee table" => "raft", "Armchair" or "Box" or "Crate" or "Side table" or "Laundry basket" => "crate",
            "Beanbag" or "Towels" => "sacks", "Fridge" => "switchgear", "TV cabinet" => "locker", "Bookcase" => "rack", "Floor lamp" => "lamp", "Kitchen table" => "bench", "Microwave" => "panel",
            "Trash can" or "Chair" => "drum", "Washer" => "furnace", "Tyre" => "coil", _ => "",
        };

        /// <summary>The loose things spawned since (Data "look": their name in the rules), drawn on their bodies.</summary>
        public static void Loose(SmuckoDome.Game.IGame g, HashSet<int> seen)
        {
            if (!Build.Draws)
                return;
            foreach (var kv in g.Entities)
                if (kv.Value is SmuckoDome.Game.Entities.PropBody p && p.Valid && seen.Add(kv.Key) && p.Data.TryGetValue("look", out var v) && v is string name && LooseKind(name) is { Length: > 0 } kind
                    && p.GetComponentInChildren<BoxCollider>() is BoxCollider bc)
                {
                    var size = SmuckoDome.Game.World.Dress.SizeOf(bc.gameObject);
                    SetMesh m = new SetMesh(), lit = new SetMesh();
                    m.M = lit.M = Matrix4x4.Translate(new Vector3(0, -size.y * 0.5f, 0));
                    var old = p.GetComponentsInChildren<MeshRenderer>();
                    Make(m, lit, Halls[Math.Abs(kv.Key) % 7], kind, size.x, size.y, size.z, kv.Key);
                    if (m.Done(p.transform, "look") == null)
                        continue;
                    lit.Done(p.transform, "look light", GlowMat(), false, true);
                    foreach (var r in old)
                        r.enabled = false;
                }
            if (seen.Count > 400)
                seen.RemoveWhere(id => !g.Entities.TryGetValue(id, out _));
        }

        // ------------------------------------------------------------------ the shell: walls, floors, hatches, light

        /// <summary>A plain box of the builders (BuildStatic's shell, LavaBuilder's slabs and roof) gets the hall's surface.</summary>
        public static void Skin(GameObject g, string what, int theme)
        {
            if (!Build.Draws || g == null || g.GetComponent<MeshRenderer>() is not MeshRenderer r)
                return;
            var h = Halls[Mathf.Clamp(theme, 0, 7)];
            bool wall = what == "wall";
            if (!SmuckoDome.Game.World.Dress.Skin(g, wall ? h.Wall : h.Floor, wall ? 1.5f : 1.2f, wall ? h.WallTint : h.FloorTint))
                r.sharedMaterial = Mats.Shared(wall ? h.Paint : h.Second);
        }

        /// <summary>A hatch's lid: a striped steel plate.</summary>
        public static void Lid(GameObject g)
        {
            if (Build.Draws && g != null && g.GetComponent<MeshRenderer>() is MeshRenderer r && !SmuckoDome.Game.World.Dress.Skin(g, "set/plate", 1.2f, new Color(1.5f, 0.95f, 0.25f)))
                r.sharedMaterial = Mats.Shared(Hazard * 0.7f);
        }

        /// <summary>The frame of a hall: columns, girders, a skirting, pipes, windows on the next hall's glow, and round every hatch in its
        /// ceiling a striped frame. Nothing thicker than what furniture leaves free (LavaRooms.WallGap) stands low on a wall.</summary>
        public static void Frame(Transform node, LavaBuild b, int k)
        {
            if (!Build.Draws)
                return;
            var h = Halls[Mathf.Clamp(b.Order[k], 0, 7)];
            SetMesh m = new SetMesh(), lit = new SetMesh();
            float hx = (float)LB.HX, hz = (float)LB.HZ, y0 = (float)LB.B(k), clear = (float)LB.Clear, top = y0 + clear;
            m.M = lit.M = Matrix4x4.identity;
            for (int side = 0; side < 4; side++)
            {
                bool ns = side < 2;
                float half = ns ? hx : hz, off = ns ? hz : hx;
                m.M = lit.M = Matrix4x4.Rotate(Quaternion.Euler(0, side == 0 ? 0f : side == 1 ? 180f : side == 2 ? 90f : 270f, 0));   // (the wall lies along x at z = +off, seen from -z)
                int n = ns ? 5 : 3;
                for (int i = 0; i <= n; i++)
                {
                    float x = -half + half * 2f * i / n;
                    x = Mathf.Clamp(x, -half + 0.16f, half - 0.16f);
                    m.Box(V(x, y0 + clear * 0.5f, off - 0.02f), V(0.34f, clear, 0.05f), h.Second, 0.01f);
                    m.Box(V(x, y0 + clear - 1.1f, off - 0.12f), V(0.22f, 2.2f, 0.24f), h.Second, 0.02f);
                    for (int q = 0; q < 9; q++)
                        foreach (float a in Two)
                            m.Box(V(x + a * 0.12f, y0 + 0.5f + q * 0.95f, off - 0.05f), V(0.055f, 0.055f, 0.03f), h.Second * 1.35f, 0.01f);
                }
                m.Box(V(0, y0 + 0.17f, off - 0.02f), V(half * 2f, 0.34f, 0.05f), Iron, 0f);
                m.Box(V(0, y0 + 0.39f, off - 0.02f), V(half * 2f, 0.07f, 0.045f), h.Paint, 0f);
                m.Box(V(0, top - 0.28f, off - 0.16f), V(half * 2f, 0.5f, 0.3f), Iron * 1.5f, 0.02f);
                // pipes under the ceiling, and long windows on a glowing hall next door
                for (int q = 0; q < 2; q++)
                    m.Bar(V(-half + 0.1f, top - 0.75f - q * 0.26f, off - 0.13f), V(half - 0.1f, top - 0.75f - q * 0.26f, off - 0.13f), 0.17f, q == 0 ? Copper : Steel, 0.04f);
                for (int i = 0; i < n; i++)
                {
                    if ((i + side + k) % 2 != 0)
                        continue;
                    float x = -half + half * 2f * (i + 0.5f) / n, ww = half * 2f / n * 0.62f;
                    lit.Box(V(x, y0 + 6.1f, off - 0.012f), V(ww, 1.25f, 0.02f), Color.Lerp(new Color(0.75f, 0.30f, 0.07f), h.Lamp * 0.45f, 0.25f) * 0.8f, 0f);
                    for (int q = 0; q <= 5; q++)
                        m.Box(V(x - ww * 0.5f + ww * q / 5f, y0 + 6.1f, off - 0.035f), V(q % 5 == 0 ? 0.12f : 0.06f, 1.35f, 0.05f), Iron, 0f);
                    foreach (float a in new[] { -0.66f, 0f, 0.66f })
                        m.Box(V(x, y0 + 6.1f + a, off - 0.035f), V(ww + 0.1f, a == 0f ? 0.05f : 0.12f, 0.055f), Iron, 0f);
                }
            }
            m.M = lit.M = Matrix4x4.identity;
            var holes = b.Holes[k];
            bool Free(float x0, float x1, float z0, float z1)
            {
                foreach (var q in holes)
                    if (x1 > q[0] - q[2] * 0.5 - 0.35 && x0 < q[0] + q[2] * 0.5 + 0.35 && z1 > q[1] - q[3] * 0.5 - 0.35 && z0 < q[1] + q[3] * 0.5 + 0.35)
                        return false;
                return true;
            }
            for (int i = 0; i < 6; i++)   // girders across (cut where a hatch is)
            {
                float x = -hx + (i + 0.5f) * hx / 3f;
                const int N = 10;
                for (int j = 0; j < N; j++)
                {
                    float z0 = -hz + hz * 2f * j / N, z1 = z0 + hz * 2f / N;
                    if (!Free(x - 0.2f, x + 0.2f, -z1, -z0))
                        continue;
                    m.Box(V(x, top - 0.13f, (z0 + z1) * 0.5f), V(0.09f, 0.26f, z1 - z0), h.Second * 0.8f, 0f);
                    m.Box(V(x, top - 0.27f, (z0 + z1) * 0.5f), V(0.34f, 0.05f, z1 - z0), h.Second, 0f);
                }
            }
            foreach (var q in holes)   // the way out: a striped frame round it, below and above
            {
                float cx = (float)q[0], cz = -(float)q[1], w = (float)q[2], d = (float)q[3];
                foreach (float y in new[] { top - 0.03f, top + (float)LB.Slab + 0.012f })
                    foreach (float a in Two)
                    {
                        int n = Mathf.Max(3, Mathf.RoundToInt(w / 0.26f)), n2 = Mathf.Max(3, Mathf.RoundToInt(d / 0.26f));
                        float th = y < top ? 0.06f : 0.02f;
                        for (int i = 0; i < n; i++)
                            m.Box(V(cx - w * 0.5f + w * (i + 0.5f) / n, y, cz + a * (d * 0.5f + 0.09f)), V(w / n, th, 0.18f), i % 2 == 0 ? Hazard : Black, 0f);
                        for (int i = 0; i < n2; i++)
                            m.Box(V(cx + a * (w * 0.5f + 0.09f), y, cz - d * 0.5f + d * (i + 0.5f) / n2), V(0.18f, th, d / n2), i % 2 == 0 ? Black : Hazard, 0f);
                    }
            }
            m.Done(node, "frame " + k, null, false);
            lit.Done(node, "windows " + k, GlowMat(), false, true);
        }

        /// <summary>The hall's lamps: three real ones, burning evenly.</summary>
        public static void Lights(Transform node, LavaBuild b, int k)
        {
            if (!Build.Draws)
                return;
            var h = Halls[Mathf.Clamp(b.Order[k], 0, 7)];
            var g = new GameObject("lights").transform;
            g.SetParent(node, false);
            if (k == LB.NF)   // (the roof: four yard lamps on its corners, outside of where one can go)
            {
                SetMesh m = new SetMesh(), glass = new SetMesh();
                foreach (float x in Two)
                    foreach (float z in Two)
                    {
                        Vector3 foot = V(x * (LB.HX + 0.15), LB.RoofY, z * (LB.HZ + 0.15)), top = foot + V(0, 4.6, 0), head = top + V(-x * 0.7, 0.1, -z * 0.7);
                        m.M = glass.M = Matrix4x4.identity;
                        m.Bar(foot, top, 0.12f, Iron * 1.5f, 0.02f);
                        m.Bar(top, head, 0.09f, Iron * 1.5f, 0.01f);
                        Bell(m, glass, h, head - V(0, 0.45, 0), 0.38f, 0.45f);
                        var l = new GameObject("lamp").AddComponent<Light>();
                        l.transform.SetParent(g, false);
                        l.transform.localPosition = head - V(0, 0.6, 0);
                        l.type = LightType.Point;
                        l.color = h.Lamp;
                        l.range = 14f;
                        l.intensity = 22f;
                        l.shadows = LightShadows.None;
                    }
                m.Done(node, "yard lamps");
                glass.Done(node, "yard lamps' glass", GlowMat(), false, true);
                return;
            }
            foreach (float x in new[] { -7f, 0f, 7f })
            {
                var l = new GameObject("lamp").AddComponent<Light>();
                l.transform.SetParent(g, false);
                l.transform.localPosition = V(x, LB.B(k) + 6.6, 0);
                l.type = LightType.Point;
                l.color = h.Lamp;
                l.range = 17f;
                l.intensity = 27f;
                l.shadows = LightShadows.None;
            }
        }
    }
}

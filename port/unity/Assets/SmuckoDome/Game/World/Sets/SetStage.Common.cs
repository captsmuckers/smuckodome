using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>What most games have in common: a green lawn, white fences round it, trees, wooden things, grey pads, the neighbours' lawn. A set
    /// says with what each of them is drawn (<see cref="Style"/>); what is special to one game its own row does first.</summary>
    public sealed partial class SetStage
    {
        public sealed class Style
        {
            public string Ground = "set/dirt";
            public float Tile = 4f;
            public Color Tint = Color.white;
            /// <summary>A fence (long, thin, upright, pale).</summary>
            public Action<SetStage, Box>? Wall;
            /// <summary>Something green standing about (a hedge, a tree's crown).</summary>
            public Action<SetStage, Box>? Green;
            /// <summary>Wooden things (tables, porches): a surface and its tint; null: their plain colour, darker.</summary>
            public string? Wood = "set/planks";
            public Color WoodTint = new Color(1.5f, 1.4f, 1.3f);
        }

        static readonly Color Lawn = new Color(0.36f, 0.62f, 0.28f), FarLawn = new Color(0.33f, 0.55f, 0.3f);
        /// <summary>Boxes a game's row has seen to already.</summary>
        public readonly HashSet<Box> Taken = new HashSet<Box>();

        public void Common(Style st)
        {
            foreach (var b in Boxes)
            {
                if (Taken.Contains(b) || !b.R.enabled || b.Color.a < 0.9f)
                    continue;
                Color.RGBToHSV(b.Color, out float h, out float sat, out float v);
                float lo = Mathf.Min(b.Size.x, b.Size.z), hi = Mathf.Max(b.Size.x, b.Size.z);
                bool flat = b.Size.y <= 1.1f && lo > 1.4f && b.Size.y < lo * 0.5f, green = h > 0.2f && h < 0.45f && sat > 0.3f;
                bool cube = b.Name != "cyl" && b.Go.GetComponent<MeshFilter>().sharedMesh is Mesh m && !m.name.StartsWith("Cylinder", StringComparison.Ordinal);
                if (b.Is(FarLawn) && flat)
                    Hide(b);
                else if (flat && green)
                {
                    // (a lawn tinted toward a team, or in stripes: the ground, tinted the same way)
                    var k = new Color(Mathf.Clamp(b.Color.r / Lawn.r, 0.6f, 1.7f), Mathf.Clamp(b.Color.g / Lawn.g, 0.6f, 1.7f), Mathf.Clamp(b.Color.b / Lawn.b, 0.6f, 1.7f));
                    Skin(b, st.Ground, st.Tile, new Color(st.Tint.r * k.r, st.Tint.g * k.g, st.Tint.b * k.b));
                }
                else if (cube && lo < 0.35f && hi > 1.2f && b.Size.y > 0.7f && b.Size.y < 1.8f && sat < 0.25f && v > 0.55f)
                    (st.Wall ?? ((s, x) => Skin(x, "set/concrete", 3f, new Color(1.3f, 1.3f, 1.25f))))(this, b);
                else if (green && b.Size.y > 0.8f)
                {
                    if (st.Green != null)
                        st.Green(this, b);
                    else
                        Hide(b);
                }
                else if (h > 0.03f && h < 0.12f && sat > 0.35f && v < 0.75f && Mathf.Max(hi, b.Size.y) > 0.5f)
                {
                    if (st.Wood != null && cube)
                        Skin(b, st.Wood, 1.6f, st.WoodTint);
                    else
                        Paint(b, new Color(b.Color.r * 0.5f, b.Color.g * 0.45f, b.Color.b * 0.42f));
                }
                else if (flat && sat < 0.2f && v > 0.35f)
                    Skin(b, "set/concrete", 3f, new Color(v * 1.9f, v * 1.88f, v * 1.8f));
                else if (flat && sat < 0.25f)
                    Skin(b, "set/asphalt", 3f, new Color(0.5f, 0.5f, 0.53f));
            }
        }

        /// <summary>The box's frame with its long side along x, its foot at zero: for a wall made of other pieces.</summary>
        public (float Long, float High, float Thick) Along(Box b)
        {
            bool x = b.Size.x >= b.Size.z;
            Solid.M = Matrix4x4.TRS(b.Foot, b.Rot * Quaternion.Euler(0, x ? 0f : 90f, 0), Vector3.one);
            return (x ? b.Size.x : b.Size.z, b.Size.y, x ? b.Size.z : b.Size.x);
        }

        /// <summary>Places round a field hx by hz (half sizes, middle at c), about `step` metres apart, each looking inward.</summary>
        public void Ring(Vector3 c, float hx, float hz, float step, Action<Vector3, float, int> put)
        {
            int k = 0;
            for (int side = 0; side < 4; side++)
            {
                bool ns = side < 2;
                float half = ns ? hx : hz, s = side % 2 == 0 ? 1f : -1f;
                int n = Mathf.Max(1, Mathf.RoundToInt(half * 2f / step));
                for (int i = 0; i < n; i++)
                {
                    float a = -half + (i + 0.5f) * half * 2f / n;
                    put(c + (ns ? new Vector3(a, 0, s * hz) : new Vector3(s * hx, 0, a)), ns ? (s > 0 ? 180f : 0f) : (s > 0 ? 270f : 90f), k++);
                }
            }
        }

        /// <summary>A sign or board of the old place ("YARD SALE", "NO RUNNING"): gone with it.</summary>
        public void NoBoards(params string[] texts)
        {
            foreach (Transform t in Mode)
                foreach (var x in texts)
                    if (t.name == "board: " + x)
                        t.gameObject.SetActive(false);
        }
    }
}

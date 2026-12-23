using System;
using SmuckoDome.Modes.Kart.Tracks;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// When the flag over a track that's being built is pulled apart: once the track is ready, but never before it has been seen
    /// (a very short load is one movement too, not a flicker), and by <see cref="Before"/> s before the green at the latest, ready or
    /// not. It only looks at the clock; the grid and the green don't know about it.
    /// </summary>
    public sealed class KartCurtain
    {
        /// <summary>Seconds: it hangs at least this long; it's pulled apart in this; open this long before the green; for whoever comes
        /// into a race that's on, it hangs at most this long.</summary>
        public const float Hang = 0.5f, Pull = 0.55f, Before = 1f, Late = 2.5f;
        /// <summary>Frames it waits after the track is ready (the first ones with everything in them are slow).</summary>
        public const int Settle = 3;
        /// <summary>A slow frame moves it this much at most (s), unless the race won't wait: then real time counts, however few frames there are.</summary>
        const float Longest = 0.04f;

        int _ready;
        float _waited;
        /// <summary>Seconds it has hung, and been pulled.</summary>
        public float Hung { get; private set; }
        public float Pulled { get; private set; }
        public bool Pulling { get; private set; }
        /// <summary>Out of the picture for good.</summary>
        public bool Gone { get; private set; }
        /// <summary>How far apart it is, 0 (shut) to 1 (off the screen): slowly at first, then in one sweep.</summary>
        public float Open
        {
            get
            {
                float u = Mathf.Clamp01(Pulled / Pull);
                return Mathf.Lerp(u * u * u, u * u * (3f - 2f * u), 0.65f);
            }
        }

        /// <summary>A drawn frame: dt s since the last; is the track ready; seconds to the green (null: not told yet); is the race on.</summary>
        public void Step(float dt, bool ready, double? toGreen, bool racing)
        {
            if (Gone)
                return;
            _ready = ready ? _ready + 1 : 0;
            float d = Mathf.Min(dt, Longest);
            if (!Pulling)
            {
                Hung += d;
                _waited += dt;
                bool soon = racing ? _waited >= Late : toGreen is double g && g <= Before + Pull;
                Pulling = soon || _ready >= Settle && Hung >= Hang;
                if (!soon)
                    return;
                d = 0f;
            }
            Pulled += racing ? Mathf.Min(dt, Pull * 0.5f) : d;   // (in two frames at the least: it's seen to go)
            if (!racing && toGreen is double left)
                Pulled = Mathf.Max(Pulled, Before + Pull - (float)left);
            Gone = Pulled >= Pull;
        }

        /// <summary>No flag at all (pictures and films of the track).</summary>
        public void Drop() => Gone = true;
    }

    /// <summary>
    /// The flag itself, over the whole screen whatever its shape: a chequered cloth down the middle, rippling softly, a band of the
    /// track's trim down both sides, the track's own color from there to the edges, its crest in the middle. No words.
    /// (the owner, 2026-12-22, of three drafts: "I like the flag")
    /// </summary>
    public sealed class KartFlag : VisualElement
    {
        // everything in heights of the screen
        const float Cell = 0.09f, Trim = 0.025f, Lean = 0.35f, Crest = 0.42f;
        const int Cells = 3, Fine = 3;
        /// <summary>Steps down every long edge (the same for all: what bends together leaves no gap).</summary>
        const int Down = 36;
        static readonly Color Ink = KartArt.Ink, Paper = KartArt.Paper;

        readonly Color _field, _trim;
        readonly VisualElement _crest = new VisualElement { name = "crest", pickingMode = PickingMode.Ignore };
        Texture2D? _pic;
        readonly string _name;
        float _open, _t, _pop;

        public KartFlag(string track, Color field, Color trim)
        {
            name = "kart flag";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0;
            style.overflow = Overflow.Hidden;
            (_field, _trim) = (field, trim);
            _name = KartArt.CrestName(track);
            KartArt.BigCrest(track, field, trim);
            _crest.style.position = Position.Absolute;
            _crest.style.left = _crest.style.top = Length.Percent(50);
            _crest.style.scale = new Scale(Vector3.zero);
            Add(_crest);
            generateVisualContent += Paint;
        }

        /// <summary>(tests) how far apart, how big the crest is.</summary>
        public (float Open, float Crest) Shown => (_open, _pop);

        public void Set(float open, bool pulling, float dt)
        {
            _open = open;
            _t += Mathf.Min(dt, 0.05f);
            // the crest: there with a little jump once it's painted, gone as the cloth is pulled
            if (_pic == null && Pics.Dry(_name) is { } pic)
            {
                _pic = pic;
                _crest.style.backgroundImage = pic;
            }
            _pop = Mathf.MoveTowards(_pop, _pic != null && !pulling ? 1f : 0f, Mathf.Min(dt, 0.05f) * (pulling ? 6f : 5f));
            float size = resolvedStyle.height * Crest, s = _pop * (1f + 0.55f * Mathf.Sin(_pop * Mathf.PI) * (pulling ? 0.4f : 1f));
            if (size > 0f)
            {
                _crest.style.width = _crest.style.height = size;
                _crest.style.marginLeft = _crest.style.marginTop = -size * 0.5f;
            }
            _crest.style.scale = new Scale(new Vector3(s, s, 1f));
            _crest.style.rotate = new Rotate(3f * Mathf.Sin(_t * 1.7f) - (pulling ? 25f * (1f - _pop) : 0f));
            MarkDirtyRepaint();
        }

        /// <summary>How the cloth hangs out of line at height v now.</summary>
        float Wave(float v) => 0.006f * Mathf.Sin(v * 6.5f + _t * 2.3f) + 0.003f * Mathf.Sin(v * 14f - _t * 3.1f);

        void Paint(MeshGenerationContext ctx)
        {
            float h = contentRect.height, w = contentRect.width;
            if (h < 1f || w < 1f)
                return;
            float half = w / h * 0.5f, cloth = Cells * Cell, far = half + Lean * 0.5f + 0.05f;
            // (all of it is off the screen at 1; the cloth gathers a little on the way)
            float gone = _open * (far + 0.02f), gather = 1f - 0.3f * Mathf.Clamp01(_open * 1.6f), px = 1.6f / h;
            int down = Mathf.CeilToInt(1f / Cell);
            foreach (float side in Sides)
            {
                // x: how far from the seam, y: down from the top; both in screen heights
                Vector3 At(float x, float y)
                {
                    float hang = Wave(y) * (1f + 5f * _open * Mathf.Clamp01(1f - x / 0.5f)), sx = half + (0.5f - y) * Lean + side * (gone + x) + hang;
                    return new Vector3(sx * h, y * h, Vertex.nearZ);
                }
                Color Field(float x, float y)
                {
                    float r = Mathf.Sqrt((x + gone) * (x + gone) + (y - 0.5f) * (y - 0.5f)), k = 0.34f + 0.5f * Mathf.Clamp01(1f - r * 0.55f);
                    return new Color(_field.r * k, _field.g * k, _field.b * k);
                }
                float Fold(float x, float y) => 0.86f + 0.14f * Mathf.Sin(x * 26f + y * 3f - _t * 1.9f * side);
                // the field, from the band to the screen's edge
                float edge = cloth * gather, out0 = edge + Trim, wide = Mathf.Max(0.05f, far - gone - out0);
                Sheet(ctx, side, 8, Down, (u, v) => At(out0 + wide * u, v), (u, v) => Field(out0 + wide * u, v));
                // the cloth, cell by cell (each its own corners: the colors don't run)
                for (int r = 0; r < down; r++)
                    for (int c = 0; c < Cells; c++)
                    {
                        float x0 = c * Cell * gather, x1 = (c + 1) * Cell * gather, y0 = r * Cell, y1 = Mathf.Min(1.001f, (r + 1) * Cell);
                        // (one chequer right across the seam)
                        var col = ((side > 0f ? c : -c - 1) + r & 1) == 0 ? Paper : Ink;
                        Sheet(ctx, side, Fine, Fine, (u, v) => At(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v)), (u, v) =>
                        {
                            float k = Fold(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v));
                            return new Color(col.r * k, col.g * k, col.b * k);
                        });
                    }
                Sheet(ctx, side, 1, Down, (u, v) => At(edge + Trim * u, v), (_, v) => _trim * (0.9f + 0.1f * Fold(edge, v)));
                // soft edges: the free one, the band's two
                if (_open > 0f)
                    Sheet(ctx, side, 1, Down, (u, v) => At(-px + px * u, v), (u, v) => new Color(0.4f, 0.4f, 0.42f, u));
                Sheet(ctx, side, 1, Down, (u, v) => At(edge - px + px * u, v), (u, _) => new Color(_trim.r, _trim.g, _trim.b, u));
                Sheet(ctx, side, 1, Down, (u, v) => At(out0 + px * u, v), (u, _) => new Color(_trim.r, _trim.g, _trim.b, 1f - u));
            }
        }

        static readonly float[] Sides = { -1f, 1f };

        static void Sheet(MeshGenerationContext ctx, float side, int nu, int nv, Func<float, float, Vector3> at, Func<float, float, Color> tint)
        {
            var m = ctx.Allocate((nu + 1) * (nv + 1), nu * nv * 6);
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = (float)i / nu, v = (float)j / nv;
                    var c = tint(u, v);
                    m.SetNextVertex(new Vertex { position = at(u, v), tint = c });
                }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    // (clockwise on the screen, on either side of the seam)
                    ushort a = (ushort)(j * (nu + 1) + i), b = (ushort)(a + 1), c = (ushort)(a + nu + 1), d = (ushort)(c + 1);
                    m.SetNextIndex(a); m.SetNextIndex(side > 0f ? b : d); m.SetNextIndex(side > 0f ? d : b);
                    m.SetNextIndex(a); m.SetNextIndex(side > 0f ? d : c); m.SetNextIndex(side > 0f ? c : d);
                }
        }
    }
}

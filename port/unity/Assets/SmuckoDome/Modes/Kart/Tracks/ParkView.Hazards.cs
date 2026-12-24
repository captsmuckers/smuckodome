using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Stampede Valley's timed hazards as drawn (Core's KartHazards on the race clock, <see cref="ParkMotion"/>): each marks its reach
    /// on the road through its warning and is exactly on it while active. The stampede shakes the ground, raises dust, and sends
    /// every bison in the valley off at once.
    /// </summary>
    public sealed partial class ParkView
    {
        static readonly int EmitId = Shader.PropertyToID("_EmissionColor");
        static readonly Color WarnC = new Color(2.6f, 0.75f, 0.1f);

        sealed class Act
        {
            public KartHazard H = null!;
            public Transform Body = null!;
            public Renderer? Mark, Pool;
            public readonly List<Beast> Beasts = new List<Beast>();
            public readonly List<Renderer> Puffs = new List<Renderer>();
            /// <summary>Which way is off the road, from its spot.</summary>
            public Vec2 Out;
        }

        readonly List<Act> _acts = new List<Act>();
        readonly List<Beast> _herdBeasts = new List<Beast>();
        MaterialPropertyBlock? _mpb;
        double _t0;

        void HazardLooks()
        {
            _mpb = new MaterialPropertyBlock();
            var warn = Mats.Glowing(new Color(0.2f, 0.07f, 0.02f), WarnC, "park_warn");
            var dust = SoftPuff.Mat(new Color(0.86f, 0.7f, 0.5f, 0.5f), "park_dust");
            var steam = SoftPuff.Mat(new Color(0.97f, 0.97f, 0.95f, 0.85f), "park_steam");
            var spring = Plain("park_spring", new Color(0.12f, 0.62f, 0.66f), 0.9f);
            var mud = Plain("park_mud", new Color(0.2f, 0.12f, 0.07f), 0.8f);
            Mesh disc = RockMesh.Ring(0f), ring = RockMesh.Ring(0.88f);
            int bison = 0;
            foreach (var h in T.Hazards)
            {
                var road = OnRoad(h.A);
                var o = new Act { H = h, Body = Node("hazard " + h.Id), Out = Vec2.Distance(h.A, road) > 0.1f ? Vec2.Normalize(h.A - road) : V(1, 0) };
                if (h.R > 0.0 && h.A == h.B)
                {
                    o.Mark = RockMesh.Put(Root, "warning", ring, warn, false)!.GetComponent<Renderer>();
                    o.Mark.transform.localScale = new Vector3((float)h.R, 1f, (float)h.R);
                    o.Mark.transform.localPosition = L(h.A, 0.13);
                    o.Mark.transform.localRotation = Slant(h.A);
                }
                else
                    o.Mark = Strip(h, warn);
                switch (h.Id)
                {
                    case "raccoons":
                        for (int k = 0; k < 3; k++)
                            o.Beasts.Add(Rig("raccoon", k, o.Body));
                        new ToyMesh().Box(new Vector3(0, 0.72f, 0), new Vector3(0.45f, 0.3f, 0.75f), C.Red).Box(new Vector3(0, 0.89f, 0), new Vector3(0.49f, 0.08f, 0.79f), C.White).Put(o.Body, "cool box");
                        break;
                    case "camper":
                    {
                        // (it backs out: its tail end first, over its hazard's disc)
                        Camper(o.Body, Vector3.zero, Quaternion.Euler(0, 180, 0), 6f, C.Wine);
                        var d = Rig("camper_driver", 0, o.Body);
                        d.Body.localPosition = new Vector3(-0.7f, 0.75f, -2.3f);
                        d.Body.localScale = Vector3.one * 0.85f;
                        break;
                    }
                    case "pinecone": Cone(o.Body, (float)h.R); break;
                    case "bear": o.Beasts.Add(Rig("bear", 0, o.Body)); break;
                    case "log":
                        new WildMesh().Limb(new Vector3(0, 0, -(float)h.HalfL), new Vector3(0, 0, (float)h.HalfL), 0.62f, 0.6f, S.Bark, 14, 3, 0.1f, true, 0.35f, 0.7f).Limb(new Vector3(0, 0.5f, 0.6f), new Vector3(0.1f, 0.95f, 0.8f), 0.16f, 0.13f, S.Bark, 7, 1, 0, true)
                            .Limb(new Vector3(0.45f, -0.2f, -0.9f), new Vector3(0.85f, -0.4f, -1.0f), 0.13f, 0.1f, S.Bark, 7, 1, 0, true).Commit(o.Body, "log");
                        break;
                    case "hot_spring":
                        o.Pool = RockMesh.Put(o.Body, "spring", disc, spring, false)!.GetComponent<Renderer>();
                        Dust(o, 30, steam);
                        break;
                    case "geese":
                        for (int k = 0; k < 6; k++)
                            o.Beasts.Add(Rig("goose", k, o.Body));
                        break;
                    case "moose": o.Beasts.Add(Rig("moose", 0, o.Body)); break;
                    case "mud":
                        o.Pool = RockMesh.Put(o.Body, "mud", disc, mud, false)!.GetComponent<Renderer>();
                        break;
                    case "bison":
                        o.Beasts.Add(Rig("bison", bison++, o.Body));
                        Dust(o, 7, dust);
                        break;
                    case "herd":
                        Dust(o, 14, dust);
                        break;
                }
                _acts.Add(o);
            }
            foreach (var slot in T.Slots)
                if (slot.Id == "bison_herd")
                    for (int k = 0; k < slot.Count; k++)
                    {
                        var b = Rig(slot.Id, k);
                        double a = k * 2.4, r = 1.8 + 3.6 * Hs(k, 1, 9501);
                        b.Home = Graze + V(Math.Cos(a) * r * 0.75, Math.Sin(a) * r);
                        b.Face = V(Math.Cos(a * 1.7), Math.Sin(a * 1.7));
                        _herdBeasts.Add(b);
                    }
        }

        void Dust(Act o, int n, Material m)
        {
            for (int k = 0; k < n; k++)
                o.Puffs.Add(RockMesh.Put(Root, "puff", SoftPuff.Quad, m, false)!.GetComponent<Renderer>());
        }

        /// <summary>A flat thing's turn to lie on the land at p.</summary>
        Quaternion Slant(Vec2 p)
        {
            Vector3 a = L(p + V(1.2, 0)) - L(p - V(1.2, 0)), b = L(p + V(0, 1.2)) - L(p - V(0, 1.2)), n = Vector3.Cross(a, b).normalized;
            return Quaternion.FromToRotation(Vector3.up, n.y < 0f ? -n : n);
        }

        /// <summary>The strip a moving one sweeps, over the road: its two edges, and chevrons the way it comes.</summary>
        Renderer? Strip(KartHazard h, Material warn)
        {
            Vec2 a, b;
            float half;
            var d = h.A == h.B ? h.Dir : Vec2.Normalize(h.B - h.A);
            if (h.R > 0.0)
                (a, b, half) = (h.A - d * (h.Sway ? 0f : (float)h.R), h.B + d * (float)h.R, (float)h.R);
            else if (h.Shortcut >= 0)
                (a, b, half) = (h.A - d * (float)h.HalfL, h.B + d * (float)h.HalfL, (float)h.HalfW);
            else   // (the log: it lies along Dir and rolls across it)
                (a, b, half) = (h.A - d * (float)h.HalfW, h.B + d * (float)h.HalfW, (float)h.HalfL);
            var n = new Vec2(-d.Y, d.X);
            float len = Vec2.Distance(a, b);
            int parts = Math.Max(1, (int)(len / 1.2f));
            var m = new RockMesh();
            Vector3 Q(Vec2 p) => L(p, 0.12);
            for (int k = 0; k < parts; k++)
            {
                Vec2 p = a + d * (len * k / parts), q = a + d * (len * (k + 1) / parts);
                if (RoadDist((p + q) * 0.5f) > W * 0.5 + 0.8 && h.Shortcut < 0)
                    continue;
                foreach (float s in new[] { -1f, 1f })
                    m.Quad(Q(p + n * s * half), Q(q + n * s * half), Q(q + n * s * (half - 0.2f)), Q(p + n * s * (half - 0.2f)), Vector3.up);
                if (k % 2 == 0)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vec2 tip = (p + q) * 0.5f + d * 0.55f, tail = (p + q) * 0.5f - d * 0.25f + n * s * half * 0.55f;
                        m.Quad(Q(tip), Q(tail), Q(tail - d * 0.3f), Q(tip - d * 0.3f), Vector3.up);
                    }
            }
            return m.Commit(Root, "warning", warn, false)?.GetComponent<Renderer>();
        }

        /// <summary>A pine cone the size of a kart: rows of woody scales round a core, standing on its blunt end.</summary>
        static void Cone(Transform body, float r)
        {
            var m = new WildMesh();
            float high = r * 1.75f;
            m.Blob(new Vector3(0, high * 0.47f, 0), new Vector3(r * 0.62f, high * 0.48f, r * 0.62f), S.Bark, 1, 0.05f, 0f, 0.5f);
            const int Rows = 9;
            for (int j = 0; j < Rows; j++)
            {
                float f = (j + 0.5f) / Rows, w = r * 0.86f * Mathf.Sin(Mathf.PI * Mathf.Pow(0.14f + 0.83f * f, 0.8f)), y = high * f;
                int n = Mathf.Max(5, Mathf.RoundToInt(w / r * 13f));
                for (int k = 0; k < n; k++)
                {
                    float a = (k + (j % 2) * 0.5f) * Mathf.PI * 2f / n, s = 0.62f * w * Mathf.PI / n + 0.08f;
                    var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var side = new Vector3(-o.z, 0, o.x) * s;
                    Vector3 root = o * (w * 0.5f) + Vector3.up * (y - 0.1f), tip = o * w + Vector3.up * (y + 0.2f * r);
                    m.Quad(root - side, root + side, tip + side * 0.8f, tip - side * 0.8f, o + Vector3.up * 0.6f, S.Heart, 0.12f, 0.6f);
                    m.Tri(tip - side * 0.8f, tip + side * 0.8f, tip + o * 0.12f * r + Vector3.up * 0.1f * r, o + Vector3.up * 0.5f, S.Heart, 0.75f, 0.95f);
                }
            }
            m.Commit(body, "pine cone");
        }

        // ------------------------------------------------------------------ every frame

        public override void Frame(double t, double dt)
        {
            if (!Draws || _mpb == null)
                return;
            float now = Time.time;
            BeastFrame(t, now);
            foreach (var o in _acts)
                ActFrame(o, t, now);
            HerdFrame(t, now);
            LightFrame();
            LeafFrame(now);
            Sounds(_t0, t);
            _t0 = t;
        }

        /// <summary>Puffs rising from the ground along a line a to b: `much` of them, each going up and thinning out.</summary>
        void Blow(Act o, float now, double much, Vec2 a, Vec2 b, float wide, float high, float size, float rate = 1f)
        {
            for (int k = 0; k < o.Puffs.Count; k++)
            {
                var r = o.Puffs[k];
                bool on = k < o.Puffs.Count * much - 0.01;
                Shown(r, on);
                if (!on)
                    continue;
                float u = Hs(k, 1, 9502) + now * rate, f = Mathf.Repeat(u, 1f);
                int turn = Mathf.FloorToInt(u);
                var p = Vec2.Lerp(a, b, Hs(k, turn, 9503)) + V(Hs(k, turn, 9504) - 0.5, Hs(k, turn, 9505) - 0.5) * wide;
                r.transform.localPosition = L(p, 0.3 + high * f);
                r.transform.localScale = Vector3.one * (size * (0.5f + f));
                SoftPuff.Face(r.transform, k * 47f + now * (k % 2 == 0 ? 16f : -13f));
                SoftPuff.Fade(r, _mpb!, Mathf.Min(1f, 2.4f * (1f - f)));
            }
        }

        void ActFrame(Act o, double t, float now)
        {
            var h = o.H;
            var (st, u) = h.At(t);
            bool warn = st == KartHazardState.Warn, on = st == KartHazardState.Active;
            var p = h.Pos(t);
            if (o.Mark != null)
            {
                float mark = Calm.Mark(h, t);
                Shown(o.Mark, mark > 0.01f);
                if (mark > 0.01f)
                {
                    _mpb!.Clear();
                    _mpb.SetColor(EmitId, WarnC * mark);
                    o.Mark.SetPropertyBlock(_mpb);
                }
            }
            var b = o.Body;
            float jolt = warn ? Mathf.Sin(now * (Calm.On ? 3f : 46f)) * (float)u : 0f;
            switch (h.Id)
            {
                case "raccoons":
                {
                    bool there = ManorMotion.Crossing(h, t, 0.7, 0.8, out var at, out double fade);
                    Shown(b, there);
                    if (!there)
                        break;
                    var d = Vec2.Normalize(h.B - h.A);
                    b.localPosition = L(at, 0.05);
                    b.localRotation = Along(d);
                    b.localScale = Vector3.one * (1.25f * (float)Math.Min(1.0, fade * 3.0));
                    for (int k = 0; k < 3; k++)
                    {
                        var q = o.Beasts[k];
                        q.Body.localPosition = new Vector3(0, 0.05f * Mathf.Abs(Mathf.Sin(now * (Calm.On ? 7f : 14f) + k)), 0.62f - 0.62f * k);
                        Step(q, now * q.Stride + k, 45f);
                    }
                    break;
                }
                case "camper":
                {
                    var d = Vec2.Normalize(h.B - h.A);
                    b.localPosition = L(p - d * 1.6f, 0.05 + Math.Abs(jolt) * 0.05);
                    b.localRotation = Along(d) * Quaternion.Euler(0, 0, jolt * 1.2f);
                    break;
                }
                case "pinecone":
                {
                    double y = ParkMotion.ConeY(h, t, 15.0, out double there);
                    Shown(b, there > 0.02 && y < 14.99 || warn);
                    b.localPosition = L(p, y);
                    b.localScale = Vector3.one * (float)Math.Max(0.02, there);
                    b.localRotation = y > 0.05 ? Quaternion.Euler(jolt * 5f + (float)y * 9f, 0, (float)y * 5f) : Quaternion.Euler(9f * Mathf.Sin(now * 9f) * (float)(1.0 - (on ? u : 1.0)), 0, 9f * Mathf.Cos(now * 8f) * (float)(1.0 - (on ? u : 1.0)));
                    break;
                }
                case "bear":
                {
                    // asleep by the wall; up on its hind legs in the warning; on its spot, swiping, while it's on
                    double f = ManorMotion.Out(h, t, 0.55, 1.0), up = warn ? ManorMotion.Smooth(0.1, 0.6, u) : on ? 1.0 : 1.0 - ManorMotion.Smooth(0.2, 1.1, KaboomMotion.Since(h, t));
                    if (KaboomMotion.Into(h, t) < 0.0)
                        up = 0.0;
                    var home = OnRoad(p) + o.Out * 7.6f;
                    var at = Vec2.Lerp(home, p, (float)f);
                    var q = o.Beasts[0];
                    b.localPosition = L(at, 0.05 - 0.3 * (1.0 - up));
                    b.localRotation = Along(-o.Out) * Quaternion.Euler(0, (float)(1.0 - up) * 70f, 0);
                    q.Body.localPosition = new Vector3(0, 0.35f * (float)up, (float)up * 0.2f);
                    q.Body.localRotation = Quaternion.Euler(-68f * (float)up + (on ? 8f * Mathf.Sin(now * 9f) : 0f), on ? 22f * Mathf.Sin(now * 9f) : 0f, 0);
                    q.Body.localScale = Vector3.one * (1f + (float)(1.0 - up) * 0.025f * Mathf.Sin(now * 1.8f));
                    q.Head!.localRotation = Quaternion.Euler((float)up * 62f + (float)(1.0 - up) * 24f, on ? 14f * Mathf.Sin(now * (Calm.On ? 6.5f : 13f)) : 0f, 0);
                    q.Fore!.localRotation = Quaternion.Euler((float)up * (-20f + (on ? 48f * Mathf.Sin(now * 9f) : 0f)) - (float)(1.0 - up) * 75f, 0, 0);
                    q.Hind!.localRotation = Quaternion.Euler((float)up * 62f - (float)(1.0 - up) * 75f, 0, 0);
                    break;
                }
                case "log":
                {
                    double off = ParkMotion.LogOff(h, t);
                    var d = Vec2.Normalize(h.B - h.A);
                    var side = new Vec2(-d.Y, d.X) * LogSide(h);
                    var at = p + side * (float)(off * 7.6);
                    if (off < 0.0)
                        at += h.B - h.A + d * (float)(-off * 5.0);   // (it rolls on as it goes off)
                    Shown(b, off > -0.98);
                    b.localPosition = L(at, 0.62 + (off > 0.0 ? 1.7 * off + 1.2 * off * (1.0 - off) : 0.0) + (on ? 0.12 * Math.Abs(Math.Sin(now * (Calm.On ? 6.5 : 13.0))) : 0.0));
                    double rolled = on ? u * Vec2.Distance(h.A, h.B) / 0.62 : -off * 6.0;
                    b.localRotation = Along(h.Dir) * Quaternion.Euler(0, 0, Roll(h, d) * (float)(rolled * 57.3) + jolt * 2f);
                    break;
                }
                case "hot_spring":
                {
                    b.localPosition = L(p, 0.1);
                    b.localRotation = Slant(p);
                    double f = ManorMotion.Out(h, t, 0.3, 0.8);
                    float r = (float)h.R * (0.32f + 0.68f * (float)f);
                    o.Pool!.transform.localScale = new Vector3(r, 1f, r);
                    double much = warn ? Math.Max(0.35 * u, f) : Math.Max(f, 0.12);
                    for (int k = 0; k < o.Puffs.Count; k++)
                    {   // (a column that spreads at its top)
                        var q = o.Puffs[k];
                        bool seen = k < o.Puffs.Count * much;
                        Shown(q, seen);
                        if (!seen)
                            continue;
                        float a = Mathf.Repeat(Hs(k, 1, 9506) + now * (Calm.On ? 0.5f : 0.85f), 1f), w = k * 2.4f, rr = (0.25f + 1.3f * a * a) * (float)Math.Max(0.4, f);
                        q.transform.localPosition = L(p) + new Vector3(Mathf.Cos(w) * rr, 0.3f + 8.5f * a * (float)Math.Max(0.22, f), Mathf.Sin(w) * rr);
                        q.transform.localScale = Vector3.one * (0.55f + 1.4f * a) * (float)Math.Max(0.6, f);
                        SoftPuff.Face(q.transform, k * 47f + now * 12f);
                        SoftPuff.Fade(q, _mpb!, Mathf.Min(1f, 2f * (1f - a)));
                    }
                    break;
                }
                case "geese":
                {
                    double f = ManorMotion.Out(h, t, 1.1, 1.6);
                    var home = OnRoad(p) + o.Out * 10.5f;
                    for (int k = 0; k < o.Beasts.Count; k++)
                    {
                        var q = o.Beasts[k];
                        var spot = V(Math.Cos(k * 1.05), Math.Sin(k * 1.05)) * (k == 0 ? 0.2f : (float)h.R * 0.72f);
                        var at = Vec2.Lerp(home + spot * 1.3f, p + spot, (float)f);
                        bool moving = f > 0.01 && f < 0.99;
                        q.Body.localPosition = L(at, 0.05 + (on ? 0.22 * Math.Abs(Math.Sin(now * 8.0 + k)) : moving ? 0.05 * Math.Abs(Math.Sin(now * (Calm.On ? 6 : 12.0) + k)) : 0.0));
                        q.Body.localRotation = Along(on ? spot + o.Out * -0.5f : f > 0.5 || warn ? -o.Out : V(Math.Cos(k + now * 0.2), Math.Sin(k + now * 0.2))) * Quaternion.Euler(0, 0, moving ? 10f * Mathf.Sin(now * (Calm.On ? 6f : 12f) + k) : 0f);
                        q.Body.localScale = Vector3.one * 1.25f;
                        float flap = on ? 35f + 40f * Mathf.Sin(now * (Calm.On ? 6f : 22f) + k) : -72f;
                        q.Fore!.localRotation = Quaternion.Euler(0, 0, -flap);
                        q.Hind!.localRotation = Quaternion.Euler(0, 0, flap);
                        q.Head!.localRotation = Quaternion.Euler(on || warn ? 52f + 10f * Mathf.Sin(now * (Calm.On ? 7.5f : 15f) + k) : 20f * Mathf.Max(0f, Mathf.Sin(now * 0.8f + k * 2f)), 0, 0);
                    }
                    break;
                }
                case "moose":
                {
                    // out of the trees through the warning, then its hazard's own charge out and back
                    double f = ManorMotion.Out(h, t, 1.2, 1.4);
                    var d = Vec2.Normalize(h.B - h.A);
                    var q = o.Beasts[0];
                    Go(q, p - d * (float)(6.0 * (1.0 - f)), d, on ? 1f : f > 0.01 && f < 0.99 ? 0.6f : 0f, now, 0.0, 1f, 0.6f);
                    if (warn)
                        q.Head!.localRotation = Quaternion.Euler(20f + 18f * Mathf.Sin(now * 8f), 0, 0);
                    break;
                }
                case "mud":
                {
                    b.localPosition = L(p, 0.11);
                    b.localRotation = Slant(p);
                    double f = ManorMotion.Out(h, t, h.Warn * 0.7, 1.4);
                    Shown(o.Pool, f > 0.02);
                    o.Pool!.transform.localScale = new Vector3((float)(h.R * f), 1f, (float)(h.R * f));
                    break;
                }
                case "bison":
                {
                    ParkMotion.Bison(h, t, out double along, out double run, out double there);
                    var d = Vec2.Normalize(h.B - h.A);
                    var q = o.Beasts[0];
                    Shown(b, there > 0.02);
                    var at = h.A + d * (float)along;
                    Go(q, at, d, (float)run, now, 0.0, (float)Math.Max(0.05, there));
                    if (warn && run < 0.5)
                    {   // (it paws the ground)
                        q.Fore!.localRotation = Quaternion.Euler(-24f * Mathf.Abs(Mathf.Sin(now * 9f)), 0, 0);
                        q.Head!.localRotation = Quaternion.Euler(24f, 0, 5f * Mathf.Sin(now * (Calm.On ? 9f : 20f)));
                    }
                    Blow(o, now, run * there, at - d * 2.4f, at - d * 6.5f, 1.2f, 0.9f, 1.0f, 1.3f);
                    break;
                }
                case "herd":
                {
                    double f = on ? 1.0 : warn ? 0.4 * u : 0.0;
                    Blow(o, now, f, h.A - h.Dir * (float)h.HalfL, h.A + h.Dir * (float)h.HalfL, 4.2f, 1.1f, 1.2f, 0.9f);
                    break;
                }
            }
        }

        /// <summary>Which way a log lying along Dir turns to roll toward d.</summary>
        static float Roll(KartHazard h, Vec2 d)
        {
            Vector3 f = U(h.Dir) - U(Vec2.Zero), way = U(d) - U(Vec2.Zero);
            return Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, way), f));
        }

        /// <summary>The herd of the hikers' trail: from their grass onto it as the shaking ends, round and round it (inside the hazards'
        /// own boxes) while it's shut, and back.</summary>
        void HerdFrame(double t, float now)
        {
            var parts = T.Hazards.FindAll(h => h.Id == "herd");
            if (parts.Count == 0)
                return;
            double f = ManorMotion.Out(parts[0], t, 2.0, 3.5), len = 0.0;
            foreach (var h in parts)
                len += h.HalfL * 2.0;
            Vec2 At(double along, double across)
            {
                double s = (along * 0.5 + 0.5) * len;
                foreach (var h in parts)
                {
                    if (s <= h.HalfL * 2.0 || h == parts[parts.Count - 1])
                        return h.A + h.Dir * (float)(s - h.HalfL) + new Vec2(-h.Dir.Y, h.Dir.X) * (float)(across * h.HalfW);
                    s -= h.HalfL * 2.0;
                }
                return parts[0].A;
            }
            foreach (var b in _herdBeasts)
            {
                double way = b.K / (double)_herdBeasts.Count + t * 0.2;
                var (a0, c0, _) = ParkMotion.Ring(way);
                var (a1, c1, _) = ParkMotion.Ring(way + 0.01);
                Vec2 on = At(a0, c0), next = At(a1, c1);
                var p = Vec2.Lerp(b.Home, on, (float)f);
                var face = f <= 0.0 ? b.Face : f >= 1.0 ? next - on : KaboomMotion.Since(parts[0], t) > 0.0 ? b.Home - on : on - b.Home;
                Go(b, p, Vec2.Normalize(face), f <= 0.0 ? 0f : 0.8f, now, 0.0, 0.95f);
            }
        }

        // ------------------------------------------------------------------ the light

        AmbientMode _ambientMode;
        bool _hasAmbient;
        Light? _sun;
        float _sunI, _dark;
        Color _fog;

        /// <summary>The game's own sky, put back when the track goes.</summary>
        Material? _box;

        /// <summary>Under the redwood's, the cave's and the bridge's roofs it's darker.</summary>
        void LightFrame()
        {
            if (!_hasAmbient)
            {
                _hasAmbient = true;
                _ambientMode = RenderSettings.ambientMode;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                // (the game's own gradient sky is drawn after every solid thing, so over ours: out of the way while we're here)
                _box = RenderSettings.skybox;
                RenderSettings.skybox = null;
            }
            var cam = Camera.main;
            float dark = 0f;
            if (cam != null)
            {
                var at = Root.InverseTransformPoint(cam.transform.position);
                var q = V(at.x, at.z * Mathf.Sign(U(V(0, 1)).z));
                foreach (var sh in T.Shells)
                    for (double s = sh.S0; s <= sh.S1; s += 3.0)
                        if (Vec2.Distance(T.AtLap(s), q) < sh.HalfW && at.y < Lie(q) + sh.High)
                            dark = Mathf.Max(dark, sh.Id == "cave" ? 1f : sh.Id == "redwood" ? 0.7f : 0.45f);
            }
            _dark = Mathf.MoveTowards(_dark, dark, Time.deltaTime * (Calm.On ? 1.2f : 2.2f));
            if (_sun == null)
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (_sun == null || l.intensity > _sunI))
                    {
                        _sun = l;
                        _sunI = l.intensity;
                        _fog = RenderSettings.fogColor;
                    }
            if (_sun != null)
                RenderSettings.fogColor = Color.Lerp(_fog, _fog * 0.8f, _dark);
            float k = Mathf.Lerp(1f, 0.6f, _dark);
            RenderSettings.ambientSkyColor = new Color(0.86f, 0.98f, 1.25f) * k;
            RenderSettings.ambientEquatorColor = new Color(1.0f, 0.9f, 0.82f) * k;
            RenderSettings.ambientGroundColor = new Color(0.78f, 0.6f, 0.42f) * k;
            if (_sky != null && cam != null)
                _sky.position = cam.transform.position;
        }

        public override void Gone()
        {
            if (_hasAmbient)
            {
                RenderSettings.ambientMode = _ambientMode;
                RenderSettings.skybox = _box;
            }
            _hasAmbient = false;
            if (_sun != null)
                RenderSettings.fogColor = _fog;
            _sun = null;
        }

        /// <summary>The ground shakes everywhere before the herd comes, and near the herd while it runs.</summary>
        public override double ShakeAt(Vec3 p)
        {
            if (T.Erupt == null)
                return 0.0;
            var q = new Vec2(p.X, p.Z);
            double near = 0.0;
            foreach (var h in T.Hazards)
                if ((h.Id == "bison" || h.Id == "herd") && h.At(_t0).S == KartHazardState.Active)
                    near = Math.Max(near, 1.0 - Vec2.Distance(q, h.Pos(_t0)) / 30.0);
            return Math.Min(0.1, 0.05 * KaboomMotion.Rumble(T.Erupt, _t0) + 0.05 * near);
        }

        /// <summary>What starts between two frames' clocks plays once, on this peer only (the clock is everyone's).</summary>
        void Sounds(double t0, double t)
        {
            if (AudioSystem.I == null || AudioSystem.Silent || t <= t0 || t - t0 > 0.5)
                return;
            bool At(KartHazard h, double c)
            {
                double b = KaboomMotion.Into(h, t);
                return b >= c && b - (t - t0) < c;
            }
            if (T.Erupt is KartHazard e)
                for (int k = 0; k < 40; k++)
                    if (At(e, 0.1 + k * 0.3))
                    {   // hooves, from the ground all round
                        var c = Camera.main;
                        float a = Hs(k, 2, 9507) * 6.28f;
                        var from = c != null ? Root.InverseTransformPoint(c.transform.position) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 12f : Vector3.zero;
                        AudioSystem.At("st_kaiju_step", new Vec3(from.x, from.y - 1f, from.z * Mathf.Sign(U(V(0, 1)).z)), k < 10 ? 0.25 + 0.04 * k : 0.6, 1.1 + 0.5 * Hs(k, 3, 9507));
                    }
            foreach (var h in T.Hazards)
                foreach (var (id, warn, hit) in Cues)
                {
                    if (id != h.Id)
                        continue;
                    var p = W3(h.Pos(t), 1.0 + GroundH(h.Pos(t)));
                    if (warn != "" && At(h, 0.0)) AudioSystem.At(warn, p, 0.8, 1.0);
                    if (hit != "" && At(h, h.Warn)) AudioSystem.At(hit, p, 1.0, 1.0);
                }
        }

        /// <summary>Hazard, its warning's sound, its hit's ("" = none).</summary>
        static readonly (string Id, string Warn, string Hit)[] Cues =
        {
            ("raccoons", "fil_en_squeak", "veh_rattle"), ("camper", "city_rev", "kart_skid"), ("pinecone", "creak", "impact_heavy"), ("bear", "snore", "st_roar"), ("log", "creak", "veh_crash_wood"),
            ("hot_spring", "lw_bubble", "steam"), ("geese", "fil_en_hiss", "goose_honk"), ("moose", "dl_groan", "whoosh"), ("mud", "glug", "splat"), ("bison", "", "st_kaiju_step"),
        };
    }
}

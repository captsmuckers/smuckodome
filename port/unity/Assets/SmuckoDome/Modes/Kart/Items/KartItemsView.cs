using System;
using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>
    /// Everything the items show on this screen: the hooks (<see cref="KartHooksView"/>), the weapons on every kart
    /// (<see cref="KartArmsView"/>), what lies and flies about (<see cref="KartThingsView"/>) and the short-lived bits here
    /// (flashes, tracers, rings, parts flying off). Made only where something draws; it reads the mode's lists and never
    /// changes the game.
    /// </summary>
    public sealed class KartItemsView
    {
        /// <summary>A bit that flies, grows or fades, then goes.</summary>
        sealed class Bit
        {
            public Transform T = null!;
            public Renderer? R;
            public Vector3 V, Spin, S0, S1;
            public Color C0, C1;
            public float Age, Life, Fall;
            public Transform? On;
            /// <summary>A drawn puff: it faces the camera, rolled this far, rolling on.</summary>
            public bool Puff;
            public float Roll;
            /// <summary>A ring on the road or a line of light: long, but it hides nothing.</summary>
            public bool Flat;
            public Color Now;
            /// <summary>Half its mesh's width at size 1.</summary>
            public float Half;
        }

        // (a cloud or a flash thins out before the camera gets to it, and none looks bigger than so much of the picture: NearFade, as the packs' explosions do)
        Transform? Eye => M.Gs.RigImpl is SmuckoDome.Game.Camera.CameraRig { Cam: { } cam } ? cam.transform : null;

        /// <summary>(tests) every cloud and flash as drawn: where, how far it reaches, how much there is of it (0..1).</summary>
        public IEnumerable<(Vector3 At, float R, float Much, bool Flat)> Clouds()
        {
            foreach (var b in _bits)
                if (b.R != null && b.T != null && b.R.enabled)
                {
                    var e = Vector3.Scale(b.R.GetComponent<MeshFilter>().sharedMesh.bounds.extents, b.T.lossyScale);
                    yield return (b.T.position, Mathf.Max(e.x, e.y, e.z) * (b.Puff ? 0.8f : 1f), b.Puff ? b.Now.a : Mathf.Clamp01(Mathf.Max(b.Now.r, b.Now.g, b.Now.b)), b.Flat);
                }
        }

        public readonly KartRaceMode M;
        public readonly KartHooksView Hooks;
        public readonly KartThingsView Things;
        public readonly Dictionary<int, KartArmsView> Karts = new Dictionary<int, KartArmsView>();
        public readonly Transform Root;
        readonly List<Bit> _bits = new List<Bit>();
        readonly Stack<GameObject> _spare = new Stack<GameObject>();
        readonly List<int> _gone = new List<int>();
        public float Clock;
        public readonly System.Random Rng = new System.Random(5);

        public KartItemsView(KartRaceMode m)
        {
            M = m;
            Root = new GameObject("kart items").transform;
            Root.SetParent(m.transform, false);
            Root.gameObject.AddComponent<KartItemsLate>().V = this;
            Hooks = new KartHooksView(m);
            Things = new KartThingsView(this);
        }

        public void Dispose()
        {
            foreach (var k in Karts.Values)
                k.Dispose();
            Karts.Clear();
            if (Root != null)
                Object.Destroy(Root.gameObject);
        }

        public float R(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

        public void Use(int pid, KartItemDef d, bool back)
        {
            if (Karts.TryGetValue(pid, out var k))
                k.Use(d, back);
        }

        /// <summary>(App/KartFilm) a picture is being taken: everything stands still.</summary>
        public static bool Freeze;

        public void Frame(float dt)
        {
            if (Freeze)
                return;
            _watch.Restart();
            Step(dt);
            _late += dt;
            FrameMs += (_watch.Elapsed.TotalMilliseconds - FrameMs) * 0.05;
        }

        float _late;

        /// <summary>After the karts are drawn (<see cref="KartItemsLate"/>).</summary>
        public void Late()
        {
            if (_late <= 0f || Freeze)
                return;
            Things.Late(_late);
            _late = 0f;
        }

        /// <summary>A spot of somebody's kart (its own space) as it's drawn, tilt and all, and which way it's turned there. (Right in <see cref="Late"/>.)</summary>
        public Pose On(int pid, VehicleBody k, Vector3 local)
        {
            if (Karts.TryGetValue(pid, out var a) && a.Body == k && a.Root != null && KartRaceMode.ThingsBetween)
                return new Pose(a.Root.TransformPoint(local), a.Root.rotation);
            var at = KartLook.Drawn(k);
            return new Pose(at.position + at.rotation * local, at.rotation);
        }

        readonly System.Diagnostics.Stopwatch _watch = new System.Diagnostics.Stopwatch();
        /// <summary>What a frame of all this costs (ms, eased), without the drawing.</summary>
        public double FrameMs;

        /// <summary>What it puts on screen: karts, renderers, triangles (weapons on karts only), and all of it.</summary>
        public string Cost()
        {
            (int R, long T) Of(Transform t)
            {
                int n = 0;
                long tr = 0;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                    if (r.enabled && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null)
                    {
                        n++;
                        for (int i = 0; i < f.sharedMesh.subMeshCount; i++)
                            tr += f.sharedMesh.GetIndexCount(i) / 3;
                    }
                return (n, tr);
            }
            int armed = 0, kr = 0;
            long kt = 0;
            foreach (var k in Karts.Values)
            {
                var (n, t) = Of(k.Root);
                kr += n;
                kt += t;
                armed += (k.Shown.Front != "" ? 1 : 0) + (k.Shown.Back != "" ? 1 : 0);
            }
            var hooks = Hooks.Root != null ? Of(Hooks.Root) : (0, 0L);
            var rest = Of(Root);
            return $"{Karts.Count} karts, {armed} weapons: {kr} renderers, {kt} triangles; hooks {hooks.Item1}, {hooks.Item2}; the rest {rest.R}, {rest.T}; {FrameMs:0.00} ms a frame";
        }

        void Step(float dt)
        {
            Clock += dt;
            foreach (var s in M.Arms.Values)
            {
                var v = M.KartOf(s.Pid);
                if (v == null)
                    continue;
                if (Karts.TryGetValue(s.Pid, out var k) && k.Body != v)
                {
                    k.Dispose();
                    Karts.Remove(s.Pid);
                }
                if (!Karts.TryGetValue(s.Pid, out k))
                    Karts[s.Pid] = k = new KartArmsView(this, v, s.Pid);
                k.Frame(s, dt);
            }
            _gone.Clear();
            foreach (var kv in Karts)
                if (!M.Arms.ContainsKey(kv.Key) || kv.Value.Body == null || !kv.Value.Body.Valid)
                    _gone.Add(kv.Key);
            foreach (int pid in _gone)
            {
                Karts[pid].Dispose();
                Karts.Remove(pid);
            }
            Hooks.Frame(dt);
            Things.Frame(dt);
            LootFrame(dt);
            var eye = Eye;
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life || b.T == null)
                {
                    if (b.T != null)
                    {
                        if (b.R != null && _spare.Count < 64)   // (the light bits are used again; parts are destroyed)
                        {
                            b.T.gameObject.SetActive(false);
                            b.T.SetParent(Root, false);
                            _spare.Push(b.T.gameObject);
                        }
                        else
                            Object.Destroy(b.T.gameObject);
                    }
                    _bits.RemoveAt(i);
                    continue;
                }
                float u = b.Age / b.Life;
                b.V += Vector3.down * (b.Fall * dt);
                if (b.On == null)
                    b.T.position += b.V * dt;
                if (b.Puff)
                    Tracks.SoftPuff.Face(b.T, b.Roll += dt * 40f * (b.Roll > 180f ? 1f : -1f));
                if (b.Spin != Vector3.zero)
                    b.T.Rotate(b.Spin * dt, Space.World);
                var size = Vector3.Lerp(b.S0, b.S1, u);
                if (b.R == null)
                {
                    if (eye != null && NearFade.On)   // (a shield, a bottle, a gold bar: not into the lens either)
                        size *= Mathf.InverseLerp(1.2f, 4f, Vector3.Distance(eye.position, b.T.position));
                    b.T.localScale = size;
                    continue;
                }
                var c = Color.Lerp(b.C0, b.C1, u);
                if (!Calm.On)
                { }   // (lively: there at once, at its brightest)
                else if (!b.Puff)   // (light swells up and goes: no flash)
                    c *= Calm.Swell(b.Age, Calm.Fade, b.Life - Calm.Fade);
                else
                    c.a *= Mathf.Clamp01(u * 2.5f);   // (smoke thickens, it isn't there at a stroke)
                if (eye != null && NearFade.On && !b.Flat)
                {
                    float reach = Mathf.Max(size.x, size.y, size.z) * (b.Puff ? 0.8f : b.Half), most = NearFade.Most(Vector3.Distance(eye.position, b.T.position));
                    if (reach > most)
                        size *= most / reach;
                }
                b.T.localScale = size;
                b.Now = c;
                KartKit.Tint(b.R, c);
            }
        }

        // ------------------------------------------------------------------ bits

        /// <summary>A piece of light: mesh at pos (on: carried by it), growing s0 to s1 and changing c0 to c1 over life.</summary>
        public void Glow(Mesh mesh, Vector3 pos, Quaternion rot, Vector3 s0, Vector3 s1, Color c0, Color c1, float life, Vector3 v = default, Transform? on = null, bool smoke = false)
        {
            if (_bits.Count > 160)
                return;
            if (Calm.On && !smoke)
            {   // (whatever was asked for: never a burst. Up in half a second, away in as long or longer, no brighter than a lamp)
                life = Mathf.Max(life, 2f * Calm.Fade);
                c0 *= Mathf.Min(1f, 0.9f / Mathf.Max(0.01f, c0.maxColorComponent));
                c1 *= Mathf.Min(1f, 0.6f / Mathf.Max(0.01f, c1.maxColorComponent));
            }
            var g = _spare.Count > 0 ? _spare.Pop() : KartKit.Put(Root, "bit", mesh, KartKit.Light, false);
            g.SetActive(true);
            g.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = smoke ? KartKit.Smoke : KartKit.Light;
            g.transform.SetParent(on != null ? on : Root, true);
            g.transform.SetPositionAndRotation(pos, rot);
            g.transform.localScale = s0;
            KartKit.Tint(r, (Calm.On ? smoke ? c0 : Color.clear : c0));
            _bits.Add(new Bit { T = g.transform, R = r, V = v, S0 = s0, S1 = s1, C0 = c0, C1 = c1, Life = life, On = on, Puff = smoke, Roll = smoke ? R(1f, 359f) : 0f,
                Flat = mesh == KartKit.Ring || mesh == KartKit.Beam, Now = c0, Half = Mathf.Max(mesh.bounds.extents.x, mesh.bounds.extents.y, mesh.bounds.extents.z) });
        }

        /// <summary>A part that flies off, tumbles and falls (it is this list's now).</summary>
        public void Fling(GameObject g, Vector3 v, float life = 1.6f)
        {
            g.transform.SetParent(Root, true);
            var s = g.transform.localScale;
            _bits.Add(new Bit { T = g.transform, V = v, Spin = new Vector3(R(-600, 600), R(-500, 500), R(-600, 600)), S0 = s, S1 = s * 0.6f, Life = life, Fall = 16f });
        }

        readonly List<(GameObject G, VehicleBody A, VehicleBody B, float T)> _loot = new List<(GameObject, VehicleBody, VehicleBody, float)>();

        /// <summary>STICK-UP: a weapon flies from one kart to the other, big enough to see whose it was.</summary>
        public void Steal(int thief, int victim, string item)
        {
            if (M.KartOf(thief) is not { } b || M.KartOf(victim) is not { } a)
                return;
            _loot.Add((KartWeaponArt.Make(Root, item), a, b, 0f));
            Glow(KartKit.Ring, KartLook.Drawn(a).position, Quaternion.identity, Vector3.one * 0.5f, Vector3.one * 2.6f, new Color(2.4f, 1.6f, 0.3f), Color.black, 0.35f);
        }

        void LootFrame(float dt)
        {
            for (int i = _loot.Count - 1; i >= 0; i--)
            {
                var (g, a, b, t) = _loot[i];
                t += dt / 0.55f;
                if (t >= 1f || !a.Valid || !b.Valid)
                {
                    Object.Destroy(g);
                    _loot.RemoveAt(i);
                    continue;
                }
                Vector3 p = KartLook.Drawn(a).position + Vector3.up, q = KartLook.Drawn(b).position + Vector3.up * 0.8f;
                g.transform.position = Vector3.Lerp(p, q, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 2.4f);
                g.transform.Rotate(300f * dt, 700f * dt, 0f);
                g.transform.localScale = Vector3.one * (1f + 0.5f * Mathf.Sin(t * Mathf.PI));
                _loot[i] = (g, a, b, t);
            }
        }

        readonly Dictionary<Transform, float> _glowed = new Dictionary<Transform, float>();

        /// <summary>A single shot: a dim ring at the muzzle at p, across dir, k big, that swells up and fades, carried by on. No bright burst. Not again on the same kart for two seconds (false: a second shot has its kick, its
        /// smoke and its sound).</summary>
        public bool Flash(Vector3 p, Vector3 dir, float k, Transform on)
        {
            if (!Calm.On)
            {   // (a star of light, a whiter one in it, turned another way each time)
                var rot = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, R(0, 360));
                Glow(KartKit.Star, p, rot, Vector3.one * k, Vector3.one * k * 1.35f, new Color(3f, 1.7f, 0.4f), new Color(1.2f, 0.25f, 0f), 0.07f, default, on);
                Glow(KartKit.Star, p, rot, Vector3.one * k * 0.55f, Vector3.one * k * 0.7f, new Color(3f, 3f, 2.2f), new Color(2f, 1.2f, 0.4f), 0.05f, default, on);
                return true;
            }
            if (_glowed.TryGetValue(on, out float at) && Clock - at < 2f && Clock >= at)
                return false;
            _glowed[on] = Clock;
            Glow(KartKit.Ring, p, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one * k * 0.25f, Vector3.one * k * 0.5f, new Color(0.35f, 0.2f, 0.06f), new Color(0.2f, 0.06f, 0f), 1f, default, on);
            return true;
        }

        /// <summary>A shot's line from a to b: it glows and fades where it is.</summary>
        public void Tracer(Vector3 a, Vector3 b)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.5f)
                return;
            if (!Calm.On)
            {   // (a bright piece of it, flying)
                float part = Mathf.Min(len, R(4f, 9f)), at = R(0f, len - part);
                Glow(KartKit.Beam, a + d / len * at, Quaternion.LookRotation(d), new Vector3(0.09f, 0.09f, part), new Vector3(0.03f, 0.03f, part), new Color(3f, 2f, 0.6f), new Color(1.2f, 0.4f, 0.05f), 0.07f, d / len * 60f);
                return;
            }
            Glow(KartKit.Beam, a, Quaternion.LookRotation(d), new Vector3(0.06f, 0.06f, len), new Vector3(0.03f, 0.03f, len), new Color(0.3f, 0.2f, 0.06f), new Color(0.15f, 0.05f, 0.01f), 1f);
        }

        /// <summary>Puffs of smoke or dust.</summary>
        public void Smoke(Vector3 p, Vector3 v, float k, Color c, float life = 0.7f)
        {
            float g = KartKit.Daylight;
            c = new Color(c.r * g, c.g * g, c.b * g, c.a);
            Glow(Tracks.SoftPuff.Quad, p, Quaternion.identity, Vector3.one * k * 0.32f, Vector3.one * k * 0.72f, c, new Color(c.r, c.g, c.b, 0f), life, v, null, true);
        }
    }

    /// <summary>Right after KartLook (5000) has drawn the karts.</summary>
    [DefaultExecutionOrder(5001)]
    public sealed class KartItemsLate : MonoBehaviour
    {
        internal KartItemsView? V;
        void LateUpdate() => V?.Late();
    }
}

using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using R = SmuckoDome.App.Lobby.CasinoRoom;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// What moves on a jukebox (2026-12-21, the owner: "i couldn't interact with the jukebox": it did change the song, but nothing on it
    /// moved, lit or said so): a record standing in its window, turning as it plays. A press flips it over for the next one, with
    /// another colour of label, spins it up and flashes the cabinet's lights; everyone near sees it.
    /// </summary>
    public sealed class JukeLook : MonoBehaviour
    {
        static readonly Color[] Labels =
        {
            new Color(0.75f, 0.05f, 0.06f), new Color(0.9f, 0.6f, 0.12f), new Color(0.1f, 0.35f, 0.7f), new Color(0.85f, 0.8f, 0.68f),
            new Color(0.1f, 0.5f, 0.28f), new Color(0.5f, 0.12f, 0.55f), new Color(0.95f, 0.32f, 0.1f), new Color(0.1f, 0.55f, 0.6f),
        };
        const float R0 = 0.125f;
        Transform _disc = null!;
        Material _label = null!;
        Light _light = null!;
        float _turn, _fast, _flip = 1f, _low;
        int _song;
        /// <summary>Presses shown (labs).</summary>
        public int Flips { get; private set; }

        /// <summary>at: the record's middle (world, Godot space) in the window; front: out of the cabinet; low: its light at rest.</summary>
        public static JukeLook Make(Transform root, Vec3 at, Vec3 front, float low)
        {
            var g = new GameObject("juke_record");
            g.transform.SetParent(root, false);
            g.transform.position = at.ToUnity();
            g.transform.rotation = Quaternion.LookRotation(front.ToUnity(), Vector3.up);
            var j = g.AddComponent<JukeLook>();
            j._low = low;
            j.Build();
            return j;
        }

        static Transform Disc(Transform p, string n, float r, float th, float z, Material m)
        {
            var g = new GameObject(n);
            g.transform.SetParent(p, false);
            g.transform.localPosition = new Vector3(0, 0, z);
            g.transform.localScale = new Vector3(r, r, th);
            g.AddComponent<MeshFilter>().sharedMesh = _mesh != null ? _mesh : (_mesh = CigarLook.Cylinder(40));
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        static Mesh? _mesh;

        void Build()
        {
            var vinyl = SmuckoDome.Game.World.Mats.Lit(new Color(0.02f, 0.02f, 0.022f), "vinyl");
            vinyl.SetFloat("_Smoothness", 0.85f);
            var groove = SmuckoDome.Game.World.Mats.Lit(new Color(0.055f, 0.055f, 0.06f), "groove");
            groove.SetFloat("_Smoothness", 0.7f);
            _label = SmuckoDome.Game.World.Mats.Glowing(Labels[0], Labels[0] * 0.22f, "label");
            var cream = SmuckoDome.Game.World.Mats.Lit(new Color(0.85f, 0.8f, 0.68f), "label mark");
            _disc = new GameObject("disc").transform;
            _disc.SetParent(transform, false);
            Disc(_disc, "vinyl", R0, 0.004f, 0f, vinyl);
            Disc(_disc, "groove", R0 * 0.86f, 0.0048f, 0f, groove);
            Disc(_disc, "vinyl", R0 * 0.8f, 0.0054f, 0f, vinyl);
            Disc(_disc, "label", R0 * 0.42f, 0.0062f, 0f, _label);
            Disc(_disc, "hole", R0 * 0.07f, 0.007f, 0f, vinyl);
            foreach (float s in new[] { -1f, 1f })   // (a mark off the label's middle: you see it turn)
            {
                var m = Disc(_disc, "mark", R0 * 0.09f, 0.0068f, 0f, cream);
                m.localPosition = new Vector3(0, R0 * 0.25f, 0f);
                m.localScale = new Vector3(R0 * (s < 0f ? 0.2f : 0.08f), R0 * 0.05f, 0.0068f);
            }
            var lg = new GameObject("light");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0, 0f, 0.42f);
            _light = lg.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = 2.0f;
            _light.shadows = LightShadows.None;
            _light.cullingMask = ~(1 << SmuckoDome.Game.World.PlanarMirror.HiddenLayer);
            _light.intensity = _low;
            _light.color = new Color(1f, 0.25f, 0.2f);
        }

        float _warm;

        /// <summary>The song now, quietly (a joiner's, the first).</summary>
        public void Song(int i)
        {
            _song = i;
            Label();
        }

        /// <summary>Somebody pressed it: the next record.</summary>
        public void Flip(int song)
        {
            Flips++;
            _song = song;
            _flip = 0f;
            _fast = 1f;
        }

        void Label()
        {
            var c = Labels[((_song % Labels.Length) + Labels.Length) % Labels.Length];
            _label.color = c;
            _label.SetColor("_EmissionColor", c * 0.22f);
        }

        void Update()
        {
            float dt = Time.deltaTime, was = _flip;
            _flip = Mathf.Min(1f, _flip + dt / 0.7f);
            if (was < 0.5f && _flip >= 0.5f)
                Label();
            _fast = Mathf.Max(0f, _fast - dt / 3.5f);
            _turn = Mathf.Repeat(_turn + dt * (200f + 1100f * _fast * _fast), 360f);   // (33 a minute, near enough)
            float u = Mathf.SmoothStep(0f, 1f, _flip);
            _disc.localRotation = Quaternion.Euler(0f, u * 180f, 0f) * Quaternion.Euler(0f, 0f, -_turn);
            float up = Mathf.Sin(Mathf.PI * u) * (_flip < 1f ? 0.05f : 0f);
            _disc.localPosition = new Vector3(0, up, up * 1.6f);   // (out of the window as it turns over)
            _warm = Mathf.MoveTowards(_warm, _fast > 0f ? 1f : 0f, dt / 0.9f);   // (Reduce flashing: one slow swell of the same red, no colours running)
            var red = new Color(1f, 0.25f, 0.2f);
            if (SmuckoDome.Game.Feel.Flashing.Reduced)
            {
                _light.intensity = _low * (1f + 0.5f * Mathf.SmoothStep(0f, 1f, _warm));
                _light.color = red;
                return;
            }
            _light.intensity = _low + _fast * (0.8f + 0.6f * Mathf.Sin(_fast * 38f));
            _light.color = Color.Lerp(red, Color.HSVToRGB(Mathf.Repeat(_fast * 2.2f, 1f), 0.75f, 1f), Mathf.Clamp01(_fast * 1.5f));
        }
    }
}

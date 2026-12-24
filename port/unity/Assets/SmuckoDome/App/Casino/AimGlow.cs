using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// "You can use this": a warm rim round a whole machine and a light on it while its PLAY zone is under my crosshair, for the
    /// machines whose click has no words (2026-12-21: the jukebox showed neither a prompt nor a glow, so nobody could tell it was
    /// aimed at). This screen only. <see cref="CasinoButtons"/> turns it on and off by the hovered place.
    /// </summary>
    public sealed class AimGlow : MonoBehaviour
    {
        static readonly Color Rim = new Color(1.05f, 0.66f, 0.24f);
        /// <summary>The rim's width (m).</summary>
        const float Grow = 0.009f;
        readonly List<GameObject> _rim = new List<GameObject>();
        Light _light = null!;
        float _energy, _k;
        static Material? _mat;
        /// <summary>Is it on? (labs)</summary>
        public bool Lit { get; private set; }

        /// <summary>A glow for these objects (each with everything under it), its light at `at` (world).</summary>
        public static AimGlow Make(Transform parent, Vector3 at, float energy, params GameObject?[] on)
        {
            var g = new GameObject("aim_glow").AddComponent<AimGlow>();
            g.transform.SetParent(parent, false);
            g.transform.position = at;
            if (_mat == null)
                _mat = Mats.Outline(Rim, Grow, "aim_rim");
            foreach (var o in on)
                if (o != null)
                    foreach (var mf in o.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh == null || !(mf.GetComponent<MeshRenderer>() is MeshRenderer src) || !src.enabled)
                            continue;
                        var c = new GameObject("rim");
                        // (beside the machine, not under its parts: a part with a child is left out of the casino's static batch)
                        c.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                        c.transform.localScale = mf.transform.lossyScale;
                        c.transform.SetParent(g.transform, true);
                        c.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                        var r = c.AddComponent<MeshRenderer>();
                        var ms = new Material[mf.sharedMesh.subMeshCount];
                        for (int i = 0; i < ms.Length; i++)
                            ms[i] = _mat;
                        r.sharedMaterials = ms;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        c.SetActive(false);
                        g._rim.Add(c);
                    }
            var l = g.gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.72f, 0.38f);
            l.range = 2.2f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.cullingMask = ~(1 << PlanarMirror.HiddenLayer);
            l.enabled = false;
            g._light = l;
            g._energy = energy;
            return g;
        }

        public void Set(bool on)
        {
            Lit = on;
            foreach (var c in _rim)
                if (c != null)
                    c.SetActive(on);
        }

        void Update()
        {
            _k = Mathf.MoveTowards(_k, Lit ? 1f : 0f, Time.deltaTime / (SmuckoDome.Game.Feel.Flashing.Reduced ? 0.6f : 0.125f));
            _light.enabled = _k > 0f;
            _light.intensity = _energy * _k;
        }
    }
}

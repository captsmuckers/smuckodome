using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// Shots and bursts drawn without a flash (the owner's medical safety rule, 2026-12-23). <see cref="Line"/>: where somebody
    /// shoots, one faint line that comes up softly, follows their shots while they keep firing and fades away after: never a
    /// line a shot. <see cref="Blob"/>: a see-through ball that comes up, grows and fades over a second and more. Visual only.
    /// </summary>
    public sealed class CalmFx : MonoBehaviour
    {
        const float LineAlpha = 0.3f, LineUp = 0.4f, LineDown = 0.8f, LineStay = 0.5f, Near = 1.6f;
        const float BlobUp = 0.4f, BlobDown = 0.8f;
        static readonly List<CalmFx> _lines = new List<CalmFx>();
        static readonly List<CalmFx> _blobs = new List<CalmFx>();
        static readonly CalmBudget _bursts = new CalmBudget(2), _puffs = new CalmBudget(6);
        Material? _m;
        Color _c;
        bool _line;
        float _a, _t, _stay, _size, _peak, _width;
        Vector3 _from, _to, _fromNow, _toNow;

        static CalmFx Make(Transform parent, PrimitiveType shape, Color c, string name)
        {
            var g = Mats.Prim(shape);
            g.name = name;
            DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            var f = g.AddComponent<CalmFx>();
            f._c = c;
            f._m = Mats.Unlit(new Color(c.r, c.g, c.b, 0.5f), "calm_fx");   // (see-through: the fade is its alpha)
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = f._m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            f.Paint(0f);
            return f;
        }

        void Paint(float a)
        {
            _a = a;
            if (_m != null)
                _m.color = new Color(_c.r, _c.g, _c.b, a);
        }

        /// <summary>A shot from a to b (Unity space, the parent's): the shooter's line, made or moved.</summary>
        public static void Line(Transform parent, Vector3 a, Vector3 b, Color c, float width = 0.03f)
        {
            _lines.RemoveAll(l => l == null);
            CalmFx? f = null;
            foreach (var l in _lines)
                if (l.transform.parent == parent && (l._from - a).sqrMagnitude < Near * Near)
                    f = l;
            if (f == null)
            {
                if (_lines.Count >= 12)
                    return;
                f = Make(parent, PrimitiveType.Cube, c, "Tracer");
                f._line = true;
                f._width = width;
                f._fromNow = a;
                f._toNow = b;
                _lines.Add(f);
            }
            f._from = a;
            f._to = b;
            f._stay = LineStay;
            f.Place();
        }

        /// <summary>A burst at p (the parent's space), radius r, peak: how solid it gets. One at a time at a spot.</summary>
        public static void Blob(Transform parent, Vector3 p, float r, Color c, float peak = 0.5f, float secs = 1.6f)
        {
            _blobs.RemoveAll(l => l == null);
            foreach (var l in _blobs)
                if (l.transform.parent == parent && (l._from - p).sqrMagnitude < r * r)
                    return;
            if (_blobs.Count >= 24 || !(peak > 0.4f ? _bursts : _puffs).Take(Time.time))
                return;
            var f = Make(parent, PrimitiveType.Sphere, c, "burst");
            f._from = p;
            f._size = r * 2f;
            f._peak = peak;
            f._stay = Mathf.Max(BlobUp + BlobDown, secs);
            f.transform.localPosition = p;
            f.transform.localScale = Vector3.one * f._size * 0.6f;
            _blobs.Add(f);
        }

        void Place()
        {
            var d = _toNow - _fromNow;
            transform.localPosition = (_fromNow + _toNow) * 0.5f;
            if (d.sqrMagnitude > 1e-6f)
                transform.localRotation = Quaternion.LookRotation(d);
            transform.localScale = new Vector3(_width, _width, Mathf.Max(0.01f, d.magnitude));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _t += dt;
            if (_line)
            {
                _stay -= dt;
                float k = 1f - Mathf.Exp(-6f * dt);   // (it swings over to the next shot, it doesn't jump)
                _fromNow = Vector3.Lerp(_fromNow, _from, k);
                _toNow = Vector3.Lerp(_toNow, _to, k);
                Place();
                Paint(Mathf.MoveTowards(_a, _stay > 0f ? LineAlpha : 0f, LineAlpha * dt / (_stay > 0f ? LineUp : LineDown)));
                if (_stay <= 0f && _a <= 0f)
                    Destroy(gameObject);
                return;
            }
            transform.localScale = Vector3.one * _size * Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, _t / _stay));
            Paint(_peak * Mathf.SmoothStep(0f, 1f, _t / BlobUp) * Mathf.SmoothStep(0f, 1f, (_stay - _t) / BlobDown));
            if (_t >= _stay)
                Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_m != null)
                Destroy(_m);
        }
    }
}

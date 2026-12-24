using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// The build ghost (line_tower_wars.gd 2775-2785 _outline, 2933-2956 _ui_ghost, 2986-3002 _make_ghost, 3788-3818
    /// _hl_setup; team_line_tower_wars.gd 2791-2824): the cell's outline (four bars and a faint square, green / red at 0.6),
    /// the rig's level-1 model see-through (unshaded, green / red at 0.62), and its range ring (a white torus at 0.6, radius = the range). Client only.
    /// </summary>
    public sealed class TwGhost
    {
        static readonly Color Ok = new Color(0.3f, 1.0f, 0.4f), No = new Color(1.0f, 0.25f, 0.2f);
        static readonly Color GOk = new Color(0.45f, 1.0f, 0.5f, 0.62f), GNo = new Color(1.0f, 0.3f, 0.25f, 0.62f);
        static Mesh? _torus;
        readonly Transform _parent;
        readonly float _cell;
        GameObject? _hl, _model, _ring;
        Material? _hlMat, _gMat;
        /// <summary>(labs) what shows: the outline, the model, the ring and its radius, green or red.</summary>
        public bool OutlineOn, ModelOn, RingOn, IsOk;
        public float RingR;
        public Vec3 At;
        /// <summary>Which rig (RatRigs.Get).</summary>
        public (int Crew, int Slot, int Lv) Rig = (0, 0, 1);
        (int, int, int) _made = (-1, 0, 0);

        public TwGhost(Transform parent, float cell)
        {
            _parent = parent;
            _cell = cell;
        }

        static GameObject Box(Transform p, Vector3 size, Vector3 pos, Material m)
        {
            var g = Mats.Prim(PrimitiveType.Cube);
            var col = g.GetComponent<Collider>();
            if (col != null)
                Object.DestroyImmediate(col);   // (never in the physics)
            g.transform.SetParent(p, false);
            g.transform.localScale = size;
            g.transform.localPosition = pos;
            var r = g.GetComponent<Renderer>();
            r.enabled = true;
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        void Make()
        {
            if (_hl != null)
                return;
            _hlMat = Mats.Unlit(new Color(Ok.r, Ok.g, Ok.b, 0.6f));
            _gMat = Mats.Unlit(GOk, null, true);
            _hl = new GameObject("GhostOutline");
            _hl.transform.SetParent(_parent, false);
            float c = _cell;
            // (Godot box sizes x, y, z; Unity's z is Godot's -z: the bars are symmetric)
            Box(_hl.transform, new Vector3(c, 0.04f, 0.1f), new Vector3(0, 0, -c * 0.5f), _hlMat);
            Box(_hl.transform, new Vector3(c, 0.04f, 0.1f), new Vector3(0, 0, c * 0.5f), _hlMat);
            Box(_hl.transform, new Vector3(0.1f, 0.04f, c), new Vector3(-c * 0.5f, 0, 0), _hlMat);
            Box(_hl.transform, new Vector3(0.1f, 0.04f, c), new Vector3(c * 0.5f, 0, 0), _hlMat);
            Box(_hl.transform, new Vector3(c * 0.9f, 0.01f, c * 0.9f), Vector3.zero, _hlMat);
            _model = new GameObject("GhostModel");
            _model.transform.SetParent(_parent, false);
            _ring = new GameObject("GhostRing");
            _ring.transform.SetParent(_parent, false);
            _torus ??= Shapes.Torus(0.96f, 1.0f, 48, 6);
            _ring.AddComponent<MeshFilter>().sharedMesh = _torus;
            var rr = _ring.AddComponent<MeshRenderer>();
            rr.sharedMaterial = Mats.Unlit(new Color(1, 1, 1, 0.6f));
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Show it on the cell centred at `at` (Godot world, ground level): ok = green, the model (if model), the
        /// ring of radius rng (0: none).</summary>
        public void Show(Vec3 at, bool ok, bool model, float rng)
        {
            At = at;
            IsOk = ok;
            OutlineOn = true;
            ModelOn = model;
            RingOn = rng > 0f;
            RingR = rng;
            if (!Build.Draws)
                return;
            Make();
            var u = at.ToUnity();
            _hl!.transform.localPosition = u + new Vector3(0, 0.05f, 0);
            _hl.SetActive(true);
            var c = ok ? Ok : No;
            _hlMat!.color = new Color(c.r, c.g, c.b, 0.6f);
            _model!.transform.localPosition = u + new Vector3(0, 0.02f, 0);
            if (model && _made != Rig)
            {
                _made = Rig;
                foreach (Transform c0 in _model.transform)
                    Object.Destroy(c0.gameObject);
                var look = RatRigs.Get(Rig.Crew, Rig.Slot, Rig.Lv);
                _model.transform.localScale = Vector3.one * (_cell / 1.3f);
                RatMesh.Put(_model.transform, look.Base, Vector3.zero, "base", false, _gMat);
                if (look.Head != null)
                    RatMesh.Put(_model.transform, look.Head, look.Pivot, "head", false, _gMat).transform.localRotation = Quaternion.Euler(0, Rig.Crew == 0 && Rig.Slot == 4 ? 0f : 180f, 0);
            }
            _model.SetActive(model);
            _gMat!.color = ok ? GOk : GNo;
            _ring!.SetActive(RingOn);
            if (RingOn)
            {
                _ring.transform.localScale = new Vector3(rng, 1f, rng);
                _ring.transform.localPosition = u + new Vector3(0, 0.07f, 0);
            }
        }

        public void Hide()
        {
            OutlineOn = ModelOn = RingOn = false;
            _hl?.SetActive(false);
            _model?.SetActive(false);
            _ring?.SetActive(false);
        }
    }
}

using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.Rendering;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// What you can't see of the casino isn't drawn (2026-12-23): its four rooms only meet in three doorways, and a camera's cone reaches through walls.
    /// From the Rec Room, looking back, all of the main room and LILITH'S lounge were drawn behind the wall.
    /// - The room the camera is in is drawn as ever. Of another room only what lies behind a doorway as seen from the camera (the cone from the eye
    ///   through the doorway's edges, through a second doorway too), in groups of a few metres. A camera in no room, or in a doorway: everything.
    /// - The rooms' own lamps go out when nothing they reach is in a room that's seen (OpenGL keeps 32 lights in a picture).
    /// Only parts that are there from the start, stay where they are and lie in one room are taken: what comes later, moves or hides itself (Lilith, her bar,
    /// players, props) is drawn as before. Looks only; it changes nothing but Renderer.forceRenderingOff and the lamps' switch. <c>--no-room-sight</c>: off.
    /// </summary>
    public sealed class RoomSight : MonoBehaviour
    {
        const int Main = 0, Rec = 1, Back = 2, Lounge = 3, Rooms = 4;
        /// <summary>A group's size on the floor (m).</summary>
        const float Cell = 3.5f;
        public static readonly bool Off = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "--no-room-sight") >= 0;

        sealed class Group
        {
            public Bounds Box;
            public bool Shown = true;
            public readonly List<(Renderer R, Vector3 At)> Parts = new List<(Renderer, Vector3)>();
        }

        /// <summary>A doorway: the rooms it joins, its box (the wall's thickness and a little more).</summary>
        readonly struct Door
        {
            public readonly int A, B;
            public readonly Bounds Box;
            public Door(int a, int b, Bounds box) { A = a; B = b; Box = box; }
        }

        readonly Bounds[] _room = new Bounds[Rooms];
        readonly List<Group>[] _groups = { new List<Group>(), new List<Group>(), new List<Group>(), new List<Group>() };
        readonly List<(Light L, int Reach)> _lamps = new List<(Light, int)>();
        Door[] _doors = System.Array.Empty<Door>();
        readonly Plane[] _view = new Plane[6], _one = new Plane[4], _two = new Plane[4];
        Transform _root = null!;
        int _kids = -1;
        float _still;
        bool _ready;
        readonly bool[] _sees = new bool[Rooms];
        /// <summary>Labs: groups hidden in the last picture, and all.</summary>
        public int Hidden, All;

        static Bounds Box(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var b = new Bounds();
            b.SetMinMax(L.At(new Vec3(x0, y0, z1)).ToUnity(), L.At(new Vec3(x1, y1, z0)).ToUnity());   // (Godot's z runs the other way)
            return b;
        }

        public static void Watch(Transform root)
        {
            if (Off || !SmuckoDome.Game.World.Build.Draws)
                return;
            var g = new GameObject("room sight");
            g.transform.SetParent(root, false);
            g.AddComponent<RoomSight>()._root = root;
        }

        void Awake()
        {
            float hx = L.Half.X, hz = L.Half.Y, top = CasinoRoom.CeilH + 0.6f;
            _room[Main] = Box(-hx, hx, -1.6f, top, -hz, hz);
            _room[Rec] = Box(L.WingLo.X, L.WingHi.X, -1.6f, top, L.WingLo.Y, L.WingHi.Y);
            _room[Back] = Box(L.BackLo.X, L.BackHi.X, -1.6f, top, L.BackLo.Y, L.BackHi.Y);
            _room[Lounge] = Box(CasinoRoom.LoungeX0, CasinoRoom.LoungeX1, -1.6f, top, CasinoRoom.LoungeZ0, CasinoRoom.LoungeZ1);
            const float o = 0.12f;
            _doors = new[]
            {
                new Door(Main, Rec, Box(CasinoRoom.ArchX0 - o, CasinoRoom.ArchX1 + o, -0.1f, CasinoRoom.ArchH + o, hz - o, L.WingLo.Y + o)),
                new Door(Main, Back, Box(CasinoRoom.BdoorX0 - o, CasinoRoom.BdoorX1 + o, -0.1f, CasinoRoom.BdoorH + o, hz - o, L.BackLo.Y + o)),
                new Door(Main, Lounge, Box(hx - o, CasinoRoom.LoungeX0 + o, -0.1f, CasinoRoom.LdoorH + 1.0f, CasinoRoom.LdoorZ0 - o, CasinoRoom.LdoorZ1 + o)),
            };
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Look;

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Look;
            ShowAll();
        }

        void Update()
        {
            if (_ready)
                Moved();
            if (_ready || _root == null)
                return;
            // (a client builds the casino over many frames: once nothing has been added for a second)
            if (_root.childCount != _kids)
            {
                _kids = _root.childCount;
                _still = 0f;
                return;
            }
            _still += Time.unscaledDeltaTime;
            if (_still < 1f)
                return;
            _ready = true;
            Take();
        }

        /// <summary>A part that has moved (a snail, a ball, a pull) isn't its group's any more: always drawn from then on. A few groups a frame.</summary>
        void Moved()
        {
            for (int n = 0; n < 5 && All > 0; n++)
            {
                _next = (_next + 1) % All;
                int i = _next, room = 0;
                while (i >= _groups[room].Count)
                    i -= _groups[room++].Count;
                var g = _groups[room][i];
                for (int k = g.Parts.Count - 1; k >= 0; k--)
                {
                    var (r, at) = g.Parts[k];
                    if (r != null && (r.transform.position - at).sqrMagnitude < 1e-4f)
                        continue;
                    if (r != null && !g.Shown)
                        r.forceRenderingOff = false;
                    g.Parts.RemoveAt(k);
                }
            }
        }

        int _next;

        void Take()
        {
            var cells = new Dictionary<(int, int, int), Group>();
            var her = Lilith.Current;
            foreach (var r in _root.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.forceRenderingOff || !r.enabled || Skipped(r.transform, her != null ? her.transform : null))
                    continue;
                var b = r.bounds;
                int room = -1;
                for (int i = 0; i < Rooms; i++)
                {
                    var w = _room[i];
                    w.Expand(0.5f);
                    if (w.Contains(b.min) && w.Contains(b.max))
                    {
                        room = room < 0 ? i : -2;   // (in the wall between two: always drawn)
                    }
                }
                // (the main room's walls and ceiling stay: the lounge's own wall in front of them has a slit under its ceiling, and a bright line there is
                // worse than a few big pieces drawn for nothing)
                if (room < 0 || room == Main && (b.size.y > 2f || b.min.y > CasinoRoom.CeilH - 1.6f))
                    continue;
                // (a big part is a group of its own)
                bool big = Mathf.Max(b.size.x, b.size.z) > Cell * 2f;
                var key = (room, Mathf.FloorToInt(b.center.x / Cell), Mathf.FloorToInt(b.center.z / Cell));
                if (big || !cells.TryGetValue(key, out var g))
                {
                    g = new Group { Box = b };
                    _groups[room].Add(g);
                    if (!big)
                        cells[key] = g;
                }
                g.Box.Encapsulate(b);
                g.Parts.Add((r, r.transform.position));
            }
            foreach (var l in _root.GetComponentsInChildren<Light>())
                if (l.enabled && !Skipped(l.transform, her != null ? her.transform : null) && (l.name == "light" || l.name == "pool" || l.name == "floor_fill" || l.name == "bar_spot"))
                {
                    int reach = 0;
                    for (int i = 0; i < Rooms; i++)
                        if ((_room[i].ClosestPoint(l.transform.position) - l.transform.position).sqrMagnitude < l.range * l.range)
                            reach |= 1 << i;
                    _lamps.Add((l, reach));
                }
            foreach (var g in _groups)
                All += g.Count;
        }

        /// <summary>Things that hide parts of themselves by the same switch: Lilith, her bar.</summary>
        bool Skipped(Transform t, Transform? her)
        {
            for (; t != null && t != _root; t = t.parent)
                if (t == her || t.name == "bar" || t.name == "lounge")
                    return true;
            return false;
        }

        void Look(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (!_ready || cam.cameraType != CameraType.Game || cam.name.StartsWith("mirror", System.StringComparison.OrdinalIgnoreCase) || (cam.cullingMask & 1) == 0)
                return;
            var eye = cam.transform.position;
            int at = -1;
            for (int i = 0; i < Rooms; i++)
                if (_room[i].Contains(eye))
                    at = i;
            foreach (var d in _doors)
            {
                var near = d.Box;
                near.Expand(0.5f);
                if (near.Contains(eye))
                    at = -1;
            }
            Hidden = 0;
            if (at < 0)
            {
                ShowAll();
                return;
            }
            GeometryUtility.CalculateFrustumPlanes(cam, _view);
            for (int i = 0; i < Rooms; i++)
                _sees[i] = i == at;
            for (int i = 0; i < Rooms; i++)
                if (i != at && !Direct(at, i))
                    Through(eye, at, i);
            foreach (var g in _groups[at])
                Show(g, true);
            int seen = 0;
            for (int i = 0; i < Rooms; i++)
                if (_sees[i])
                    seen |= 1 << i;
            foreach (var (l, reach) in _lamps)
                if (l != null && l.enabled != ((reach & seen) != 0))
                    l.enabled = !l.enabled;

            // next door: the cone through the doorway between
            bool Direct(int from, int to)
            {
                foreach (var d in _doors)
                    if (d.A == from && d.B == to || d.B == from && d.A == to)
                    {
                        _sees[to] = GeometryUtility.TestPlanesAABB(_view, d.Box);
                        if (_sees[to])
                            Cone(eye, d.Box, _one);
                        foreach (var g in _groups[to])
                            Show(g, _sees[to] && GeometryUtility.TestPlanesAABB(_one, g.Box));
                        return true;
                    }
                return false;
            }
        }

        /// <summary>A room two doorways away (the main room between).</summary>
        void Through(Vector3 eye, int from, int to)
        {
            Bounds a = default, b = default;
            foreach (var d in _doors)
            {
                if (d.B == from)
                    a = d.Box;
                if (d.B == to)
                    b = d.Box;
            }
            bool sees = GeometryUtility.TestPlanesAABB(_view, a) && GeometryUtility.TestPlanesAABB(_view, b);
            if (sees)
            {
                Cone(eye, a, _one);
                sees = GeometryUtility.TestPlanesAABB(_one, b);
                Cone(eye, b, _two);
            }
            _sees[to] = sees;
            foreach (var g in _groups[to])
                Show(g, sees && GeometryUtility.TestPlanesAABB(_one, g.Box) && GeometryUtility.TestPlanesAABB(_two, g.Box));
        }

        /// <summary>The four planes from the eye along a doorway's box, facing in: the narrowest pair upright and the narrowest pair lying that have all
        /// of the box between them.</summary>
        static void Cone(Vector3 eye, Bounds box, Plane[] p)
        {
            var mid = box.center - eye;
            var yaw = Quaternion.LookRotation(new Vector3(mid.x, 0f, mid.z), Vector3.up);
            var back = Quaternion.Inverse(yaw);
            float l = float.MaxValue, r = float.MinValue, d = float.MaxValue, u = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var c = back * (box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)) - eye);
                float z = Mathf.Max(c.z, 0.05f);
                l = Mathf.Min(l, c.x / z); r = Mathf.Max(r, c.x / z);
                d = Mathf.Min(d, c.y / z); u = Mathf.Max(u, c.y / z);
            }
            p[0] = new Plane(yaw * new Vector3(1f, 0f, -l).normalized, eye);
            p[1] = new Plane(yaw * new Vector3(-1f, 0f, r).normalized, eye);
            p[2] = new Plane(yaw * new Vector3(0f, 1f, -d).normalized, eye);
            p[3] = new Plane(yaw * new Vector3(0f, -1f, u).normalized, eye);
        }

        void Show(Group g, bool on)
        {
            if (!on)
                Hidden++;
            if (g.Shown == on)
                return;
            g.Shown = on;
            foreach (var (r, _) in g.Parts)
                if (r != null)
                    r.forceRenderingOff = !on;
        }

        void ShowAll()
        {
            foreach (var room in _groups)
                foreach (var g in room)
                    Show(g, true);
            foreach (var (l, _) in _lamps)
                if (l != null)
                    l.enabled = true;
        }
    }
}

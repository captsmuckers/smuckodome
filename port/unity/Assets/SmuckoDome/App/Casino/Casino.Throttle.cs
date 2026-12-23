using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using SmuckoDome.Game;
using UnityEngine;
using UnityEngine.Rendering;
using Bld = SmuckoDome.Game.World.Build;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// P4-CAS-18 (S-SUBLVL): SMUCKO'S built a part at a time.
    /// - casino.gd:107-155 build / run_step / build_steps: the build as [name, step] parts in order (the room's parts, the
    ///   board, the card faces, every table on its own, then the batch's own parts). The server, a host and the labs run
    ///   them all at once (<see cref="Build"/>, CasinoArea.Make); a client runs them BuildBudgetMs of work a frame behind
    ///   the fade (<see cref="CasinoArea.MakeAsync"/> / BuildSome, casino_area.gd:244-311): its casino is the area's (it
    ///   ticks, gets messages and tells the server it's ready) only once the last part ran.
    /// - casino.gd:1273-1345 _throttle (client): a table more than NearM from the camera, that I'm not playing, runs its
    ///   ClientTick every FarEvery frames with the time added up.
    /// - batch.gd: the static parts are batched (<see cref="CasinoBatch"/>), in parts of their own.
    /// Godot's "vision" (Unity: a field) and "occluders" (off unless --casino-occlusion) parts have nothing to build here.
    /// </summary>
    public sealed partial class Casino
    {
        /// <summary>One build part (casino.gd build_steps' [name, callable]).</summary>
        public readonly struct BuildStep
        {
            public readonly string Name;
            public readonly Action Run;
            public BuildStep(string name, Action run) { Name = name; Run = run; }
        }

        /// <summary>casino.gd:104 build_prof: [part, ms] per part run.</summary>
        public readonly List<(string Name, double Ms)> BuildProf = new List<(string, double)>();
        /// <summary>The batcher of this build (null: none: a dedicated server, --no-batch, a lab's direct copy).</summary>
        public CasinoBatch? Batcher;
        public int StepsRun;

        /// <summary>casino.gd:109-113 build: it all now (the server, a host, labs).</summary>
        public void Build()
        {
            var steps = BuildSteps();
            for (int i = 0; i < steps.Count; i++)   // (the batch part adds its own parts at the end while it runs)
                RunStep(steps[i]);
        }

        /// <summary>casino.gd:116-121 run_step: one part, noting what it cost.</summary>
        public void RunStep(BuildStep st)
        {
            var t0 = Stopwatch.StartNew();
            st.Run();
            StepsRun++;
            BuildProf.Add((st.Name, t0.Elapsed.TotalMilliseconds));
        }

        /// <summary>casino.gd:125-137 build_steps.</summary>
        public List<BuildStep> BuildSteps()
        {
            BuildProf.Clear();
            StepsRun = 0;
            var o = new List<BuildStep>();
            foreach (var st in CasinoRoom.BuildSteps(Root))
                o.Add(new BuildStep("layout." + st.Name, st.Run));
            o.Add(new BuildStep("board+buttons+fair", BuildBoard));   // (Btn and Fair are made with the Casino)
            for (int k = -1; k < 52; k += 9)
            {
                int from = k;
                o.Add(new BuildStep("cards" + (k + 1), () => WarmCards(from)));
            }
            o.Add(new BuildStep("slots", () => AddTable(Slots = new SlotsTable())));
            o.Add(new BuildStep("roulette", () => AddTable(Roulette = new RouletteTable())));
            o.Add(new BuildStep("cage", () => AddTable(Cage = new CageTable())));
            o.Add(new BuildStep("cashier", () => AddTable(Cashier = new CashierTable())));
            o.Add(new BuildStep("craps", () => AddTable(Craps = new CrapsTable())));
            o.Add(new BuildStep("spin", () => AddTable(Spin = new SpinTable())));
            o.Add(new BuildStep("derby", () => AddTable(Derby = new DerbyTable())));
            o.Add(new BuildStep("pachinko", () => AddTable(Pachinko = new PachinkoTable())));
            o.Add(new BuildStep("pegdrop", () => AddTable(PegDrop = new PegdropTable())));
            o.Add(new BuildStep("bar", () => AddTable(Bar = new BarTable())));
            o.Add(new BuildStep("cigars", () => AddTable(Cigars = new CigarsTable())));
            o.Add(new BuildStep("lounge", () => AddTable(Lounge = new LoungeTable())));
            o.Add(new BuildStep("pool", () => AddTable(Pool = new PoolTable())));
            o.Add(new BuildStep("darts", () => AddTable(Darts = new DartsTable())));
            o.Add(new BuildStep("blackjack", () => AddTable(Blackjack = new BlackjackTable())));
            o.Add(new BuildStep("stage", () => AddTable(Stage = new StageTable())));
            o.Add(new BuildStep("poker", () => AddTable(Poker = new HoldemTable())));
            o.Add(new BuildStep("hilo", () => AddTable(Hilo = new HiloTable())));
            o.Add(new BuildStep("balloon", () => AddTable(Balloon = new BalloonTable())));
            o.Add(new BuildStep("keno", () => AddTable(Keno = new KenoTable())));
            o.Add(new BuildStep("climb", () => AddTable(Climb = new ClimbTable())));
            o.Add(new BuildStep("cross", () => AddTable(Cross = new CrossTable())));
            o.Add(new BuildStep("pinball", () => AddTable(Pinball = new PinballTable())));
            o.Add(new BuildStep("batch", () => BatchSteps(o)));
            return o;
        }

        /// <summary>casino.gd:145-149 _batch_steps: the batch's parts go on the end of the list being run.</summary>
        void BatchSteps(List<BuildStep> o)
        {
            if (Game.Roster.Dedicated || !CasinoBatch.Enabled || Area.LabNoBatch)
                return;
            Batcher = new CasinoBatch(this);
            o.AddRange(Batcher.Steps());
        }

        /// <summary>casino.gd:222-228 _warm_cards: the card faces made once, in a part of their own (not inside whichever
        /// table deals first), nine at a time (each is composed in code: Card.FaceMaterial).</summary>
        static void WarmCards(int from)
        {
            if (!Bld.Draws)
                return;
            for (int c = from; c < Math.Min(52, from + 9); c++)
                Card.FaceMaterial(c);
        }

        // ------------------------------------------------------------------ the far tables (client)

        public const double NearM = 9.0;
        public const int FarEvery = 4;
        /// <summary>casino.gd:1279 SELF_PROCESSING: tables that switch their own processing (never throttled).</summary>
        static readonly HashSet<Type> SelfProcessing = new HashSet<Type> { typeof(BlackjackTable), typeof(HoldemTable) };
        public bool ThrottleOn = true;
        readonly Dictionary<CasinoTable, double> _far = new Dictionary<CasinoTable, double>();
        readonly Dictionary<CasinoTable, Vec3> _centers = new Dictionary<CasinoTable, Vec3>();
        int _thrK;
        /// <summary>Labs: table ticks skipped as far (this peer).</summary>
        public int FarSkips;

        /// <summary>casino.gd:1284-1312 _throttle: every table ticks each frame, except on a client a far one (more than
        /// NearM from the camera, not the one I'm at or sat at), which ticks every FarEvery frames with the time added up,
        /// and catches up the frame it comes near.</summary>
        void TickTables(double dt)
        {
            var cam = Mode.LocalCam();
            if (Game.Net.IsServer || !ThrottleOn || cam == null)
            {
                foreach (var t in Tables.Values())
                    t.ClientTick(dt);
                return;
            }
            if (_centers.Count == 0)
                FindCenters();
            var eye = cam.Value.O;
            string mine = Btn.At?.Tid ?? "";
            string seat = Me.SeatTid;
            _thrK++;
            int idx = -1;
            foreach (var t in Tables.Values())
            {
                idx++;
                if (!_centers.TryGetValue(t, out var at))
                {
                    t.ClientTick(dt);
                    continue;
                }
                bool near = Vec3.Distance(eye, at) < NearM || t.Id == mine || (seat != "" && seat == t.Id);
                if (near)
                {
                    if (_far.TryGetValue(t, out var left))
                    {
                        _far.Remove(t);
                        t.ClientTick(left);   // (catch up, this frame's time with it)
                    }
                    else
                        t.ClientTick(dt);
                    continue;
                }
                _far[t] = _far.TryGetValue(t, out var acc) ? acc + dt : dt;
                if ((_thrK + idx) % FarEvery == 0)
                {
                    t.ClientTick(_far[t]);
                    _far[t] = 0.0;
                }
                else
                    FarSkips++;
            }
        }

        /// <summary>casino.gd:1315-1326 _find_centers: the middle of each table's buttons.</summary>
        void FindCenters()
        {
            var sum = new Dictionary<string, (Vec3 S, int N)>();
            foreach (var k in Btn.All.Keys())
            {
                var p = Btn.PosOf(k);
                if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z))
                    continue;
                string tid = Btn.All[k].Tid;
                var s = sum.TryGetValue(tid, out var x) ? x : (Vec3.Zero, 0);
                sum[tid] = (s.Item1 + p, s.Item2 + 1);
            }
            foreach (var t in Tables.Values())
            {
                if (SelfProcessing.Contains(t.GetType()) || !sum.TryGetValue(t.Id, out var e))
                    continue;
                var m = t.GetType().GetMethod(nameof(CasinoTable.ClientTick), new[] { typeof(double) });
                if (m == null || m.DeclaringType == typeof(CasinoTable))
                    continue;   // (no client tick of its own: nothing to throttle)
                _centers[t] = e.S / e.N;
            }
        }
    }

    public static partial class CasinoRoom
    {
        /// <summary>layout.gd:272-277 build_steps: the room as parts a client builds over several frames (BuildAll runs them
        /// all at once).</summary>
        public static List<Casino.BuildStep> BuildSteps(Transform m) => new List<Casino.BuildStep>
        {
            new Casino.BuildStep("room", () => Room(m)),
            new Casino.BuildStep("reflections", () => Mirrored(m)),
            new Casino.BuildStep("stairs", () => Stairs(m)),
            new Casino.BuildStep("lounge", () => BuildLounge(m)),   // (THE LOUNGE: LILITH'S own room, CasinoRoom.Lounge.cs)
            new Casino.BuildStep("bar", () => { BuildBar(m); PoolCorner(m); BarLights(m); }),
            new Casino.BuildStep("slots", () => Slots(m)),
            new Casino.BuildStep("roulette", () => Roulette(m)),
            new Casino.BuildStep("corners", () => Corners(m)),
            new Casino.BuildStep("wing", () => BuildWing(m)),   // (THE REC ROOM)
            new Casino.BuildStep("back_room", () => BuildBackRoom(m)),   // (THE BACK ROOM: craps and the Snail Derby)
        };

        /// <summary>What the brass and the lacquer mirror in the three rooms (CasinoKit.Reflections; THE LOUNGE has its own mood).</summary>
        static void Mirrored(Transform m)
        {
            foreach (var (lo, hi) in new[] { (-L.Half, L.Half), (L.WingLo, L.WingHi), (L.BackLo, L.BackHi) })
                CasinoKit.Reflections(m, C + new Vec3((lo.X + hi.X) * 0.5f, 5f, (lo.Y + hi.Y) * 0.5f), new Vec3(hi.X - lo.X + 0.3f, 12f, hi.Y - lo.Y + 0.3f));
        }
    }

    public sealed partial class CasinoArea
    {
        /// <summary>casino_area.gd:250 BUILD_BUDGET_MS.</summary>
        public const double BuildBudgetMs = 6.0;
        Casino? _building;
        List<Casino.BuildStep>? _steps;
        int _stepI;
        readonly Stopwatch _buildWall = new Stopwatch();
        /// <summary>Client, the last build (labs; casino_area.gd entry_prof): frames it took, its wall time, and per frame
        /// the work done and the work done before that frame's last part (under the budget, or the frame would have
        /// stopped before it).</summary>
        public int BuildFrames;
        public double BuildWallMs;
        public readonly List<double> FrameMs = new List<double>(), FrameMsBeforeLast = new List<double>();
        public readonly List<int> FrameSteps = new List<int>();
        /// <summary>Labs: build the client's copy in one go (Make) instead of a part a frame; and without the batch.</summary>
        public bool LabDirect, LabNoBatch;
        /// <summary>A client's copy is being built (not yet the area's casino).</summary>
        public bool Building => _building != null;

        /// <summary>casino_area.gd:257-283 _make_async: start the client's copy (not processing, not the area's casino until
        /// it's done).</summary>
        internal void MakeAsync()
        {
            if (Casino != null || _building != null)
                return;
            if (_dying != null)
            {
                FreeCopy(_dying);   // (back down before the old one went: a fresh one, with the server's state)
                _dying = null;
            }
            var c = new Casino(_m, this);
            _building = c;
            _steps = c.BuildSteps();
            _stepI = 0;
            BuildFrames = 0;
            FrameMs.Clear();
            FrameMsBeforeLast.Clear();
            FrameSteps.Clear();
            _buildWall.Restart();
        }

        /// <summary>casino_area.gd:286-311 _build_some: parts until BUILD_BUDGET_MS of work this frame; the last part makes
        /// it the area's casino.</summary>
        internal void BuildSome()
        {
            var c = _building;
            if (c == null)
                return;
            if (c.Root == null || _steps == null)
            {
                _building = null;
                _steps = null;
                return;
            }
            var t0 = Stopwatch.StartNew();
            double before = 0.0;
            int n = 0;
            while (_stepI < _steps.Count)
            {
                before = t0.Elapsed.TotalMilliseconds;
                c.RunStep(_steps[_stepI++]);
                n++;
                if (t0.Elapsed.TotalMilliseconds >= BuildBudgetMs)
                    break;
            }
            BuildFrames++;
            FrameMs.Add(t0.Elapsed.TotalMilliseconds);
            FrameMsBeforeLast.Add(before);
            FrameSteps.Add(n);
            if (_stepI < _steps.Count)
                return;
            _building = null;
            _steps = null;
            Casino = c;
            double work = 0.0;
            foreach (var e in c.BuildProf)
                work += e.Ms;
            LoadMs = work;
            Loads++;
            BuildWallMs = _buildWall.Elapsed.TotalMilliseconds;
        }

        /// <summary>casino_area.gd:315-320 _drop_building: a half-built casino we no longer want.</summary>
        void DropBuilding()
        {
            if (_building != null)
                FreeCopy(_building);
            _building = null;
            _steps = null;
        }
    }

    /// <summary>
    /// scripts/lobby/casino/batch.gd (perf 2026-12-07): static batching for SMUCKO'S, after the build, in build parts of
    /// its own (held, ScanParts scans, FoldParts folds). Godot folds each loose part into a MultiMesh per (anchor, mesh,
    /// material look); Unity's equivalent is static batching under the anchor: the loose parts of each anchor share one
    /// material per look (same shader, keywords and every property value, the colour included) and are combined with
    /// StaticBatchingUtility.Combine(parts, anchor), so the anchor can still move (and hide) them. Renderers, colliders and
    /// GameObjects all stay where they are: collision is untouched, a part can still be hidden on its own.
    /// A part is left alone when anything could change it later, as batch.gd: a script holds it (or a node between it
    /// and its anchor; Unity: any field of the casino, its tables, buttons and helpers, at any depth of collections,
    /// helper objects and closures, or of a MonoBehaviour under the root), it isn't a plain Build part (named, has
    /// children, other components than mesh / renderer / collider), it's hidden, or its material is held. The anchor is
    /// the nearest ancestor that isn't such a loose wrapper.
    /// Nothing draws on a dedicated server, so no batch there (batch.gd steps_for); with nothing to draw (-batchmode) the
    /// plan still runs (labs read it) and the fold combines nothing. --no-batch switches it off.
    /// </summary>
    public sealed class CasinoBatch
    {
        public const int ScanParts = 8, FoldParts = 4;
        public static bool Enabled = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-batch") < 0;
        const int MaxDepth = 8;
        static readonly HashSet<string> PlainNames = new HashSet<string> { "box", "cyl", "ball", "collider" };
        static readonly Dictionary<string, Material> SharedMats = new Dictionary<string, Material>();

        readonly Casino _c;
        readonly Transform _root;
        readonly HashSet<int> _held = new HashSet<int>();
        readonly List<Transform> _parts = new List<Transform>();
        readonly Dictionary<Transform, List<GameObject>> _groups = new Dictionary<Transform, List<GameObject>>();
        readonly List<Transform> _anchors = new List<Transform>();
        readonly HashSet<Material> _keepMats = new HashSet<Material>();
        /// <summary>Stats (batch.gd stats): meshes seen, candidates, parts in a group of 2+ (planned), parts combined,
        /// groups combined, shared materials made, ms of work.</summary>
        public int Meshes, Candidates, Planned, Batched, Groups, Combined, HeldN;
        public double Ms;
        /// <summary>Labs: every part planned into a batch, and its anchor.</summary>
        public readonly List<(GameObject Part, Transform Anchor)> Folded = new List<(GameObject, Transform)>();

        public CasinoBatch(Casino c)
        {
            _c = c;
            _root = c.Root;
        }

        /// <summary>batch.gd:33-44 steps_for.</summary>
        public List<Casino.BuildStep> Steps()
        {
            var o = new List<Casino.BuildStep> { new Casino.BuildStep("batch.held", StepHeld) };
            for (int i = 0; i < ScanParts; i++)
            {
                int k = i;
                o.Add(new Casino.BuildStep("batch.scan" + i, () => StepScan(k)));
            }
            for (int i = 0; i < FoldParts; i++)
            {
                int k = i;
                o.Add(new Casino.BuildStep("batch.fold" + i, () => StepFold(k)));
            }
            return o;
        }

        void Timed(Stopwatch t0) => Ms += t0.Elapsed.TotalMilliseconds;

        public bool IsHeld(UnityEngine.Object o) => o != null && _held.Contains(o.GetInstanceID());

        void StepHeld()
        {
            var t0 = Stopwatch.StartNew();
            if (_root != null)
            {
                var seen = new HashSet<object>(RefEq.I);
                ScanObj(_c, seen, 0);
                foreach (var mb in _root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null)
                        ScanObj(mb, seen, 0);
                HeldN = _held.Count;
                foreach (Transform ch in _root)
                    _parts.Add(ch);
            }
            Timed(t0);
        }

        void StepScan(int part)
        {
            var t0 = Stopwatch.StartNew();
            var stack = new List<Transform>();
            for (int i = 0; i < _parts.Count; i++)
                if (i % ScanParts == part && _parts[i] != null)
                    stack.Add(_parts[i]);
            while (stack.Count > 0)
            {
                var n = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                if (n == null || !n.gameObject.activeSelf)
                    continue;   // (hidden: whatever shows it again later must find it as it is)
                foreach (Transform ch in n)
                    stack.Add(ch);
                if (!n.TryGetComponent<MeshFilter>(out var mf))
                    continue;
                Meshes++;
                var anchor = Candidate(n, mf);
                if (anchor == null)
                {
                    if (n.TryGetComponent<Renderer>(out var r))
                        foreach (var m in r.sharedMaterials)
                            if (m != null)
                                _keepMats.Add(m);
                    continue;
                }
                Candidates++;
                if (!_groups.TryGetValue(anchor, out var g))
                {
                    _groups[anchor] = g = new List<GameObject>();
                    _anchors.Add(anchor);
                }
                g.Add(n.gameObject);
            }
            Timed(t0);
        }

        void StepFold(int part)
        {
            var t0 = Stopwatch.StartNew();
            for (int i = 0; i < _anchors.Count; i++)
            {
                if (i % FoldParts != part)
                    continue;
                var anchor = _anchors[i];
                var parts = _groups[anchor];
                parts.RemoveAll(p => p == null);
                if (parts.Count < 2 || anchor == null)
                    continue;
                Planned += parts.Count;
                foreach (var p in parts)
                    Folded.Add((p, anchor));
                Fold(anchor, parts);
            }
            if (part == FoldParts - 1)
            {
                _groups.Clear();
                _anchors.Clear();
                _held.Clear();
                _parts.Clear();
                _keepMats.Clear();
            }
            Timed(t0);
        }

        /// <summary>batch.gd:247-290 _fold: one look per material signature, then the anchor's static batch.</summary>
        void Fold(Transform anchor, List<GameObject> parts)
        {
            if (!Bld.Draws)
                return;   // (nothing draws: no renderers to combine)
            var uses = new Dictionary<Material, int>();
            foreach (var p in parts)
            {
                var m = p.GetComponent<Renderer>().sharedMaterial;
                uses[m] = uses.TryGetValue(m, out var k) ? k + 1 : 1;
            }
            var gos = new List<GameObject>(parts.Count);
            foreach (var p in parts)
            {
                var r = p.GetComponent<Renderer>();
                var old = r.sharedMaterial;
                string sig = Sig(old);
                if (!SharedMats.TryGetValue(sig, out var shared) || shared == null)
                {
                    SharedMats[sig] = shared = new Material(old);
                    shared.name = "casino batch " + SharedMats.Count;
                }
                if (old != shared)
                {
                    r.sharedMaterial = shared;
                    // (the part's own copy, made by Renderer.material when it was built: nothing else draws with it)
                    if (uses[old] == 1 && !_keepMats.Contains(old) && old.name.EndsWith(" (Instance)", StringComparison.Ordinal))
                        UnityEngine.Object.Destroy(old);
                }
                gos.Add(p);
            }
            StaticBatchingUtility.Combine(gos.ToArray(), anchor.gameObject);
            Batched += gos.Count;
            Combined++;
        }

        /// <summary>batch.gd:175-198 _candidate: the part's anchor if it can be batched, else null.</summary>
        Transform? Candidate(Transform t, MeshFilter mf)
        {
            if (!Loose(t) || t.childCount > 0)
                return null;
            var mesh = mf.sharedMesh;
            if (mesh == null || mesh.subMeshCount != 1 || !mesh.isReadable)
                return null;
            var r = t.GetComponent<Renderer>();
            if (Bld.Draws)
            {
                if (r == null || !r.enabled || r.isPartOfStaticBatch || r.HasPropertyBlock() || r.sharedMaterials.Length != 1)
                    return null;
                var m = r.sharedMaterial;
                if (m == null || _held.Contains(m.GetInstanceID()) || m.renderQueue >= (int)RenderQueue.Transparent)
                    return null;
                if (_held.Contains(r.GetInstanceID()) || _held.Contains(mf.GetInstanceID()))
                    return null;
            }
            // up from the part: every node on the way must be a loose wrapper; the first one that isn't is the anchor
            var anchor = t.parent;
            while (anchor != null && anchor != _root && Loose(anchor) && anchor.parent != null)
                anchor = anchor.parent;
            return anchor;
        }

        /// <summary>batch.gd:203-206 _loose: a plain Build part (its generic name), nobody holds it, shown, and nothing on it
        /// but a mesh, its renderer and colliders.</summary>
        bool Loose(Transform t)
        {
            var g = t.gameObject;
            if (!PlainNames.Contains(g.name) || !g.activeSelf || _held.Contains(g.GetInstanceID()) || _held.Contains(t.GetInstanceID())
                || !g.CompareTag("Untagged"))
                return false;
            foreach (var c in g.GetComponents<Component>())
            {
                if (c == null)
                    return false;
                if (c is Transform || c is MeshFilter || c is MeshRenderer)
                    continue;
                if (c is Collider col)
                {
                    if (_held.Contains(col.GetInstanceID()))
                        return false;
                    continue;
                }
                return false;
            }
            return true;
        }

        /// <summary>batch.gd:235-245 _sig: the material's whole look (shader, keywords, queue, every property value).</summary>
        static string Sig(Material m)
        {
            var sb = new StringBuilder();
            var sh = m.shader;
            sb.Append(sh != null ? sh.GetInstanceID() : 0).Append('|').Append(m.renderQueue).Append('|');
            foreach (var k in m.shaderKeywords)
                sb.Append(k).Append(',');
            if (sh != null)
            {
                int n = sh.GetPropertyCount();
                for (int i = 0; i < n; i++)
                {
                    int id = sh.GetPropertyNameId(i);
                    sb.Append('|');
                    switch (sh.GetPropertyType(i))
                    {
                        case ShaderPropertyType.Color:
                            sb.Append(m.GetColor(id).ToString("R"));
                            break;
                        case ShaderPropertyType.Vector:
                            sb.Append(m.GetVector(id).ToString("R"));
                            break;
                        case ShaderPropertyType.Float:
                        case ShaderPropertyType.Range:
                            sb.Append(m.GetFloat(id).ToString("R"));
                            break;
                        case ShaderPropertyType.Int:
                            sb.Append(m.GetInteger(id));
                            break;
                        case ShaderPropertyType.Texture:
                            var tex = m.GetTexture(id);
                            sb.Append(tex != null ? tex.GetInstanceID() : 0).Append(m.GetTextureOffset(id).ToString("R")).Append(m.GetTextureScale(id).ToString("R"));
                            break;
                    }
                }
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ who holds what (batch.gd:118-160 _held)

        static readonly Dictionary<Type, FieldInfo[]> FieldsOf = new Dictionary<Type, FieldInfo[]>();
        static readonly Dictionary<Type, bool> RefsIn = new Dictionary<Type, bool>();

        void Hold(UnityEngine.Object o)
        {
            if (o == null)
                return;
            _held.Add(o.GetInstanceID());
            if (o is Component c)
            {
                _held.Add(c.gameObject.GetInstanceID());
                _held.Add(c.transform.GetInstanceID());
            }
            else if (o is GameObject g)
                _held.Add(g.transform.GetInstanceID());
        }

        /// <summary>batch.gd:131-138 _scan_obj: every field of a casino object (its own and its bases').</summary>
        void ScanObj(object o, HashSet<object> seen, int depth)
        {
            if (!seen.Add(o))
                return;
            foreach (var f in Fields(o.GetType()))
            {
                object? v;
                try
                {
                    v = f.GetValue(o);
                }
                catch (Exception)
                {
                    continue;
                }
                ScanVal(v, seen, depth);
            }
        }

        /// <summary>batch.gd:141-160 _scan_val: Unity objects are held; collections, helper objects and closures are looked
        /// into (MaxDepth levels).</summary>
        void ScanVal(object? v, HashSet<object> seen, int depth)
        {
            if (v == null || depth > MaxDepth)
                return;
            if (v is UnityEngine.Object uo)
            {
                if (uo != null && (uo is GameObject || uo is Component || uo is Material))
                    Hold(uo);
                return;   // (a MonoBehaviour under the root is scanned on its own)
            }
            var ty = v.GetType();
            if (ty.IsPrimitive || ty.IsEnum || v is string || v is decimal || v is Type || v is MemberInfo || v is IGame || v is CasinoArea)
                return;
            if (v is Delegate d)
            {
                foreach (var inv in d.GetInvocationList())
                    if (inv.Target != null)
                        ScanVal(inv.Target, seen, depth + 1);
                return;
            }
            if (ty.IsValueType)
            {
                if (HasRefs(ty))
                    foreach (var f in Fields(ty))
                    {
                        object? x;
                        try
                        {
                            x = f.GetValue(v);
                        }
                        catch (Exception)
                        {
                            continue;
                        }
                        ScanVal(x, seen, depth + 1);
                    }
                return;
            }
            if (v is IEnumerable e)
            {
                if (ty.IsArray && !HasRefs(ty.GetElementType()!))
                    return;
                if (!seen.Add(v))
                    return;
                try
                {
                    foreach (var x in e)
                        ScanVal(x, seen, depth + 1);
                }
                catch (Exception)
                {
                    // (a collection that can't be walked: nothing held through it)
                }
                return;
            }
            var ns = ty.Namespace ?? "";
            if (!ns.StartsWith("SmuckoDome", StringComparison.Ordinal))
                return;   // (FishNet, the BCL: nothing of the casino's in there)
            ScanObj(v, seen, depth + 1);
        }

        static FieldInfo[] Fields(Type t)
        {
            if (FieldsOf.TryGetValue(t, out var fs))
                return fs;
            var l = new List<FieldInfo>();
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
                foreach (var f in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!f.FieldType.IsPointer)
                        l.Add(f);
            return FieldsOf[t] = l.ToArray();
        }

        /// <summary>Can a value of this type hold a reference (a class, or a struct with one in it)?</summary>
        static bool HasRefs(Type t)
        {
            if (t.IsPrimitive || t.IsEnum || t.IsPointer)
                return false;
            if (!t.IsValueType)
                return true;
            if (RefsIn.TryGetValue(t, out var b))
                return b;
            RefsIn[t] = false;   // (a struct can't contain itself)
            b = false;
            foreach (var f in Fields(t))
                if (HasRefs(f.FieldType))
                {
                    b = true;
                    break;
                }
            return RefsIn[t] = b;
        }

        sealed class RefEq : IEqualityComparer<object>
        {
            public static readonly RefEq I = new RefEq();
            public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}

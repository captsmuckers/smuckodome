using System;
using System.Collections.Generic;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Gd;
using UnityEngine;
using Terrain = SmuckoDome.Core.Artillery.Terrain;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Artillery
{
    /// <summary>
    /// games/artillery/view.gd, the part every screen needs to stay in sync (cards P4-ART-10 / the data half of ART-11):
    /// the terrain replica (the host's view shares the server's grid), _c_level / _c_grid / _c_reset / _c_chunks, on_ev's
    /// terrain events (craters "c", plates "p" by sequence number, with gaps and skips counted), the sea ("w"), the
    /// per-turn hash check (_check_hashes 249-275: mismatched chunks -> _s_fix, healed when they come back), the roster and
    /// the 30 Hz state (unit positions, shots), and the art_net_client report (_physics_process 430-434, every 2 s).
    /// Drawing (visual peers only): the chunk meshes (_build_chunk 436-452 over Core TerrainMesh, CHUNKS_PER_FRAME), in
    /// a vertex-colour material (terrain_mesh.gd:22-45; the noise texture is TODO-L2).
    /// What it draws and sends (units, props, shots, the camera, input, the weapons case): ArtilleryView.Draw.cs.
    /// </summary>
    public sealed partial class ArtilleryView : MonoBehaviour, IDisposable
    {
        const int ChunksPerFrame = 4;
        public ArtilleryMode Mode = null!;
        public Terrain? Terrain;
        public bool Shared;
        public bool Visual;
        public List<ArtRosterSquad> Roster = new List<ArtRosterSquad>();
        public readonly GdDict<int, Vec2> UPos = new GdDict<int, Vec2>();
        public readonly GdDict<int, int> UHp = new GdDict<int, int>();
        public readonly GdDict<int, int> SqOf = new GdDict<int, int>();
        public ArtStatePacket? St;
        public double Sea = Terrain.Sea0;
        public double Wind;
        // counters (lab + debug)
        public int Checks, Mismatched, Healed, Skipped, Gaps, Events;
        readonly GdDict<int, bool> _pendingFix = new GdDict<int, bool>();
        readonly GdDict<int, bool> _dirty = new GdDict<int, bool>();
        readonly Dictionary<int, GameObject> _chunks = new Dictionary<int, GameObject>();
        bool _corruptDone;
        double _repT;
        static Material? _mat;

        public static ArtilleryView Make(ArtilleryMode m)
        {
            var go = new GameObject("View");
            go.transform.SetParent(m.transform, false);
            var v = go.AddComponent<ArtilleryView>();
            v.Mode = m;
            v.Visual = !Application.isBatchMode;
            return v;
        }

        void OnDestroy() => ReleaseCamera();

        public void Dispose()
        {
            if (this != null && gameObject != null)
                Destroy(gameObject);
        }

        string Lab => Mode.Lab;
        bool LabClient => !Mode.Game.IsServer && (Lab == "art_net" || Lab == "art_net_client");

        // ------------------------------------------------------------------ level (view.gd:98-163)

        public void SetTerrain(Terrain t, bool isShared)
        {
            Terrain = t;
            Shared = isShared;
            RebuildAll();
        }

        /// <summary>view.gd:105-120 reset_match</summary>
        public void ResetMatch()
        {
            UPos.Clear();
            UHp.Clear();
            SqOf.Clear();
            Roster = new List<ArtRosterSquad>();
            _pendingFix.Clear();
            Sea = Terrain.Sea0;
            St = null;
            DrawReset();
        }

        public void OnLevel(string map, long seed, int squads)
        {
            if (Terrain != null && Terrain.MapId == map && Terrain.SeedN == seed && Terrain.Squads == squads)
                return;
            var t = new Terrain();
            t.Generate(map, seed, squads);
            SetTerrain(t, false);
        }

        public void OnGrid(ArtGridMsg p)
        {
            if (Shared)
                return;
            SetTerrain(p.Unpack(), false);
        }

        void RebuildAll()
        {
            foreach (var c in _chunks.Values)
                Destroy(c);
            _chunks.Clear();
            _dirty.Clear();
            if (!Visual || Terrain == null)
                return;
            for (int cid = 0; cid < Terrain.ChunksX() * Terrain.ChunksY(); cid++)
                _dirty[cid] = true;
        }

        public void OnChunks(List<int> cids, List<byte[]> data, long seq)
        {
            if (Shared || Terrain == null)
                return;
            for (int i = 0; i < cids.Count && i < data.Count; i++)
            {
                Terrain.SetChunkBytes(cids[i], data[i]);
                _dirty[cids[i]] = true;
                if (_pendingFix.Has(cids[i]))
                {
                    _pendingFix.Remove(cids[i]);
                    Healed += 1;
                }
            }
        }

        // ------------------------------------------------------------------ events (view.gd:164-247)

        static int I(object? o) => (int)GdVar.Int(o);
        static double F(object? o) => GdVar.Float(o);

        public void OnEv(object?[] ev, bool local)
        {
            if (Terrain == null || ev.Length == 0)
                return;
            Events += 1;
            switch (GdVar.Str(ev[0]))
            {
                case "c":   // crater + blast
                {
                    List<int> cids;
                    if (local || Shared)
                        cids = Terrain.ChunksIn((int)Math.Floor((F(ev[2]) - F(ev[4])) / 4.0) - 2, (int)Math.Floor((F(ev[3]) - F(ev[4])) / 4.0) - 2,
                            (int)Math.Ceiling((F(ev[2]) + F(ev[4])) / 4.0) + 2, (int)Math.Ceiling((F(ev[3]) + F(ev[4])) / 4.0) + 2);
                    else if (I(ev[1]) <= Terrain.Seq)
                    {
                        Skipped += 1;   // (already in the grid we were sent: a late joiner's pack)
                        cids = new List<int>();
                    }
                    else
                    {
                        if (I(ev[1]) != Terrain.Seq + 1)
                            Gaps += 1;   // (the hash check after the turn heals it)
                        cids = Terrain.CraterQ(I(ev[2]), I(ev[3]), I(ev[4]));
                        Terrain.Seq = I(ev[1]);
                    }
                    Mark(cids);
                    break;
                }
                case "p":   // a steel plate (a terrain event like a crater)
                {
                    List<int> cids;
                    if (local || Shared)
                        cids = Terrain.ChunksIn((int)Math.Floor((F(ev[2]) - F(ev[4])) / 4.0) - 2, (int)Math.Floor((F(ev[3]) - F(ev[5])) / 4.0) - 2,
                            (int)Math.Ceiling((F(ev[2]) + F(ev[4])) / 4.0) + 2, (int)Math.Ceiling((F(ev[3]) + F(ev[5])) / 4.0) + 2);
                    else if (I(ev[1]) <= Terrain.Seq)
                    {
                        Skipped += 1;
                        cids = new List<int>();
                    }
                    else
                    {
                        if (I(ev[1]) != Terrain.Seq + 1)
                            Gaps += 1;
                        cids = Terrain.PlateQ(I(ev[2]), I(ev[3]), I(ev[4]), I(ev[5]));
                        Terrain.Seq = I(ev[1]);
                    }
                    Mark(cids);
                    break;
                }
                case "w":
                    Sea = F(ev[1]);
                    break;
                case "h":
                    if (!local && !Shared && ev[3] is System.Collections.IList theirs)
                        CheckHashes(I(ev[1]), theirs);
                    break;
                // (m, f: sounds; q, l, s, g, d and the blasts are drawn by DrawEv)
            }
            DrawEv(ev);
        }

        /// <summary>view.gd:240-246 _mark: the touched chunks and every chunk below them (cave back walls).</summary>
        void Mark(List<int> cids)
        {
            int cxn = Terrain!.ChunksX();
            foreach (int cid in cids)
                for (int c = cid; c >= 0; c -= cxn)
                    _dirty[c] = true;
        }

        /// <summary>view.gd:249-275 _check_hashes</summary>
        void CheckHashes(int turn, System.Collections.IList theirs)
        {
            var t = Terrain!;
            // (lab: corrupt one chunk on purpose after the first check, to prove the heal path)
            if (LabClient && Mode.Game.Roster.Players.TryGetValue(Mode.Game.Net.MyId, out var me) && me.Name == "ArtNet0" && Checks == 1 && !_corruptDone)
            {
                _corruptDone = true;
                int cid = Math.Min(3, t.ChunksX() * t.ChunksY() - 1);
                var b = t.ChunkBytes(cid);
                for (int k = 0; k < b.Length / 2; k += 97)
                    b[k] = (byte)(255 - b[k]);
                t.SetChunkBytes(cid, b);
            }
            Checks += 1;
            var mine = t.AllHashes();
            var bad = new List<int>();
            for (int cid = 0; cid < Math.Min(mine.Length, theirs.Count); cid++)
                if (mine[cid] != I(theirs[cid]))
                {
                    bad.Add(cid);
                    _pendingFix[cid] = true;
                }
            if (mine.Length != theirs.Count)
                bad.Add(0);
            if (bad.Count > 0)
            {
                Mismatched += bad.Count;
                Mode.SendFix(bad);
            }
            if (LabClient)
                Mode.SendLabReport(Report(turn));
        }

        GdDict<string, object?> Report(int turn) => new GdDict<string, object?>
        {
            ["turn"] = (long)turn, ["checks"] = (long)Checks, ["mismatched"] = (long)Mismatched, ["healed"] = (long)Healed, ["seq"] = Terrain!.Seq,
            ["skipped"] = (long)Skipped, ["gaps"] = (long)Gaps, ["full"] = Terrain.FullHash(), ["units"] = (long)UPos.Count, ["roster"] = (long)Roster.Count,
            ["seed"] = Terrain.SeedN, ["map"] = Terrain.MapId,
        };

        // ------------------------------------------------------------------ roster and state (view.gd:277-328)

        public void SetRoster(List<ArtRosterSquad> r)
        {
            Roster = r;
            SqOf.Clear();
            for (int k = 0; k < r.Count; k++)
                foreach (var (id, _) in r[k].Units)
                    SqOf[id] = k;
            DrawRoster();
        }

        public void OnState(ArtStatePacket s)
        {
            St = s;
            Wind = s.Wind;
            Sea = s.Sea;
            var a = s.Units;
            for (int i = 0; i + 4 < a.Length; i += 5)
            {
                int uid = (int)a[i];
                UPos[uid] = new Vec2(a[i + 1], a[i + 2]);
                UHp[uid] = (int)a[i + 3];
            }
            DrawState(s);
        }

        // ------------------------------------------------------------------ frames

        void Update()
        {
            if (Terrain == null || Mode == null)
                return;
            if (LabClient)
            {
                _repT += Time.deltaTime;
                if (_repT > 2.0 && Checks > 0)
                {
                    _repT = 0.0;
                    Mode.SendLabReport(Report(-1));
                }
            }
            SendInput(Time.deltaTime);
            if (!Visual)
                return;
            VisualTick(Time.deltaTime);
            int n = 0;
            foreach (int cid in _dirty.Keys())
            {
                _dirty.Remove(cid);
                BuildChunk(cid);
                if (++n >= ChunksPerFrame)
                    break;
            }
        }

        /// <summary>terrain_mesh.gd:22-45 material: vertex colours, both faces (the noise texture: TODO-L2).</summary>
        static Material Mat()
        {
            if (_mat == null)
            {
                _mat = SmuckoDome.Game.World.Mats.VertexLit();   // (vertex colours, both faces)
                _mat.mainTexture = Noise();
            }
            return _mat;
        }

        /// <summary>terrain_mesh.gd:28-38 the albedo noise: seamless fractal noise (4 octaves) from 0.72 to 1.08 (0.75..1 here:
        /// an 8-bit texture), multiplied into the vertex colours, so long merged rows of soil and rock read as ground and
        /// not as flat smeared bands.</summary>
        static Texture2D Noise()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "terrain_noise" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    double v = 0, amp = 0.5, tot = 0;
                    for (int o = 0; o < 4; o++)
                    {
                        int per = 8 << o;   // (seamless: whole periods across the tile)
                        double fx = (double)x / n * per, fy = (double)y / n * per;
                        v += amp * Tiled(fx, fy, per);
                        tot += amp;
                        amp *= 0.5;
                    }
                    byte b = (byte)(255.0 * (0.75 + 0.25 * Math.Clamp(v / tot, 0.0, 1.0)));
                    px[y * n + x] = new Color32(b, b, b, 255);
                }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Value noise that wraps every `per` cells.</summary>
        static double Tiled(double x, double y, int per)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            double fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            double H(int i, int j)
            {
                i = ((i % per) + per) % per;
                j = ((j % per) + per) % per;
                uint h = unchecked((uint)i * 374761393u + (uint)j * 668265263u + (uint)per * 2246822519u);
                h = unchecked((h ^ (h >> 13)) * 1274126177u);
                return ((h ^ (h >> 16)) & 0xffff) / 65535.0;
            }
            double a = H(x0, y0) + (H(x0 + 1, y0) - H(x0, y0)) * fx;
            double c = H(x0, y0 + 1) + (H(x0 + 1, y0 + 1) - H(x0, y0 + 1)) * fx;
            return a + (c - a) * fy;
        }

        /// <summary>view.gd:436-451 _build_chunk over Core TerrainMesh.Build (Godot axes and winding -> Unity: z flips,
        /// so each triangle's winding is reversed).</summary>
        void BuildChunk(int cid)
        {
            var cm = TerrainMesh.Build(Terrain!, cid);
            _chunks.TryGetValue(cid, out var go);
            if (cm == null)
            {
                if (go != null)
                {
                    Destroy(go);
                    _chunks.Remove(cid);
                }
                return;
            }
            if (go == null)
            {
                go = new GameObject("chunk" + cid);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterial = Mat();
                _chunks[cid] = go;
            }
            int nv = cm.Vertices.Length;
            var v = new Vector3[nv];
            var nrm = new Vector3[nv];
            var col = new Color[nv];
            var tri = new int[nv];
            var uv = new Vector2[nv];
            for (int i = 0; i < nv; i++)
            {
                var p = cm.Vertices[i];
                v[i] = new Vector3(p.X, p.Y, -p.Z);
                var q = i < cm.Normals.Length ? cm.Normals[i] : System.Numerics.Vector3.UnitZ;
                nrm[i] = new Vector3(q.X, q.Y, -q.Z);
                var c = i < cm.Colors.Length ? cm.Colors[i] : new Rgba(1, 1, 1);
                col[i] = new Color(c.R, c.G, c.B, c.A);
                // (uv1_triplanar, scale 0.18: the face's own plane by its normal's main axis)
                float ax = Math.Abs(q.X), ay = Math.Abs(q.Y), az = Math.Abs(q.Z);
                uv[i] = (az >= ax && az >= ay ? new Vector2(p.X, p.Y) : ax >= ay ? new Vector2(p.Z, p.Y) : new Vector2(p.X, p.Z)) * 0.18f;
            }
            for (int i = 0; i + 2 < nv; i += 3)
            {
                tri[i] = i;
                tri[i + 1] = i + 2;
                tri[i + 2] = i + 1;
            }
            var mesh = new Mesh { indexFormat = nv > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = v;
            mesh.normals = nrm;
            mesh.colors = col;
            mesh.uv = uv;
            mesh.triangles = tri;
            mesh.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
        }
    }
}

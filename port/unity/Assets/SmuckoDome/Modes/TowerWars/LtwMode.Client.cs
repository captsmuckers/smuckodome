using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using G = SmuckoDome.Core.TowerWars.LtwGrid;
using T = SmuckoDome.Core.TowerWars.LtwTables;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// line_tower_wars.gd, every peer (P4-TW-33 / 34, the world half): the setup, the gadget grids (each yard's gadgets as
    /// placeholder shapes, a construction site while busy), the shared state rows (the HUD's model; the HUD itself is the
    /// PC card), and the pests: the 10 Hz packet moves each pest's shape toward where the server says it is, adds new ones,
    /// removes the gone (a pop where it died, not at the door), and counts the shots. Placeholder looks until the art pass:
    /// gadget = a post per level in its race colour, pest = a box per kind (bigger for tier II / III, flat for flyers up high).
    /// </summary>
    public sealed partial class LtwMode
    {
        /// <summary>Every peer: what the server last said (rows per yard; the HUD's model).</summary>
        public List<LtwRow> Cl = new List<LtwRow>();
        public int CIt, CEl, CPick = -1;
        public bool CRush;
        public readonly List<byte[]> VisKinds = new List<byte[]>(), VisLvls = new List<byte[]>(), VisBusy = new List<byte[]>();
        readonly List<Transform> TRoots = new List<Transform>();
        readonly List<Dictionary<int, (GameObject Go, int K, int Lv)>> TNodes = new List<Dictionary<int, (GameObject, int, int)>>();
        sealed class PestVis
        {
            public GameObject Go = null!;
            public int K, Lane;
            public Vec3 To;
            public float Hp;
            public int Fl;
        }
        readonly Dictionary<int, PestVis> _cv = new Dictionary<int, PestVis>();
        /// <summary>Labs: packets, pests drawn, shots seen, pops (deaths), leaks seen, grids applied.</summary>
        public int PacketsSeen, PestsDrawn, ShotsSeen, PopsSeen, LeaksSeen, GridsSeen, StatesSeen;

        void NetSetup()
        {
            var n = Game.Net;
            n.Register<LtwSetupMsg>(TwMsgIds.LtwSetup);
            n.Register<LtwGridMsg>(TwMsgIds.LtwGrid);
            n.Register<LtwStateMsg>(TwMsgIds.LtwState);
            n.Register<LtwCreepsMsg>(TwMsgIds.LtwCreeps);
            Subs.Add(n.OnClient<LtwSetupMsg>(m => { if (!Game.IsServer) SetupLanes(m.N); }));
            Subs.Add(n.OnClient<LtwGridMsg>(m => OnGrid(m.I, (byte[])m.Kinds.Clone(), (byte[])m.Lvls.Clone())));
            Subs.Add(n.OnClient<LtwStateMsg>(OnState));
            Subs.Add(n.OnClient<LtwCreepsMsg>(m => OnCreeps((byte[])m.Buf.Clone())));
        }

        /// <summary>line_tower_wars.gd:2225-2251 _c_grid.</summary>
        void OnGrid(int i, byte[] kinds, byte[] packed)
        {
            if (i >= VisKinds.Count)
                return;
            GridsSeen++;
            if (kinds.Length == 0)
                kinds = VisKinds[i];
            VisKinds[i] = kinds;
            var lvls = new byte[packed.Length];
            var busy = new byte[packed.Length];
            for (int c = 0; c < packed.Length; c++)
            {
                busy[c] = (byte)(packed[c] >> 4);
                lvls[c] = (byte)(packed[c] & 15);
            }
            StampBusy(i, busy, lvls);   // (the HUD's work bars, LtwMode.Hud.cs)
            VisLvls[i] = lvls;
            VisBusy[i] = busy;
            if (!Game.Roster.Dedicated)
                RedrawTowers(i);
        }

        /// <summary>line_tower_wars.gd:2256-2294 _c_state (the rows are kept as they came: LtwRow.Pk holds the packed bytes).</summary>
        void OnState(LtwStateMsg d)
        {
            if (NLanes == 0 && d.N > 0 && !Game.IsServer)
                SetupLanes(d.N);
            StatesSeen++;
            Cl = new List<LtwRow>(d.L.Count);
            foreach (var r in d.L)
                Cl.Add(new LtwRow { Pid = r.Pid, Name = r.Name, Lives = r.Lives, Alive = r.Alive, Gold = r.Gold, Income = r.Income, Target = r.Target, PathLen10 = r.PathLen10, Pk = (byte[])r.Pk.Clone(), Coming = (byte[])r.Coming.Clone() });
            CIt = d.It;
            CEl = d.El;
            CPick = d.Pick;
            CRush = d.Rush;
            if (!Game.Roster.Dedicated)
                StateSounds();   // (P4-TW-29: payouts, research done)
            ShowSigns();
        }

        /// <summary>A yard's race on this client (row byte [last] - 1; -1 = not picked).</summary>
        public int RaceOf(int li) => li >= 0 && li < Cl.Count && Cl[li].Pk.Length > 0 ? Cl[li].Pk[Cl[li].Pk.Length - 1] - 1 : -1;

        static Rgba KindCol(int k)
        {
            if (k <= 0)
                return new Rgba(0.6f, 0.6f, 0.6f);
            int r = LtwRules.RaceOfKind(k), s = LtwRules.SlotOf(k);
            return Races.RaceInfos[Math.Clamp(r, 0, Races.N - 1)].Col.Lerp(new Rgba(1, 1, 1), 0.12f * s);
        }

        /// <summary>line_tower_wars.gd:2392-2414 _redraw_towers: one shape per gadget, rebuilt only where kind / level / busy changed.</summary>
        void RedrawTowers(int i)
        {
            if (i >= TRoots.Count)
                return;
            var nodes = TNodes[i];
            var kinds = VisKinds[i];
            var lvls = VisLvls[i];
            var busy = VisBusy[i];
            double cx = LaneX(i, NLanes);
            for (int c = 0; c < kinds.Length; c++)
            {
                int k = kinds[c];
                int lv = lvls[c] + 10 * busy[c];
                if (nodes.TryGetValue(c, out var have))
                {
                    if (have.K == k && have.Lv == lv)
                        continue;
                    Destroy(have.Go);
                    nodes.Remove(c);
                }
                if (k == 0)
                    continue;
                var cc = G.CellCenter(c);
                var at = new Vec3((float)(cx + cc.X), 0, cc.Y);
                GameObject go;
                if (busy[c] == 1)
                    go = Build.Box(TRoots[i], new Vec3(1.0f, 0.25f, 1.0f), at + new Vec3(0, 0.125f, 0), new Rgba(0.55f, 0.45f, 0.3f), default, false);   // (a construction site)
                else
                {
                    int l = Math.Min((int)lvls[c], 5);
                    float h = 0.5f + 0.3f * l;
                    go = Build.Box(TRoots[i], new Vec3(0.8f, h, 0.8f), at + new Vec3(0, h * 0.5f, 0), KindCol(k), default, false);
                    if (l >= 4)
                        Build.Box(go.transform, new Vec3(1.0f, 0.12f, 1.0f), at + new Vec3(0, h + 0.06f, 0), new Rgba(1.0f, 0.85f, 0.3f), default, false);   // (a branch: the gold cap)
                }
                go.name = "G" + c;
                nodes[c] = (go, k, lv);
            }
        }

        /// <summary>line_tower_wars.gd:2597-2662 _c_creeps.</summary>
        void OnCreeps(byte[] buf)
        {
            PacketsSeen++;
            if (NLanes <= 0 || buf.Length < 4)
                return;
            int n = U16(buf, 0);
            var seen = new HashSet<int>();
            int o = 2;
            bool draw = !Game.Roster.Dedicated;
            for (int j = 0; j < n; j++)
            {
                int id = U16(buf, o), li = buf[o + 2], k = buf[o + 3];
                double x = S16(buf, o + 4) / 100.0, z = S16(buf, o + 6) / 100.0;
                float hp = buf[o + 8] / 255f;
                int fl = buf[o + 9];
                o += 10;
                seen.Add(id);
                var cd = T.Creeps[Math.Min(k, T.Creeps.Length - 1)];
                var to = new Vec3((float)(LaneX(li, NLanes) + x), cd.Fly ? 1.6f : 0.0f, (float)z);
                if (!_cv.TryGetValue(id, out var v) || v.K != k)
                {
                    if (v != null)
                        Destroy(v.Go);
                    else if (cd.Boss && _sndReady && draw)
                        TwSfx.Boss(to, li == MyLaneUi());   // (a truck pulled up at the gate, ltw_sfx boss)
                    v = new PestVis { K = k };
                    if (draw)
                    {
                        float s = (float)(0.45 * (cd.Sc ?? 1.0));
                        var col = cd.Col ?? (cd.Arm == "metal" ? new Rgba(0.6f, 0.62f, 0.68f) : cd.Arm == "fur" ? new Rgba(0.45f, 0.4f, 0.38f) : cd.Arm == "ceramic" ? new Rgba(0.85f, 0.3f, 0.25f) : new Rgba(1.0f, 0.5f, 0.75f));
                        v.Go = Build.Box(transform, new Vec3(s, cd.Fly ? s * 0.4f : s, s), to + new Vec3(0, s * 0.5f, 0), col, default, false);
                        v.Go.name = "Pest" + id;
                    }
                    _cv[id] = v;
                    PestsDrawn++;
                }
                v.Lane = li;
                v.To = to;
                v.Hp = hp;
                v.Fl = fl;
            }
            foreach (var id in new List<int>(_cv.Keys))
            {
                if (seen.Contains(id))
                    continue;
                var v = _cv[id];
                bool mine = v.Lane == MyLaneUi() && MyLaneUi() >= 0;
                if (v.To.Z >= T.DoorZ - 1.0)
                {
                    LeaksSeen++;
                    if (mine && draw)
                        TwSfx.Leak();   // one of yours got in
                }
                else if (v.Hp < 0.6f)
                {
                    PopsSeen++;
                    if (draw)
                        TwSfx.PestDied((v.Go != null ? v.Go.transform.position.ToGd() : v.To) + new Vec3(0, 0.4f, 0), mine);
                }
                if (v.Go != null)
                    Destroy(v.Go);
                _cv.Remove(id);
            }
            int ns = o + 2 <= buf.Length ? U16(buf, o) : 0;
            ShotsSeen += ns;
            o += 2;
            for (int j = 0; j < ns && draw; j++)
            {
                if (o + 4 > buf.Length)
                    break;
                int sli = buf[o], sc = buf[o + 1], sid = U16(buf, o + 2);
                o += 4;
                if (sli < VisKinds.Count && _cv.TryGetValue(sid, out var tv))
                    Projectile(sli, sc, VisKinds[sli][sc], tv.Go != null ? tv.Go.transform.position.ToGd() : tv.To);
            }
            _sndReady = true;
        }

        static int U16(byte[] b, int o) => b[o] | (b[o + 1] << 8);
        static int S16(byte[] b, int o) => (short)(b[o] | (b[o + 1] << 8));

        /// <summary>line_tower_wars.gd:2699-2727 _process: pests slide toward where the server last put them.</summary>
        public override void ClientFrame(double dt)
        {
            base.ClientFrame(dt);
            HudTick(dt);   // (P4-TW-25 / 26: the HUD's view, LtwMode.Hud.cs)
            ProjTick(dt);   // (P4-TW-29: the shots fly and land, LtwMode.Sfx.cs)
            foreach (var v in _cv.Values)
            {
                if (v.Go == null)
                    continue;
                var p = v.Go.transform.position;
                var tu = v.To.ToUnity();
                var to = new Vector3(tu.x, p.y, tu.z);
                var d = to - p;
                if (d.magnitude > 4.0f)
                    v.Go.transform.position = to;   // (a bounce or a fresh yard: jump)
                else
                    v.Go.transform.position = Vector3.MoveTowards(p, to, (float)(Math.Max(d.magnitude / 0.1, 0.5) * dt));
            }
        }

        /// <summary>Labs: the pests this peer is drawing.</summary>
        public int PestsShown => _cv.Count;
    }
}

using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using F = SmuckoDome.Core.Modes.NeighborSiege.SiegeFlags;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd:1565-1846 (card P4-NS-11): what every screen draws from the synced catapult kinematics (their
    /// net_flags and the turntable's turn, Core <see cref="SiegeFlags"/> over an <see cref="SgClientView"/>): each team's
    /// arc (30 dots, dimmed while locked or reloading) and landing ring with its state word, the ghosts of my hut's free
    /// slots, the tower bars following the synced HP (and the tower / rubble / collider when it falls), the gunner's camera
    /// (high behind the catapult; a value: TODO-L2 on the camera rig), prompt_for, button_lit / label, led_text. Kept as
    /// data (what the labs read); primitives drawn only where Looks.Draws (3D text is TODO-L2).
    /// </summary>
    public sealed partial class NeighborSiegeMode
    {
        public const int ArcDots = 30;
        public const double BarW = 2.2, BarH = 0.14;

        public readonly SgClientView Cv = new SgClientView();
        public readonly KinematicBody?[] ClBase = new KinematicBody?[2], ClArm = new KinematicBody?[2];
        public readonly Vec3[][] ArcPos = { new Vec3[ArcDots], new Vec3[ArcDots] };
        public readonly bool[][] ArcVis = { new bool[ArcDots], new bool[ArcDots] };
        public readonly Vec3[] RingPos = new Vec3[2];
        public readonly bool[] RingShown = new bool[2];
        public readonly string[] ArcLabel = { "", "" };
        public readonly bool[][] GhostVis = { new bool[8], new bool[8] };
        public readonly int[] BarShown = { -1, -1 };
        public readonly string[] BarLabel = { "", "" };
        public readonly double[] BarFrac = { 1.0, 1.0 };
        public bool GunCam;
        public Vec3 GunCamPos, GunCamLook;
        GameObject? _viewRoot;
        readonly GameObject?[][] _dots = { new GameObject?[ArcDots], new GameObject?[ArcDots] };
        readonly GameObject?[] _rings = new GameObject?[2];
        readonly GameObject?[][] _ghosts = { new GameObject?[8], new GameObject?[8] };
        readonly GameObject?[] _bars = new GameObject?[2];

        partial void ClientBuildImpl()
        {
            if (!Looks.Draws)
                return;
            _viewRoot = new GameObject("SiegeView");
            _viewRoot.transform.SetParent(transform, false);
            var vr = _viewRoot.transform;
            for (int t = 0; t < 2; t++)
            {
                var col = TeamCol[t].Lightened(0.35);
                for (int i = 0; i < ArcDots; i++)
                    _dots[t][i] = Looks.Part(vr, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.16f, col);
                _rings[t] = SiegeLooks.Ring(vr, t);
                for (int k = 0; k < R.Slots.Length; k++)
                {
                    var kind = R.Slots[k].Kind;
                    var sz = kind == "roof" ? new Vector3(0.9f, 0.08f, 1.8f) : kind == "side" ? new Vector3(1.8f, 0.9f, 0.08f) : new Vector3(0.08f, 0.9f, 1.8f);
                    _ghosts[t][k] = SiegeLooks.Ghost(vr, (R.SlotPos(t, k) + (kind == "roof" ? Vec3.UnitY * 0.04f : Vec3.Zero)).ToUnity(), sz, t);
                }
                Looks.Part(vr, PrimitiveType.Cube, (R.TowerPos(t) + new Vec3(0, 5.0f, -0.04f)).ToUnity(), new Vector3((float)BarW + 0.08f, (float)BarH + 0.08f, 0.03f), new Rgba(0.04f, 0.04f, 0.05f));   // (what it has lost)
                _bars[t] = Looks.Part(vr, PrimitiveType.Cube, (R.TowerPos(t) + Vec3.UnitY * 5.0f).ToUnity(), new Vector3((float)BarW, (float)BarH, 0.05f), TeamCol[t].Lightened(0.15));
            }
        }

        /// <summary>neighbor_siege.gd:1658-1670 _cl_find: the synced catapult pieces by where they sit.</summary>
        void ClFind(int t)
        {
            if (ClBase[t] != null && ClBase[t]!.Valid && ClArm[t] != null && ClArm[t]!.Valid)
                return;
            ClBase[t] = null;
            ClArm[t] = null;
            var pv = R.Pivot(t);
            foreach (var kv in Game.Entities)
            {
                if (!(kv.Value is KinematicBody k) || !k.Valid)
                    continue;
                if (Vec3.Distance(k.Position, pv) < 0.3f)
                    ClArm[t] = k;
                else if (Vec3.Distance(k.Position, new Vec3(pv.X, 0, 0)) < 0.3f)
                    ClBase[t] = k;
            }
        }

        /// <summary>The client's view for Core's decode (flags, the turntable's basis x, the bodies, me).</summary>
        void ClSync()
        {
            for (int t = 0; t < 2; t++)
            {
                ClFind(t);
                SiegeLooks.Catapult(ClArm[t], t, true);
                SiegeLooks.Catapult(ClBase[t], t, false);
                Cv.BaseFlags[t] = ClBase[t]?.NetFlags;
                Cv.ArmFlags[t] = ClArm[t]?.NetFlags;
                Cv.BaseX[t] = ClBase[t] != null ? Vec3.Transform(Vec3.UnitX, ClBase[t]!.Rotation) : Vec3.UnitX;
            }
            Cv.Entities.Clear();
            foreach (var kv in Game.Entities)
                if (kv.Value is EntityBase e && e.Valid && (e is PropBody || e is PlayerBody))
                    Cv.Entities.Add(new SgPiece { Eid = e.Eid, Pos = e.Position, Rigid = true, IsPlayer = e is PlayerBody, Data = null });
            var me = PlayerOf(Game.Net.MyId);
            Cv.Me = me == null ? null : new SgPlayer { Pid = me.PeerId, Name = me.PName, Team = me.Team, Pos = me.Position, NetFlags = me.NetFlags, Knocked = me.Knocked, AimFlat = me.AimFlat };
        }

        /// <summary>neighbor_siege.gd:1717-1774 _process (the view half).</summary>
        void ViewProcess(double dt)
        {
            if (Game.Roster.Dedicated)
                return;
            ClSync();
            UiTick(dt);
            var me = Cv.Me;
            int gunT = -1;
            for (int t = 0; t < 2; t++)
            {
                int fl = F.ClFlags(Cv, t);
                double yaw = F.ClYaw(Cv, t);
                if (me != null && (fl & 128) != 0 && F.ClTeam(me) == t && R.Near2(me.Pos, R.SeatPos(t), 0.8))
                    gunT = t;
                bool show = ClBase[t] != null;
                if (show)
                    BarTick(t, fl);
                if (!show)
                {
                    for (int i = 0; i < ArcDots; i++) ArcVis[t][i] = false;
                    RingShown[t] = false;
                    continue;
                }
                var sh = R.Shot(t, yaw, F.ClDist(Cv, t));
                double tl = sh.Time, g = R.Gravity;
                bool locked = (fl & 32) != 0;
                bool dim = locked || (fl & 64) != 0;
                for (int i = 0; i < ArcDots; i++)
                {
                    double s = tl * (i + 1) / (ArcDots + 1);
                    ArcVis[t][i] = !dim || i % 3 == 0;
                    ArcPos[t][i] = sh.From + sh.Vel * (float)s + new Vec3(0, (float)(-0.5 * g * s * s), 0);
                }
                RingShown[t] = true;
                RingPos[t] = new Vec3(sh.Target.X, 0.08f, sh.Target.Z);
                string state = locked ? "LOCKED (build)" : (fl & 64) != 0 ? "reloading" : !F.ClLoaded(Cv, t, yaw) ? "bucket empty" : "READY";
                ArcLabel[t] = TeamNames[t] + " " + state;
            }
            GhostTick(me);
            // The gunner's camera: high behind the catapult, the whole enemy yard in view.
            if (gunT >= 0)
            {
                double f = R.F(gunT);
                GunCam = true;
                GunCamPos = new Vec3((float)(-f * 9.0), 13.0f, 0);
                GunCamLook = new Vec3((float)(f * 10.5), 0, 0);
            }
            else
                GunCam = false;
            Draw();
        }

        /// <summary>neighbor_siege.gd:1640-1655 _bar_tick: the bar, its label and the tower follow the synced HP.</summary>
        void BarTick(int t, int fl)
        {
            int v = (fl >> 18) & 255;
            if (v == BarShown[t])
                return;
            BarShown[t] = v;
            BarFrac[t] = GdMath.Clamp(v / R.TowerHp, 0.0, 1.0);
            BarLabel[t] = v > 0 ? GdFormat.F("%s TOWER  %d", TeamNames[t], (long)v) : TeamNames[t] + " TOWER DOWN";
            TowerVis[t]?.SetActive(v > 0);
            Rubble[t]?.SetActive(v <= 0);
            if (v <= 0 && TowerCol[t]?.GetComponent<UnityEngine.Collider>() is UnityEngine.Collider c)
                c.enabled = false;
        }

        /// <summary>neighbor_siege.gd:1777-1806 _ghost_tick: my hut's free slots, while my tower stands.</summary>
        void GhostTick(SgPlayer? me)
        {
            int myT = me != null ? F.ClTeam(me) : -1;
            var near = new List<Vec3>();
            bool standing = myT >= 0 && ClBase[myT] != null && ((F.ClFlags(Cv, myT) >> 18) & 255) > 0;
            if (standing)
            {
                var c = R.TowerPos(myT) + new Vec3((float)(R.F(myT) * 0.7), 0, 0);
                foreach (var e in Cv.Entities)
                    if (R.Near2(e.Pos, c, 3.2)) near.Add(e.Pos);
            }
            for (int t = 0; t < 2; t++)
                for (int k = 0; k < R.Slots.Length; k++)
                {
                    if (t != myT || !standing)
                    {
                        GhostVis[t][k] = false;
                        continue;
                    }
                    var sp = R.SlotPos(t, k);
                    bool taken = false;
                    foreach (var ep in near)
                    {
                        double dy = ep.Y - sp.Y;
                        if (R.Near2(ep, sp, 0.3) && dy > -0.3 && dy < 0.7)
                        {
                            taken = true;
                            break;
                        }
                    }
                    GhostVis[t][k] = !taken;
                }
        }

        void Draw()
        {
            if (_viewRoot == null)
                return;
            for (int t = 0; t < 2; t++)
            {
                for (int i = 0; i < ArcDots; i++)
                    if (_dots[t][i] is GameObject d)
                    {
                        d.SetActive(ArcVis[t][i]);
                        d.transform.localPosition = ArcPos[t][i].ToUnity();
                    }
                if (_rings[t] is GameObject r)
                {
                    r.SetActive(RingShown[t]);
                    r.transform.localPosition = RingPos[t].ToUnity();
                }
                for (int k = 0; k < R.Slots.Length; k++)
                    _ghosts[t][k]?.SetActive(GhostVis[t][k]);
                if (_bars[t] is GameObject b)
                    b.transform.localScale = new Vector3((float)Math.Max(BarW * BarFrac[t], 0.001), (float)BarH, 0.05f);
            }
        }

        readonly HashSet<int> _looked = new HashSet<int>();

        public override void ClientFrame(double dt)
        {
            SiegeLooks.Frame(Game, _looked);
            if (!Game.IsServer || HostFrames)
                ViewProcess(dt);
        }

        /// <summary>(ticks run by hand: the host's view goes with its server tick, as Godot's _process at --fixed-fps; else in ClientFrame)</summary>
        void HostViewTick(double dt)
        {
            if (!Game.Roster.Dedicated && !HostFrames)
                ViewProcess(dt);
        }

        // ------------------------------------------------------------------ client hooks (Core SiegeFlags)

        public override string PromptFor(IPlayer p)
        {
            ClSync();
            var sp = new SgPlayer { Pid = p.PeerId, Name = p.PName, Team = p is PlayerBody pb ? pb.Team : TeamOf(p.PeerId), Pos = p.Position, NetFlags = p.NetFlags, AimFlat = p is PlayerBody pb2 ? pb2.AimFlat : new Vec3(0, 0, -1) };
            return F.PromptFor(Cv, sp);
        }

        public override bool ButtonLit(string bid) { ClSync(); return F.ButtonLit(Cv, bid); }
        public override string ButtonLabel(string bid) { ClSync(); return SiegeLooks.Say(F.ButtonLabel(Cv, bid)); }

        public override LedText? LedTextFor(string lid)
        {
            ClSync();
            return F.LedText(Cv, lid) is (string text, Rgba col) ? new LedText { Text = SiegeLooks.Say(text), Color = col } : null;
        }
    }
}

using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd:248-420 (card P4-NS-07): build_static (hard walls round the map, the lawn, the fence with its posts
    /// and the player-only barrier over it, low yard-edge fences, per team: the yard banner, the gunner post with its MAN IT
    /// button and LED, the BRACE plunger, the brick tower (its collider kept: it goes when the tower falls) with its band,
    /// battlements, door, flag and the rubble shown when it falls, the hut mat and posts, the SHOP and UPGRADES counters),
    /// the Kenney neighbourhood round it. 3D text (hints, the counters' info cards) and models are TODO-L2.
    /// </summary>
    public sealed partial class NeighborSiegeMode
    {
        public const double CounterH = 0.95, CounterTilt = 40.0, CounterD = 0.7;
        /// <summary>The towers' colliders (switched off when a tower falls), their visuals and the rubble.</summary>
        public readonly GameObject?[] TowerCol = new GameObject?[2];
        public readonly GameObject?[] TowerVis = new GameObject?[2];
        public readonly GameObject?[] Rubble = new GameObject?[2];
        public readonly List<string> ButtonIds = new List<string>();
        public readonly List<string> LedIds = new List<string>();

        /// <summary>What SiegeLooks draws over: they keep their colliders and stop drawing.</summary>
        readonly List<GameObject> _plain = new List<GameObject>();
        GameObject Plain(GameObject g) { _plain.Add(g); return g; }
        void Unseen()
        {
            if (Build.Draws)
                foreach (var g in _plain)
                    if (g != null && g.GetComponent<MeshRenderer>() is MeshRenderer m)
                        m.enabled = false;
            _plain.Clear();
        }

        static Vec3 V(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);
        GameObject Box(Transform p, Vec3 size, Vec3 pos, Rgba c, Vec3 rotDeg = default, bool collide = true) => Build.Box(p, size, pos, c, rotDeg, collide);
        GameObject Cyl(Transform p, double r, double h, Vec3 pos, Rgba c, Vec3 rotDeg = default, bool collide = true) => Build.Cyl(p, r, h, pos, c, rotDeg, collide);

        void AddButton(string bid, Transform parent, WorldButtonPose pose, ButtonOptions o)
        {
            WorldBtns.Add(this, bid, parent, pose, o);
            ButtonIds.Add(bid);
        }

        void AddLed(string lid, Transform parent, WorldButtonPose pose, LedOptions o)
        {
            WorldBtns.Led(this, lid, parent, pose, o);
            LedIds.Add(lid);
        }

        /// <summary>neighbor_siege.gd:248-335 build_static.</summary>
        public override void BuildStatic()
        {
            if (Game != null && Game.IsServer)
                TimeLeft = Setting("round_time") is object rt ? GdVar.Float(rt) : R.RoundTime;   // (here, before game.gd's short-rounds cut)
            WallIn(new Vec3(-21, -3, -12), new Vec3(21, 0, 12));   // hard walls: nobody leaves the map (playtest 2026-11-28)
            var t0 = transform;
            Box(t0, V(42, 1, 24), V(0, -0.5, 0), Grass);
            // The fence. Props hit it, players can never get past it on foot.
            var fence = new Rgba(0.7f, 0.55f, 0.38f);
            Box(t0, V(0.2, R.FenceH, 24), V(0, R.FenceH * 0.5, 0), fence);
            for (int i = 0; i < 13; i++)
                Box(t0, V(0.3, R.FenceH + 0.3, 0.15), V(0, (R.FenceH + 0.3) * 0.5, -11.5 + i * 1.92), fence.Darkened(0.25));
            Build.Barrier(t0, V(0.6, R.BarrierH, 24), V(0, R.BarrierH * 0.5, 0));
            // Yard edges: low fences you can fall over.
            foreach (double z in new[] { -12.0, 12.0 })
                Build.FenceWall(t0, V(42, 0.8, 0.15), V(0, 0.4, z));
            foreach (double x in new[] { -21.0, 21.0 })
                Build.FenceWall(t0, V(0.15, 0.8, 24), V(x, 0.4, 0));
            for (int t = 0; t < 2; t++)
            {
                var col = TeamCol[t];
                // The gunner post: a post with a wheel beside the catapult, a big MAN IT button on the wheel's hub and an
                // LED over it (FREE / the gunner's name).
                var cp = R.SeatPos(t);
                Plain(Box(t0, V(0.2, 1.1, 0.2), cp + V(0, 0.55, -0.6), DarkWood));
                Plain(Cyl(t0, 0.38, 0.08, cp + V(0, 1.15, -0.6), col.Darkened(0.2), V(90, 0, 0), false));
                AddButton(GdFormat.F("gun.%d", (long)t), t0, WorldButtonPose.Face(cp + V(0, 1.15, -0.555), V(0, 0, 1), Vec3.UnitY),
                    new ButtonOptions { Label = "MAN IT", Glyph = "MAN IT", Round = true, Size = V(0.34, 0.09, 0.34), GlyphH = 0.075,
                        Color = new Rgba(0.9f, 0.18f, 0.15f), Team = t, LedId = GdFormat.F("gun.%d", (long)t) });
                Plain(Box(t0, V(0.08, 0.5, 0.08), cp + V(0, 1.6, -0.62), DarkWood, default, false));
                AddLed(GdFormat.F("gun.%d", (long)t), t0, WorldButtonPose.Face(cp + V(0, 1.92, -0.6), V(0, 0, 1), Vec3.UnitY),
                    new LedOptions { Size = new Vec2(0.95f, 0.24f), Text = "FREE" });
                BuildBrace(t, col);
                // The tower: brick, a team band, battlements, a door, a flag over the hut roof. Posts carry the hut.
                var tp = R.TowerPos(t);
                var tv = new GameObject(GdFormat.F("Tower%d", (long)t)).transform;
                tv.SetParent(t0, false);
                TowerVis[t] = tv.gameObject;
                TowerCol[t] = Plain(Box(tv, V(R.TowerW, R.TowerH, R.TowerW), tp + V(0, R.TowerH * 0.5, 0), Brick));
                Plain(Box(tv, V(R.TowerW + 0.06, 0.28, R.TowerW + 0.06), tp + V(0, 1.5, 0), col, default, false));
                foreach (double cx in new[] { -0.45, 0.45 })
                    foreach (double cz in new[] { -0.45, 0.45 })
                        Plain(Box(tv, V(0.3, 0.1, 0.3), tp + V(cx, R.TowerH + 0.05, cz), Brick.Darkened(0.2), default, false));
                Plain(Box(tv, V(0.05, 0.85, 0.55), tp + V(R.F(t) * (R.TowerW * 0.5 + 0.03), 0.43, 0), DarkWood, default, false));
                Plain(Cyl(tv, 0.035, 2.0, tp + V(0, R.TowerH + 1.0, 0), new Rgba(0.85f, 0.85f, 0.85f), default, false));
                Plain(Box(tv, V(0.05, 0.42, 0.7), tp + V(0, R.TowerH + 1.75, 0.36), col, default, false));
                // What's left when it falls (shown by the client once the synced HP hits 0).
                var rb = new GameObject(GdFormat.F("Rubble%d", (long)t)).transform;
                rb.SetParent(t0, false);
                Rubble[t] = rb.gameObject;
                for (int i = 0; i < 7; i++)
                {
                    double a = i * 2.4;
                    Plain(Box(rb, V(0.45, 0.3, 0.35), tp + V(Math.Cos(a) * (0.2 + i * 0.12), 0.15, Math.Sin(a) * (0.2 + i * 0.12)), Brick, V(0, i * 37, 0), false));
                }
                if (Build.Draws)
                {
                    SiegeLooks.Tower(tv, t);
                    SiegeLooks.Rubble(rb, t);
                    SiegeLooks.Bunker(t0, t);
                    SiegeLooks.Gunner(t0, t, cp.ToUnity());
                    SiegeLooks.Colours(t0, t, R.Yard(t, new Vec2(8.4f, -11.45f)).ToUnity());
                }
                rb.gameObject.SetActive(false);
                Plain(Box(t0, V(4.6, 0.02, 3.2), tp + V(R.F(t) * 0.7, 0.01, 0), col.Darkened(0.3), default, false));
                foreach (double cx in new[] { -1.25, 1.25, 1.95 })
                    foreach (double cz in new[] { -1.25, 1.25 })
                        Plain(Box(t0, V(0.09, R.RoofY, 0.09), tp + V(R.F(t) * cx, R.RoofY * 0.5, cz), Wood.Lightened(0.2), default, false));
                // The UPGRADES and SHOP counters: a button per thing on a slanted console, its name and price on an LED.
                BuildCounter(t, 1, R.Upgrades, "upg");
                Build.Board(t0, "UPGRADES", R.Yard(t, new Vec2(12.6f, 11.55f)), 180.0, 36);
                BuildCounter(t, -1, R.Shop, "shop");
                Build.Board(t0, "SHOP", R.Yard(t, new Vec2(13.9f, -11.55f)), 0.0, 36);
            }
            // Kenney neighbourhood around the play area (visual only)
            Build.Surround(t0, Vec3.Zero, new Vec2(21, 12), 17, "nwe");
            Unseen();
            ClientBuild();
        }

        /// <summary>(the client's arcs, ghosts, bars and UI: NS-11 / NS-12)</summary>
        partial void ClientBuildImpl();
        void ClientBuild()
        {
            if (!Game.Roster.Dedicated)
                ClientBuildImpl();
        }

        /// <summary>neighbor_siege.gd:336-397 _build_counter: a slanted console along the yard's edge (zs = +1: the +z edge,
        /// facing -z; -1: the -z edge), one button per item, the item standing behind it, an LED with its name and price.</summary>
        void BuildCounter(int t, int zs, SgItem[] items, string kind)
        {
            var t0 = transform;
            double x0 = items[0].At.X, x1 = items[items.Length - 1].At.X;
            double gap = (x1 - x0) / Math.Max(1, items.Length - 1);
            double length = x1 - x0 + gap;
            double zc = zs * Math.Abs(items[0].At.Y);
            var c = R.Yard(t, new Vec2((float)((x0 + x1) * 0.5), (float)zc));
            Box(t0, V(length, CounterH, CounterD), c + V(0, CounterH * 0.5, 0), new Rgba(0.27f, 0.3f, 0.32f));
            Box(t0, V(length + 0.08, 0.06, CounterD + 0.08), c + V(0, CounterH + 0.03, 0), new Rgba(0.85f, 0.58f, 0.08f), default, false);
            double a = GdMath.DegToRad(CounterTilt);
            var n = V(0, Math.Cos(a), -zs * Math.Sin(a));      // out of the console, up and toward the yard
            var up = V(0, Math.Sin(a), zs * Math.Cos(a));      // up the slope
            double front = -zs;                                // the counter's front face looks this way (z)
            var con = c + V(0, CounterH + 0.06 + 0.13, front * (CounterD * 0.5 - 0.2));
            Box(t0, V(length - 0.1, 0.05, 0.38), con, new Rgba(0.16f, 0.15f, 0.17f), V(-zs * CounterTilt, 0, 0), false);
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i];
                var at = R.Yard(t, it.At);
                string bid = GdFormat.F("%s.%d.%d", kind, (long)t, (long)i);
                AddButton(bid, t0, WorldButtonPose.Face(V(at.X, con.Y, con.Z) + n * 0.026f, n, up),
                    new ButtonOptions { Label = SiegeLooks.Say(it.Name), Glyph = "BUY", Color = it.Color, Size = V(0.3, 0.08, 0.24), Team = t, LedId = bid });
                AddLed(bid, t0, WorldButtonPose.Face(V(at.X, CounterH * 0.52, c.Z + front * (CounterD * 0.5 + 0.002)), V(0, 0, front), Vec3.UnitY),
                    new LedOptions { Size = new Vec2((float)(gap - 0.14), 0.3f), Text = GdFormat.F("%s\n$%d", SiegeLooks.Say(it.Name), (long)it.Cost) });
                // the thing itself, standing on the counter behind its button
                var on = V(at.X, CounterH + 0.06, c.Z - front * 0.14);
                switch (it.Id)
                {
                    case "melon": SiegeLooks.Ware(t0, it.Id, on.ToUnity(), 0.8f, 0.25f, 0f); break;
                    case "bowling": SiegeLooks.Ware(t0, it.Id, on.ToUnity(), 1.0f, 0.2f, 0f); break;
                    case "robot": SiegeLooks.Ware(t0, it.Id, on.ToUnity(), 0.72f, 0.16f, front > 0 ? 180f : 0f); break;
                    case "toilet": SiegeLooks.Ware(t0, it.Id, on.ToUnity(), 0.6f, 0.4f, front > 0 ? 180f : 0f); break;
                    case "patch":
                        for (int k = 0; k < 3; k++)
                            Box(t0, V(0.24, 0.11, 0.12), on + V(-0.13 + k * 0.13, 0.055 + (k % 2) * 0.11, 0), new Rgba(0.5f, 0.52f, 0.55f), default, false);
                        break;
                    case "reload":
                        Cyl(t0, 0.13, 0.04, on + V(0, 0.25, 0), new Rgba(0.85f, 0.85f, 0.8f), V(90, 0, 0), false);
                        Box(t0, V(0.04, 0.22, 0.04), on + V(0, 0.11, 0), DarkWood, default, false);
                        break;
                    case "spiked":
                        Box(t0, V(0.3, 0.3, 0.3), on + V(0, 0.15, 0), new Rgba(0.5f, 0.5f, 0.52f), default, false);
                        for (int k = 0; k < 4; k++)
                            Box(t0, V(0.05, 0.16, 0.05), on + V(-0.1 + (k % 2) * 0.2, 0.36, -0.1 + (k / 2) * 0.2), TeamCol[t], default, false);
                        break;
                }
                // (what it does, on a little card behind it: 3D text, TODO-L2)
            }
        }

        /// <summary>neighbor_siege.gd:400-416 _build_brace: a hazard-striped box on a post beside the hut, facing the catapult
        /// side; its LED counts the team cooldown down.</summary>
        void BuildBrace(int t, Rgba col)
        {
            var t0 = transform;
            var at = BracePost(t);
            var n = V(R.F(t), 0, 0);
            Box(t0, V(0.16, 1.0, 0.16), at + V(0, 0.5, 0), new Rgba(0.2f, 0.2f, 0.22f));
            Box(t0, V(0.14, 0.42, 0.5), at + V(0, 1.12, 0), new Rgba(0.95f, 0.8f, 0.15f));
            for (int k = 0; k < 3; k++)
                Box(t0, V(0.145, 0.06, 0.5), at + V(0, 0.96 + k * 0.13, 0), Black, default, false);
            AddButton(GdFormat.F("brace.%d", (long)t), t0, WorldButtonPose.Face(at + V(0, 1.12, 0) + n * 0.07f, n, Vec3.UnitY),
                new ButtonOptions { Label = "BRACE", Glyph = "BRACE", Round = true, Size = V(0.3, 0.1, 0.3), GlyphH = 0.07,
                    Color = new Rgba(0.95f, 0.35f, 0.1f), Team = t, LedId = GdFormat.F("brace.%d", (long)t) });
            AddLed(GdFormat.F("brace.%d", (long)t), t0, WorldButtonPose.Face(at + V(0, 1.55, 0) + n * 0.02f, n, Vec3.UnitY),
                new LedOptions { Size = new Vec2(0.5f, 0.2f), Text = "BRACE" });
            Box(t0, V(0.05, 0.25, 0.05), at + V(0, 1.42, 0), DarkWood, default, false);
            Box(t0, V(0.03, 0.08, 0.58), at + V(0, 1.34, 0), col.Darkened(0.2), default, false);   // (a team stripe)
        }

        /// <summary>neighbor_siege.gd:419-420 _brace_post: beside the hut, on the yard's open side, toward the catapult.</summary>
        public static Vec3 BracePost(int t) => R.Yard(t, new Vec2((float)(R.Tower.X - 1.0), (float)(R.Tower.Y + 2.15)));
    }
}

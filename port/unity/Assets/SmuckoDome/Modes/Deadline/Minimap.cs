using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>
    /// Cards P4-DL-52/53: games/deadline/minimap.gd, the radar (client only). The data half (minimap.gd:166-319:
    /// centre, camera yaw, teammates, the coworkers near or in sight with one ray each at 15 Hz, the rooms opened by
    /// a BFS through the open doors, the icons) is plain C#; the plan is Core <see cref="MinimapPlan.BakePlan"/> baked
    /// once into a texture; the drawing (358-476) is IMGUI (placeholder look: the plan rotated round your arrow, dim
    /// rooms, locked doors, icons as squares, dots, the rim pins). M cycles small -> big -> hidden.
    /// </summary>
    public sealed class Minimap
    {
        public const double Near = 12.0, Sight = 30.0, RefreshHz = 15.0;
        public static readonly Vec2 Margin = new Vec2(16, 14);

        readonly DeadlineMode _m;
        public int View = MinimapPlan.Small;
        public Vec2 Size = new Vec2((float)MinimapPlan.Size, (float)MinimapPlan.Size);
        public Vec2 Position = Margin;
        public byte[] Plan;
        Texture2D? _tex;
        double _t;

        // refreshed at RefreshHz (labs read these)
        public Vec2 Center;
        public double Yaw;
        public bool HaveMe;
        public readonly List<(int Pid, Vec2 Pos, Rgba Col, bool Down)> Mates = new List<(int, Vec2, Rgba, bool)>();
        public readonly List<Vec2> Zeds = new List<Vec2>();
        public readonly bool[] RoomsOpen = new bool[Floor.Rooms.Length];
        public readonly int[] Doors = new int[Floor.Doors.Length];
        public readonly List<(string Kind, Vec2 Pos, Rgba Col)> Icons = new List<(string, Vec2, Rgba)>();
        public bool Power, ElevatorHere;

        public Minimap(DeadlineMode m)
        {
            _m = m;
            RoomsOpen[(int)Room.Farm] = true;
            Plan = MinimapPlan.BakePlan();
            SetView(MinimapPlan.Small);
        }

        /// <summary>minimap.gd:96-111 _set_view (the big map: centred, BIG_UP over the middle).</summary>
        public void SetView(int v)
        {
            View = v;
            if (v == MinimapPlan.Small)
            {
                Position = Margin;
                Size = new Vec2((float)MinimapPlan.Size, (float)MinimapPlan.Size);
            }
            else if (v == MinimapPlan.Big)
            {
                Size = new Vec2(Floor.W, Floor.H) * (float)MinimapPlan.BigPx + new Vec2(24, 24);
                Position = new Vec2(1280 * 0.5f - Size.X * 0.5f, 720 * 0.5f - Size.Y * 0.5f - 62f);
            }
        }

        public Vec2 ToMap(Vec2 p) => MinimapPlan.ToMap(View, Center, Yaw, Size, p);
        public bool OnDisc(Vec2 p) => MinimapPlan.OnDisc(View, Center, Yaw, Size, p);

        PlayerBody? MyBody() => _m.PlayerOf(_m.Game.Net.MyId);

        double CamYaw() => (_m.Game as GameSession)?.Rig is ICameraRig r ? r.Yaw : 0.0;

        Vec2 Centre()
        {
            var b = MyBody();
            if (b != null)
            {
                var p = b.Position;
                return new Vec2(p.X, p.Z);
            }
            if ((_m.Game as GameSession)?.Rig is ICameraRig r)
                return new Vec2(r.CamPosition.X, r.CamPosition.Z);
            return new Vec2(Floor.Start.X, Floor.Start.Z);
        }

        /// <summary>Every frame on a drawing peer (minimap.gd:166-193 _process): M, then the data at REFRESH_HZ.</summary>
        public void Frame(double dt, bool mPressed)
        {
            if (mPressed)
                SetView((View + 1) % 3);
            if (View == MinimapPlan.Hidden)
                return;
            _t -= dt;
            if (_t <= 0.0)
            {
                _t = 1.0 / RefreshHz;
                Refresh();
                return;
            }
            Yaw = CamYaw();
            Center = Centre();
        }

        /// <summary>minimap.gd:225-306 _refresh.</summary>
        public void Refresh()
        {
            var cl = _m.Cl;
            Yaw = CamYaw();
            Center = Centre();
            HaveMe = MyBody() != null;
            Power = cl != null && cl.Pw;
            ElevatorHere = cl != null && cl.S == "elevator";
            var dp = cl != null ? cl.D : Array.Empty<int>();
            for (int d = 0; d < Floor.Doors.Length; d++)
                Doors[d] = d < dp.Length && dp[d] < 0 ? 1 : 0;
            for (int r = 0; r < RoomsOpen.Length; r++)
                RoomsOpen[r] = false;
            RoomsOpen[(int)Room.Farm] = true;
            RoomsOpen[(int)Room.Cab] = true;
            bool grew = true;
            while (grew)
            {
                grew = false;
                for (int d = 0; d < Floor.Doors.Length; d++)
                {
                    if (Doors[d] == 0)
                        continue;
                    int a = Floor.Doors[d].RoomA, b = Floor.Doors[d].RoomB;
                    if (RoomsOpen[a] != RoomsOpen[b])
                    {
                        RoomsOpen[a] = true;
                        RoomsOpen[b] = true;
                        grew = true;
                    }
                }
            }
            // teammates (UP shows, DOWN flashes; BENCH / OUT / HIRE are off the floor)
            Mates.Clear();
            int me = _m.Game.Net.MyId;
            foreach (var kv in _m.View.P)
            {
                int pid = kv.Key;
                if (pid == me || kv.Value.Count < 4)
                    continue;
                int st = Convert.ToInt32(kv.Value[3]);
                if (st != (int)DlSt.Up && st != (int)DlSt.Down)
                    continue;
                var q = _m.PlayerOf(pid);
                if (q == null)
                    continue;
                Mates.Add((pid, new Vec2(q.Position.X, q.Position.Z), q.Color, st == (int)DlSt.Down));
            }
            // coworkers: near, or seen (one ray each)
            Zeds.Clear();
            var eye = new Vec3(Center.X, 1.5f, Center.Y);
            var mb = MyBody();
            var ex = new List<int>();
            if (mb != null)
            {
                eye = mb.Position + new Vec3(0, 1.4f, 0);
                ex.Add(mb.Eid);
            }
            foreach (var zp in ZedPositions())
            {
                double d2 = Vec2.Distance(zp, new Vec2(eye.X, eye.Z));
                if (d2 <= Near)
                    Zeds.Add(zp);
                else if (d2 <= Sight && _m.Game.Physics.Ray(eye, new Vec3(zp.X, 1.2f, zp.Y), 1u, ex) == null)
                    Zeds.Add(zp);
            }
            // icons
            Icons.Clear();
            var pk = _m.S.Perks.Count > 0 ? _m.S.Perks : Floor.ClassicPerks();
            var grey = new Rgba(0.5f, 0.5f, 0.5f);
            for (int i = 0; i < Floor.Perks.Length; i++)
            {
                var P = Floor.Perks[i];
                string nm = i < pk.Count ? pk[i] : P.Name;
                var col = Floor.PerkCol.TryGetValue(nm, out var c) ? c : Rgba.White;
                Icons.Add(("perk", new Vec2((float)P.X, (float)P.Z), Power ? col : Lerp(col, grey, 0.65f)));
            }
            Icons.Add(("power", Floor.Breaker, Power ? new Rgba(0.55f, 0.95f, 0.4f) : new Rgba(1.0f, 0.85f, 0.2f)));
            Icons.Add(("augmentor", Floor.Copier, Power ? new Rgba(0.75f, 0.4f, 1.0f) : new Rgba(0.5f, 0.42f, 0.58f)));
            Icons.Add(("elevator", (Floor.CabLo + Floor.CabHi) * 0.5f, new Rgba(0.6f, 0.85f, 1.0f)));
            if (cl != null)
                foreach (int s in DeadlineWire.ClBoxSpots(cl))
                {
                    var B = Floor.BoxSpots[s];
                    bool real = cl.Bx.Spot == s;
                    Icons.Add(("box", new Vec2((float)B.X, (float)B.Z), new Rgba(0.3f, 0.85f, 1.0f, real ? 1.0f : 0.6f)));
                }
        }

        static Rgba Lerp(Rgba a, Rgba b, float k) => new Rgba(a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k, a.A + (b.A - a.A) * k);

        /// <summary>minimap.gd:340-351: the coworkers as this client draws them; a host with no drawn copies reads the
        /// server's table.</summary>
        List<Vec2> ZedPositions()
        {
            if (_m.ClZeds.Count > 0)
            {
                var o = new List<Vec2>();
                double now = Time.realtimeSinceStartupAsDouble;
                foreach (var v in _m.ClZeds.Values)
                {
                    var p = DeadlineMode.ClDrawn(v, now);
                    o.Add(new Vec2(p.X, p.Z));
                }
                return o;
            }
            return _m.Game.IsServer && _m.Crowd != null ? MinimapPlan.ZedPositions(_m.Crowd.Z) : new List<Vec2>();
        }

        // ------------------------------------------------------------------ drawing (IMGUI, placeholder look)

        Texture2D Tex()
        {
            if (_tex != null)
                return _tex;
            int w = Floor.W * MinimapPlan.Px, h = Floor.H * MinimapPlan.Px;
            _tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++)
            {
                var c = MinimapPlan.Colors[Plan[i]];
                px[i] = new Color(c.R, c.G, c.B, c.A);
            }
            _tex.SetPixels32(px);
            _tex.Apply();
            return _tex;
        }

        static Color C(Rgba c) => new Color(c.R, c.G, c.B, c.A);

        /// <summary>minimap.gd:340-476 _draw / _draw_map, from OnGUI (canvas 1280x720 scaled to the screen).</summary>
        public void Draw()
        {
            if (View == MinimapPlan.Hidden)
                return;
            var keep = GUI.matrix;
            float k = Screen.height / 720f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1));
            var o = new Vector2(Position.X, Position.Y);
            GUI.color = new Color(0.04f, 0.05f, 0.06f, 0.85f);
            GUI.DrawTexture(new Rect(o.x, o.y, Size.X, Size.Y), Texture2D.whiteTexture);
            // the plan: rotated about the radar's middle (the camera's forward up), you in the middle
            var mid = o + new Vector2(Size.X, Size.Y) * 0.5f;
            float s = View == MinimapPlan.Big ? (float)MinimapPlan.BigPx : (float)(MinimapPlan.Size * 0.5 / MinimapPlan.Range);
            var lo = ToMap(new Vec2(Floor.X0, Floor.Z0));
            var mat = GUI.matrix;
            if (View == MinimapPlan.Small)
                GUIUtility.RotateAroundPivot((float)GdMath.RadToDeg(Yaw), mid * k);
            GUI.color = Color.white;
            var planLo = View == MinimapPlan.Small ? mid + new Vector2((Floor.X0 - Center.X) * s, (Floor.Z0 - Center.Y) * s) : o + new Vector2(lo.X, lo.Y);
            GUI.DrawTexture(new Rect(planLo.x, planLo.y, Floor.W * s, Floor.H * s), Tex());
            GUI.color = new Color(0.04f, 0.05f, 0.06f, 0.62f);
            for (int r = 0; r < Floor.Rooms.Length; r++)
                if (!RoomsOpen[r])
                {
                    var R = Floor.Rooms[r];
                    GUI.DrawTexture(new Rect(planLo.x + (R.X0 - Floor.X0) * s, planLo.y + (R.Z0 - Floor.Z0) * s, (R.X1 - R.X0) * s, (R.Z1 - R.Z0) * s), Texture2D.whiteTexture);
                }
            for (int d = 0; d < Floor.Doors.Length; d++)
            {
                if (Doors[d] == 1)
                    continue;
                var D = Floor.Doors[d];
                GUI.color = D.Debris ? new Color(0.62f, 0.42f, 0.22f) : new Color(1.0f, 0.68f, 0.15f);
                float a = D.From, b = D.To, c = D.Coord;
                var r = D.Axis == "z" ? new Rect(a, c - 0.25f, b - a, 0.5f) : new Rect(c - 0.25f, a, 0.5f, b - a);
                GUI.DrawTexture(new Rect(planLo.x + (r.x - Floor.X0) * s, planLo.y + (r.y - Floor.Z0) * s, r.width * s, r.height * s), Texture2D.whiteTexture);
            }
            GUI.matrix = mat;
            // icons, coworkers, teammates, you: upright, a fixed pixel size
            foreach (var e in Icons)
                if (OnDisc(e.Pos))
                    Dot(o, ToMap(e.Pos), View == MinimapPlan.Big ? 6f : 4.2f, C(e.Col));
            foreach (var zp in Zeds)
                if (OnDisc(zp))
                    Dot(o, ToMap(zp), View == MinimapPlan.Big ? 3f : 2.3f, new Color(1.0f, 0.16f, 0.1f));
            foreach (var e in Mates)
            {
                var col = C(e.Col);
                var at = ToMap(e.Pos);
                if (View == MinimapPlan.Small && !OnDisc(e.Pos))
                {
                    var dir = Vec2.Normalize(at - Size * 0.5f);
                    at = Size * 0.5f + dir * (float)(MinimapPlan.Size * 0.5 - 5.4);
                }
                if (e.Down)
                    Cross(o, at, View == MinimapPlan.Big ? 8f : 6.5f, !SmuckoDome.Game.Feel.Flashing.Reduced && Time.realtimeSinceStartup % 0.5f < 0.25f);   // (bigger, a shape of its own; it blinks red and white, or with Reduce flashing stands)
                else
                    Dot(o, at, View == MinimapPlan.Big ? 4.5f : 3.4f, col);
            }
            if (HaveMe || View == MinimapPlan.Small)
                Dot(o, ToMap(Center), 4.5f, Color.white);
            GUI.color = Color.white;
            GUI.matrix = keep;
        }

        /// <summary>A coworker who's down: a red cross on white.</summary>
        static void Cross(Vector2 o, Vec2 at, float r, bool turned)
        {
            var red = new Color(0.9f, 0.08f, 0.05f);
            Dot(o, at, r, turned ? red : Color.white);
            GUI.color = turned ? Color.white : red;
            float a = r * 0.8f, b = r * 0.28f;
            GUI.DrawTexture(new Rect(o.x + at.X - a, o.y + at.Y - b, 2 * a, 2 * b), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(o.x + at.X - b, o.y + at.Y - a, 2 * b, 2 * a), Texture2D.whiteTexture);
        }

        static void Dot(Vector2 o, Vec2 at, float r, Color col)
        {
            GUI.color = new Color(0, 0, 0, 0.85f);
            GUI.DrawTexture(new Rect(o.x + at.X - r - 1, o.y + at.Y - r - 1, 2 * r + 2, 2 * r + 2), Texture2D.whiteTexture);
            GUI.color = col;
            GUI.DrawTexture(new Rect(o.x + at.X - r, o.y + at.Y - r, 2 * r, 2 * r), Texture2D.whiteTexture);
        }
    }
}

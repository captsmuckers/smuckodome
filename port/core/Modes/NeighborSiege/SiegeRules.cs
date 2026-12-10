using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.NeighborSiege
{
    /// <summary>
    /// scripts/modes/neighbor_siege.gd, the pure parts (cards P4-NS-02..05; golden data tools/port_export/siege_rules.gd).
    /// This file (P4-NS-02): constants 19-88, the yard geometry and the deterministic catapult arc 136-247, slots
    /// 626-688, the bucket 960-977 and _reach 1166-1176. SiegeRules.Economy.cs (NS-03): buttons, shop, upgrades,
    /// money, damage, tower down, brace. SiegeFlags.cs (NS-04): the synced flags and everything the client reads from
    /// them. SiegeBots.cs (NS-05): bot_input.
    /// Engine side (PC cards NS-06..12): build_static, server_start, pieces, snapping, flight, landing, catching, the
    /// robot, the client arcs / ghosts / bars / UI, labs.
    /// </summary>
    public static partial class SiegeRules
    {
        /// <summary>neighbor_siege.gd:19</summary>
        public const double BuildTime = 20.0;
        /// <summary>neighbor_siege.gd:20 (240 -&gt; 180, review 3.7: a game that can stall)</summary>
        public const double RoundTime = 180.0;
        /// <summary>neighbor_siege.gd:21 catch reach (1.7 -&gt; 1.2, review 3.7 S5), and you must face the shot:</summary>
        public const double CatchR = 1.2;
        /// <summary>neighbor_siege.gd:22 cos of the widest angle between where you look and where it comes from (60 deg)</summary>
        public const double CatchFace = 0.5;
        /// <summary>neighbor_siege.gd:23 catapult pivot distance from the fence</summary>
        public const double PivotX = 7.0;
        /// <summary>neighbor_siege.gd:24</summary>
        public const double PivotY = 1.0;
        /// <summary>neighbor_siege.gd:25 pivot -&gt; front end (toward the enemy)</summary>
        public const double ArmPad = 1.6;
        /// <summary>neighbor_siege.gd:26 pivot -&gt; bucket (away from the enemy)</summary>
        public const double ArmBucket = 2.2;
        /// <summary>neighbor_siege.gd:27 resting arm angle (front up, bucket down)</summary>
        public const double RestR = 17.0;
        /// <summary>neighbor_siege.gd:28</summary>
        public const double FireR = -28.0;
        /// <summary>neighbor_siege.gd:29</summary>
        public const double LaunchAngle = 55.0;
        /// <summary>neighbor_siege.gd:30</summary>
        public const double Reload = 4.0;
        /// <summary>neighbor_siege.gd:31</summary>
        public const double FenceH = 2.0;
        /// <summary>neighbor_siege.gd:32 player-only wall over the fence: nobody walks, jumps or gets flung over</summary>
        public const double BarrierH = 14.0;
        /// <summary>neighbor_siege.gd:33 a player whose centre is this far into the other yard is sent home</summary>
        public const double HomeX = 0.35;
        /// <summary>neighbor_siege.gd:34</summary>
        public const double TargetY = 1.3;
        /// <summary>neighbor_siege.gd:35 m/s the landing ring slides at full stick</summary>
        public const double AimSpeed = 10.0;
        /// <summary>neighbor_siege.gd:36 deg/s the turntable follows it (a sudden jump would swat the bucket)</summary>
        public const double TurnSpeed = 90.0;
        /// <summary>neighbor_siege.gd:37 ring limits in their yard: distance from the fence...</summary>
        public const double AimNear = 2.5;
        /// <summary>neighbor_siege.gd:38</summary>
        public const double AimFar = 19.5;
        /// <summary>neighbor_siege.gd:39 ...and to either side</summary>
        public const double AimSide = 10.5;
        /// <summary>neighbor_siege.gd:41 the tower, in yard coordinates (x = distance from the fence, z).</summary>
        public static readonly Vector2 Tower = new Vector2(15.5f, -2.5f);
        /// <summary>neighbor_siege.gd:42 footprint (square)</summary>
        public const double TowerW = 1.3;
        /// <summary>neighbor_siege.gd:43 just under the hut roof</summary>
        public const double TowerH = 2.2;
        /// <summary>neighbor_siege.gd:44</summary>
        public const double TowerHp = 100.0;
        /// <summary>neighbor_siege.gd:45 tower damage per kg*m/s of impact</summary>
        public const double DmgK = 0.05;
        /// <summary>neighbor_siege.gd:46 slower than this is a bump, not a hit</summary>
        public const double MinHitV = 4.0;
        /// <summary>neighbor_siege.gd:47 however light the junk, a real hit chips it</summary>
        public const double MinDmg = 2.0;
        /// <summary>neighbor_siege.gd:48</summary>
        public const double MaxDmg = 30.0;
        /// <summary>neighbor_siege.gd:49 per wind-up robot bonk (one every 0.8 s while it's at the tower)</summary>
        public const double RobotDmg = 1.0;
        /// <summary>neighbor_siege.gd:50 the toilet's splash on top of its own hit, when it lands within 4 m</summary>
        public const double ToiletDmg = 12.0;
        /// <summary>neighbor_siege.gd:51 a shot that hits a hut piece still does this share of its damage to the tower</summary>
        public const double HutBleed = 0.25;
        /// <summary>neighbor_siege.gd:52 allowance per HP dealt...</summary>
        public const double PayPerHp = 0.3;
        /// <summary>neighbor_siege.gd:53 ...and for the team taking it</summary>
        public const double PityPerHp = 0.1;
        /// <summary>neighbor_siege.gd:54 the BRACE ability, per team</summary>
        public const double BraceCd = 40.0;
        /// <summary>neighbor_siege.gd:55 the gunner post, relative to the pivot (x toward the enemy)</summary>
        public static readonly Vector2 SeatSpot = new Vector2(-0.3f, 3.3f);
        /// <summary>neighbor_siege.gd:56 $ per second per team during the siege</summary>
        public const double Income = 0.75;
        /// <summary>neighbor_siege.gd:57</summary>
        public const double BuildIncome = 0.25;
        /// <summary>neighbor_siege.gd:58 each launched thing that lands in their yard pays this</summary>
        public const double Delivery = 1.0;
        /// <summary>neighbor_siege.gd:59 junk per team before the pile stops refilling</summary>
        public const int AmmoCap = 10;
        /// <summary>neighbor_siege.gd:60</summary>
        public const double JunkEvery = 6.0;
        /// <summary>neighbor_siege.gd:61 the bucket reloads itself from junk this close</summary>
        public const double LoadR = 6.0;
        /// <summary>neighbor_siege.gd:62 how close to your tower a fort piece snaps on</summary>
        public const double SnapR = 2.8;
        /// <summary>neighbor_siege.gd:63 underside of the hut roof (the tower tops out at 2.2)</summary>
        public const double RoofY = 2.32;
        /// <summary>neighbor_siege.gd:64</summary>
        public const double WallY = 1.55;
        /// <summary>neighbor_siege.gd:68-69 fort slots round the tower, in fill order.</summary>
        public static readonly SgSlotDef[] Slots =
        {
            new SgSlotDef("roof", 0.5, 0.0), new SgSlotDef("front", 1.2, 0.0), new SgSlotDef("roof", -0.45, 0.0),
            new SgSlotDef("roof", 1.45, 0.0), new SgSlotDef("side", 0.0, -1.2), new SgSlotDef("side", 0.0, 1.2),
            new SgSlotDef("front", 2.3, 0.0), new SgSlotDef("back", -1.2, 0.0),
        };
        /// <summary>neighbor_siege.gd:71-76 the allowance shop: one shot each, dropped straight into your bucket.</summary>
        public static readonly SgItem[] Shop =
        {
            new SgItem("melon", "WATERMELON", 10, "splat! knocks people over", new Vector2(11.8f, -10.75f), new Rgba(0.35f, 0.85f, 0.35f)),
            new SgItem("bowling", "BOWLING BALL", 20, "smashes fort pieces", new Vector2(13.2f, -10.75f), new Rgba(0.6f, 0.5f, 1.0f)),
            new SgItem("robot", "WIND-UP ROBOT", 25, "walks to their tower, chips it", new Vector2(14.6f, -10.75f), new Rgba(0.8f, 0.85f, 0.95f)),
            new SgItem("toilet", "THE TOILET", 50, "flattens a fort, +12 splash", new Vector2(16.0f, -10.75f), new Rgba(1.0f, 0.85f, 0.2f)),
        };
        /// <summary>neighbor_siege.gd:79-83 team upgrades: bought once, they last the whole round.</summary>
        public static readonly SgItem[] Upgrades =
        {
            new SgItem("patch", "BRICK PATCH", 15, "+15 HP (3 max, +$10 each)", new Vector2(11.0f, 10.75f), new Rgba(0.85f, 0.45f, 0.35f)),
            new SgItem("reload", "QUICK RELOAD", 30, "reload 4 s -> 2.5 s", new Vector2(12.6f, 10.75f), new Rgba(0.4f, 0.85f, 0.9f)),
            new SgItem("spiked", "SPIKED JUNK", 35, "+50% tower damage", new Vector2(14.2f, 10.75f), new Rgba(0.95f, 0.55f, 0.2f)),
        };
        /// <summary>neighbor_siege.gd:84</summary>
        public const double PatchHp = 15.0;
        /// <summary>neighbor_siege.gd:85</summary>
        public const int PatchMax = 3;
        /// <summary>neighbor_siege.gd:86 each patch costs this much more than the last</summary>
        public const int PatchStep = 10;
        /// <summary>neighbor_siege.gd:87</summary>
        public const double QuickReload = 2.5;
        /// <summary>neighbor_siege.gd:88</summary>
        public const double SpikedMul = 1.5;
        /// <summary>neighbor_siege.gd:834</summary>
        public static readonly string[] AmmoJunk = { "block", "tire", "flamingo", "block", "tire", "recliner" };
        /// <summary>The project gravity _g() 206 reads (physics/3d/default_gravity).</summary>
        public const double Gravity = 9.8;

        // ------------------------------------------------------------------ geometry (P4-NS-02)

        /// <summary>neighbor_siege.gd:136-138 _f: RED is on -x and fires toward +x; the direction toward the enemy.</summary>
        public static double F(int t) => t == 0 ? 1.0 : -1.0;

        /// <summary>neighbor_siege.gd:141-142 _yard: yard coordinates (x = distance from the fence) -&gt; world.</summary>
        public static Vector3 Yard(int t, Vector2 v, double y = 0.0) => new Vector3((float)(-F(t) * v.X), (float)y, v.Y);

        /// <summary>neighbor_siege.gd:145-146</summary>
        public static Vector3 Pivot(int t) => new Vector3((float)(-F(t) * PivotX), (float)PivotY, 0f);

        /// <summary>neighbor_siege.gd:149-150</summary>
        public static double BaseYaw(int t) => t == 0 ? 0.0 : GdMath.PI;

        /// <summary>neighbor_siege.gd:154-155 the tower's footprint centre on the ground.</summary>
        public static Vector3 TowerPos(int t) => Yard(t, Tower);

        /// <summary>neighbor_siege.gd:158-159</summary>
        public static Vector3 UpgPos(int t, int i) => Yard(t, Upgrades[i].At);

        /// <summary>neighbor_siege.gd:162-163</summary>
        public static Vector3 SeatPos(int t) => Pivot(t) + new Vector3((float)(F(t) * SeatSpot.X), (float)-PivotY, SeatSpot.Y);

        /// <summary>neighbor_siege.gd:166-167</summary>
        public static Vector3 Dir(double yaw) => new Vector3((float)Math.Cos(yaw), 0f, (float)-Math.Sin(yaw));

        /// <summary>neighbor_siege.gd:170-171 Basis(UP, yaw) * Basis(Z, r_deg) at the pivot.</summary>
        public static SgXf ArmXfY(int t, double yaw, double rDeg)
        {
            double r = GdMath.DegToRad(rDeg);
            Vector3 Col(Vector3 e) => e.Rotated(GdVec.Back, r).Rotated(GdVec.Up, yaw);
            return new SgXf(Col(GdVec.Right), Col(GdVec.Up), Col(GdVec.Back), Pivot(t));
        }

        /// <summary>neighbor_siege.gd:174-175</summary>
        public static Vector3 RestBucket(int t, double yaw) => ArmXfY(t, yaw, RestR).Mul(new Vector3((float)-ArmBucket, 0.3f, 0f));

        /// <summary>neighbor_siege.gd:179-181 where team t's ring may go: inside the other yard, clear of the fence.</summary>
        public static Vector3 ClampTgt(int t, Vector3 v)
        {
            double f = F(t);
            return new Vector3((float)(f * GdMath.Clamp(v.X * f, AimNear, AimFar)), 0f, (float)GdMath.Clamp(v.Z, -AimSide, AimSide));
        }

        /// <summary>neighbor_siege.gd:186-192 _shot: [start, velocity, landing point, flight time]. Deterministic.</summary>
        public static (Vector3 From, Vector3 Vel, Vector3 Target, double Time) Shot(int t, double yaw, double dist)
        {
            Vector3 from = RestBucket(t, yaw);
            Vector3 target = Pivot(t) + Dir(yaw) * (float)dist;
            target.Y = (float)TargetY;
            Vector3 vel = VelTo(from, target);
            double hv = new Vector2(vel.X, vel.Z).LengthGd();
            double time = new Vector2(target.X - from.X, target.Z - from.Z).LengthGd() / Math.Max(hv, 0.1);
            return (from, vel, target, time);
        }

        /// <summary>neighbor_siege.gd:196-203 launch velocity (at LAUNCH_ANGLE, no drag) that lands at target.</summary>
        public static Vector3 VelTo(Vector3 from, Vector3 target)
        {
            var flat = new Vector3(target.X - from.X, 0f, target.Z - from.Z);
            double d = flat.LengthGd();
            double th = GdMath.DegToRad(LaunchAngle);
            double dy = target.Y - from.Y;
            double den = 2.0 * Math.Cos(th) * Math.Cos(th) * (d * Math.Tan(th) - dy);
            double v = Math.Sqrt(Gravity * d * d / Math.Max(den, 0.1));
            return flat.Normalized() * (float)v * (float)Math.Cos(th) + GdVec.Up * (float)v * (float)Math.Sin(th);
        }

        /// <summary>neighbor_siege.gd:210-211</summary>
        public static bool Near2(Vector3 a, Vector3 b, double r) => new Vector2(a.X - b.X, a.Z - b.Z).LengthGd() < r;

        /// <summary>neighbor_siege.gd:215-218 a fort slot's centre (roof slots: the underside).</summary>
        public static Vector3 SlotPos(int t, int k)
        {
            var s = Slots[k];
            Vector3 g = TowerPos(t);
            return new Vector3((float)(g.X + F(t) * s.X), (float)(s.Kind == "roof" ? RoofY : WallY), (float)(g.Z + s.Z));
        }

        /// <summary>neighbor_siege.gd:221-222</summary>
        public static Vector3 ShopPos(int t, int i) => Yard(t, Shop[i].At);

        /// <summary>neighbor_siege.gd:230-231 home_dir (team identity: turned toward your own tower).</summary>
        public static Vector3 HomeDir(int team, Vector3 from) => Yard(team, Tower) - from;

        /// <summary>neighbor_siege.gd:234-236 spawn_point for a player of team t (team_of(pid) is the caller's).</summary>
        public static Vector3 SpawnPoint(int t, int idx) => Yard(t, new Vector2((float)(5.0 + (idx % 2) * 1.3), (float)(3.8 + (idx / 2 % 3) * 1.3)), 1.3);

        // ------------------------------------------------------------------ slots, bucket, reach (P4-NS-02)

        /// <summary>neighbor_siege.gd:626-631 _count: entities whose meta (ammo / fort) is team t.</summary>
        public static int Count(SgState s, int t, string meta)
        {
            int n = 0;
            foreach (var e in s.Entities)
            {
                int? v = meta == "ammo" ? e.AmmoTeam : meta == "fort" ? e.FortTeam : null;
                if (v.HasValue && v.Value == t)
                    n++;
            }
            return n;
        }

        /// <summary>neighbor_siege.gd:634-638</summary>
        public static Vector3 Dims(SgData d)
        {
            if (d.Size.HasValue)
                return d.Size.Value;
            double r = d.Radius ?? 0.4;
            return new Vector3((float)(r * 2.0), (float)(d.Height ?? 0.8), (float)(r * 2.0));
        }

        /// <summary>neighbor_siege.gd:642-671 where a piece sits in a slot: walls stand up, roofs lie flat.</summary>
        public static SgXf SlotXf(int t, int k, SgData d)
        {
            string kind = Slots[k].Kind;
            var fwd = new Vector3((float)F(t), 0f, 0f);
            var side = new Vector3(0f, 0f, 1f);
            Vector3 dims = Dims(d);
            Vector3 pos = SlotPos(t, k);
            Vector3 bx = GdVec.Right, by = GdVec.Up, bz = GdVec.Back;
            if (!((d.Shape ?? "box") == "cyl" && kind != "roof"))
            {
                var ax = new List<int> { 0, 1, 2 };
                GdSort.Custom(ax, (a, c) => Axis(dims, a) > Axis(dims, c));
                Vector3[] want = kind switch
                {
                    "roof" => new[] { side, fwd, GdVec.Up },
                    "side" => new[] { fwd, GdVec.Up, side },
                    _ => new[] { side, GdVec.Up, fwd },
                };
                var cols = new Vector3[3];
                for (int i = 0; i < 3; i++)
                    cols[ax[i]] = want[i];
                bx = cols[0]; by = cols[1]; bz = cols[2];
                if (Det(bx, by, bz) < 0f)
                    bz = -bz;
                if (kind == "roof")
                    pos.Y += Axis(dims, ax[2]) * 0.5f;
            }
            return new SgXf(bx, by, bz, pos);
        }

        static float Axis(Vector3 v, int i) => i == 0 ? v.X : (i == 1 ? v.Y : v.Z);

        /// <summary>Basis.determinant() of the basis with columns x, y, z.</summary>
        static float Det(Vector3 x, Vector3 y, Vector3 z) =>
            x.X * (y.Y * z.Z - z.Y * y.Z) - y.X * (x.Y * z.Z - z.Y * x.Z) + z.X * (x.Y * y.Z - y.Y * x.Z);

        /// <summary>neighbor_siege.gd:674-679 the first empty slot (-1 = full).</summary>
        public static int FreeSlot(SgState s, int t)
        {
            for (int k = 0; k < Slots.Length; k++)
            {
                var p = s.Slots[t][k];
                if (p == null || !p.HasSlot)
                    return k;
            }
            return -1;
        }

        /// <summary>neighbor_siege.gd:2216-2222 _free_slot_count (used by the bots).</summary>
        public static int FreeSlotCount(SgState s, int t)
        {
            int n = 0;
            for (int k = 0; k < Slots.Length; k++)
            {
                var p = s.Slots[t][k];
                if (p == null || !p.HasSlot)
                    n++;
            }
            return n;
        }

        /// <summary>neighbor_siege.gd:683-685 close enough to team t's standing tower for a piece to snap on.</summary>
        public static bool AtTower(SgState s, int t, Vector3 pos, double r = SnapR)
        {
            Vector3 c = TowerPos(t) + new Vector3((float)(F(t) * 0.7), 0f, 0f);
            return s.Hp[t] > 0.0 && Near2(pos, c, r);
        }

        /// <summary>neighbor_siege.gd:717-718 _piece_hp: 3 for bouncy pieces, else 2.</summary>
        public static int PieceHp(SgPiece piece) => (piece.Data?.Bounce ?? 0.0) > 0.5 ? 3 : 2;

        /// <summary>neighbor_siege.gd:943-944 _yaw</summary>
        public static double Yaw(SgState s, int t) => BaseYaw(t) + GdMath.DegToRad(s.Cats[t].Aim);

        /// <summary>neighbor_siege.gd:955-956 _aim_settled</summary>
        public static bool AimSettled(SgState s, int t) => Math.Abs(s.Cats[t].AimWant - s.Cats[t].Aim) < 0.3;

        /// <summary>neighbor_siege.gd:960-975 _bucket: things sitting in the bucket (free props; no people, frozen or
        /// held things). The query is w.ShapeHits(bucket + up 0.35, 0.95).</summary>
        public static List<SgPiece> Bucket(SgState s, ISiegeWorld w, int t, double yaw)
        {
            var found = new List<SgPiece>();
            foreach (var b in w.ShapeHits(RestBucket(t, yaw) + GdVec.Up * 0.35f, (double)0.95f))   // SphereShape3D.radius is a float
            {
                if (!b.Rigid || found.Contains(b) || b.Freeze)
                    continue;
                if (b.IsPlayer || b.Grabbers > 0)
                    continue;   // people never fly: no AIR MAIL into their yard
                found.Add(b);
            }
            return found;
        }

        /// <summary>neighbor_siege.gd:1166-1174 _reach: how far a body reaches out from its centre.</summary>
        public static double Reach(SgPiece b)
        {
            if (b.IsPlayer)
                return 0.4;
            var d = b.Data;
            if (d == null)
                return 0.2;
            if (d.Size.HasValue)
            {
                Vector3 v = d.Size.Value;
                // max_axis_index: x < y ? (y < z ? Z : Y) : (x < z ? Z : X)
                float m = v.X < v.Y ? (v.Y < v.Z ? v.Z : v.Y) : (v.X < v.Z ? v.Z : v.X);
                return GdMath.Clamp(m * 0.4, 0.15, 0.45);
            }
            return GdMath.Clamp(d.Radius ?? 0.2, 0.15, 0.45);
        }
    }
}

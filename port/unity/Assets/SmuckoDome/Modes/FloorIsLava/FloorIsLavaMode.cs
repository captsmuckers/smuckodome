using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// games/floor_is_lava/game.gd (THE FLOOR IS LAVA, Free-for-all) on RoundModeBase over Core: the tower
    /// (<see cref="LavaBuild"/>, played into colliders by <see cref="LavaBuilder"/>) and the match rules
    /// (<see cref="LavaRules"/>: the lava machine, touch / hot foot / toast, lurkers, floors, furniture, bots).
    /// Card P4-FIL-15 (this file: META, the camera, build_static, the seed), FIL-16 (FloorIsLavaMode.Server.cs: the
    /// rules' wiring), FIL-17 (FloorIsLavaMode.Client.cs: the state message, the lava plane, the lids' swing),
    /// FIL-18 (LavaDecor), the labs (FloorIsLavaMode.Labs.cs). Players are predicted kinematic platformer bodies with
    /// parkour (KinematicMover, cards S-CLIMB-01..03).
    /// Not yet: the critters (FIL-19b: enemies.gd), sounds' playback, the lamps / daylight spill / pants / eyes / bubbles.
    /// </summary>
    public sealed partial class FloorIsLavaMode : RoundModeBase, ILevelSeedReceiver
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "floor_is_lava",
            Name = "THE FLOOR IS LAVA",
            Type = MatchFormat.FreeForAll,
            Music = "floor_is_lava",
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "The melt is filling the foundry from the ground up. Climb hall by hall to the roof. Last one dry wins.",
                How = new[]
                {
                    "When the lava reaches your floor, the hatches in its ceiling creak open. Find a way up to one before it catches you: not everything you can climb goes anywhere.",
                    "Push into a ladder, rope, pipe or climbing wall to climb it, {jump} to leap off. Jump at a ledge to pull yourself up.",
                    "Touch the lava once and your pants catch fire. Twice, you're toast and lurk in the lava: {grab} drags things under, {slap} splashes, and once you can pull someone in to swap places.",
                },
                Tip = "Look around while you wait: the lava stops for a few seconds when it reaches your floor. Your pants go out when you reach a new floor.",
                Team = "Free-for-all",
            },
            ShotCam = "-9,1.7,6.5,2,4.5,-6",
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "level", ["label"] = "TOWER", ["help"] = "GENERATED: a new foundry every match. CLASSIC: the hand-built one. SEED: replay one." },
                new GdDict<string, object?>
                {
                    ["id"] = "enemies", ["label"] = "PESTS", ["default"] = "some",
                    ["help"] = "A rat, a wasp, a ghost...: each floor may have one pest that knocks you about. SOME: about a third of the floors. LOTS: most.",
                    ["choices"] = new List<object?> { new List<object?> { "off", "OFF" }, new List<object?> { "some", "SOME" }, new List<object?> { "lots", "LOTS" } },
                },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "lava_moves", "lava_jump_feel", "lava_jump_net", "lava_routes", "lava_decoys", "lava_cam", "lava_pace", "lava_float", "lava_touch",
                "lava_unstuck", "lava_climb", "lava_climb_16", "lava_sfx", "lava_sfx_net", "lava_procgen", "lava_seed_net", "floor_is_lava_settings",
                "lava_pk_feel", "lava_pk_net", "lava_pk_reach", "lava_en_plan", "lava_en_net", "lava_en_off", "lava_en_clean", "lava_climb_en", "lava_en_spots" },
        };

        public override ModeMeta Meta => MetaTable;

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");
        static readonly string[] ProcgenLabs = { "lava_procgen", "lava_seed_net", "lava_seed_client", "lava_en_spots" };

        /// <summary>The tower: every peer builds it from the seed (Core LavaBuild's records + hashes).</summary>
        public LavaBuild Tower = null!;
        public LavaBuilder? Builder;
        readonly Transform[] _fl = new Transform[LB.NF + 1];
        /// <summary>The shell's boxes and what each is of floor k: they get their surface when the seed says which hall that is.</summary>
        readonly List<(GameObject Box, string What, int K)> _shell = new List<(GameObject, string, int)>();
        public long TowerSeed => Tower.TowerSeed;
        public string LayoutHash => Tower.LayoutHash;
        public string BuiltHash => Tower.BuiltHash;
        GameSession Gs => (GameSession)Game;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        /// <summary>Climb volume ids: the labs' rigs start here (the tower's start at 0).</summary>
        const int RigClimbIds = 10000;
        int _rigClimb = RigClimbIds;

        public override void Configure()
        {
            base.Configure();
            RoundTime = LavaRules.RoundSecs;
            MoveProfile = "platformer";   // crisp starts / stops, the leading camera (profiles.gd)
            PredictMovement = true;       // the owner predicts its own body (KinematicMover + parkour)
            CamDist = Profiles.Cam["platformer"].Dist;
            CamPitch = Profiles.Cam["platformer"].Pitch;
            SpawnCenter = new Vec3(0, 1.0f, 4.5f);
            KillY = -6.0;
            TieRound = false;
            QuietGo = true;   // (no GO! banner: no on-screen notices in this game)
            Rounds.MatchDecidedInstead = () => true;   // game.gd:1506 _match_decided: one climb is the match
            Tower = new LavaBuild(!Build.Draws);
            NetSetup();
            if (Game.IsServer)
                ServerConfigure();
        }

        void OnDestroy()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
            Enemies?.Dispose();
        }

        /// <summary>Every body is a predicted kinematic one (PHASE2 2.2: "body": "kin").</summary>
        public override SpawnData SpawnData(int pid)
        {
            var d = base.SpawnData(pid);
            d.Values["body"] = "kin";
            return d;
        }

        // ================================================================== the level (every peer, game.gd:373-435)

        public static int FloorOf(double y) => LB.FloorOf(y);

        public override Aabb CamRoom(Vec3 focus) => CamBounds(focus);

        /// <summary>game.gd:345-352 cam_bounds: the room the orbit camera belongs in.</summary>
        public static Aabb CamBounds(Vec3 focus)
        {
            int k = LB.FloorOf(focus.Y - 1.0);
            if (k >= LB.NF)
                return new Aabb(Vec3.Zero, Vec3.Zero);
            return new Aabb(new Vec3((float)-LB.HX, (float)LB.B(k), (float)-LB.HZ), new Vec3((float)(LB.HX * 2.0), (float)LB.Clear, (float)(LB.HZ * 2.0)));
        }

        public override void BuildStatic()
        {
            for (int k = 0; k <= LB.NF; k++)
            {
                var n = new GameObject("Floor" + k).transform;
                n.SetParent(transform, false);
                _fl[k] = n;
            }
            float hx = (float)LB.HX, hz = (float)LB.HZ, wt = (float)LB.WallT, fh = (float)LB.FH, slab = (float)LB.Slab;
            // the ground floor slab, the yard and the neighbourhood (it all goes under)
            _shell.Add((Build.Box(transform, new Vec3(hx * 2 + wt * 2, slab, hz * 2 + wt * 2), new Vec3(0, -slab * 0.5f, 0), LB.FloorCols[0]), "floor", 0));
            Build.Surround(transform, new Vec3(0, -0.6f, 0), new Vec2(hx + 6, hz + 6), 7, "nwe", 10.0);
            Build.Box(transform, new Vec3(hx * 2 + 8, 0.2f, 7), new Vec3(0, -0.45f, hz + 3.5f), LB.Asphalt, default, false);
            // the shell (closed on all four sides)
            for (int k = 0; k < LB.NF; k++)
            {
                float b = (float)LB.B(k);
                float yc = b + fh * 0.5f - slab;
                foreach (float s in new[] { -1f, 1f })
                    _shell.Add((Build.Box(transform, new Vec3(hx * 2 + wt * 2, fh, wt), new Vec3(0, yc, s * (hz + wt * 0.5f)), LB.Siding), "wall", k));
                foreach (float s in new[] { -1f, 1f })
                    _shell.Add((Build.Box(transform, new Vec3(wt, fh, hz * 2), new Vec3(s * (hx + wt * 0.5f), yc, 0), LB.Siding), "wall", k));
                // (a white band went round the house here, as one plate over the whole floor: it lay across the hatches, and an open one looked shut)
            }
            // hard walls: player-only barriers round the footprint
            WallIn(new Vec3(-hx, -2.0f, -hz), new Vec3(hx, 0, hz), LB.RoofY + 14.0);
            if (Lab.StartsWith("lava_", StringComparison.Ordinal))
                Build.Box(transform, new Vec3(8, 1, 8), LavaRules.Bench + new Vec3(0, -0.5f, 0), new Rgba(0.5f, 0.6f, 0.45f));   // the labs' bench
            BuildLabRigs();
            if (Build.Draws)
                MakeLavaPlane();
            if (Game.IsServer)
            {
                BuildLayout(LevelSeedFor("fil", new GdDict<string, object?>
                {
                    ["classic_labs"] = "lava_", ["seeded_labs"] = new List<object?>(ProcgenLabs),
                }, Lab));
                LevelSeedSync.SendAll(Game, TowerSeed);
            }
            // (a client builds the layout when the server says which seed: OnLevelSeed)
        }

        /// <summary>game.gd:_climb_vol for the labs' rigs (ids from 10000, the same on every peer).</summary>
        public ClimbVolume RigClimb(Vec3 c, Vec3 size, Vec3 n, double top) => ClimbVolume.Make(transform, _rigClimb++, c, size, n, top);

        /// <summary>game.gd:459-526 _build_layout: Core builds the records and ops; they're played into the scene here.</summary>
        public void BuildLayout(long s)
        {
            if (Tower.TowerSeed >= 0)
                return;
            float t0 = Time.realtimeSinceStartup;
            Tower.BuildLayout(s);
            Builder = new LavaBuilder(transform, _fl, 0);
            foreach (var (box, what, k) in _shell)
                LavaLooks.Skin(box, what, Tower.Order[k]);
            Builder.Boxed = (o, g) =>
            {
                if (o.Par == "root" && Math.Abs(o.Size.Y - LB.Slab) < 0.001)
                    LavaLooks.Skin(g, "floor", Tower.Order[Math.Clamp((int)Math.Round((o.Pos.Y + LB.Slab * 0.5) / LB.FH), 0, LB.NF)]);
                else if (o.Par == "lid" && o.Size.X > 0.2f)
                    LavaLooks.Lid(g);
                else if (o.Par.Length == 2 && o.Par[0] == 'f' && o.Par[1] - '0' is int k && k >= 0 && k <= LB.NF)
                {
                    if (o.Collide && LavaLooks.Block(_fl[k], g, o.Pos, o.Size, o.Rot, Tower.Order[k]))
                        return;
                    if (k == LB.NF)
                        LavaLooks.Skin(g, "wall", 7);
                    else
                        LavaLooks.Tone(g, o.Size.ToUnity(), o.Col.ToUnity());
                }
            };
            Builder.Modelled = (o, par) =>
            {
                int k = o.Par.Length == 2 && o.Par[0] == 'f' ? o.Par[1] - '0' : LB.FloorOf(o.Pos.Y);
                return LavaLooks.Model(par, o.Name, o.Pos, o.Fit, o.Yaw, Tower.Order[Math.Clamp(k, 0, LB.NF)]);
            };
            Builder.Looks = o =>
            {
                if (o.Kind == "room" && o.K >= 0 && o.K < LB.NF)
                {
                    LavaLooks.Frame(_fl[o.K], Tower, o.K);
                    LavaLooks.Lights(_fl[o.K], Tower, o.K);
                }
                if (o.Kind == "decor" && o.K >= 0 && o.K <= LB.NF)
                    LavaLooks.Furnish(_fl[o.K], Tower, o.K);
            };
            Builder.Play(Tower.Ops);
            LavaLooks.Lights(_fl[LB.NF], Tower, LB.NF);
            Builder.ApplyLids(Game.IsServer && R != null ? R.Lk : (IReadOnlyList<int>)ClLkApplied);
            Debug.Log(GdFormat.F("[FIL] Floor Is Lava tower %d (%s): layout %s built %s (%d ops, %d colliders, %d climbs, %d ms)", s, s == 0 ? "classic" : "generated",
                LayoutHash.Length >= 8 ? LayoutHash.Substring(0, 8) : LayoutHash, BuiltHash.Length >= 8 ? BuiltHash.Substring(0, 8) : BuiltHash,
                (long)Tower.Ops.Count, (long)Builder.Colliders, (long)Builder.Climbs.Count, (long)((Time.realtimeSinceStartup - t0) * 1000)));
            if (Game.IsServer)
                ServerLayoutBuilt();
            else
                SeedClientTick();
        }

        /// <summary>game.gd:443-445 _pick_seed's key, 448-449 level_key.</summary>
        public override string LevelKey() => LevelSeedSync.LevelKey("fil", TowerSeed);
        public string TowerName() => TowerSeed < 0 ? "" : LevelSeedSync.Label(TowerSeed, "Tower");

        /// <summary>game.gd:453-455 _c_seed.</summary>
        public void OnLevelSeed(string method, long seed) => BuildLayout(seed);

        /// <summary>game.gd:2585-2594 tab_card: the META card with the tower's name in its corner chip.</summary>
        public override TabCardData? TabCard()
        {
            if (TowerSeed < 0)
                return null;
            var c = TabCardData.FromMeta("floor_is_lava:" + TowerSeed, Title != "" ? Title : MetaTable.Name, MetaTable.Card);
            c.Team = MetaTable.Card.Team + "  ·  " + TowerName();
            return c;
        }
    }
}

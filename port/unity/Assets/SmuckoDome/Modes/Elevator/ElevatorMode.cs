using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.Elevator;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using R = SmuckoDome.Core.Modes.Elevator.ElevatorRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Elevator
{
    /// <summary>
    /// scripts/modes/elevator.gd (Elevator of Doom) on ModeBase over Core <see cref="ElevatorRules"/> (P4-ELV-01..03): the
    /// shaft and the heckler balcony with its three DOOM world buttons (ELV-04); the platform as kinematics posed from the
    /// rules' transforms every tick, cracked / lava tiles re-skinned, grease, the riders' slide and wind forces (ELV-05);
    /// riders, falls, slaps and shoves, the safety-demo dummy, the free fall's low gravity (ELV-06); the 19 hijinks
    /// (ElevatorMode.Events.cs, ELV-07); hecklers, pies, the comeback, the HUD and results (ELV-08); bots
    /// (ElevatorMode.Bots.cs, ELV-10) and the labs (ElevatorMode.Labs.cs, ELV-11..14). Clients learn FLOORS from the HUD's
    /// "elev_fl" (ELV-09 quirk kept); the ride speed stays encoded in the counterweight's spin (elevator.gd:743, 327-332).
    /// TODO-L2: models, labels, the floor dial's numbers, the scrolling stripes, music and sounds.
    /// </summary>
    public sealed partial class ElevatorMode : ModeBase, IRosterView
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "elevator",
            Name = "ELEVATOR OF DOOM",
            Type = "Free-for-all",
            Length = "MEDIUM",
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Be the LAST ONE ON the elevator as it falls, faster every floor.",
                How = new[]
                {
                    "It tips toward the weight and you slide downhill: crowd a side to tip a rival off, {slap} to shove them over the edge.",
                    "Step off cracked and glowing tiles, {jump} the low beam, stay out of the middle when the trap door shakes.",
                    "Out? {grab} a pie, {slap} throws it: 2 hits on riders and you're back on (once). Aim at a DOOM button and {grab} to send a hijink down.",
                    "Ends when one rider is left. Still a crowd at G: SUDDEN DEATH, the floor falls apart until one is left.",
                },
                Tip = "If everyone runs one way, go the other: the whole floor tips them off for you.",
                Team = "Free-for-all",
            },
            Settings = R.SettingsRows(),
            Labs = new[] { "elev_tilt", "elev_tiles", "elev_demo", "elev_events", "elev_heckle", "elev_run", "elev_mid", "elev_crowd", "elev_ffa", "elev_ot", "elev_bots" },
        };

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        public readonly R Rl = new R(new Core.Rng.GodotGlobalRandom(0));
        GameSession Gs => (GameSession)Game;

        // entities (server)
        KinematicBody? _frame, _dot, _cw, _gauge, _needle, _beam;
        readonly List<KinematicBody?> _tiles = new List<KinematicBody?>();
        readonly List<KinematicBody> _rails = new List<KinematicBody>();
        readonly KinematicBody?[] _caps = new KinematicBody?[3];
        PropBody? _dummy;
        readonly GdDict<int, ElvBody> _uncleBody = new GdDict<int, ElvBody>();
        readonly List<int> _piePile = new List<int>();
        Quat _lastTileRot = Quat.Identity;

        static readonly Rgba Black = new Rgba(0, 0, 0), White = new Rgba(1, 1, 1);

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B);
        static List<object?> V(Vec3 v) => L(v.X, v.Y, v.Z);
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }

        public static Quat FromBasis(Vec3 bx, Vec3 by, Vec3 bz)
            => Quat.Normalize(Quat.CreateFromRotationMatrix(new System.Numerics.Matrix4x4(bx.X, bx.Y, bx.Z, 0, by.X, by.Y, by.Z, 0, bz.X, bz.Y, bz.Z, 0, 0, 0, 0, 1)));
        static Quat Rot(ElvXf x) => FromBasis(x.X, x.Y, x.Z);

        /// <summary>elevator.gd:171-179 _lab_crew</summary>
        int LabCrew() => Lab switch
        {
            "elev_crowd" => 16,
            "elev_events" or "elev_mid" or "elev_bots" => 6,
            "elev_heckle" or "elev_ot" => 3,
            _ => 4,
        };

        public override void Configure()
        {
            CamPitch = -42.0;
            Title = "ELEVATOR OF DOOM";
            Blurb = "Last one on the elevator wins.";
            KillY = -3.0;
            CamFixed = true;
            CamFocus = new Vec3(0, 0.5f, -1.0f);
            CamOffset = new Vec3(0, 9.5f, 9.0f);
            SpawnCenter = new Vec3(0, 1.3f, 0);
            Rl.Title = Title;
            Scoring = new ModeScoring(this);
            int n = Lab.StartsWith("elev", StringComparison.Ordinal) ? LabCrew() : (Game != null ? Game.Roster.Players.Count : 1);
            Rl.SetGrid(R.GridFor(n));
            CamDist = Rl.CamDist;
        }

        // ------------------------------------------------------------------ IRosterView (ModeScoring)
        bool IRosterView.IsBotClient(int pid) => Game.Roster.IsBot(pid);
        bool IRosterView.InRoster(int pid) => Game.Roster.Players.Has(pid);
        bool IRosterView.HasBody(int pid) => Game.PlayersByPeer.Has(pid);
        bool IRosterView.InLab => Game.Roster.Lab != "" || LabOverride != "";
        string IRosterView.NameOf(int pid) => Rl.PNameOf(pid);

        // ------------------------------------------------------------------ the world (every peer, elevator.gd:251-297)

        public override void BuildStatic()
        {
            WallIn(new Vec3(-9.7f, -20, -13.7f), new Vec3(9.7f, 0, 9.5f), 80.0);   // hard walls: nobody leaves the map
            var shaft = new Rgba(0.25f, 0.25f, 0.3f);
            Build.Box(transform, new Vec3(0.5f, 60, 26), new Vec3(-10, 0, -3), shaft, default, false);
            Build.Box(transform, new Vec3(0.5f, 60, 26), new Vec3(10, 0, -3), shaft, default, false);
            Build.Box(transform, new Vec3(20, 60, 0.5f), new Vec3(0, 0, -14), new Rgba(0.2f, 0.2f, 0.24f), default, false);
            // the loser balcony, with the DOOM buttons at the back
            float bw = (float)R.BalconyW;
            var b0 = R.Balcony;
            var rail = new Rgba(0.6f, 0.6f, 0.6f);
            Build.Box(transform, new Vec3(bw, 0.4f, 3.4f), b0 + new Vec3(0, -0.2f, 0), new Rgba(0.5f, 0.5f, 0.55f));
            Build.Box(transform, new Vec3(bw, 1.0f, 0.15f), b0 + new Vec3(0, 0.5f, 1.65f), rail);
            Build.Box(transform, new Vec3(0.15f, 1.0f, 3.4f), b0 + new Vec3(-bw / 2, 0.5f, 0), rail);
            Build.Box(transform, new Vec3(0.15f, 1.0f, 3.4f), b0 + new Vec3(bw / 2, 0.5f, 0), rail);
            Build.Barrier(transform, new Vec3(bw, 6, 0.2f), b0 + new Vec3(0, 3.0f, 1.8f));
            // (TODO-L2: the trashcan and plant models)
            for (int i = 0; i < 3; i++)
            {
                var b = b0 + new Vec3((float)R.DoomX[i], 0, -1.1f);
                Build.Box(transform, new Vec3(1.1f, 0.5f, 1.1f), b + new Vec3(0, 0.25f, 0), new Rgba(0.85f, 0.75f, 0.2f));
                // World buttons: aim at the big red cap and click. The cap is the server's kinematic puppet (it sits
                // pressed in while it recharges), so the button is only the picker; the LED shows its state.
                WorldBtns.Add(this, "doom" + i, transform, WorldButtonPose.Face(R.CapPos(i, false), Vec3.UnitY, -Vec3.UnitZ),
                    new ButtonOptions { Label = R.DoomNames[i], Visual = false, Sphere = true, Size = new Vec3(0.9f, 0.22f, 0.9f), LedId = "doom" + i });
                WorldBtns.Led(this, "doom" + i, transform, WorldButtonPose.Face(b + new Vec3(0, 0.25f, 0.555f), Vec3.UnitZ, Vec3.UnitY),
                    new LedOptions { Size = new Vec2(1.0f, 0.3f), Text = R.DoomNames[i] });
            }
            // under the balcony: the lean gauge and the floor dial
            Build.Box(transform, new Vec3(9.6f, 0.5f, 0.2f), b0 + new Vec3(0, -0.45f, 1.75f), new Rgba(0.35f, 0.35f, 0.4f), default, false);
            foreach (var x in new[] { R.GaugePos.X, R.DialPos.X })
                Build.Box(transform, new Vec3(0.08f, 0.5f, 0.08f), new Vec3(x, (float)(R.GaugePos.Y + R.GaugeR + 0.2), R.GaugePos.Z - 0.05f), new Rgba(0.2f, 0.2f, 0.2f), default, false);
            Build.Cyl(transform, R.GaugeR, 0.1, R.GaugePos, new Rgba(0.12f, 0.12f, 0.14f), new Vec3(90, 0, 0), false);
            Build.Cyl(transform, R.GaugeR * R.SafeDeg / R.TiltMax, 0.12, R.GaugePos + new Vec3(0, 0, 0.01f), new Rgba(0.25f, 0.7f, 0.3f), new Vec3(90, 0, 0), false);
            Build.Cyl(transform, R.GaugeR, 0.1, R.DialPos, new Rgba(0.12f, 0.12f, 0.14f), new Vec3(90, 0, 0), false);
            // (TODO-L2: the LEAN / FLOOR labels, the dial's numbers, the scrolling stripes)
        }

        // ------------------------------------------------------------------ the server's entities (elevator.gd:335-388)

        public override void ServerStart()
        {
            Rl.Rand = Game.Rng;
            Rl.EventBody = EventBody;
            Rl.Lab = Lab;
            Rl.Floors = (int)GdVar.Int(Setting("floors") ?? (long)R.FloorsDefault);
            Rl.FloorN = Rl.Floors;
            int n = Lab.StartsWith("elev", StringComparison.Ordinal) ? LabCrew() : Game.Roster.Players.Count;
            Rl.SetGrid(R.GridFor(n));
            CamDist = Rl.CamDist;
            Rl.BuildPlatform();
            BuildPlatformEntities();
            _cw = Kin(R.CwPos + new Vec3(0, 8, 0), Quat.Identity,
                P(("shape", "cyl"), ("radius", 0.45), ("height", 2.2), ("color", L(0.35, 0.32, 0.3)), ("nocol", true)),
                P(("shape", "cyl"), ("radius", 0.03), ("height", 30.0), ("offset", L(0, 16, 0)), ("color", L(0.2, 0.2, 0.2)), ("nocol", true)));
            _gauge = Kin(R.GaugePos + new Vec3(0, 0, 0.15f), Quat.Identity,
                P(("shape", "sphere"), ("radius", 0.17), ("color", L(1, 0.15, 0.1)), ("nocol", true)));
            _needle = Kin(R.DialPos, Quat.Identity,
                P(("size", L(0.1, R.GaugeR * 0.62, 0.05)), ("offset", L(0, R.GaugeR * 0.31, 0.12)), ("color", L(1, 0.2, 0.15)), ("nocol", true)),
                P(("shape", "cyl"), ("radius", 0.14), ("height", 0.1), ("rot", L(90, 0, 0)), ("offset", L(0, 0, 0.12)), ("color", L(0.9, 0.9, 0.9)), ("nocol", true)));
            for (int i = 0; i < 3; i++)
                _caps[i] = Kin(R.CapPos(i, false), Quat.Identity, P(("shape", "cyl"), ("radius", 0.42), ("height", 0.22), ("color", L(0.95, 0.12, 0.1))));
        }

        KinematicBody Kin(Vec3 pos, Quat rot, params GdDict<string, object?>[] parts)
        {
            var l = new List<object?>();
            foreach (var p in parts) l.Add(p);
            return (KinematicBody)Gs.SpawnAt("kinematic", pos, rot, P(("parts", l)));
        }

        static GdDict<string, object?> TilePart(Rgba c) => P(("size", L(R.Tile - 0.04, 0.3, R.Tile - 0.04)), ("color", C(c)));

        static GdDict<string, object?>[] CrackedParts()
        {
            var dark = L(0.15, 0.1, 0.08);
            return new[]
            {
                TilePart(R.CrackCol),
                P(("size", L(1.5, 0.02, 0.06)), ("offset", L(0, 0.16, 0)), ("rot", L(0, 40, 0)), ("color", dark), ("nocol", true)),
                P(("size", L(0.9, 0.02, 0.05)), ("offset", L(0.2, 0.16, 0.15)), ("rot", L(0, -55, 0)), ("color", dark), ("nocol", true)),
                P(("size", L(0.6, 0.02, 0.05)), ("offset", L(-0.3, 0.16, -0.2)), ("rot", L(0, 100, 0)), ("color", dark), ("nocol", true)),
            };
        }

        /// <summary>elevator.gd:355-388 _build_platform's entities: frame (cables, steel frame, the green ring), the tiles,
        /// the rails and the weight dot.</summary>
        void BuildPlatformEntities()
        {
            foreach (var e in new EntityBase?[] { _frame, _dot })
                if (e != null && e.Valid) Gs.Despawn(e.Eid);
            foreach (var e in _tiles)
                if (e != null && e.Valid) Gs.Despawn(e.Eid);
            foreach (var e in _rails)
                if (e != null && e.Valid) Gs.Despawn(e.Eid);
            _tiles.Clear();
            _rails.Clear();
            double half = Rl.Half;
            var parts = new List<GdDict<string, object?>>();
            double c = half - 0.2;
            foreach (var x in new[] { -c, c })
                foreach (var z in new[] { -c, c })
                    parts.Add(P(("size", L(0.06, 30, 0.06)), ("color", L(0.2, 0.2, 0.2)), ("nocol", true), ("offset", L(x, 15, z))));
            foreach (var s in new[] { -1.0, 1.0 })
            {
                parts.Add(P(("size", L(2 * half + 0.1, 0.12, 0.12)), ("color", L(0.3, 0.3, 0.33)), ("nocol", true), ("offset", L(0, -0.2, s * half))));
                parts.Add(P(("size", L(0.12, 0.12, 2 * half + 0.1)), ("color", L(0.3, 0.3, 0.33)), ("nocol", true), ("offset", L(s * half, -0.2, 0))));
            }
            double rr = half * R.SafeDeg / R.TiltMax;
            for (int k = 0; k < 20; k++)
            {
                double a = Math.PI * 2 * k / 20.0;
                parts.Add(P(("size", L(0.1, 0.03, rr * Math.PI * 2 / 20.0 * 0.8)), ("color", L(0.2, 0.95, 0.3)), ("nocol", true),
                    ("offset", L(Math.Cos(a) * rr, 0.17, Math.Sin(a) * rr)), ("rot", L(0, -a * 180.0 / Math.PI, 0))));
            }
            var px = Rl.PlatformXf;
            _frame = Kin(px.Origin, Rot(px), parts.ToArray());
            for (int i = 0; i < Rl.Grid * Rl.Grid; i++)
                _tiles.Add(Kin(px * Rl.TileLocal(i), Rot(px), TilePart(R.TileCol)));
            foreach (var r in Rl.RailDef)
                _rails.Add(Kin(px * r.Pos, Rot(px), P(("size", V(r.Size)), ("color", L(0.85, 0.7, 0.2)))));
            _dot = Kin(px * new Vec3(0, 0.18f, 0), Rot(px),
                P(("shape", "cyl"), ("radius", 0.3), ("height", 0.04), ("color", L(1, 0.12, 0.08)), ("nocol", true)),
                P(("shape", "cyl"), ("radius", 0.12), ("height", 0.05), ("color", L(1, 1, 1)), ("nocol", true)));
        }

        /// <summary>Every kinematic to the pose the rules gave it this tick (elevator.gd:724-747, 761-814, 929-933, 1153).</summary>
        void PoseAll()
        {
            var px = Rl.PlatformXf;
            _frame?.MoveTo(px.Origin, Rot(px));
            _dot?.MoveTo(Rl.DotXf.Origin, Rot(Rl.DotXf));
            _gauge?.MoveTo(Rl.GaugeBallPos, Quat.Identity);
            _needle?.MoveTo(Rl.NeedleXf.Origin, Rot(Rl.NeedleXf));
            for (int i = 0; i < _rails.Count && i < 4; i++)
                _rails[i].MoveTo(Rl.RailXf[i].Origin, Rot(Rl.RailXf[i]));
            _cw?.MoveTo(Rl.CwXf.Origin, Rot(Rl.CwXf));
            for (int i = 0; i < 3; i++)
                _caps[i]?.MoveTo(Rl.CapNow[i], Quat.Identity);
            for (int i = 0; i < _tiles.Count && i < Rl.TileXf.Count; i++)
                if (_tiles[i] is KinematicBody t && t.Valid && Rl.TileXf[i] is ElvXf x)
                    t.MoveTo(x.Origin, Rot(x));
            if (_beam != null && _beam.Valid && Rl.Beam)
                _beam.MoveTo(Rl.BeamXf.Origin, Rot(Rl.BeamXf));
        }

        // ------------------------------------------------------------------ the rules' view

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;

        void Sync()
        {
            Rl.Lab = Lab;
            Rl.NetNames.Clear();
            Rl.NetBots.Clear();
            foreach (var kv in Game.Roster.Players)
            {
                Rl.NetNames[kv.Key] = kv.Value.Name;
                if (Game.Roster.IsBot(kv.Key))
                    Rl.NetBots[kv.Key] = true;
            }
            var seen = new HashSet<int>();
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                seen.Add(kv.Key);
                if (!Rl.Players.TryGetValue(kv.Key, out var b))
                    Rl.Players[kv.Key] = b = new ElvBody { Tag = "p" + kv.Key, IsPlayer = true, Pid = kv.Key };
                b.PName = pb.PName;
                b.Pos = pb.Position;
                b.Vel = pb.Velocity;
                b.Mass = pb.Mass;
                b.Eliminated = pb.Eliminated;
                b.Benched = pb.Benched;
                b.InVehicle = pb.Vehicle != null;
            }
            foreach (var k in Rl.Players.Keys())
                if (!seen.Contains(k))
                    Rl.Players.Remove(k);
            if (Rl.Dummy != null && _dummy != null && _dummy.Valid)
            {
                Rl.Dummy.Pos = _dummy.Position;
                Rl.Dummy.Vel = _dummy.Velocity;
            }
            foreach (var u in Rl.Uncles.ToArray())
            {
                int eid = int.Parse(u.Tag.Substring(5));
                if (Game.Entities.TryGetValue(eid, out var e) && e is EntityBase eb && eb.Valid)
                {
                    u.Pos = eb.Position;
                    u.Vel = eb.Velocity;
                }
                else
                    Rl.Uncles.Remove(u);
            }
        }

        /// <summary>The rules' decisions back on the bodies, then the call log in order.</summary>
        void Apply()
        {
            foreach (var b in Rl.Players.Values())
                if (PlayerOf(b.Pid) is PlayerBody pb)
                {
                    pb.Eliminated = b.Eliminated;
                    pb.ButtonMask = (int)b.ButtonMask;
                }
            var log = new List<ElvCall>(Rl.Log);
            Rl.Log.Clear();
            foreach (var c in log)
            {
                switch (c.Kind)
                {
                    case "say":
                        Game.Announce(c.Text, c.B);
                        break;
                    case "fx":
                        Game.Fx(c.Text, c.V, c.X);
                        break;
                    case "force":
                        BodyOf(c.Text)?.ApplyCentralForce(c.V);
                        break;
                    case "imp":
                        BodyOf(c.Text)?.ApplyCentralImpulse(c.V);
                        break;
                    case "knock":
                        if (BodyOf(c.Text) is PlayerBody kp) kp.Knock(c.X);
                        break;
                    case "respawn":
                        if (BodyOf(c.Text) is PlayerBody rp) Respawn(rp, c.V);
                        break;
                    case "slip":
                        if (BodyOf(c.Text) is KinematicBody sk) sk.Slippery = c.B;
                        break;
                    case "flag":
                        if (c.I < _tiles.Count && _tiles[c.I] is KinematicBody fk) fk.NetFlags = c.B ? 1 : 0;
                        break;
                    case "reskin":
                        Reskin(c.I, c.Text == "crack" ? CrackedParts() : new[] { TilePart(c.Text == "lava" ? R.LavaCol : R.TileCol) });
                        break;
                    case "despawn":
                        Despawn(c.Text);
                        break;
                    case "spawn":
                        SpawnFor(c);
                        break;
                    case "pies":
                        StockPies(R.Balcony + new Vec3(0, 0.1f, 0.6f), c.I, R.BalconyW * 0.4);
                        break;
                    case "led":
                        WorldBtns.SetLed("m", c.Text, c.Text2, LedCol(c.Text2));
                        break;
                    case "flash":
                        WorldBtns.Flash(c.I, "m", c.Text, c.Text2, 1.2);
                        break;
                    case "rebuild":
                        BuildPlatformEntities();
                        break;
                }
            }
        }

        static Rgba LedCol(string t)
        {
            if (t == "-") return new Rgba(0.5f, 0.5f, 0.5f);
            if (t == "WAIT") return new Rgba(1, 0.7f, 0.25f);
            if (t.Length > 0 && char.IsDigit(t[0])) return new Rgba(1, 0.35f, 0.25f);
            return new Rgba(0.4f, 1, 0.45f);
        }

        /// <summary>A rules tag to its entity: "p{pid}", "prop" (the demo dummy), "uncle{eid}", "tile{i}", "beam".</summary>
        EntityBase? BodyOf(string tag)
        {
            if (tag.StartsWith("p", StringComparison.Ordinal) && tag != "prop" && int.TryParse(tag.Substring(1), out int pid))
                return PlayerOf(pid);
            if (tag == "prop")
                return _dummy != null && _dummy.Valid ? _dummy : null;
            if (tag.StartsWith("uncle", StringComparison.Ordinal))
                return Game.Entities.TryGetValue(int.Parse(tag.Substring(5)), out var e) && e is EntityBase eb && eb.Valid ? eb : null;
            if (tag.StartsWith("tile", StringComparison.Ordinal))
            {
                int i = int.Parse(tag.Substring(4));
                return i < _tiles.Count && _tiles[i] is KinematicBody t && t.Valid ? t : null;
            }
            if (tag == "beam")
                return _beam != null && _beam.Valid ? _beam : null;
            return null;
        }

        void Despawn(string tag)
        {
            var e = BodyOf(tag);
            if (tag.StartsWith("tile", StringComparison.Ordinal))
            {
                int i = int.Parse(tag.Substring(4));
                if (e != null) _lastTileRot = e.Rotation;
                if (i < _tiles.Count) _tiles[i] = null;
            }
            else if (tag == "prop")
                _dummy = null;
            else if (tag == "beam")
                _beam = null;
            if (e != null)
                Gs.Despawn(e.Eid);
        }

        /// <summary>elevator.gd:824-829 _reskin: despawn + spawn at the same pose (slippery while the grease lasts).</summary>
        void Reskin(int i, GdDict<string, object?>[] parts)
        {
            if (i >= _tiles.Count || !(_tiles[i] is KinematicBody old) || !old.Valid)
                return;
            var pos = old.Position;
            var rot = old.Rotation;
            Gs.Despawn(old.Eid);
            var t = Kin(pos, rot, parts);
            t.Slippery = Rl.GreaseT > 0.0;
            _tiles[i] = t;
        }

        void SpawnFor(ElvCall c)
        {
            if (c.Text2 == "")
            {
                // elevator.gd:883 a dropped tile: 40 kg of debris for 3 s
                Gs.SpawnAt("prop", c.V, _lastTileRot, P(("parts", new List<object?> { TilePart(R.CrackCol) }), ("mass", 40.0), ("fragility", 0.0),
                    ("life", 3.0), ("nograb", true), ("name", ""), ("vel", L(0, -2, 0))));
                return;
            }
            var d = P(("size", L(0.5, 1.6, 0.4)), ("color", L(1, 0.85, 0.2)), ("mass", 110.0), ("fragility", 0.0), ("name", ""), ("nograb", true));
            if (Rl.Dummy != null && (_dummy == null || !_dummy.Valid))
            {
                // elevator.gd:659-661 the safety-demo dummy, on the edge
                d["friction"] = 0.6;
                d["lock_tilt"] = true;
                _dummy = (PropBody)Gs.SpawnAt("prop", c.V, Quat.Identity, d);
            }
            else
            {
                // elevator.gd:684-686 his copy on the balcony
                d["frozen"] = true;
                Gs.SpawnAt("prop", c.V, Quat.Identity, d);
                if (Lab == "elev_demo")
                    LabM["dummy_on_balcony_t"] = Rl.FloorN == Rl.Floors ? Math.Round(R.DemoTime - Rl.FloorT, 2) : 99.0;
            }
        }

        /// <summary>mode.gd:666-678 stock_pies: keep n pies on the pile.</summary>
        void StockPies(Vec3 at, int n, double spread)
        {
            _piePile.RemoveAll(id => !(Game.Entities.TryGetValue(id, out var e) && e is EntityBase eb && eb.Valid));
            var g = Game.Rng;
            while (_piePile.Count < n)
            {
                var pie = Gs.SpawnAt("prop", at + new Vec3((float)g.RandfRange(-spread, spread), 0.4f, (float)g.RandfRange(-0.6, 0.6)), Quat.Identity, P(("parts", new List<object?>
                {
                    P(("shape", "cyl"), ("radius", 0.28), ("height", 0.1), ("color", L(0.8, 0.6, 0.3))),
                    P(("shape", "cyl"), ("radius", 0.24), ("height", 0.1), ("offset", L(0, 0.08, 0)), ("color", L(1, 0.97, 0.9)), ("nocol", true)),
                }), ("mass", 1.5), ("fragility", 0.0), ("splat", true), ("name", ""), ("bounce", 0.0)));
                _piePile.Add(pie.Eid);
            }
        }

        // ------------------------------------------------------------------ the tick (elevator.gd:469-564)

        bool _labStarted;

        public override void ServerTick(double dt)
        {
            base.ServerTick(dt);
            if (Lab.StartsWith("elev", StringComparison.Ordinal) && !_labStarted)
            {
                if (PlayerOf(1) == null)
                    return;
                _labStarted = true;
                LabSetup();
            }
            Sync();
            LabTickElev(dt);   // first: the host's lab inputs must be in place before the buttons are read
            AiStep(dt);
            Sync();
            Rl.Tick(dt);
            Apply();
            PoseAll();
            LowGravity();
            CheckFalls();
        }

        /// <summary>game.gd:598-607 _check_falls (after mode.server_tick, game.gd:383): players below kill_y fall, other
        /// entities 10 m lower. GameSession doesn't run it yet ("falls: later steps"), so this mode runs its own; drop
        /// this once the session does.</summary>
        void CheckFalls()
        {
            foreach (int pid in Game.PlayersByPeer.Keys())
                if (PlayerOf(pid) is PlayerBody p && p.Position.Y < KillY)
                    OnPlayerFell(p);
            foreach (var e in Game.Entities.Values())
                if (e is EntityBase eb && eb.Valid && !(eb is PlayerBody) && eb is IProp pr && eb.Position.Y < KillY - 10.0)
                    OnPropFell(pr);
        }

        /// <summary>The free fall's gravity_scale 0.45 (TUNE: Jolt value; Unity: a per-body counter-force).</summary>
        void LowGravity()
        {
            foreach (var b in Rl.Players.Values())
                if (b.GravityScale < 1.0 && PlayerOf(b.Pid) is PlayerBody pb && pb.Vehicle == null)
                    pb.ApplyCentralForce(new Vec3(0, (float)(9.8 * (1.0 - b.GravityScale) * pb.Mass), 0));
        }

        public override Vec3 SpawnPoint(int pid, int idx) => Rl.SpawnPoint(pid, idx);

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (Rl.Begun)
            {
                p.Eliminated = true;
                Respawn(p, Rl.BalconySpot());
            }
            else
                Rl.Alive[p.PeerId] = true;
        }

        public override void OnPlayerFell(IPlayer p)
        {
            Sync();
            if (Rl.Players.TryGetValue(p.PeerId, out var b))
                Rl.OnPlayerFell(b);
            else
                Respawn(p, Rl.BalconySpot());
            Apply();
        }

        public override void OnPropFell(IProp prop)
        {
            if (_dummy != null && prop.Eid == _dummy.Eid)
            {
                _dummy = null;
                Rl.Dummy = null;
            }
            Rl.Uncles.RemoveAll(u => u.Tag == "uncle" + prop.Eid);
            _ai.Remove(prop.Eid);
            Game.Despawn(prop.Eid);
        }

        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (!(b is PlayerBody pb))
                return;
            Sync();
            if (Rl.Players.TryGetValue(a.PeerId, out var ba) && Rl.Players.TryGetValue(pb.PeerId, out var bb))
            {
                Rl.OnSlap(ba, bb);
                pb.Velocity = bb.Vel;
            }
        }

        public override void OnShove(IPlayer a, IPlayer b) => OnSlap(a, b);

        /// <summary>elevator.gd:1216-1225 on_splat (+ mode.gd count_pie_hit).</summary>
        public override void OnSplat(IProp prop, IEntity body)
        {
            if (!(body is PlayerBody pb) || !(prop is PropBody pr))
                return;
            int who = pr.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
            if (who != 0 && who != pb.PeerId)
            {
                Rl.PieHits[who] = Rl.PieHits.Get(who, 0.0) + 1;
                Game.Announce(GdFormat.F("%s got pied by %s", pb.PName, Rl.PNameOf(who)));
            }
            if (!Rl.Alive.Has(pb.PeerId) || !(PlayerOf(who) is PlayerBody hp) || !hp.Eliminated || who == pb.PeerId)
                return;
            Sync();
            Rl.HecklerHit(who);
            Apply();
        }

        // ------------------------------------------------------------------ DOOM buttons (elevator.gd:1183-1213)

        public override bool ButtonEnabled(int pid, string bid)
        {
            Sync();
            return Rl.ButtonEnabled(pid, bid);
        }

        public override void ButtonRefused(int pid, string bid, string why)
        {
            Rl.ButtonRefused(pid, bid);
            Apply();
        }

        public override void OnButton(int pid, string bid)
        {
            Sync();
            Rl.OnButton(pid, bid);
            Apply();
        }

        // ------------------------------------------------------------------ the end, HUD, results

        public override bool IsOver()
        {
            if (Array.IndexOf(ScriptedLabs, Lab) >= 0 && _tl.Count > 0)
                return false;   // the scripted tests report themselves
            bool over = Rl.Winner != 0 || (Rl.Begun && Rl.Alive.IsEmpty && (Rl.StartedWith == 1 || Rl.FellT.IsEmpty));
            if (over)
                LabRoundOver();
            return over;
        }

        public override HudData Hud()
        {
            var h = Rl.Hud();
            var o = new HudData { Title = h.Title, Timer = h.Timer, Center = h.Center };
            o.Extra["chips"] = h.Chips;
            o.Extra["elev_back"] = h.Back;
            o.Extra["elev_fl"] = (long)h.Fl;
            return o;
        }

        public override string ResultsText() => Rl.ResultsText();

        public override string PromptFor(IPlayer p)
        {
            if (!p.Eliminated || (p is PlayerBody pb && pb.GrabTarget != null))
                return "";
            if (Rl.ComebackHitsOf.TryGetValue(p.PeerId, out var k) && Rl.ComebackOpen(p.PeerId))
                return GdFormat.F("{grab} pie    {slap} throw    BACK ON %d/%d", k, (long)R.ComebackHits);
            return "{grab} pie    {slap} throw";
        }

        /// <summary>elevator.gd:1786-1806 unstuck: a rider to the intact tile nearest the middle, a heckler to the balcony.</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            if (p.Eliminated || !Rl.Alive.Has(p.PeerId))
                return Rl.BalconySpot();
            int best = -1;
            double bd = 1e9;
            for (int i = 0; i < Rl.TileState.Count; i++)
                if (Rl.TileState[i] == 0 && Rl.TileLocal(i).Length() < bd)
                {
                    bd = Rl.TileLocal(i).Length();
                    best = i;
                }
            return best >= 0 ? Rl.PlatformXf * Rl.TileLocal(best) + Vec3.UnitY * 1.2f : Rl.BalconySpot();
        }

        public override string UnstuckAllowed(IPlayer p) =>
            Rl.FreefallT > 0.0 && Rl.Alive.Has(p.PeerId) ? "Hang on: the elevator is in free fall!" : "";

        public override void Unstuck(IPlayer p, Vec3 at)
        {
            if (Rl.Players.TryGetValue(p.PeerId, out var b))
                b.GravityScale = 1.0;
            Respawn(p, at);
        }
    }
}

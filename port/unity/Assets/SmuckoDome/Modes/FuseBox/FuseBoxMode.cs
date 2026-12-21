using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.FuseBox;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using R = SmuckoDome.Core.Modes.FuseBox.FuseRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.FuseBox
{
    /// <summary>
    /// games/fuse_box/game.gd on RoundModeBase (wave 2, Free-for-all). The rules are Core FuseRules; this class builds the
    /// garage, the glass and the three breaker panels, makes every lever a world button (a pivot per slot, moved to the
    /// panel's current row; unused slots under the floor), shows each panel's countdown on its LED, strips {grab} and
    /// {slap} from every input (no pushing), feeds the rules the bodies and applies what they ask (respawns to the panel
    /// or the bleachers, the zap's knock and fling, end_round), and runs the bots (they press through the buttons like a
    /// client) and the labs (fb_zap, fb_safe, fb_noslap, fb_wall, fb_turns, fb_buttons, fb_match, fb_big, fb_overtime,
    /// fb_double). The labs' own bits Core leaves out live here: the host first and one panel in the solo labs, endless
    /// rounds, the bots _fence_tick leaves alone.
    /// TODO-L2: lever / lamp / ring / spotlight / bolt / blackout looks and the client state (_c_state, _c_zap, YOUR
    /// TURN banner), sounds, models (washer, dryer, bookcase, sedan), the board, echo_zone, unstuck_point.
    /// </summary>
    public sealed class FuseBoxMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "fuse_box",
            Name = "FUSE BOX",
            Type = MatchFormat.FreeForAll,
            Quick = true,
            MinPlayers = 3,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Flip a breaker switch on your turn. One is wired wrong: ZAP, you're out. Last one un-zapped wins the round.",
                How = new[]
                {
                    "Wait behind the glass. On YOUR TURN you're sent to a panel (its light counts down).",
                    GdFormat.F("Aim at a switch and press {grab}. Wait %d s and the panel flips one for you.", (long)R.TurnT),
                    "Flipped switches stay down, so every safe flip makes the next one riskier.",
                    GdFormat.F("Best of 3. Clock out with 2+ left: OVERTIME, panels come back with %d switches.", (long)R.OtSw),
                },
                Tip = "Heckling through the glass is encouraged. It's the only thing you can do.",
                Team = "Free-for-all",
            },
            ShotCam = "0,8.5,11,0,1,-2",
            Settings = new[]   // game.gd META "settings"
            {
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "fb_zap", "fb_safe", "fb_noslap", "fb_wall", "fb_turns", "fb_match", "fb_big", "fb_buttons", "fb_overtime", "fb_double", "fuse_box_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        static readonly string[] LabSolo = { "fb_zap", "fb_safe", "fb_noslap", "fb_wall", "fb_buttons" };
        static readonly string[] LabEndless = { "fb_zap", "fb_safe", "fb_noslap", "fb_wall", "fb_turns", "fb_buttons" };
        static readonly Rgba[] PanelCol = { new Rgba(0.95f, 0.75f, 0.15f), new Rgba(0.3f, 0.75f, 1.0f), new Rgba(0.95f, 0.35f, 0.75f) };

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : Game.Roster.Lab;
        bool Solo => Array.IndexOf(LabSolo, Lab) >= 0;
        bool Endless => Array.IndexOf(LabEndless, Lab) >= 0;

        public readonly FbState S = new FbState();
        readonly FbRoster _r = new FbRoster();
        readonly List<int> _myBots = new List<int>();
        readonly GdDict<int, int> _botTarget = new GdDict<int, int>();
        readonly GameObject[][] _piv = new GameObject[3][];
        readonly string[] _led = { "", "", "" };
        public int Slaps;
        public readonly GdDict<string, long> RefusedBy = new GdDict<string, long>();
        double _bt;
        bool _endedInOt;
        double _otLen;
        // labs
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        int _labPhase;
        double _flT;
        readonly HashSet<int> _labFree = new HashSet<int>();
        readonly GdDict<string, object?> _labV = new GdDict<string, object?>();
        readonly GdDict<int, (int Pid, double T0, double Reach)> _ltAct = new GdDict<int, (int, double, double)>();
        readonly List<(int Pid, double At, bool Zap)> _ltBack = new List<(int, double, bool)>();

        public override void Configure()
        {
            base.Configure();
            RoundTime = 75.0;
            SpawnCenter = new Vec3(0, 1.0f, 2.0f);
            KillY = -6.0;
            MoveProfile = "party";
        }

        // ------------------------------------------------------------------ level (every peer, game.gd:203-384)

        public override void BuildStatic()
        {
            float HX = (float)R.HalfX, HZ = (float)R.HalfZ, WH = (float)R.WallH, WZ = (float)R.WallZ;
            EchoZone(new Vec3(0, WH * 0.5f, 0), new Vec3(HX * 2, WH + 0.6f, HZ * 2), 0.5);   // (game.gd:215: voices echo in the garage)
            for (int i = 0; i < 4; i++)   // wall_in(-25..25)
            {
                bool x = i < 2;
                float sgn = i % 2 == 0 ? -1f : 1f;
                Build.Barrier(transform, x ? new Vec3(1, 45, 52) : new Vec3(52, 45, 1), x ? new Vec3(sgn * 25.5f, 19.5f, 0) : new Vec3(0, 19.5f, sgn * 25.5f));
            }
            var wall = new Rgba(0.93f, 0.88f, 0.78f);
            Build.Box(transform, new Vec3(50, 1, 50), new Vec3(0, -0.53f, 0), new Rgba(0.36f, 0.62f, 0.28f));
            Build.Box(transform, new Vec3(HX * 2 + 0.6f, 1, HZ * 2 + 0.6f), new Vec3(0, -0.5f, 0), new Rgba(0.6f, 0.6f, 0.58f));
            Build.Box(transform, new Vec3(HX * 2 + 0.6f, WH, 0.3f), new Vec3(0, WH * 0.5f, -HZ - 0.15f), wall);
            Build.Box(transform, new Vec3(0.3f, WH, HZ * 2 + 0.6f), new Vec3(-HX - 0.15f, WH * 0.5f, 0), wall);
            Build.Box(transform, new Vec3(0.3f, WH, HZ * 2 + 0.6f), new Vec3(HX + 0.15f, WH * 0.5f, 0), wall);
            Build.Barrier(transform, new Vec3(HX * 2 + 0.6f, 4.0f, 0.3f), new Vec3(0, 2.0f, HZ + 0.25f));
            for (int k = 0; k < 3; k++)
                BuildPanel(k);
            // The glass: a low wall, the pane (looks), and a player-only barrier 8 m tall.
            float w = HX * 2.0f;
            Build.Box(transform, new Vec3(w, 0.9f, 0.22f), new Vec3(0, 0.45f, WZ), new Rgba(0.55f, 0.52f, 0.48f));
            if (Build.Draws)
                Build.Box(transform, new Vec3(w, 1.5f, 0.05f), new Vec3(0, 1.7f, WZ), new Rgba(0.7f, 0.9f, 1.0f, 0.22f), default, false);
            Build.Barrier(transform, new Vec3(w + 0.6f, 8.0f, 0.3f), new Vec3(0, 4.0f, WZ));
            foreach (float bx in new[] { -3.6f, 3.6f })
                Build.Box(transform, new Vec3(5.0f, 0.45f, 0.6f), new Vec3(bx, 0.225f, 6.65f), new Rgba(0.55f, 0.38f, 0.22f));
            // Clutter colliders (the models are TODO-L2).
            Build.Box(transform, new Vec3(2.4f, 0.9f, 0.8f), new Vec3(-5.6f, 0.45f, -HZ + 0.4f), new Rgba(0.55f, 0.38f, 0.22f));
            Build.Collider(transform, new Vec3(2.0f, 2.0f, 0.6f), new Vec3(5.6f, 1.0f, -HZ + 0.35f));
            Build.Collider(transform, new Vec3(0.8f, 1.0f, 2.0f), new Vec3(HX - 0.45f, 0.5f, 4.9f));
            Build.Collider(transform, new Vec3(0.8f, 1.0f, 0.8f), new Vec3(-HX + 0.6f, 0.5f, 5.6f));
            Build.Collider(transform, new Vec3(0.8f, 1.2f, 1.7f), new Vec3(-HX + 0.6f, 0.6f, 3.8f));
        }

        /// <summary>game.gd:266-384 _build_panel: the panel box, the LED, a pivot per lever slot carrying its button.</summary>
        void BuildPanel(int k)
        {
            var o = R.PanelO[k];
            var n = R.PN(k);
            float yaw = (float)R.PYaw(k);
            Build.Box(transform, new Vec3((float)R.PanelW, 1.7f, (float)R.Face), o + n * (float)(R.Face * 0.5) + Vec3.UnitY * 1.35f, new Rgba(0.5f, 0.53f, 0.56f), new Vec3(0, yaw, 0));
            if (Build.Draws)
                Build.Box(transform, new Vec3((float)R.PanelW - 0.2f, 0.14f, 0.05f), o + n * (float)(R.Face + 0.02) + Vec3.UnitY * 2.08f, PanelCol[k], new Vec3(0, yaw, 0), false);
            WorldBtns.Led(this, "led." + k, transform, WorldButtonPose.Face(o + n * (float)(R.Face + 0.005) + Vec3.UnitY * 1.82f, n, Vec3.UnitY),
                new LedOptions { Size = new Vec2(0.9f, 0.36f) });
            _piv[k] = new GameObject[R.MaxSw];
            for (int i = 0; i < R.MaxSw; i++)
            {
                var pivot = new GameObject(GdFormat.F("lever_%d_%d", (long)k, (long)i));
                pivot.transform.SetParent(transform, false);
                pivot.transform.localRotation = Quat.CreateFromAxisAngle(Vec3.UnitY, yaw * (float)(Math.PI / 180.0)).ToUnity();
                pivot.transform.localPosition = new Vec3(0, -50, 0).ToUnity();
                _piv[k][i] = pivot;
                WorldBtns.Add(this, GdFormat.F("sw.%d.%d", (long)k, (long)i), pivot.transform, WorldButtonPose.Face(new Vec3(0, 0.12f, 0.27f), Vec3.UnitY, -Vec3.UnitZ),
                    new ButtonOptions { Visual = false, Sphere = true, Size = new Vec3(0.36f, 0.36f, 0.36f), Label = GdFormat.F("SWITCH %d", (long)(i + 1)) });
            }
        }

        /// <summary>game.gd:764-776 _slot_pos / _place_slots: every pivot where its panel's current row has it.</summary>
        void PlaceSlots()
        {
            for (int k = 0; k < Math.Min(S.Panels.Count, 3); k++)
            {
                var P = S.Panels[k];
                for (int i = 0; i < R.MaxSw; i++)
                {
                    var at = P.On && i < P.N ? R.LeverPos(k, i, P.N) - R.PN(k) * (float)R.KnobOut : new Vec3(k * 3.0f, -50.0f, i);
                    _piv[k][i].transform.localPosition = at.ToUnity();
                }
            }
        }

        /// <summary>The panel's LED (game.gd:822-842 led_text, sent from the server): the turn's seconds, "...", ZAP.</summary>
        void Leds()
        {
            for (int k = 0; k < Math.Min(S.Panels.Count, 3); k++)
            {
                var P = S.Panels[k];
                string t = !P.On || S.M.Phase != "play" ? "" : P.Stage switch
                {
                    FbStage.Turn => ((long)Math.Ceiling(Math.Max(P.T, 0.0))).ToString(),
                    FbStage.Resolve => "...",
                    FbStage.Zap => "ZAP",
                    _ => "",
                };
                if (t != _led[k])
                {
                    _led[k] = t;
                    WorldBtns.SetLed("m", "led." + k, t);
                }
            }
        }

        // ------------------------------------------------------------------ the rules' view (server)

        FbRoster Sync()
        {
            _r.Everyone = Everyone();
            var seen = new HashSet<int>();
            foreach (var kv in Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null) continue;
                seen.Add(kv.Key);
                if (!_r.Bodies.TryGetValue(kv.Key, out var b))
                    _r.Bodies[kv.Key] = b = new FbBody { Pid = kv.Key };
                b.PName = p.PName;
                b.Pos = p.Position;
                b.Eliminated = p.Eliminated;
                b.Mass = p.Mass;
                if (p is PlayerBody pb) b.Facing = pb.Facing;
            }
            foreach (var k in _r.Bodies.Keys())
                if (!seen.Contains(k))
                    _r.Bodies.Remove(k);
            _r.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _r.Names[kv.Key] = kv.Value.Name;
            S.M.Phase = Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Post ? "post" : "done";
            S.M.RoundLeft = RoundLeft;
            S.M.Overtime = Overtime;
            S.M.RoundN = RoundN;
            return _r;
        }

        /// <summary>Write back eliminated and facing, then the engine calls in order.</summary>
        void Apply()
        {
            foreach (var b in _r.Bodies.Values())
                if (Game.PlayersByPeer.TryGetValue(b.Pid, out var p) && p != null)
                {
                    if (p.Eliminated != b.Eliminated) p.Eliminated = b.Eliminated;
                    if (p is PlayerBody pb && pb.Facing != b.Facing && b.Facing.LengthGd() > 0.1f) pb.Facing = b.Facing;
                }
            var log = new List<FbCall>(S.Log);
            S.Log.Clear();
            foreach (var c in log)
            {
                Game.PlayersByPeer.TryGetValue(c.A, out var p);
                switch (c.Kind)
                {
                    case "respawn":
                        if (p != null) Respawn(p, c.V);
                        break;
                    case "knock":
                        if (p is PlayerBody kb) kb.Knock(c.X);
                        break;
                    case "imp":
                        if (p != null) p.ApplyCentralImpulse(c.V);
                        break;
                    case "end":
                        if (Phase == RoundPhase.Play)
                        {
                            _endedInOt = Overtime;
                            _otLen = Overtime ? Rounds.OvertimeT : 0.0;
                        }
                        EndRound(c.W ?? new List<int>());
                        break;
                }
            }
            PlaceSlots();
        }

        // ------------------------------------------------------------------ rounds (server, game.gd:388-631)

        /// <summary>game.gd:1626-1627 unstuck_point: your bleacher seat, else the first.</summary>
        public override Vec3 UnstuckPoint(IPlayer p) => SafeSpot(p, new List<Vec3> { R.BleacherFor(Sync(), p.PeerId, Game.Rng), R.BleacherSpot(0) });

        /// <summary>game.gd:1630-1635 unstuck_allowed.</summary>
        public override string UnstuckAllowed(IPlayer p)
        {
            Sync();
            return R.UnstuckAllowed(S, p.PeerId);
        }

        public override Vec3 RoundSpawn(int pid, int i) => R.BleacherSpot(i);
        public override Vec3 SpawnPoint(int pid, int idx) => R.BleacherSpot(idx);
        public override List<int> AliveIds() => R.AliveIds(S, Sync());
        public override List<int> TimeoutWinners() => R.TimeoutWinners(S, Sync());
        public override void OnSlap(IPlayer a, IEntity b) => Slaps += 1;

        public override bool OvertimeBegin(List<int> tied)
        {
            R.OvertimeBegin(S, Sync(), Game.Rng);
            Apply();
            return true;
        }

        public override List<int> OvertimePick(List<int> tied)
        {
            _endedInOt = true;
            _otLen = Rounds.OvertimeT;
            return R.OvertimePick(S, Sync(), tied);
        }

        public override void OnPlayerSpawned(IPlayer p)
        {
            var ro = Sync();
            if (ro.Bodies.TryGetValue(p.PeerId, out var b))
                R.OnPlayerSpawned(S, b);
            Apply();
        }

        public override void OnPlayerFell(IPlayer p)
        {
            var ro = Sync();
            if (ro.Bodies.TryGetValue(p.PeerId, out var b))
                R.OnPlayerFell(S, ro, b, Game.Rng);
            Apply();
        }

        public override void SetupRound(int n)
        {
            if (n == 1 && _myBots.Count == 0)
            {
                int bots = Lab switch { "fb_match" => 7, "fb_big" => 15, "fb_overtime" => 2, "fb_double" => 1, "fb_turns" => 4, _ => Solo ? 2 : 0 };
                if (bots > 0)
                    SpawnMyBots(bots);
            }
            _botTarget.Clear();
            var ro = Sync();
            R.SetupRound(S, ro, Game.Rng);
            if (Solo)   // (game.gd:455-457: the host goes first; game.gd:411-412 panels_needed: one panel)
            {
                S.Queue.Remove(1);
                S.Queue.Insert(0, 1);
                for (int k = 1; k < S.Panels.Count; k++)
                {
                    S.Panels[k].On = false;
                    S.Panels[k].Stage = FbStage.Off;
                }
            }
            if (Endless)
                RoundTime = 999.0;
            else if (Lab == "fb_overtime")
                RoundTime = 4.0;   // the clock runs out with all three in
            Apply();
        }

        void SpawnMyBots(int count)
        {
            var gs = (GameSession)Game;
            for (int k = 0; k < count; k++)
            {
                int pid = 940 + k;
                var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = R.BotNames[k] };
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                gs.SpawnAt("player", R.BleacherSpot(k + 1), Quat.Identity, d);
                _myBots.Add(pid);
            }
            int i = 0;
            foreach (var p in Players())
                Respawn(p, R.BleacherSpot(i++) + new Vec3(0, 0.5f, 0));
        }

        public override void ServerTick(double dt)
        {
            _bt += dt;
            foreach (int pid in _myBots)
                if (BotInput(pid, _bt) is InputFrame f) Game.Inputs[pid] = f;
            if (Lab == "fb_match" || Lab == "fb_big" || Lab == "fb_turns" || Lab == "fb_overtime")
            {
                if (BotInput(1, _bt) is InputFrame hf) Game.Inputs[1] = hf;
            }
            else if (Solo)
                LabInputs();
            base.ServerTick(dt);
            FilterInputs();
            // _fence_tick (the labs' free bots are left alone)
            var ro = Sync();
            var fr = new FbRoster { Everyone = ro.Everyone, Names = ro.Names };
            foreach (var kv in ro.Bodies)
                if (!_labFree.Contains(kv.Key))
                    fr.Bodies[kv.Key] = kv.Value;
            R.FenceTick(S, fr, dt, Game.Rng);
            Apply();
            Leds();
            if ((Lab == "fb_overtime" || Lab == "fb_double") && Phase == RoundPhase.Post && !LabDone)
                LabRoundReport();
        }

        /// <summary>game.gd:845-851 _filter_inputs: {grab} and {slap} never reach the players (no pushing).</summary>
        void FilterInputs()
        {
            foreach (int pid in Game.Inputs.Keys())
            {
                var f = Game.Inputs[pid];
                if (((int)f.Held & 6) != 0)
                {
                    f.Held = (Buttons)((int)f.Held & ~6);
                    Game.Inputs[pid] = f;
                }
            }
        }

        public override void RoundTick(double dt)
        {
            var ro = Sync();
            if (Endless || Lab == "fb_double")
            {
                S.Clock += dt;
                S.ZappedTick.Clear();
                R.WakePanels(S, ro, Game.Rng);
                for (int k = 0; k < S.Panels.Count; k++)
                    R.PanelTick(S, ro, k, dt, Game.Rng);
                Apply();
                LabTick(dt);
                if (Lab == "fb_double")
                {
                    DoubleLab();
                    S.Clock -= dt;   // (RoundTick below counts the clock and the panels again: undo, then let it end the round)
                    var ro2 = Sync();
                    var alive = R.AliveIds(S, ro2);
                    int n = ro2.Everyone.Count;
                    if ((n >= 2 && alive.Count <= 1) || (n == 1 && alive.Count == 0))
                    {
                        S.RoundLens.Add(GdMath.Snapped(S.Clock, 0.1));
                        if (alive.Count == 0 && n >= 2)
                        {
                            S.Doubles += 1;
                            S.Log.Add(new FbCall("end", W: new List<int>(S.ZappedTick)));
                        }
                        else
                            S.Log.Add(new FbCall("end", W: alive));
                        S.M.Phase = "post";
                        Apply();
                    }
                    S.Clock += dt;
                }
                return;
            }
            R.RoundTick(S, ro, dt, Game.Rng);
            Apply();
        }

        public override List<string> ExtraResults()
        {
            static GdDict<int, double> D(GdDict<int, long> d) { var o = new GdDict<int, double>(); foreach (var kv in d) o[kv.Key] = kv.Value; return o; }
            var lines = new List<string>();
            Award(lines, S.SafeFlips, "Steady hands: %s (%d safe flips)");
            Award(lines, D(S.TooSlow), "Paralysed by choice: %s (%d turns timed out)", AwardKind.Shame);
            Award(lines, D(S.FirstOut), "First one fried: %s (%d times)", AwardKind.Shame);
            return lines;
        }

        // ------------------------------------------------------------------ the buttons (game.gd:785-811)

        public override bool ButtonEnabled(int pid, string bid) => Phase == RoundPhase.Play && R.ButtonEnabled(S, pid, bid);

        public override void OnButton(int pid, string bid)
        {
            if (Phase != RoundPhase.Play)
                return;
            R.OnButton(S, pid, bid);
        }

        /// <summary>game.gd:801-809 _press_switch: a bot (or a lab) flips a switch the way a client does: aimed, pressed.</summary>
        string PressSwitch(int pid, int k, int i)
        {
            string bid = GdFormat.F("sw.%d.%d", (long)k, (long)i);
            WorldBtns.AimAt(pid, "m|" + bid);
            string why = WorldBtns.Press(pid, "m", bid);
            WorldBtns.AimAt(pid, "");
            if (why != "")
                RefusedBy[why] = RefusedBy.Get(why, 0L) + 1;
            return why;
        }

        // ------------------------------------------------------------------ bots (game.gd:1291-1328)

        int ActivePanel(int pid)
        {
            for (int k = 0; k < S.Panels.Count; k++)
            {
                var P = S.Panels[k];
                if (P.On && P.Pid == pid && P.Stage == FbStage.Turn)
                    return k;
            }
            return -1;
        }

        static InputFrame In(Vec2 m, Vec3 a, int b) => new InputFrame { Move = m, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf };

        public override InputFrame? BotInput(int pid, double t)
        {
            if (!Game.PlayersByPeer.TryGetValue(pid, out var p) || p == null || S.Panels.Count == 0)
                return null;
            var pos = p.Position;
            if (Phase != RoundPhase.Play)
                return In(new Vec2((float)Math.Sin(t * 0.5 + pid), (float)Math.Cos(t * 0.4 + pid)) * 0.2f, Vec3.Zero, 0);
            long tick = (long)(t * 60.0);
            int k = ActivePanel(pid);
            if (k >= 0)
            {
                var P = S.Panels[k];
                int tgt = _botTarget.Get(pid, -1);
                if (tgt < 0 || tgt >= P.N || P.Flipped[tgt])
                {
                    var left = R.Unflipped(S, k);
                    if (Lab == "fb_turns" && left.Count > 1)
                        left.Remove(P.Bad);   // keep everyone in so the lab sees lots of turns
                    tgt = left.Count > 0 ? left[(int)(Game.Rng.Randi() % (uint)left.Count)] : 0;
                    _botTarget[pid] = tgt;
                }
                var to = R.LeverPos(k, tgt, P.N) - (pos + Vec3.UnitY * 0.65f);
                double waited = (P.Tt >= 0 ? P.Tt : R.TurnT) - P.T;
                if (waited >= S.BotThink.Get(pid, 0.0) && tick % 2 == 0)
                    PressSwitch(pid, k, tgt);
                return In(Vec2.Zero, Vec3.Normalize(to), 0);
            }
            var home = new Vec3((float)(Math.Sin(t * 0.3 + pid * 1.7) * 4.5), 0, (float)(4.4 + Math.Cos(t * 0.25 + pid) * 1.5));
            var to2 = home - pos;
            to2.Y = 0;
            var mv2 = to2.LengthGd() > 0.001f ? Vec3.Normalize(to2) * (float)GdMath.Clamp(to2.Length() * 0.6, 0.0, 0.8) : Vec3.Zero;
            return In(new Vec2(mv2.X, mv2.Z), mv2, 0);
        }

        // ------------------------------------------------------------------ labs (game.gd:1356-1615)

        static float Flat(Vec3 a, Vec3 b) => new Vec2(a.X - b.X, a.Z - b.Z).Length();

        /// <summary>game.gd:1356-1395 _lab_inputs: lab bots stand still unless the lab drives them.</summary>
        void LabInputs()
        {
            foreach (int pid in _myBots)
                Game.Inputs[pid] = In(Vec2.Zero, Vec3.Zero, 0);
            if (S.Panels.Count == 0 || Phase != RoundPhase.Play || !Game.PlayersByPeer.TryGetValue(1, out var host) || host == null)
            {
                Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
                return;
            }
            var P = S.Panels[0];
            long tick = (long)(_bt * 60.0);
            Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
            switch (Lab)
            {
                case "fb_zap":
                case "fb_safe":
                    if (_labPhase == 0 && P.Stage == FbStage.Turn && P.Pid == 1)
                    {
                        _botTarget[1] = Lab == "fb_zap" ? P.Bad : (P.Bad + 1) % P.N;
                        if (BotInput(1, _bt) is InputFrame f) Game.Inputs[1] = f;
                    }
                    break;
                case "fb_noslap":
                    if (_labPhase == 1 && Game.PlayersByPeer.TryGetValue(940, out var bot) && bot != null)
                    {
                        var to = host.Position - bot.Position;
                        to.Y = 0;
                        var mv = to.LengthGd() > 0.8f ? Vec3.Normalize(to) * 0.6f : Vec3.Zero;
                        int b = (tick % 2 == 0 ? 4 : 0) | (tick % 40 < 20 ? 2 : 0) | (tick % 30 == 0 ? 8 : 0);
                        Game.Inputs[940] = In(new Vec2(mv.X, mv.Z), to.LengthGd() > 0.01f ? Vec3.Normalize(to) : -R.PN(0), b);
                    }
                    break;
                case "fb_wall":
                    if (_labPhase == 1)
                        for (int j = 0; j < 2; j++)
                        {
                            if (!Game.PlayersByPeer.TryGetValue(940 + j, out var wb) || wb == null)
                                continue;
                            var to = R.StandSpot(j) - wb.Position;
                            to.Y = 0;
                            var d = Vec3.Normalize(to);
                            Game.Inputs[940 + j] = In(new Vec2(d.X, d.Z), d, 16 | ((tick + j * 20) % 40 == 0 ? 1 : 0));
                            if ((tick + j * 24) % 48 == 0)
                            {
                                wb.ApplyCentralImpulse((d * 7.0f + Vec3.UnitY * 1.5f) * wb.Mass);
                                _labV["shoves"] = (long)_labV.Get("shoves", 0L)! + 1;
                            }
                        }
                    break;
            }
        }

        void Report() => LabDone = true;

        void LabTick(double dt)
        {
            if (!Endless || LabDone)
                return;
            _flT += dt;
            var P = S.Panels[0];
            if (!Game.PlayersByPeer.TryGetValue(1, out var hp) || !(hp is PlayerBody host))
                return;
            switch (Lab)
            {
                case "fb_zap":
                    if (_labPhase == 0 && S.Out.Has(1))
                    {
                        _labPhase = 1;
                        LabM["zapped_at"] = Math.Round(_flT, 2);
                        LabM["knocked"] = host.Knocked > 0.0;
                        LabM["eliminated"] = host.Eliminated;
                        LabM["zaps"] = (long)S.Zaps;
                        _flT = 0.0;
                    }
                    else if (_labPhase == 1 && P.Stage == FbStage.Turn)
                    {
                        LabM["reset_switches"] = (long)P.N;
                        LabM["all_up"] = R.Unflipped(S, 0).Count == P.N;
                        LabM["next_turn"] = R.NameOf(_r, P.Pid);
                        LabM["zapped_back_behind_glass"] = !R.InPit(host.Position);
                        if (!((bool)LabM["knocked"]! && (bool)LabM["eliminated"]! && (bool)LabM["all_up"]! && P.Pid != 1 && (bool)LabM["zapped_back_behind_glass"]!))
                            LabM["FAIL"] = "the bad switch didn't zap, reset, send the victim back and pass the turn";
                        Report();
                    }
                    else if (_flT > 15.0) { LabM["FAIL"] = GdFormat.F("timeout (phase %d)", (long)_labPhase); Report(); }
                    break;
                case "fb_safe":
                    if (_labPhase == 0 && P.Stage == FbStage.Wait && R.Unflipped(S, 0).Count == P.N - 1)
                    {
                        _labPhase = 1;
                        LabM["flipped_at"] = Math.Round(_flT, 2);
                        LabM["out"] = S.Out.Has(1);
                        LabM["safe_flips"] = (long)S.SafeFlips.Get(1, 0.0);
                    }
                    else if (_labPhase == 1 && P.Stage == FbStage.Turn)
                    {
                        LabM["next_turn"] = R.NameOf(_r, P.Pid);
                        LabM["switches_up"] = (long)R.Unflipped(S, 0).Count;
                        Game.PlayersByPeer.TryGetValue(P.Pid, out var nxt);
                        LabM["host_behind_glass"] = !R.InPit(host.Position);
                        LabM["next_at_panel"] = nxt != null && Flat(nxt.Position, R.StandSpot(0)) < 1.3f;
                        if (S.Out.Has(1) || P.Pid == 1 || (long)LabM["safe_flips"]! != 1 || !(bool)LabM["host_behind_glass"]! || !(bool)LabM["next_at_panel"]!)
                            LabM["FAIL"] = "a safe switch didn't pass the turn (and swap who's at the panel)";
                        Report();
                    }
                    else if (_flT > 15.0) { LabM["FAIL"] = GdFormat.F("timeout (phase %d)", (long)_labPhase); Report(); }
                    break;
                case "fb_noslap":
                {
                    Game.PlayersByPeer.TryGetValue(940, out var bp);
                    var bot = bp as PlayerBody;
                    if (bot == null) break;
                    if (_labPhase == 0 && P.Stage == FbStage.Turn && P.Pid == 1 && Flat(host.Position, R.StandSpot(0)) < 0.3f)
                    {
                        _labPhase = 1;
                        P.T = 30.0;   // no auto-pick during the test
                        _flT = 0.0;
                        _labV["start"] = host.Position;
                        _labV["moved"] = 0.0;
                        _labV["knocked"] = false;
                        _labV["slap_anim"] = false;
                        _labV["grabbed"] = false;
                        _labFree.Add(940);
                        Respawn(bot, host.Position + R.PN(0) * 0.85f);
                    }
                    else if (_labPhase == 1)
                    {
                        _labV["moved"] = Math.Max((double)_labV["moved"]!, Flat(host.Position, (Vec3)_labV["start"]!));
                        _labV["knocked"] = (bool)_labV["knocked"]! || host.Knocked > 0.0;
                        _labV["slap_anim"] = (bool)_labV["slap_anim"]! || bot.SlapAnim > 0.0;
                        _labV["grabbed"] = (bool)_labV["grabbed"]! || bot.GrabTarget != null;
                        if (_flT > 3.0)
                        {
                            _labPhase = 2;
                            _flT = 0.0;
                            _labFree.Remove(940);
                        }
                    }
                    else if (_labPhase == 2 && _flT > 0.3)
                    {
                        int flipped = P.N - R.Unflipped(S, 0).Count;
                        LabM["flipped"] = (long)flipped;
                        LabM["host_moved"] = Math.Round((double)_labV["moved"]!, 3);
                        LabM["host_knocked"] = _labV["knocked"];
                        LabM["slapped"] = _labV["slap_anim"];
                        LabM["on_slap"] = (long)Slaps;
                        LabM["grabbed"] = _labV["grabbed"];
                        LabM["still_host_turn"] = P.Stage == FbStage.Turn && P.Pid == 1;
                        LabM["slapper_back_behind_glass"] = !R.InPit(bot.Position);
                        if (flipped != 0 || (double)_labV["moved"]! > 0.5 || (bool)_labV["knocked"]! || (bool)_labV["slap_anim"]! || Slaps != 0 || (bool)_labV["grabbed"]!
                            || !(bool)LabM["still_host_turn"]! || !(bool)LabM["slapper_back_behind_glass"]!)
                            LabM["FAIL"] = "slapping/grabbing the active player did something";
                        Report();
                    }
                    else if (_flT > 15.0) { LabM["FAIL"] = GdFormat.F("timeout (phase %d)", (long)_labPhase); Report(); }
                    break;
                }
                case "fb_wall":
                    if (_labPhase == 0 && P.Stage == FbStage.Turn && P.Pid == 1)
                    {
                        _labPhase = 1;
                        P.T = 30.0;
                        _flT = 0.0;
                        _labV["mz0"] = 99.0;
                        _labV["mz1"] = 99.0;
                        _labV["shoves"] = 0L;
                        _labV["fenced0"] = (long)S.Fenced;
                    }
                    else if (_labPhase == 1)
                    {
                        for (int j = 0; j < 2; j++)
                            if (Game.PlayersByPeer.TryGetValue(940 + j, out var wb) && wb != null)
                                _labV["mz" + j] = Math.Min((double)_labV["mz" + j]!, wb.Position.Z);
                        if (_flT > 5.0)
                        {
                            double m0 = (double)_labV["mz0"]!, m1 = (double)_labV["mz1"]!;
                            long fenced = S.Fenced - (long)_labV["fenced0"]!;
                            LabM["min_z"] = GdFormat.F("%.2f,%.2f", m0, m1);
                            LabM["glass_z"] = R.WallZ;
                            LabM["shoves"] = _labV["shoves"];
                            LabM["fenced"] = fenced;
                            LabM["host_in_pit"] = R.InPit(host.Position);
                            LabM["flipped"] = (long)(P.N - R.Unflipped(S, 0).Count);
                            bool reached = m0 < R.WallZ + 0.9 && m1 < R.WallZ + 0.9;   // they really leaned on it
                            if (m0 <= R.WallZ || m1 <= R.WallZ || fenced != 0 || !reached || !(bool)LabM["host_in_pit"]! || (long)LabM["flipped"]! != 0)
                                LabM["FAIL"] = "a waiting player got through the glass (or never reached it)";
                            Report();
                        }
                    }
                    else if (_flT > 15.0) { LabM["FAIL"] = GdFormat.F("timeout (phase %d)", (long)_labPhase); Report(); }
                    break;
                case "fb_turns":
                    TurnsLab();
                    break;
                case "fb_buttons":
                    ButtonsLab(host, P);
                    break;
            }
        }

        /// <summary>game.gd:1497-1538 _buttons_lab: only your turn, only unflipped, only your panel's row, the orbit
        /// camera picks the knob, a press flips exactly that switch.</summary>
        void ButtonsLab(PlayerBody host, FbPanel P)
        {
            if (_labPhase != 0 || P.Stage != FbStage.Turn || P.Pid != 1 || Flat(host.Position, R.StandSpot(0)) > 0.3f)
            {
                if (_flT > 15.0) { LabM["FAIL"] = "timeout"; Report(); }
                return;
            }
            _labPhase = 1;
            P.T = 30.0;
            int n = P.N;
            if (!Game.PlayersByPeer.TryGetValue(940, out var bot) || bot == null)
                return;
            _labFree.Add(940);
            Respawn(bot, R.StandSpot(0) + R.PR(0) * 1.0f);
            PlaceSlots();
            Physics.SyncTransforms();
            var B = (WorldButtonsNode)WorldBtns;
            LabM["not_your_turn"] = B.Press(940, "m", "sw.0.0");
            LabM["hidden_slot"] = n < R.MaxSw ? B.Press(1, "m", GdFormat.F("sw.0.%d", (long)(R.MaxSw - 1))) : "range";
            LabM["dark_panel"] = B.Press(1, "m", "sw.1.0");
            int safe = (P.Bad + 1) % n, other = (P.Bad + 2) % n;
            P.Flipped[other] = true;
            LabM["already_down"] = B.Press(1, "m", GdFormat.F("sw.0.%d", (long)other));
            P.Flipped[other] = false;
            var body = host.Position;
            var cam = body + R.PN(0) * 4.5f + Vec3.UnitY * 3.2f;
            var ex = new List<Collider>(host.GetComponentsInChildren<Collider>());
            string key = GdFormat.F("m|sw.0.%d", (long)safe), edge = GdFormat.F("m|sw.0.%d", (long)(n - 1));
            LabM["pick"] = B.Pick(cam, B.PosOf(key) - cam, body, ex) == key;
            LabM["pick_edge"] = B.Pick(cam, B.PosOf(edge) - cam, body, ex) == edge;
            LabM["edge_reach"] = Vec3.Distance(B.PosOf("m|sw.0.0"), body) <= WorldButtonRules.Reach;
            LabM["press"] = B.Press(1, "m", GdFormat.F("sw.0.%d", (long)safe));
            LabM["flipped_that_one"] = P.Flipped[safe] && P.Stage == FbStage.Resolve && R.Unflipped(S, 0).Count == n - 1;
            LabM["press_again"] = B.Press(1, "m", GdFormat.F("sw.0.%d", (long)((safe + 1) % n)));
            LabM["n"] = (long)n;
            if ((string)LabM["not_your_turn"]! != "disabled" || (string)LabM["hidden_slot"]! != "range" || (string)LabM["dark_panel"]! != "range"
                || (string)LabM["already_down"]! != "disabled" || !(bool)LabM["pick"]! || !(bool)LabM["pick_edge"]! || (string)LabM["press"]! != ""
                || !(bool)LabM["flipped_that_one"]! || (string)LabM["press_again"]! != "disabled")
                LabM["FAIL"] = "a switch button let the wrong press through (or refused the right one)";
            Report();
        }

        /// <summary>game.gd:1541-1595 _turns_lab: the active player is at their stripe right away and back behind the
        /// glass soon after; 10 finished turns, two panels at once.</summary>
        void TurnsLab()
        {
            if (!_labV.Has("max_reach"))
            {
                _labV["max_reach"] = 0.0;
                _labV["max_back"] = 0.0;
                _labV["max_on"] = 0L;
                _labV["done"] = 0L;
                _labV["repicked"] = 0L;
                _labV["zap_backs"] = 0L;
            }
            int on = 0;
            for (int k = 0; k < S.Panels.Count; k++)
            {
                var P = S.Panels[k];
                int cur = P.On && (P.Stage == FbStage.Turn || P.Stage == FbStage.Resolve) ? P.Pid : 0;
                if (_ltAct.TryGetValue(k, out var prev) && prev.Pid != cur)
                {
                    if (prev.Reach < 0.0)
                    {
                        LabM["FAIL"] = GdFormat.F("%s never reached the %s panel", R.NameOf(_r, prev.Pid), R.PanelName[k]);
                        Report();
                        return;
                    }
                    _ltBack.Add((prev.Pid, _flT, P.Stage == FbStage.Zap));
                    _ltAct.Remove(k);
                }
                if (cur == 0)
                    continue;
                on += 1;
                if (!_ltAct.Has(k))
                    _ltAct[k] = (cur, _flT, -1.0);
                var a = _ltAct[k];
                if (a.Reach < 0.0 && Game.PlayersByPeer.TryGetValue(cur, out var p) && p != null && Flat(p.Position, R.StandSpot(k)) < 1.3f && R.InPit(p.Position))
                {
                    _ltAct[k] = (a.Pid, a.T0, _flT - a.T0);
                    _labV["max_reach"] = Math.Max((double)_labV["max_reach"]!, _flT - a.T0);
                }
            }
            _labV["max_on"] = Math.Max((long)_labV["max_on"]!, on);
            for (int j = _ltBack.Count - 1; j >= 0; j--)
            {
                var e = _ltBack[j];
                if (!Game.PlayersByPeer.TryGetValue(e.Pid, out var p) || p == null)
                    _ltBack.RemoveAt(j);
                else if (R.TurnPanel(S, e.Pid) >= 0)
                {
                    _labV["repicked"] = (long)_labV["repicked"]! + 1;
                    _ltBack.RemoveAt(j);
                }
                else if (!R.InPit(p.Position - new Vec3(0, 0, 0.1f)))
                {
                    _labV["max_back"] = Math.Max((double)_labV["max_back"]!, _flT - e.At);
                    _labV["done"] = (long)_labV["done"]! + 1;
                    if (e.Zap) _labV["zap_backs"] = (long)_labV["zap_backs"]! + 1;
                    _ltBack.RemoveAt(j);
                }
                else if (_flT - e.At > 2.5)
                {
                    LabM["FAIL"] = GdFormat.F("%s was still in the pit %.1f s after their turn", R.NameOf(_r, e.Pid), _flT - e.At);
                    Report();
                    return;
                }
            }
            if ((long)_labV["done"]! >= 10)
            {
                foreach (var kv in _labV) LabM[kv.Key] = kv.Value is double dd ? Math.Round(dd, 2) : kv.Value;
                LabM["turns"] = (long)S.Turns;
                LabM["fenced"] = (long)S.Fenced;
                long ap = 0;
                foreach (var v in S.TooSlow.Values()) ap += v;
                LabM["auto_picks"] = ap;
                if ((double)_labV["max_reach"]! > 0.1 || (double)_labV["max_back"]! > R.ZapHold + 0.3 || (long)_labV["max_on"]! < 2 || S.Fenced != 0)
                    LabM["FAIL"] = "turn hand-over too slow, or never two panels at once";
                Report();
            }
            else if (_flT > 90.0)
            {
                LabM["FAIL"] = GdFormat.F("timeout (%d turns done)", (long)_labV["done"]!);
                Report();
            }
        }

        /// <summary>game.gd:593-608 _double_lab: the last two are mid-click on the bad switch at their own panels.</summary>
        void DoubleLab()
        {
            if (_labPhase != 0 || S.Clock < 0.3)
                return;
            _labPhase = 1;
            var ids = R.AliveIds(S, Sync());
            for (int k = 0; k < 2 && k < ids.Count; k++)
            {
                var P = S.Panels[k];
                if (!P.On)
                {
                    P.On = true;
                    R.ResetPanel(S, _r, k, Game.Rng);
                }
                P.Pid = ids[k];
                P.By = ids[k];
                P.Lever = P.Bad;
                P.Flipped[P.Bad] = true;
                P.Stage = FbStage.Resolve;
                P.St = 0.0;
            }
        }

        /// <summary>game.gd:581-590 _lab_round_report (fb_overtime, fb_double).</summary>
        void LabRoundReport()
        {
            long refused = 0;
            foreach (var v in RefusedBy.Values()) refused += v;
            LabM["winners"] = (long)Rounds.LastWinners.Count;
            LabM["overtimes"] = (long)S.OtRounds;
            LabM["ended_in_overtime"] = _endedInOt;
            LabM["overtime_s"] = Math.Round(_otLen, 1);
            LabM["doubles"] = (long)S.Doubles;
            LabM["zaps"] = (long)S.Zaps;
            LabM["refused"] = refused;
            if (Lab == "fb_overtime")
            {
                if (S.OtRounds < 1 || !_endedInOt || Rounds.LastWinners.Count != 1 || _otLen >= RoundMachine.OvertimeMax - 0.5)
                    LabM["FAIL"] = "a timeout with three in didn't end in overtime with one winner (before the 20 s cap)";
            }
            else if (Rounds.LastWinners.Count != 2 || S.Doubles != 1)
                LabM["FAIL"] = "the last two zapped in one tick didn't share the round";
            Report();
        }

        public override bool IsOver()
        {
            bool over = base.IsOver();
            if (over && (Lab == "fb_match" || Lab == "fb_big") && !LabDone)
            {
                var mw = Rounds.MatchWinners();
                long ts = 0;
                foreach (var v in S.TooSlow.Values()) ts += v;
                LabM["rounds"] = (long)RoundN;
                LabM["winners"] = (long)mw.Count;
                LabM["round_lens"] = string.Join(",", S.RoundLens);
                LabM["turns"] = (long)S.Turns;
                LabM["zaps"] = (long)S.Zaps;
                LabM["too_slow"] = ts;
                LabM["fenced"] = (long)S.Fenced;
                LabM["slaps"] = (long)Slaps;
                LabM["players"] = (long)Players().Count;
                LabM["presses"] = (long)S.Presses;
                LabM["refused"] = GdJson.Stringify(RefusedBy);
                LabM["overtimes"] = (long)S.OtRounds;
                if (mw.Count != 1)
                    LabM["FAIL"] = "the match should end with one winner";
                if (S.Fenced != 0 || Slaps != 0)
                    LabM["FAIL"] = "someone got into the pit out of turn, or a slap landed";
                if (S.Presses < 5 || !RefusedBy.IsEmpty)
                    LabM["FAIL"] = "the bots' switch presses didn't go through the buttons";
                foreach (double l in S.RoundLens)
                    if (l < 2.0 || l > RoundTime + RoundMachine.OvertimeMax)
                        LabM["FAIL"] = GdFormat.F("round length %.1f s out of range", l);
                LabDone = true;
            }
            return over;
        }
    }
}

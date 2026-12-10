using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.CritterCourt;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using CR = SmuckoDome.Core.Modes.CritterCourt.CourtRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.CritterCourt
{
    /// <summary>
    /// game.gd:3289-4003 the labs (cards P4-CC-19..22): critter_rocket (the rules of a hit, 8 scripted scenes),
    /// critter_pen (the comeback rules, 6 scenes), critter_reload (the self-refilling launcher), critter_balance (every pair of
    /// animals 1-on-1 in the Pen), critter_match / _2 / _3 / _16 (whole bot matches). Each lab tick runs on a fresh view
    /// (SyncIn), drives Core directly as game.gd does (launch, explode, shove, the animal / human state) and applies what
    /// changed. critter_ui is CC-21 (with the client widgets); cc_seed_net CC-24.
    /// </summary>
    public sealed partial class CritterCourtMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        void LabReport() => LabDone = true;

        int _step;
        double _t;
        bool _labInit, _matchDone;
        readonly HashSet<string> _f = new HashSet<string>();
        readonly Dictionary<string, double> _v = new Dictionary<string, double>();
        readonly List<PlayerBody> _bodies = new List<PlayerBody>();
        Vec3 _x0;

        static InputFrame Fr(Vec2 m, int b, Vec3? a = null) => new InputFrame { Move = m, Raw = m, Held = (Buttons)b, Aim = a ?? Vec3.Zero, CamOrigin = GdVec.Inf };
        double LF(string k, double d = 0.0) => LabM.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v) : d;
        bool LB(string k) => LabM.TryGetValue(k, out var v) && v is bool b && b;
        CcPlayer St(int pid) => CR.Ensure(S, pid);
        CcBody? Bd(PlayerBody p) => R.Body(p.PeerId);

        void LabSetupRound(int n) { }

        /// <summary>game.gd:734-746: the lab's scripted tick, before the filter reads the input.</summary>
        void LabRoundTick(double dt)
        {
            switch (Lab)
            {
                case "critter_rocket": SyncIn(); LabRocket(dt); ApplyOut(false); break;
                case "critter_pen": SyncIn(); LabPen(dt); ApplyOut(false); break;
                case "critter_balance": SyncIn(); LabBalance(dt); ApplyOut(false); break;
                case "critter_reload": SyncIn(); LabReload(dt); ApplyOut(false); break;
                case "critter_ui": SyncIn(); LabUi(dt); ApplyOut(false); break;
            }
        }

        void LabServerTick(double dt)
        {
            if (Lab.StartsWith("critter_match", StringComparison.Ordinal))
                LabMatchTick();
        }

        void LabRoundEnd(List<int> winners) { }
        void LabProcgen() { }
        void OnSeedRep(int pid, CcSeedRepMsg m) { }

        // ------------------------------------------------------------ helpers (game.gd:3442-3466, 3852-3864)

        /// <summary>A lab respawn: the body and the rules' view of it agree (a pending view change can't undo it).</summary>
        void LabRespawn(PlayerBody p, Vec3 at)
        {
            Respawn(p, at);
            if (Bd(p) is CcBody b)
            {
                b.Pos = p.Position;
                b.Vel = Vec3.Zero;
                b.AngVel = Vec3.Zero;
            }
        }

        PlayerBody LabSpawn(int pid, int team, string name, Rgba col, Vec3 at)
        {
            Teams[pid] = team;
            var d = SpawnData(pid);
            var data = new GdDict<string, object?>();
            foreach (var kv in d.Values) data[kv.Key] = kv.Value;
            data["peer"] = (long)pid;
            data["name"] = name;
            data["color"] = L(col.R, col.G, col.B);
            var q = (PlayerBody)Gs.SpawnAt("player", at, Quat.Identity, data);
            CR.Ensure(S, pid);
            SyncIn();
            return q;
        }

        void LabNext()
        {
            _step++;
            _t = 0.0;
        }

        /// <summary>game.gd:3446-3462 _lab_reset.</summary>
        void LabReset(params PlayerBody?[] bodies)
        {
            foreach (var r in S.Rockets)
                Ev.Fx("_c_boom", r.Id, Vec3.Zero, 3);
            S.Rockets.Clear();
            foreach (var q in bodies)
            {
                if (q == null || !q.Valid)
                    continue;
                if (q.GrabTarget != null)
                    q.Release();
                int keep = St(q.PeerId).LastKind;
                if (Bd(q) is CcBody b)
                    CR.MakeHuman(C, b);
                S.Ps[q.PeerId] = new CcPlayer { LastKind = keep };
                var g = Game.Rng;
                LabRespawn(q, TeamOf(q.PeerId) == 0 ? new Vec3((float)g.RandfRange(-8, -6), 1.0f, (float)g.RandfRange(8, 9))
                    : new Vec3((float)g.RandfRange(6, 8), 1.0f, (float)g.RandfRange(8, 9)));
                q.Knocked = 0.0;
            }
        }

        /// <summary>game.gd:3852-3864 _lab_animal.</summary>
        void LabAnimal(PlayerBody p, int kind, bool ticket, Vec3 at)
        {
            var st = St(p.PeerId);
            st.Form = 1;
            st.Kind = kind;
            st.Ticket = ticket;
            st.Cone = !ticket;
            st.InPen = true;
            st.Beat = 0.0;
            if (Bd(p) is CcBody b)
                CR.MakeAnimal(C, b, kind);
            LabRespawn(p, at);
            if (kind == 7 && Bd(p) is CcBody bb)
                CR.GiveBall(C, bb, st);
            S.Dirty = true;
        }

        void HostRed(PlayerBody host)
        {
            Teams[1] = 0;
            if (Bd(host) is CcBody b) b.Team = 0;
        }

        // ------------------------------------------------------------ critter_rocket (game.gd:3290-3440)

        void LabRocket(double dt)
        {
            if (!_labInit)
            {
                _labInit = true;
                string[] names = { "Mate", "Mate2", "Enemy" };
                for (int k = 0; k < 3; k++)
                    _bodies.Add(LabSpawn(960 + k, k < 2 ? 0 : 1, names[k], Rgba.FromHsv(k * 0.3, 0.6, 0.9), new Vec3(0, -50, 0)));
            }
            var host = PlayerOf(1);
            if (host == null)
                return;
            var mate = _bodies[0];
            var enemy = _bodies[2];
            _t += dt;
            double t = _t;
            var hs = St(1);
            Game.Inputs[1] = Fr(Vec2.Zero, 0);
            HostRed(host);
            bool first = t < dt * 1.5;
            float rs = (float)CR.RSpeed;
            switch (_step)
            {
                case 0:   // direct hit
                    if (first)
                    {
                        LabReset(host, mate, _bodies[1], enemy);
                        LabRespawn(host, new Vec3(-6, 1.0f, 0));
                        LabRespawn(enemy, new Vec3(6, 1.0f, 0));
                    }
                    if (t > 0.5 && _f.Add("f0"))
                        CR.Launch(C, enemy.PeerId, new Vec3(5, 1.0f, 0), new Vec3(-rs, 0, 0), 1);
                    if (t > 1.6)
                    {
                        LabM["direct_transforms"] = hs.Form == 1;
                        LabNext();
                    }
                    break;
                case 1:   // outer splash
                    if (first)
                    {
                        LabReset(host, mate, enemy);
                        LabRespawn(host, new Vec3(-6, 1.0f, 0));
                        LabRespawn(enemy, new Vec3(6, 1.0f, 0));
                    }
                    if (t > 0.6 && _f.Add("f1"))
                    {
                        _x0 = host.Position;
                        var r = new CcRocket { Id = S.Rid++, Pos = new Vec3(-8, 0.2f, 0), Vel = new Vec3(-1, -1, 0), Team = 1, By = enemy.PeerId };
                        CR.Explode(C, r, new Vec3(-8.0f, 0.1f, 0), null);
                    }
                    if (t > 2.6)
                    {
                        LabM["splash_m"] = (double)new Vec2(host.Position.X - _x0.X, host.Position.Z - _x0.Z).Length();
                        LabM["splash_human"] = hs.Form == 0;
                        LabNext();
                    }
                    break;
                case 2:   // rocket jump
                    if (first)
                    {
                        LabReset(host, mate, enemy);
                        LabRespawn(host, new Vec3(-6, 1.0f, 0));
                        _v["y0"] = 0.0;
                        _v["ymax"] = 0.0;
                    }
                    if (t > 0.5 && t < 0.6)
                        Game.Inputs[1] = Fr(Vec2.Zero, 1);
                    if (t > 0.5 && _v["y0"] == 0.0)
                        _v["y0"] = host.Position.Y;
                    if (t > 0.75 && _f.Add("f2"))
                    {
                        var aim = Vec3.Normalize(new Vec3(0.05f, -1, 0));
                        var b = Bd(host)!;
                        var dir = CR.AimDir(CR.Muzzle(b), aim, 0, new List<(Vec3, int)>());
                        CR.Launch(C, 1, host.Position + new Vec3(0, -0.2f, 0), dir * rs, 0);
                    }
                    _v["ymax"] = Math.Max(_v["ymax"], host.Position.Y);
                    if (t > 2.8)
                    {
                        LabM["rocket_jump_m"] = _v["ymax"] - _v["y0"];
                        LabM["rocket_jump_human"] = hs.Form == 0;
                        LabNext();
                    }
                    break;
                case 3:   // a teammate's rocket never transforms you
                    if (first)
                    {
                        LabReset(host, mate, enemy);
                        LabRespawn(host, new Vec3(-3, 1.0f, 0));
                        LabRespawn(mate, new Vec3(-9, 1.0f, 0));
                    }
                    if (t > 0.5 && _f.Add("f3"))
                        CR.Launch(C, mate.PeerId, new Vec3(-8.2f, 1.0f, 0), new Vec3(rs, 0, 0), 0);
                    if (t > 1.6)
                    {
                        LabM["teammate_safe"] = hs.Form == 0;
                        LabNext();
                    }
                    break;
                case 4:
                case 5:   // a timed catch turns the shooter; a catch 0.5 s early explodes on you
                {
                    bool early = _step == 5;
                    if (first)
                    {
                        LabReset(host, mate, enemy);
                        LabRespawn(host, new Vec3(-4, 1.0f, 0));
                        LabRespawn(enemy, new Vec3(6, 1.0f, 0));
                        host.Facing = new Vec3(1, 0, 0);
                        _v["spare0"] = hs.Spare;
                    }
                    if (t > 0.4 && _f.Add("f" + _step))
                    {
                        _v["fire_t"] = t;
                        CR.Launch(C, enemy.PeerId, new Vec3(5.2f, 1.0f, 0), new Vec3(-rs, 0, 0), 1);
                    }
                    double eta = 9.0;
                    if (S.Rockets.Count > 0)
                        eta = (S.Rockets[0].Pos.X - (host.Position.X + CR.RRad + 0.2)) / rs;
                    double pressAt = early ? 0.5 : 0.15;
                    if (_v.ContainsKey("fire_t") && eta < pressAt)
                        _f.Add("holding");
                    Game.Inputs[1] = Fr(Vec2.Zero, _f.Contains("holding") ? 2 : 0, new Vec3(1, 0, 0));
                    if (t > 1.8)
                    {
                        if (early)
                            LabM["early_catch_explodes"] = hs.Form == 1 && St(enemy.PeerId).Form == 0;
                        else
                        {
                            LabM["catch_turns_shooter"] = St(enemy.PeerId).Form == 1 && hs.Form == 0;
                            LabM["catch_adds_rocket"] = hs.Spare + hs.Tube > _v["spare0"] + 1 - 1;
                        }
                        _v.Remove("fire_t");
                        _f.Remove("holding");
                        LabNext();
                    }
                    break;
                }
                case 6:   // human shield
                    if (first)
                    {
                        LabReset(host, mate, enemy);
                        LabRespawn(host, new Vec3(-5, 1.0f, 0));
                        LabRespawn(mate, new Vec3(-3.9f, 1.0f, 0));
                        host.Facing = new Vec3(1, 0, 0);
                    }
                    Game.Inputs[1] = Fr(Vec2.Zero, t > 0.2 ? 2 : 0, new Vec3(1, 0, 0));
                    if (t > 1.0 && _f.Add("f6"))
                    {
                        LabM["shield_held"] = host.GrabTarget == (IEntity)mate;
                        CR.Launch(C, enemy.PeerId, new Vec3(5, 1.0f, 0), new Vec3(-rs, 0, 0), 1);
                    }
                    if (t > 2.2)
                    {
                        LabM["shield_mate_turned"] = St(mate.PeerId).Form == 1;
                        LabM["shield_holder_safe"] = hs.Form == 0;
                        LabNext();
                    }
                    break;
                case 7:   // the net wall
                    if (first)
                    {
                        LabReset(host, mate, enemy);
                        LabRespawn(host, new Vec3(-1.4f, 1.0f, 0));
                        _v["maxx"] = -99.0;
                    }
                    if (t > 0.4 && _f.Add("f7"))
                    {
                        var r = new CcRocket { Id = S.Rid++, Pos = new Vec3(-3, 0.2f, 0), Vel = new Vec3(1, -1, 0), Team = 1, By = enemy.PeerId };
                        CR.Explode(C, r, new Vec3(-2.9f, 0.3f, 0), null);
                    }
                    _v["maxx"] = Math.Max(_v["maxx"], host.Position.X);
                    if (t > 2.4)
                    {
                        LabM["net_max_x"] = _v["maxx"];
                        LabM["net_holds"] = _v["maxx"] < 0.0;
                        LabNext();
                    }
                    break;
                default:
                    if (LabDone)
                        break;
                    var fails = new List<string>();
                    if (!LB("direct_transforms")) fails.Add("direct hit didn't transform");
                    if (!(LF("splash_m") >= 3.0 && LF("splash_m") <= 6.5) || !LB("splash_human")) fails.Add("splash should shove 3-6 m and not transform");
                    if (LF("rocket_jump_m") < 3.5 || !LB("rocket_jump_human")) fails.Add("rocket jump under 3.5 m or transformed");
                    if (!LB("teammate_safe")) fails.Add("teammate rocket transformed");
                    if (!LB("catch_turns_shooter") || !LB("catch_adds_rocket")) fails.Add("timed catch didn't turn the shooter / add a rocket");
                    if (!LB("early_catch_explodes")) fails.Add("early catch didn't explode on the catcher");
                    if (!LB("shield_mate_turned") || !LB("shield_holder_safe")) fails.Add("human shield");
                    if (!LB("net_holds")) fails.Add("splash pushed someone across the net");
                    LabM["result"] = fails.Count == 0 ? "ok" : "FAIL: " + string.Join("; ", fails);
                    LabReport();
                    break;
            }
        }

        // ------------------------------------------------------------ critter_match (game.gd:3498-3530)

        public const double MatchMinRound = 40.0, SmallMinAvg = 30.0, BigMinRound = 20.0;

        void LabMatchTick()
        {
            if (Phase != RoundPhase.Done || _matchDone)
                return;
            _matchDone = true;
            var w = Rounds.MatchWinners();
            LabM["players"] = Players().Count;
            LabM["rounds"] = Rounds.RoundN;
            LabM["round_s"] = "[" + string.Join(", ", S.RoundLengths) + "]";
            LabM["shots"] = S.Shots;
            LabM["catches"] = S.CatchesTotal;
            LabM["comebacks"] = S.ComebacksTotal;
            LabM["repeat_rolls"] = S.RepeatRolls;
            LabM["events"] = "[" + string.Join(", ", S.EventsSeen) + "]";
            LabM["pen_outs"] = S.PenOuts;
            LabM["petes"] = S.Petes;
            LabM["winner"] = w.Count > 0 ? TeamName(TeamOf(w[0])) : "draw";
            var fails = new List<string>();
            double tot = 0.0;
            bool small = Lab == "critter_match_2" || Lab == "critter_match_3";
            foreach (double rl in S.RoundLengths)
            {
                tot += rl;
                double lo = small ? 4.0 : Lab == "critter_match_16" ? BigMinRound : MatchMinRound;
                if (rl < lo || rl > CR.RoundTime + CR.OtT + 0.5)
                {
                    fails.Add(GdFormat.F("a round took %.1f s (want 40-75)", rl));
                    break;
                }
            }
            int nr = S.RoundLengths.Count;
            if (small && nr > 0 && tot / nr < SmallMinAvg)
                fails.Add(GdFormat.F("rounds averaged %.1f s (want 30-75)", tot / nr));
            if (Lab == "critter_match_16" && nr > 0 && tot / nr < MatchMinRound)
                fails.Add(GdFormat.F("rounds averaged %.1f s (want 40-75)", tot / nr));
            if (S.RepeatRolls > 0)
                fails.Add("the roulette repeated a player's last animal");
            if (Lab == "critter_match" && (S.ComebacksTotal < 1 || S.CatchesTotal < 1))
                fails.Add("6 v 6 needs at least one comeback and one catch");
            LabM["result"] = fails.Count == 0 ? "ok" : "FAIL: " + string.Join("; ", fails);
            LabReport();
        }

        // ------------------------------------------------------------ critter_pen (game.gd:3533-3662)

        void LabPen(double dt)
        {
            if (!_labInit)
            {
                _labInit = true;
                string[] names = { "Mate", "Enemy", "Enemy2" };
                for (int k = 0; k < 3; k++)
                    _bodies.Add(LabSpawn(960 + k, k == 0 ? 0 : 1, names[k], Rgba.FromHsv(k * 0.3, 0.6, 0.9), new Vec3(0, -50, 0)));
            }
            var host = PlayerOf(1);
            if (host == null)
                return;
            HostRed(host);
            var mate = _bodies[0];
            var e1 = _bodies[1];
            var e2 = _bodies[2];
            _t += dt;
            double t = _t;
            bool first = t < dt * 1.5;
            var hs = St(1);
            float r = (float)CR.PenR(S);
            var pen = CR.Pen;
            float py = (float)CR.PenY;
            Game.Inputs[1] = Fr(Vec2.Zero, 0);
            switch (_step)
            {
                case 0:   // an enemy ring-out within 4 s of your shove: COMEBACK
                    if (first)
                    {
                        LabReset(host, mate, e1, e2);
                        LabAnimal(host, 3, true, pen + new Vec3(r - 2.0f, py + 0.6f, 0));
                        LabAnimal(e1, 2, true, pen + new Vec3(r - 0.7f, py + 0.6f, 0));
                    }
                    if (t > 0.5 && _f.Add("s0"))
                        CR.Shove(C, Bd(e1), new Vec3(1, 0, 0), 9.0, 3.0, Bd(host));
                    if (hs.Form == 0 && !_f.Contains("landed") && !hs.Flying && _f.Contains("s0"))
                    {
                        _f.Add("landed");
                        LabM["prot_on_land"] = hs.Prot > 0.0;
                        LabM["landed_x"] = (double)host.Position.X;
                        LabM["landed_on_court"] = host.Position.Z > CR.EdgeZ && host.Position.Y < 2.5;
                    }
                    if (t > 5.0)
                    {
                        LabM["comeback"] = hs.Form == 0 && hs.Cone;
                        LabM["comeback_own_half"] = host.Position.X < 0.0;
                        LabNext();
                    }
                    break;
                case 1:   // hit again while wearing the cone
                    if (first)
                    {
                        LabReset(mate, e1, e2);
                        LabRespawn(host, new Vec3(-6, 1.0f, 0));
                        hs.Prot = 0.0;
                        LabRespawn(e2, new Vec3(6, 1.0f, 0));
                    }
                    if (t > 0.5 && _f.Add("s1"))
                        CR.Launch(C, e2.PeerId, new Vec3(5, 1.0f, 0), new Vec3(-(float)CR.RSpeed, 0, 0), 1);
                    if (t > 2.0)
                    {
                        LabM["cone_hit_animal"] = hs.Form == 1;
                        LabM["cone_hit_no_ticket"] = !hs.Ticket;
                        LabNext();
                    }
                    break;
                case 2:   // a ring-out by an animal with no ticket: DENIED
                    if (first)
                    {
                        LabReset(mate, e1, e2);
                        hs.Beat = 0.0;
                        hs.InPen = true;
                        if (Bd(host) is CcBody hb) CR.MakeAnimal(C, hb, hs.Kind);
                        LabRespawn(host, pen + new Vec3(r - 2.0f, py + 0.6f, 0));
                        LabAnimal(e2, 2, true, pen + new Vec3(r - 0.7f, py + 0.6f, 0));
                    }
                    if (t > 0.5 && _f.Add("s2"))
                        CR.Shove(C, Bd(e2), new Vec3(1, 0, 0), 9.0, 3.0, Bd(host));
                    if (t > 2.5)
                    {
                        LabM["denied_stays_animal"] = hs.Form == 1 && hs.LaunchT <= 0.0;
                        LabM["denied_counted"] = S.Denied.Get(1, 0) >= 1;
                        LabM["denied_victim_blocked"] = St(e2.PeerId).DeniedT > S.Clock;
                        LabNext();
                    }
                    break;
                case 3:   // a teammate's ring-out gives nothing
                    if (first)
                    {
                        LabReset(host, mate, e1, e2);
                        LabAnimal(host, 3, true, pen + new Vec3(r - 2.0f, py + 0.6f, 0));
                        LabAnimal(mate, 2, true, pen + new Vec3(r - 0.7f, py + 0.6f, 0));
                    }
                    if (t > 0.5 && _f.Add("s3"))
                        CR.Shove(C, Bd(mate), new Vec3(1, 0, 0), 9.0, 3.0, Bd(host));
                    if (t > 2.5)
                    {
                        LabM["teammate_no_comeback"] = hs.Form == 1 && hs.LaunchT <= 0.0 && hs.Ticket;
                        LabM["teammate_fell"] = St(mate.PeerId).MudT > 0.0 || mate.Position.Y < CR.PenY;
                        LabNext();
                    }
                    break;
                case 4:   // a shove more than 4 s before the fall gives no credit
                    if (first)
                    {
                        LabReset(host, mate, e1, e2);
                        LabAnimal(host, 3, true, pen + new Vec3(r - 2.5f, py + 0.6f, 1.5f));
                        LabAnimal(e1, 2, true, pen + new Vec3(r - 0.7f, py + 0.6f, 0));
                    }
                    if (t > 0.3 && _f.Add("s4"))
                        CR.Shove(C, Bd(e1), new Vec3(0, 0, 1), 0.3, 0.0, Bd(host));
                    if (t > 4.8 && _f.Add("s4b"))
                        CR.Shove(C, Bd(e1), new Vec3(1, 0, 0), 9.0, 3.0, null);
                    if (t > 6.5)
                    {
                        LabM["late_fall_no_credit"] = hs.Form == 1 && hs.LaunchT <= 0.0 && hs.Ticket;
                        LabNext();
                    }
                    break;
                case 5:   // alone in the Pen: Pete waddles in; he leaves when an enemy animal arrives
                    if (first)
                    {
                        LabReset(host, mate, e1, e2);
                        S.AloneT = 0.0;
                        LabAnimal(host, 4, true, pen + new Vec3(-1.0f, py + 0.6f, 0));
                    }
                    if (t > CR.AloneT - 1.0 && t < CR.AloneT - 0.9)
                        LabM["no_pete_before_alone_t"] = S.Pete == null;
                    if (t > CR.AloneT + 0.8 && _f.Add("s5"))
                    {
                        LabM["pete_after_alone_t"] = S.Pete != null;
                        LabAnimal(e1, 2, true, pen + new Vec3(1.0f, py + 0.6f, 0));
                    }
                    if (t > CR.AloneT + 1.6)
                    {
                        LabM["pete_leaves"] = S.Pete == null;
                        LabNext();
                    }
                    break;
                default:
                    if (LabDone)
                        break;
                    var fails = new List<string>();
                    foreach (var k in new[] { "comeback", "comeback_own_half", "prot_on_land", "landed_on_court", "cone_hit_animal", "cone_hit_no_ticket",
                        "denied_stays_animal", "denied_counted", "denied_victim_blocked", "teammate_no_comeback", "teammate_fell",
                        "late_fall_no_credit", "no_pete_before_alone_t", "pete_after_alone_t", "pete_leaves" })
                        if (!LB(k)) fails.Add(k);
                    LabM["result"] = fails.Count == 0 ? "ok" : "FAIL: " + string.Join(", ", fails);
                    LabReport();
                    break;
            }
        }

        // ------------------------------------------------------------ critter_reload (game.gd:3666-3737)

        void LabReload(double dt)
        {
            var host = PlayerOf(1);
            if (host == null)
                return;
            if (!_labInit)
            {
                _labInit = true;
                HostRed(host);
            }
            _t += dt;
            double t = _t;
            var hs = St(1);
            int ammo = hs.Tube + hs.Spare;
            Game.Inputs[1] = Fr(Vec2.Zero, 0);
            hs.Prot = 0.0;
            switch (_step)
            {
                case 0:
                    if (t > 0.5)
                    {
                        hs.Tube = 0;
                        hs.Spare = 0;
                        hs.Refill = 0.0;
                        hs.Reload = 0.0;
                        _step = 1;
                        _t = 0.0;
                    }
                    break;
                case 1:
                    if (ammo >= 1 && !_v.ContainsKey("first")) _v["first"] = t;
                    if (ammo >= CR.Mag && !_v.ContainsKey("full")) _v["full"] = t;
                    _v["max"] = Math.Max(_v.TryGetValue("max", out var mx) ? mx : 0, ammo);
                    if (_v.ContainsKey("full") && t > _v["full"] + 3.0)
                    {
                        _step = 2;
                        _t = 0.0;
                    }
                    else if (t > 20.0)
                        _step = 2;
                    break;
                case 2:   // one shot
                    if (t < dt * 1.5)
                        Game.Inputs[1] = Fr(Vec2.Zero, 4, new Vec3(1, 0.2f, 0));
                    else if (t > 0.3)
                    {
                        LabM["after_shot"] = ammo;
                        for (int k = 0; k < 2; k++)
                            LabSpawn(962 + k, 1, GdFormat.F("Blue%d", (long)k), new Rgba(0.4f, 0.5f, 0.9f), new Vec3(8, 1.0f, k * 2.0f));
                        hs.Tube = 0;
                        hs.Spare = 0;
                        hs.Refill = 0.0;
                        hs.Reload = 0.0;
                        _step = 3;
                        _t = 0.0;
                    }
                    break;
                case 3:
                    if (LabDone)
                        break;
                    if (ammo >= 1)
                    {
                        var how = MetaTable.Card.How;
                        LabM["first_s"] = GdMath.Snapped(_v.TryGetValue("first", out var fs) ? fs : -1.0, 0.01);
                        LabM["full_s"] = GdMath.Snapped(_v.TryGetValue("full", out var fu) ? fu : -1.0, 0.01);
                        LabM["max"] = (int)(_v.TryGetValue("max", out var m2) ? m2 : 0);
                        LabM["behind_s"] = GdMath.Snapped(t, 0.01);
                        LabM["no_rack"] = true;   // (no rack_points: the launcher refills itself)
                        LabM["card"] = how[0].Contains(GdFormat.F("%d in the launcher", (long)CR.Mag)) && how[0].Contains(GdFormat.F("every %d s", (long)CR.RefillT));
                        bool ok = Math.Abs(LF("first_s") - CR.RefillT) < 0.2 && Math.Abs(LF("full_s") - CR.RefillT * CR.Mag) < 0.4
                            && (int)LabM["max"]! == CR.Mag && (int)LabM["after_shot"]! == CR.Mag - 1
                            && Math.Abs(t - CR.RefillT / CR.BehindK) < 0.2 && LB("no_rack") && LB("card");
                        LabM["result"] = ok ? "ok" : "FAIL";
                        LabReport();
                    }
                    else if (t > 10.0)
                    {
                        LabM["result"] = "FAIL: no rocket while behind";
                        LabReport();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------ critter_ui (game.gd:3742-3850)

        readonly List<string> _uiFails = new List<string>();

        /// <summary>The client widgets on the host: a snail in the Pen gets the banner, the edge and the arrow over the nearest
        /// ENEMY animal; alone, Pete comes and the arrow marks him; human again: no arrow / edge, pips = rockets, key chips
        /// only; then a dead-even buzzer goes to NEXT HIT WINS and the next animal made decides it.</summary>
        void LabUi(double dt)
        {
            var host = PlayerOf(1);
            if (host == null)
                return;
            if (!_labInit)
            {
                _labInit = true;
                HostRed(host);
                string[] names = { "Mate", "Enemy", "Enemy2" };
                for (int k = 0; k < 3; k++)
                    _bodies.Add(LabSpawn(960 + k, k == 0 ? 0 : 1, names[k], Rgba.FromHsv(k * 0.3, 0.6, 0.9), new Vec3(6, 1.0f, k * 2.0f - 2.0f)));
            }
            _t += dt;
            double t = _t;
            var hs = St(1);
            Game.Inputs[1] = Fr(Vec2.Zero, 0);
            var mate = _bodies[0];
            var enemy = _bodies[1];
            var pen = CR.Pen;
            float py = (float)CR.PenY;
            switch (_step)
            {
                case 0:
                    if (t > 0.6)
                    {
                        LabAnimal(host, 4, true, pen + new Vec3(0, py + 0.5f, 0));
                        LabAnimal(mate, 0, true, pen + new Vec3(1.0f, py + 0.5f, 0));
                        LabAnimal(enemy, 2, true, pen + new Vec3(-2.5f, py + 0.5f, 1.0f));
                        _step = 1;
                        _t = 0.0;
                    }
                    break;
                case 1:
                    if (t > 0.5)
                    {
                        LabM["banner"] = Ui.Banner;
                        LabM["edge"] = EdgeOn;
                        var at = ArrowTarget;
                        LabM["arrow_on_enemy"] = at is Vec3 a && CR.HDist(a, enemy.Position) < 1.0;
                        if (Ui.Banner != "YOU'RE A SNAIL" || Ui.BannerLeft <= 0.0) _uiFails.Add("banner '" + Ui.Banner + "'");
                        if (!EdgeOn) _uiFails.Add("edge");
                        if (!LB("arrow_on_enemy")) _uiFails.Add("arrow " + (at?.ToString() ?? "none"));
                        LabM["animal_prompt"] = PromptFor(host);
                        if (Bd(enemy) is CcBody eb) CR.MakeHuman(C, eb);
                        var es = St(enemy.PeerId);
                        es.Form = 0;
                        es.InPen = false;
                        es.Kind = -1;
                        LabRespawn(enemy, new Vec3(8, 1.0f, 0));
                        S.Dirty = true;
                        _step = 2;
                        _t = 0.0;
                    }
                    break;
                case 2:
                    if (S.Pete != null && _v.ContainsKey("pete_t") && t > _v["pete_t"] + 0.4)
                    {
                        LabM["pete_after"] = GdMath.Snapped(_v["pete_t"], 0.1);
                        var at = ArrowTarget;
                        LabM["arrow_on_pete"] = at is Vec3 a && CR.HDist(a, S.Pete.Pos) < 1.5;
                        if (!LB("arrow_on_pete")) _uiFails.Add("arrow not on Pete");
                        foreach (var q in new[] { host, mate })
                        {
                            if (Bd(q) is CcBody qb) CR.MakeHuman(C, qb);
                            var qs = St(q.PeerId);
                            qs.Form = 0; qs.InPen = false; qs.Kind = -1; qs.Tube = 1; qs.Spare = 1; qs.Ticket = false; qs.Cone = false;
                            LabRespawn(q, new Vec3(-6, 1.0f, q.PeerId % 3));
                        }
                        S.Dirty = true;
                        _step = 3;
                        _t = 0.0;
                    }
                    else if (S.Pete != null && !_v.ContainsKey("pete_t"))
                        _v["pete_t"] = t;
                    else if (t > CR.AloneT + 4.0)
                    {
                        _uiFails.Add("no Pete");
                        _step = 3;
                        _t = 0.0;
                    }
                    break;
                case 3:
                    if (t > 0.5)
                    {
                        LabM["human_arrow"] = ArrowTarget != null;
                        LabM["human_edge"] = EdgeOn;
                        LabM["pips"] = Ui.Loaded;
                        string pr = PromptFor(host);
                        LabM["prompt"] = pr;
                        if (LB("human_arrow") || LB("human_edge")) _uiFails.Add("arrow/edge while human");
                        if (Ui.Loaded != hs.Tube + hs.Spare) _uiFails.Add(GdFormat.F("pips %d", (long)Ui.Loaded));
                        if (pr.ToLowerInvariant().Contains("rack") || pr.Length > 50 || RoundLines().Count > 0) _uiFails.Add("prompt '" + pr + "'");
                        // the buzzer, dead even: NEXT HIT WINS
                        S.Turned = new[] { 0, 0 };
                        S.RoundLeft = 0.0;
                        RoundLeft = 0.0;
                        CR.EndRound(C, new List<int>());
                        if (S.CcOt) RoundLeft = S.RoundLeft;
                        LabM["ot"] = S.CcOt && Phase == SmuckoDome.Core.Modes.RoundPhase.Play && Math.Abs(RoundLeft - CR.OtT) < 0.1;
                        if (!LB("ot")) _uiFails.Add(GdFormat.F("no overtime (cc_ot %s, phase %s, left %.1f)", S.CcOt.ToString(), Phase.ToString(), RoundLeft));
                        S.Turned[0] += 1;   // RED makes an animal
                        _step = 4;
                        _t = 0.0;
                    }
                    break;
                case 4:
                    if (t > 0.2 && !LabDone)
                    {
                        LabM["ot_winner"] = Rounds.TeamWins[0] == 1 ? "RED" : "none";
                        if ((string)LabM["ot_winner"]! != "RED") _uiFails.Add("overtime didn't end on the next hit");
                        LabM["result"] = _uiFails.Count == 0 ? "ok" : "FAIL: " + string.Join(", ", _uiFails);
                        LabReport();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------ critter_balance (game.gd:3866-4003)

        public const int BalFights = 4;
        public const double BalMax = 30.0;
        List<int[]>? _pairs;
        int _pi, _bn, _ka, _kb, _long;
        double _bt = -1.0;
        readonly GdDict<int, int> _games = new GdDict<int, int>();
        readonly GdDict<int, double> _wins = new GdDict<int, double>();
        readonly List<double> _times = new List<double>();
        readonly GdDict<string, int[]> _table = new GdDict<string, int[]>();

        void LabBalance(double dt)
        {
            var host = PlayerOf(1);
            if (host == null)
                return;
            if (_pairs == null)
            {
                HostRed(host);
                LabSpawn(970, 1, "Rival", new Rgba(0.6f, 0.6f, 0.9f), CR.Pen + new Vec3(0, (float)CR.PenY + 1, 0));
                _pairs = new List<int[]>();
                for (int a = 0; a < 8; a++)
                    for (int b = a + 1; b < 8; b++)
                        _pairs.Add(new[] { a, b });
            }
            var rival = PlayerOf(970);
            if (rival == null)
                return;
            if (_pi >= _pairs.Count)
            {
                if (!LabDone) BalanceReport();
                return;
            }
            var pair = _pairs[_pi];
            var hs = St(1);
            var rs = St(970);
            var g = Game.Rng;
            if (_bt < 0.0)
            {
                bool swap = _bn % 2 == 1;
                _ka = swap ? pair[1] : pair[0];
                _kb = swap ? pair[0] : pair[1];
                foreach (var c in S.Clouds) c.T = 0.0;
                S.Webs.Clear();
                S.Slime.Clear();
                S.PenT = g.RandfRange(0.0, 20.0);
                S.LastOut = S.Clock;
                S.Ps[1] = new CcPlayer();
                S.Ps[970] = new CcPlayer();
                double ang = g.Randf() * Math.PI * 2.0;
                double dd = g.RandfRange(1.6, 3.0);
                float py = (float)CR.PenY + 0.6f;
                LabAnimal(host, _ka, true, CR.Pen + new Vec3((float)(Math.Cos(ang) * dd), py, (float)(Math.Sin(ang) * dd)));
                LabAnimal(rival, _kb, true, CR.Pen + new Vec3((float)(-Math.Cos(ang) * dd), py, (float)(-Math.Sin(ang) * dd)));
                host.Knocked = 0.0;
                rival.Knocked = 0.0;
                _bt = 0.0;
                return;
            }
            _bt += dt;
            Game.Inputs[1] = BotFrame(1, S.Clock);
            Game.Inputs[970] = BotFrame(970, S.Clock);
            bool aOut = hs.MudT > 0.0, bOut = rs.MudT > 0.0;
            double t = _bt;
            if (aOut || bOut || t > BalMax + 5.0)
            {
                _games[_ka] = _games.Get(_ka, 0) + 1;
                _games[_kb] = _games.Get(_kb, 0) + 1;
                int winner = aOut && !bOut ? _kb : bOut && !aOut ? _ka : -1;
                if (winner >= 0)
                    _wins[winner] = _wins.Get(winner, 0.0) + 1.0;
                else
                {
                    _wins[_ka] = _wins.Get(_ka, 0.0) + 0.5;
                    _wins[_kb] = _wins.Get(_kb, 0.0) + 0.5;
                }
                _times.Add(t);
                if (t > BalMax)
                    _long++;
                string key = CcAnimalLooks.Kinds[pair[0]] + "-" + CcAnimalLooks.Kinds[pair[1]];
                if (!_table.Has(key)) _table[key] = new[] { 0, 0 };
                if (winner == pair[0]) _table[key][0]++;
                else if (winner >= 0) _table[key][1]++;
                _bn++;
                _bt = -1.0;
                if (_bn >= BalFights)
                {
                    _bn = 0;
                    _pi++;
                }
            }
        }

        void BalanceReport()
        {
            var rates = new List<string>();
            var fails = new List<string>();
            for (int k = 0; k < 8; k++)
            {
                int gm = _games.Get(k, 0);
                double r = _wins.Get(k, 0.0) / Math.Max(gm, 1.0);
                rates.Add(GdFormat.F("%s %.1f", CcAnimalLooks.Kinds[k], GdMath.Snapped(r * 100.0, 0.1)));
                double tol = Math.Max(0.12, 3.0 * 0.5 / Math.Sqrt(Math.Max(gm, 1.0)));
                if (Math.Abs(r - 0.5) > tol)
                    fails.Add(GdFormat.F("%s wins %.0f%%", CcAnimalLooks.Kinds[k], r * 100.0));
            }
            var times = new List<double>(_times);
            times.Sort();
            double med = times.Count > 0 ? times[times.Count / 2] : 0.0;
            if (med < 6.0 || med > 15.0)
                fails.Add(GdFormat.F("median fight %.1f s", med));
            if (_long > 0)
                fails.Add(GdFormat.F("%d fights over %.0f s", (long)_long, BalMax));
            LabM["win_pct"] = "{" + string.Join(", ", rates) + "}";
            LabM["median_s"] = GdMath.Snapped(med, 0.1);
            LabM["p90_s"] = times.Count > 0 ? GdMath.Snapped(times[(int)(times.Count * 0.9)], 0.1) : 0.0;
            LabM["max_s"] = times.Count > 0 ? GdMath.Snapped(times[times.Count - 1], 0.1) : 0.0;
            LabM["fights"] = times.Count;
            LabM["result"] = fails.Count == 0 ? "ok" : "FAIL: " + string.Join("; ", fails);
            LabReport();
        }
    }
}

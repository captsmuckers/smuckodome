using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.TugOfWar.TugRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.TugOfWar
{
    /// <summary>
    /// tug_of_war.gd:786-1031 the headless labs, ported as written (gated on Lab = Net.lab):
    /// tug (3v3: BLUE heaves on the beat, RED mashes), tug_even (both on the beat: no win before 8 s), tug_8v8 (16 on
    /// the rope, it holds together), tug_clock (the frozen countdown, the sliding lines, the clock awards the round),
    /// tug_2v3 / tug_1v1 (plain pulling holds, then heaving wins), tug_balloon (a balloon soaks a puller off the rope),
    /// tug_tape (taped to RED's stump, torn by on-beat heaves) and tug_bots (3v3 bots play a best of 3; _tug_bots_end).
    /// The report is LabM (Godot lab_m + "t", "ok"); LabDone ends the test's loop (lab_report).
    /// </summary>
    public sealed partial class TugOfWarMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        readonly List<PlayerBody> _dummies = new List<PlayerBody>();
        double _labX;

        double M(string k, double dflt) => LabM.TryGetValue(k, out var v) && v != null ? GdVar.Float(v) : dflt;
        PlayerBody? Me => Game.PlayersByPeer.TryGetValue(1, out var p) ? p as PlayerBody : null;

        /// <summary>:800-818 _lab_team: the host on RED, dummies 900+ (wide = two rows, as spawn_point lays them).</summary>
        void LabTeam(int nRed, int nBlue, bool wide = false)
        {
            var me = Me!;
            Teams[1] = 0;
            me.Team = 0;
            int k = 0;
            for (int t = 0; t < 2; t++)
            {
                int n = t == 0 ? nRed - 1 : nBlue;
                for (int i = 0; i < n; i++)
                {
                    int pid = 900 + k;
                    Teams[pid] = t;
                    float side = t == 0 ? -1f : 1f;
                    int slot = i + (t == 0 ? 1 : 0);
                    var at = new Vec3(side * (5.0f + slot * 1.6f), 1.3f, 0.9f);
                    if (wide)
                        at = new Vec3(side * (5.0f + (slot / 2) * 1.1f), 1.3f, slot % 2 == 0 ? 0.9f : -0.9f);
                    var hat = TeamCol[t];
                    var d = new GdDict<string, object?>
                    {
                        ["peer"] = (long)pid, ["name"] = GdFormat.F("D%d", (long)k), ["color"] = PlayerBody.ColorData(new Rgba(0.5f, 0.5f, 0.5f)),
                        ["team"] = (long)t, ["hat"] = new List<object?> { (double)hat.R, (double)hat.G, (double)hat.B, (double)hat.A },
                    };
                    _dummies.Add((PlayerBody)Gs.SpawnAt("player", at, Quat.Identity, d));
                    k++;
                }
            }
            Respawn(me, new Vec3(-5.0f, 1.3f, 0.9f));
        }

        /// <summary>:821-840 _lab_pull: grab and walk away from the middle; "beat" heaves on each beat, "mash" every 0.3 s.</summary>
        void LabPull(PlayerBody p, string heave)
        {
            string lab = Lab;
            float side = p.Team == 0 ? -1f : 1f;
            int b = 2;
            double ph = GdMath.FMod(_clock, R.Beat);
            if (heave == "beat" && ph < 0.05)
                b |= 4;
            else if (heave == "mash" && GdMath.FMod(_clock, 0.3) < 0.05)
                b |= 4;
            float sz = Math.Sign(p.Position.Z);
            var m = _clock < 0.4 || (lab == "tug_8v8" && _clock < 0.6) ? new Vec2(0, -sz) : new Vec2(side, 0);
            if (lab == "tug_8v8" && HeldRope(p) == null)
            {
                // not on the rope yet: step to it and grab again (a grab is a press)
                m = new Vec2(0, -sz) * 0.6f;
                if (GdMath.FMod(_clock + p.PeerId * 0.07, 0.5) < 0.05)
                    b = 0;
            }
            Game.Inputs[p.PeerId] = F(m, b);
            if (HeldRope(p) != null)
                LabM["held_frames"] = (long)M("held_frames", 0) + 1L;
        }

        /// <summary>:843-854 _lab_common.</summary>
        void LabCommon()
        {
            double gap = Rope.MaxGap();
            LabM["max_seg_gap"] = Math.Round(Math.Max(M("max_seg_gap", 0.0), gap), 3);
            LabM["flag_x"] = Math.Round(FlagX(), 3);
            if (GdMath.FMod(_clock, 1.0) < 1.0 / 60.0)
                LabM["flag_each_s"] = (LabM.TryGetValue("flag_each_s", out var fe) ? fe as string : "") + GdFormat.F("%.1f ", FlagX());
            LabM["points"] = new List<object?> { (long)S.Points[0], (long)S.Points[1] };
            long ob = 0, fc = 0;
            foreach (var kv in S.Beats) ob += kv.Value;
            foreach (var kv in S.Crews) fc += kv.Value;
            LabM["on_beat"] = ob;
            LabM["full_crew"] = fc;
        }

        /// <summary>:857-860 _lab_done.</summary>
        void LabFinish(bool ok)
        {
            if (LabDone)
                return;
            LabM["t"] = Math.Round(_clock, 2);
            LabM["ok"] = ok;
            LabDone = true;
        }

        bool Points(int a, int b) => S.Points[0] == a && S.Points[1] == b;

        /// <summary>:863-1031 _lab.</summary>
        void LabTick(double dt)
        {
            string lab = Lab;
            if (!lab.StartsWith("tug", StringComparison.Ordinal) || LabDone || lab == "tug_settings")
                return;
            var me = Me;
            if (me == null)
                return;
            var all = new List<PlayerBody>();
            switch (lab)
            {
                case "tug_bots":
                {
                    // 3v3, every player (the host too) is a bot (bot_input): a whole best of 3 must be decided by pulling
                    if (_dummies.Count == 0)
                        LabTeam(3, 3);
                    all.AddRange(_dummies);
                    all.Add(me);
                    foreach (var p in all)
                        Game.Inputs[p.PeerId] = BotInput(p.PeerId, _clock) ?? F(Vec2.Zero, 0);
                    LabCommon();
                    long hv = 0;
                    foreach (var q in all)
                        if (HeldRope(q) != null)
                            hv++;
                    LabM["held_frames_total"] = (long)M("held_frames_total", 0) + hv;
                    LabM["frames"] = (long)M("frames", 0) + all.Count;
                    long so = 0;
                    foreach (var kv in Soaks) so += kv.Value;
                    LabM["soaks"] = so;
                    LabM["throws"] = (long)LabThrows;
                    if (_clock > 240.0)
                        TugBotsEnd();
                    break;
                }
                case "tug":
                case "tug_even":
                {
                    if (_dummies.Count == 0)
                        LabTeam(3, 3);
                    all.AddRange(_dummies);
                    all.Add(me);
                    foreach (var p in all)
                    {
                        string mode = p.Team == 1 || lab == "tug_even" ? "beat" : "mash";
                        LabPull(p, _clock > 3.0 ? mode : "");
                    }
                    LabCommon();
                    if (lab == "tug")
                    {
                        if (S.Points[0] + S.Points[1] > 0 || _clock > 25.0)
                            LabFinish(Points(0, 1) && M("max_seg_gap", 9) < 1.3);
                    }
                    else
                    {
                        LabM["max_abs_flag"] = Math.Round(Math.Max(M("max_abs_flag", 0.0), Math.Abs(FlagX())), 3);
                        if (S.Points[0] + S.Points[1] > 0 || _clock > 15.0)
                        {
                            LabM["t_first_point"] = S.Points[0] + S.Points[1] > 0 ? _clock : -1.0;
                            LabFinish(_clock > 8.0 && M("max_seg_gap", 9) < 1.3);
                        }
                    }
                    break;
                }
                case "tug_8v8":
                {
                    // 16 players: everyone gets a grip on the 20 m rope, two full crews heave; the rope holds together
                    if (_dummies.Count == 0)
                        LabTeam(8, 8, true);
                    all.AddRange(_dummies);
                    all.Add(me);
                    foreach (var p in all)
                        LabPull(p, _clock > 3.0 ? "beat" : "");
                    LabCommon();
                    long held = 0;
                    foreach (var p in all)
                        if (HeldRope(p) != null)
                            held++;
                    LabM["holding"] = Math.Max((long)M("holding", 0), held);
                    if (S.Points[0] + S.Points[1] > 0 || _clock > 15.0)
                        LabFinish(M("holding", 0) >= 14 && M("max_seg_gap", 9) < 1.3);
                    break;
                }
                case "tug_clock":
                {
                    // the round flow: a frozen countdown, then an 18 s round with both pulling evenly and nobody heaving;
                    // the win lines slide in and the clock gives the round to the flag's side.
                    if (_dummies.Count == 0)
                    {
                        LabTeam(1, 1);
                        LabM["_x0"] = (double)me.Position.X;
                        LabM["_seg0"] = (double)Rope.Segs[0].Position.X;
                    }
                    all.AddRange(_dummies);
                    all.Add(me);
                    foreach (var p in all)
                        LabPull(p, "");
                    if (S.Countdown > 0.0 && _clock > 0.5)
                    {
                        Game.Inputs[1] = F(new Vec2(-1, 0), 2);
                        LabM["moved_in_countdown"] = Math.Round(Math.Abs(me.Position.X - M("_x0", 0)), 4);
                        LabM["rope_moved_in_countdown"] = Math.Round(Math.Abs(Rope.Segs[0].Position.X - M("_seg0", 0)), 4);
                        LabM["frozen"] = me.Frozen;
                    }
                    if (S.Countdown <= 0.0)
                    {
                        LabM["min_win_x"] = Math.Min(M("min_win_x", 99.0), R.WinX(S.RoundLeft));
                        LabM["round_left"] = S.RoundLeft;
                    }
                    LabCommon();
                    if (S.Points[0] + S.Points[1] > 0 || _clock > 40.0)
                    {
                        LabM["scored_at_left"] = S.RoundLeft;
                        LabFinish(S.Points[0] + S.Points[1] == 1 && LabM.TryGetValue("frozen", out var fz) && fz is bool fb && fb
                            && M("moved_in_countdown", 9.0) < 0.05 && M("rope_moved_in_countdown", 9.0) < 0.01 && M("min_win_x", 99) < R.WinX0);
                    }
                    break;
                }
                case "tug_2v3":
                {
                    // 2 RED vs 3 BLUE, nobody heaves for 8 s (the handicap should hold it), then RED heaves in sync.
                    if (_dummies.Count == 0)
                        LabTeam(2, 3);
                    all.AddRange(_dummies);
                    all.Add(me);
                    foreach (var p in all)
                        LabPull(p, p.Team == 0 && _clock > 8.0 ? "beat" : "");
                    LabCommon();
                    if (_clock > 1.5 && _clock < 8.0)
                        LabM["pull_drift"] = Math.Round(Math.Max(M("pull_drift", 0.0), Math.Abs(FlagX())), 3);
                    if (S.Points[0] + S.Points[1] > 0 || _clock > 25.0)
                    {
                        LabM["t_heaving"] = Math.Round(_clock - 8.0, 2);
                        LabFinish(Points(1, 0) && M("pull_drift", 9.0) < 2.0);
                    }
                    break;
                }
                case "tug_1v1":
                {
                    if (_dummies.Count == 0)
                        LabTeam(1, 1);
                    all.AddRange(_dummies);
                    all.Add(me);
                    foreach (var p in all)
                        LabPull(p, ReferenceEquals(p, me) && _clock > 7.0 ? "beat" : "");
                    LabCommon();
                    if (_clock > 1.5 && _clock < 7.0)
                        LabM["pull_drift"] = Math.Round(Math.Max(M("pull_drift", 0.0), Math.Abs(FlagX())), 3);
                    if (S.Points[0] + S.Points[1] > 0 || _clock > 25.0)
                    {
                        LabM["t_heaving"] = Math.Round(_clock - 7.0, 2);
                        LabFinish(Points(1, 0) && M("pull_drift", 9.0) < 2.0);
                    }
                    break;
                }
                case "tug_balloon":
                    LabBalloon(me);
                    break;
                case "tug_tape":
                    LabTape(me);
                    break;
            }
        }

        /// <summary>:964-1005 tug_balloon: a BLUE dummy holds the rope; the host throws a balloon from RED's pile.</summary>
        void LabBalloon(PlayerBody me)
        {
            if (_dummies.Count == 0)
            {
                LabTeam(2, 1);
                Respawn(me, new Vec3(-11.6f, 1.3f, 2.2f));
            }
            var d = _dummies[1];
            LabPull(_dummies[0], "");
            LabPull(d, "");
            var toD = d.Position - me.Position;
            toD.Y = 0f;
            if (LabM.Has("thrown_at"))
            {
                Game.Inputs[1] = F(Vec2.Zero, 0);
                if (HeldRope(d) == null && !LabM.Has("knocked_off_at"))
                    LabM["knocked_off_at"] = Math.Round(_clock, 2);
            }
            else if (me.GrabTarget == null)
            {
                // reach for a balloon in RED's pile
                EntityBase? bl = null;
                foreach (int id in BalloonsOf(0))
                    if (Game.Entities.TryGetValue(id, out var e) && e is EntityBase eb && eb.Valid)
                    {
                        bl = eb;
                        break;
                    }
                var to = bl != null ? bl.Position - me.Position : new Vec3(-1, 0, 0);
                to.Y = 0f;
                Game.Inputs[1] = F(Norm(new Vec2(to.X, to.Z)) * (to.Length() > 0.8f ? 0.5f : 0f), 2, Norm(to));
            }
            else
            {
                LabM["holding_balloon"] = IsBalloon(me.GrabTarget);
                if (toD.Length() > 10.0f)
                {
                    Game.Inputs[1] = F(Norm(new Vec2(toD.X, toD.Z)), 2, Norm(toD));
                    LabM["_stop"] = _clock;
                }
                else if (_clock < M("_stop", 0.0) + 0.8)
                    Game.Inputs[1] = F(Vec2.Zero, 2, Norm(toD));
                else
                {
                    // lob for the range: throws go 7 m/s flat and (3.5 + 8 * aim.y) m/s up
                    double r = toD.Length() - 0.9;
                    double sy = GdMath.Clamp((r * 9.8 / 14.0 - 3.5) / 8.0, -0.3, 0.8);
                    var fl = Norm(toD) * (float)Math.Sqrt(1.0 - sy * sy);
                    Game.Inputs[1] = F(Vec2.Zero, 2 | 4, new Vec3(fl.X, (float)sy, fl.Z));
                    LabM["thrown_at"] = Math.Round(_clock, 2);
                    LabM["throw_dist"] = Math.Round(toD.Length(), 2);
                    LabM["dummy_on_rope"] = HeldRope(d) != null;
                }
            }
            if (_clock > 12.0 || (LabM.Has("thrown_at") && _clock > M("thrown_at", 0) + 3.0))
            {
                LabM["soaks"] = Soaks.Get(1, 0);
                LabFinish(LabM.TryGetValue("dummy_on_rope", out var dor) && dor is bool db && db && LabM.Has("knocked_off_at") && Soaks.Get(1, 0) == 1);
            }
        }

        /// <summary>:1006-1031 tug_tape: the rope dragged to RED's stump and taped there; BLUE's on-beat heaves tear it.</summary>
        void LabTape(PlayerBody me)
        {
            if (_dummies.Count == 0)
            {
                LabTeam(1, 1);
                // Drag the rope 2.3 m toward RED: its end now sits by RED's stump.
                foreach (var s in Rope.Segs)
                    ResetProp(s, s.Position + new Vec3(-2.3f, 0, 0));
                Respawn(me, new Vec3(-11.0f, 1.3f, 0.9f));
                Respawn(_dummies[0], new Vec3(5.0f - 2.3f, 1.3f, 0.9f));
            }
            var d = _dummies[0];
            LabPull(d, _clock > 4.0 ? "beat" : "");
            if (_clock < 1.0)
                Game.Inputs[1] = F(new Vec2(0, -1), 2);
            else if (_clock < 2.0)
                Game.Inputs[1] = F(Vec2.Zero, 2 | (_clock > 1.5 && _clock < 1.55 ? 8 : 0));
            else
                Game.Inputs[1] = F(Vec2.Zero, 0);   // let go: the tape holds the rope
            if (S.Tape[0] != null && !LabM.Has("taped_at"))
                LabM["taped_at"] = Math.Round(_clock, 2);
            if (LabM.Has("taped_at") && _clock - M("taped_at", 0) < 1.0)
                _labX = FlagX();   // the rope stretches a bit once RED lets go; measure after that
            if (LabM.Has("taped_at") && S.Tape[0] == null && !LabM.Has("torn_at"))
            {
                LabM["torn_at"] = Math.Round(_clock, 2);
                LabM["flag_move_while_taped"] = Math.Round(Math.Abs(FlagX() - _labX), 3);
            }
            LabCommon();
            if (LabM.Has("torn_at") || _clock > 15.0)
                LabFinish(LabM.Has("taped_at") && LabM.Has("torn_at") && M("flag_move_while_taped", 9.0) < 1.0);
        }

        /// <summary>:567-582 _tug_bots_end: decided by pulling, mostly on the beat, crews on the rope, balloons thrown.</summary>
        void TugBotsEnd()
        {
            if (LabDone)
                return;
            LabM["winner"] = (long)S.Winner;
            LabM["rounds"] = (long)(S.RoundN - 1);
            LabM["points"] = new List<object?> { (long)S.Points[0], (long)S.Points[1] };
            LabM["rope_share"] = Math.Round(M("held_frames_total", 0) / Math.Max(1.0, M("frames", 0)), 3);
            LabM.Remove("held_frames_total");
            LabM.Remove("frames");
            LabM.Remove("flag_each_s");
            LabFinish(S.Winner >= 0 && M("on_beat", 0) > 40 && M("rope_share", 0) > 0.6 && LabThrows >= 1);
        }
    }
}

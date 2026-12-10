using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.Sentai;
using System.Linq;
using SR = SmuckoDome.Core.Modes.Sentai.SentaiRules;
using Vec3 = System.Numerics.Vector3;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Sentai
{
    /// <summary>
    /// games/sentai/labs.gd (cards P4-SEN-24..28), the part that needs no Core lab hooks: the harness (phases each kaiju
    /// went through, on_end, finish), sentai_match (one whole bot match: phases in order reaching at least the giant
    /// battle, a winner, 6 players, every key sound heard on the host's screen) and sentai_scale (12 players: 2 kaiju, 2
    /// squads, 2 robots), and over Core's lab hooks (master 41536cab: BotOverride / OutOfSync / LabCount / LabNote /
    /// LabCombinedForced / LabsOn) city, foot, hits, grow, combine, robot, final, super, finish. labs.tick runs after
    /// Core's RoundTick, before ApplyOut (Godot: inside round_tick after the bot inputs; its state edits land the same
    /// tick later; the robot lab's leg inputs go through BotOverride, so the bots don't overwrite them). Also
    /// mech / face (SentaiMode.LabsMech.cs) and net (SentaiMode.LabsNet.cs); sentai_voices waits for the st_* sound bank.
    /// </summary>
    public sealed partial class SentaiMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        double _labT;
        readonly List<(int Pid, int Ph, double At, int City)> _phases = new List<(int, int, double, int)>();

        public static readonly string[] SndMatch = { "st_vo_title", "st_vo_henshin", "st_vo_summon_*", "st_telop", "st_punch", "st_vo_call_*", "st_pose_boom",
            "st_kaiju_step", "st_swipe", "st_roar", "st_collapse", "st_grow", "st_vo_kyodaika", "st_vo_gattai", "st_limb_fly", "st_limb_lock",
            "st_gattai_hit", "st_vo_kansei", "st_robot_step", "st_robot_punch", "st_vo_sp_*" };
        public static readonly string[] SndPhase3 = { "st_vo_final_form", "st_vo_super_gattai", "st_vo_super_kansei" };

        /// <summary>game.gd:628-646 server_start's lab part; false = no match.</summary>
        bool LabServerStart()
        {
            S.LabsOn = true;
            S.BotOverride = LabBotOverride;
            S.OutOfSync = sq => (Lab == "sentai_combine" || Lab == "sentai_shot_sync") && sq.OpenT < 6.0;
            S.LabCount = k => LabM[k] = (LabM.TryGetValue(k, out var v) ? Convert.ToInt32(v) : 0) + 1;
            S.LabNote = (k, at) => { if (!LabM.ContainsKey(k)) LabM[k] = GdMath.Snapped(at, 0.1); };
            S.LabCombinedForced = f => LabM["combined_forced"] = f;
            switch (Lab)
            {
                case "sentai_scale": FillTo(12); break;
                case "sentai_face": FillTo(9); break;
                case "sentai_voices": FillTo(14); break;
                case "sentai_net":
                    FillTo(SR.FillTo);
                    NetWait = true;
                    return false;   // (the match starts when the client is in: NetHold)
                default: FillTo(SR.FillTo); break;
            }
            return true;
        }

        int Kp() => S.K.Count > 0 ? S.K.Keys().First() : 0;
        int LabInt(string k) => LabM.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v) : 0;
        double LabD(string k, double d = 0.0) => LabM.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v) : d;
        bool LabB(string k) => LabM.TryGetValue(k, out var v) && v is bool b && b;
        /// <summary>A caption shown, counting the ones queued this tick (Godot's _cap is immediate; ApplyOut sends ours after
        /// the lab tick).</summary>
        bool CapSeen(string text)
        {
            if (Caps.Contains(text)) return true;
            foreach (var c in S.Calls)
                if (c.Kind == SentaiCallKind.Cap && c.Text == text) return true;
            return false;
        }

        /// <summary>A sound played on this screen, counting the ones queued this tick (a caption's voice line too).</summary>
        bool SndSeen(string ev)
        {
            if (SndN.Get(ev, 0) > 0) return true;
            foreach (var c in S.Calls)
                if ((c.Kind == SentaiCallKind.Snd && c.Text == ev) || (c.Kind == SentaiCallKind.Cap && c.Vo == ev)) return true;
            return false;
        }

        double CityShare => S.Flat / Math.Max(S.CityTotal, 1.0);

        /// <summary>labs.gd:73-87 setup (after setup_round).</summary>
        partial void LabAfterSetupImpl()
        {
            switch (Lab)
            {
                case "sentai_combine": case "sentai_robot": case "sentai_final": case "sentai_super": case "sentai_finish": case "sentai_scale": case "sentai_mech":
                    foreach (var k in S.K.Values()) k.Grow = 1.0;
                    break;
                case "sentai_net":
                    foreach (var k in S.K.Values()) k.Grow = 0.85;
                    break;
            }
        }

        readonly Dictionary<int, Vec2> _legIn = new Dictionary<int, Vec2>();

        /// <summary>labs.gd:90-144 bot_override (null = the normal bot; an empty input = labs.gd's {}).</summary>
        SentaiInput? LabBotOverride(int pid)
        {
            bool kaiju = S.K.Has(pid);
            switch (Lab)
            {
                case "sentai_city":
                    if (!kaiju) return new SentaiInput();
                    break;
                case "sentai_foot":
                    if (kaiju) return new SentaiInput();
                    break;
                case "sentai_seed_net":
                    return new SentaiInput();
                case "sentai_hits":
                    if (kaiju && SR.Pl(S, pid) is SentaiBody p)
                    {
                        var h = SR.NearestSmallHero(S, p.Pos);
                        var aim = p.AimFlat;
                        if (h != null)
                        {
                            var d = h.Pos - p.Pos;
                            if (new Vec2(d.X, d.Z).Length() > 0.1f)
                                aim = Vec3.Normalize(new Vec3(d.X, 0, d.Z));
                        }
                        int b = (SR.Pulse(S.Now, 1.3, 0.0) ? 4 : 0) | (SR.Pulse(S.Now, 3.6, 0.5) ? 8 : 0);
                        return new SentaiInput { M = Vec2.Zero, A = aim, B = b };
                    }
                    break;
                case "sentai_grow":
                    if (!kaiju && S.HR.TryGetValue(pid, out var hr))
                    {
                        var sq = S.SQ[hr.Sq];
                        if (sq.St == 0 && sq.Open == 0) return new SentaiInput();
                    }
                    break;
                case "sentai_final": case "sentai_super":
                    if (kaiju && S.K[pid].Form >= 2 && S.K[pid].St == 2 && SR.Pl(S, pid) is SentaiBody pk)
                        return new SentaiInput { M = Vec2.Zero, A = pk.AimFlat, B = SR.Pulse(S.Now, 1.0, 0.0) ? 8 : 0 };
                    break;
                case "sentai_mech":
                    return MechOverride(pid, kaiju);
                case "sentai_face":
                    return FaceOverride(pid, kaiju);
                case "sentai_robot":
                    if (_legIn.TryGetValue(pid, out var lm))
                        return new SentaiInput { M = lm, B = 0 };
                    break;
            }
            return null;
        }

        bool LabServerHold(double dt) => NetHold();
        void OnLabReport(int pid, SentaiLabRepMsg m) => NetReport(pid, m);

        /// <summary>labs.gd:203-210 on_end.</summary>
        void LabOnEnd(List<int> winners)
        {
            if (!Lab.StartsWith("sentai_", StringComparison.Ordinal))
                return;
            LabM["winner"] = winners.Count > 0 && S.Its.Contains(winners[0]) ? "kaiju" : "squad";
            LabM["ended_at"] = GdMath.Snapped(S.Now, 1.0);
            LabM["city"] = GdMath.Snapped(S.Flat / Math.Max(S.CityTotal, 1.0), 0.01);
            if (S.K.Count > 0)
                LabM["mood"] = GdMath.Snapped(S.K[Kp()].Mood, 0.01);
        }

        /// <summary>labs.gd:215-301 tick (the parts with no Core hooks).</summary>
        void LabTick(double dt)
        {
            if (!Lab.StartsWith("sentai_", StringComparison.Ordinal))
                return;
            _labT += dt;
            foreach (var kv in S.K)
            {
                int ph = SR.KPhase(kv.Value);
                int last = -1;
                foreach (var e in _phases)
                    if (e.Pid == kv.Key) last = e.Ph;
                if (ph != last)
                    _phases.Add((kv.Key, ph, GdMath.Snapped(S.Now, 1.0), (int)Math.Round(100.0 * S.Flat / Math.Max(S.CityTotal, 1.0))));
                if ((kv.Value.St == 0 || kv.Value.St == 2) && !LabM.ContainsKey("hp" + ph))
                    LabM["hp" + ph] = (int)Math.Round(kv.Value.HpMax);
            }
            if (LabDone)
                return;
            switch (Lab)
            {
                case "sentai_city": LabCity(); break;
                case "sentai_foot": LabFoot(); break;
                case "sentai_hits": LabHits(); break;
                case "sentai_grow": LabGrow(); break;
                case "sentai_combine": LabCombine(); break;
                case "sentai_robot":
                    if (S.SQ[0].St == 2) LabRobot(dt);
                    if (_labT > 60.0) Finish(false, "robot never ready");
                    break;
                case "sentai_final": LabFinal(); break;
                case "sentai_super": LabSuper(); break;
                case "sentai_finish": LabFinish(); break;
                case "sentai_mech": LabMech(); break;
                case "sentai_face": LabFace(); break;
                case "sentai_net": NetTick(); break;
            }
            if (Lab == "sentai_scale")
            {
                LabM["kaiju"] = S.K.Count;
                LabM["squads"] = S.SQ.Count;
                int robots = 0;
                foreach (var sq in S.SQ)
                    if (sq.St == 2) robots++;
                LabM["robots_max"] = Math.Max(LabM.TryGetValue("robots_max", out var rm) ? Convert.ToInt32(rm) : 0, robots);
                if (Convert.ToInt32(LabM["robots_max"]) >= 2 || _labT > 90.0)
                    Finish(S.K.Count == 2 && S.SQ.Count == 2 && Convert.ToInt32(LabM["robots_max"]) >= 2, "expected 2 kaiju, 2 squads, 2 robots");
            }
        }

        // ------------------------------------------------------------ labs.gd:248-466 the labs

        void LabCity()
        {
            int kp = Kp();
            LabM["flat"] = S.FlatList.Count;
            LabM["share"] = GdMath.Snapped(CityShare, 0.01);
            if (_labT > 25.0 && !LabM.ContainsKey("forced"))
            {
                LabM["forced"] = true;
                LabM["flat_by_kaiju_25s"] = S.FlatList.Count;
                LabM["share_by_kaiju_25s"] = GdMath.Snapped(CityShare, 0.001);
                for (int i = 0; i < S.City.Count; i++)
                    if (S.City[i].Up && S.Flat / S.CityTotal < SR.CityTarget - 0.01)
                        SR.Flatten(S, i, kp);
            }
            if (S.Phase == "play" && S.Ending > 0.0)
            {
                LabM["kaiju_won"] = S.EndIds.SequenceEqual(SR.ItIds(S));
                bool bodyOk = true;
                foreach (int i in S.FlatList)
                    if (i < City.Count && City[i].Body.enabled && Applied(i)) bodyOk = false;
                LabM["colliders_off"] = bodyOk;
                Finish(LabInt("flat_by_kaiju_25s") >= 3 && LabB("kaiju_won") && bodyOk, "kaiju flattened <3 buildings in 25 s, or no kaiju win");
            }
            else if (_labT > 60.0)
                Finish(false, "no end");
        }

        /// <summary>(a building flattened this very tick has its Show call still queued: ApplyOut runs it.)</summary>
        bool Applied(int i)
        {
            foreach (var c in S.Calls)
                if (c.Kind == SentaiCallKind.Show && c.I == i) return false;
            return true;
        }

        void LabFoot()
        {
            int kp = Kp();
            if (kp != 0)
            {
                var k = S.K[kp];
                LabM["kaiju_hp"] = GdMath.Snapped(k.Hp, 0.1);
                if (k.St == 1)
                {
                    LabM["grew_by_hp"] = k.ByHp;
                    double poses = 0;
                    foreach (var v in S.Poses.Values()) poses += v;
                    LabM["poses"] = (int)poses;
                    Finish(k.ByHp && poses >= 2 && LabInt("launches") >= 1 && LabInt("specials") >= 1, "kaiju didn't fall to the heroes, or no poses / launchers / specials");
                }
            }
            if (_labT > 120.0)
                Finish(false, "heroes never beat the kaiju in 120 s");
        }

        void LabHits()
        {
            int kp = Kp();
            if (kp != 0)
            {
                S.K[kp].Hp = Math.Max(S.K[kp].Hp, 30.0);
                S.K[kp].Grow = 0.0;
            }
            if (_labT > 20.0 && LabInt("fx_spark") == 0 && !LabM.ContainsKey("forced_fling") && kp != 0 && SR.Pl(S, kp) is SentaiBody kb)
            {
                var h = SR.NearestSmallHero(S, kb.Pos);
                if (h != null)
                {
                    LabM["forced_fling"] = true;
                    S.HR[h.Pid].Inv = 0.0;
                    S.HR[h.Pid].RollT = 0.0;
                    SR.Fling(S, h, h.Pos - kb.Pos, 10.0, kp, 0.8);
                }
            }
            if (_labT < 30.0)
                return;
            var v = View;
            LabM["hitstops"] = v != null ? v.NHitstop : -1;
            LabM["impact_frames"] = v != null ? v.NImpact : -1;
            LabM["cards"] = v != null ? v.NCards : -1;
            var need = new (string K, int N)[] { ("fx_hit", 25), ("fx_launch", 1), ("juggles", 1), ("specials", 2), ("fx_card", 2), ("fx_spark", 1) };
            var bad = new List<string>();
            foreach (var (k, n) in need)
                if (LabInt(k) < n) bad.Add(GdFormat.F("%s %d < %d", k, (long)LabInt(k), (long)n));
            if (v != null && (v.NHitstop < 10 || v.NImpact < 1 || v.NCards < 1))
                bad.Add(GdFormat.F("host screen: hit-stops %d, impact frames %d, cards %d", (long)v.NHitstop, (long)v.NImpact, (long)v.NCards));
            if (bad.Count > 0)
                LabM["bad"] = "[" + string.Join(", ", bad) + "]";
            Finish(bad.Count == 0, "hit-stop / launcher / special events missing (see bad)");
        }

        void LabGrow()
        {
            int kp = Kp();
            if (kp == 0)
                return;
            var k = S.K[kp];
            LabM["grow"] = GdMath.Snapped(k.Grow, 0.01);
            if (k.St == 2 && !LabM.ContainsKey("giant_at"))
            {
                LabM["giant_at"] = GdMath.Snapped(S.Now, 0.1);
                var body = SR.Pl(S, kp);
                bool parked = body != null && body.Freeze && body.Pos.Y > SR.GiantY - 0.5;
                LabM["parked"] = parked;
                Finish(S.Now < SR.GrowTime + SR.GrowAnim + 1.0 && parked && k.Form == 1, "too slow, not form 1, or the body isn't parked in the giant");
            }
            if (_labT > 130.0)
                Finish(false, "never grew");
        }

        void LabCombine()
        {
            var s = S.SQ[0];
            if (!LabM.ContainsKey("combined_at") && s.St == 0 && s.Open == 1 && !LabM.ContainsKey("open_at"))
                LabM["open_at"] = GdMath.Snapped(S.Now, 0.1);
            if (LabM.ContainsKey("combined_at") && s.St == 2)
            {
                bool parked = true;
                foreach (var kv in s.Slots)
                    if (SR.Pl(S, kv.Value) is SentaiBody p && !p.Freeze) parked = false;
                LabM["pilots_parked"] = parked;
                bool early = LabD("combined_at") - LabD("open_at") < 3.0;
                Finish(parked && !early && !LabB("combined_forced") && CapSeen("GATTAI!!"), "combined during the out-of-sync phase, forced, or pilots not parked");
            }
            if (_labT > 60.0)
                Finish(false, "never combined");
        }

        double _rsT = -1.0;
        Vec3 _rsP0;

        /// <summary>labs.gd:350-380 _robot: both legs the same way (walks), then opposite (trips); then the kaiju stands in
        /// front of it for the arms.</summary>
        void LabRobot(double dt)
        {
            var s = S.SQ[0];
            if (_rsT < 0.0)
            {
                _rsT = 0.0;
                _rsP0 = s.Pos;
            }
            _rsT += dt;
            double rt = _rsT;
            int kp = Kp();
            S.K[kp].Hp = Math.Max(S.K[kp].Hp, 20.0);
            int ll = SR.PilotOf(S, s, "leg_l"), lr = SR.PilotOf(S, s, "leg_r");
            var c = -_rsP0;
            var away = new Vec2(c.X, c.Z).Length() > 3.0f ? Vec2.Normalize(new Vec2(c.X, c.Z)) : new Vec2(1, 0);
            _legIn.Clear();
            if (rt < 3.0)
            {
                if (ll != 0) _legIn[ll] = away;
                if (lr != 0) _legIn[lr] = away;
            }
            else if (rt < 3.1)
                LabM["walked_m"] = GdMath.Snapped((s.Pos - _rsP0).Length(), 0.1);
            else if (rt < 6.0)
            {
                if (ll != 0) _legIn[ll] = away;
                if (lr != 0) _legIn[lr] = -away;
                LabM["tripped"] = ((S.Trips.Count > 0 || s.Stag > 0.0) ? 1 : 0) | LabInt("tripped");
            }
            else if (rt < 16.0)
                S.K[kp].Pos = s.Pos + new Vec3((float)-Math.Sin(s.Yaw), 0, (float)-Math.Cos(s.Yaw)) * 6.0f;
            else
                Finish(LabD("walked_m") > 6.0 && LabInt("tripped") == 1 && LabInt("arm_hits") >= 3, "legs didn't walk, didn't trip, or arms didn't land");
        }

        void LabFinal()
        {
            int kp = Kp();
            if (kp == 0)
                return;
            var k = S.K[kp];
            if (S.SQ[0].St == 2 && k.St == 2 && k.Form == 1 && !LabM.ContainsKey("_knocked"))
            {
                LabM["_knocked"] = true;
                k.Hp = 0.0;
            }
            if (k.St == 3 && k.Form == 1)
                LabM["knelt_in_phase2"] = true;
            if (k.St == 5)
                LabM["rising"] = true;
            if (k.Form == 2 && k.St == 2)
            {
                LabM["final_hp"] = GdMath.Snapped(k.Hp, 1.0);
                var body = SR.Pl(S, kp);
                LabM["parked_high"] = body != null && body.Pos.Y > SR.FinalY - 0.5;
                if (View != null && View.KaijuLookForm(kp) >= 0)
                    LabM["model_final"] = View.KaijuLookForm(kp) == 2;
                if (LabInt("sweeps") >= 1 || _labT > 70.0)
                    Finish(LabB("rising") && !LabM.ContainsKey("knelt_in_phase2") && CapSeen("FINAL FORM!!") && LabB("parked_high")
                        && LabInt("sweeps") >= 1 && (!LabM.ContainsKey("model_final") || LabB("model_final")), "no fall-and-rise, knelt in phase 2, no final model, or no breath beam");
            }
            if (_labT > 80.0)
                Finish(false, "never reached the final form");
        }

        void LabSuper()
        {
            int kp = Kp();
            if (kp == 0)
                return;
            var k = S.K[kp];
            var s = S.SQ[0];
            if (s.St == 2 && k.St == 2 && k.Form == 1)
            {
                if (s.Sup || s.SupT > 0.0)
                    LabM["super_too_early"] = true;
                if (S.Now - LabD("combined_at") > 4.0 && !LabM.ContainsKey("_knocked"))
                {
                    LabM["_knocked"] = true;
                    k.Hp = 0.0;
                }
            }
            if (k.Form == 2 && !LabM.ContainsKey("final_at"))
                LabM["final_at"] = GdMath.Snapped(S.Now, 0.1);
            if (LabM.ContainsKey("super_at"))
            {
                bool shown = true;
                var rn = View?.RobotNode(0);
                if (rn != null)
                    shown = rn.Find("Body/Torso/Super") is UnityEngine.Transform sp && sp.gameObject.activeInHierarchy;
                LabM["super_drawn"] = shown;
                LabM["robot_hp"] = GdMath.Snapped(s.Hp, 1.0);
                Finish(!LabM.ContainsKey("super_too_early") && CapSeen("SUPER GATTAI!!") && s.Hp >= SR.RobotHp - 0.1 && shown
                    && SndSeen("st_vo_super_gattai") && SndSeen("st_vo_super_kansei"), "docked too early, no caption / voice, or the cannon isn't drawn");
            }
            if (_labT > 80.0)
                Finish(false, "no SUPER GATTAI");
        }

        void LabFinish()
        {
            int kp = Kp();
            if (kp == 0)
                return;
            var k = S.K[kp];
            var s = S.SQ[0];
            if (s.St == 2 && k.St == 2 && !s.Sup && k.Form == 1 && !LabM.ContainsKey("_k1"))
            {
                LabM["_k1"] = true;
                k.Hp = 0.0;
            }
            if (s.St == 2 && k.St == 2 && s.Sup && k.Form == 2 && !LabM.ContainsKey("_k2"))
            {
                LabM["_k2"] = true;
                k.Hp = 3.0;
            }
            if (LabM.ContainsKey("finisher_at") && !LabM.ContainsKey("super_at"))
                LabM["finisher_before_super"] = true;
            if (S.Ending > 0.0 && !LabM.ContainsKey("squad_won"))
            {
                LabM["squad_won"] = S.EndIds.SequenceEqual(SR.CrowdIds(S));
                LabM["boom_after"] = GdMath.Snapped(S.Now - LabD("finisher_at"), 0.1);
            }
            if (LabM.ContainsKey("squad_won"))
            {
                var v = View;
                Finish(LabB("squad_won") && LabM.ContainsKey("finisher_at") && !LabM.ContainsKey("finisher_before_super") && CapSeen("FINAL ATTACK!!")
                    && LabD("boom_after") >= SR.FinishAnim - 0.1 && SndSeen("st_vo_final") && (v == null || v.NImpact > 0),
                    "no finisher, finisher before SUPER GATTAI, no squad win, or the boom came before the voice line");
            }
            if (_labT > 120.0)
                Finish(false, "no finish");
        }

        /// <summary>labs.gd:242-246 server_after: sentai_match's report once the match is done.</summary>
        void LabServerAfter(double dt)
        {
            if (Lab == "sentai_match" && Phase == RoundPhase.Done && !LabDone)
                MatchDone();
        }

        List<string> PhaseList()
        {
            var o = new List<string>();
            foreach (var e in _phases) o.Add(GdFormat.F("%d@%ds/%d%%", (long)e.Ph, (long)e.At, (long)e.City));
            return o;
        }

        static List<string> SndMissing(IEnumerable<string> want, GdDict<string, int> got)
        {
            var miss = new List<string>();
            foreach (var e in want)
            {
                bool ok = false;
                foreach (var kv in got)
                    if (kv.Value > 0 && (kv.Key == e || (e.EndsWith("*", StringComparison.Ordinal) && kv.Key.StartsWith(e.TrimEnd('*'), StringComparison.Ordinal))))
                        ok = true;
                if (!ok) miss.Add(e);
            }
            return miss;
        }

        /// <summary>labs.gd:589-610 _match_done.</summary>
        void MatchDone()
        {
            LabM["players"] = Game.PlayersByPeer.Count;
            LabM["phases"] = "[" + string.Join(", ", PhaseList()) + "]";
            bool orderOk = true;
            int top = 0;
            var last = new Dictionary<int, int>();
            foreach (var e in _phases)
            {
                if (e.Ph < (last.TryGetValue(e.Pid, out var l) ? l : 0))
                    orderOk = false;
                last[e.Pid] = e.Ph;
                top = Math.Max(top, e.Ph);
            }
            LabM["phase_order_ok"] = orderOk;
            LabM["top_phase"] = top;
            var want = new List<string>(SndMatch);
            if (top >= 3)
                want.AddRange(SndPhase3);
            var missing = SndMissing(want, SndN);
            LabM["snd_n"] = SndN.Count;
            if (missing.Count > 0)
                LabM["snd_missing"] = "[" + string.Join(", ", missing) + "]";
            Finish(orderOk && top >= 2 && LabM.ContainsKey("winner") && Convert.ToInt32(LabM["players"]) == SR.FillTo && missing.Count == 0,
                "expected phases in order reaching at least the giant battle, a winner, 6 players, and every key sound");
        }

        /// <summary>labs.gd:613-620 finish.</summary>
        void Finish(bool ok, string why)
        {
            if (LabDone)
                return;
            LabDone = true;
            if (!ok)
                LabM["FAIL"] = why;
            if (Lab != "sentai_match")
                LabM["phases"] = "[" + string.Join(", ", PhaseList()) + "]";
            LabM["result"] = ok ? "ok" : "FAIL";
        }
    }
}

// The Sentai rules state in the shapes tools/port_export/sentai_rules.gd dumps it (kd / hd / sd / bd / state / drain).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Sentai;

namespace SmuckoDome.Core.Tests.Modes.Sentai
{
    public static class SentaiDump
    {
        public static float[] V(Vector3 v) => new[] { v.X, v.Y, v.Z };
        public static float[] V(Vector2 v) => new[] { v.X, v.Y };
        public static object? V(Vector3? v) => v.HasValue ? V(v.Value) : null;
        public static float[] C(Rgba c) => new[] { c.R, c.G, c.B, c.A };

        public static List<object[]> Pairs<TK, TV>(GdDict<TK, TV> d) where TK : notnull
            => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        public static object[] KD(int pid, SentaiKaiju k) => new object[] { pid, k.St, k.T, k.Hp, k.HpMax, k.Form, k.Grow, V(k.Pos), k.Yaw,
            k.Cd.ToArray(), k.Sq, k.Nm, k.N, k.Sw, k.Br, k.Sl, k.ByHp, k.Fin, k.Wind, k.WindT, k.WindLen, k.BeamT, k.BeamA, k.BeamN,
            k.Air, k.Jn, k.LaunchCd, k.Mood, k.Pt, k.Wade, k.BMode, k.BModeT };

        public static object[] HD(int pid, SentaiHero h) => new object[] { pid, h.Sq, h.Ci, h.PoseCd, h.PoseT, h.Cd, h.Sp, h.SpMax, h.Chain,
            h.ChainT, h.ComboT, h.HitT, h.SpT, h.Hold, h.Mv, h.MvN, h.Inv, h.RollT, h.RollCd, V(h.RollD), h.DiveT, h.BlastCd, h.KoT,
            h.Flung, h.FaceT, h.HeavyCd, h.OwT, h.PosedAt ?? -99.0, h.Called };

        public static object[] SD(SentaiSquad s) => new object[] { s.Ids.ToList(), s.St, s.T, s.Hp, V(s.Pos), s.Yaw, s.Yoff, s.Lean,
            Pairs(s.Slots), Pairs(s.Pc), Pairs(s.Block), Pairs(s.Cd), Pairs(s.Press), s.Open, s.OpenT, s.Ccd, s.Trip, s.Stag,
            Pairs(s.LastArm), Pairs(s.Aw), Pairs(s.Act), s.Walk, s.DownT, s.Forced, s.Sup, s.SupT, s.BurstT, s.TeamT, s.TeamPose,
            V(s.Vel), s.Yv, Pairs(s.BlkT), s.Gauge, s.BustT, s.BustHit, s.ParryT, s.BustBy, s.FinTarget };

        public static object[] BD(SentaiBody p) => new object[] { p.Pid, V(p.Pos), V(p.Vel), V(p.LastV), V(p.AngVel), p.Knocked, p.Freeze,
            p.ButtonMask, p.FaceAim, p.GrabImmune, p.Frozen, V(p.Facing), p.SnapYaw, V(p.AimFlat) };

        public static object State(SentaiState s)
        {
            var hp = new List<int>();
            var down = new List<int>();
            var crush = new List<object[]>();
            for (int i = 0; i < s.City.Count; i++)
            {
                hp.Add(s.City[i].Hp);
                if (!s.City[i].Up)
                    down.Add(i);
                if (s.City[i].CrushT.HasValue)
                    crush.Add(new object[] { i, s.City[i].CrushT!.Value });
            }
            return new Dictionary<string, object?>
            {
                ["k"] = s.K.Select(kv => KD(kv.Key, kv.Value)).ToList(),
                ["h"] = s.HR.Select(kv => HD(kv.Key, kv.Value)).ToList(),
                ["s"] = s.SQ.Select(SD).ToList(),
                ["b"] = s.Bodies.Select(kv => BD(kv.Value)).ToList(),
                ["now"] = s.Now,
                ["flat"] = s.Flat,
                ["flat_list"] = s.FlatList.ToList(),
                ["send_t"] = s.SendT,
                ["ending"] = s.Ending,
                ["end_ids"] = s.EndIds.ToList(),
                ["burn_t"] = s.BurnT,
                ["burning"] = s.Burning,
                ["pend"] = s.Pend.Select(e => new object[] { e.T, e.Id, e.What }).ToList(),
                ["later"] = s.Later.Select(e => new object?[] { e.T, e.Ev, V(e.At), e.Size, e.Pitch }).ToList(),
                ["prev"] = Pairs(s.Prev),
                ["stats"] = new[] { s.Dealt, s.Poses, s.Collateral, s.Smashed, s.Trips, s.Finishers, s.Combos, s.Specials, s.Flung }
                    .Select(d => Pairs(d)).ToList(),
                ["hp"] = hp,
                ["down"] = down,
                ["crush"] = crush,
                ["routes"] = s.Routes.Select(kv => new object[] { kv.Key, kv.Value.T, V(kv.Value.At) }).ToList(),
                ["its"] = s.Its.ToList(),
                ["phase"] = s.Phase,
                ["repicks"] = s.Repicks,
                ["kept"] = s.Kept,
                ["picked_from"] = s.PickedFrom.ToList(),
                ["it_turns"] = Pairs(s.ItTurns),
            };
        }

        /// <summary>The state message as _x_j writes the _c_st dict: [[key, value], ...] (the hero dict too).</summary>
        public static object Msg(SentaiStateMsg d) => new List<object?[]>
        {
            new object?[] { "k", d.K.Select(k => new object[] { k.Pid, k.St, k.HpShare, k.Grow, k.Yaw, k.Sw, k.Br, k.Name, k.Sl, k.T, k.Nm,
                k.Form, k.Wind, k.WindP, k.BeamA, k.Air, k.Phase, k.Sq }).ToList() },
            new object?[] { "s", d.S.Select(s => new object[] { s.St, s.HpShare, V(s.Pos), s.Face, s.Lean, s.Slots.ToList(), s.Pcs.ToList(),
                s.Blk.ToList(), s.Open, s.Pips.Select(p => new object[] { p.Pid, p.Color, p.In }).ToList(), s.T, s.Walk, s.Sup, s.SupP,
                s.Gauge, s.BustT, s.SinceParry, s.Fwd }).ToList() },
            new object?[] { "h", d.H.Select(kv => new object[] { kv.Key, new object[] { kv.Value.Sq, kv.Value.Ci, kv.Value.Armed, kv.Value.Max,
                kv.Value.Mv, kv.Value.MvN, kv.Value.Charge, kv.Value.Inv } }).ToList() },
            new object?[] { "ct", d.Ct },
            new object?[] { "tg", d.Tg },
            new object?[] { "rt", d.Rt },
            new object?[] { "bt", d.Bt },
            new object?[] { "ph", d.Ph },
            new object?[] { "bn", d.Bn },
        };

        /// <summary>The calls as the exporter's drain() lists them: the rules' own log in order, then game.announce.</summary>
        public static List<object?> Calls(SentaiState s)
        {
            var calls = new List<object?>();
            var said = new List<object?>();
            foreach (var c in s.Calls)
            {
                switch (c.Kind)
                {
                    case SentaiCallKind.Cap: calls.Add(new object[] { "all", "_c_cap", new object[] { c.Text, c.Sub, C(c.Color), c.Vo } }); break;
                    case SentaiCallKind.Snd: calls.Add(new object[] { "all", "_c_snd", new object[] { c.Text, V(c.A), c.Size, c.Pitch, c.Flag } }); break;
                    case SentaiCallKind.Fx: calls.Add(new object[] { "all", "_c_fx", new object[] { c.Text, V(c.A), V(c.B), C(c.Color), c.Size, c.Sub } }); break;
                    case SentaiCallKind.FlatAll: calls.Add(new object[] { "all", "_c_flat_all", new object[] { c.Ids!.ToList() } }); break;
                    case SentaiCallKind.St: calls.Add(new object[] { "all", "_c_st", new object[] { Msg(c.State!) } }); break;
                    case SentaiCallKind.Show: calls.Add(new object[] { "show", c.I, c.Flag, c.Anim }); break;
                    case SentaiCallKind.Knock: calls.Add(new object[] { "knock", c.Pid, c.T }); break;
                    case SentaiCallKind.Respawn: calls.Add(new object[] { "respawn", c.Pid, V(c.A) }); break;
                    case SentaiCallKind.End: calls.Add(new object[] { "end", c.Ids!.ToList() }); break;
                    case SentaiCallKind.Left: calls.Add(new object[] { "left", c.Pid }); break;
                    case SentaiCallKind.PickIts: calls.Add(new object[] { "pick_its", c.Ids!.ToList() }); break;
                    case SentaiCallKind.Say: said.Add(new object[] { "say", c.Text, c.Flag }); break;
                }
            }
            calls.AddRange(said);
            s.Calls.Clear();
            return calls;
        }
    }
}

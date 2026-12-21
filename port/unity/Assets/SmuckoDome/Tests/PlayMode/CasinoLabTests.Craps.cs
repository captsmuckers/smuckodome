using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using UnityEngine.TestTools;
using CrapsTable = SmuckoDome.App.Lobby.CrapsTable;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Backyard craps (P4-CAS-29): casino_dice (casino_lab.gd:957-1078) and casino_fair_dice (fair_lab.gd:269-307).</summary>
    public partial class CasinoLabTests
    {
        const int DiceN = 60;   // (Godot throws 300; the shape is the same: real PhysX dice, every throw resolved)

        /// <summary>casino_dice: the maths, cocked faces, PASS and DON'T PASS by buttons, then DiceN real throws from Dale's
        /// tray: every one resolves (a roll, NO ROLL or off the table) within 6.5 s, most of them are rolls; a die set down by
        /// hand never counts; a die cocked against the wall is NO ROLL. Godot (300 throws): roll 281, no_roll 9, off 8,
        /// max_resolve_s 3.53.</summary>
        [UnityTest]
        public IEnumerator Dice() => Run("casino_dice", 600, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var C = c.Craps;
            var m = lab.M;
            if (lab.At(0.3))
            {
                var seq = new (int P, int T, string R)[] { (0, 7, "win"), (0, 4, ""), (4, 6, ""), (4, 4, "win"), (0, 9, ""), (9, 7, "lose"), (0, 12, "lose"), (0, 2, "lose"), (0, 11, "win"), (0, 3, "lose") };
                bool maths = true;
                foreach (var s in seq)
                    maths = maths && CrapsRules.Decide(s.P, s.T).Pass == s.R;
                m["maths"] = maths && CrapsRules.Decide(0, 12).Dont == "push" && CrapsRules.Decide(9, 7).Dont == "win" && CrapsRules.Decide(0, 4).Point == 4;
                m["cocked_basis"] = Face(Quat.CreateFromAxisAngle(Vec3.UnitX, 40f * MathF.PI / 180f)) == 0 && Face(Quat.CreateFromAxisAngle(Vec3.UnitX, 10f * MathF.PI / 180f)) == 1
                    && Face(Quat.CreateFromAxisAngle(Vec3.UnitX, MathF.PI)) == 6 && (Face(Quat.CreateFromAxisAngle(-Vec3.UnitZ, MathF.PI / 2)) is int f && (f == 2 || f == 5));
                c.WalletOf(1)!.Chips = 1000;
                C.LabSeed(777);
                y.Respawn(me, CrapsTable.ConSpot(0) + new Vec3(0, 1.0f, 0));
                m["_n"] = 0;
                m["_st"] = "grab";
                m["_t"] = 0.0;
                m["_max"] = 0.0;
                m["_bad"] = 0;
                m["_res"] = new GdDict<string, object?> { ["roll"] = 0L, ["no_roll"] = 0L, ["off"] = 0L };
                return;
            }
            if (lab.At(0.6))
            {
                Bpt(c, 1, "craps", "c0.kC");
                Bpt(c, 1, "craps", "c0.k2");
                Bpt(c, 1, "craps", "c0.k5");
                m["pass_bet"] = Bpt(c, 1, "craps", "c0.pass");
                m["dont_bet"] = Bpt(c, 1, "craps", "c0.dont");
                return;
            }
            if (lab.T < 1.0 || m.ContainsKey("throws"))
                return;
            C.T.Shooter = 0;
            var ds = new List<IEntity>(C.HouseProps());
            if (ds.Count < 2)
                return;
            int n = (int)m["_n"]!;
            double t = (double)m["_t"]! + 1.0 / 60.0;
            m["_t"] = t;
            var res = (GdDict<string, object?>)m["_res"]!;
            switch ((string)m["_st"]!)
            {
                case "grab":
                    if (C.Flying != null)
                        return;
                    if (n == 5)
                    {
                        m["_placed0"] = C.Placed;
                        y.Respawn(me, L.At(new Vec3(5.5f, 1.0f, 2.4f)));
                        m["_st"] = "pre_place";
                        m["_t"] = 0.0;
                        return;
                    }
                    if (n == 9)
                    {
                        m["_st"] = "cock";
                        m["_t"] = 0.0;
                        return;
                    }
                    if (Vec3.Distance(me.Position, CrapsTable.ConSpot(0)) > 0.8f)
                        y.Respawn(me, CrapsTable.ConSpot(0) + new Vec3(0, 1.0f, 0));
                    m["_before"] = new[] { C.T.Rolls, C.NoRolls, C.Off };
                    string r = Bpt(c, 1, "craps", "c0.roll");
                    if (r != "")
                        m["roll_refused"] = r;
                    m["_st"] = "fly";
                    m["_t"] = 0.0;
                    break;
                case "fly":
                    if (C.Flying == null && t > 0.05)
                    {
                        var b = (int[])m["_before"]!;
                        string kind = C.T.Rolls > b[0] ? "roll" : (C.Off > b[2] ? "off" : (C.NoRolls > b[1] ? "no_roll" : "none"));
                        if (kind == "none")
                            m["_bad"] = (int)m["_bad"]! + 1;
                        else
                            res[kind] = (long)res[kind]! + 1;
                        m["_max"] = Math.Max((double)m["_max"]!, t);
                        Next(lab, C, ds);
                    }
                    else if (t > 8.0)
                    {
                        m["_bad"] = (int)m["_bad"]! + 1;
                        C.Flying = null;
                        Next(lab, C, ds);
                    }
                    break;
                case "pre_place":
                    if (t > 0.4)
                    {
                        ds[0].Teleport(me.Position + new Vec3(0.9f, 0.2f, 0));
                        m["_grabbed"] = me.Grab(ds[0]);   // (a lab hand: fair play keeps real hands off the dice)
                        m["_st"] = "place";
                        m["_t"] = 0.0;
                    }
                    break;
                case "place":
                    if (t > 0.4)
                    {
                        me.Release();   // set down, no throw
                        m["_st"] = "placed";
                        m["_t"] = 0.0;
                    }
                    break;
                case "placed":
                    if (t > 0.5)
                    {
                        m["placed_never_counts"] = C.Flying == null && C.Placed > (int)m["_placed0"]!;
                        Next(lab, C, ds);
                    }
                    break;
                case "cock":
                {
                    ds[0].Freeze = true;
                    ds[0].Teleport(L.At(new Vec3(CasinoRoom.Pit.X + 2.5f, 0.25f, CasinoRoom.Pit.Z)));
                    ds[0].Rotation = Quat.CreateFromAxisAngle(Vec3.UnitX, 40f * MathF.PI / 180f);
                    ds[1].Teleport(L.At(new Vec3(CasinoRoom.Pit.X + 2.0f, 0.2f, CasinoRoom.Pit.Z + 0.6f)));
                    ds[1].Rotation = Quat.Identity;
                    foreach (var dd in ds)
                    {
                        dd.Velocity = Vec3.Zero;
                        dd.AngularVelocity = Vec3.Zero;
                    }
                    int before = C.CockedN;
                    C.Flying = new CrapsTable.Roll { By = 1, T = 2.0, Speed = 8.0, Rot = new[] { 20.0, 20.0 }, Wall = true, Still = 1.0, Shooter = true };
                    C.LabTrack(1.0 / 60.0);
                    m["cocked_reroll"] = C.CockedN == before + 1 && C.Flying == null;
                    ds[0].Freeze = false;
                    Next(lab, C, ds);
                    break;
                }
            }
            if ((int)m["_n"]! >= DiceN)
            {
                m["throws"] = (long)(int)m["_n"]!;
                m["results"] = res;
                m["unresolved"] = (long)(int)m["_bad"]!;
                m["max_resolve_s"] = (double)m["_max"]!;
                var tot = new GdDict<string, object?>();
                foreach (var kv in C.T.Totals)
                    tot[kv.Key.ToString()] = (long)kv.Value;
                m["totals"] = tot;
                m["wild"] = (long)C.WildN;
                m["bets_settled"] = c.HeldOn("craps", 1) == 0 || C.T.Point != 0;
                lab.Ok = (bool)m["maths"]! && (bool)m["cocked_basis"]! && (string)m["pass_bet"]! == "" && (string)m["dont_bet"]! == "" && (int)m["_bad"]! == 0
                    && (double)m["_max"]! <= 6.5 && (long)res["roll"]! > DiceN * 0.5 && m.ContainsKey("placed_never_counts") && (bool)m["placed_never_counts"]!
                    && m.ContainsKey("cocked_reroll") && (bool)m["cocked_reroll"]! && !m.ContainsKey("roll_refused");
                lab.Done = true;
            }
        }, "300 throws: results {no_roll 9, off 8, roll 281}, unresolved 0, max_resolve_s 3.53, placed_never_counts, cocked_reroll, maths, cocked_basis, pass_bet \"\", dont_bet \"\", wild 8, ok", prebuilt: true);

        static int Face(Quat q) => CrapsRules.UpFace(Vec3.Transform(Vec3.UnitX, q), Vec3.Transform(Vec3.UnitY, q), Vec3.Transform(Vec3.UnitZ, q));

        static void Next(Lab lab, CrapsTable C, List<IEntity> ds)
        {
            lab.M["_n"] = (int)lab.M["_n"]! + 1;
            lab.M["_st"] = "grab";
            lab.M["_t"] = 0.0;
            C.LabHome();
        }

        /// <summary>casino_fair_dice: the dice are touch_only -1; thrown, a bot's slap doesn't change them and no grab picks
        /// them; they're apart from players and loose props, not from each other.</summary>
        [UnityTest]
        public IEnumerator FairDice() => Run("casino_fair_dice", 4, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var C = c.Craps;
            var m = lab.M;
            if (lab.At(0.3))
            {
                m["dice_in"] = new List<IEntity>(C.HouseProps()).Count == 2;
                y.Respawn(me, CrapsTable.ConSpot(0) + new Vec3(0, 1.0f, 0));
                C.ThrowDice(1);
            }
            else if (lab.At(0.42))
            {
                var ds = new List<IEntity>(C.HouseProps());
                var d0 = ds[0];
                m["dice_touch_only"] = new List<object?> { GdVar.Int(ds[0].Meta.Get("touch_only", 0L)), GdVar.Int(ds[1].Meta.Get("touch_only", 0L)) };
                var fl = d0.Velocity;
                fl.Y = 0;
                var bot = Dummy(gs, 961, d0.Position - Vec3.Normalize(fl) * 0.7f + new Vec3(0, 0.2f, 0))!;
                var mug = c.SpawnProp(d0.Position + new Vec3(0, 0.8f, 0), new GdDict<string, object?> { ["name"] = "lab mug", ["size"] = 0.3, ["mass"] = 4.0 });
                m["_bot"] = bot;
                m["_mug"] = mug;
                var v0 = d0.Velocity;
                SlapAt(bot, d0.Position);
                m["slap_dv"] = Math.Round((double)(d0.Velocity - v0).Length(), 2);
                bot.Scripted = true;
                var cand = bot.LabGrabCandidate();
                m["grab_picks_die"] = cand == ds[0] || cand == ds[1];
                bot.Scripted = false;
            }
            else if (lab.At(0.6))
            {
                var ds = new List<IEntity>(C.HouseProps());
                var bot = (PlayerBody)m["_bot"]!;
                var mug = (EntityBase)m["_mug"]!;
                m["apart_bot"] = CasinoFair.Apart((EntityBase)ds[0], bot) && CasinoFair.Apart((EntityBase)ds[1], bot);
                m["apart_mug"] = CasinoFair.Apart((EntityBase)ds[0], mug);
                m["apart_me"] = CasinoFair.Apart((EntityBase)ds[0], me);
                m["dice_together"] = CasinoFair.Apart((EntityBase)ds[0], (EntityBase)ds[1]);
                var to = (List<object?>)m["dice_touch_only"]!;
                lab.Ok = (bool)m["dice_in"]! && (long)to[0]! == -1 && (long)to[1]! == -1 && (double)m["slap_dv"]! < 0.05 && !(bool)m["grab_picks_die"]!
                    && (bool)m["apart_bot"]! && (bool)m["apart_mug"]! && (bool)m["apart_me"]! && !(bool)m["dice_together"]!;
                lab.Done = true;
            }
        }, "apart_bot, apart_me, apart_mug, dice_together false, dice_touch_only [-1,-1], grab_picks_die false, slap_dv 0, ok", prebuilt: true);
    }
}

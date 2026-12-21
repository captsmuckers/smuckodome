using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>THE LOUNGE (P4-CAS-40): casino_lounge (lounge_lab.gd:112-388, the cigar step waits for CAS-39's humidor) and
    /// casino_bar's stool half (the mug reaches a west stool and a return stool).</summary>
    public partial class CasinoLabTests
    {
        /// <summary>A step list like lounge_lab.gd's: each step runs every tick until it returns true.</summary>
        sealed class Steps
        {
            public int I, Ph;
            public double T0;
            public void Next(Lab lab) { Ph++; T0 = lab.T; }
            public double Since(Lab lab) => lab.T - T0;
            public void Done(Lab lab) { I++; Ph = 0; T0 = lab.T; }
        }

        static void Press(GameSession gs, PlayerBody me, Buttons b) =>
            gs.Inputs[1] = new InputFrame { Held = b, Aim = me.Aim, CamOrigin = GdVec.Inf };

        static string SeatOf(Casino c, int pid) => c.Seats.TryGetValue(pid, out var s) ? s.Tid + "," + s.Idx : "";

        /// <summary>casino_lounge: every seat sits (the click's server path: enter its place) in the pose, facing its way, not
        /// guarded, and {jump} stands you up in front of it on free floor; a taken seat refuses; moving over seat to seat;
        /// from a stool you order, the mug stops by you and three sips leave you seated; a slap knocks you off (not guarded);
        /// the jukebox moves the music on once per 6 s.</summary>
        [UnityTest]
        public IEnumerator Lounge() => Run("casino_lounge", 120, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var Lo = c.Lounge;
            var bar = c.Bar;
            var m = lab.M;
            if (!m.ContainsKey("_s"))
            {
                if (!lab.At(0.3))
                    return;
                c.WalletOf(1)!.Chips = 5000;
                Dummy(gs, 905, L.At(new Vec3(8, 1, 8)));
                m["_s"] = new Steps { T0 = lab.T };
                m["seats_done"] = 0L;
                return;
            }
            var s = (Steps)m["_s"]!;
            var d = (PlayerBody)gs.PlayersByPeer[905];
            int n = LoungeTable.Seats().Count;
            switch (s.I)
            {
                case 0:   // every seat
                {
                    int i = (int)(long)m["seats_done"]!;
                    if (i >= n)
                    {
                        s.Done(lab);
                        break;
                    }
                    if (s.Ph == 0)
                    {
                        y.Respawn(me, LoungeTable.Seats()[i].At + L.C + LoungeTable.Seats()[i].Out + Vec3.UnitY);
                        s.Next(lab);
                    }
                    else if (s.Ph == 1 && s.Since(lab) > 0.3)
                    {
                        c.Btn.LabResetRate(1);
                        string err = c.Btn.Enter(1, "lounge", "c" + i, true);
                        if (err != "")
                            m["fail_enter" + i] = err;
                        s.Next(lab);
                    }
                    else if (s.Ph == 2 && s.Since(lab) > 0.5)
                    {
                        c.ClientTick(0.0);   // (the lab ticks 60 times a frame: run the client half before reading the pose)
                        var xf = LoungeTable.SeatXf(i);
                        bool ok = SeatOf(c, 1) == "lounge," + i && Vec3.Distance(me.Position, xf.Pos) < 0.05f && Lo.Sitters.Get(1, -1) == i
                            && me.Meta.Get("anim_override", "") as string == "sit" && !c.Fair.IsGuarded(1) && Vec3.Dot(me.Facing, LoungeTable.FacingOf(i)) > 0.95f;
                        if (!ok)
                            m["fail_sit" + i] = SeatOf(c, 1) + " " + Math.Round(Vec3.Distance(me.Position, xf.Pos), 2) + " " + Lo.Sitters.Get(1, -1) + " " + c.Fair.IsGuarded(1);
                        Press(gs, me, Buttons.Jump);
                        s.Next(lab);
                    }
                    else if (s.Ph == 3 && s.Since(lab) > 0.5)
                    {
                        c.ClientTick(0.0);
                        var sp = Lo.StandSpot(i)!.Value;
                        float flat = new System.Numerics.Vector2(me.Position.X - sp.X, me.Position.Z - sp.Z).Length();
                        bool ok = SeatOf(c, 1) == "" && !me.Meta.ContainsKey("anim_override") && flat < 0.6f && !me.Freeze
                            && me.Position.Y - sp.Y < 0.2f;   // (on your feet: the {jump} that stood you up isn't a hop too)
                        if (!ok)
                            m["fail_stand" + i] = SeatOf(c, 1) + " " + Math.Round(flat, 2) + " up " + Math.Round(me.Position.Y - sp.Y, 2);
                        m["seats_done"] = (long)(i + 1);
                        s.Ph = 0;
                    }
                    break;
                }
                case 1:   // where every seat stands you up is free floor
                {
                    _scene = me.gameObject.scene.GetPhysicsScene();
                    var bad = new List<object?>();
                    var cols = new Collider[4];
                    for (int i = 0; i < n; i++)
                    {
                        var at = Lo.StandSpot(i)!.Value + new Vec3(0, 0.05f, 0);
                        int k = _scene.OverlapCapsule((at - new Vec3(0, 0.44f, 0)).ToUnity(), (at + new Vec3(0, 0.44f, 0)).ToUnity(), 0.36f, cols, 1 << 0, QueryTriggerInteraction.Ignore);
                        for (int j = 0; j < k; j++)
                            if (cols[j].attachedRigidbody == null || cols[j].attachedRigidbody.GetComponent<EntityBase>() == null)
                            {
                                bad.Add((long)i);
                                break;
                            }
                    }
                    m["stand_blocked"] = bad;
                    s.Done(lab);
                    break;
                }
                case 2:   // a taken seat refuses
                    if (s.Ph == 0)
                    {
                        y.Respawn(d, Lo.StandSpot(0)!.Value);
                        y.Respawn(me, Lo.StandSpot(0)!.Value + new Vec3(0, 0, 0.6f));
                        s.Next(lab);
                    }
                    else if (s.Ph == 1 && s.Since(lab) > 0.3)
                    {
                        m["dummy_sits"] = Lo.SitDown(d, 0);
                        c.Btn.LabResetRate(1);
                        m["taken"] = c.Btn.Enter(1, "lounge", "c0", true);
                        s.Next(lab);
                    }
                    else if (s.Ph == 2 && s.Since(lab) > 0.3)
                    {
                        m["taken_seat"] = SeatOf(c, 1);
                        c.Stand(d);
                        s.Done(lab);
                    }
                    break;
                case 3:   // move over
                    if (s.Ph == 0)
                    {
                        y.Respawn(me, Lo.StandSpot(1)!.Value);
                        s.Next(lab);
                    }
                    else if (s.Ph == 1 && s.Since(lab) > 0.3)
                    {
                        m["sit1"] = Lo.SitDown(me, 1);
                        s.Next(lab);
                    }
                    else if (s.Ph == 2 && s.Since(lab) > 0.3)
                    {
                        c.Btn.LabResetRate(1);
                        c.Btn.Enter(1, "lounge", "c2", true);
                        s.Next(lab);
                    }
                    else if (s.Ph == 3 && s.Since(lab) > 0.4)
                    {
                        m["moved_to"] = SeatOf(c, 1);
                        s.Done(lab);
                    }
                    break;
                case 4:   // a drink from a stool
                    if (s.Ph == 0)
                    {
                        bar.Woke.Remove(1);
                        bar.Buzz[1] = 0.0;
                        // (deterministic, 2026-12-21: the default 8% wild slide sent the drink flying off the counter's end now
                        // and then, 2.6 m away: the Kart gate's one failure. No wild slide here, and an empty lane)
                        bar.WildChance = 0f;
                        bar.LabClearOrders();
                        foreach (var id in new List<int>(bar.Mugs.Keys()))
                            bar.LabDrop(id);
                        s.Next(lab);
                    }
                    else if (s.Ph == 1 && s.Since(lab) > 0.3)
                    {
                        gs.Chat.Say(1, "A SUDS, please.", false);   // (from the stool, by talking to her: no drink buttons)
                        m["stool_order"] = "";
                        m["_served0"] = bar.Served;
                        s.Next(lab);
                    }
                    else if (s.Ph == 2 && (bar.MakingNow == null && bar.Served > (int)m["_served0"]! && s.Since(lab) > 1.5 || s.Since(lab) > 40.0))   // (Lilith makes it at her own pace, then it slides over)
                    {
                        IEntity? best = null;
                        foreach (var kv in bar.Mugs)
                            if (kv.Value.By == 1 && gs.Entities.TryGetValue(kv.Key, out var e) && e != null && e.Valid)
                                best = e;
                        m["stool_mug_d"] = best != null ? Math.Round((double)Vec3.Distance(best.Position, me.Position), 2) : -1.0;
                        if (best != null)
                        {
                            me.Grab(best);
                            m["_mug"] = best;
                        }
                        s.Next(lab);
                    }
                    else if (s.Ph >= 3 && s.Ph <= 5 && s.Since(lab) > 0.25)
                    {
                        Press(gs, me, Buttons.Use);   // a sip
                        s.Next(lab);
                    }
                    else if (s.Ph == 6 && s.Since(lab) > 0.4)
                    {
                        m["stool_buzz"] = Math.Round(bar.BuzzOf(1), 1);
                        m["stool_still_seated"] = SeatOf(c, 1) == "lounge,2";
                        m["stool_sips_left"] = m.TryGetValue("_mug", out var mo) && mo is IEntity mug && bar.Mugs.TryGetValue(mug.Eid, out var mg) ? (long)mg.Sips : -1L;
                        if (me.GrabTarget != null)
                            me.Release();
                        s.Done(lab);
                    }
                    break;
                case 5:   // slapped off
                    if (s.Ph == 0)
                    {
                        m["guarded_on_stool"] = c.Fair.IsGuarded(1);
                        y.Respawn(d, me.Position + new Vec3(-0.9f, 0, 0));
                        s.Next(lab);
                    }
                    else if (s.Ph == 1 && s.Since(lab) > 0.2)
                    {
                        c.OnSlap(d, me);
                        s.Next(lab);
                    }
                    else if (s.Ph == 2 && s.Since(lab) > 0.2)
                    {
                        m["slapped_off"] = SeatOf(c, 1) == "" && me.Knocked > 0.0;
                        s.Done(lab);
                    }
                    break;
                case 6:   // the jukebox
                    if (s.Ph == 0 && s.Since(lab) > 1.5)
                    {
                        y.Respawn(me, L.At(LoungeTable.Juke + new Vec3(-1.2f, 1.0f, 0)));
                        s.Next(lab);
                    }
                    else if (s.Ph == 1 && s.Since(lab) > 0.3)
                    {
                        c.Btn.LabResetRate(1);
                        c.Btn.Enter(1, "lounge", "j0", true);
                        s.Next(lab);
                    }
                    else if (s.Ph == 2 && s.Since(lab) > 0.3)
                    {
                        m["juke_songs"] = new List<object?> { (long)Lo.Songs, (long)Lo.SongsHeard };
                        c.Btn.LabResetRate(1);
                        m["juke_again"] = c.Btn.Enter(1, "lounge", "j0", true);   // (too soon: nothing; the jukebox itself is the control, no NEXT button)
                        s.Next(lab);
                    }
                    else if (s.Ph == 3 && s.Since(lab) > 0.3)
                    {
                        m["juke_soon"] = (long)Lo.Songs;
                        m["juke_in"] = c.Btn.InOf(1) == null;
                        bool fails = false;
                        foreach (var k in m.Keys)
                            fails |= k.StartsWith("fail", StringComparison.Ordinal);
                        var js = (List<object?>)m["juke_songs"]!;
                        lab.Ok = !fails && (long)m["seats_done"]! == n && n >= 19 && ((List<object?>)m["stand_blocked"]!).Count == 0
                            && (string)m["dummy_sits"]! == "" && (string)m["taken"]! == "taken" && (string)m["taken_seat"]! == ""
                            && (string)m["sit1"]! == "" && (string)m["moved_to"]! == "lounge,2"
                            && (string)m["stool_order"]! == "" && (double)m["stool_mug_d"]! >= 0.0 && (double)m["stool_mug_d"]! < 1.6
                            && (double)m["stool_buzz"]! > 10.0 && (bool)m["stool_still_seated"]! && (long)m["stool_sips_left"]! == 0
                            && !(bool)m["guarded_on_stool"]! && (bool)m["slapped_off"]!
                            && (long)js[0]! == 1 && (long)js[1]! == 1 && (long)m["juke_soon"]! == 1 && (bool)m["juke_in"]!;
                        lab.Done = true;
                    }
                    break;
            }
        }, "seats_done 19, stand_blocked [], dummy_sits \"\", taken taken, taken_seat [], sit1 \"\", moved_to [lounge, 2], stool_order \"\", stool_mug_d 1.26, stool_buzz 17.8, stool_still_seated, stool_sips_left 0, guarded_on_stool false, slapped_off, juke_songs [1,1], juke_soon 1, juke_in, ok", prebuilt: true);
    }
}

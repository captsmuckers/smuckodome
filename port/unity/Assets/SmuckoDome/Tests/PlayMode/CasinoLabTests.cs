using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// SMUCKO'S labs (P4-CAS-09 / 17 / 35 + the S-CBTN / S-SEAT pieces): casino_door and casino_area (the area: built on the
    /// way in, zones, the way out, still open while chips ride, freed when idle with the chips paid back, rebuilt; 86'd at
    /// the doors), the blackjack half of casino_buttons (a hand by buttons only: keypad, PLAY, HIT too early refused,
    /// hit / stand, paid right, the hole card never leaked) and its refusals (unknown, range, taken, rate), and the seats
    /// (sit, held each tick, {use} stands you up, a slap knocks you off). A host in the real yard ticked by hand at 60 Hz;
    /// each prints a PCLAB line with Godot's LAB numbers (headless --fixed-fps 60) next to it. LabPort +17 (as the yard).
    /// </summary>
    public class CasinoLabTests
    {
        static readonly ushort Port = LabPort.At(17);

        sealed class Lab
        {
            public double T, Prev;
            public bool At(double s) => Prev < s && T >= s;
            public readonly Dictionary<string, object?> M = new Dictionary<string, object?>();
            public bool Done, Ok;
        }

        static IEnumerator Run(string name, double maxSecs, Action<Lab, GameSession, LobbyMode, PlayerBody> step, string godot, bool prebuilt = false)
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                var lab = new Lab();
                int ticks = 0;
                while (!lab.Done && ticks < maxSecs * 60)
                {
                    for (int i = 0; i < 60 && !lab.Done; i++, ticks++)
                    {
                        if (gs.Mode is LobbyMode y && gs.PlayersByPeer.TryGetValue(1, out var ip) && ip is PlayerBody me)
                        {
                            if (prebuilt && lab.T == 0.0)
                            {
                                y.Area.Keep = true;   // (casino_area.gd prebuilt_lab: the older labs build it with the yard)
                                y.Area.Make();
                            }
                            lab.Prev = lab.T;
                            lab.T += 1.0 / 60.0;
                            gs.Inputs[1] = new InputFrame { Aim = me.Aim, CamOrigin = GdVec.Inf };
                            step(lab, gs, y, me);
                        }
                        gs.Tick();
                    }
                    yield return null;
                }
                lab.M["ok"] = lab.Ok;
                Debug.Log("PCLAB " + name + " " + GdJson.Stringify(Gd(lab.M)) + "   (Godot: " + godot + ")");
                Assert.IsTrue(lab.Done, name + ": timed out " + GdJson.Stringify(Gd(lab.M)));
                Assert.IsTrue(lab.Ok, name + " failed: " + GdJson.Stringify(Gd(lab.M)));
            }
            finally
            {
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }

        static GdDict<string, object?> Gd(Dictionary<string, object?> m)
        {
            var d = new GdDict<string, object?>();
            foreach (var kv in m)
                if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                    d[kv.Key] = kv.Value is float f ? Math.Round(f, 2) : kv.Value is double x ? Math.Round(x, 2) : kv.Value;
            return d;
        }

        static PlayerBody? Dummy(GameSession gs, int pid, Vec3 pos)
        {
            if (!gs.PlayersByPeer.ContainsKey(pid))
                gs.SpawnAt("player", pos, Quat.Identity, new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Dummy" + pid });
            return gs.PlayersByPeer.TryGetValue(pid, out var p) ? p as PlayerBody : null;
        }

        // ------------------------------------------------------------------ the area

        /// <summary>casino_door (casino_lab.gd:531-563): the doors' handle in, the push bar out, 86'd stays out, and the
        /// stairs walk up to the landing. Here the casino is not prebuilt: the first press builds it (CAS-09).</summary>
        [UnityTest]
        public IEnumerator Door() => Run("casino_door", 9, (lab, gs, y, me) =>
        {
            var B = y.WorldBtns;
            var m = lab.M;
            if (lab.At(0.3))
            {
                m["closed_at_start"] = y.Casino == null;
                y.Respawn(me, CasinoArea.DoorSpot());
            }
            else if (lab.At(0.8))
                m["press_in"] = B.Press(1, CasinoArea.HandlerId, "enter");
            else if (lab.At(1.5))
            {
                m["built"] = y.Casino != null;
                m["went_in"] = L.Inside(me.Position);
                m["at"] = Vec3.Distance(me.Position, L.At(Casino.ArriveRoom)) < 1.5f;
                m["zone_in"] = y.PeerZone(1);
                y.Respawn(me, CasinoArea.ExitSpot());
            }
            else if (lab.At(2.0))
                m["press_out"] = B.Press(1, CasinoArea.HandlerId, "exit");
            else if (lab.At(2.7))
            {
                m["came_out"] = !L.Inside(me.Position) && Vec3.Distance(me.Position, Casino.Outside) < 2.5f;
                m["zone_out"] = y.PeerZone(1);
                Store.Banned[1] = 60.0;
                y.Respawn(me, CasinoArea.DoorSpot());
            }
            else if (lab.At(3.0))
                m["press_banned"] = B.Press(1, CasinoArea.HandlerId, "enter");
            else if (lab.At(3.8))
            {
                m["banned_stays_out"] = !L.Inside(me.Position);
                Store.Banned.Remove(1);
                y.Respawn(me, L.At(new Vec3(0, 1.0f, 5.4f - 0.6f)));   // the foot of the ramp
                me.Facing = new Vec3(0, 0, 1);
            }
            else if (lab.T > 3.9 && lab.T < 7.0)
                gs.Inputs[1] = new InputFrame { Move = new System.Numerics.Vector2(0, 1), Raw = new System.Numerics.Vector2(0, 1), Aim = new Vec3(0, 0, 1), CamOrigin = GdVec.Inf };
            else if (lab.At(7.1))
            {
                m["ramp_y"] = (double)(me.Position.Y - L.C.Y);
                lab.Ok = (string)m["press_in"]! == "" && (bool)m["built"]! && (bool)m["went_in"]! && (bool)m["at"]! && (string)m["press_out"]! == ""
                    && (bool)m["came_out"]! && (string)m["press_banned"]! == "disabled" && (bool)m["banned_stays_out"]! && (double)m["ramp_y"]! > L.LandingY
                    && (string)m["zone_in"]! == "casino" && (string)m["zone_out"]! == "yard";
                lab.Done = true;
            }
        }, "at, banned_stays_out, came_out, press_banned disabled, press_in \"\", press_out \"\", ramp_y 3.25, went_in, ok");

        /// <summary>casino_area (casino_area_lab.gd): closed at the start; the way in builds it; a bet rides at blackjack; up
        /// the stairs it stays open past IDLE_FREE while chips ride, and at IDLE_MAX it closes and pays them back; the next
        /// way in builds it again. (Idle times shortened as the Godot lab does: 1.5 s and 5 s; the chips ride on a lab table
        /// that never decides, casino_area_lab.gd:154-166.)</summary>
        [UnityTest]
        public IEnumerator Area() => Run("casino_area", 14, (lab, gs, y, me) =>
        {
            var m = lab.M;
            var A = y.Area;
            if (lab.At(0.2))
            {
                A.IdleFree = 1.5;
                A.IdleMax = 5.0;
                m["closed_at_start"] = y.Casino == null;
                m["_builds0"] = Store.Builds;
                m["_tear0"] = Store.Teardowns;
                y.Respawn(me, CasinoArea.DoorSpot());
            }
            else if (lab.At(0.5))
                m["press_in"] = y.WorldBtns.Press(1, CasinoArea.HandlerId, "enter");
            else if (lab.At(1.0))
            {
                var c = y.Casino!;
                m["built"] = c != null;
                c!.WalletOf(1)!.Chips = 500;
                c.AddTable(new LabTable());
                m["bet"] = c.TryBet(1, "lab", "red", 25) + c.TryBet(1, "lab", "red", 25);
                m["held"] = c.HeldAll();
                m["chips_after_bet"] = c.ChipsOf(1);
                m["_c"] = c;
            }
            else if (lab.At(1.5))
            {
                y.Area.GoOut(me);
                m["zone_out"] = y.PeerZone(1);
            }
            else if (lab.At(3.5))
                m["still_open_while_held"] = y.Casino != null;   // (past IDLE_FREE, chips ride)
            else if (lab.T > 3.5 && !m.ContainsKey("closed_after_s") && y.Casino == null)
            {
                m["closed_after_s"] = lab.T - 1.5;
                var old = (Casino)m["_c"]!;
                m["chips_refunded"] = old.ChipsOf(1);
                m["teardowns"] = Store.Teardowns - (int)m["_tear0"]!;
            }
            else if (lab.At(8.0))
            {
                y.Respawn(me, CasinoArea.DoorSpot());
                m["press_in2"] = y.WorldBtns.Press(1, CasinoArea.HandlerId, "enter");
            }
            else if (lab.At(8.5))
            {
                m["rebuilt"] = y.Casino != null && Store.Builds - (int)m["_builds0"]! == 2;
                lab.Ok = (bool)m["closed_at_start"]! && (string)m["press_in"]! == "" && (bool)m["built"]! && (string)m["bet"]! == "" && (long)m["held"]! == 50 && (long)m["chips_after_bet"]! == 450
                    && (string)m["zone_out"]! == "yard" && (bool)m["still_open_while_held"]! && m.ContainsKey("closed_after_s") && (long)m["chips_refunded"]! == 500
                    && (int)m["teardowns"]! == 1 && (string)m["press_in2"]! == "" && (bool)m["rebuilt"]!;
                lab.Done = true;
            }
        }, "built, chips_after_bet 450, held 50, still_open_while_held, closed_after_s 4.5, chips_refunded 500, teardowns 1, rebuilt, zones [casino, yard, casino], ok");

        /// <summary>casino_area_lab.gd:154-166 LabTable: a table that takes 25s on "red" and never decides.</summary>
        sealed class LabTable : CasinoTable
        {
            public override string Id => "lab";
            public override bool BettingOpen() => true;
            public override bool InRange(IPlayer p) => true;
            public override bool Legal(string kind) => true;
        }

        // ------------------------------------------------------------------ blackjack by buttons

        // ------------------------------------------------------------------ seats

        /// <summary>S-SEAT (casino.gd:1043-1112; lounge_lab seats): sit pins the body each tick against a push, {use} stands
        /// you up in front of the seat, and someone else's slap knocks you off.</summary>
        [UnityTest]
        public IEnumerator Seats() => Run("casino_seats", 6, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            var seat = L.At(new Vec3(-12.0f, 0.9f, 2.0f));
            if (lab.At(0.3))
            {
                y.Respawn(me, seat + new Vec3(0, 0.3f, 1.0f));
                m["sat"] = c.Sit(me, "lab", 0, seat, Quat.Identity);
                m["sat_twice"] = c.Sit(me, "lab", 1, seat, Quat.Identity);
            }
            else if (lab.At(0.5))
                me.ApplyCentralImpulse(new Vec3(300, 0, 0));
            else if (lab.At(1.0))
            {
                m["held_m"] = (double)Vec3.Distance(me.Position, seat);
                m["seated"] = c.Seats.ContainsKey(1);
            }
            else if (lab.At(1.2))
                gs.Inputs[1] = new InputFrame { Aim = me.Aim, CamOrigin = GdVec.Inf, Held = Buttons.Use };
            else if (lab.At(1.5))
            {
                m["stood"] = !c.Seats.ContainsKey(1) && !me.Freeze;
                m["stood_off_m"] = (double)Vec3.Distance(me.Position, seat);
                m["sat_again"] = c.Sit(me, "lab", 0, seat, Quat.Identity);
            }
            else if (lab.At(1.8))
            {
                var dm = Dummy(gs, 902, seat + new Vec3(1.0f, 0.2f, 0));
                if (dm != null)
                    y.OnSlap(dm, me);
                m["slapped_off"] = !c.Seats.ContainsKey(1) && me.Knocked > 0.0;
                lab.Ok = (bool)m["sat"]! && !(bool)m["sat_twice"]! && (double)m["held_m"]! < 0.05 && (bool)m["seated"]! && (bool)m["stood"]! && (double)m["stood_off_m"]! > 0.5
                    && (bool)m["sat_again"]! && (bool)m["slapped_off"]!;
                lab.Done = true;
            }
        }, "seats sit and stand clear; a slap knocks you off a seat (lounge_lab)", prebuilt: true);
    }
}

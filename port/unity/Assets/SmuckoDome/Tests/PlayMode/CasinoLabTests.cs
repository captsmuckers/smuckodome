using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.TestTools;
using CrapsTable = SmuckoDome.App.Lobby.CrapsTable;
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
    public partial class CasinoLabTests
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

        static string Bp(Casino c, int pid, string bid)
        {
            c.Btn.LabResetRate(pid);
            return c.Btn.Use(pid, "blackjack", bid);
        }

        /// <summary>casino_buttons, the blackjack part (casino_lab.gd:2198-2232) and the refusals: a hand by buttons only.</summary>
        [UnityTest]
        public IEnumerator Blackjack() => Run("casino_buttons_bj", 60, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var B = c.Blackjack;
            var m = lab.M;
            if (lab.At(0.3))
            {
                var w = c.WalletOf(1)!;
                w.Chips = 1000;
                w.Earned = 10;
                // (a fixed shoe: Grandma shuffles from a random seed, so a lab run could open on her blackjack and skip the
                // play; this one deals a hand that is played out)
                B.T.Rng = new SmuckoDome.Core.Rng.GodotRng(7);
                B.T.Shoe = BlackjackRules.NewShoe(B.T.Rng);
                y.Respawn(me, BjSeats.SeatPos(0) + Vec3.UnitY);
                return;
            }
            if (lab.T < 0.6)
                return;
            if (!m.ContainsKey("_bet"))
            {
                m["_bet"] = true;
                var kp = new Dictionary<string, object?>();
                Bp(c, 1, "s0.kC");
                foreach (var b in new[] { "s0.k1", "s0.k5" }) Bp(c, 1, b);
                kp["typed_15"] = B.Kps[0].K.Value(1);
                Bp(c, 1, "s0.kC");
                kp["clear"] = B.Kps[0].K.Value(1);
                Bp(c, 1, "s0.pMIN");
                kp["min"] = B.Kps[0].K.Value(1);
                m["keypad"] = GdJson.Stringify(Gd(kp));
                m["_kp"] = (long)kp["typed_15"]! == 15 && (long)kp["clear"]! == 0 && (long)kp["min"]! == 10;
                var r = new List<object?>();
                foreach (var b in new[] { "s0.kC", "s0.k2", "s0.k0", "s0.play" })
                    r.Add(Bp(c, 1, b));
                m["bj_presses"] = r;
                m["bj_held"] = c.HeldOn("blackjack", 1);
                m["bj_hit_too_early"] = Bp(c, 1, "s0.hit");   // not dealt yet: HIT isn't legal
                // the refusals (buttons.gd _check / enter)
                var rf = new Dictionary<string, object?>();
                rf["unknown"] = Bp(c, 1, "s0.nope");
                rf["range"] = c.Btn.Enter(1, "blackjack", "s5", true);   // the far side of the table
                var dm = Dummy(gs, 902, BjSeats.SeatPos(0) + new Vec3(0.3f, 1, 0.3f));
                rf["other"] = dm != null ? Bp(c, 902, "s0.k1") : "?";    // my place, my keypad: nobody else's
                c.Btn.LabResetRate(1);
                int ok = 0;
                string last = "";
                for (int i = 0; i < 9; i++)
                {
                    last = c.Btn.Press(1, "blackjack", "s0.k1");
                    if (last == "")
                        ok++;
                }
                rf["rate"] = ok + " ok, then " + last;
                Bp(c, 1, "s0.kC");
                m["refused"] = GdJson.Stringify(Gd(rf));
                m["_rf"] = (string)rf["unknown"]! == "unknown" && (string)rf["range"]! == "range" && (string)rf["other"]! == "taken" && (string)rf["rate"]! == "8 ok, then rate";
                m["_t0"] = lab.T;
                return;
            }
            var h = B.T.Hands.TryGetValue(0, out var hh) ? hh : null;
            int tick = (int)Math.Round(lab.T * 60.0);
            if (B.T.Phase == "play" && h != null && !h.Done && tick % 20 == 0)
            {
                m["bj_dealt_into"] = "play";
                m["bj_hole_hidden"] = B.T.State().Dealer.Count > 1 && B.T.State().Dealer[1] == -1;
                m["bj_action"] = Bp(c, 1, BlackjackRules.Points(h.Cards) < 12 ? "s0.hit" : "s0.stand");
            }
            else if (B.T.Phase == "show" && !m.ContainsKey("bj_paid") && h != null)
            {
                int pay = BlackjackRules.Payout(h.Cards, false, (int)h.Bet, B.T.Dealer);
                m["bj_cards"] = string.Join(",", h.Cards);
                m["bj_dealer"] = string.Join(",", B.T.Dealer);
                m["bj_bet"] = h.Bet;
                m["bj_paid"] = c.ChipsOf(1) == 1000 - h.Bet + pay;
                m["bj_leaks"] = (long)B.Leaks;
                m["bj_states"] = (long)B.SentStates;
                m["me_chips"] = c.Me.Chips;   // (the host's own _c_me copy)
                var pr = (List<object?>)m["bj_presses"]!;
                lab.Ok = (bool)m["_kp"]! && (bool)m["_rf"]! && pr.TrueForAll(x => (string)x! == "") && (long)m["bj_held"]! == 20
                    && (string)m["bj_hit_too_early"]! == "disabled" && (bool)m["bj_paid"]! && (long)m["bj_leaks"]! == 0 && (long)m["bj_states"]! > 3;
                lab.Done = true;
            }
            else if (lab.T - (double)m["_t0"]! > 50.0)
            {
                m["bj_stuck"] = B.T.Phase;
                lab.Done = true;
            }
        }, "bj_presses [\"\",\"\",\"\",\"\"], bj_held 20, bj_hit_too_early disabled, bj_paid, bj_bet 20; refused: unknown, range, other taken, rate \"8 ok, then rate\"; keypad typed_15 15, clear 0, min 10, ok", prebuilt: true);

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

        // ------------------------------------------------------------------ the room (CAS-12 / 13)

        static readonly Collider[] _hitCols = new Collider[16];
        static PhysicsScene _scene;

        /// <summary>casino_lab.gd intersect_point on mask 1 (the session's own physics scene): something solid here, not a
        /// player (staticOnly: level geometry only, Godot's StaticBody3D filter).</summary>
        static bool Solid(Vector3 at, bool staticOnly)
        {
            int n = _scene.OverlapSphere(at, 0.001f, _hitCols, 1 << 0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _hitCols[i];
                if (c.GetComponentInParent<PlayerBody>() != null)
                    continue;
                if (staticOnly && c.attachedRigidbody != null)
                    continue;
                return true;
            }
            return false;
        }

        /// <summary>casino_lab.gd:1554-1572 _zones_at: the walk-up zones a floor point belongs to (the tables ported so far;
        /// the rest join with their cards). Godot's areas on the 10 cm grid: <see cref="GodotAreas"/>.</summary>
        static List<string> ZonesAt(Casino c, Vec3 pos)
        {
            var o = new List<string>();
            if (SlotsTable.NearMachine(pos) >= 0)
                o.Add("slots");
            if (RouletteTable.AtConsole(pos) >= 0)
                o.Add("roulette");
            if (CrapsTable.AtConsole(pos) >= 0)
                o.Add("craps");
            if (SpinTable.AtStand(pos))
                o.Add("spin");
            if (CashierTable.AtWindow(pos))
                o.Add("cashier");
            if (DerbyTable.AtConsole(pos))
                o.Add("derby");
            if (PachinkoTable.CabAt(pos) >= 0)
                o.Add("pachinko");
            if (PegdropTable.OnPad(pos))
                o.Add("pegdrop");
            if (HiloTable.AtMachine(pos))
                o.Add("hilo");
            if (KenoTable.AtMachine(pos))
                o.Add("keno");
            if (ClimbTable.AtMachine(pos))
                o.Add("climb");
            if (CrossTable.AtMachine(pos))
                o.Add("cross");
            if (SmuckoDome.App.Lobby.BalloonTable.AtStation(pos))
                o.Add("balloon");
            var dd = pos - L.C;
            if (Math.Abs(dd.X - CasinoRoom.PatronX) < 0.5f && dd.Z > BarTable.RailZ(0) - 0.4f && dd.Z < Math.Max(BarTable.RailZ(BarTable.RailCount - 1), BarTable.BellZ) + 0.4f && dd.Y < 2.0f)
                o.Add(Math.Abs(pos.Z - BarTable.BellSpot().Z) < 0.39f ? "bar_bell" : "bar_drink");
            for (int i = 0; i < BjSeats.Seats; i++)
            {
                var d = pos - BjSeats.SeatPos(i);
                if (new System.Numerics.Vector2(d.X, d.Z).Length() < 0.6f && pos.Y - L.C.Y < 2.0f)
                {
                    o.Add("blackjack");
                    break;
                }
            }
            for (int i = 0; i < 6; i++)
            {
                var d = pos - HoldemTable.SeatPos(i);
                if (new System.Numerics.Vector2(d.X, d.Z).Length() < 0.6f && pos.Y - L.C.Y < 2.0f)
                {
                    o.Add("poker");
                    break;
                }
            }
            return o;
        }

        /// <summary>casino_layout's areas in Godot (headless, the same grid), for the zones ported.</summary>
        static readonly Dictionary<string, long> GodotAreas = new Dictionary<string, long> { ["slots"] = 960, ["blackjack"] = 660, ["poker"] = 676, ["roulette"] = 416, ["craps"] = 192, ["spin"] = 276, ["cashier"] = 180, ["derby"] = 448, ["pachinko"] = 360, ["pegdrop"] = 144, ["hilo"] = 196, ["keno"] = 196, ["climb"] = 196, ["cross"] = 196, ["balloon"] = 520 };
        /// <summary>LILITH'S bar's zones in the port (2026-12-20: her own room, THE LOUNGE, a smaller counter; Godot's were bell 80,
        /// drink 590): the 11 drink places and the bell along its 5 m front.</summary>
        static readonly Dictionary<string, long> PortAreas = new Dictionary<string, long> { ["bar_bell"] = 80, ["bar_drink"] = 450 };

        /// <summary>casino_layout (casino_lab.gd:1547-1660): the room's walkways, 2 m wide lanes with nothing solid from the
        /// knees to over your head (the Rec Room archway, the Back Room doorway and its run past the craps pit, the north-east
        /// floor, the bar, the cashier window, the foot of the stairs), and the zone sampler on a 10 cm grid over the main room
        /// and both annexes for the tables ported so far (blackjack: no floor in two zones, nothing solid on its chairs'
        /// floor). The other tables' zones join as they are ported (CAS-26..46).</summary>
        [UnityTest]
        public IEnumerator Layout() => Run("casino_layout", 3, (lab, gs, y, me) =>
        {
            if (!lab.At(0.5))
                return;
            _scene = me.gameObject.scene.GetPhysicsScene();
            var m = lab.M;
            var c = y.Casino!;
            var area = new GdDict<string, object?>();
            var blocked = new GdDict<string, object?>();
            var overlaps = new GdDict<string, object?>();
            for (int ix = 0; ix < 400; ix++)   // (x -15..25: the main room and THE LOUNGE east of it)
                for (int iz = 0; iz < 424; iz++)
                {
                    var pos = L.At(new Vec3(-15.0f + ix * 0.1f + 0.05f, 1.0f, -12.0f + iz * 0.1f + 0.05f));
                    var z = ZonesAt(c, pos);
                    foreach (var k in z)
                    {
                        area[k] = (long)area.Get(k, 0L)! + 1;
                        if (Solid((pos + new Vec3(0, 0.3f, 0)).ToUnity(), true))
                            blocked[k] = (long)blocked.Get(k, 0L)! + 1;
                    }
                    if (z.Count > 1)
                    {
                        string key = string.Join("+", z);
                        overlaps[key] = (long)overlaps.Get(key, 0L)! + 1;
                    }
                }
            m["area"] = area;
            m["blocked"] = blocked;
            m["overlaps"] = overlaps;
            bool zonesOk = overlaps.Count == 0;
            foreach (var kv in GodotAreas)
                zonesOk = zonesOk && Math.Abs((long)area.Get(kv.Key, 0L)! - kv.Value) <= Math.Max(kv.Value * 0.02, 14) && (long)blocked.Get(kv.Key, 0L)! < kv.Value * 0.2;   // (2% or one 14-cell row: cells centred on a zone's edge fall either way between float32 and GDScript: derby 456 vs 448, the turned climb / cross 210 vs 196)
            foreach (var kv in PortAreas)
                zonesOk = zonesOk && Math.Abs((long)area.Get(kv.Key, 0L)! - kv.Value) <= Math.Max(kv.Value * 0.02, 14) && (long)blocked.Get(kv.Key, 0L)! < kv.Value * 0.2;
            m["zones_ok"] = zonesOk;
            var routes = new Dictionary<string, Vec3[]>
            {
                ["rec_room"] = new[] { new Vec3(0, 0, 4.2f), new Vec3(3.4f, 0, 4.2f), new Vec3((CasinoRoom.ArchX0 + CasinoRoom.ArchX1) * 0.5f, 0, L.Half.Y - 1.0f) },
                ["back_room"] = new[] { new Vec3(0, 0, 4.2f), new Vec3(-3.4f, 0, 4.4f), new Vec3(-4.8f, 0, 11.0f), new Vec3(-4.6f, 0, 20.9f), new Vec3(-13.0f, 0, 20.9f) },
                ["ne_floor"] = new[] { new Vec3(3.6f, 0, -1.6f), new Vec3(8.0f, 0, -6.6f), new Vec3(9.0f, 0, -8.2f) },
                ["bar"] = new[] { new Vec3(0, 0, 4.2f), new Vec3(13.0f, 0, 2.0f), new Vec3(CasinoRoom.PatronX - 0.4f, 0, 2.0f) },   // (through THE LOUNGE's doorway to LILITH'S stools)
                ["old_bar_floor"] = new[] { new Vec3(9.0f, 0, -1.2f), new Vec3(13.4f, 0, -1.2f), new Vec3(13.4f, 0, 6.6f) },   // (EARL'S old spot: open casino floor)
                ["lounge"] = new[] { new Vec3(CasinoRoom.LoungeX0 + 1.0f, 0, 2.0f), new Vec3(17.4f, 0, 0.0f), new Vec3(19.9f, 0, -0.2f) },   // (the doorway to the armchairs' side)
                ["cashier"] = new[] { new Vec3(0, 0, 4.2f), new Vec3(-4.6f, 0, 3.0f), new Vec3(CasinoRoom.Cashier.X, 0, CasinoRoom.Cashier.Z + 1.9f) },
                ["exit"] = new[] { new Vec3(0, 0, 4.2f), new Vec3(0, 0, CasinoRoom.RampZ0 - 0.1f) },
            };
            var lanes = new GdDict<string, object?>();
            bool lanesOk = true;
            foreach (var kv in routes)
            {
                var bad = new List<object?>();
                var pts = kv.Value;
                for (int sI = 0; sI < pts.Length - 1; sI++)
                {
                    var a = pts[sI];
                    var b = pts[sI + 1];
                    var along = Vec3.Normalize(b - a);
                    var across = new Vec3(-along.Z, 0, along.X);
                    int n = (int)(Vec3.Distance(a, b) / 0.2f) + 1;
                    for (int i = 0; i <= n; i++)
                    {
                        var cp = Vec3.Lerp(a, b, (float)i / n);
                        for (int j = 0; j < 9; j++)
                            foreach (float hy in new[] { 0.35f, 0.9f, 1.6f })
                                if (Solid(L.At(cp + across * (-1.0f + j * 0.25f) + new Vec3(0, hy, 0)).ToUnity(), false) && bad.Count < 6)
                                    bad.Add(Math.Round(cp.X, 1) + "," + Math.Round(cp.Z, 1));
                    }
                }
                lanes[kv.Key] = bad;
                lanesOk = lanesOk && bad.Count == 0;
            }
            m["walkways"] = lanes;
            // the shell is closed: a body thrown at any wall stays in (the hard walls are the yard's; these are the room's)
            var walls = new GdDict<string, object?>
            {
                ["north"] = Solid(L.At(new Vec3(0, 1.5f, -L.Half.Y - 0.2f)).ToUnity(), true),
                ["east"] = Solid(L.At(new Vec3(L.Half.X + 0.2f, 1.5f, 0)).ToUnity(), true),
                ["south"] = Solid(L.At(new Vec3(-2.0f, 1.5f, L.Half.Y + 0.2f)).ToUnity(), true),
                ["rec_south"] = Solid(L.At(new Vec3(8.8f, 1.5f, L.WingHi.Y + 0.2f)).ToUnity(), true),
                ["back_south"] = Solid(L.At(new Vec3(-8.8f, 1.5f, L.BackHi.Y + 0.2f)).ToUnity(), true),
                ["ceiling"] = Solid(L.At(new Vec3(0, CasinoRoom.CeilH + 0.2f, 0)).ToUnity(), true),
                ["landing"] = Solid(L.At(new Vec3(0, 1.0f, 11.0f)).ToUnity(), true),
                ["arch_open"] = !Solid(L.At(new Vec3((CasinoRoom.ArchX0 + CasinoRoom.ArchX1) * 0.5f, 1.5f, L.Half.Y + 0.2f)).ToUnity(), true),
                ["door_open"] = !Solid(L.At(new Vec3((CasinoRoom.BdoorX0 + CasinoRoom.BdoorX1) * 0.5f, 1.5f, L.Half.Y + 0.2f)).ToUnity(), true),
                ["lounge_door_open"] = !Solid(L.At(new Vec3(L.Half.X + 0.2f, 1.5f, (CasinoRoom.LdoorZ0 + CasinoRoom.LdoorZ1) * 0.5f)).ToUnity(), true),
                ["lounge_north"] = Solid(L.At(new Vec3(18.0f, 1.5f, CasinoRoom.LoungeZ0 - 0.2f)).ToUnity(), true),
                ["lounge_south"] = Solid(L.At(new Vec3(18.0f, 1.5f, CasinoRoom.LoungeZ1 + 0.2f)).ToUnity(), true),
                ["lounge_east"] = Solid(L.At(new Vec3(CasinoRoom.LoungeX1 + 0.2f, 1.5f, 6.0f)).ToUnity(), true),
                ["lounge_ceiling"] = Solid(L.At(new Vec3(19.0f, CasinoRoom.LoungeCeil + 0.2f, 2.0f)).ToUnity(), true),
                ["lounge_floor"] = Solid(L.At(new Vec3(19.0f, -0.3f, 2.0f)).ToUnity(), true),
            };
            bool wallsOk = true;
            foreach (var kv in walls)
                wallsOk = wallsOk && (bool)kv.Value!;
            m["walls"] = walls;
            m["walls_ok"] = wallsOk;
            var spinAt = L.At(CasinoRoom.Spin);
            spinAt.Y = 0;
            var pc = PachinkoTable.CabPos(2);
            var ps = PegdropTable.StandSpot();
            m["spin_to_pachinko"] = Math.Round((double)Vec3.Distance(spinAt, new Vec3(pc.X, 0, pc.Z)), 2);
            m["spin_to_pegdrop"] = Math.Round((double)Vec3.Distance(spinAt, new Vec3(ps.X, 0, ps.Z)), 2);
            wallsOk = wallsOk && (double)m["spin_to_pachinko"]! > 12.0 && (double)m["spin_to_pegdrop"]! > 12.0;
            lab.Ok = zonesOk && lanesOk && wallsOk;
            lab.Done = true;
        }, "area {balloon 520, bar_bell 80, bar_drink 450 (port: LILITH'S in THE LOUNGE), blackjack 660, cashier 180, climb 196, craps 192, cross 196, derby 448, hilo 196, keno 196, pachinko 360, pegdrop 144, poker 676, roulette 416, slots 960, spin 276}, blocked {}, walkways {back_room [], bar [], cashier [], exit [], lounge [], ne_floor [], old_bar_floor [], rec_room []}, walls closed (and the lounge's: its doorway open), overlaps {}, spin_to_pachinko 15.9, spin_to_pegdrop 31.66, ok", prebuilt: true);

        // ------------------------------------------------------------------ unstuck (CAS-11)

        static List<object?> Arr(Vec3 v) => new List<object?> { Math.Round(v.X, 2), Math.Round(v.Y, 2), Math.Round(v.Z, 2) };

        /// <summary>unstuck_casino (scripts/bugs_lab.gd:353-412, the mode half): walked in, sat on a stool, then UNSTUCK: it
        /// stands you up and puts you at the foot of the cellar stairs, inside, standing on the floor a second later, out
        /// of any machine (and your client is told to let go of its camera).</summary>
        [UnityTest]
        public IEnumerator Unstuck() => Run("unstuck_casino", 6, (lab, gs, y, me) =>
        {
            var m = lab.M;
            if (lab.At(0.5))
                m["go_in"] = y.Area.GoIn(me);
            else if (lab.At(1.0))
            {
                var c = y.Casino!;
                m["sat"] = c.Sit(me, "bar", 1, L.StoolPos(1) + Vec3.UnitY * 0.9f, Quat.Identity);
                c.Btn.Inside[1] = ("lab", "p0");   // (and in a machine: unstuck lets go of it)
                m["from"] = Arr(me.Position);
                m["_let0"] = c.LetGosSeen;
            }
            else if (lab.At(1.5))
            {
                var to = y.UnstuckPoint(me);
                y.Unstuck(me, to);
                m["to"] = Arr(to);
                m["at"] = Arr(me.Position);
            }
            else if (lab.At(2.5))
            {
                var c = y.Casino!;
                var now = me.Position;
                var hit = gs.Physics.Ray(now, now - new Vec3(0, 5, 0), 1, new[] { me.Eid });
                double gap = hit != null ? now.Y - hit.Value.Position.Y : 99;
                m["now"] = Arr(now);
                m["floor_gap"] = gap;
                var foot = L.At(Casino.ArriveRoom);
                m["at_stairs"] = c.IsInside(me) && new System.Numerics.Vector2(now.X - foot.X, now.Z - foot.Z).Length() < 2.5f;
                m["stood"] = !c.Seats.ContainsKey(1) && !me.Freeze;
                m["out_of_machine"] = c.Btn.InOf(1) == null;
                m["let_go_sent"] = c.LetGosSeen > (int)m["_let0"]!;
                lab.Ok = (string)m["go_in"]! == "" && (bool)m["sat"]! && (bool)m["at_stairs"]! && (bool)m["stood"]! && (bool)m["out_of_machine"]!
                    && (bool)m["let_go_sent"]! && gap < 1.6 && me.Knocked <= 0.0 && me.GrabTarget == null;
                lab.Done = true;
            }
        }, "from [-12.75, 0.9, -163.75], to [0, 1, -155.6], now [0, 0.85, -155.6], floor_gap 0.85, ok");

        // ------------------------------------------------------------------ fair play (CAS-21, S-GUARD)

        static void SlapAt(PlayerBody p, Vec3 at)
        {
            var d = at - p.Position;
            d.Y = 0;
            p.AimFlat = Vec3.Normalize(d);
            p.Facing = p.AimFlat;
            p.SlapCooldown = 0.0;
            p.Slap();
        }

        /// <summary>casino_fair_touch (fair_lab.gd:121-266), at slot machine 2 as Godot plays it: a player spinning (25 a spin)
        /// is guarded (touch_only themselves, kept apart from the bots); bots slap, grab, shove, throw a mug and throw a person
        /// at them: they don't move, aren't knocked, stay in their machine, the reels keep what they rolled and the spin pays
        /// exactly that. A frozen crate between my eye and my keypad doesn't block a press (props never do); a jackpot's spray
        /// is the winner's alone (a bot walking over every chip banks none; the teardown credits the winner). Stepping out makes
        /// them slappable again (the control). A scratcher is its buyer's alone (a thief can't grab it or scratch it).</summary>
        [UnityTest]
        public IEnumerator FairTouch() => Run("casino_fair_touch", 9, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var m = lab.M;
            const int slot = 2;
            var outv = Vec3.UnitX;   // (the slots face +X: away from the machine)
            var right = Vec3.UnitZ;
            var S = c.Slots;
            if (lab.At(0.3))
            {
                c.WalletOf(1)!.Chips = 1000;
                y.Respawn(me, L.SlotPos(slot) + new Vec3(1.6f, 1.0f, 0));
            }
            else if (lab.At(0.8))
            {
                var r = new List<object?>();
                foreach (var b in new[] { "kC", "k2", "k5", "spin" })
                {
                    c.Btn.LabResetRate(1);
                    r.Add(c.Btn.Use(1, "slots", "m" + slot + "." + b));
                }
                m["spin_presses"] = r;
                m["_stops"] = new List<int>(S.Machines[slot].Stops);
                m["_home"] = me.Position;
                m["_moved"] = 0.0;
                m["_knocked"] = 0.0;
                var h = me.Position;
                Dummy(gs, 951, h + outv * 0.85f);
                Dummy(gs, 952, h + outv * 0.8f + right * 0.4f);
                Dummy(gs, 953, h + outv * 1.4f - right * 0.3f);
                Dummy(gs, 954, h + outv * 3.5f + Vec3.UnitY * 0.6f);
            }
            else if (lab.At(1.1))
            {
                m["touch_only"] = me.Meta.TryGetValue("touch_only", out var t) ? GdVar.Int(t) : 0L;
                m["guarded"] = c.Fair.IsGuarded(1);
                m["apart_from_bot"] = CasinoFair.Apart(me, (PlayerBody)gs.PlayersByPeer[951]);
                var sb = (PlayerBody)gs.PlayersByPeer[951];
                var gb = (PlayerBody)gs.PlayersByPeer[952];
                var v0 = me.Velocity;
                SlapAt(sb, me.Position);
                m["slap_dv"] = (double)(me.Velocity - v0).Length();
                m["slap_knocked"] = me.Knocked;
                gb.Scripted = true;
                m["grab_picks_me"] = gb.LabGrabCandidate() == me;
                gb.Scripted = false;
                gb.Aim = Vec3.Normalize(me.Position - gb.Position);
                var af = gb.Aim;
                af.Y = 0;
                gb.AimFlat = Vec3.Normalize(af);
                m["grab_picks_me_aimed"] = gb.LabGrabCandidate() == me;
            }
            else if (lab.T > 1.15 && lab.T < 2.4)
            {
                var sh = (PlayerBody)gs.PlayersByPeer[953];
                var fl = (PlayerBody)gs.PlayersByPeer[954];
                var to = me.Position - sh.Position;
                to.Y = 0;
                if (!m.ContainsKey("_mug"))
                {
                    var mug = c.SpawnProp(me.Position + outv * 4.0f + new Vec3(0, 0.4f, 0), new GdDict<string, object?> { ["name"] = "lab mug", ["size"] = 0.3, ["mass"] = 4.0 });
                    m["_mug"] = mug;
                    mug.Velocity = Vec3.Normalize(me.Position - mug.Position) * 12.0f;
                    fl.Knock(2.0);
                    fl.Velocity = Vec3.Normalize(me.Position - fl.Position) * 11.0f;   // (a thrown ragdoll)
                }
                sh.Velocity = Vec3.Normalize(to) * 7.0f;   // (walking into them hard, every tick)
                var hd = me.Position - (Vec3)m["_home"]!;
                hd.Y = 0;
                m["_moved"] = Math.Max((double)m["_moved"]!, hd.Length());
                m["_knocked"] = Math.Max((double)m["_knocked"]!, me.Knocked);
            }
            else if (lab.At(2.5))
            {
                var mc = S.Machines[slot];
                m["moved"] = m["_moved"];
                m["knocked"] = m["_knocked"];
                m["still_in"] = c.Btn.InOf(1)?.Tid == "slots";
                m["still_mine"] = mc.Pid == 1;
                var st = (List<int>)m["_stops"]!;
                m["stops_same"] = mc.Stops.Count == 3 && mc.Stops[0] == st[0] && mc.Stops[1] == st[1] && mc.Stops[2] == st[2];
            }
            else if (lab.T > 2.5 && !m.ContainsKey("paid") && !S.Machines[slot].Spin)
            {
                var st = (List<int>)m["_stops"]!;
                int mult = SlotsRules.Pays(SlotsRules.NamesOf(st));
                m["paid"] = c.ChipsOf(1);
                m["paid_right"] = mult < 0 || c.ChipsOf(1) == 1000 - 25 + 25 * mult;   // (-1: the jackpot)
                // a crate on my console: props never block a press
                string key = "slots|m" + slot + ".kC";
                var bp = c.Btn.PosOf(key);
                var eye = me.Position + Vec3.UnitY * (float)CasinoButtons.Eye;
                var crate = c.SpawnProp(Vec3.Lerp(eye, bp, 0.5f), new GdDict<string, object?> { ["name"] = "lab crate", ["size"] = 0.25, ["mass"] = 5.0, ["frozen"] = true });
                c.Btn.LabResetRate(1);
                m["crate_press"] = c.Btn.Press(1, "slots", "m" + slot + ".kC");
                gs.Despawn(crate.Eid);
                // a scratcher is its buyer's: a thief can't grab it or scratch it
                var thief0 = (PlayerBody)gs.PlayersByPeer[952];
                var card = c.Bar.SpawnCard(1, thief0.Position + new Vec3(0, -0.2f, 0), 1f, thief0.Position.Z - L.C.Z);
                m["card_touch_only"] = GdVar.Int(card.Meta.Get("touch_only", 0L));
                card.Velocity = Vec3.Zero;
                card.Teleport(thief0.Position + new Vec3(0, -0.4f, 0) + thief0.AimFlat * 0.5f);
                thief0.Scripted = true;
                m["thief_picks_card"] = thief0.LabGrabCandidate() == card;
                thief0.Scripted = false;
                long tc0 = c.ChipsOf(952);
                for (int k = 0; k < 3; k++)
                    c.Bar.Scratch(thief0, card);
                m["thief_scratched"] = (long)c.Bar.Cards[card.Eid].Shown;
                m["thief_chips"] = c.ChipsOf(952) - tc0;
                // a jackpot's spray is the winner's
                S.Spray.Clear();
                var winner = (PlayerBody)gs.PlayersByPeer[953];
                y.Respawn(winner, L.At(new Vec3(8, 1.0f, 9)));   // (across the room)
                S.SprayOut(slot, 160, 953);
                var thief = (PlayerBody)gs.PlayersByPeer[952];
                long c0 = c.ChipsOf(952);
                foreach (var ch in new List<(float X, float Z, long Chips, int Owner)>(S.Spray))
                {
                    thief.Position = L.At(new Vec3(ch.X, 0.9f, ch.Z));   // the bot walks over every sprayed chip
                    S.TickSpray();
                }
                m["spray_left"] = (long)S.Spray.Count;
                m["spray_thief"] = c.ChipsOf(952) - c0;
                long m0 = c.ChipsOf(953);
                S.Teardown();   // (the lobby closes: what's left is credited to the winner)
                m["spray_credited"] = c.ChipsOf(953) - m0;
                m["rec_before"] = c.Fair.RecOf(me);
                m["_out_at"] = lab.T;
                c.Btn.Drop(1);
            }
            else if (m.ContainsKey("_out_at") && !m.ContainsKey("touch_only_after") && lab.T > (double)m["_out_at"]! + 0.2)
            {
                var sb = (PlayerBody)gs.PlayersByPeer[951];
                m["touch_only_after"] = me.Meta.TryGetValue("touch_only", out var t) ? GdVar.Int(t) : 0L;
                m["apart_after"] = CasinoFair.Apart(me, sb);
                m["rec_after"] = c.Fair.RecOf(me) >= 0;
                y.Respawn(sb, me.Position + new Vec3(0.3f, 0, 0.85f));   // (from the side: not into the cabinet)
                m["_home2"] = me.Position;
                SlapAt(sb, me.Position);
                m["control_knocked"] = me.Knocked > 0.0;
                m["_ctl_at"] = lab.T;
            }
            else if (m.ContainsKey("_ctl_at") && lab.T > (double)m["_ctl_at"]! + 0.3)
            {
                var hd = me.Position - (Vec3)m["_home2"]!;
                hd.Y = 0;
                m["control_moved"] = Math.Round((double)hd.Length(), 2);
                var sp = (List<object?>)m["spin_presses"]!;
                lab.Ok = sp.TrueForAll(x => (string)x! == "") && (long)m["touch_only"]! == 1 && (bool)m["guarded"]! && (bool)m["apart_from_bot"]!
                    && (double)m["slap_knocked"]! == 0.0 && !(bool)m["grab_picks_me"]! && !(bool)m["grab_picks_me_aimed"]!
                    && (double)m["moved"]! < 0.12 && (double)m["knocked"]! == 0.0 && (bool)m["still_in"]! && (bool)m["still_mine"]! && (bool)m["stops_same"]!
                    && (bool)m["paid_right"]! && (string)m["crate_press"]! == ""
                    && (long)m["card_touch_only"]! == 1 && !(bool)m["thief_picks_card"]! && (long)m["thief_scratched"]! == 0 && (long)m["thief_chips"]! == 0
                    && (long)m["spray_left"]! == SlotsRules.SprayN && (long)m["spray_thief"]! == 0 && (long)m["spray_credited"]! == 160
                    && (long)m["touch_only_after"]! == 0 && !(bool)m["apart_after"]! && !(bool)m["rec_after"]! && (double)m["control_moved"]! > 0.3 && (bool)m["control_knocked"]!;
                lab.Done = true;
            }
        }, "spin_presses [\"\",\"\",\"\",\"\"], touch_only 1, guarded, apart_from_bot, slap_dv 0, slap_knocked 0, grab_picks_me false (both), moved 0.0, knocked 0, still_in, still_mine, stops_same, paid 1025 paid_right, crate_press \"\", card_touch_only 1, thief_picks_card false, thief_scratched 0, thief_chips 0, spray_left 16, spray_thief 0, spray_credited 160, rec_before 5, touch_only_after 0, apart_after false, rec_after false, control_knocked, control_moved 1.81, ok", prebuilt: true);
    }
}

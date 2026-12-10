using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-26: the server side of the world buttons, game.gd:3143-3170 (_yaw_n, _face_off, _box_step), 3188-3340
    /// (_bkey, on_button, take_box's rule, button_enabled, _clock_out_press, button_refused, on_hold, _board_tick,
    /// _window_near, _nope). The button nodes, take volumes and signs (_build_buttons 2988, _taker 3097, _takers_tick
    /// 3115, _sign 3133, _place_buttons 3174) are the engine's (card 36). The client half (button_lit 3343, button_label,
    /// button_chip, _hover_info, led_text) is <see cref="DeadlineText"/> (card 28). What a press does elsewhere goes
    /// through <see cref="DlSeams"/> (PayDoor .. UseTrap), as does the LED flash (engine).
    /// Golden: deadline_buttons/sessions (tools/port_export/deadline_buttons.gd); gate: DeadlineButtonsTests.Sessions.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:2978</summary>
        public static readonly Rgba BtnOk = new Rgba(0.55f, 1.0f, 0.55f);
        /// <summary>game.gd:2979</summary>
        public static readonly Rgba BtnChip = new Rgba(1.0f, 0.85f, 0.3f);
        /// <summary>game.gd:2980</summary>
        public static readonly Rgba BtnShort = new Rgba(1.0f, 0.4f, 0.3f);
        /// <summary>game.gd:2981</summary>
        public static readonly Rgba BtnDim = new Rgba(0.6f, 0.6f, 0.62f);
        /// <summary>game.gd:3300</summary>
        public const double RebuildR = 2.0;

        /// <summary>game.gd:2985 _cur_lid: the LED a refusal flashes on (the button being pressed now).</summary>
        public string CurLid = "";

        /// <summary>game.gd:3143-3145 out of a wall thing's face (yaw 0 = facing +z).</summary>
        public static Vector3 YawN(double yaw)
        {
            double a = GdMath.DegToRad(yaw);
            return new Vector3((float)Math.Sin(a), 0f, (float)Math.Cos(a));
        }

        /// <summary>game.gd:3149-3151 a step out from a wall thing, into the room.</summary>
        public static Vector2 FaceOff(double yaw)
        {
            double a = GdMath.DegToRad(yaw);
            return new Vector2((float)Math.Sin(a), (float)Math.Cos(a)) * 0.7f;
        }

        /// <summary>game.gd:3155-3170 one box's spin / offer timers (runs inside the gamble tick too).</summary>
        public void BoxStep(DlBox bx, double dt)
        {
            bx.T = bx.T + dt;
            switch (bx.State)
            {
                case "spin":
                    if (bx.T >= 4.0)
                    {
                        bx.T = 0.0;
                        if (bx.Item == "REDACTED")
                        {
                            Earn(bx.Owner, bx.Paid ?? DeadlineTables.BoxPrice);
                            Host.Announce("REDACTED", true);
                            bx.State = "moving";
                        }
                        else
                            bx.State = "offer";
                    }
                    break;
                case "offer":
                    if (bx.T >= 14.0)
                    {
                        bx.State = "idle";
                        bx.T = 0.0;
                    }
                    break;
            }
        }

        /// <summary>game.gd:3188-3189 the world-button key of a mode button.</summary>
        public static string BKey(string bid) => "m|" + bid;

        /// <summary>GDScript <c>int(parts[i])</c> on a button id part.</summary>
        static int Part(string[] parts, int i) => (int)GdVar.Int(parts[i]);

        /// <summary>game.gd:3193-3225 a press that passed reach, sight and rate.</summary>
        public void OnButton(int pid, string bid)
        {
            var s = S.Pl.Has(pid) ? S.Pl[pid] : null;
            var p = Host.Body(pid);
            if (s == null || p == null || s.St != DlSt.Up)
                return;
            var parts = bid.Split('.');
            CurLid = bid;
            switch (parts[0])
            {
                case "door": Seams.PayDoor(pid, Part(parts, 1)); break;
                case "wall": Seams.BuyWall(pid, Part(parts, 1)); break;
                case "perk": Seams.BuyPerk(pid, Part(parts, 1)); break;
                case "breaker":
                    if (!S.Power)
                        Seams.PowerOn(pid);
                    break;
                case "box": Seams.UseBox(pid, Part(parts, 1)); break;
                case "copier": Seams.UseCopier(pid); break;
                case "pa":
                    s.PaT = S.Now + 10.0;
                    Seams.Flash(pid, "m", "pa", "ON AIR", 10.0, BtnOk);
                    Host.Sound("kart_beep", new Vector3(0f, 2f, 10f), 1.0, 1.0);
                    break;
                case "safe": Seams.OpenSafe(pid); break;
                case "trap": Seams.UseTrap(pid, Part(parts, 1)); break;
                case "clockout": ClockOutPress(pid); break;
            }
            CurLid = "";
        }

        /// <summary>game.gd:3230-3241 take_box's rule: does a gun wait for pid in this machine now? (true: the engine
        /// answers with the machine's take volume, card 36; false: AABB(), not a take).</summary>
        public bool TakeBoxOn(int pid, string bid)
        {
            bool on = false;
            if (bid == "copier")
                on = S.Copier.State == "ready" && S.Copier.Owner == pid;
            else if (bid.StartsWith("box.", StringComparison.Ordinal))
            {
                var bx = BoxAt((int)GdVar.Int(GdStrings.GetSlice(bid, ".", 1)));
                on = bx != null && bx.State == "offer" && (bx.Owner == pid || bx.T >= 8.0);
            }
            return on;
        }

        /// <summary>game.gd:3244-3261</summary>
        public bool ButtonEnabled(int pid, string bid)
        {
            var s = S.Pl.Has(pid) ? S.Pl[pid] : null;
            if (s == null || s.St != DlSt.Up)
                return false;
            var parts = bid.Split('.');
            switch (parts[0])
            {
                case "door": return S.DoorPaid[Part(parts, 1)] >= 0;
                case "box": return BoxAt(Part(parts, 1)) != null;
                case "win": return S.Boards[Part(parts, 1)] < Floor.BoardsPerWindow;
                case "breaker": return !S.Power;
                case "clockout": return S.Stage == "elevator";
            }
            return true;
        }

        /// <summary>game.gd:3265-3275 CLOCK OUT inside the car.</summary>
        public void ClockOutPress(int pid)
        {
            if (S.Stage != "elevator")
                return;
            var p = Host.Body(pid)!;
            if (!InCab(p.Pos))
            {
                Seams.Nope(pid, "GET IN");
                return;
            }
            if (S.ElevatorT > DeadlineTables.ElClockout)
            {
                S.ElevatorT = DeadlineTables.ElClockout;
                ElWarned = true;
                Host.Sound("dl_el_leave", new Vector3(0f, 2.5f, 17f), 1.6, 1.0);
            }
            Seams.Flash(pid, "m", "clockout", "GOING DOWN", 3.0, BtnOk);
        }

        /// <summary>game.gd:3278-3282</summary>
        public void ButtonRefused(int pid, string bid, string why)
        {
            if (why != "disabled")
                return;
            if (bid.StartsWith("win.", StringComparison.Ordinal))
                Seams.Flash(pid, "m", bid, "FULL", 1.0, BtnOk);
        }

        /// <summary>game.gd:3286-3293 hold FIX on a window.</summary>
        public void OnHold(int pid, string bid, double dt)
        {
            if (!bid.StartsWith("win.", StringComparison.Ordinal))
                return;
            var s = S.Pl.Has(pid) ? S.Pl[pid] : null;
            int w = (int)GdVar.Int(GdStrings.GetSlice(bid, ".", 1));
            if (s == null || s.St != DlSt.Up)
                return;
            Seams.BoardTick(pid, s, w, dt);
        }

        /// <summary>game.gd:3301-3316 one board back every BOARD_T (+$10 up to BOARD_CAP a round).</summary>
        public void BoardTick(int pid, DlPlayer s, int w, double dt)
        {
            if (w < 0 || S.Boards[w] >= Floor.BoardsPerWindow)
                return;
            s.BoardT = s.BoardT + dt;
            s.BoardW = w;
            s.BoardAt = S.Now;
            if (s.BoardT >= DeadlineTables.BoardT)
            {
                s.BoardT = 0.0;
                S.Boards[w] += 1;
                S.StatBoards += 1;
                int pay = 0;
                if (s.BoardCash < DeadlineTables.BoardCap)
                {
                    s.BoardCash = s.BoardCash + 10;
                    pay = 10;
                    Earn(pid, 10);
                }
                Host.Board(w, S.Boards[w] - 1, pid, pay);
            }
        }

        /// <summary>game.gd:3320-3333 the window a player stands at (inside, within REBUILD_R) missing boards, or -1.</summary>
        public int WindowNear(Vector3 pos)
        {
            int best = -1;
            double bd = RebuildR;
            var p2 = new Vector2(pos.X, pos.Z);
            for (int w = 0; w < Floor.Windows.Length; w++)
            {
                if (S.Boards[w] >= Floor.BoardsPerWindow)
                    continue;
                var g = Floor.WindowGeo(w);
                Vector2 inside = g[0] - g[1] * 0.6f;
                double dd = p2.DistanceTo(inside);
                if (dd < bd && (p2 - g[0]).Dot(g[1]) < 0.3)
                {
                    bd = dd;
                    best = w;
                }
            }
            return best;
        }
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:3337-3339 _nope(pid, text): a refusal on the LED of the button being pressed (a short word),
        /// never a line on screen.</summary>
        public virtual void Nope(int pid, string text)
        {
            if (R.CurLid != "")
                Flash(pid, "m", R.CurLid, text, 1.4, DeadlineRules.BtnShort);
        }
        /// <summary>buttons.flash(pid, zone, bid, text, t, col) (world_buttons.gd: engine).</summary>
        public virtual void Flash(int pid, string zone, string bid, string text, double t, Rgba col) { }
        /// <summary>game.gd:3613 _pay_door (card 27).</summary>
        public virtual void PayDoor(int pid, int d) => R.PayDoor(pid, d);
        /// <summary>game.gd:3700 _buy_wall (card 27).</summary>
        public virtual void BuyWall(int pid, int i) => R.BuyWall(pid, i);
        /// <summary>game.gd:3661 _buy_perk (card 27).</summary>
        public virtual void BuyPerk(int pid, int i) => R.BuyPerk(pid, i);
        /// <summary>game.gd:3692 _power_on (card 27).</summary>
        public virtual void PowerOn(int by) => R.PowerOn(by);
        /// <summary>game.gd:2495 _use_box (card 24).</summary>
        public virtual void UseBox(int pid, int spot) => R.UseBox(pid, spot);
        /// <summary>game.gd:2535 _use_copier (card 24).</summary>
        public virtual void UseCopier(int pid) => R.UseCopier(pid);
        /// <summary>game.gd:2704 _open_safe (card 24).</summary>
        public virtual void OpenSafe(int pid) => R.OpenSafe(pid);
        /// <summary>game.gd _use_trap (card 25).</summary>
        public virtual void UseTrap(int pid, int i) => R.UseTrap(pid, i);
    }
}

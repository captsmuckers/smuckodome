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
        public static Vector3 YawN(double yaw) => throw new NotImplementedException();

        /// <summary>game.gd:3149-3151 a step out from a wall thing, into the room.</summary>
        public static Vector2 FaceOff(double yaw) => throw new NotImplementedException();

        /// <summary>game.gd:3155-3170 one box's spin / offer timers (runs inside the gamble tick too).</summary>
        public void BoxStep(DlBox bx, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3188-3189 the world-button key of a mode button.</summary>
        public static string BKey(string bid) => throw new NotImplementedException();

        /// <summary>game.gd:3193-3225 a press that passed reach, sight and rate.</summary>
        public void OnButton(int pid, string bid) => throw new NotImplementedException();

        /// <summary>game.gd:3230-3241 take_box's rule: does a gun wait for pid in this machine now? (true: the engine
        /// answers with the machine's take volume, card 36; false: AABB(), not a take).</summary>
        public bool TakeBoxOn(int pid, string bid) => throw new NotImplementedException();

        /// <summary>game.gd:3244-3261</summary>
        public bool ButtonEnabled(int pid, string bid) => throw new NotImplementedException();

        /// <summary>game.gd:3265-3275 CLOCK OUT inside the car.</summary>
        public void ClockOutPress(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:3278-3282</summary>
        public void ButtonRefused(int pid, string bid, string why) => throw new NotImplementedException();

        /// <summary>game.gd:3286-3293 hold FIX on a window.</summary>
        public void OnHold(int pid, string bid, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3301-3316 one board back every BOARD_T (+$10 up to BOARD_CAP a round).</summary>
        public void BoardTick(int pid, DlPlayer s, int w, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:3320-3333 the window a player stands at (inside, within REBUILD_R) missing boards, or -1.</summary>
        public int WindowNear(Vector3 pos) => throw new NotImplementedException();
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:3337-3339 _nope(pid, text): a refusal on the LED of the button being pressed.</summary>
        public virtual void Nope(int pid, string text) => throw new NotImplementedException();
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

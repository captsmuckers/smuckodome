using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using PS = SmuckoDome.Core.Casino.PoolTableShape;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The pool table on a player's own screen: the balls as this client plays the shot, the shooter's hands, the eyes behind the cue.
    /// - Mouse left and right (pad: left stick) turns the shot, {sprint} held turns it finely; mouse up and down (W / S) lifts the eye
    ///   from just behind the cue to over the table.
    /// - Power: hold {grab} and draw the mouse back, the cue slides back with it; push forward and it strikes, as hard as it was drawn.
    ///   Slowly forward only lets it in again; letting go puts it back. Pad: the right stick, back and then forward.
    /// - {slap} held moves the tip on the picture of the cue ball: above the middle follows, below draws, the sides give side.
    /// - Ball in hand: from above, the ball goes where you move it, {grab} puts it down, {use} picks it up again.
    /// - {crouch} puts the cue down when you're practicing: back to the slate. {jump} leaves.
    /// </summary>
    public sealed partial class PoolTable
    {
        /// <summary>The table here: the balls as they're drawn now, the rules as last sent.</summary>
        public readonly PoolGame C = new PoolGame();
        /// <summary>The next shot's number (the server's).</summary>
        public int CShot;
        public bool Seen;

        // ---- a shot played here
        double _playT;
        int _evN;
        bool _playing, _mineShot;
        long _wantHash;
        bool _hashKnown;
        (int Shot, long[] Pack, long[] Rules, string Why)? _after;
        /// <summary>(labs) shots played here, those that came out different from the server's, tables taken as sent.</summary>
        public int Played, Wrong, Tables;
        public bool Playing => _playing;

        // ---- the aim (mine, or the shooter's as sent)
        double _ax, _ay = 1, _pull, _side, _up, _hx, _hy;
        double _rax, _ray = 1, _rpull, _rside, _rup, _rhx, _rhy;
        double _peak, _drawn, _flick;
        bool _placing, _held, _fresh;
        double _eye = 0.12, _sendT;
        string _sentAim = "";
        float _sinceStrike = 99f;
        Vec3 _camAt, _camTo;
        bool _camOn;
        double _orbit, _tilt = 0.6;
        public bool Placing => _placing;
        public (double X, double Y) AimDir => (_ax, _ay);
        public double Pull => _pull;
        public (double Side, double Up) Tip => (_side, _up);

        /// <summary>The place that shoots now, as this client knows it.</summary>
        public int CShooter => V.Stage == DuelStage.Practice ? V.Practiser : C.Turn;
        bool InGame => V.Stage == DuelStage.Practice || V.Stage == DuelStage.Play;
        /// <summary>It's my shot, and the balls are still.</summary>
        public bool MyShot => Seen && AtIt && InGame && Mine == CShooter && !_playing && C.Winner < 0;

        // ------------------------------------------------------------------ the server's word

        static long[] Longs(object? o)
        {
            if (!(o is IList l))
                return Array.Empty<long>();
            var a = new long[l.Count];
            for (int i = 0; i < a.Length; i++)
                a[i] = I(l[i]);
            return a;
        }

        protected override void GameMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_table" when a.Count >= 4:
                {
                    var t = ((int)I(a[0]), Longs(a[1]), Longs(a[2]), a[3] as string ?? "");
                    if (t.Item2.Length != PoolSim.N * 2 || t.Item3.Length < 8)
                        return;
                    if (_playing && t.Item1 > CShot && (_hashKnown || !_mineShot))
                        _after = t;   // (once my balls are still too)
                    else
                        Lay(t);
                    break;
                }
                case "_c_shot" when a.Count >= 5:
                {
                    int shot = (int)I(a[0]);
                    var start = Longs(a[1]);
                    var wire = Longs(a[2]);
                    if (start.Length != PoolSim.N * 2 || wire.Length != 5)
                        return;
                    _wantHash = I(a[3]);
                    _hashKnown = true;
                    if (_playing && _mineShot && shot == CShot)
                        return;   // (my own, under way since I struck it)
                    if (_after is { } af)
                    {
                        _after = null;
                        Lay(af);
                    }
                    CShot = shot;
                    C.Sim.Unpack(start);
                    Go(PoolShot.Unpack(wire), false);
                    double since = F(a[4]);
                    if (since > 0.5)
                        Advance(since, true);   // (somebody who has just come down: to where the shot is now, without a sound)
                    break;
                }
                case "_c_aim" when a.Count >= 8:
                    if (I(a[0]) != CShot || AtIt && Mine == CShooter)
                        return;
                    _rax = F(a[1]); _ray = F(a[2]); _rpull = F(a[3]); _rside = F(a[4]); _rup = F(a[5]); _rhx = F(a[6]); _rhy = F(a[7]);
                    break;
            }
        }

        /// <summary>The table as the server has it.</summary>
        void Lay((int Shot, long[] Pack, long[] Rules, string Why) t)
        {
            int turn = C.Turn;
            Tables++;
            _playing = false;
            CShot = t.Shot;
            C.Sim.Unpack(t.Pack);
            C.UnpackRules(t.Rules);
            Seen = true;
            _hx = _rhx = C.Sim.X[0];
            _hy = _rhy = C.Sim.Y[0];
            _pull = _rpull = _peak = 0;
            _side = _up = _rside = _rup = 0;
            _sentAim = "";
            _fresh = true;
            _placing = C.InHand;
            _sinceStrike = 99f;
            Laid(t.Why);
            if (t.Why == "rack" || turn != C.Turn || C.InHand)
                FaceABall();
            if (Dedicated)
                return;
            if (t.Why == "rack")
                AudioSystem.At("pl_rack", W(0, PS.Foot), 0.5);
            else if (t.Why == "clock")
                AudioSystem.At("clunk", W(0, 0), 0.3, 0.8);
        }

        /// <summary>A new shooter looks at the nearest ball they may hit.</summary>
        void FaceABall()
        {
            double best = 1e9;
            (double X, double Y) d = (0, 1);
            for (int i = 1; i < PoolSim.N && !C.Break; i++)
                if (C.Legal(C.Turn, i))
                {
                    double dx = C.Sim.X[i] - C.Sim.X[0], dy = C.Sim.Y[i] - C.Sim.Y[0], l = dx * dx + dy * dy;
                    if (l < best && l > 1e-6) { best = l; d = (dx / Math.Sqrt(l), dy / Math.Sqrt(l)); }
                }
            (_ax, _ay) = d;
            (_rax, _ray) = d;
        }

        // ------------------------------------------------------------------ playing a shot here

        void Go(PoolShot s, bool mine)
        {
            _playing = true;
            _mineShot = mine;
            _playT = 0;
            _evN = 0;
            _sinceStrike = 0f;
            if (!mine)
            {
                (_rax, _ray) = (s.Dx, s.Dy);
                _rside = s.Side;
                _rup = s.Up;
            }
            _struck = s;
            _begun = false;
            _raceT = 0;
            Launched();
        }
        PoolShot _struck;
        bool _begun;
        double _raceT;

        /// <summary>The shot on by dt; quiet: catching up.</summary>
        void Advance(double dt, bool quiet)
        {
            _playT += dt;
            if (!_begun)
            {
                if (_playT < Stroke)
                    return;
                _begun = true;
                C.Sim.Strike(_struck);
                if (!quiet && !Dedicated)
                    AudioSystem.At("pl_cue", W(C.Sim.X[0], C.Sim.Y[0]), 0.2 + 0.5 * _struck.Speed / PoolShot.MaxSpeed, 1.05 - 0.02 * _struck.Speed);
            }
            bool still = false;
            int most = quiet ? int.MaxValue : 120;   // (a long hitch is caught up over the next frames)
            while (C.Sim.Steps * PoolSim.Dt < _playT - Stroke && most-- > 0)
            {
                if (!C.Sim.Step())
                {
                    still = true;
                    break;
                }
                if (!quiet)
                    Turn3(PoolSim.Dt);
                for (; _evN < C.Sim.Events.Count; _evN++)
                    Heard(C.Sim.Events[_evN], quiet);
            }
            if (!still && C.Sim.Moving)
                return;
            // the balls are still here: the same as there?
            if (_hashKnown)
                Settled();
            else if ((_raceT += dt) > 3.0)
                Settled();   // (the server never said: it will)
        }

        void Settled()
        {
            if (!_playing)
                return;
            _playing = false;
            Played++;
            if (_hashKnown && C.Sim.Hash() != _wantHash)
            {
                Wrong++;
                Debug.LogWarning("pool: a shot came out different here (" + C.Sim.Hash() + ", there " + _wantHash + "); taking the server's table");
            }
            _hashKnown = false;
            if (_after is { } t)
            {
                _after = null;
                Lay(t);
            }
        }

        void Heard(PoolSim.Event e, bool quiet)
        {
            if (e.Kind == PoolEv.Pot)
                Dropped(e.A, e.B, quiet);
            if (quiet || Dedicated)
                return;
            double x = C.Sim.X[e.A], y = C.Sim.Y[e.A];
            if (e.Kind == PoolEv.Pot)
                AudioSystem.At("pl_pocket", W(PS.Pockets[e.B].X, PS.Pockets[e.B].Y), 0.35 + Math.Min(0.4, e.V * 0.12));
            else if (e.V > 0.05)
            {
                // (loudness by how hard; a soft click is duller too)
                double k = Math.Min(1.0, e.V / 5.0);
                if (e.Kind == PoolEv.Ball)
                    AudioSystem.At("pl_ball", W(x, y), 0.05 + 0.6 * Math.Pow(k, 0.8), 0.9 + 0.12 * k);
                else
                    AudioSystem.At("pl_cushion", W(x, y), 0.06 + 0.5 * k, 0.95 + 0.1 * k);
            }
        }

        // ------------------------------------------------------------------ every frame (client)

        public override void ClientTick(double dt)
        {
            if (Dedicated)
            {
                if (_playing)
                    Advance(dt, true);
                return;
            }
            _sinceStrike += (float)dt;
            if (_playing)
                Advance(dt, false);
            if (!InGame && _placing)
                _placing = false;
            if (MyShot)
                Handle(dt);
            else
            {
                _held = _grabWas = false;
                _fresh = true;
                float k = 1f - Mathf.Exp(-14f * (float)dt);
                if (!(AtIt && Mine == CShooter))
                {
                    // the shooter's aim as they show it, eased
                    _ax += (_rax - _ax) * k; _ay += (_ray - _ay) * k;
                    _pull += (_rpull - _pull) * k; _side += (_rside - _side) * k; _up += (_rup - _up) * k;
                    _hx += (_rhx - _hx) * k; _hy += (_rhy - _hy) * k;
                    if (InGame && C.InHand && !_playing && C.Sim.On[0])
                    {
                        C.Sim.X[0] = _hx;
                        C.Sim.Y[0] = _hy;
                    }
                }
                if (AtIt && InGame && Hands() is GameControls c)
                    LookRound(c, dt);
            }
            if (!_playing && C.Winner < 0 && V.Stage == DuelStage.Play && !V.Waits)
                C.Clock = Math.Max(0, C.Clock - dt);
            SlatesTick();
            Fold((float)dt);
            HeadOff(_armsFor > 0f && Casino.CamBy == Id);
            Show((float)dt);
        }

        bool _grabWas;

        static Vector2 Mouse2()
        {
            var m = Mouse.current;
            if (m == null)
                return Vector2.zero;
            var d = m.delta.ReadValue();
            return d.magnitude > 160f ? d.normalized * 160f : d;
        }

        static double Clamp01(double v) => Math.Max(0, Math.Min(1, v));
        static float Curve(float v) => v * Mathf.Abs(v);

        /// <summary>My hands on the cue (or on the ball).</summary>
        void Handle(double dt)
        {
            var c = Hands();
            if (c == null)
            {
                _pull = _peak = 0;
                _held = false;
                return;
            }
            var mouse = Mouse2();
            var left = c.Move.ReadValue<Vector2>();
            var right = c.Look.ReadValue<Vector2>();
            bool grab = c.Grab.IsPressed(), just = grab && !_grabWas;
            _grabWas = grab;
            if (_fresh)
            {
                // (the click that got me here isn't a shot)
                if (grab)
                    return;
                _fresh = false;
                just = false;
            }
            if (V.Stage == DuelStage.Practice && c.Crouch.WasPressedThisFrame())
            {
                Ask("s_end", Delivery.Reliable);
                return;
            }
            bool fine = c.Sprint.IsPressed();
            if (C.InHand && c.Use.WasPressedThisFrame())
                _placing = !_placing;
            if (_placing)
            {
                PlaceBall(mouse, left + right, fine, just, dt);
                SendAim(dt);
                return;
            }
            bool spin = c.Slap.IsPressed();
            if (spin)
            {
                _side += mouse.x * 0.0022 + left.x * 0.7 * dt;
                _up += mouse.y * 0.0022 + left.y * 0.7 * dt;
                double o = Math.Sqrt(_side * _side + _up * _up);
                if (o > PoolShot.MaxOff) { _side *= PoolShot.MaxOff / o; _up *= PoolShot.MaxOff / o; }
            }
            else if (!grab)
            {
                double turn = mouse.x * (fine ? 0.012 : 0.09) + Curve(left.x) * (fine ? 7 : 75) * dt;
                Turn(turn);
                _eye = Clamp01(_eye + mouse.y * 0.0022 + left.y * 0.7 * dt);
            }
            Cue(grab && !spin, just, mouse.y, right.y, dt);
            SendAim(dt);
        }

        /// <summary>The shot turned right by this many degrees, seen from behind it.</summary>
        void Turn(double deg)
        {
            if (deg == 0)
                return;
            double a = -deg * Math.PI / 180.0, s = Math.Sin(a), k = Math.Cos(a);
            (_ax, _ay) = (_ax * k - _ay * s, _ax * s + _ay * k);
            double l = Math.Sqrt(_ax * _ax + _ay * _ay);
            _ax /= l;
            _ay /= l;
        }

        /// <summary>Back and forward: the mouse's way while the button is held, or the right stick. A quick push strikes with as much as it was
        /// drawn back; a slow one only lets the cue in.</summary>
        void Cue(bool held, bool just, float my, float stick, double dt)
        {
            if (just)
                _pull = _peak = _flick = 0;
            bool pad = InputDevices.UsingPad;
            double was = _pull;
            if (held && !pad)
            {
                _held = true;
                _pull = Clamp01(_pull - my * 0.0036);
                // the hand's speed over the last few hundredths, in cue-lengths a second
                _flick += ((_pull - was) / Math.Max(dt, 1e-3) - _flick) * (1 - Math.Exp(-dt * 40));
                if (_pull > _peak)
                {
                    _peak = _pull;
                    _drawn = 0;
                }
                else if ((_drawn += dt) > 0.6 && _pull < _peak)
                    _peak = Math.Max(_pull, _peak - dt * 1.5);   // (eased back in, slowly: that's the draw now)
                if (_peak > 0.03 && was > _pull && (_flick < -1.6 || _pull <= 0.001))
                {
                    if (_flick < -0.45 || _peak < 0.15)
                        Strike(_peak);
                    else
                        _peak = 0;
                }
                return;
            }
            if (pad)
            {
                double want = Math.Max(0, -stick);
                if (stick > 0.45f && _peak > 0.05 && _drawn < 0.35)
                {
                    Strike(_peak);
                    return;
                }
                _drawn += dt;
                if (want >= _pull - 0.02 && want > 0.02)
                {
                    _pull = want;
                    _peak = want;
                    _drawn = 0;
                }
                else
                {
                    _pull = Math.Max(want, _pull - dt * 3.5);   // (let go: the cue comes back in)
                    if (_drawn > 0.35)
                        _peak = _pull;
                }
                return;
            }
            if (_held)
            {
                _held = false;   // (the button up: not this one)
                _peak = 0;
            }
            _pull = Math.Max(0, _pull - dt * 4);
        }

        /// <summary>The speed for a draw (0..1): gentle at first, all of it at the end.</summary>
        public static double SpeedOf(double pull) => 0.25 + (PoolShot.MaxSpeed - 0.25) * Math.Pow(Clamp01(pull), 1.8);

        void Strike(double pull)
        {
            _held = false;
            _pull = _peak = 0;
            var wire = new PoolShot { Dx = _ax, Dy = _ay, Speed = SpeedOf(pull), Side = _side, Up = _up }.Pack();
            long x = (long)Math.Round(C.Sim.X[0] / PoolSim.Grid), y = (long)Math.Round(C.Sim.Y[0] / PoolSim.Grid);
            _hashKnown = false;
            _strikeFrom = pull;
            int shot = CShot;
            C.Sim.Unpack(C.Sim.Pack());   // (from the grid, as the server will)
            Go(PoolShot.Unpack(wire), true);
            Ask("s_shot", Delivery.Reliable, (long)shot, x, y, wire[0], wire[1], wire[2], wire[3], wire[4]);
        }
        double _strikeFrom;

        /// <summary>Labs: the ball put down, the shot played, as my hands would.</summary>
        public void LabPlace(double x, double y)
        {
            var (px, py) = C.Sim.Nearest(0, x, y, C.Break ? PS.Head : double.PositiveInfinity);
            C.Sim.Put(0, px, py);
            _placing = false;
        }
        public void LabShoot(double dx, double dy, double pull, double side = 0, double up = 0)
        {
            _placing = false;
            double l = Math.Sqrt(dx * dx + dy * dy);
            (_ax, _ay, _side, _up) = (dx / l, dy / l, side, up);
            Strike(pull);
        }

        /// <summary>Ball in hand: over the table, the ball under my hand; it won't go on another ball or off the cloth.</summary>
        void PlaceBall(Vector2 mouse, Vector2 stick, bool fine, bool click, double dt)
        {
            double k = fine ? 0.25 : 1.0;
            double x = C.Sim.X[0] + (mouse.x * 0.0011 + Curve(stick.x) * 0.9 * dt) * k, y = C.Sim.Y[0] + (mouse.y * 0.0011 + Curve(stick.y) * 0.9 * dt) * k;
            var (px, py) = C.Sim.Nearest(0, x, y, C.Break ? PS.Head : double.PositiveInfinity);
            if (C.MayPlace(px, py))
                C.Sim.Put(0, px, py);
            _hx = C.Sim.X[0];
            _hy = C.Sim.Y[0];
            if (!click)
                return;
            _placing = false;
            _fresh = true;
            FaceABall();
            AudioSystem.At("pl_ball", W(_hx, _hy), 0.06, 0.8);
        }

        void SendAim(double dt)
        {
            _sendT -= dt;
            if (_sendT > 0)
                return;
            _sendT = 1.0 / 15.0;
            string s = _ax.ToString("0.0000") + _ay.ToString("0.0000") + _pull.ToString("0.00") + _side.ToString("0.00") + _up.ToString("0.00") + C.Sim.X[0].ToString("0.000") + C.Sim.Y[0].ToString("0.000");
            if (s == _sentAim)
                return;
            _sentAim = s;
            Ask("s_aim", Delivery.UnreliableOrdered, _ax, _ay, _pull, _side, _up, C.Sim.X[0], C.Sim.Y[0]);
        }

        // ------------------------------------------------------------------ the eyes

        void LookRound(GameControls c, double dt)
        {
            var m = Mouse2();
            var s = c.Look.ReadValue<Vector2>();
            _orbit += m.x * 0.16 + s.x * 110 * dt;
            _tilt = Clamp01(_tilt - m.y * 0.002 - s.y * 0.8 * dt);
        }

        public override CasinoFocus? FocusXf(IPlayer me)
        {
            if (Mine < 0 || Btn.At?.Tid != Id)
            {
                _camOn = _arms = false;
                _armsFor = 0f;
                return null;
            }
            if (!InGame && !(_playing || V.Stage == DuelStage.Over) || !Seen)
            {
                _camOn = _arms = false;
                _armsFor = 0f;
                return SlateView(Mine);
            }
            var d = Dir(_ax, _ay);
            Vec3 at, to;
            bool arms = false;
            bool shooter = Mine == CShooter;
            _arrived = me is SmuckoDome.Game.Entities.PlayerBody mb && Vec3.Distance(new Vec3(mb.Position.X, 0, mb.Position.Z), Flat0(Stance(C.Sim.X[0], C.Sim.Y[0], _ax, _ay).Foot)) < 0.3f;
            float e = (float)_eye;
            if (V.Stage == DuelStage.Over || !shooter)
            {
                // watching: from my side, turning round the table as I look
                float a = (Mine == 0 ? -90f : 90f) + (float)_orbit, r = 1.75f, h = 0.75f + 0.75f * (float)_tilt;
                float ar = a * MathF.PI / 180f;
                at = W(0, 0) + new Vec3(MathF.Sin(ar) * r * 0.95f, h, -MathF.Cos(ar) * r * 1.05f);
                to = W(0, 0);
            }
            else if (_placing && !_playing)
            {
                at = W(0, -PS.HalfL * 0.92, 1.35);
                to = W(0, C.Break ? -0.25 : 0.05);
            }
            else
            {
                var cue = W(C.Sim.On[0] && !_playing ? C.Sim.X[0] : _shotX, C.Sim.On[0] && !_playing ? C.Sim.Y[0] : _shotY, PS.R);
                if (!_playing)
                {
                    _shotX = C.Sim.X[0];
                    _shotY = C.Sim.Y[0];
                }
                float up = _playing ? MathF.Max(e, 0.42f) : e;   // (the head comes up to watch it run)
                at = cue - d * (0.68f - 0.14f * up) + Vec3.UnitY * (0.32f + 1.2f * up);
                to = cue + d * (0.10f + 0.36f * up) - Vec3.UnitY * 0.02f;
                // down on the shot my own arms are in the picture; not when I lean in from the side or the ball is so near the rail that my eyes
                // are over my own back: then my sleeves would hang across it
                var st = Stance(C.Sim.X[0], C.Sim.Y[0], _ax, _ay);
                arms = !_playing && e < 0.35f && _arrived && Vec3.Dot(st.Facing, d) > 0.97f && Vec3.Dot(Flat0(cue) - Flat0(st.Foot), d) > 0.85f;
            }
            float dt = Time.deltaTime, k = _camOn ? 1f - MathF.Exp(-(MyShot && !_placing && _settle > 0.7f ? 28f : 5.5f) * dt) : 1f;
            _settle = Vec3.Distance(_camAt, at) < 0.05f ? _settle + dt : MyShot && !_placing ? _settle : 0f;
            _camAt = _camOn ? Vec3.Lerp(_camAt, at, k) : at;
            _camTo = _camOn ? Vec3.Lerp(_camTo, to, k) : to;
            _camOn = true;
            _armsFor = arms ? _armsFor + dt : 0f;   // (not for the instant the aim sweeps past where I stand; my head is off before they show)
            _arms = arms && _settle > 0.15f && _armsFor > 0.25f;
            return new CasinoFocus { Pos = _camAt, Fw = Vec3.Normalize(_camTo - _camAt), HideMe = shooter && !_arms, Near = _arms ? 0.10f : 0f, Key = "table" };
        }
        static Vec3 Flat0(Vec3 v) => new Vec3(v.X, 0, v.Z);
        bool _arms, _arrived;
        double _shotX, _shotY;
        float _settle, _armsFor;

        protected override string GoLabel(bool alone) => alone ? "Practice" : "Play";
        public override SmuckoDome.Game.Modes.TabCardData? OwnCard() => new SmuckoDome.Game.Modes.TabCardData
        {
            Id = "casino:pool", Title = "SMUCKO'S  \u00b7  POOL", Team = "Casino", How = HowTo!, Goal = "8-ball at LILITH'S table: alone for practice, or for two, for fun or for chips. The winner takes both stakes.",
            Tip = "Walk away from a game and you have twenty seconds to come back. Then the pot is theirs.",
        };
        public override List<string>? HowTo => new List<string>
        {
            "{grab} the table for a place at it. The small brass buttons set the stake; both press Play. Alone: Practice.",
            "Aim with the mouse (left stick), {sprint} for fine. Hold {grab}, draw the mouse back, push: that's the shot (pad: right stick back, then forward).",
            "Hold {slap} to choose where the tip meets the ball. Cue ball in hand: {grab} puts it down, {use} picks it up.",
            "Solids or stripes, then the 8. White down, wrong ball first or 45 seconds gone: the other one gets the cue ball in hand. {crouch} ends a practice, {jump} leaves.",
        };
    }
}

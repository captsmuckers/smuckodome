using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using W = SmuckoDome.Core.Casino.WheelRules;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/wheel.gd (P4-CAS-30, over Core <see cref="WheelRules"/>): THE BIG SPIN, an upright carnival money
    /// wheel on the west wall and in front of it the STAND, a console of machine buttons. Type a bet on its keypad (10 to 250),
    /// then press a segment (2x, 4x, 6x, GRANDMA 12x, SMUCK 24x) to put that bet on it (again for more, up to 500 riding). SPIN
    /// is pressed by players with chips riding (fair play: nobody cuts anyone's betting short): once everyone riding has
    /// pressed it, it spins; else the first press starts LAST_CALL seconds of last bets (their LEDs say so), then it spins.
    /// The server picks a random speed (nobody can aim it): one "_c_spin" {start angle, speed, t0}; every client plays the
    /// same 1D spin (constant friction) and the server already knows the segment. A win pays the segment's multiple; GRANDMA
    /// buys everyone at the wheel a drink. The disc, its wedges and their labels, and the flapper are the PC's view (the marquee's name and the stand's labels are drawn here)
    /// (it reads <see cref="ShownAngle"/>, <see cref="Cs"/>, <see cref="Mine"/>); here a placeholder disc turns.
    /// </summary>
    public sealed class SpinTable : CasinoTable
    {
        public const string Tid = "spin";
        public override string Id => Tid;
        /// <summary>wheel.gd:123-127: the wheel faces +X from the west wall; the stand's console, out from it.</summary>
        public const float Out = 1.0f, StandDx = 2.3f, DeskW = 1.7f, DeskDepth = 0.5f;
        public const double TiltDeg = 30.0;
        static readonly float[] SegZ = { 0.07f, -0.105f, -0.28f, -0.455f, -0.63f };
        /// <summary>wheel.gd:23-24 SEGS colours (the view's wedges, the segment buttons).</summary>
        public static readonly Rgba[] SegCol = { new Rgba(0.97f, 0.95f, 0.88f), new Rgba(0.12f, 0.42f, 1.0f), new Rgba(1.0f, 0.42f, 0.08f), new Rgba(1.0f, 0.75f, 0.05f), new Rgba(1.0f, 0.1f, 0.5f) };

        /// <summary>Segment index for each of the 25 slots round the wheel.</summary>
        public readonly List<int> Layout = new List<int>(W.Order);
        public readonly List<WheelBet> Bets = new List<WheelBet>();
        public string Phase = "bets";
        public double Timer, Angle, SpinSpeed;
        public int Result = -1, Spinner;
        public readonly HashSet<int> ReadyToSpin = new HashSet<int>();
        /// <summary>Last bets: seconds left (-1 = no SPIN pressed yet).</summary>
        public double CallT = -1.0;
        public int Spins, Grandmas, Fell;
        GodotRng _rng = new GodotRng(1);
        bool _dirty = true;
        double _refresh;
        readonly GdDict<int, string> _mineSent = new GdDict<int, string>();
        /// <summary>The stand's keypad (every peer).</summary>
        public CasinoKeypad Kp = null!;

        public SpinTable()
        {
            Steps = Array.Empty<long>();
            BetMin = W.MinBet;
            BetMax = W.MaxBet;
            Limit = W.Limit;
        }

        public override string PlayName() => Help.Tables.TryGetValue(Id, out var h) ? h.Name : base.PlayName();

        // ------------------------------------------------------------------ the stand's geometry (world, Godot space)

        /// <summary>wheel.gd:132-133 stand_pos: the console top (centre).</summary>
        public static Vec3 StandPos() => L.At(new Vec3(CasinoRoom.Spin.X + Out * StandDx, 0.95f, CasinoRoom.Spin.Z));

        /// <summary>wheel.gd:137-139 at_stand: standing in front of the stand (casino_layout zone "spin", Godot area 276).</summary>
        public static bool AtStand(Vec3 pos)
        {
            var d = pos - StandPos();
            return d.X * Out > 0.35f && d.X * Out < 1.6f && Math.Abs(d.Z) < DeskW * 0.5f + 0.3f && d.Y < 1.2f;
        }

        static float Rad(double deg) => (float)(deg * Math.PI / 180.0);
        public static Vec3 DeskN() => new Vec3(Out * MathF.Sin(Rad(TiltDeg)), MathF.Cos(Rad(TiltDeg)), 0);
        /// <summary>Along the desk, toward the player.</summary>
        public static Vec3 DeskD() => new Vec3(Out * MathF.Cos(Rad(TiltDeg)), -MathF.Sin(Rad(TiltDeg)), 0);
        /// <summary>wheel.gd:151-152 on_desk: u toward the player, z across (+Z is the player's left).</summary>
        public static Vec3 OnDesk(float u, float z) => StandPos() + DeskD() * u + new Vec3(0, 0, z * Out);

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>The placeholder disc (turns about the room's X axis; the PC's view replaces it).</summary>
        public Transform? Disc;

        /// <summary>wheel.gd:158-216 _stand + build: the stand's collider, keypad, LED, presets, the five segment buttons and SPIN;
        /// a placeholder console, wheel and marquee.</summary>
        public override void Build()
        {
            var n = DeskN();
            var d = DeskD();
            var across = new Vec3(0, 0, -Out);
            var c = StandPos();
            Bld.Collider(Root, new Vec3(0.45f, 0.8f, DeskW), c + new Vec3(-Out * 0.05f, -0.55f, 0));
            Kp = new CasinoKeypad(Btn, this, "", W.MinBet, W.MaxBet, W.Bet);
            Kp.BuildKeys(Root, OnDesk(-0.138f, 0.75f) + n * 0.002f, across, d, n, 0.08f, 0.092f);
            Kp.BuildLed(Root, OnDesk(-0.07f, 0.42f) + n * 0.001f, -d, n, 0.17f, 0.2f);
            Kp.BuildPresets(Root, OnDesk(-0.138f, 0.25f), across, d, n, 0.08f, 0.092f);
            for (int k = 0; k < W.SegNames.Length; k++)
            {
                string nm = W.SegNames[k];
                Btn.Add(this, "seg" + k, Root, WorldButtonPose.Face(OnDesk(-0.075f, SegZ[k]), n, -d), new ButtonOptions
                {
                    Glyph = W.SegMults[k] + "x", Label = "BET ON " + (nm.Length > 3 ? nm : W.SegMults[k] + "x"), Color = SegCol[k],
                    Size = new Vec3(0.15f, 0.045f, 0.15f), GlyphH = 0.06,
                });
            }
            Btn.Add(this, "spin", Root, WorldButtonPose.Face(OnDesk(0.13f, -0.28f), n, -d), new ButtonOptions
            {
                Glyph = "SPIN", Label = "SPIN BUTTON", Color = new Rgba(0.35f, 0.9f, 0.25f), Size = new Vec3(0.72f, 0.06f, 0.14f), GlyphH = 0.08,
            });
            if (!Bld.Draws)
                return;
            float tilt = -(float)TiltDeg * Out;   // (the desk's +Y turned toward the player, +X)
            Bld.Box(Root, new Vec3(DeskDepth, 0.05f, DeskW), c - n * 0.025f, Lighter(CasinoRoom.Panel, 0.1f), new Vec3(0, 0, tilt), false);
            Bld.Box(Root, new Vec3(0.42f, 0.78f, DeskW - 0.04f), c + new Vec3(-Out * 0.04f, -0.56f, 0), CasinoRoom.Panel, default, false);
            Bld.Box(Root, new Vec3(0.44f, 0.04f, DeskW), c + new Vec3(-Out * 0.04f, -0.93f, 0), CasinoRoom.Brass, default, false);
            // wheel.gd:163-185: the segment names over their buttons, and my chips on each one under them
            var face = WText.Facing(n.ToUnity(), (-d).ToUnity());
            for (int k = 0; k < W.SegNames.Length; k++)
            {
                string nm = W.SegNames[k];
                var l = Bld.LabelText(Root, nm.Length > 3 ? nm : "pays " + W.SegMults[k] + "x", OnDesk(-0.212f, SegZ[k]) + n * 0.003f, 40, SegCol[k].Lightened(0.35),
                    false, 0.028 / 40.0, 6, new Rgba(0.1f, 0.05f, 0.03f), 0.0, false);
                if (l != null)
                    l.transform.localRotation = face;
                var rl = Bld.LabelText(Root, "", OnDesk(0.017f, SegZ[k]) + n * 0.003f, 40, new Rgba(1, 0.9f, 0.45f), false, 0.026 / 40.0, 6,
                    new Rgba(0.1f, 0.05f, 0.03f), 0.0, false);
                if (rl != null)
                    rl.transform.localRotation = face;
                _ridingT.Add(rl);
            }
            // the wheel (wheel.gd:193 + 208-267 _placeholder): a root at the wheel turned to face +X when OUT > 0, the backboard,
            // the disc (its coloured wedges, brass dividers and rim pegs, each wedge's multiplier and name, the hub) and
            // the flapper on top. Built in the placeholder's own (Godot) frame, so the disc turns as Godot's does.
            var w = L.At(CasinoRoom.Spin);
            var root = new GameObject("BigSpin").transform;
            root.SetParent(Root, false);
            root.localPosition = w.ToUnity();
            root.localRotation = Bld.EulerDeg(new Vec3(0, Out > 0f ? 180f : 0f, 0));
            Bld.Box(root, new Vec3(0.15f, 4.0f, 0.3f), new Vec3(0.1f, 0, 0), CasinoRoom.Panel, default, false);
            var disc = new GameObject("Disc").transform;
            disc.SetParent(root, false);
            float sr = CasinoRoom.SpinR;
            int nseg = Layout.Count;
            Bld.Cyl(disc, sr, 0.12, new Vec3(-0.1f, 0, 0), new Rgba(0.2f, 0.12f, 0.08f), new Vec3(0, 0, 90), false);
            float r0 = 0.42f, r1 = sr * 0.97f;
            var mb = new SmuckoDome.Game.World.MeshBuilder();
            for (int k = 0; k < nseg; k++)
            {
                var col = SegCol[Layout[k]];
                for (int j = 0; j < 4; j++)   // 4 strips per slot so the rim is round
                {
                    double a0 = Math.PI * 2 * (k + j / 4.0) / nseg, a1 = Math.PI * 2 * (k + (j + 1) / 4.0) / nseg;
                    Vec3 P(double a, float r) => new Vec3(-0.17f, (float)Math.Cos(a) * r, (float)Math.Sin(a) * r);
                    var nrm = new Vec3(-1, 0, 0);
                    int i0 = mb.Vertex(P(a0, r0), col, nrm), i1 = mb.Vertex(P(a0, r1), col, nrm), i2 = mb.Vertex(P(a1, r1), col, nrm), i3 = mb.Vertex(P(a1, r0), col, nrm);
                    mb.Tri(i0, i1, i2);
                    mb.Tri(i0, i2, i3);
                }
            }
            mb.Commit(disc, "face");
            for (int k = 0; k < nseg; k++)
            {
                double a = Math.PI * 2 * k / nseg;
                var dir = new Vec3(0, (float)Math.Cos(a), (float)Math.Sin(a));
                float ad = (float)(a * 180.0 / Math.PI);
                Bld.Box(disc, new Vec3(0.03f, r1 - r0, 0.025f), new Vec3(-0.19f, 0, 0) + dir * (r0 + r1) * 0.5f, CasinoRoom.Brass, new Vec3(ad, 0, 0), false);   // (_on_face(a): a turn about x)
                Bld.Cyl(disc, 0.03, 0.12, new Vec3(-0.24f, 0, 0) + dir * (sr - 0.04f), CasinoRoom.Brass, new Vec3(0, 0, 90), false);
                int sg = Layout[k];
                double mid = Math.PI * 2 * (k + 0.5) / nseg;
                var mdir = new Vec3(0, (float)Math.Cos(mid), (float)Math.Sin(mid));
                var ink = sg == 0 ? new Rgba(0.1f, 0.05f, 0.05f) : new Rgba(1, 1, 0.96f);
                bool big = W.SegNames[sg].Length > 3;
                FaceLabel(disc, W.SegMults[sg] + "x", mdir * (big ? 0.66f : 0.72f) * sr, mid, big ? 0.15 : 0.2, ink);
                if (big)
                    FaceLabel(disc, W.SegNames[sg], mdir * 0.87f * sr, mid, 0.085, ink);
            }
            Bld.Cyl(disc, 0.45, 0.06, new Vec3(-0.2f, 0, 0), CasinoRoom.Panel, new Vec3(0, 0, 90), false);
            Bld.Cyl(disc, 0.25, 0.2, new Vec3(-0.2f, 0, 0), CasinoRoom.Brass, new Vec3(0, 0, 90), false);
            Bld.Box(root, new Vec3(0.2f, 0.3f, 0.08f), new Vec3(-0.3f, sr + 0.1f, 0), new Rgba(0.5f, 0.25f, 0.1f), default, false);   // the flapper
            Disc = disc;
            // the marquee board over the wheel and its name on it (wheel.gd:195-200)
            Bld.Box(Root, new Vec3(0.05f, 0.62f, 2.7f), L.At(CasinoRoom.Spin + new Vec3(Out * 0.25f, 2.1f, 0)), new Rgba(0.14f, 0.06f, 0.1f), default, false);
            Bld.Box(Root, new Vec3(0.04f, 0.7f, 2.8f), L.At(CasinoRoom.Spin + new Vec3(Out * 0.22f, 2.1f, 0)), CasinoRoom.Brass, default, false);
            Bld.LabelText(Root, "THE BIG SPIN", L.At(CasinoRoom.Spin + new Vec3(Out * 0.3f, 2.1f, 0)), 64, new Rgba(1, 0.9f, 0.55f), false, 0.0075, 10,
                new Rgba(0.3f, 0.1f, 0.02f), Out > 0f ? 90.0 : -90.0, false);
        }

        /// <summary>wheel.gd:270-277 _face_label: text lying on the face, upright (reading left to right) when its slot is under
        /// the flapper; em = the letters' height in metres.</summary>
        static void FaceLabel(Transform disc, string text, Vec3 at, double a, double em, Rgba ink)
        {
            var l = Bld.LabelText(disc, text, new Vec3(-0.21f, 0, 0) + at, 48, ink, false, em / 48.0, ink.R * 0.299f + ink.G * 0.587f + ink.B * 0.114f < 0.5f ? 0 : 10,
                new Rgba(0.15f, 0.05f, 0.05f), 0.0, false);
            if (l == null)
                return;
            float sa = (float)Math.Sin(a), ca = (float)Math.Cos(a);
            // Godot Basis(x = (0, -sin a, cos a), y = (0, cos a, sin a), z = (-1, 0, 0)) as a rotation (rows = the axes' images)
            var m = new System.Numerics.Matrix4x4(0, -sa, ca, 0, 0, ca, sa, 0, -1, 0, 0, 0, 0, 0, 0, 1);
            l.transform.localRotation = Quat.CreateFromRotationMatrix(m).ToUnity();
        }

        /// <summary>The drawn "my chips" line under each segment button (null where nothing draws).</summary>
        readonly List<WText?> _ridingT = new List<WText?>();

        static Rgba Lighter(Rgba c, float k) => new Rgba(c.R + (1 - c.R) * k, c.G + (1 - c.G) * k, c.B + (1 - c.B) * k, c.A);

        public override void ServerStart() => _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));

        /// <summary>Labs: a seeded wheel.</summary>
        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        // ------------------------------------------------------------------ betting + spinning (server)

        public override bool BettingOpen() => Phase == "bets";

        public override bool InRange(IPlayer p) => Vec3.Distance(p.Position, StandPos()) <= CasinoButtons.Reach + 0.3;

        public override bool Legal(string kind) => W.Legal(kind);

        /// <summary>wheel.gd:297-300 on_bet.</summary>
        public override void OnBet(int pid, string kind, long amount)
        {
            W.OnBet(Bets, pid, kind, (int)amount);
            _dirty = true;
            Casino.Game.Sfx("clink", StandPos(), 0.7, 1.1);
        }

        /// <summary>wheel.gd:304-322 spin: a standard spin at a random speed (a drunk spinner may fall into the wheel).</summary>
        public void Spin(int pid)
        {
            Phase = "spin";
            Spinner = pid;
            ReadyToSpin.Clear();
            CallT = -1.0;
            var p = Casino.PlayerOf(pid);
            var s = W.Spin(_rng, Angle, Layout, p != null && Casino.Bar != null && Casino.DrunkLevel(pid) >= 3);
            SpinSpeed = s.Speed;
            Angle = s.A0;
            Result = s.Result;
            Timer = s.Timer;
            Spins++;
            Bcast("_c_spin", s.A0, s.Speed, 0.0);
            _dirty = true;
            if (s.Fell && p != null)
            {
                Fell++;
                p.ApplyCentralImpulse(new Vec3(-Out, 0.4f, 0) * 5.0f * p.Mass);   // (into the wheel)
                if (p is PlayerBody pb)
                    pb.Knock(1.5);
            }
        }

        /// <summary>wheel.gd:327-333 button_enabled: SPIN only with chips of mine riding (once a round); the segments only
        /// between spins.</summary>
        public override bool ButtonEnabled(int pid, string bid)
        {
            if (bid == "spin")
                return Phase == "bets" && Casino.HeldOn(Id, pid) > 0 && !ReadyToSpin.Contains(pid);
            if (bid.StartsWith("seg", StringComparison.Ordinal))
                return Phase == "bets";
            return true;
        }

        /// <summary>wheel.gd:336-362 on_button: the keypad, "seg0".."seg4" (my bet on that segment), "spin".</summary>
        public override void OnButton(int pid, string bid)
        {
            if (Kp.Handles(bid))
            {
                Kp.K.OnKey(pid, bid, Chips(pid));
                return;
            }
            if (bid == "spin")
            {
                if (Phase != "bets")
                    return;
                ReadyToSpin.Add(pid);
                if (AllReady())
                    Spin(pid);
                else if (CallT < 0.0)
                {
                    CallT = W.LastCall;
                    Spinner = pid;
                    if (Casino.Escrow.TryGetValue(Id, out var es))
                        foreach (var b in es.Keys())
                            Kp.Flash((int)b, "SPIN IN " + (long)W.LastCall, new Rgba(1.0f, 0.85f, 0.3f), 2.5);
                }
                return;
            }
            if (!bid.StartsWith("seg", StringComparison.Ordinal) || !int.TryParse(bid.Substring(3), out int k))
                return;
            long v = Kp.K.Value(pid);
            if (!Kp.K.Ok(pid, Chips(pid)))
            {
                Kp.Flash(pid, v > Chips(pid) && v >= W.MinBet ? "NOT ENOUGH CHIPS" : GdFormat.F("BET %d-%d", (long)W.MinBet, (long)W.MaxBet));
                if (v > Chips(pid))
                    Casino.PityCheck(pid);
                return;
            }
            string err = Casino.TryBet(pid, Id, k.ToString(), v);
            Kp.K.Used(pid);
            if (err == "limit")
                Kp.Flash(pid, "LIMIT " + Limit + " A SPIN");
            else if (err == "balance")
            {
                Kp.Flash(pid, "NOT ENOUGH CHIPS");
                Casino.PityCheck(pid);
            }
        }

        /// <summary>wheel.gd:366-370 all_ready: everyone with chips riding has pressed SPIN.</summary>
        public bool AllReady()
        {
            if (!Casino.Escrow.TryGetValue(Id, out var es))
                return true;
            foreach (var kv in es)
                if (kv.Value > 0 && !ReadyToSpin.Contains((int)kv.Key))
                    return false;
            return true;
        }

        /// <summary>wheel.gd:373-392 tick.</summary>
        public override void Tick(double dt)
        {
            if (Phase == "bets" && CallT >= 0.0)
            {
                CallT -= dt;
                if (CallT <= 0.0)
                    Spin(Spinner);
            }
            if (Phase == "spin")
            {
                Timer -= dt;
                if (Timer <= 0.0)
                    Resolve();
            }
            else if (Phase == "show")
            {
                Timer -= dt;
                if (Timer <= 0.0)
                {
                    Phase = "bets";
                    _dirty = true;
                }
            }
            _refresh -= dt;
            if (_dirty || _refresh <= 0.0)
            {
                _dirty = false;
                _refresh = 3.0;   // (a slow refresh; joiners get OnJoin)
                Bcast("_c_state", State());
                SendMine();
            }
        }

        /// <summary>wheel.gd:395-427 _resolve: every bet settled, my win on my LED, GRANDMA buys a round at the wheel.</summary>
        void Resolve()
        {
            Phase = "show";
            Timer = W.Show;
            Angle = W.StopAngle(Angle, SpinSpeed);
            int res = Result;
            var won = new GdDict<int, long>();
            foreach (var (pid, amt, pay, _) in W.Resolve(Bets, res))
            {
                Casino.Settle(Id, pid, amt, pay, true);
                if (pay > 0)
                    won[pid] = won.Get(pid, 0) + pay;
            }
            foreach (var pid in won.Keys())
            {
                Kp.Flash(pid, "WIN " + ChipsRules.Fmt(won[pid]), new Rgba(0.5f, 1.0f, 0.45f), 3.5);
                if (W.SegMults[res] >= 12)
                    Casino.Callout(GdFormat.F("%s hit %s on the Big Spin!", Casino.Mode.PNameOf(pid), W.SegNames[res]));
            }
            if (W.SegNames[res] == "GRANDMA")
            {
                Grandmas++;
                Casino.Pop(-1, L.At(CasinoRoom.Spin + new Vec3(0, 3.2f, 0.6f)), "GRANDMA'S ROUND!", Casino.PopPink, 1.5);   // (she buys everyone at the wheel a drink)
                if (Casino.Bar != null)
                    foreach (var p in Casino.InsidePlayers())
                        if (Vec3.Distance(p.Position, StandPos()) < 4.0f)
                            Casino.Bar.O.Queue.Add((p.PeerId, 0));
            }
            Casino.Game.Sfx("cash", L.At(CasinoRoom.Spin), 1.0, 1.0);
            _dirty = true;
        }

        /// <summary>wheel.gd:430-437 on_gone: bets come back before the spin; once the wheel's turning they ride.</summary>
        public override bool OnGone(int pid)
        {
            if (Phase != "bets")
                return false;
            Bets.RemoveAll(b => b.Pid == pid);
            ReadyToSpin.Remove(pid);
            _dirty = true;
            return true;
        }

        public override void Teardown() => Bets.Clear();   // (casino.teardown refunds the escrow)

        /// <summary>wheel.gd:452-459 _state: the phase, the result while it shows, the chips on each segment (seg -&gt; chips,
        /// keys as strings), who spun it, where the wheel rests (a late joiner's wheel shows the last result).</summary>
        public GdDict<string, object?> State()
        {
            var tot = new GdDict<string, object?>();
            foreach (var kv in W.BetTotals(Bets))
                tot[kv.Key.ToString()] = (long)kv.Value;
            return new GdDict<string, object?>
            {
                ["ph"] = Phase, ["res"] = (long)(Phase == "show" ? Result : -1), ["bets"] = tot,
                ["by"] = Spinner != 0 ? Casino.Mode.PNameOf(Spinner) : "", ["a"] = GdMath.Snapped(Angle, 0.0001),
            };
        }

        /// <summary>wheel.gd:469-474 my_state's spin_mine: each bettor's own chips per segment, to them alone when it changes.</summary>
        void SendMine()
        {
            var pids = new HashSet<int>(_mineSent.Keys());
            foreach (var b in Bets)
                pids.Add(b.Pid);
            foreach (var pid in pids)
            {
                var mine = W.Mine(Bets, pid);
                var d = new GdDict<string, object?>();
                foreach (var kv in mine)
                    d[kv.Key.ToString()] = (long)kv.Value;
                string key = GdJson.Stringify(d);
                if (_mineSent.Get(pid, "{}") == key)
                    continue;
                if (mine.Count == 0)
                    _mineSent.Remove(pid);
                else
                    _mineSent[pid] = key;
                ToPeerMsg(pid, "_c_mine", d);
            }
        }

        /// <summary>wheel.gd:462-466 on_join: the state, and a spin under way that far along.</summary>
        public override void OnJoin(int pid)
        {
            ToPeerMsg(pid, "_c_state", State());
            if (Phase == "spin")
                ToPeerMsg(pid, "_c_spin", Angle, SpinSpeed, Math.Max(0.0, SpinSpeed / W.Friction + 0.3 - Timer));
            if (_mineSent.TryGetValue(pid, out var mk))
                ToPeerMsg(pid, "_c_mine", GdJson.Parse(mk));
        }

        // ------------------------------------------------------------------ client

        /// <summary>Client: the table's state ("ph", "res", "bets", "by", "a").</summary>
        public GdDict<string, object?> Cs = new GdDict<string, object?>();
        /// <summary>Client: my own chips on each segment (the labels by the segment buttons).</summary>
        public readonly GdDict<int, long> Mine = new GdDict<int, long>();
        /// <summary>Client: seconds into the spin shown (-1 = none), its start and speed, and the wheel's angle now (the segment
        /// at angle a sits under the flapper: the disc turns by -a about the room's X axis).</summary>
        public double SpinT = -1.0, SpinA0, SpinW0, ShownAngle;
        public int SpinsSeen, TicksHeard;
        int _lastTick;

        string Ph => Cs.Get("ph", "bets") as string ?? "bets";

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_state":
                    if (a[0] is GdDict<string, object?> s)
                    {
                        Cs = s;
                        if (SpinT < 0.0 && s.Has("a"))
                            ShownAngle = F(s["a"]);
                    }
                    break;
                case "_c_spin":
                    SpinT = F(a[2]);
                    SpinA0 = F(a[0]);
                    SpinW0 = F(a[1]);
                    SpinsSeen++;
                    break;
                case "_c_mine":
                    Mine.Clear();
                    if (a[0] is GdDict<string, object?> m)
                        foreach (var kv in m)
                            if (int.TryParse(kv.Key, out int k))
                                Mine[k] = I(kv.Value);
                    break;
            }
        }

        /// <summary>wheel.gd:497-514 _process: the spin plays out (the same 1D sim as the server), a tick of the flapper on every
        /// slot passing.</summary>
        public override void ClientTick(double dt)
        {
            if (SpinT >= 0.0)
            {
                SpinT += dt;
                double tt = Math.Min(SpinT, SpinW0 / W.Friction);
                ShownAngle = SpinA0 + SpinW0 * tt - 0.5 * W.Friction * tt * tt;
                int tick = (int)(ShownAngle / (Math.PI * 2.0) * Layout.Count);
                if (tick != _lastTick)
                {
                    _lastTick = tick;
                    TicksHeard++;
                    if (!Casino.Game.Roster.Dedicated)
                        SmuckoDome.Game.Audio.AudioSystem.At("tick", L.At(CasinoRoom.Spin + new Vec3(Out * 0.3f, CasinoRoom.SpinR, 0)), 0.5);
                }
                if (SpinT > SpinW0 / W.Friction + 1.0)
                    SpinT = -1.0;
            }
            if (Disc != null)
                Disc.localRotation = Bld.EulerDeg(new Vec3((float)(-ShownAngle * 180.0 / Math.PI), 0, 0));   // (wheel.gd:507 rotation.x = -a: the segment at a sits under the flapper)
            for (int k = 0; k < _ridingT.Count; k++)   // (wheel.gd:508-511)
                if (_ridingT[k] is WText rt)
                {
                    long v = Mine.Get(k, 0);
                    rt.Text = v > 0 ? ChipsRules.Fmt(v) : "";
                }
        }

        /// <summary>Client: the segment under the flapper now (the view's lit wedge).</summary>
        public int ShownSeg() => W.SegAt(Layout, ShownAngle);

        /// <summary>wheel.gd:516-518 fx_pos: in front of the wheel's face, where the spin camera looks.</summary>
        public override Vec3? FxPos(int pid) => L.At(CasinoRoom.Spin) + new Vec3(Out * 1.2f, -0.2f, 0);

        /// <summary>wheel.gd:524-535 focus_xf: the wheel face on while it spins and shows (if I'm playing at the stand); between
        /// spins at my eyes in front of the console.</summary>
        public override CasinoFocus? FocusXf(IPlayer p)
        {
            var w = L.At(CasinoRoom.Spin);
            var c = StandPos();
            var flat = new Vec3(p.Position.X - c.X, 0, p.Position.Z - c.Z);
            if (Ph != "bets" && Btn.Engaged(Id, 1.5) && flat.Length() < 4.0f)
            {
                var pos = w + new Vec3(Out * 6.4f, 0.5f, 0.3f);
                return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(w + new Vec3(0, -0.1f, 0) - pos), Key = "wheel" };
            }
            if (!Btn.Engaged(Id))
                return null;
            var at = c + new Vec3(Out * 1.35f, 0.85f, 0);
            return new CasinoFocus { Pos = at, Fw = Vec3.Normalize(c + new Vec3(-Out * 0.9f, 0.15f, 0) - at), Key = "stand" };
        }

        /// <summary>wheel.gd:538-541 button_lit: SPIN and the segments only between spins.</summary>
        public override bool ButtonLit(string bid)
        {
            if (bid == "spin" || bid.StartsWith("seg", StringComparison.Ordinal))
                return Ph == "bets";
            return true;
        }

        /// <summary>wheel.gd:545-546 play_zone: the whole wheel is a PLAY zone too (so aiming at it from the stand says "Play").</summary>
        public override IEnumerable<(Vec3 Center, Vec3 Size, float Yaw)> PlayZone(string place)
        {
            yield return (L.At(CasinoRoom.Spin) + new Vec3(Out * 0.1f, 0, 0), new Vec3(0.6f, CasinoRoom.SpinR * 2f, CasinoRoom.SpinR * 2f), 0f);
        }
    }
}

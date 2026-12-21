using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using CG = SmuckoDome.Core.Casino.CigarsRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/cigars.gd (P4-CAS-40, over Core <see cref="CigarsRules"/>): THE HUMIDOR, a glass-topped humidor on a
    /// stand in LILITH'S lounge (by its east wall). Machine buttons: CIGAR 20 (chips, on your bar tab) or CIGAR $2 (Smuckbucks),
    /// PUT IT OUT, and an LED with my own cigar (time left) or the prices. One cigar at a time; it burns BURN seconds. The cigar
    /// costs no entity: the server keeps who has one, how long it has left and a puff count, and tells everyone when it's lit,
    /// each puff and when it's out ("_c_cigars" {pid: [left, seq]}). A puff comes on {use} with empty hands away from any game
    /// (a lounge chair is fine: it's a cigar lounge), or by itself every 8-14 s. Fair play: it never touches anyone's game; the
    /// smoke stays out of every machine camera. The cigar on the head bone, the ember, the trail and the puffs are the PC's
    /// view: it reads <see cref="Views"/> (per smoker: length, glow, puff events) and <see cref="SmokeHidden"/>.
    /// </summary>
    public sealed class CigarsTable : CasinoTable
    {
        public const string Tid = "cigar";
        public override string Id => Tid;
        /// <summary>cigars.gd:20-23 casino coordinates of the humidor's middle (2026-12-20: in THE LOUNGE, against its east wall
        /// south of the bar; it stood at EARL'S old counter's south end); the lid's tilt.</summary>
        public const float StandX = CasinoRoom.LoungeX1 - 0.37f, StandZ = 7.0f;
        public const double TiltDeg = 30.0;
        /// <summary>cigars.gd:19 SMOKE_LAYER: render layer 19 (the PC's: no machine camera draws it).</summary>
        public const int SmokeLayer = 1 << 18;

        public readonly CigarsHumidor H = new CigarsHumidor();
        GodotRng _rng = new GodotRng(1);
        GdDict<int, (long Left, long Seq)> _bcastSent;
        public int Sold, Bucks, Puffs, OutN;
        public readonly GdDict<string, int> Refused = new GdDict<string, int>();
        /// <summary>The humidor's LED (a display-only keypad: each viewer sees their own cigar).</summary>
        public CasinoKeypad Led = null!;

        public CigarsTable()
        {
            Steps = Array.Empty<long>();
            _bcastSent = H.Sent;
        }

        public override string PlayName() => Help.Tables.TryGetValue(Id, out var h) ? h.Name : base.PlayName();

        // ------------------------------------------------------------------ geometry (world, Godot space)

        public static Vec3 StandC() => L.At(new Vec3(StandX, 0.98f, StandZ));
        static float Rad(double deg) => (float)(deg * Math.PI / 180.0);
        /// <summary>The lid tilts toward the customer (west).</summary>
        public static Vec3 DeskN() => new Vec3(-MathF.Sin(Rad(TiltDeg)), MathF.Cos(Rad(TiltDeg)), 0);
        public static Vec3 DeskD() => new Vec3(-MathF.Cos(Rad(TiltDeg)), -MathF.Sin(Rad(TiltDeg)), 0);
        public static Vec3 OnLid(float u, float a) => StandC() + DeskD() * u + new Vec3(0, 0, a);
        /// <summary>cigars.gd:58-59 spot: where you stand to buy one.</summary>
        public static Vec3 Spot() => new Vec3(StandC().X - 0.75f, L.C.Y, StandC().Z);

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>cigars.gd:64-94 build: the stand's collider, the three buttons and the LED; a placeholder cabinet and box.</summary>
        public override void Build()
        {
            var n = DeskN();
            var d = DeskD();
            var c = StandC();
            Bld.Collider(Root, new Vec3(0.34f, 0.8f, 1.2f), new Vec3(c.X + 0.04f, L.C.Y + 0.42f, c.Z));
            Btn.Add(this, "buy", Root, WorldButtonPose.Face(OnLid(0.02f, -0.3f), n, -d), new ButtonOptions
            {
                Glyph = CG.Price.ToString(), Label = "A CIGAR (" + CG.Price + " CHIPS)", Color = new Rgba(0.85f, 0.55f, 0.25f), Size = new Vec3(0.2f, 0.05f, 0.12f), GlyphH = 0.06,
            });
            Btn.Add(this, "bucks", Root, WorldButtonPose.Face(OnLid(0.02f, -0.04f), n, -d), new ButtonOptions
            {
                Glyph = "$" + CG.PriceBucks, Label = "A CIGAR (" + CG.PriceBucks + " SMUCKBUCKS)", Color = new Rgba(0.45f, 0.85f, 0.45f), Size = new Vec3(0.2f, 0.05f, 0.12f), GlyphH = 0.06,
            });
            Btn.Add(this, "out", Root, WorldButtonPose.Face(OnLid(0.02f, 0.24f), n, -d), new ButtonOptions
            {
                Glyph = "OUT", Label = "PUT YOUR CIGAR OUT", Color = new Rgba(0.55f, 0.55f, 0.6f), Size = new Vec3(0.14f, 0.05f, 0.12f), GlyphH = 0.045,
            });
            Led = new CasinoKeypad(Btn, this, "led.", 0, 0, 0);
            Led.BuildLed(Root, OnLid(-0.14f, -0.1f) + n * 0.001f, -d, n, 0.3f, 0.13f);
            Led.LimText = "THE HUMIDOR";
            if (!Bld.Draws)
                return;
            var dk = new Rgba(CasinoRoom.Panel.R * 0.8f, CasinoRoom.Panel.G * 0.8f, CasinoRoom.Panel.B * 0.8f);
            Bld.Box(Root, new Vec3(0.3f, 0.8f, 1.16f), new Vec3(c.X + 0.04f, L.C.Y + 0.4f, c.Z), dk, default, false);
            Bld.Box(Root, new Vec3(0.5f, 0.05f, 1.2f), c - n * 0.025f, new Rgba(0.35f, 0.18f, 0.1f), new Vec3(0, 0, (float)TiltDeg), false);
            var box = L.At(new Vec3(StandX + 0.2f, 0.82f, StandZ + 0.3f));   // the open box of cigars on the stand's back
            Bld.Box(Root, new Vec3(0.36f, 0.08f, 0.5f), box + new Vec3(0, 0.04f, 0), new Rgba(0.4f, 0.2f, 0.1f), default, false);
            var sn = CasinoRoom.Neon(Root, "CIGARS", new Vec3(c.X - 0.05f, L.C.Y + 0.6f, c.Z), 40, new Rgba(1.0f, 0.6f, 0.25f), -90f);   // (cigars.gd:98-99)
            if (SmuckoDome.Game.World.WorldText.Of(sn) is SmuckoDome.Game.World.WorldText sw)
                sw.PixelSize = 0.005;
        }

        public override void ServerStart() => _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));

        /// <summary>Labs: seeded puff timers.</summary>
        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        // ------------------------------------------------------------------ server

        /// <summary>cigars.gd:101-104 _free_hands_here: away from any game and any game's seat (a lounge seat is fine).</summary>
        bool FreeHandsHere(int pid)
        {
            string tid = Casino.Seats.TryGetValue(pid, out var s) ? s.Tid : "";
            string inside = Btn.InOf(pid)?.Tid ?? "";
            return (tid == "" || tid == "lounge") && (inside == "" || inside == "lounge" || inside == Id);
        }

        public override void OnButton(int pid, string bid)
        {
            switch (bid)
            {
                case "buy":
                case "bucks":
                    Buy(pid, bid == "bucks");
                    break;
                case "out":
                    if (H.Lit.Has(pid))
                        PutOut(pid);
                    break;
            }
        }

        public override bool ButtonEnabled(int pid, string bid) => CG.ButtonEnabled(H, pid, bid);

        /// <summary>cigars.gd:125-146 buy: buy and light one. "" = lit; else one / bucks / chips. Smuckbucks come off the wallet
        /// (saved, re-signed, sent); chips go on the bar tab like a drink.</summary>
        public string Buy(int pid, bool bucks = false)
        {
            if (H.Lit.Has(pid))
                return No(pid, "one", "ONE AT\nA TIME");
            long coins = 0;
            if (bucks)
            {
                var w = Casino.WalletOf(pid);
                if (w == null || w.Coins < CG.PriceBucks)
                    return No(pid, "bucks", "NOT ENOUGH $");
                coins = w.Coins;
                w.Coins -= CG.PriceBucks;
                CashierTable.TouchWallet(Casino, pid);   // (saves and re-signs the wallet, and sends it to the player)
                Bucks++;
            }
            else if (!Casino.Spend(pid, CG.Price))
                return No(pid, "chips", "NOT ENOUGH CHIPS");
            else if (Casino.Bar != null)
                Casino.Bar.O.Tab[pid] = Casino.Bar.O.Tab.Get(pid, 0) + CG.Price;   // (on your bar tab, like a drink)
            CG.Buy(H, _rng, pid, bucks, true, bucks ? coins : CG.PriceBucks, true);   // (lights it: the money is already taken)
            Sold++;
            Led.Flash(pid, "LIGHT 'ER\nUP", new Rgba(1, 0.7f, 0.3f), 2.0);
            Casino.Game.Sfx("fire", StandC() + new Vec3(-0.4f, 0.6f, 0), 0.4, 1.4);
            SendIfChanged();
            return "";
        }

        string No(int pid, string why, string txt)
        {
            Refused[why] = Refused.Get(why, 0) + 1;
            Led.Flash(pid, txt);
            return why;
        }

        public void PutOut(int pid)
        {
            CG.PutOut(H, pid);
            OutN++;
            SendIfChanged();
        }

        public void Puff(int pid)
        {
            if (!H.Lit.Has(pid))
                return;
            CG.Puff(H, _rng, pid);
            Puffs++;
            SendIfChanged();
        }

        /// <summary>cigars.gd:172-195 tick: every cigar burns; a puff on {use} with free hands (not at the exit or the doors,
        /// not holding, knocked or riding) off cooldown, else when its idle timer runs out.</summary>
        public override void Tick(double dt)
        {
            var before = new GdDict<int, int>();
            foreach (var kv in H.Lit)
                before[kv.Key] = kv.Value.Seq;
            CG.Tick(H, _rng, dt, pid => Casino.PlayerOf(pid) != null, WantsPuff);
            foreach (var kv in before)
            {
                if (H.Lit.TryGetValue(kv.Key, out var c))
                    Puffs += c.Seq - kv.Value;
                else
                    OutN++;
            }
            SendIfChanged();
        }

        bool WantsPuff(int pid)
        {
            var p = Casino.PlayerOf(pid);
            if (p == null || (Casino.PressedOf(pid) & 8) == 0)
                return false;
            return p.GrabTarget == null && p.Knocked <= 0.0 && p.Vehicle == null && FreeHandsHere(pid) && !L.AtExit(p.Position) && !L.OnDoor(p.Position);
        }

        /// <summary>cigars.gd:198-203 _sync_now's bcast: the table goes out whenever the Core replaced it (it changed).</summary>
        void SendIfChanged()
        {
            if (ReferenceEquals(H.Sent, _bcastSent))
                return;
            _bcastSent = H.Sent;
            Bcast("_c_cigars", Wire(H.Sent));
        }

        static GdDict<string, object?> Wire(GdDict<int, (long Left, long Seq)> all)
        {
            var d = new GdDict<string, object?>();
            foreach (var kv in all)
                d[kv.Key.ToString()] = new List<object?> { kv.Value.Left, kv.Value.Seq };
            return d;
        }

        public override void OnJoin(int pid) => ToPeerMsg(pid, "_c_cigars", Wire(H.Sent));

        public override bool OnGone(int pid)
        {
            H.Lit.Remove(pid);
            return true;
        }

        public override void Teardown() => H.Lit.Clear();

        // ------------------------------------------------------------------ client

        /// <summary>Client: one smoker's cigar as this client shows it (the PC's view draws it on the head bone: the stick
        /// <see cref="Length"/> m long, the ember's <see cref="Glow"/>, a puff of smoke from the mouth each time
        /// <see cref="PuffN"/> goes up, the curl of the trail from <see cref="T"/>).</summary>
        public sealed class CigarView
        {
            public long Seq;
            public double T, Flare, PuffIn = -1.0, Length, Glow;
            public int PuffN;
        }

        /// <summary>Client: pid -&gt; [seconds left as sent, puff seq], and when it came in (ClientClock).</summary>
        public readonly GdDict<int, (long Left, long Seq)> Shown = new GdDict<int, (long, long)>();
        readonly GdDict<int, double> _gotAt = new GdDict<int, double>();
        public readonly GdDict<int, CigarView> Views = new GdDict<int, CigarView>();
        readonly GodotRng _crng = new GodotRng(7);
        public int StatesSeen;

        int MeId => Casino.Game.Net.MyId;
        double Now => Btn.ClientClock;

        /// <summary>The smoke is off my screen while a machine camera is mine (the PC's view sets the smoke layer from it).</summary>
        public bool SmokeHidden => Casino.CamBy != "";

        public override void OnMsg(string op, List<object?> a)
        {
            if (op != "_c_cigars")
                return;
            StatesSeen++;
            Shown.Clear();
            if (a[0] is GdDict<string, object?> all)
                foreach (var kv in all)
                    if (int.TryParse(kv.Key, out int pid) && kv.Value is System.Collections.IList l && l.Count >= 2)
                    {
                        Shown[pid] = (I(l[0]), I(l[1]));
                        _gotAt[pid] = Now;
                    }
        }

        /// <summary>cigars.gd:218-226 my_left: my own cigar's seconds left (0 = none).</summary>
        public double MyLeft() => LeftOf(MeId);

        public double LeftOf(int pid)
        {
            if (!Shown.TryGetValue(pid, out var s))
                return 0.0;
            return Math.Max(0.0, s.Left - (Now - _gotAt.Get(pid, Now)));
        }

        /// <summary>cigars.gd:229-253 + 412-441 _process / _animate: per smoker the burn-down, the ember's pulse, a draw on it
        /// (flare) then the puff 0.55 s later; the LED.</summary>
        public override void ClientTick(double dt)
        {
            bool sound = !Casino.Game.Roster.Dedicated;
            foreach (var pid in Views.Keys())
                if (!Shown.ContainsKey(pid) || Casino.PlayerOf(pid) == null)
                {
                    Views.Remove(pid);
                    if (sound && Casino.PlayerOf(pid) is IPlayer gp)
                        SmuckoDome.Game.Audio.AudioSystem.At("poof", gp.Position + new Vec3(0, 0.6f, 0), 0.2, 1.4);
                }
            foreach (var kv in Shown)
            {
                var p = Casino.PlayerOf(kv.Key);
                if (p == null)
                    continue;
                if (!Views.TryGetValue(kv.Key, out var v))
                    Views[kv.Key] = v = new CigarView { Seq = kv.Value.Seq, T = _crng.Randf() * 10.0 };
                v.T += dt;
                double u = Math.Clamp(LeftOf(kv.Key) / CG.Burn, 0.0, 1.0);
                v.Length = 0.045 + (0.13 - 0.045) * u;   // burns down
                if (kv.Value.Seq != v.Seq)
                {
                    v.Seq = kv.Value.Seq;
                    v.Flare = 0.9;
                    v.PuffIn = 0.55;
                }
                if (v.PuffIn >= 0.0)
                {
                    v.PuffIn -= dt;
                    if (v.PuffIn < 0.0)
                    {
                        v.PuffN++;
                        if (sound)
                            SmuckoDome.Game.Audio.AudioSystem.At("puff", p.Position + new Vec3(0, 0.6f, 0), 0.25, _crng.RandfRange(0.8f, 1.0f));
                    }
                }
                v.Flare = Math.Max(0.0, v.Flare - dt);
                v.Glow = 1.6 + 0.6 * Math.Sin(v.T * 2.2) + v.Flare * 6.0;
            }
            DrawLed();
        }

        /// <summary>cigars.gd:256-265 _draw_led: YOUR CIGAR 3:12, or the prices.</summary>
        void DrawLed()
        {
            if (Led == null)
                return;
            double left = MyLeft();
            string txt;
            Rgba col;
            if (left > 0.0)
            {
                long s = (long)left;
                txt = GdFormat.F("YOUR CIGAR\n%d:%02d", s / 60, s % 60);
                col = new Rgba(1, 0.7f, 0.3f);
            }
            else
            {
                txt = "CIGAR " + CG.Price + "\nOR $" + CG.PriceBucks;
                col = new Rgba(0.5f, 1.0f, 0.5f);
            }
            if (Led.Status == txt && Led.StatusCol.Equals(col))
                return;
            Led.Status = txt;
            Led.StatusCol = col;
            Led.Redraw(0);
        }

        /// <summary>cigars.gd:460-461 prompt: holding nothing with a cigar lit, one key chip.</summary>
        public override string Prompt(IPlayer me) => MyLeft() > 0.0 && Btn.At == null && Btn.Hover == "" ? "{use} puff" : "";

        /// <summary>cigars.gd:464-467 button_lit: OUT only with my cigar lit, the others only without one.</summary>
        public override bool ButtonLit(string bid) => bid == "out" ? MyLeft() > 0.0 : MyLeft() <= 0.0;
    }
}

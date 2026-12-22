using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using S = SmuckoDome.Core.Casino.SlotsRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/slots.gd (P4-CAS-26 / 27, over Core <see cref="SlotsRules"/>): the ONE-ARMED BANDITS, four slot
    /// machines on the west wall. You play the machine itself: a slanted console in front of the reels with a bet keypad
    /// (10 to 100) and its LED, a big green SPIN and the lever's ball (both spin). Your first press takes a free machine;
    /// walking away frees it. Fair: someone else's machine is hands-off (its buttons are disabled for you, OwnerOf keeps it
    /// theirs), and a player at a machine can't be slapped (CasinoFair).
    /// The server rolls a stop per reel and sends ONE small event per spin ("_c_spin": machine, stops packed in an int, bet);
    /// every client lands its reels on those stops and works the win out itself from the same Core functions. It settles
    /// when reel 3 lands (0.7 / 1.1 / 1.5 s; 2.3 s on a tease). Three toilets win bet / 100 of the progressive pot: 80% paid,
    /// 20% sprayed on the floor as chips only the winner can walk over to bank (what's left is credited at the teardown).
    /// The reels, bulbs, beacon, paytable and the spray's chips are the client view (PC, see PHASE4 6.2's handoff); the
    /// client state the view reads is in SlotsTable.Client.cs.
    /// </summary>
    public sealed partial class SlotsTable : CasinoTable
    {
        public const string Tid = "slots";
        public override string Id => Tid;
        // slots.gd:241-245 the console (machine space: the machine faces +X, origin on the floor)
        public static readonly Vec3 Desk = new Vec3(0.64f, 0.9f, 0.0f);
        public const double Tilt = 35.0, DeskDepth = 0.48;
        public static readonly Vec3 Lever = new Vec3(0.2f, 1.05f, -0.74f);
        public static readonly Rgba[] Cols =
        {
            new Rgba(1.0f, 0.45f, 0.55f), new Rgba(0.45f, 0.75f, 1.0f), new Rgba(1.0f, 0.8f, 0.3f), new Rgba(0.55f, 0.9f, 0.5f),
            new Rgba(0.85f, 0.55f, 1.0f), new Rgba(1.0f, 0.6f, 0.3f), new Rgba(0.4f, 0.9f, 0.85f), new Rgba(1.0f, 0.5f, 0.85f),
        };

        public sealed class Machine
        {
            public int Pid, Spinner, Bet;
            public bool Spin;
            public double T;
            public List<int> Stops = new List<int> { 0, 0, 0 };
            public List<string> Syms = new List<string>();
        }

        /// <summary>Server: the machines.</summary>
        public readonly List<Machine> Machines = new List<Machine>();
        /// <summary>Every peer: each machine's keypad (the pending bets live in it on the server) and root (faces +X).</summary>
        public readonly List<CasinoKeypad> Kps = new List<CasinoKeypad>();
        public readonly List<Transform> Roots = new List<Transform>();
        public long Jackpot = S.JackpotSeed;
        /// <summary>Server: chips on the floor, the jackpot winner's (room space x, z).</summary>
        public readonly List<(float X, float Z, long Chips, int Owner)> Spray = new List<(float, float, long, int)>();
        GodotRng _rng = new GodotRng(1);
        long _jpSent = -1;
        bool _sprayDirty;
        long _ticks;
        /// <summary>slots.gd:83 st (labs).</summary>
        public int Spins, Jackpots;
        public long Banked, Paid, BetSum;
        /// <summary>Screenshots / labs: the next spin lands on these stops (slots.gd --slot-demo).</summary>
        public static List<int>? Demo;

        public SlotsTable()
        {
            Steps = Array.Empty<long>();
            BetMin = S.MinBet;
            BetMax = S.MaxBet;
            Limit = S.MaxBet;
        }

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>slots.gd:106-145 build: per machine its state, its root (faces +X) and its console (the buttons are pickable
        /// on the server too); the cabinets, reels and lights are the client view.</summary>
        public override void Build()
        {
            for (int i = 0; i < CasinoRoom.SlotN; i++)
            {
                Machines.Add(new Machine());
                Owner.Add(0);
                var root = new GameObject("Slot" + i).transform;
                root.SetParent(Root, false);
                root.localPosition = L.SlotPos(i).ToUnity();
                Roots.Add(root);
                Console(i, root);
                Mc.Add(new MachineView());
            }
            if (Bld.Draws)
            {
                BuildLooks();
                _jpT = WorldText.Of(CasinoRoom.Neon(Root, "JACKPOT " + ChipsRules.Fmt(JpShown), L.At(new Vec3(-L.Half.X + 0.2f, 2.86f, CasinoRoom.SlotMid)), 40,
                    new Rgba(1, 0.85f, 0.2f), 90f));   // (slots.gd:153 _jp_l, its number from _c_jp)
            }
        }

        WorldText? _jpT;

        public static Vec3 DeskN() => new Vec3((float)Math.Sin(Tilt * Math.PI / 180.0), (float)Math.Cos(Tilt * Math.PI / 180.0), 0);
        /// <summary>Along the desk, toward the player.</summary>
        public static Vec3 DeskD() => new Vec3((float)Math.Cos(Tilt * Math.PI / 180.0), -(float)Math.Sin(Tilt * Math.PI / 180.0), 0);
        /// <summary>A point on the desk top (machine space): u along it toward the player, z across (+Z = the player's left).</summary>
        public static Vec3 OnDesk(double u, double z) => Desk + DeskD() * (float)u + new Vec3(0, 0, (float)z);

        /// <summary>slots.gd:258-291 _console: the keypad on the left, the LED, the presets, SPIN on the right, the lever's ball.
        /// Button poses are world space (Godot).</summary>
        void Console(int i, Transform root)
        {
            var n = DeskN();
            var d = DeskD();
            var across = new Vec3(0, 0, -1);   // (the player's right)
            var o = L.SlotPos(i);
            Bld.Collider(Root, new Vec3(0.42f, 0.72f, 1.1f), o + new Vec3(0.61f, 0.36f, 0));
            var kp = new CasinoKeypad(Btn, this, "m" + i + ".", S.MinBet, S.MaxBet, S.StartBet);
            Kps.Add(kp);
            kp.BuildKeys(root, o + OnDesk(-0.138, 0.5) + n * 0.002f, across, d, n, 0.08f, 0.092f);
            kp.BuildLed(root, o + OnDesk(-0.07, 0.18) + n * 0.001f, -d, n, 0.17f, 0.2f);
            kp.BuildPresets(root, o + OnDesk(-0.138, 0.02), across, d, n, 0.08f, 0.092f);
            Btn.Add(this, "m" + i + ".spin", root, WorldButtonPose.Face(o + OnDesk(0.0, -0.29), n, -d), new ButtonOptions
            {
                Glyph = "SPIN", Label = "SPIN BUTTON", Color = new Rgba(0.35f, 0.9f, 0.25f), Size = new Vec3(0.3f, 0.06f, 0.26f), GlyphH = 0.09,
            });
            Btn.Add(this, "m" + i + ".lever", root, WorldButtonPose.Face(o + Lever + new Vec3(0, 0.62f, 0), Vec3.UnitY, -Vec3.UnitZ),
                new ButtonOptions { Label = "LEVER", Visual = false, Sphere = true, Size = new Vec3(0.17f, 0.17f, 0.17f) });
        }

        public override void ServerStart()
        {
            _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));
            if (Store.Jackpot >= S.JackpotSeed)
                Jackpot = Store.Jackpot;   // (the pot outlives SMUCKO'S closing: it's the players' chips)
        }

        /// <summary>Labs: a seeded roll.</summary>
        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        /// <summary>slots.gd:224-230 near_machine: which machine this position stands in front of (-1 = none).</summary>
        public static int NearMachine(Vec3 pos)
        {
            for (int i = 0; i < CasinoRoom.SlotN; i++)
            {
                var d = pos - L.SlotPos(i);
                if (d.X > 0.85f && d.X < 2.4f && Math.Abs(d.Z) < L.SlotGap * 0.5 && d.Y < 2.0f)
                    return i;
            }
            return -1;
        }

        // ------------------------------------------------------------------ betting (server)

        public override bool BettingOpen() => true;

        /// <summary>slots.gd:362-366 set_jackpot: kept in Core Store too (the next build starts from it).</summary>
        public void SetJackpot(long v)
        {
            Jackpot = v;
            Store.Jackpot = v;
        }

        int Mine(int pid)
        {
            for (int i = 0; i < Machines.Count; i++)
                if (Machines[i].Pid == pid)
                    return i;
            return -1;
        }

        Vec3 DeskAt(int i) => L.SlotPos(i) + Desk;

        public override bool InRange(IPlayer p)
        {
            int i = Mine(p.PeerId);
            return i >= 0 && !Machines[i].Spin && Vec3.Distance(p.Position, DeskAt(i)) <= CasinoButtons.Reach + 0.3;
        }

        public override bool Legal(string kind) => kind == "pull";

        /// <summary>slots.gd:391-408 on_bet: the cut into the pot, the roll, one event.</summary>
        public override void OnBet(int pid, string kind, long amount)
        {
            int i = Mine(pid);
            var m = Machines[i];
            SetJackpot(S.JackpotAfterBet(Jackpot, (int)amount));
            m.Spin = true;
            m.T = 0.0;
            m.Bet = (int)amount;
            m.Spinner = pid;
            m.Stops = S.RollStops(_rng);
            if (Demo != null && Demo.Count == 3)
            {
                m.Stops = new List<int>(Demo);
                Demo = null;
            }
            m.Syms = S.NamesOf(m.Stops);
            Spins++;
            BetSum += amount;
            Bcast("_c_spin", (long)i, S.Pack(m.Stops), amount);
        }

        /// <summary>slots.gd:411-420 _claim: one machine at a time.</summary>
        void Claim(int i, int pid)
        {
            var m = Machines[i];
            if (m.Pid == pid)
                return;
            int old = Mine(pid);
            if (old >= 0)
                Release(old);
            m.Pid = pid;
            Bcast("_c_owner", (long)i, (long)pid);
        }

        void Release(int i, bool quiet = false)
        {
            Machines[i].Pid = 0;
            if (!quiet)
                Bcast("_c_owner", (long)i, 0L);
        }

        /// <summary>slots.gd:430-434 _split: "m&lt;i&gt;.&lt;key&gt;".</summary>
        public static (int I, string Key) Split(string bid)
        {
            int dot = bid.IndexOf('.');
            if (!bid.StartsWith("m", StringComparison.Ordinal) || dot < 2 || !int.TryParse(bid.Substring(1, dot - 1), out int i))
                return (-1, "");
            return (i, bid.Substring(dot + 1));
        }

        public override long OwnerOf(string place)
        {
            int i = Split(place + ".x").I;
            return i >= 0 && i < Machines.Count ? Machines[i].Pid : 0;
        }

        public override bool ButtonEnabled(int pid, string bid)
        {
            var (i, key) = Split(bid);
            if (i < 0 || i >= Machines.Count)
                return false;
            var m = Machines[i];
            if (m.Pid != 0 && m.Pid != pid)
                return false;   // someone else's machine: hands off
            return !((key == "spin" || key == "lever") && m.Spin);
        }

        /// <summary>slots.gd:453-479 on_button.</summary>
        public override void OnButton(int pid, string bid)
        {
            var (i, _) = Split(bid);
            var m = Machines[i];
            var kp = Kps[i];
            Claim(i, pid);
            if (kp.Handles(bid))
            {
                kp.K.OnKey(pid, bid, Chips(pid));
                return;
            }
            if (m.Spin)
                return;
            if (!kp.K.Ok(pid, Chips(pid)))
            {
                long v = kp.K.Value(pid);
                if (v > Chips(pid) && v >= S.MinBet)
                {
                    kp.Flash(pid, "NOT ENOUGH CHIPS");
                    Casino.PityCheck(pid);
                }
                else
                    kp.Flash(pid, GdFormat.F("BET %d-%d", S.MinBet, S.MaxBet));
                return;
            }
            if (Fumbles(pid))
            {
                Bcast("_c_fumble", (long)i);   // drunk: missed the button
                return;
            }
            string err = Casino.TryBet(pid, Id, "pull", kp.K.Value(pid));
            kp.K.Used(pid);
            if (err == "balance")
            {
                kp.Flash(pid, "NOT ENOUGH CHIPS");
                Casino.PityCheck(pid);
            }
        }

        /// <summary>slots.gd:471 (casino.bar.level_of(pid) &gt;= 3 and randf() &lt; 0.25): wasted, you miss the button.</summary>
        bool Fumbles(int pid) => Casino.DrunkLevel(pid) >= 3 && UnityEngine.Random.value < 0.25f;

        /// <summary>slots.gd:482-493 tick.</summary>
        public override void Tick(double dt)
        {
            _ticks++;
            for (int i = 0; i < Machines.Count; i++)
            {
                var m = Machines[i];
                if (m.Spin)
                {
                    m.T += dt;
                    if (m.T >= S.StopAt(2, m.Syms))
                        Resolve(i);
                }
                if (m.Pid != 0)   // walked away (or gone): the machine is free
                {
                    var p = Casino.PlayerOf(m.Pid);
                    if (p == null || !Casino.IsInside(p) || Vec3.Distance(p.Position, DeskAt(i)) > CasinoButtons.Reach + 0.5)
                        Release(i);
                }
            }
            TickSpray();
        }

        /// <summary>slots.gd:496-522 _resolve.</summary>
        void Resolve(int i)
        {
            var m = Machines[i];
            m.Spin = false;
            int pid = m.Spinner;
            int bet = m.Bet;
            var r = S.Resolve(Jackpot, bet, m.Syms);
            string nm = Casino.PlayerOf(pid) is IPlayer p ? p.PName : Casino.Mode.PNameOf(pid);
            if (r.Mult == -1)
            {
                Jackpots++;
                long pay = Jackpot * bet / S.MaxBet;
                SetJackpot(r.Jackpot);
                Casino.Settle(Id, pid, bet, r.Pay, true);
                Paid += pay;
                SprayOut(i, r.Sprayed, pid);
                Casino.Pop(-1, L.SlotPos(i) + Vec3.UnitY * 2.6f, "JACKPOT!", Casino.PopGold, 2.0);   // (the win effect has the number)
                Casino.CalloutNow(GdFormat.F("%s hit the JACKPOT: %s", nm, ChipsRules.Fmt(pay)));
                _jpSent = -1;
                return;
            }
            Casino.Settle(Id, pid, bet, r.Pay, false);
            Paid += r.Pay;
            if (r.Mult >= 15)
                Casino.Callout(GdFormat.F("%s won %s chips on the slots (%dx)!", nm, ChipsRules.Fmt(r.Pay), r.Mult));
            if (Casino.ChipsOf(pid) < S.MinBet)
                Casino.PityCheck(pid);
        }

        /// <summary>slots.gd:525-536 _spray_out: the sprayed chips round the machine (room space), the winner's.</summary>
        public void SprayOut(int i, long chips, int pid)
        {
            var o = L.SlotPos(i) - L.C;
            foreach (var (v, a, d) in S.SprayOut(_rng, chips))
                Spray.Add(((float)(o.X + 1.0 + Math.Cos(a) * d), (float)Math.Clamp(o.Z + Math.Sin(a) * d, -L.Half.Y + 0.5, L.Half.Y - 0.5), v, pid));
            _sprayDirty = true;
        }

        /// <summary>slots.gd:539-559 _tick_spray: walk over a sprayed chip to bank it (the winner only).</summary>
        public void TickSpray()
        {
            if (Spray.Count > 0 || _sprayDirty)
            {
                foreach (var p in Casino.InsidePlayers())
                {
                    var d = p.Position - L.C;
                    for (int k = Spray.Count - 1; k >= 0; k--)
                    {
                        var c = Spray[k];
                        if (c.Owner != p.PeerId)
                            continue;
                        if (new System.Numerics.Vector2(d.X - c.X, d.Z - c.Z).Length() < 0.8f && d.Y < 1.6f)
                        {
                            if (Casino.AddChips(p.PeerId, c.Chips, false))
                                Banked += c.Chips;
                            Spray.RemoveAt(k);
                            _sprayDirty = true;
                            Casino.Game.Sfx("tick", p.Position, 0.6, 1.4);
                        }
                    }
                }
                if (_sprayDirty)
                {
                    _sprayDirty = false;
                    Bcast("_c_spray", SprayWire());
                }
            }
            if (Jackpot != _jpSent && _ticks % 30 == 0)
            {
                _jpSent = Jackpot;
                Bcast("_c_jp", Jackpot);
            }
        }

        List<object?> SprayWire()
        {
            var l = new List<object?>(Spray.Count);
            foreach (var c in Spray)
                l.Add(new List<object?> { (double)c.X, (double)c.Z, c.Chips, (long)c.Owner });
            return l;
        }

        /// <summary>slots.gd:562-566 on_gone: reels already spinning stop where they were rolled and pay as usual.</summary>
        public override bool OnGone(int pid)
        {
            foreach (var m in Machines)
                if (m.Spin && m.Spinner == pid)
                    return false;
            return true;
        }

        /// <summary>slots.gd:569-578 teardown: sprayed chips the winner didn't pick up are still theirs.</summary>
        public override void Teardown()
        {
            foreach (var c in Spray)
                if (c.Owner != 0)
                    Casino.Credit(c.Owner, c.Chips);
            Spray.Clear();
            for (int i = 0; i < Machines.Count; i++)
                if (Machines[i].Pid != 0)
                    Release(i, true);
        }

        /// <summary>slots.gd:586-591 on_join.</summary>
        public override void OnJoin(int pid)
        {
            ToPeerMsg(pid, "_c_jp", Jackpot);
            ToPeerMsg(pid, "_c_spray", SprayWire());
            for (int i = 0; i < Machines.Count; i++)
                if (Machines[i].Pid != 0)
                    ToPeerMsg(pid, "_c_owner", (long)i, (long)Machines[i].Pid);
        }

        /// <summary>slots.gd:1201-1209 fx_pos: over my machine.</summary>
        public override Vec3? FxPos(int pid)
        {
            int i = Owner.IndexOf(pid);
            if (i < 0)
                for (int k = 0; k < Machines.Count; k++)
                    if (Machines[k].Spinner == pid)
                        i = k;
            if (i < 0)
                return null;
            return L.SlotPos(i) + new Vec3(0.4f, 2.35f, 0.0f);
        }
    }
}

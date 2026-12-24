using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using CG = SmuckoDome.Core.Casino.CigarsRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/cigars.gd (P4-CAS-40, over Core <see cref="CigarsRules"/>): THE HUMIDOR, a dark-wood chest of cigars on
    /// a cabinet in LILITH'S lounge (by its east wall; its look: HumidorLook). Aim at it and LEFT-CLICK (or {use}): a cigar, cut,
    /// lit and in your mouth; the same click with one lit stubs it out in the ashtray. On the house (2026-12-21, the owner: "the
    /// cigars tool doesn't work"; a new player has no chips, and this is a cigar lounge: a cigar should simply work. It was a row
    /// of small buttons, 20 chips or $2, with the prices on an LED). One at a time; it burns BURN seconds. The cigar costs no
    /// entity: the server keeps who has one, how long it has left and a puff count, and tells everyone when it's lit, each puff
    /// and when it's out ("_c_cigars" {pid: [left, seq]}). A puff comes on {use} with empty hands away from any game (a lounge
    /// chair is fine: it's a cigar lounge), or by itself every 8-14 s. Fair play: it never touches anyone's game; the smoke stays
    /// out of every machine camera. Every screen draws every smoker's cigar (<see cref="CigarLook"/>, from <see cref="Views"/>).
    /// </summary>
    public sealed class CigarsTable : CasinoTable
    {
        public const string Tid = "cigar";
        public override string Id => Tid;
        /// <summary>Room coordinates of the humidor's middle (in THE LOUNGE, against its east wall south of the bar).</summary>
        public const float StandX = CasinoRoom.LoungeX1 - 0.37f, StandZ = 7.0f;

        public readonly CigarsHumidor H = new CigarsHumidor();
        GodotRng _rng = new GodotRng(1);
        GdDict<int, (long Left, long Seq)> _bcastSent;
        public int Sold, Puffs, OutN;

        public CigarsTable()
        {
            Steps = Array.Empty<long>();
            _bcastSent = H.Sent;
        }

        public override List<string>? HowTo => new List<string>
        {
            "{grab} the humidor: a cigar, lit and in your mouth, on the house. {grab} it again and yours goes out in the ashtray.",
            "It puffs by itself; {use} with empty hands (away from a game) takes a puff. It burns down in about 3 minutes.",
        };

        public override string PlayName() => Help.Tables.TryGetValue(Id, out var h) ? h.Name : base.PlayName();

        // ------------------------------------------------------------------ geometry (world, Godot space)

        /// <summary>The cabinet's size (x out from the wall, y, z along it), its middle on the floor (room space).</summary>
        public static readonly Vec3 Cabinet = new Vec3(0.5f, 0.86f, 1.16f);
        static Vec3 Foot => L.At(new Vec3(CasinoRoom.LoungeX1 - 0.06f - Cabinet.X * 0.5f, 0, StandZ));
        /// <summary>cigars.gd:58-59 spot: where you stand to take one.</summary>
        public static Vec3 Spot() => new Vec3(Foot.X - 0.85f, L.C.Y, Foot.Z);
        /// <summary>The whole humidor's PLAY place, its one (undrawn) button's id.</summary>
        public const string Place = "h0", Bid = "h0.take";
        HumidorLook? _look;

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>The cabinet's and the chest's colliders, the whole humidor as one thing to click; its look and its glow.</summary>
        public override void Build()
        {
            var c = Foot;
            Bld.Collider(Root, Cabinet, c + new Vec3(0, Cabinet.Y * 0.5f, 0));
            Bld.Collider(Root, new Vec3(0.3f, 0.3f, 0.7f), c + new Vec3(0.08f, Cabinet.Y + 0.15f, 0));
            Btn.Add(this, Bid, Root, WorldButtonPose.Face(c + new Vec3(-Cabinet.X * 0.5f, 0.95f, 0), new Vec3(-1, 0, 0), Vec3.UnitY),
                new ButtonOptions { Visual = false, Size = new Vec3(0.6f, 0.05f, 0.9f), Label = "" });
            if (!Bld.Draws)
                return;
            _look = HumidorLook.Make(Root, c, Cabinet);
            Btn.Glows[Id + "|" + Place] = AimGlow.Make(Root, (c + new Vec3(-0.55f, 1.5f, 0)).ToUnity(), 0.8f, _look.Outline.ToArray());
        }

        /// <summary>The whole cabinet and the air over the chest: from an ordinary standing place the crosshair goes over your own
        /// head, so close up it points above the chest.</summary>
        public override IEnumerable<(Vec3 Center, Vec3 Size, float Yaw)> PlayZone(string place)
        {
            yield return (Foot + new Vec3(-0.02f, 0.86f, 0), new Vec3(Cabinet.X + 0.04f, 1.72f, Cabinet.Z + 0.1f), 0f);
        }

        /// <summary>No words: the glow is the cue. Anyone may reach in at any time; the chest makes its own sound.</summary>
        public override string? PlayLabel(string place) => "";
        public override bool SharedPlace(string place) => true;
        public override bool ZoneUseful(string place) => true;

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

        public override void OnButton(int pid, string bid) => Use(pid);

        /// <summary>A click on the humidor: one lit = stub it out, else a fresh cigar, lit. "out" / "lit" / "gone".</summary>
        public string Use(int pid)
        {
            if (Casino.PlayerOf(pid) == null)
                return "gone";
            if (H.Lit.Has(pid))
            {
                PutOut(pid);
                return "out";
            }
            CG.Buy(H, _rng, pid, true, true, CG.PriceBucks, true);   // (on the house: Core's sale with the money taken as there)
            Sold++;
            Casino.Game.Sfx("fire", Foot + new Vec3(-0.3f, 1.1f, 0), 0.35, 1.6);   // (the lighter)
            SendIfChanged();
            return "lit";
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
            // (a click enters the humidor's place: that's the whole visit, as at the jukebox)
            foreach (var pid in Btn.Inside.Keys())
                if (Btn.Inside[pid].Tid == Id)
                {
                    Btn.Drop(pid);
                    Use(pid);
                }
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

        public override void Teardown()
        {
            H.Lit.Clear();
            foreach (var pid in Views.Keys())
                Views[pid].Look?.Drop();
            Views.Clear();
        }

        // ------------------------------------------------------------------ client

        /// <summary>Client: one smoker's cigar as this client shows it (the PC's view draws it on the head bone: the stick
        /// <see cref="Length"/> m long, the ember's <see cref="Glow"/>, a puff of smoke from the mouth each time
        /// <see cref="PuffN"/> goes up, the curl of the trail from <see cref="T"/>).</summary>
        public sealed class CigarView
        {
            public long Seq;
            public double T, Flare, PuffIn = -1.0, Length, Glow;
            public int PuffN;
            /// <summary>The cigar on their face (null: nothing draws here, or not yet).</summary>
            public CigarLook? Look;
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
        /// (flare) then the puff 0.55 s later.</summary>
        public override void ClientTick(double dt)
        {
            bool sound = !Casino.Game.Roster.Dedicated;
            foreach (var pid in Views.Keys())
                if (!Shown.ContainsKey(pid) || Casino.PlayerOf(pid) == null)
                {
                    Views[pid].Look?.Drop();
                    Views.Remove(pid);
                    if (Casino.PlayerOf(pid) is IPlayer gp && _look != null && Vec3.Distance(gp.Position, Spot()) < 2.5f)
                        _look.Stubbed();
                }
            foreach (var kv in Shown)
            {
                var p = Casino.PlayerOf(kv.Key);
                if (p == null)
                    continue;
                if (!Views.TryGetValue(kv.Key, out var v))
                {
                    Views[kv.Key] = v = new CigarView { Seq = kv.Value.Seq, T = _crng.Randf() * 10.0, Flare = 1.2, PuffIn = 0.7 };   // (lit: the first draw on it, and its smoke)
                    if (_look != null && Vec3.Distance(p.Position, Spot()) < 2.5f)
                        _look.Taken();
                }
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
                v.Glow = !SmuckoDome.Game.Feel.Flashing.Reduced ? 1.6 + 0.6 * Math.Sin(v.T * 2.2) + v.Flare * 6.0 : v.Glow + Math.Clamp((v.Flare > 0.0 ? 3.2 : 1.6) - v.Glow, -1.6 * dt, 1.6 * dt);   // (calm: a draw brightens the ember once, over a second, and it dims again as slowly)
                if (v.Look == null && p is PlayerBody pb)
                    v.Look = CigarLook.Make(pb);   // (again after a change of clothes: that clears the head's anchors)
                if (v.Look != null)
                    v.Look.Show(v, SmokeHidden);
            }
        }

        /// <summary>cigars.gd:460-461 prompt: holding nothing with a cigar lit, one key chip.</summary>
        public override string Prompt(IPlayer me) => MyLeft() > 0.0 && Btn.At == null && Btn.Hover == "" ? "{use} puff" : "";
    }
}

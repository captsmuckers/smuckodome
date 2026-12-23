using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart.Items;
using SmuckoDome.Net;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>What a kart carries and shows, as every screen knows it (<see cref="KartArmsMsg"/>).</summary>
    public sealed class KartArmsState
    {
        public const int Firing = 1, Back = 2, Shield = 4, Strapped = 8, Mercy = 16, Shredded = 32, Lost = 64, Tank = 128;
        /// <summary>Slot 0 / slot 1 holds a weapon that can't be used just now (KartRace.Waits): a red lamp blinks on it.</summary>
        public const int Waits0 = 256, Waits1 = 512;
        public int Pid, Eid = -1, Flags;
        /// <summary>Per slot: the item ("" = none), its rounds, or the kind still turning in the cylinder (-1 = not turning).</summary>
        public readonly string[] Id = { "", "" };
        public readonly int[] Ammo = new int[2];
        public readonly int[] Roll = { -1, -1 };
        public bool Has(int flag) => (Flags & flag) != 0;
        public bool Same(KartArmsState o) => Eid == o.Eid && Flags == o.Flags && Id[0] == o.Id[0] && Id[1] == o.Id[1] && Ammo[0] == o.Ammo[0] && Ammo[1] == o.Ammo[1]
            && Roll[0] == o.Roll[0] && Roll[1] == o.Roll[1];
    }

    /// <summary>
    /// The items on the wire and on screen (2026-12-21, the hooks). The rules are Core's (KartItems, KartHooks, KartThings,
    /// KartItemRules: <see cref="KartRace.ItemsTick"/>, on the server). Nothing here is a networked prop: every peer is told
    /// when a hook, a kart's weapons or a thing in the world changes, and draws them itself (Items/*.cs); a late joiner is
    /// told all of it once.
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>(every peer) the hooks: the kind on each and whether it's there.</summary>
        public readonly List<KartHook> SeenHooks = new List<KartHook>();
        /// <summary>(every peer) each kart's weapons, by its driver.</summary>
        public readonly Dictionary<int, KartArmsState> Arms = new Dictionary<int, KartArmsState>();
        /// <summary>(every peer but a dedicated server) what lies and flies about.</summary>
        public readonly Dictionary<int, KartThing> SeenThings = new Dictionary<int, KartThing>();
        /// <summary>Drawn at all (a peer with a screen).</summary>
        public KartItemsView? ItemsView;
        /// <summary>(every peer) two on every hook now.</summary>
        public bool LastLapHooks;
        int _hooksSent = -1;
        double _usedLocal = -9.0, _moveT;
        /// <summary>This screen's own driver.</summary>
        public int MyPid => Game.Net.MyId;

        /// <summary>Every peer, with the track: the hooks its box seed hangs (none with ITEMS off: the server says).</summary>
        void ItemsBuild()
        {
            var R = Race!;
            R.Riot |= Riot;
            R.Used = OnUsed;
            R.Slipped = r => { if (ByPid.TryGetValue(r.Pid, out var x)) x.D.Wob = Game.Rng.Randf() < 0.5 ? 4.0 : -4.0; };   // a fishtail (kart_drive.gd)
            R.Snatched = (r, h) => SendAll(new KartSnatchMsg { Pid = r.Pid, Hook = R.Hooks.IndexOf(h) }, Delivery.Unreliable, OnSnatch);
            R.ThingNew = t => SendAll(KartThingMsg.Of(t), Delivery.Reliable, OnThing);
            R.ThingTurned = t => SendAll(KartThingMsg.Of(t), Delivery.Reliable, OnThing);
            R.Stole = (a, b, id) => SendAll(new KartStoleMsg { Thief = a.Pid, Victim = b.Pid, Item = KartRace.ItemIndex(id) }, Delivery.Unreliable, OnStole);
            LilithSetup(R);
            R.ThingGone = (t, how) => SendAll(new KartThingGoneMsg { Id = t.Id, How = how }, Delivery.Reliable, OnThingGone);
            if (Build.Draws && !Game.Roster.Dedicated)
                ItemsView = new KartItemsView(this);
        }

        /// <summary>Server: hang the hooks.</summary>
        void ItemsStart(bool on)
        {
            if (on)
                Race!.SetHooks();
        }

        /// <summary>--kart-wave3: the tank, the zombies, the police car, the ball and chain and the arms truck are in the race (off without it:
        /// KartRace.Riot). The server's word.</summary>
        public static bool Riot = Array.IndexOf(Environment.GetCommandLineArgs(), "--kart-wave3") >= 0;

                void SendAll<TM>(TM m, Delivery how, Action<TM> here) where TM : class, INetMessage, new()
        {
            if (!Game.Roster.Dedicated)
                here(m);
            Game.Net.ToSome(pid => pid != 1, m, how);
        }

        /// <summary>Server, every tick of the race: the rules, then whatever changed to everyone.</summary>
        void ItemsServer(double dt)
        {
            if (Race!.State == "race")
                Race.ItemsTick(dt, Game.Rng);
            _moveT -= dt;
            if (_moveT <= 0.0 && Race.Things.Count > 0)
            {
                _moveT = 0.1;
                foreach (var t in Race.Things)
                    if (KartRace.ThingTable[t.Kind].Steers)
                        Game.Net.ToSome(pid => pid != 1, new KartThingMoveMsg { Id = t.Id, Pos = t.Pos, Vel = t.Vel }, Delivery.Unreliable);
            }
            if (_hooksSent != Race.HooksRev)
            {
                _hooksSent = Race.HooksRev;
                var m = HooksMsg();
                OnHooks(m);
                Game.Net.ToSome(pid => pid != 1, m, Delivery.Reliable);
            }
            foreach (var r in Racers)
            {
                var s = ArmsOf(r, Race);
                if (Arms.TryGetValue(s.Pid, out var was) && was.Same(s))
                    continue;
                Arms[s.Pid] = s;
                Game.Net.ToSome(pid => pid != 1, new KartArmsMsg { S = s }, Delivery.Reliable);
            }
            ThingsTicked();
        }

        // ---- the host's own screen: things drawn between ticks (2026-12-22, as the karts are: EntityBase.Between). The rules move them 60 times a second; at 120
        // pictures a second a bottle stood still in every other one. SeenThings is only what's drawn, so what's in it goes from the tick before last's place
        // to the last one's, at most a tick late, like the karts. (A joined player's screen moves them on by itself, every picture.)
        /// <summary>(tests) off: drawn where the last tick left them, as it was.</summary>
        public static bool ThingsBetween = true;
        Dictionary<int, (Vec3 P0, Vec3 P1, double A0, double A1)> _th = new Dictionary<int, (Vec3, Vec3, double, double)>(), _thWas = new Dictionary<int, (Vec3, Vec3, double, double)>();

        void ThingsTicked()
        {
            if (Game.Roster.Dedicated)
                return;
            (_th, _thWas) = (_thWas, _th);
            _th.Clear();
            foreach (var t in Race!.Things)
                // (new, or more than any of them goes in a tick: no smear across)
                _th[t.Id] = _thWas.TryGetValue(t.Id, out var w) && (t.Pos - w.P1).LengthSquared() < 9f ? (w.P1, t.Pos, w.A1, t.Age) : (t.Pos, t.Pos, t.Age, t.Age);
        }

        KartHooksMsg HooksMsg()
        {
            var m = new KartHooksMsg();
            foreach (var h in Race!.Hooks)
                m.H.Add((byte)((int)h.Class | (h.Up ? 8 : 0) | (Race.DoubleHooks ? 16 : 0)));
            return m;
        }

        static KartArmsState ArmsOf(Racer r, KartRace R)
        {
            var s = new KartArmsState { Pid = r.R.Pid, Eid = r.Kart.Valid ? r.Kart.Eid : -1 };
            for (int i = 0; i < KartRace.SlotN; i++)
            {
                var sl = r.R.Slots[i];
                s.Id[i] = sl.Id;
                // (a gun that empties itself: every fifth round is news)
                s.Ammo[i] = sl.Ready && KartRace.ItemOf(sl.Id)!.Rate > 0.0 ? (sl.Ammo + 4) / 5 * 5 : sl.Ammo;
                s.Roll[i] = sl.RollT > 0.0 ? (int)sl.Class : -1;
            }
            s.Flags = (r.R.Firing ? KartArmsState.Firing : 0) | (r.R.Firing && r.R.FireBack ? KartArmsState.Back : 0) | (r.R.ShieldT > 0.0 ? KartArmsState.Shield : 0)
                | (r.R.JetT > 0.0 ? KartArmsState.Strapped : 0) | (!r.R.Fin && r.R.HazT > 0.0 && r.R.SpinT <= 0.0 && r.R.SlickT <= 0.0 ? KartArmsState.Mercy : 0)
                | (r.R.TankT > 0.0 ? KartArmsState.Tank : 0) | (R.Waits(r.R.Slots[0].Id) ? KartArmsState.Waits0 : 0) | (R.Waits(r.R.Slots[1].Id) ? KartArmsState.Waits1 : 0) | (r.R.ShredT > 0.0 ? KartArmsState.Shredded : 0) | (r.R.SpinT > 0.0 || r.R.SlickT > 0.0 ? KartArmsState.Lost : 0);
            return s;
        }

        /// <summary>A late joiner: everything there is.</summary>
        void SendItemsTo(int pid)
        {
            Game.Net.ToPeer(pid, HooksMsg(), Delivery.Reliable);
            foreach (var s in Arms.Values)
                Game.Net.ToPeer(pid, new KartArmsMsg { S = s }, Delivery.Reliable);
            foreach (var t in Race!.Things)
                Game.Net.ToPeer(pid, KartThingMsg.Of(t), Delivery.Reliable);
        }

        // ------------------------------------------------------------------ using it

        /// <summary>The stick pulled back, or the brake held: fire behind.</summary>
        public static bool WantsBack(Vec2 raw, int b) => raw.Y > 0.5f || (b & 32) != 0;

        void OnUsed(KartRacer r, KartItemDef d, bool back)
        {
            var m = new KartUseMsg { Pid = r.Pid, Item = KartRace.ItemIndex(d.Id), Back = back };
            SendAll(m, Delivery.Unreliable, OnUse);
        }

        /// <summary>Every screen: someone used something (the driver's own client has shown it already).</summary>
        void OnUse(KartUseMsg m)
        {
            Bump("use");
            if (!Game.IsServer && m.Pid == Game.Net.MyId && Time.realtimeSinceStartupAsDouble - _usedLocal < 0.8)
                return;
            ShowUse(m.Pid, m.Item, m.Back);
        }

        void ShowUse(int pid, int item, bool back)
        {
            if (item < 0 || item >= KartRace.ItemTable.Count)
                return;
            var d = KartRace.ItemTable[item];
            if (d.Id == KartRace.Phone)
                Ring();   // (everyone hears it)
            else if (KartOf(pid) is { } k)
                KartMix.At(d.Sound, k.DrawnPosition, 1.2, d.Pitch);
            ItemsView?.Use(pid, d, back);
        }

        /// <summary>A predicting client, its own button: the flash and the bang now, the hits when the server says.</summary>
        void UseLocal(int pressed, Vec2 raw, int b)
        {
            if ((pressed & KartRace.ItemBtn) == 0 || Me == null || Me.Fin || Me.State != "race" || Me.Spin || Time.realtimeSinceStartupAsDouble - _usedLocal < 0.35)
                return;
            if (!Arms.TryGetValue(Game.Net.MyId, out var s) || s.Id[0] == "" || s.Has(KartArmsState.Firing))
                return;
            if (KartRace.ItemOf(s.Id[0])!.Can != null)
                return;   // (it may be refused: the server says)
            _usedLocal = Time.realtimeSinceStartupAsDouble;
            ShowUse(Game.Net.MyId, KartRace.ItemIndex(s.Id[0]), WantsBack(raw, b));
        }

        /// <summary>The kart body of a driver on this peer, or null.</summary>
        public VehicleBody? KartOf(int pid)
        {
            if (pid == Game.Net.MyId && Own != null && Own.Valid)
                return Own;
            return Arms.TryGetValue(pid, out var s) && s.Eid >= 0 && Game.Entities.TryGetValue(s.Eid, out var e) && e is VehicleBody v && v.Valid ? v : null;
        }

        // ------------------------------------------------------------------ every screen

        void OnHooks(KartHooksMsg m)
        {
            Bump("hooks");
            if (T == null)
                return;
            if (SeenHooks.Count != m.H.Count)
            {
                SeenHooks.Clear();
                if (m.H.Count > 0)
                    SeenHooks.AddRange(KartRace.MakeHooks(T, BoxSeed));
                ItemsView?.Hooks.Build(SeenHooks);
            }
            bool two = m.H.Count > 0 && (m.H[0] & 16) != 0;
            if (two && !LastLapHooks)
                AudioSystem.Ui("st_alarm", 0.55);   // the leader is on the last lap: two on every hook
            LastLapHooks = two;
            if (ItemsView != null)
                ItemsView.Hooks.Double = two;
            for (int i = 0; i < m.H.Count && i < SeenHooks.Count; i++)
            {
                SeenHooks[i].Class = (KartClass)(m.H[i] & 3);
                SeenHooks[i].T = (m.H[i] & 8) != 0 ? 0.0 : 1.0;
            }
        }

        void OnSnatch(KartSnatchMsg m)
        {
            Bump("snatch");
            if (m.Hook >= 0 && m.Hook < SeenHooks.Count)
                ItemsView?.Hooks.Snatch(m.Hook, KartOf(m.Pid));
        }

        void OnArms(KartArmsMsg m)
        {
            Bump("arms");
            if (!Game.IsServer)
                Arms[m.S.Pid] = m.S;
        }

        void OnThing(KartThingMsg m)
        {
            Bump("thing");
            var t = m.T.Copy();
            if (!Game.IsServer && Game.Net is FishNetFacade f)
            {
                double late = Math.Min(0.15, f.RoundTrip * 0.5);   // (it flew on while the message came)
                t.Age += late;
                if (T != null)
                    KartRace.MoveThing(T, t, late);
            }
            SeenThings[t.Id] = t;
        }

        void OnThingMove(KartThingMoveMsg m)
        {
            Bump("move");
            if (Game.IsServer || !SeenThings.TryGetValue(m.Id, out var t))
                return;
            double late = Game.Net is FishNetFacade f ? Math.Min(0.15, f.RoundTrip * 0.5) : 0.0;
            t.Vel = m.Vel;
            t.Pos = m.Pos;
            t.Unheard = 0.0;
            if (T != null)
                KartRace.MoveThing(T, t, late);
            t.Unheard = 0.0;
        }

        void OnStole(KartStoleMsg m)
        {
            Bump("stole");
            if (m.Item >= 0 && m.Item < KartRace.ItemTable.Count)
                ItemsView?.Steal(m.Thief, m.Victim, KartRace.ItemTable[m.Item].Id);
        }

        void OnThingGone(KartThingGoneMsg m)
        {
            Bump("gone");
            if (!SeenThings.TryGetValue(m.Id, out var t))
                return;
            SeenThings.Remove(m.Id);
            ItemsView?.Things.Gone(t, m.How);
        }

        /// <summary>Every drawn frame: things move on as Core moves them, and everything is drawn.</summary>
        void ItemsFrame(double dt)
        {
            if (T == null)
                return;
            if (Game.IsServer)
            {
                float k = ThingsBetween ? Gs.TickFrac : 1f;
                foreach (var t in Race!.Things)
                    if (SeenThings.TryGetValue(t.Id, out var s))
                    {
                        s.Pos = t.Pos;
                        s.Vel = t.Vel;
                        s.Life = t.Life;
                        s.Age = t.Age;
                        if (k < 1f && _th.TryGetValue(t.Id, out var w))
                            (s.Pos, s.Age) = (w.P0 == w.P1 ? w.P1 : Vec3.Lerp(w.P0, w.P1, k), w.A0 + (w.A1 - w.A0) * k);
                    }
            }
            else
                foreach (var t in SeenThings.Values)
                {
                    t.Age += dt;
                    KartRace.MoveThing(T, t, dt);
                    if (t.Kind == "sticky" && KartOf(t.Target) is { } on)
                        t.Pos = on.DrawnPosition;
                }
            ItemsView?.Frame((float)dt);
        }

        // ------------------------------------------------------------------ the world (server)

        static readonly RaycastHit[] _rayHits = new RaycastHit[24];

        /// <summary>IKartRaceHost.Ray: how much of the way from a to b is clear of the course's own walls (karts and loose junk
        /// don't count).</summary>
        public double Ray(Vec3 a, Vec3 b)
        {
            Vector3 ua = a.ToUnity(), d = b.ToUnity() - ua;
            float len = d.magnitude;
            if (len < 0.001f)
                return 1.0;
            int n = Gs.PhysicsScene.Raycast(ua, d / len, _rayHits, len, PhysicsLayers.UnityMaskOf(1), QueryTriggerInteraction.Ignore);
            float best = len;
            for (int i = 0; i < n; i++)
                if (_rayHits[i].collider.attachedRigidbody == null && _rayHits[i].distance < best)
                    best = _rayHits[i].distance;
            return best >= len ? 1.0 : best / len;
        }

        /// <summary>kart_race.gd:2407-2412 on_player_fell.</summary>
        public override void OnPlayerFell(IPlayer p)
        {
            if (ByPid.TryGetValue(p.PeerId, out var r))
                Respawn(r, true);
            else
                Respawn(p, T!.GridPos(0) + GdVec.Up);
        }
    }
}

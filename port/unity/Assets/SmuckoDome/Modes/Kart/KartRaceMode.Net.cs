using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// The kart wire (kart_race.gd's rpcs, KartMessages.cs): the track to every peer (:170-174, :374-376, :740-753), the
    /// sounds and sparks, each player's own status (:2437-2463 _send_me / _c_me), the standings (:908-911, :946-952), the
    /// predicting client's inputs and the server's acks (:1690-1715).
    /// </summary>
    public sealed partial class KartRaceMode
    {
        readonly List<IDisposable> _subs = new List<IDisposable>();
        /// <summary>(tests) messages of each kind this peer's mode handled.</summary>
        public readonly Dictionary<string, int> Got = new Dictionary<string, int>();
        /// <summary>The client's own status from the server (kart_race.gd _me; null until the first).</summary>
        public KartMe? Me;
        public int MeK = -1;
        /// <summary>kart_race.gd:874 last_standings (every peer).</summary>
        public KartStandings? LastStandings;

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.Kart;
            n.Register<KartTrackMsg>((ushort)(b + 1));
            n.Register<KartSndMsg>((ushort)(b + 2));
            n.Register<KartSparksMsg>((ushort)(b + 4));
            n.Register<KartMeMsg>((ushort)(b + 5));
            n.Register<KartStandingsMsg>((ushort)(b + 6));
            n.Register<KartKinMsg>((ushort)(b + 7));
            n.Register<KartAckMsg>((ushort)(b + 8));
            n.Register<KartLabNetMsg>((ushort)(b + 9));
            n.Register<KartClockMsg>((ushort)(b + 10));
            n.Register<KartHooksMsg>((ushort)(b + 11));
            n.Register<KartSnatchMsg>((ushort)(b + 12));
            n.Register<KartArmsMsg>((ushort)(b + 13));
            n.Register<KartThingMsg>((ushort)(b + 14));
            n.Register<KartThingGoneMsg>((ushort)(b + 15));
            n.Register<KartUseMsg>((ushort)(b + 16));
            n.Register<KartThingMoveMsg>((ushort)(b + 17));
            n.Register<KartStoleMsg>((ushort)(b + 18));
            TuneNet();   // (+ 19)
            n.Register<KartLilithMsg>((ushort)(b + 21));
            _subs.Add(n.OnClient<KartLilithMsg>(OnLilith));
            _subs.Add(n.OnClient<KartThingMoveMsg>(OnThingMove));
            _subs.Add(n.OnClient<KartStoleMsg>(OnStole));
            _subs.Add(n.OnClient<KartHooksMsg>(OnHooks));
            _subs.Add(n.OnClient<KartSnatchMsg>(OnSnatch));
            _subs.Add(n.OnClient<KartArmsMsg>(OnArms));
            _subs.Add(n.OnClient<KartThingMsg>(OnThing));
            _subs.Add(n.OnClient<KartThingGoneMsg>(OnThingGone));
            _subs.Add(n.OnClient<KartUseMsg>(OnUse));
            _subs.Add(n.OnClient<KartClockMsg>(OnClock));
            _subs.Add(n.OnClient<KartTrackMsg>(m =>
            {
                Bump("track");
                if (T == null && KartTracks.Make(m.T) != null)   // (kart_race.gd:374-376 _c_track)
                {
                    if (m.Cup != "")
                        CupState = new KartCupState { Id = m.Cup, Race = m.CupRace };
                    else if (!Game.IsServer)
                        CupState = null;
                    SetTrack(m.T, m.Cols, m.Bs);
                }
            }));
            _subs.Add(n.OnClient<KartSndMsg>(m =>
            {
                Bump("snd");
                SmuckoDome.Game.Audio.AudioSystem.At(m.Ev, m.Pos, m.Size, m.Pitch);
            }));
            _subs.Add(n.OnClient<KartSparksMsg>(OnSparks));
            _subs.Add(n.OnClient<KartMeMsg>(OnMe));
            _subs.Add(n.OnClient<KartStandingsMsg>(m => OnStandings(m.S)));
            _subs.Add(n.OnClient<KartAckMsg>(m =>
            {
                Bump("ack");
                OnAck(m.A);
            }));
            _subs.Add(n.OnServer<KartKinMsg>(OnKin));
            _subs.Add(n.OnServer<KartLabNetMsg>((pid, m) => LabNetReport(m.D)));
        }

        void NetCleanup()
        {
            foreach (var s in _subs)
                s.Dispose();
            _subs.Clear();
        }

        void Bump(string k) => Got[k] = (Got.TryGetValue(k, out var v) ? v : 0) + 1;

        KartTrackMsg TrackMsg() => new KartTrackMsg
        {
            T = TrackId, Cols = T != null ? T.GridCols : 2, Bs = BoxSeed, Cup = CupState?.Id ?? "", CupRace = CupState?.Race ?? 0,
        };

        /// <summary>kart_race.gd:172-174: the track to every client in the audience (spectators too).</summary>
        void SendTrackToAll()
        {
            foreach (int pid in Game.Net.Audience)
                if (pid != 1)
                    Game.Net.ToPeer(pid, TrackMsg(), Delivery.Reliable);
        }

        /// <summary>kart_race.gd:740-753: late joiners and spectators.</summary>
        void SendTrackTo(int pid)
        {
            Game.Net.ToPeer(pid, TrackMsg(), Delivery.Reliable);
            SendTuneTo(pid);
            SendClockTo(pid);
        }

        /// <summary>kart_race.gd:2437-2448 _send_me: each person's own kart status, five times a second.</summary>
        void SendMe()
        {
            foreach (var r in Racers)
                if (!r.R.Cpu)
                    SendMe(r);
        }

        /// <summary>One person's status (the five-a-second send, or now: just rescued).</summary>
        void SendMe(Racer r)
        {
            var R = Race!;
            var m = new KartMeMsg
            {
                Me = new KartMe
                {
                    Pos = r.R.Rank + 1, N = Racers.Count, Lap = Math.Min(r.R.Laps + 1, RaceLaps), Laps = RaceLaps, Item = r.R.Item,
                    Roll = r.R.Slots[0].RollT > 0.0, Fin = r.R.Fin, Drift = r.R.C.Drift ? r.R.C.Lvl : -1, State = R.State, Jet = r.R.JetT > 0.0,
                    Spin = r.R.SpinT > 0.0, Shield = r.R.ShieldT > 0.0, Slowed = r.R.SlowT > 0.0, Slick = r.R.SlickT > 0.0, Off = r.R.RescueT > 0.0,
                },
                K = r.Kart.Valid ? r.Kart.Eid : -1,
            };
            if (r.R.Pid == 1 || r.R.Pid == Game.Net.MyId)
                OnMe(m);
            else if (Game.Roster.Players.Has(r.R.Pid))
                Game.Net.ToPeer(r.R.Pid, m, Delivery.UnreliableOrdered);
        }

        /// <summary>kart_race.gd:2451-2462 _c_me: my status; a client starts predicting its own kart (k) when it sees it.</summary>
        void OnMe(KartMeMsg m)
        {
            Bump("me");
            Me = m.Me;
            MeK = m.K;
            if (Game.IsServer)
                return;
            if (Own != null && !Own.Valid)
                Own = null;
            int k = m.K;
            if (k >= 0 && (Own == null || Own.Eid != k) && Game.Entities.TryGetValue(k, out var e) && e is VehicleBody v && v.Valid && PredictsOwnKart())
                PredictOn(v);
        }

        /// <summary>kart_race.gd:1689-1701 _s_kin: a predicting client's numbered input (newer than the last, kept 8 deep).</summary>
        void OnKin(int pid, KartKinMsg m)
        {
            if (!ByPid.TryGetValue(pid, out var r) || r.R.Cpu || m.Seq <= r.KinRx)
                return;
            for (int i = m.Ins.Count - 1; i >= 0; i--)   // (the oldest first; those I have already don't count)
            {
                int seq = m.Seq - i;
                if (seq <= r.KinRx || seq <= 0)
                    continue;
                r.KinQ.Add((seq, m.Ins[i].Raw.LimitLength(1.0), m.Ins[i].B, m.Ins[i].Did));
                if (r.KinQ.Count > 8)
                    r.KinQ.RemoveAt(0);
            }
            r.KinRx = m.Seq;
            r.R.KinT = Race!.Clock;
        }

        /// <summary>kart_race.gd:1704-1712 _send_ack.</summary>
        void SendAck(Racer r, VehicleBody v)
        {
            var c = r.D;
            var b = r.R.C;
            var q = v.Rotation;
            var p = v.Position;
            var lv = v.Velocity;
            var m = new KartAckMsg();
            var a = m.A;
            a[0] = r.KinDone; a[1] = p.X; a[2] = p.Y; a[3] = p.Z; a[4] = q.X; a[5] = q.Y; a[6] = q.Z; a[7] = q.W; a[8] = lv.X; a[9] = lv.Y; a[10] = lv.Z;
            a[11] = (float)b.BoostT; a[12] = (float)b.BoostPow; a[13] = (float)r.R.SpinT; a[14] = (float)b.Top; a[15] = (float)b.BaseTop;
            a[16] = (float)c.AccelK; a[17] = (float)c.GripK; a[18] = (float)c.SteerK; a[19] = c.Locked ? 1f : 0f; a[20] = (float)Race!.DraftShare(r.R);
            a[21] = b.Drift ? (float)b.Dir : 0f; a[22] = (float)b.Charge; a[23] = b.Stack; a[24] = (float)r.KinRaceT; a[25] = r.R.Respawns;
            a[26] = c.Chain; a[27] = (float)c.ChainT; a[28] = (float)c.DriftCd; a[29] = (float)c.Mind;
            Game.Net.ToPeer(r.R.Pid, m, Delivery.UnreliableOrdered);
        }
    }
}

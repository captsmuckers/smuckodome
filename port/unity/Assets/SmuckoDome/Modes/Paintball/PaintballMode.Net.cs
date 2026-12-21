using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Net;
using Codec = SmuckoDome.Core.Paintball.PaintballCodec;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// Card P4-PB-15, the wire: paintball.gd:1180-1196 _send_all / _send_to (the host runs its own copy unless dedicated,
    /// then the clients), 377-386 _c_map, and the client handlers' state half (1959-2181: _c_state / _c_board decoded by
    /// Core into <see cref="C"/>, the feed, hit marks, hurts, the blower's rev, tracers, washes, the round's clear, the
    /// shooter's refusals). What each one draws or plays is the view's (partial methods: .View / .LocalShot / PbUi).
    /// </summary>
    public sealed partial class PaintballMode
    {
        readonly List<IDisposable> _subs = new List<IDisposable>();
        /// <summary>(labs / tests) messages each kind the local client got.</summary>
        public readonly Dictionary<string, int> Got = new Dictionary<string, int>();
        /// <summary>paintball.gd:173 feed: [clock, killer, victim, weapon idx, head, killer team, victim team].</summary>
        public readonly List<(double T, int By, int Pid, int W, bool Head, int Kt, int Vt)> Feed = new List<(double, int, int, int, bool, int, int)>();
        /// <summary>paintball_sfx_net (server): the --join client's sound tally.</summary>
        public string LabHeard = "";

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.Paintball;
            n.Register<PbMapMsg>((ushort)(b + 1));
            n.Register<PbStateMsg>((ushort)(b + 2));
            n.Register<PbBoardMsg>((ushort)(b + 3));
            n.Register<PbFeedMsg>((ushort)(b + 4));
            n.Register<PbHitMarkMsg>((ushort)(b + 5));
            n.Register<PbHurtMsg>((ushort)(b + 6));
            n.Register<PbRevMsg>((ushort)(b + 7));
            n.Register<PbTracersMsg>((ushort)(b + 8));
            n.Register<PbWashMsg>((ushort)(b + 9));
            n.Register<PbClearMsg>((ushort)(b + 10));
            n.Register<PbRefuseMsg>((ushort)(b + 11));
            n.Register<PbLabHeardMsg>((ushort)(b + 12));
            _subs.Add(n.OnClient<PbMapMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbStateMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbBoardMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbFeedMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbHitMarkMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbHurtMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbRevMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbTracersMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbWashMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbClearMsg>(OnClientMsg));
            _subs.Add(n.OnClient<PbRefuseMsg>(OnClientMsg));
            _subs.Add(n.OnServer<PbLabHeardMsg>((pid, m) =>
            {
                if (Lab == "paintball_sfx_net")
                    LabHeard = m.Tally;
            }));
        }

        void NetCleanup()
        {
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
        }

        // ------------------------------------------------------------------ sends

        static (INetMessage M, Delivery D)? Wrap(string method, object?[] a)
        {
            switch (method)
            {
                case "_c_state": return (new PbStateMsg { B = (byte[])a[0]! }, Delivery.Unreliable);
                case "_c_board": return (new PbBoardMsg { B = (byte[])a[0]! }, Delivery.Reliable);
                case "_c_tr": return (new PbTracersMsg { B = (byte[])a[0]! }, Delivery.Unreliable);
                case "_c_feed":
                    return (new PbFeedMsg
                    {
                        By = Convert.ToInt32(a[0]), Pid = Convert.ToInt32(a[1]), Bw = Convert.ToInt32(a[2]), Head = (bool)a[3]!,
                        Kt = Convert.ToInt32(a[4]), Vt = Convert.ToInt32(a[5]),
                    }, Delivery.Reliable);
                case "_c_hm": return (new PbHitMarkMsg { Dmg = Convert.ToInt32(a[0]), Fl = Convert.ToInt32(a[1]), At = (Vec3)a[2]! }, Delivery.Reliable);
                case "_c_hurt": return (new PbHurtMsg { From = (Vec3)a[0]!, Dmg = Convert.ToInt32(a[1]) }, Delivery.Reliable);
                case "_c_rev": return (new PbRevMsg { Dir = Convert.ToDouble(a[0]) }, Delivery.Reliable);
                case "_c_wash": return (new PbWashMsg { Eid = Convert.ToInt32(a[0]) }, Delivery.Reliable);
                case "_c_clear": return (new PbClearMsg(), Delivery.Reliable);
                case "_c_refuse":
                    return (new PbRefuseMsg { Why = Convert.ToInt32(a[0]), Mag = Convert.ToInt32(a[1]), Fired = Convert.ToInt32(a[2]), Res = Convert.ToInt32(a[3]) },
                        Delivery.Reliable);
            }
            return null;
        }

        /// <summary>paintball.gd:1180-1188 _send_all: the host's own copy (not dedicated), then every client.</summary>
        public void SendAll(string method, object?[] args)
        {
            var w = Wrap(method, args);
            if (w == null)
                return;
            var (m, d) = w.Value;
            if (!Game.Roster.Dedicated)
                OnClientMsg(m);
            SendOut(p => p != 1, m, d);
        }

        /// <summary>paintball.gd:1191-1196 _send_to: me (not dedicated) at once, else that peer.</summary>
        public void SendTo(int pid, string method, object?[] args)
        {
            var w = Wrap(method, args);
            if (w == null)
                return;
            var (m, d) = w.Value;
            if (pid == Game.Net.MyId && !Game.Roster.Dedicated)
                OnClientMsg(m);
            else if (Game.Roster.Players.Has(pid) && pid != 1)
                SendOut(p => p == pid, m, d);
        }

        void SendOut(Func<int, bool> who, INetMessage m, Delivery d)
        {
            switch (m)
            {
                case PbStateMsg x: Game.Net.ToSome(who, x, d); break;
                case PbBoardMsg x: Game.Net.ToSome(who, x, d); break;
                case PbTracersMsg x: Game.Net.ToSome(who, x, d); break;
                case PbFeedMsg x: Game.Net.ToSome(who, x, d); break;
                case PbHitMarkMsg x: Game.Net.ToSome(who, x, d); break;
                case PbHurtMsg x: Game.Net.ToSome(who, x, d); break;
                case PbRevMsg x: Game.Net.ToSome(who, x, d); break;
                case PbWashMsg x: Game.Net.ToSome(who, x, d); break;
                case PbClearMsg x: Game.Net.ToSome(who, x, d); break;
                case PbRefuseMsg x: Game.Net.ToSome(who, x, d); break;
            }
        }

        /// <summary>paintball.gd:278-281: the map to every client in the audience (not the labs' stand-ins).</summary>
        void SendMapToAll()
        {
            foreach (int pid in Game.Net.Audience)
                if (pid != 1)
                    Game.Net.ToPeer(pid, new PbMapMsg { Id = MapId }, Delivery.Reliable);
        }

        /// <summary>paintball.gd:1826-1827 (late joiners), 386 on_spectator_joined.</summary>
        void SendMapTo(int pid) => Game.Net.ToPeer(pid, new PbMapMsg { Id = MapId }, Delivery.Reliable);

        // ------------------------------------------------------------------ client handlers

        void Count(string k) => Got[k] = (Got.TryGetValue(k, out var n) ? n : 0) + 1;

        void OnClientMsg(INetMessage msg)
        {
            switch (msg)
            {
                case PbMapMsg mm:
                    Count("map");
                    if (Map == null)   // (paintball.gd:377-379 _c_map)
                        SetMap(mm.Id);
                    break;
                case PbStateMsg st:
                    Count("state");
                    Codec.DecodeState(C, st.B);
                    OnState();
                    break;
                case PbBoardMsg bm:
                    Count("board");
                    Codec.DecodeBoard(C, bm.B);
                    break;
                case PbFeedMsg f:
                    Count("feed");
                    Feed.Add((C.ClT, f.By, f.Pid, f.Bw, f.Head, f.Kt, f.Vt));
                    if (Feed.Count > 6)
                        Feed.RemoveAt(0);
                    ViewFeed(f);
                    break;
                case PbHitMarkMsg hm:
                    Count("hm");
                    ViewHitMark(hm);
                    break;
                case PbHurtMsg h:
                    Count("hurt");
                    ViewHurt(h);
                    break;
                case PbRevMsg rv:
                    Count("rev");
                    ViewRev(rv.Dir);
                    break;
                case PbTracersMsg tr:
                    Count("tr");
                    ViewTracers(tr.B);
                    break;
                case PbWashMsg w:
                    Count("wash");
                    ViewWash(w.Eid);
                    break;
                case PbClearMsg _:
                    Count("clear");
                    ViewClear();
                    break;
                case PbRefuseMsg rf:
                    Count("refuse");
                    ViewRefuse(rf);
                    break;
            }
        }
    }
}

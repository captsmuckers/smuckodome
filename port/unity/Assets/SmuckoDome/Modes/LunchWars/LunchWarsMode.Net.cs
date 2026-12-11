using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.LunchWars
{
    // ------------------------------------------------------------------ Lunch Wars' messages (P4-LW-27 / LW-31)
    // MessageIds.Lunch block (360-399): 360 slow, 361 fast (LW-27); LW-31: 362 shop, 363 cast, 364 sfx, 365 cue, 366 act,
    // 367 shot, 368 zone, 369 feed, 370 ping ask, 371 ping, 372 coin, 373 toys, 374 hit, 375 line, 376 callout.
    // Each Godot RPC is one message (PHASE4 LW "Messages"). Handlers copy at once: the facade reuses one instance per type.

    /// <summary>lunch_wars.gd 4504 _c_slow(b): the SLOW channel (reliable, only when it changes). Core/LunchNet packs it.</summary>
    public sealed class LwSlowMsg : INetMessage
    {
        public byte[] B = Array.Empty<byte>();
        public void Write(NetWriter w) => LwIo.Bytes(w, B);
        public void Read(NetReader r) => B = LwIo.Bytes(r);
    }

    /// <summary>lunch_wars.gd 4553 _c_fast(b): the FAST channel (4 Hz, unreliable ordered, per recipient).</summary>
    public sealed class LwFastMsg : INetMessage
    {
        public byte[] B = Array.Empty<byte>();
        public void Write(NetWriter w) => LwIo.Bytes(w, B);
        public void Read(NetReader r) => B = LwIo.Bytes(r);
    }

    /// <summary>lunch_wars.gd 827 _c_shop(): the SNACK SHACK panel opens (reliable, to one kid).</summary>
    public sealed class LwShopMsg : INetMessage
    {
        public void Write(NetWriter w) { }
        public void Read(NetReader r) { }
    }

    /// <summary>lunch_wars.gd 2437 _c_cast(pid, slot, at, c): the cast flash (unreliable, everyone).</summary>
    public sealed class LwCastMsg : INetMessage
    {
        public int Pid, Slot;
        public Vec3 At;
        public Rgba C;
        public void Write(NetWriter w) { w.VarInt(Pid); w.VarInt(Slot); w.Vec3(At); w.Color(C); }
        public void Read(NetReader r) { Pid = (int)r.VarInt(); Slot = (int)r.VarInt(); At = r.Vec3(); C = r.Color(); }
        public LwCastMsg Copy() => (LwCastMsg)MemberwiseClone();
    }

    /// <summary>lunch_wars.gd 2462 _c_sfx_t(event, at, size, pitch, team, by_pid): a sound at a place; an enemy's louder,
    /// a teammate's softer (unreliable, everyone).</summary>
    public sealed class LwSfxMsg : INetMessage
    {
        public string Ev = "";
        public Vec3 At;
        public float Size, Pitch;
        public int Team, By;
        public void Write(NetWriter w) { w.String(Ev); w.Vec3(At); w.Float(Size); w.Float(Pitch); w.VarInt(Team); w.VarInt(By); }
        public void Read(NetReader r) { Ev = r.String(); At = r.Vec3(); Size = r.Float(); Pitch = r.Float(); Team = (int)r.VarInt(); By = (int)r.VarInt(); }
    }

    /// <summary>lunch_wars.gd 2510 _c_cue(event, vol): a flat cue for one team or one kid (unreliable).</summary>
    public sealed class LwCueMsg : INetMessage
    {
        public string Ev = "";
        public float Vol;
        public void Write(NetWriter w) { w.String(Ev); w.Float(Vol); }
        public void Read(NetReader r) { Ev = r.String(); Vol = r.Float(); }
    }

    /// <summary>lunch_wars.gd 2570 _s_act(kind, arg): a kid's action key, client to server (reliable): 0 ultimate, 1 learn,
    /// 2 use item, 3 recall / buyback, 4 buy, 5 sell.</summary>
    public sealed class LwActMsg : INetMessage
    {
        public int Kind, Arg;
        public void Write(NetWriter w) { w.VarInt(Kind); w.VarInt(Arg); }
        public void Read(NetReader r) { Kind = (int)r.VarInt(); Arg = (int)r.VarInt(); }
    }

    /// <summary>lunch_wars.gd 2680 _c_shot_u(from, to, dur, kind): a shot's streak (unreliable, everyone).</summary>
    public sealed class LwShotMsg : INetMessage
    {
        public Vec3 From, To;
        public float Dur;
        public string Kind = "";
        public void Write(NetWriter w) { w.Vec3(From); w.Vec3(To); w.Float(Dur); w.String(Kind); }
        public void Read(NetReader r) { From = r.Vec3(); To = r.Vec3(); Dur = r.Float(); Kind = r.String(); }
        public LwShotMsg Copy() => (LwShotMsg)MemberwiseClone();
    }

    /// <summary>lunch_wars.gd 2686 _c_zone_u(pos, r, dur, kind): a ground zone (unreliable, everyone).</summary>
    public sealed class LwZoneMsg : INetMessage
    {
        public Vec3 Pos;
        public float R, Dur;
        public string Kind = "";
        public void Write(NetWriter w) { w.Vec3(Pos); w.Float(R); w.Float(Dur); w.String(Kind); }
        public void Read(NetReader r) { Pos = r.Vec3(); R = r.Float(); Dur = r.Float(); Kind = r.String(); }
        public LwZoneMsg Copy() => (LwZoneMsg)MemberwiseClone();
    }

    /// <summary>lunch_wars.gd 2692 _c_feed(kind, an, ah, bn, bh, team): the kill feed (reliable, everyone).</summary>
    public sealed class LwFeedMsg : INetMessage
    {
        public string Kind = "", An = "", Bn = "";
        public int Ah, Bh, Team;
        public void Write(NetWriter w) { w.String(Kind); w.String(An); w.VarInt(Ah); w.String(Bn); w.VarInt(Bh); w.VarInt(Team); }
        public void Read(NetReader r) { Kind = r.String(); An = r.String(); Ah = (int)r.VarInt(); Bn = r.String(); Bh = (int)r.VarInt(); Team = (int)r.VarInt(); }
        public LwFeedMsg Copy() => (LwFeedMsg)MemberwiseClone();
    }

    /// <summary>lunch_wars.gd 2713 _s_ping(at): a kid pings the ground (client to server, reliable).</summary>
    public sealed class LwPingAskMsg : INetMessage
    {
        public Vec3 At;
        public void Write(NetWriter w) => w.Vec3(At);
        public void Read(NetReader r) => At = r.Vec3();
    }

    /// <summary>lunch_wars.gd 2771 _c_ping(k, at, pid): a teammate's ping (reliable, to each person on the team).</summary>
    public sealed class LwPingMsg : INetMessage
    {
        public int K, Pid;
        public Vec3 At;
        public void Write(NetWriter w) { w.VarInt(K); w.Vec3(At); w.VarInt(Pid); }
        public void Read(NetReader r) { K = (int)r.VarInt(); At = r.Vec3(); Pid = (int)r.VarInt(); }
        public LwPingMsg Copy() => (LwPingMsg)MemberwiseClone();
    }

    /// <summary>lunch_wars.gd 2831 _c_coin(at, amount, last_hit): coins popping for the kid who earned them (unreliable).</summary>
    public sealed class LwCoinMsg : INetMessage
    {
        public Vec3 At;
        public long Amount;
        public bool Last;
        public void Write(NetWriter w) { w.Vec3(At); w.VarInt(Amount); w.Bool(Last); }
        public void Read(NetReader r) { At = r.Vec3(); Amount = r.VarInt(); Last = r.Bool(); }
        public LwCoinMsg Copy() => (LwCoinMsg)MemberwiseClone();
    }

    /// <summary>lunch_wars.gd 4168 _c_toys(buf): the toy stream, 11 B a toy (unreliable ordered, its own stream).</summary>
    public sealed class LwToysMsg : INetMessage
    {
        public byte[] B = Array.Empty<byte>();
        public void Write(NetWriter w) => LwIo.Bytes(w, B);
        public void Read(NetReader r) => B = LwIo.Bytes(r);
    }

    /// <summary>lunch_wars.gd 6894 _c_hit(kind, id, at, amount, flags, by_pid, victim): a damage number / hit (unreliable;
    /// to the hitter, the victim and anyone within HIT_FX_R).</summary>
    public sealed class LwHitMsg : INetMessage
    {
        public int Kind, Id, Flags, By, Victim;
        public Vec3 At;
        public long Amount;
        public void Write(NetWriter w) { w.VarInt(Kind); w.VarInt(Id); w.Vec3(At); w.VarInt(Amount); w.VarInt(Flags); w.VarInt(By); w.VarInt(Victim); }
        public void Read(NetReader r) { Kind = (int)r.VarInt(); Id = (int)r.VarInt(); At = r.Vec3(); Amount = r.VarInt(); Flags = (int)r.VarInt(); By = (int)r.VarInt(); Victim = (int)r.VarInt(); }
        public LwHitMsg Copy() => (LwHitMsg)MemberwiseClone();
    }

    /// <summary>lunch_wars.gd 6907 _c_line(from, to, width, dur, kind): a ground telegraph line (unreliable, everyone).</summary>
    public sealed class LwLineMsg : INetMessage
    {
        public Vec3 From, To;
        public float Width, Dur;
        public string Kind = "";
        public void Write(NetWriter w) { w.Vec3(From); w.Vec3(To); w.Float(Width); w.Float(Dur); w.String(Kind); }
        public void Read(NetReader r) { From = r.Vec3(); To = r.Vec3(); Width = r.Float(); Dur = r.Float(); Kind = r.String(); }
        public LwLineMsg Copy() => (LwLineMsg)MemberwiseClone();
    }

    /// <summary>lunch_wars.gd 6946 _c_callout(word, an, ah, bn, bh, team, killer, victim): the KO banner (reliable, everyone).</summary>
    public sealed class LwCalloutMsg : INetMessage
    {
        public string Word = "", An = "", Bn = "";
        public int Ah, Bh, Team, Killer, Victim;
        public void Write(NetWriter w) { w.String(Word); w.String(An); w.VarInt(Ah); w.String(Bn); w.VarInt(Bh); w.VarInt(Team); w.VarInt(Killer); w.VarInt(Victim); }
        public void Read(NetReader r) { Word = r.String(); An = r.String(); Ah = (int)r.VarInt(); Bn = r.String(); Bh = (int)r.VarInt(); Team = (int)r.VarInt(); Killer = (int)r.VarInt(); Victim = (int)r.VarInt(); }
        public LwCalloutMsg Copy() => (LwCalloutMsg)MemberwiseClone();
    }

    static class LwIo
    {
        public static void Bytes(NetWriter w, byte[] b) { w.VarInt(b.Length); foreach (byte x in b) w.Byte(x); }
        public static byte[] Bytes(NetReader r) { int n = (int)r.VarInt(); var b = new byte[n]; for (int i = 0; i < n; i++) b[i] = r.Byte(); return b; }
    }

    public sealed partial class LunchWarsMode
    {
        public const int FastStream = 3, ToyStream = 4;   // (their own UnreliableOrdered streams: modes use 1 and 2)
        public const double ENEMY_LOUD = 1.3, MATE_SOFT = 0.8, HIT_FX_R = 40.0;
        readonly List<IDisposable> _netSubs = new List<IDisposable>();
        /// <summary>Server: what each remote peer was last sent (_fast_prev / _fast_n / _slow_sent) and _net_stat.</summary>
        public readonly LunchNetServer NetOut = new LunchNetServer();
        /// <summary>Client: the two channels rebuilt into R.Cs (_cl / _cl_fast / _cl_slow).</summary>
        public readonly LunchNetClient NetIn = new LunchNetClient();
        /// <summary>(labs) messages received on this peer: slow, fast.</summary>
        public int SlowIn, FastIn;
        /// <summary>(labs) what this peer received, keyed like the server's Relays ("shot:" + kind, "hit", "toys", ...).</summary>
        public readonly GdDict<string, long> ClRelays = new GdDict<string, long>();
        /// <summary>The client fx / HUD hook (lunch_ui.gd's ui.cast_fx / shot / zone / feed / show_ping / coin / hit / line /
        /// callout / open_shop): the kind and a copy of the message (LW-32..38 draw them). The host's own window gets the
        /// same calls locally (Godot's `if ui != null: ui.x(...)` before the broadcast).</summary>
        public event Action<string, object?>? ClientFx;
        /// <summary>Client: each streamed toy's HP % (the thin bars; lunch_wars.gd toy_hp).</summary>
        public readonly GdDict<int, int> ToyHp = new GdDict<int, int>();
        readonly GdDict<int, (Vec3 Pos, double T)> _toyLast = new GdDict<int, (Vec3, double)>();
        double _toyT;
        /// <summary>(labs) server: the actions and pings that came in (pid, kind, arg, act's answer) / (pid, ping's answer).</summary>
        public readonly List<(int Pid, int Kind, int Arg, string Why)> ActsIn = new List<(int, int, int, string)>();
        public readonly List<(int Pid, string Why)> PingsIn = new List<(int, string)>();

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.Lunch;
            n.Register<LwSlowMsg>(b);
            n.Register<LwFastMsg>((ushort)(b + 1));
            n.Register<LwShopMsg>((ushort)(b + 2));
            n.Register<LwCastMsg>((ushort)(b + 3));
            n.Register<LwSfxMsg>((ushort)(b + 4));
            n.Register<LwCueMsg>((ushort)(b + 5));
            n.Register<LwActMsg>((ushort)(b + 6));
            n.Register<LwShotMsg>((ushort)(b + 7));
            n.Register<LwZoneMsg>((ushort)(b + 8));
            n.Register<LwFeedMsg>((ushort)(b + 9));
            n.Register<LwPingAskMsg>((ushort)(b + 10));
            n.Register<LwPingMsg>((ushort)(b + 11));
            n.Register<LwCoinMsg>((ushort)(b + 12));
            n.Register<LwToysMsg>((ushort)(b + 13));
            n.Register<LwHitMsg>((ushort)(b + 14));
            n.Register<LwLineMsg>((ushort)(b + 15));
            n.Register<LwCalloutMsg>((ushort)(b + 16));
            // server: the two client-to-server ones
            _netSubs.Add(n.OnServer<LwActMsg>((pid, m) => { if (Game.IsServer && R != null) ActsIn.Add((pid, m.Kind, m.Arg, R.Act(pid, m.Kind, m.Arg))); }));
            _netSubs.Add(n.OnServer<LwPingAskMsg>((pid, m) => { if (Game.IsServer && R != null) PingsIn.Add((pid, R.Ping(pid, m.At))); }));
            // clients
            _netSubs.Add(n.OnClient<LwSlowMsg>(m => { if (Remote && NetIn.OnSlow(m.B)) { SlowIn++; Rebuilt(); } }));
            _netSubs.Add(n.OnClient<LwFastMsg>(m => { if (Remote && NetIn.OnFast(m.B)) { FastIn++; Rebuilt(); } }));
            _netSubs.Add(n.OnClient<LwShopMsg>(m => { if (Remote) Got("shop", null); }));
            _netSubs.Add(n.OnClient<LwCastMsg>(m => { if (Remote) Got("cast", m.Copy()); }));
            _netSubs.Add(n.OnClient<LwSfxMsg>(m => { if (Remote) { Got("sfx:" + m.Ev, null); PlaySfx(m.Ev, m.At, m.Size, m.Pitch, m.Team, m.By); } }));
            _netSubs.Add(n.OnClient<LwCueMsg>(m => { if (Remote) { Got("cue:" + m.Ev, null); if (!Game.Roster.Dedicated) SmuckoDome.Game.Audio.AudioSystem.Ui(m.Ev, m.Vol); } }));
            _netSubs.Add(n.OnClient<LwShotMsg>(m => { if (Remote) Got("shot:" + m.Kind, m.Copy()); }));
            _netSubs.Add(n.OnClient<LwZoneMsg>(m => { if (Remote) Got("zone:" + m.Kind, m.Copy()); }));
            _netSubs.Add(n.OnClient<LwFeedMsg>(m => { if (Remote) Got("feed:" + m.Kind, m.Copy()); }));
            _netSubs.Add(n.OnClient<LwPingMsg>(m => { if (Remote) Got("ping", m.Copy()); }));
            _netSubs.Add(n.OnClient<LwCoinMsg>(m => { if (Remote) Got(m.Last ? "coin:last" : "coin", m.Copy()); }));
            _netSubs.Add(n.OnClient<LwToysMsg>(m => { if (Remote) OnToys(m.B); }));
            _netSubs.Add(n.OnClient<LwHitMsg>(m => { if (Remote) Got("hit", m.Copy()); }));
            _netSubs.Add(n.OnClient<LwLineMsg>(m => { if (Remote) Got("line:" + m.Kind, m.Copy()); }));
            _netSubs.Add(n.OnClient<LwCalloutMsg>(m => { if (Remote) Got("callout", m.Copy()); }));
        }

        /// <summary>A remote client (the host's own messages are local calls, never these).</summary>
        bool Remote => !Game.IsServer;

        /// <summary>The SNACK SHACK (LW-36's model; the panel draws it): the shop relay opens it on your window.</summary>
        public readonly LunchShopModel Shop = new LunchShopModel();
        /// <summary>The kill feed's rows (LW-37's model; the panel draws them). Every feed relay adds one, on every window.</summary>
        public readonly LunchFeedModel FeedRows = new LunchFeedModel();

        void FeedRow(object? rec)
        {
            if (rec is LwFeedMsg f)
                FeedRows.Add(f.Kind, f.An, f.Ah, f.Bn, f.Bh, f.Team, UnityEngine.Time.realtimeSinceStartupAsDouble);
        }

        /// <summary>Buy item `key` / sell your slot k (lunch_ui.gd _shop_click, the slots' right click): _s_act 4 / 5.</summary>
        public string ShopBuy(string key) { var (k, a) = LunchShopModel.Buy(key); return RequestAct(k, a); }
        public string ShopSell(int slot) { var (k, a) = LunchShopModel.Sell(slot); return RequestAct(k, a); }

        void Got(string kind, object? copy)
        {
            if (kind == "shop")
                Shop.Open = true;   // (lunch_ui.gd open_shop)
            else if (kind.StartsWith("feed:"))
                FeedRow(copy);
            ClRelays[kind] = ClRelays.Get(kind, 0L) + 1;
            ClientFx?.Invoke(kind, copy);
        }

        /// <summary>The host's own window: the same hook, no message (Godot: `if ui != null: ui.x(...)`).</summary>
        void Local(string kind, object? rec)
        {
            if (Game.Roster.Dedicated)
                return;
            if (kind == "shop")
                Shop.Open = true;
            else if (kind.StartsWith("feed:"))
                FeedRow(rec);
            ClientFx?.Invoke(kind, rec);
        }

        /// <summary>Server: to every remote peer (lunch_wars.gd 2672-2676 _bcast_mode).</summary>
        void Bcast<T>(T msg, Delivery d, int stream = 0) where T : INetMessage => Game.Net.ToSome(pid => pid != 1, msg, d, stream);

        void Rebuilt()
        {
            if (NetIn.Cs != null)
                R.Cs = NetIn.Cs;   // (_cl_rebuild: _cs = d; the LEDs and the HUD read it as on the host)
        }

        /// <summary>lunch_wars.gd 2462-2470 _c_sfx_t: an enemy's sound louder for you, a teammate's softer, your own full.</summary>
        void PlaySfx(string ev, Vec3 at, double size, double pitch, int team, int by)
        {
            if (Game.Roster.Dedicated)
                return;
            int me = Game.Net.MyId;
            if (team >= 0 && by != me)
            {
                int mt = ClTeam(me);
                if (mt >= 0)
                    size *= mt != team ? ENEMY_LOUD : MATE_SOFT;
            }
            SmuckoDome.Game.Audio.AudioSystem.At(ev, at, size, pitch);
        }

        /// <summary>lunch_wars.gd _cl_team: a kid's team as this peer sees it (the client state's kids; else the rules').</summary>
        int ClTeam(int pid) => R.Cs != null && R.Cs.Kids.TryGetValue(pid, out var k) ? k.T : R.Teams.Get(pid, -1);

        // ------------------------------------------------------------------ the requests (lunch_ui.gd keys -> _s_act / _s_ping)

        /// <summary>A kid's action key (the host calls act() directly, lunch_wars.gd 2570-2575). "" = sent / done.</summary>
        public string RequestAct(int kind, int arg)
        {
            if (Game.IsServer)
                return R.Act(Game.Net.MyId, kind, arg);
            Game.Net.ToServer(new LwActMsg { Kind = kind, Arg = arg }, Delivery.Reliable);
            return "";
        }

        /// <summary>A ping on the ground (G / middle click; lunch_wars.gd 2713-2720).</summary>
        public string RequestPing(Vec3 at)
        {
            if (Game.IsServer)
                return R.Ping(Game.Net.MyId, at);
            Game.Net.ToServer(new LwPingAskMsg { At = at }, Delivery.Reliable);
            return "";
        }

        // ------------------------------------------------------------------ the client state (P4-LW-27)

        /// <summary>lunch_wars.gd 4375-4402 _net_send: every 0.25 s (R.CsDue), the slow channel to each remote peer whose copy
        /// is stale and a fast one to each (keyframes every 8th). The host (pid 1) reads R.Cs directly.</summary>
        void NetSend()
        {
            if (R.Cs == null)
                return;
            var aud = new List<int>();
            foreach (int pid in Game.Net.Audience)
                if (pid != 1)
                    aud.Add(pid);
            var players = new List<int>();
            foreach (var p in R.E.Players())
                players.Add(p.PeerId);
            foreach (var (pid, slow, fast) in NetOut.Send(R.Cs, aud, players, R.MeRecord))
            {
                if (slow != null)
                    Game.Net.ToPeer(pid, new LwSlowMsg { B = slow }, Delivery.Reliable);
                Game.Net.ToPeer(pid, new LwFastMsg { B = fast }, Delivery.UnreliableOrdered, FastStream);
            }
        }

        // ------------------------------------------------------------------ the toy stream (lunch_wars.gd 4124-4190)

        /// <summary>(labs) toy records sent / chunks sent (server), records applied (client).</summary>
        public long ToysSent, ToyChunks, ToysApplied;

        /// <summary>lunch_wars.gd 4118-4121 + 4132-4163 _send_toys: every TOY_NET_DT, every toy to every remote peer.</summary>
        void ToyTick(double dt)
        {
            _toyT -= dt;
            if (_toyT > 0.0)
                return;
            _toyT = LunchNet.TOY_NET_DT;
            bool any = false;
            foreach (int pid in Game.Net.Audience)
                if (pid != 1)
                    any = true;
            if (!any)
                return;
            var recs = new List<(int, Vec3, Quat, double, double)>();
            foreach (var kv in R.Toys)
            {
                var b = kv.Value.B;
                if (b == null || !b.Valid || !Game.Entities.TryGetValue(kv.Key, out var e) || e == null)
                    continue;
                recs.Add((kv.Key, e.Position, e.Rotation, kv.Value.Hp, kv.Value.Max));
            }
            foreach (var chunk in LunchNet.PackToys(recs))
            {
                Bcast(new LwToysMsg { B = chunk }, Delivery.UnreliableOrdered, ToyStream);
                ToyChunks++;
                ToysSent += chunk.Length / LunchNet.TOY_REC;
            }
        }

        /// <summary>lunch_wars.gd 4166-4190 _c_toys: each toy's target (with a little lead from its last two records), its
        /// HP for the bars; stale entries dropped.</summary>
        void OnToys(byte[] buf)
        {
            Got("toys", null);
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            foreach (var (eid, pos, yaw, hp) in LunchNet.ReadToys(buf))
            {
                if (!Game.Entities.TryGetValue(eid, out var e) || e == null || !e.Valid || !(e is IPuppet pu))
                    continue;
                var lead = pos;
                if (_toyLast.TryGetValue(eid, out var last) && now - last.T > 0.02 && now - last.T < 0.4)
                {
                    var v = (pos - last.Pos) / (float)(now - last.T);
                    if (v.Length() > 8f)
                        v = Vec3.Normalize(v) * 8f;
                    lead = pos + v * (float)(LunchNet.TOY_NET_DT * 0.6);
                }
                _toyLast[eid] = (pos, now);
                pu.TgtPos = lead;
                pu.TgtRot = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yaw);
                pu.NetFlags = 100;
                ToyHp[eid] = hp;
                ToysApplied++;
            }
            if (_toyLast.Count > 600)
                foreach (var k in _toyLast.Keys())
                    if (now - _toyLast[k].T > 2.0)
                    {
                        _toyLast.Remove(k);
                        ToyHp.Remove(k);
                    }
        }

        /// <summary>lunch_wars.gd toy_hp_pct: a toy's HP % (the host reads its own toys; clients the stream).</summary>
        public int ToyHpPct(int eid)
        {
            if (R.Toys.TryGetValue(eid, out var t))
                return (int)Math.Ceiling(100.0 * t.Hp / Math.Max(1.0, t.Max));
            return ToyHp.Get(eid, 100);
        }

        void OnDestroy()
        {
            foreach (var s in _netSubs) s.Dispose();
            _netSubs.Clear();
        }
    }
}

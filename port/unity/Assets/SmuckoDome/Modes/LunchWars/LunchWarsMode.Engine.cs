using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>P4-LW-30: the mode is the rules' ILunchEngine (game.spawn / despawn / fx / inputs / players_by_peer /
    /// entities, Net.players / is_bot / lab / my_id, the world buttons, the shop, the relays). The relays the rules make
    /// (shots, zones, lines, hits, the feed, callouts, coins, cues, pings, casts) are counted here for the labs and go to
    /// the clients as sounds / fx where a generic call exists; their own messages and the client presentation are LW-31 /
    /// LW-32..39 (PC-ok).</summary>
    public sealed partial class LunchWarsMode : ILunchEngine
    {
        /// <summary>Labs: how many of each relay the rules made ("shot:block", "hit", "feed:ko", "cast", "ping", "shop"...).</summary>
        public readonly GdDict<string, long> Relays = new GdDict<string, long>();
        /// <summary>Labs: [to, kind, by] of every ping sent to a person's HUD.</summary>
        public readonly List<(int To, int Kind, int By)> PingsShown = new List<(int, int, int)>();

        void Count(string k) => Relays[k] = Relays.Get(k, 0L) + 1;

        // ---- Net
        int ILunchEngine.NetPlayerCount => Game.Roster.Players.Count;
        bool ILunchEngine.NetHas(int pid) => Game.Roster.Players.ContainsKey(pid);
        /// <summary>net.gd is_bot: a --bot test client (the roster entry's Bot flag; Roster.IsBot means "not a peer").</summary>
        bool ILunchEngine.IsBot(int pid) => Game.Roster.Players.TryGetValue(pid, out var e) && e.Bot;
        string ILunchEngine.Lab => Lab;
        bool ILunchEngine.LwFull => Environment.GetEnvironmentVariable("LW_FULL") != null;
        int ILunchEngine.MyId => Game.Net.MyId;
        /// <summary>bots.gd on(): the pre-match BOTS row ("on" / "off"), else the yard's BOTS box (and lab bots_off*).</summary>
        bool ILunchEngine.BotsOn()
        {
            var sv = Setting("bots");
            if (sv is bool bb)
                return bb;
            var v = sv as string;
            if (v == "on" || v == "off")
                return v == "on";
            if (Lab.StartsWith("bots_off", StringComparison.Ordinal))
                return false;
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }
        string ILunchEngine.BasePnameOf(int pid) => PNameOf(pid);

        // ---- game
        ILunchBody? ILunchEngine.PlayerByPeer(int pid) =>
            Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid ? Body(p) : null;

        int ILunchEngine.BodyTeam(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid ? p.Team : -1;

        int ILunchEngine.Spawn(string kind, Vec3 pos, GdDict<string, object?> data)
        {
            var d = (GdDict<string, object?>)Norm(data)!;
            var e = Game.Spawn(kind, pos, 0f, new SpawnData { Values = d });
            if (e is IPlayer ip)
                ip.Team = (int)GdVar.Int(d.TryGetValue("team", out var tv) ? tv : -1L);
            return e.Eid;
        }

        void ILunchEngine.Despawn(int eid) => Game.Despawn(eid);
        Vec3? ILunchEngine.EntityPos(int eid) => Game.Entities.TryGetValue(eid, out var e) && e.Valid ? e.Position : (Vec3?)null;
        void ILunchEngine.EraseInput(int pid) => Game.Inputs.Remove(pid);
        void ILunchEngine.Fx(string kind, Vec3 pos, double size) => Game.Fx(kind, pos, size);

        // ---- buttons / the shop
        void ILunchEngine.Flash(int pid, string mode, string bid, string text) => WorldBtns.Flash(pid, mode, bid, text);
        void ILunchEngine.ShopLocal() { Count("shop"); Local("shop", null); }   // (the SNACK SHACK panel: lunch_ui.gd, LW-36)

        void ILunchEngine.ShopRpc(int pid)
        {
            Count("shop");
            Game.Net.ToPeer(pid, new LwShopMsg(), Delivery.Reliable);   // (lunch_wars.gd 718 rpc_id(pid, "_c_shop"))
        }

        // ---- the world
        IReadOnlyList<ILunchBody> ILunchEngine.Players()
        {
            var o = new List<ILunchBody>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value != null && kv.Value.Valid)
                    o.Add(Body(kv.Value));
            return o;
        }

        ILunchBody? ILunchEngine.Entity(int eid) => Game.Entities.TryGetValue(eid, out var e) && e.Valid ? Body(e) : null;

        void ILunchEngine.SetState(int eid, int state)
        {
            if (Game.Entities.TryGetValue(eid, out var e) && e is PropBody pb)
                pb.State = state;
        }

        void ILunchEngine.Loosen(int eid)
        {
            if (!Game.Entities.TryGetValue(eid, out var e))
                return;
            e.Freeze = false;
            e.Meta.Remove("nograb");
        }

        int ILunchEngine.Grabbers(int eid) =>
            Game.Entities.TryGetValue(eid, out var e) && e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;

        void ILunchEngine.Release(ILunchBody p)
        {
            if (p is LwBody b && b.N is IPlayer ip)
                ip.Release();
        }

        void ILunchEngine.Respawn(ILunchBody p, Vec3 at)
        {
            if (p is LwBody b && b.N is IPlayer ip)
                Respawn(ip, at);
        }

        void ILunchEngine.ResetProp(int eid, Vec3 pos)
        {
            if (Game.Entities.TryGetValue(eid, out var e) && e is IProp pr)
                ResetProp(pr, pos);
        }

        void ILunchEngine.Announce(string text, bool big) => Game.Announce(text, big);
        int ILunchEngine.SpawnPiece(int t, int i, Vec3 pos, Vec3 size, bool door) => SpawnPiece(t, i, pos, size, door);
        int ILunchEngine.SpawnLunch(int t, Vec3 pos) => SpawnLunch(t, pos);
        int ILunchEngine.SpawnTower(int t, int i, string kind, Vec3 pos) => SpawnTower(t, i, kind, pos);
        int ILunchEngine.SpawnToy(int t, int look, LunchUnit u, Vec3 pos, LunchToyExtra extra, int owner) => SpawnToy(t, look, u, pos, extra, owner);
        int ILunchEngine.SpawnFortPanel(int t, Vec3 pos, double yaw) => SpawnFortPanel(t, pos, yaw);
        int ILunchEngine.SpawnCampToy(int ci, LunchUnit u, Vec3 pos) => SpawnCampToy(ci, u, pos);

        // ---- the relays
        /// <summary>lunch_wars.gd 2453-2459 sfx: the host plays it (unless dedicated), every remote peer gets LwSfxMsg.</summary>
        void ILunchEngine.Sfx(string ev, Vec3 at, double size, double pitch, int team, int byPid)
        {
            Count("sfx:" + ev);
            PlaySfx(ev, at, size, pitch, team, byPid);
            Bcast(new LwSfxMsg { Ev = ev, At = at, Size = (float)size, Pitch = (float)pitch, Team = team, By = byPid }, Delivery.Unreliable);
        }

        /// <summary>lunch_wars.gd 2485-2496 team_cue: a flat cue for team t's peers (the host plays its own).</summary>
        void ILunchEngine.TeamCue(int t, string ev, double vol)
        {
            Count("cue:" + ev);
            foreach (int pid in Game.Net.Audience)
                if (R.Teams.Get(pid, -1) == t)
                    Cue(pid, ev, vol);
        }

        /// <summary>lunch_wars.gd 2500-2506 cue_to: a flat cue for one kid.</summary>
        void ILunchEngine.CueTo(int pid, string ev, double vol)
        {
            Count("cue:" + ev);
            Cue(pid, ev, vol);
        }

        void Cue(int pid, string ev, double vol)
        {
            if (pid == 1)
            {
                if (!Game.Roster.Dedicated)
                    SmuckoDome.Game.Audio.AudioSystem.Ui(ev, vol);
            }
            else if (pid > 1)
                Game.Net.ToPeer(pid, new LwCueMsg { Ev = ev, Vol = (float)vol }, Delivery.Unreliable);
        }

        /// <summary>lunch_wars.gd 2653-2658 coin_fx: the coins pop for the kid who earned them.</summary>
        void ILunchEngine.CoinFx(int pid, Vec3 at, long amount, bool lastHit)
        {
            Count(lastHit ? "coin:last" : "coin");
            var m = new LwCoinMsg { At = at, Amount = amount, Last = lastHit };
            if (pid == Game.Net.MyId)
                Local(lastHit ? "coin:last" : "coin", m);
            else if (pid > 1 && Game.Roster.Players.Has(pid))
                Game.Net.ToPeer(pid, m, Delivery.Unreliable);
        }

        /// <summary>lunch_wars.gd 2641-2650 shot_fx / zone_fx, 6900-6903 line_fx: everyone (the host locally).</summary>
        void ILunchEngine.ShotFx(Vec3 from, Vec3 to, double dur, string kind)
        {
            Count("shot:" + kind);
            var m = new LwShotMsg { From = from, To = to, Dur = (float)dur, Kind = kind };
            Local("shot:" + kind, m);
            Bcast(m, Delivery.Unreliable);
        }

        void ILunchEngine.ZoneFx(Vec3 pos, double r, double dur, string kind)
        {
            Count("zone:" + kind);
            var m = new LwZoneMsg { Pos = pos, R = (float)r, Dur = (float)dur, Kind = kind };
            Local("zone:" + kind, m);
            Bcast(m, Delivery.Unreliable);
        }

        void ILunchEngine.LineFx(Vec3 from, Vec3 to, double width, double dur, string kind)
        {
            Count("line:" + kind);
            var m = new LwLineMsg { From = from, To = to, Width = (float)width, Dur = (float)dur, Kind = kind };
            Local("line:" + kind, m);
            Bcast(m, Delivery.Unreliable);
        }

        /// <summary>lunch_wars.gd 6877-6890 hit_fx: the hitter, the victim and anyone within HIT_FX_R of it.</summary>
        void ILunchEngine.HitFx(int kind, int id, Vec3 at, long amount, int flags, int byPid, int victim)
        {
            Count("hit");
            var m = new LwHitMsg { Kind = kind, Id = id, At = at, Amount = amount, Flags = flags, By = byPid, Victim = victim };
            Local("hit", m);
            Game.Net.ToSome(pid =>
            {
                if (pid == 1)
                    return false;
                if (pid == byPid || pid == victim)
                    return true;
                return Game.PlayersByPeer.TryGetValue(pid, out var q) && q != null && q.Valid
                    && (q.Position.X - at.X) * (q.Position.X - at.X) + (q.Position.Z - at.Z) * (q.Position.Z - at.Z) < HIT_FX_R * HIT_FX_R;
            }, m, Delivery.Unreliable);
        }

        /// <summary>lunch_wars.gd 2683-2690 feed: the kill feed, everyone (reliable).</summary>
        void ILunchEngine.Feed(string kind, string an, int ah, string bn, int bh, int team)
        {
            Count("feed:" + kind);
            var m = new LwFeedMsg { Kind = kind, An = an, Ah = ah, Bn = bn, Bh = bh, Team = team };
            Local("feed:" + kind, m);
            Bcast(m, Delivery.Reliable);
        }

        /// <summary>lunch_wars.gd 6938-6942 callout: the KO banner, everyone (reliable).</summary>
        void ILunchEngine.Callout(string word, string an, int ah, string bn, int bh, int team, int killer, int victim)
        {
            Count("callout");
            var m = new LwCalloutMsg { Word = word, An = an, Ah = ah, Bn = bn, Bh = bh, Team = team, Killer = killer, Victim = victim };
            Local("callout", m);
            Bcast(m, Delivery.Reliable);
        }

        /// <summary>lunch_wars.gd 2416-2425 on_cast's flash: a ring in the hero's colour at the caster's feet, everyone.</summary>
        void ILunchEngine.OnCast(int pid, int slot)
        {
            Count("cast");
            int h = R.HeroOfPid(pid);
            if (h < 0 || h >= LunchHeroes.HEROES.Length || !Game.PlayersByPeer.TryGetValue(pid, out var p) || p == null || !p.Valid)
                return;
            var m = new LwCastMsg { Pid = pid, Slot = slot, At = p.Position, C = LunchHeroes.HEROES[h].C };
            Local("cast", m);
            Bcast(m, Delivery.Unreliable);
            CastSounds(pid, slot, LunchHeroes.HEROES[h], p.Position);   // (LW-39, lunch_wars.gd 2426-2432)
        }

        // ---- inputs (game.inputs)
        long ILunchEngine.InputButtons(int pid) => Game.Inputs.TryGetValue(pid, out var i) ? (long)i.Held : 0L;
        Vec3? ILunchEngine.InputAim(int pid) => Game.Inputs.TryGetValue(pid, out var i) ? i.Aim : (Vec3?)null;

        Vec3? ILunchEngine.InputOrigin(int pid) =>
            Game.Inputs.TryGetValue(pid, out var i) && GdVec.IsFinite(i.CamOrigin) ? i.CamOrigin : (Vec3?)null;

        void ILunchEngine.SetInputAim(int pid, Vec3 aim)
        {
            var f = Game.Inputs.TryGetValue(pid, out var i) ? i : InputFrame.Of(Vec2.Zero, Buttons.None);
            f.Aim = aim;
            Game.Inputs[pid] = f;
        }

        /// <summary>lunch_wars.gd bots: game.inputs[pid] = {m, r, a, b} (no camera origin).</summary>
        void ILunchEngine.SetInputs(int pid, Vec2 m, Vec2 r, Vec3 a, long b)
        {
            var f = InputFrame.Of(m, (Buttons)b);
            f.Raw = r;
            f.Aim = a;
            Game.Inputs[pid] = f;
        }

        Vec3 ILunchEngine.ButtonPos(string key) => WorldBtns.PosOf(key);
        Vec3 ILunchEngine.ButtonSpot(string key, double back) => WorldBtns.SpotFor(key, back);
        string ILunchEngine.ButtonPress(int pid, string tid, string bid) => WorldBtns.Press(pid, tid, bid);

        void ILunchEngine.ShowPingLocal(int kind, Vec3 at, int byPid)
        {
            Count("ping");
            PingsShown.Add((Game.Net.MyId, kind, byPid));
            Local("ping", new LwPingMsg { K = kind, At = at, Pid = byPid });
        }

        /// <summary>lunch_wars.gd 2767 rpc_id(q.peer_id, "_c_ping", k, at, pid) (Core picks who: people on the team).</summary>
        void ILunchEngine.PingRpc(int to, int kind, Vec3 at, int byPid)
        {
            Count("ping");
            PingsShown.Add((to, kind, byPid));
            Game.Net.ToPeer(to, new LwPingMsg { K = kind, At = at, Pid = byPid }, Delivery.Reliable);
        }

        // ---- the toys' steering
        Vec3 ILunchEngine.EntityForward(int eid) => Game.Entities.TryGetValue(eid, out var e) ? Forward(e) : new Vec3(0, 0, -1);

        void ILunchEngine.SetYawRate(int eid, double rate)
        {
            if (!Game.Entities.TryGetValue(eid, out var e))
                return;
            var av = e.AngularVelocity;
            av.Y = (float)rate;
            e.AngularVelocity = av;
        }
    }
}

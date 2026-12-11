using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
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
        void ILunchEngine.ShopLocal() => Count("shop");   // (the SNACK SHACK panel: lunch_ui.gd, LW-36)
        void ILunchEngine.ShopRpc(int pid) => Count("shop");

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
        void ILunchEngine.Sfx(string ev, Vec3 at, double size, double pitch, int team, int byPid)
        {
            Count("sfx:" + ev);
            Game.Sfx(ev, at, size, pitch);
        }

        void ILunchEngine.TeamCue(int t, string ev, double vol)
        {
            Count("cue:" + ev);
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Key > 0 && kv.Value != null && R.Teams.Get(kv.Key, -1) == t)
                    Game.Sfx(ev, kv.Value.Position, vol, 1.0, kv.Key);
        }

        void ILunchEngine.CueTo(int pid, string ev, double vol)
        {
            Count("cue:" + ev);
            if (pid > 0 && Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null)
                Game.Sfx(ev, p.Position, vol, 1.0, pid);
        }

        void ILunchEngine.CoinFx(int pid, Vec3 at, long amount, bool lastHit) => Count(lastHit ? "coin:last" : "coin");
        void ILunchEngine.ShotFx(Vec3 from, Vec3 to, double dur, string kind) => Count("shot:" + kind);
        void ILunchEngine.ZoneFx(Vec3 pos, double r, double dur, string kind) => Count("zone:" + kind);
        void ILunchEngine.LineFx(Vec3 from, Vec3 to, double width, double dur, string kind) => Count("line:" + kind);
        void ILunchEngine.HitFx(int kind, int id, Vec3 at, long amount, int flags, int byPid, int victim) => Count("hit");
        void ILunchEngine.Feed(string kind, string an, int ah, string bn, int bh, int team) => Count("feed:" + kind);
        void ILunchEngine.Callout(string word, string an, int ah, string bn, int bh, int team, int killer, int victim) => Count("callout");
        void ILunchEngine.OnCast(int pid, int slot) => Count("cast");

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
        }

        void ILunchEngine.PingRpc(int to, int kind, Vec3 at, int byPid)
        {
            Count("ping");
            PingsShown.Add((to, kind, byPid));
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

using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using R = SmuckoDome.Core.Modes.BigRick.RickRules;
using CoreRig = SmuckoDome.Core.Modes.BigRick.RickRig;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.BigRick
{
    /// <summary>
    /// games/big_rick/game.gd's client half as far as card P4-BR-16 needs it: the rpcs land here (the host's own copy
    /// too): the status (_cl), the ground marks (_cdec, aged locally), the sounds and Rick's lines (counted per event: the
    /// sound bank and the game folder's .ogg are BR-17), _c_clear / _c_jiggle / _c_hop / _c_shake (the trauma is kept as a
    /// value: TODO-L2 on the rig); a client's Rick follows the rent prop (_follow_rick: position, yaw, pose | restart);
    /// prompt_for, button_lit, led_text (BR-16 / 17). The view (BR-17 / 18): the marks and stars (<see cref="BrDecals"/>),
    /// the client fx (Zzz, the shake's decay, the eaten player hidden), the pump handles' stroke, the boss bar
    /// (<see cref="BossBar"/>). The host's view ticks with its server tick; a client's every frame.
    /// </summary>
    public sealed partial class BigRickMode
    {
        public BrStatusMsg? Cl;
        public readonly List<(BrDecalMsg D, double Age)> CDec = new List<(BrDecalMsg, double)>();
        public readonly GdDict<string, int> SndN = new GdDict<string, int>();
        public readonly GdDict<string, int> SfxN = new GdDict<string, int>();
        public readonly GdDict<string, int> FxN = new GdDict<string, int>();
        public int StatusGot, DecalsGot;
        public double Trauma, ClT;
        public BrDecals? Decals;
        public BossBar? Bar;
        /// <summary>(the Zzz over him once he's out: ages; TODO-L2 3D text)</summary>
        public readonly List<double> Zs = new List<double>();
        public int ZzzN, HiddenPid;
        double _zzzT;
        readonly double[] _bob = { 0.0, 0.0 };
        readonly List<IDisposable> _subs = new List<IDisposable>();

        void NetSetup()
        {
            var n = Game.Net;
            ushort b = MessageIds.BigRick;
            n.Register<BrStatusMsg>((ushort)(b + 1));
            n.Register<BrDecalMsg>((ushort)(b + 2));
            n.Register<BrSoundMsg>((ushort)(b + 3));
            n.Register<BrSfxMsg>((ushort)(b + 4));
            n.Register<BrFxMsg>((ushort)(b + 5));
            _subs.Add(n.OnClient<BrStatusMsg>(OnClientMsg));
            _subs.Add(n.OnClient<BrDecalMsg>(OnClientMsg));
            _subs.Add(n.OnClient<BrSoundMsg>(OnClientMsg));
            _subs.Add(n.OnClient<BrSfxMsg>(OnClientMsg));
            _subs.Add(n.OnClient<BrFxMsg>(OnClientMsg));
        }

        void OnClientMsg(INetMessage m)
        {
            switch (m)
            {
                case BrStatusMsg st:
                    Cl = st;
                    StatusGot++;
                    if (!Game.Roster.Dedicated)
                        (Bar ??= new BossBar()).Feed(st, Game.Net.MyId);
                    break;
                case BrDecalMsg d:
                    CDec.Add((d, 0.0));
                    DecalsGot++;
                    break;
                case BrSoundMsg s:
                    SndN[s.Ev] = SndN.Get(s.Ev, 0) + 1;
                    SmuckoDome.Game.Audio.AudioSystem.At(s.Ev, s.P, s.Size, s.Pitch);
                    break;
                case BrSfxMsg x:
                    SfxN[x.Name != "" ? x.Name : x.Fallback] = SfxN.Get(x.Name != "" ? x.Name : x.Fallback, 0) + 1;
                    // (game.gd _c_sfx: Rick's own line from games/big_rick/, else the stock fallback event)
                    if (x.Name == "" || !SmuckoDome.Game.Audio.AudioSystem.AtNamed("games/big_rick", x.Name, x.P, 1.0, x.Pitch))
                        SmuckoDome.Game.Audio.AudioSystem.At(x.Fallback, x.P, 1.0, x.FbPitch);
                    break;
                case BrFxMsg f:
                    FxN[f.Method] = FxN.Get(f.Method, 0) + 1;
                    switch (f.Method)
                    {
                        case "_c_clear": CDec.Clear(); break;
                        case "_c_jiggle": Rick.KickJiggle(f.F); break;
                        case "_c_hop": Rick.Hop = f.F; break;
                        case "_c_shake": Trauma = Math.Max(Trauma, f.F); break;   // (TODO-L2: the distance falloff on the camera rig)
                    }
                    break;
            }
        }

        /// <summary>game.gd:1580-1598 _process: a client's Rick follows the rent prop; then (every drawing peer) the view.</summary>
        public override void ClientFrame(double dt)
        {
            if (Game.IsServer)
            {
                if (HostFrames)
                    ViewProcess(dt);
                return;
            }
            FollowRick();
            Rick.Step(dt);
            ViewProcess(dt);
        }

        /// <summary>(ticks run by hand: the host's view goes with its server tick, as Godot's _process at --fixed-fps; else in ClientFrame)</summary>
        void HostViewTick(double dt)
        {
            if (!Game.Roster.Dedicated && !HostFrames)
                ViewProcess(dt);
        }

        void ViewProcess(double dt)
        {
            if (Game.Roster.Dedicated)
                return;
            ClT += dt;
            for (int i = 0; i < CDec.Count; i++)
                CDec[i] = (CDec[i].D, CDec[i].Age + dt);
            CDec.RemoveAll(d => d.Age >= d.D.T);
            Decals ??= new BrDecals(transform);
            Decals.Draw(CDec, ClT);
            Decals.DrawStars(Cl?.Dn ?? new List<int>(), pid => Game.PlayersByPeer.TryGetValue(pid, out var p) && p.Valid ? ((EntityBase)p).DrawnPosition : (Vec3?)null, ClT);
            ClientFx(dt);
            var pu = Cl?.Pu ?? new[] { false, false };
            for (int i = 0; i < Handles.Count; i++)
            {
                bool on = i < pu.Length && pu[i];
                _bob[i] = on ? (_bob[i] + dt * 2.2) % 1.0 : Math.Max(0.0, _bob[i] - dt * 2.0);
                var lp = Handles[i].localPosition;
                Handles[i].localPosition = new UnityEngine.Vector3(lp.x, (float)(R.Kegs[i].Y + 1.65 - 0.24 * Math.Sin(_bob[i] * Math.PI)), lp.z);
            }
            Bar?.Tick(dt);
        }

        /// <summary>game.gd:1600-1640 _client_fx: the Zzz once he's out, the shake's decay, whoever is in his mouth hidden
        /// (the beer shader on the hoses' water is TODO-L2).</summary>
        void ClientFx(double dt)
        {
            if (Cl != null && Cl.Won)
            {
                _zzzT -= dt;
                if (_zzzT <= 0.0)
                {
                    _zzzT = 0.8;
                    Zs.Add(0.0);
                    ZzzN++;
                }
            }
            for (int i = 0; i < Zs.Count; i++)
                Zs[i] += dt;
            Zs.RemoveAll(z => z > 3.0);
            if (Trauma > 0.001)
                Trauma = Math.Max(0.0, Trauma - dt * 2.5);
            int eat = Cl?.Eat ?? 0;
            if (eat != HiddenPid)
            {
                SetLooks(HiddenPid, true);
                HiddenPid = eat;
            }
            if (eat != 0)
                SetLooks(eat, false);
        }

        void SetLooks(int pid, bool on)
        {
            if (pid == 0 || !Game.PlayersByPeer.TryGetValue(pid, out var p) || !(p is PlayerBody pb) || !pb.Valid)
                return;
            for (int c = 0; c < pb.transform.childCount; c++)
            {
                var ch = pb.transform.GetChild(c);
                if (SmuckoDome.Game.Entities.Looks.IsBodyLook(ch))
                    ch.gameObject.SetActive(on);
            }
        }

        /// <summary>game.gd:3140-3154 led_text: each keg's pressure LED.</summary>
        public override SmuckoDome.Game.WorldButtons.LedText? LedTextFor(string lid)
        {
            if (!lid.StartsWith("psi", StringComparison.Ordinal))
                return null;
            int i = int.Parse(lid.Substring(3));
            if (Cl == null || !Cl.Kg)
                return new SmuckoDome.Game.WorldButtons.LedText { Text = "OFF", Color = new Rgba(0.45f, 0.45f, 0.45f) };
            double v = i < Cl.Pr.Length ? Cl.Pr[i] : 0.0;
            if (v >= 0.95)
                return new SmuckoDome.Game.WorldButtons.LedText { Text = "FULL", Color = new Rgba(0.4f, 1.0f, 0.35f) };
            if (v > 0.02)
                return new SmuckoDome.Game.WorldButtons.LedText { Text = GdFormat.F("PSI %d", (long)Math.Round(v * 100.0)), Color = new Rgba(1.0f, 0.8f, 0.25f) };
            return new SmuckoDome.Game.WorldButtons.LedText { Text = "PUMP", Color = ClT % 1.0 < 0.6 ? new Rgba(1.0f, 0.45f, 0.2f) : new Rgba(0.5f, 0.25f, 0.1f) };
        }

        void OnGUI()
        {
            if (Bar != null && !Game.Roster.Dedicated)
                Bar.Draw();
        }

        /// <summary>game.gd:1671-1676 _follow_rick.</summary>
        void FollowRick()
        {
            if ((Rick.Follow == null || !Rick.Follow.Valid) && Cl != null && Cl.Rent != 0 && Game.Entities.TryGetValue(Cl.Rent, out var e) && e is EntityBase eb)
                Rick.Follow = eb;
            if (Rick.Follow is PropBody pr && pr.Valid)
                Rick.FollowState(pr.State);
        }

        public override bool ButtonLit(string bid) => !bid.StartsWith("pump", StringComparison.Ordinal) || (Cl?.Kg ?? false);

        bool HeldFood(IPlayer p)
        {
            if ((p.NetFlags & 1) == 0)
                return false;
            if (!Game.Entities.TryGetValue(p.NetFlags >> 8, out var c) || !(c is PropBody pr) || !pr.Valid)
                return false;
            foreach (var f in R.Food.Values())
                if (f.Name == pr.PName) return true;
            return false;
        }

        PropBody? CakeNode()
        {
            foreach (var e in Game.Entities.Values())
                if (e is PropBody pr && pr.Valid && pr.PName == "Birthday Cake") return pr;
            return null;
        }

        /// <summary>game.gd:1850-1893 prompt_for.</summary>
        public override string PromptFor(IPlayer p)
        {
            var cl = Cl;
            if (cl == null)
                return "";
            int me = p.PeerId;
            if (cl.Held == me)
                return "={jump} MASH!";
            if (cl.Eat == me)
                return "=MMMPH!";
            if (cl.Dn.Contains(me))
                return "={jump} MASH!";
            int hi = Array.IndexOf(cl.Hb, me);
            if (hi >= 0)
                return cl.Pr[hi] < 0.5 ? "{slap} spray    {use} put down" : "{slap} FULL BLAST    {use} put down";
            bool holding = (p.NetFlags & 1) != 0;
            if (cl.Kg && !holding)
                for (int i = 0; i < R.Kegs.Length; i++)
                    if (cl.Hb[i] == 0 && Vec3.Distance(p.Position, R.HoseHome(i)) < 2.3f)
                        return "{grab} take hose";
            if (cl.St == "tipped" && !holding && Vec3.Distance(p.Position + Vec3.UnitY * 0.5f, CoreRig.Mouth(Rick.Position, (float)Rick.Yaw, Rick.Pose)) < 3.2f)
                return "{slap} SLAP HIM";
            foreach (int pid in cl.Dn)
                if (pid != me && Game.PlayersByPeer.TryGetValue(pid, out var q) && q.Valid && Vec3.Distance(q.Position, p.Position) < 2.2f)
                    return "{slap} wake " + q.PName;
            if (cl.Fin && CakeNode() is PropBody c)
            {
                if (holding && (p.NetFlags >> 8) == c.Eid)
                    return "=carry to his LAP";
                if (Vec3.Distance(c.Position, p.Position) < 2.6f)
                    return "{grab} lift CAKE";
            }
            if (HeldFood(p))
                return "={slap} throw    {grab} put down";
            return "";
        }

        void OnDestroy()
        {
            Decals?.Cleanup();
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
        }
    }
}

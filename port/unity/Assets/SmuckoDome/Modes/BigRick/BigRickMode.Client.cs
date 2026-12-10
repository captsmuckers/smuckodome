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
    /// prompt_for, button_lit. The decals' and the stars' drawing, the boss bar and the client fx are BR-17 / BR-18.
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
                    break;
                case BrDecalMsg d:
                    CDec.Add((d, 0.0));
                    DecalsGot++;
                    break;
                case BrSoundMsg s:
                    SndN[s.Ev] = SndN.Get(s.Ev, 0) + 1;
                    break;
                case BrSfxMsg x:
                    SfxN[x.Name != "" ? x.Name : x.Fallback] = SfxN.Get(x.Name != "" ? x.Name : x.Fallback, 0) + 1;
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

        /// <summary>game.gd:1580-1592 _process: a client's Rick follows the rent prop; the decals age.</summary>
        public override void ClientFrame(double dt)
        {
            if (!Game.IsServer)
            {
                FollowRick();
                Rick.Step(dt);
            }
            if (Game.Roster.Dedicated)
                return;
            ClT += dt;
            for (int i = 0; i < CDec.Count; i++)
                CDec[i] = (CDec[i].D, CDec[i].Age + dt);
            CDec.RemoveAll(d => d.Age >= d.D.T);
            Trauma = Math.Max(0.0, Trauma - dt * 1.5);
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
            foreach (var s in _subs) s.Dispose();
            _subs.Clear();
        }
    }
}

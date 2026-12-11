using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>P4-LW-26: the rules are the heroes' and items' ILunchHost (lunch_heroes.gd / lunch_items.gd call the mode
    /// as <c>m.*</c>). The world calls go to the rules' own ports; game.inputs and the net relays go to the engine.
    /// <see cref="UseSelfAsHost"/> makes it the host before ServerStart (the Core tests keep their own fakes).</summary>
    public sealed partial class LunchRules : ILunchHost
    {
        /// <summary>The rules are the host (the Unity mode).</summary>
        public void UseSelfAsHost() => HeroHost = this;

        double ILunchHost.Clock => Clock;
        bool ILunchHost.Autopilot => Autopilot;
        int ILunchHost.HitFlags { get => HitFlags; set => HitFlags = value; }
        GdDict<int, double> ILunchHost.KidHp => KidHp;
        int ILunchHost.TeamOf(int pid, int dflt) => Teams.Get(pid, dflt);
        IReadOnlyList<ILunchBody> ILunchHost.Players() => E.Players();
        ILunchBody? ILunchHost.PlayerByPeer(int pid) => E.PlayerByPeer(pid);
        bool ILunchHost.IsBot(int pid) => E.IsBot(pid);
        long ILunchHost.InputButtons(int pid) => E.InputButtons(pid);
        Vector3? ILunchHost.InputAim(int pid) => E.InputAim(pid);
        Vector3? ILunchHost.InputOrigin(int pid) => E.InputOrigin(pid);
        void ILunchHost.SetInputAim(int pid, Vector3 aim) => E.SetInputAim(pid, aim);
        double? ILunchHost.NapUntil(int pid) => NapUntil.TryGetValue(pid, out var v) ? v : (double?)null;
        bool ILunchHost.HasToy(int eid) => Toys.Has(eid);
        IEnumerable<int> ILunchHost.ToyIds() => Toys.Keys();
        int ILunchHost.ToyTeam(int eid) => Toys[eid].T;
        ILunchBody? ILunchHost.ToyBody(int eid) => Toys[eid].B;
        string ILunchHost.ToyArm(int eid) => Toys[eid].U.Arm;

        void ILunchHost.ForceToy(int eid, ILunchBody p, double until)
        {
            var o = Toys[eid];
            o.Force = p;
            o.ForceT = until;
            o.Re = 0.0;
        }

        void ILunchHost.Fx(string kind, Vector3 pos, double size) => E.Fx(kind, pos, size);
        void ILunchHost.Sfx(string ev, Vector3 pos, double size, double pitch, int team, int pid) => E.Sfx(ev, pos, size, pitch, team, pid);
        void ILunchHost.ShotFx(Vector3 from, Vector3 to, double dur, string kind) => E.ShotFx(from, to, dur, kind);
        void ILunchHost.ZoneFx(Vector3 pos, double r, double secs, string kind) => E.ZoneFx(pos, r, secs, kind);
        void ILunchHost.LineFx(Vector3 a, Vector3 b, double w, double secs, string kind) => E.LineFx(a, b, w, secs, kind);
        void ILunchHost.HitBuildings(int t, Vector3 pos, Vector3 dir, double r, double deg, double dmg, int most, int by) => HitBuildings(t, pos, dir, r, deg, dmg, most, by);
        void ILunchHost.Respawn(ILunchBody p, Vector3 at) => E.Respawn(p, at);
        void ILunchHost.OnCast(int pid, int slot) => E.OnCast(pid, slot);
        void ILunchHost.Pay(LunchWallet s, double cost) => Pay((LunchSlot)s, cost);
    }
}

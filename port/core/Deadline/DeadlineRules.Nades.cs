using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// One live throwable, game.gd:_nades entries: a grenade from _throw_nade 1732 {id, pos, vel, t, kind, by, up, rest}
    /// (+ "lured" / "booms" for the CAKE decoy) or a FAX from _throw_fax 2415 (+ dir, dmg, hit).
    /// </summary>
    public sealed class DlNade
    {
        public int Id;
        public Vector3 Pos;
        public Vector3 Vel;
        public double T;
        /// <summary>"toner", "cake" or "fax".</summary>
        public string Kind = "";
        public int By;
        public bool Up;
        public bool Rest;
        /// <summary>"lured": when the cake came to rest and drew the crowd (null = the key is missing).</summary>
        public double? Lured;
        /// <summary>"booms": frosting blasts so far (s.get("booms", 0)).</summary>
        public int Booms;
        /// <summary>FAX: the flat throw direction.</summary>
        public Vector2 Dir;
        /// <summary>FAX: damage per hit.</summary>
        public double Dmg;
        /// <summary>FAX: "id_half" keys already hit.</summary>
        public HashSet<string> Hit = new HashSet<string>();
    }

    /// <summary>
    /// Grenades in flight (the part of card P4-DL-23 its golden left to the engine labs): game.gd:1736-1774 _nade_tick
    /// (gravity, one ray per step through <see cref="IDeadlineHost.Ray"/>, bounce, the floor), 1777-1803 _nade_done (TONER
    /// fuse, the CAKE decoy's lure and frosting), 1806-1817 _boom, 1820-1831 _knock_players. The FAX's flight (_fax_step
    /// 2420) is the engine's (card 40): <see cref="DlSeams.FaxStep"/>; the crowd's lures go through
    /// <see cref="DlSeams.CrowdLures"/>. Golden: deadline_nades/sessions (tools/port_export/deadline_nades.gd); gate:
    /// DeadlineNadesTests.Sessions.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:204 _nades: live grenades / faxes.</summary>
        public readonly List<DlNade> Nades = new List<DlNade>();

        /// <summary>game.gd:1736-1774</summary>
        public void NadeTick(double dt)
        {
            if (Nades.Count == 0)
                return;
            var keep = new List<DlNade>();
            foreach (var nd in Nades.ToArray())
            {
                nd.T = nd.T + dt;
                var pos = nd.Pos;
                var v = nd.Vel;
                if (nd.Kind == "fax")
                {
                    if (!Seams.FaxStep(nd))
                        keep.Add(nd);
                    continue;
                }
                if (!nd.Rest)
                {
                    v.Y = (float)(v.Y - 9.8 * dt);
                    var nxt = pos + v * (float)dt;
                    var hit = Host.Ray(pos, nxt, false);
                    if (hit != null)
                    {
                        var nrm = hit.Normal;
                        v = v.Bounce(nrm) * 0.4f;
                        nxt = hit.Pos + nrm * 0.05f;
                    }
                    if (nxt.Y < 0.12)
                    {
                        nxt.Y = 0.12f;
                        v.Y = (float)(Math.Abs(v.Y) * 0.3);
                        v.X = (float)(v.X * 0.6);
                        v.Z = (float)(v.Z * 0.6);
                        if (v.LengthGd() < 0.6)
                        {
                            nd.Rest = true;
                            v = Vector3.Zero;
                        }
                    }
                    pos = nxt;
                }
                nd.Pos = pos;
                nd.Vel = v;
                if (NadeDone(nd))
                    continue;
                keep.Add(nd);
            }
            Nades.Clear();
            Nades.AddRange(keep);
        }

        /// <summary>game.gd:1777-1803 true = it went off (removed).</summary>
        public bool NadeDone(DlNade nd)
        {
            var pos = nd.Pos;
            switch (nd.Kind)
            {
                case "toner":
                    if (nd.T >= 1.4)
                    {
                        Boom(nd, pos, 3.5 * (nd.Up ? 1.3 : 1.0), 380.0 * (nd.Up ? 2.0 : 1.0), 9.0);
                        return true;
                    }
                    break;
                case "cake":
                    // the decoy: every coworker within 12 m stops to eat it, then it goes off in frosting
                    if (nd.Rest && !nd.Lured.HasValue)
                    {
                        nd.Lured = nd.T;
                        Seams.CrowdLures().Add(new DlLure { Pos = new Vector2(pos.X, pos.Z), R = 12.0, T = 6.0, Kind = "cake" });
                        Host.Sound("jingle", pos, 1.0, 1.6);
                    }
                    if (nd.Lured.HasValue)
                    {
                        double since = nd.T - nd.Lured.Value;
                        int booms = nd.Up ? 3 : 1;
                        int done = nd.Booms;
                        if (since >= 6.0 + done * 0.8 && done < booms)
                        {
                            nd.Booms = done + 1;
                            Boom(nd, pos, 4.0, 520.0, 10.0, done + 1 >= booms);
                            return done + 1 >= booms;
                        }
                    }
                    if (nd.T > 14.0)
                    {
                        Boom(nd, pos, 4.0, 520.0, 10.0);
                        return true;
                    }
                    break;
                case "fax":
                    return Seams.FaxStep(nd);
            }
            return false;
        }

        /// <summary>game.gd:1806-1817</summary>
        public void Boom(DlNade nd, Vector3 pos, double r, double dmg, double push, bool last = true)
        {
            int by = nd.By;
            var at = new Vector2(pos.X, pos.Z);
            if (nd.Kind == "cake")
            {
                var lures = Seams.CrowdLures();
                for (int i = lures.Count - 1; i >= 0; i--)
                    if (lures[i].Pos.DistanceTo(at) < 0.5 && last)
                        lures.RemoveAt(i);
            }
            foreach (int id in Crowd.Blast(at, r, dmg, push, by, "boom", 1.0))
                if (Crowd.Z.Has(id) && by > 0)
                    Earn(by, DeadlineTables.HitPay);
            KnockPlayers(at, r * 0.85, push * 0.7, by);
            Host.Boom(last ? nd.Id : 0, pos, nd.Kind);
        }

        /// <summary>game.gd:1820-1831 friendly fire is knockback only: friends get sent sprawling, never hurt. Counts
        /// for the blame award.</summary>
        public void KnockPlayers(Vector2 at, double r, double push, int by)
        {
            foreach (var q in Host.Players())
            {
                if (q.Eliminated)
                    continue;
                var rel = new Vector2(q.Pos.X, q.Pos.Z) - at;
                double d = rel.LengthGd();
                if (d < r)
                {
                    var dir = d > 0.05 ? rel / (float)d : new Vector2(1f, 0f);
                    Host.Impulse(q.Pid, 0, new Vector3(dir.X, 0.6f, dir.Y) * (float)push * (float)q.Mass * 0.6f);
                    Host.Knock(q.Pid, 1.0);
                    if (by > 0 && by != q.Pid && S.Pl.Has(by))
                        S.Pl[by].Blame = S.Pl[by].Blame + 1;
                }
            }
        }
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:2420 _fax_step(nd): the FAX flies out and home, hitting what it passes (engine, card 40);
        /// true = done.</summary>
        public virtual bool FaxStep(DlNade nd) => throw new NotImplementedException();
        /// <summary>crowd.lures (crowd.gd:50): the engine hands the crowd sim's list (CrowdSim.Lures).</summary>
        public virtual List<DlLure> CrowdLures() => throw new NotImplementedException();
    }
}

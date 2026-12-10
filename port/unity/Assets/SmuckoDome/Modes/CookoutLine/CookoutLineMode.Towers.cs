using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.CookoutLine;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.CookoutLine.CookRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.CookoutLine
{
    /// <summary>
    /// game.gd:375-769, the tower physics that stay engine-side (cards P4-CL-09/10): snap (taped, wobbly layers),
    /// on_use_held / on_placed / on_catch, reseat, topple (Core CookRules.Topple + the poof), the jolt rule, the lean and
    /// tip rules, steady hands, the thrown tower, empty-handed swipes and slaps, splats.
    /// TUNE (PhysX): JOLT_TOPPLE / TRAY_JOLT / LEAN_* / STEADY_* are Godot's (Jolt) values, unchanged.
    /// </summary>
    public sealed partial class CookoutLineMode
    {
        readonly GdDict<int, int> _bprev = new GdDict<int, int>();
        readonly GdDict<int, double> _swipeCd = new GdDict<int, double>();

        static Vec3 UpOf(EntityBase e) => Vec3.Transform(Vec3.UnitY, e.Rotation);
        string KindOf(EntityBase? e) => e != null && Ck(e.Eid) is CkEnt c ? c.Kind : "";
        double HOf(int eid) => Ck(eid) is CkEnt c && R.Ing.TryGetValue(c.Kind, out var ing) ? ing.H : 0.0;
        List<int> StackOf(int trayEid) => S.Stacks.TryGetValue(trayEid, out var l) ? l : new List<int>();
        TrayMeta Tm(int eid)
        {
            if (!_tm.TryGetValue(eid, out var m))
                _tm[eid] = m = new TrayMeta();
            return m;
        }

        double TopH(EntityBase tray)
        {
            double h = 0.0;
            foreach (int id in StackOf(tray.Eid))
                if (Ent(id) != null)
                    h += HOf(id);
            return h;
        }

        public Vec3 TopPoint(EntityBase tray) => PlayerBody.ToGlobal(tray, new Vec3(0, (float)(0.03 + TopH(tray)), 0));

        bool Playing => Phase == RoundPhase.Play || Lab != "";

        // ------------------------------------------------------------------ stacking (game.gd:390-484)

        public override bool OnUseHeld(IPlayer p, IEntity held)
        {
            if (Phase != RoundPhase.Play && Lab == "")
                return true;
            var c = Ck(held.Eid);
            if (c == null || c.Kind == "tray" || c.OnTray)
                return true;
            var tray = SnapTarget(held.Position);
            if (tray != null)
                Snap(tray, (EntityBase)held, p.PeerId);
            return true;
        }

        /// <summary>Tap-grab placing (the ghost) moves only the held body: bring the tower along, and a piece set down
        /// on a tray's top gets stacked, the same as {use}.</summary>
        public override void OnPlaced(IPlayer p, IEntity t)
        {
            var c = Ck(t.Eid);
            if (c == null || !(t is EntityBase te))
                return;
            if (c.Kind == "tray")
                Reseat(te);
            else if (!c.OnTray && Playing)
            {
                var tray = SnapTarget(t.Position);
                if (tray != null)
                    Snap(tray, te, p.PeerId);
            }
        }

        /// <summary>Caught a flying tray: its tower stops with it.</summary>
        public override void OnCatch(IPlayer p, IEntity t)
        {
            if (KindOf(t as EntityBase) != "tray")
                return;
            Tm(t.Eid).SnapT = S.Clock;
            foreach (int id in StackOf(t.Eid))
                if (Ent(id) is EntityBase e)
                {
                    SetVel(e, t.Velocity);
                    e.AngularVelocity = Vec3.Zero;
                }
        }

        /// <summary>Put every layer back on its tray, square and still.</summary>
        void Reseat(EntityBase tray)
        {
            double y = 0.03;
            foreach (int id in StackOf(tray.Eid))
            {
                var e = Ent(id);
                if (e == null)
                    continue;
                double h = HOf(id);
                e.Rotation = tray.Rotation;
                e.Position = PlayerBody.ToGlobal(tray, new Vec3(0, (float)(y + h * 0.5), 0));
                SetVel(e, tray.Velocity);
                e.AngularVelocity = Vec3.Zero;
                S.Lean.Remove(id);
                y += h;
            }
            Tm(tray.Eid).SnapT = S.Clock;
        }

        EntityBase? SnapTarget(Vec3 at)
        {
            EntityBase? best = null;
            double bd = 1e9;
            double cosMax = Math.Cos(GdMath.DegToRad(50));
            for (int t = 0; t < 2; t++)
                foreach (int id in S.Trays[t])
                {
                    var tr = Ent(id);
                    if (tr == null)
                        continue;
                    if (StackOf(tr.Eid).Count >= R.MaxLayers || Vec3.Dot(UpOf(tr), Vec3.UnitY) < cosMax)
                        continue;
                    var top = TopPoint(tr);
                    double d = new Vec2(at.X - top.X, at.Z - top.Z).Length();
                    double dy = at.Y - top.Y;
                    if (d < R.SnapR && dy > R.SnapLo && dy < R.SnapHi && d < bd)
                    {
                        bd = d;
                        best = tr;
                    }
                }
            return best;
        }

        /// <summary>game.gd:462-484 snap: the piece goes on top, square, taped to the layer below.</summary>
        public void Snap(EntityBase tray, EntityBase piece, int by)
        {
            foreach (var q in Players())
                if (q is PlayerBody qb && ReferenceEquals(qb.GrabTarget, piece))
                {
                    qb.Release();
                    qb.GrabLock = true;
                }
            var list = S.Stacks[tray.Eid];
            EntityBase below = list.Count == 0 ? tray : (Ent(list[list.Count - 1]) ?? tray);
            double c = HOf(piece.Eid) * 0.5;
            piece.Rotation = tray.Rotation;
            piece.Position = PlayerBody.ToGlobal(tray, new Vec3(0, (float)(0.03 + TopH(tray) + c), 0));
            SetVel(piece, tray.Velocity);
            piece.AngularVelocity = Vec3.Zero;
            Game.Tape(piece, below, by);
            tray.Meta["taped"] = 0L;   // the tray itself counts as untaped, so tap-grab can place the tower with the ghost
            list.Add(piece.Eid);
            var pc = Ck(piece.Eid)!;
            pc.OnTray = true;
            pc.NoGrab = true;
            pc.Taped = 1;
            piece.Meta["nograb"] = true;
            pc.State |= 4;
            if (piece is PropBody pp)
                pp.State = pc.State;
            var tc = Ck(tray.Eid)!;
            tc.State = list.Count;
            if (tray is PropBody tp)
                tp.State = tc.State;
            Tm(tray.Eid).SnapT = S.Clock;
            S.Cook.Remove(piece.Eid);
        }

        /// <summary>game.gd:495-502 _free_layer (Core's FreeLayer is private).</summary>
        void FreeLayer(EntityBase e)
        {
            Unjoin(e.Eid);
            var c = Ck(e.Eid);
            if (c != null)
            {
                c.OnTray = false;
                c.NoGrab = false;
                c.State &= 3;
                if (e is PropBody pb)
                    pb.State = c.State;
            }
            e.Meta.Remove("nograb");
            S.Lean.Remove(e.Eid);
            S.Ings[e.Eid] = S.Clock;
        }

        /// <summary>game.gd:505-531 topple (Core CookRules.Topple, then the poof and the bump game.gd plays).</summary>
        public void Topple(EntityBase tray, int k, int by = 0)
        {
            if (k >= StackOf(tray.Eid).Count)
                return;
            Pull();
            var c = Ck(tray.Eid);
            if (c == null)
                return;
            R.Topple(S, Ro, c, k, by, Game.Rng, _ev);
            Game.Fx("poof", tray.Position + Vec3.UnitY * 0.3f, 0.6);
            Game.Fx("impact_light", tray.Position, 0.2);
            Apply();
            if (tray is PropBody tp)
                tp.State = c.State;
        }

        public override void OnPropJolt(IProp prop, double dv)
        {
            if (Phase == RoundPhase.Done || prop.Dead || !(prop is EntityBase pe))
                return;
            var pc = Ck(prop.Eid);
            if (pc == null)
                return;
            EntityBase? tr0 = null;
            if (pc.OnTray)
            {
                foreach (var kv in S.Stacks)
                    if (kv.Value.Contains(prop.Eid))
                        tr0 = Ent(kv.Key);
            }
            else if (pc.Kind == "tray")
                tr0 = pe;
            if (tr0 != null)
            {
                var m = Tm(tr0.Eid);
                int g = MetaInt(tr0, "grabbers");
                if (S.Clock - m.GrabAt < R.GrabGrace || S.Clock - m.SnapT < R.SnapGrace || (g > 0 && S.Clock - m.HeldT > 0.05)
                    || (g == 0 && S.Clock - m.HeldT < R.ReleaseGrace))
                    return;   // picking a tray up jerks it; that isn't a hit
            }
            if (pc.OnTray)
            {
                // Carried towers wobble on their tape, so for those only the lean rule, slaps, pucks and a hard hit on the
                // tray itself count.
                if (tr0 != null && MetaInt(tr0, "grabbers") == 0 && dv > R.JoltTopple)
                {
                    int k = StackOf(tr0.Eid).IndexOf(prop.Eid);
                    if (k >= 0)
                    {
                        NoteJolt(dv);
                        int lt = MetaInt(pe, "last_toucher");
                        Topple(tr0, k, pe.Meta.Has("last_toucher") ? lt : MetaInt(tr0, "last_toucher"));
                    }
                }
            }
            else if (pc.Kind == "tray" && dv > (MetaInt(pe, "grabbers") > 0 ? R.TrayJoltHeld : R.TrayJolt) && StackOf(prop.Eid).Count > 0)
            {
                NoteJolt(dv);
                Topple(pe, 0, MetaInt(pe, "last_toucher"));
            }
            if (Lab != "" && (pc.OnTray || pc.Kind == "tray"))
                LabM["max_dv"] = Math.Max(GdVar.Float(LabM.Get("max_dv", 0.0)), dv);
        }

        void NoteJolt(double dv)
        {
            if (Lab != "")
                LabM["topple_dv"] = GdMath.Snapped(dv, 0.01);
        }

        // ------------------------------------------------------------------ towers (game.gd:567-679)

        void TickTowers(double dt)
        {
            double cosTip = Math.Cos(GdMath.DegToRad(R.TipMaxDeg));
            for (int t = 0; t < 2; t++)
                foreach (int id in S.Trays[t].ToArray())
                {
                    var tray = Ent(id);
                    if (tray == null || !S.Stacks.ContainsKey(tray.Eid))
                        continue;
                    var list = S.Stacks[tray.Eid];
                    var up = UpOf(tray);
                    var m = Tm(tray.Eid);
                    if (MetaInt(tray, "grabbers") > 0)
                    {
                        if (S.Clock - m.HeldT > 0.05)
                            m.GrabAt = S.Clock;
                        m.HeldT = S.Clock;
                        m.WasHeld = true;
                        Steady(tray, list, up);
                    }
                    else if (m.WasHeld)
                    {
                        m.WasHeld = false;
                        Released(tray, list);
                    }
                    if (list.Count == 0)
                        continue;
                    // Tipped tray: dump it all.
                    if (Vec3.Dot(up, Vec3.UnitY) < cosTip)
                    {
                        S.Lean[tray.Eid] = S.Lean.Get(tray.Eid, 0.0) + dt;
                        if (S.Lean[tray.Eid] > R.LeanTime)
                        {
                            S.Lean.Remove(tray.Eid);
                            Topple(tray, 0, MetaInt(tray, "last_toucher"));
                            continue;
                        }
                    }
                    else
                        S.Lean.Remove(tray.Eid);
                    for (int i = 0; i < list.Count; i++)
                    {
                        var e = Ent(list[i]);
                        if (e == null)
                        {
                            Topple(tray, i);
                            break;
                        }
                        var rel = e.Position - tray.Position;
                        double off = (rel - up * Vec3.Dot(rel, up)).Length();
                        if (Lab != "")
                            LabM["max_lean"] = Math.Max(GdVar.Float(LabM.Get("max_lean", 0.0)), off);
                        if (off > 0.6)
                        {
                            Topple(tray, i);
                            break;
                        }
                        if (off > R.LeanMax + 0.02 * i)
                        {
                            S.Lean[e.Eid] = S.Lean.Get(e.Eid, 0.0) + dt;
                            if (S.Lean[e.Eid] > R.LeanTime)
                            {
                                Topple(tray, i, MetaInt(tray, "last_toucher"));
                                break;
                            }
                        }
                        else
                            S.Lean.Remove(e.Eid);
                    }
                }
        }

        /// <summary>Steady hands: hold up the tower's weight and keep a held tray level, pulled to the holder's hands.</summary>
        void Steady(EntityBase tray, List<int> list, Vec3 up)
        {
            double m = 0.0;
            double inertia = tray.Mass * 0.35;
            foreach (int id in list)
            {
                var e = Ent(id);
                if (e != null)
                {
                    m += e.Mass;
                    double y = Vec3.Dot(e.Position - tray.Position, up);
                    inertia += e.Mass * (0.03 + y * y);
                }
            }
            var av = tray.AngularVelocity;
            var tq = (Vec3.Cross(up, Vec3.UnitY) * (float)R.SteadyK - new Vec3(av.X, 0, av.Z) * (float)R.SteadyD) * (float)inertia;
            tray.ApplyTorque(tq);
            PlayerBody? holder = null;
            foreach (var q in Players())
                if (q is PlayerBody qb && ReferenceEquals(qb.GrabTarget, tray))
                {
                    holder = qb;
                    break;
                }
            if (holder == null)
                return;
            var tm = Tm(tray.Eid);
            tm.ThrPid = holder.PeerId;
            tm.ThrCharge = holder.Charge;
            tm.ThrScripted = holder.Scripted;
            double tmass = tray.Mass + m;
            var yb = Quat.CreateFromAxisAngle(Vec3.UnitY, tray.Yaw);
            var hold = holder.Position + holder.Facing * 0.9f + Vec3.UnitY * 0.45f;
            var want = hold - Vec3.Transform(holder.GrabLocal, yb);
            var f = (want - tray.Position) * (float)(R.SteadyP * tmass) - (tray.Velocity - holder.Velocity) * (float)(R.SteadyV * tmass);
            tray.ApplyCentralForce(f.LimitLength(tmass * 40.0) + Vec3.UnitY * (float)(m * 9.8));
        }

        /// <summary>Let go of a tray. Thrown? share its momentum with the layers and the whole tower flies as one.</summary>
        void Released(EntityBase tray, List<int> list)
        {
            var v = tray.Velocity;
            if (list.Count == 0 || v.Length() < 2.5)
                return;
            double m = tray.Mass;
            var bodies = new List<EntityBase> { tray };
            var p = v * tray.Mass;
            foreach (int id in list)
            {
                var e = Ent(id);
                if (e != null)
                {
                    m += e.Mass;
                    p += e.Velocity * e.Mass;
                    bodies.Add(e);
                }
            }
            var vv = p / (float)m;
            // A real throw ({slap}): the whole tower flies where the thrower aims, like a lone tray would.
            var th = Tm(tray.Eid);
            if (Game.PlayersByPeer.TryGetValue(th.ThrPid, out var qi) && qi is PlayerBody q && q.Valid && q.SlapAnim > 0.0)
            {
                if (th.ThrScripted)   // bots / lab scripts: the old instant throw, scaled for a tower
                    vv = (q.AimFlat * 7f + Vec3.UnitY * (float)(3.5 + GdMath.Clamp(q.Aim.Y, -0.3, 0.8) * 8.0)) * (float)R.ThrowK;
                else                  // players: the wind-up throw, exactly along the arc their screen showed
                    vv = q.ThrowVelocity(GdMath.Clamp(th.ThrCharge / PlayerBody.ChargeT, 0.0, 1.0), tray);
            }
            foreach (var b in bodies)
            {
                SetVel(b, vv);
                b.AngularVelocity = Vec3.Zero;
            }
        }

        // ------------------------------------------------------------------ swipes and slaps (game.gd:682-765)

        void TickSwipes(double dt)
        {
            foreach (var pi in Players())
            {
                if (!(pi is PlayerBody p) || !p.Valid)
                    continue;
                int pid = p.PeerId;
                int b = Game.Inputs.TryGetValue(pid, out var inp) ? (int)inp.Held : 0;
                int pressed = b & ~_bprev.Get(pid, 0);
                _bprev[pid] = b;
                _swipeCd[pid] = Math.Max(0.0, _swipeCd.Get(pid, 0.0) - dt);
                if ((pressed & 4) != 0 && p.GrabTarget == null && p.Knocked <= 0.0 && p.Vehicle == null)
                    SlapTowers(p);
                if ((pressed & 8) == 0 || p.GrabTarget != null || p.Knocked > 0.0 || _swipeCd[pid] > 0.0)
                    continue;
                var tray = SwipeTarget(p);
                if (tray == null)
                    continue;
                _swipeCd[pid] = R.SwipeCd;
                Swipe(tray, p);
            }
        }

        /// <summary>A slap knocks over every OTHER-team tower it reaches; your own team's are safe.</summary>
        public void SlapTowers(PlayerBody p)
        {
            var at = p.Position + p.AimFlat * 0.8f;
            for (int t = 0; t < 2; t++)
            {
                if (Teams.Has(p.PeerId) && TeamOf(p.PeerId) == t)
                    continue;
                foreach (int id in S.Trays[t].ToArray())
                {
                    var tr = Ent(id);
                    if (tr == null || StackOf(tr.Eid).Count == 0)
                        continue;
                    bool hit = false;
                    var ids = new List<int> { tr.Eid };
                    ids.AddRange(StackOf(tr.Eid));
                    foreach (int lid in ids)
                    {
                        var e = Ent(lid);
                        if (e != null && Vec3.Distance(e.Position, at) < 0.75 + 0.3)
                        {
                            hit = true;
                            break;
                        }
                    }
                    if (hit)
                    {
                        NoteJolt(0.0);
                        Topple(tr, 0, p.PeerId);
                    }
                }
            }
        }

        /// <summary>A thrown burnt patty that splats on a tower knocks it over.</summary>
        public override void OnSplat(IProp prop, IEntity body)
        {
            if (body == null || !(prop is EntityBase pe))
                return;
            int who = MetaInt(pe, "last_toucher");
            var bc = Ck(body.Eid);
            if (bc != null && bc.OnTray)
            {
                foreach (var kv in S.Stacks)
                    if (kv.Value.Contains(body.Eid) && Ent(kv.Key) is EntityBase tr)
                    {
                        Topple(tr, 0, who);
                        break;
                    }
            }
            else if (bc != null && bc.Kind == "tray" && StackOf(body.Eid).Count > 0 && body is EntityBase be)
                Topple(be, 0, who);
            // (the splat despawns the patty: forget it)
            S.Ings.Remove(prop.Eid);
            S.Ents.Remove(prop.Eid);
        }

        EntityBase? SwipeTarget(PlayerBody p)
        {
            EntityBase? best = null;
            double bd = 1e9;
            for (int t = 0; t < 2; t++)
                foreach (int id in S.Trays[t])
                {
                    var tr = Ent(id);
                    if (tr == null || StackOf(tr.Eid).Count == 0)
                        continue;
                    var l = StackOf(tr.Eid);
                    var top = Ent(l[l.Count - 1]);
                    if (top == null)
                        continue;
                    var to = top.Position - p.Position;
                    to.Y = 0;
                    double d = to.Length();
                    if (d > R.SwipeR || (d > 0.2 && p.AimFlat.AngleTo(to / (float)d) > GdMath.DegToRad(60)))
                        continue;
                    if (d < bd)
                    {
                        bd = d;
                        best = tr;
                    }
                }
            return best;
        }

        void Swipe(EntityBase tray, PlayerBody p)
        {
            var list = S.Stacks[tray.Eid];
            int eid = list[list.Count - 1];
            list.RemoveAt(list.Count - 1);
            if (Ck(tray.Eid) is CkEnt tc)
                tc.State = list.Count;
            if (tray is PropBody tp)
                tp.State = list.Count;
            var e = Ent(eid);
            if (e == null)
                return;
            FreeLayer(e);
            var to = p.Position - e.Position;
            to.Y = 0;
            e.Velocity = to.Normalized() * 2.5f + Vec3.UnitY * 3.0f;
            e.Meta["last_toucher"] = (long)p.PeerId;
            Game.Fx("poof", e.Position, 0.3);
        }
    }
}

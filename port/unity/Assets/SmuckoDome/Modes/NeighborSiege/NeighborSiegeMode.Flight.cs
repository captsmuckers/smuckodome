using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd:1130-1251, 1328-1438 (card P4-NS-10): what flies (no drag until it lands, knocking snapped
    /// pieces loose on the way: the hut soaks the hit, a bit still shakes the tower), the landing (delivery pay, junk
    /// changes yards), defending (catching facing the shot, a lid bats it away, a special bursts in your hands), the
    /// wind-up robot's march, the towers' hits (mass x speed x DMG_K, the faster of this tick and the last) and the roofs'
    /// roll-off.
    /// </summary>
    public sealed partial class NeighborSiegeMode
    {
        /// <summary>neighbor_siege.gd:1130-1145 _flight_tick.</summary>
        void FlightTick()
        {
            var keep = new List<(SgPiece Body, double T, int Team)>();
            foreach (var fl in S.Flying)
            {
                var b = EntOf(fl.Body.Eid);
                if (b == null)
                    continue;
                double age = S.Clock - fl.T;
                if (age > 0.5 && (b.Velocity.Length() < 3.0f || age > 6.0))
                {
                    Landed(b);
                    continue;
                }
                if (X(b.Eid).Live != null && age > 0.3)
                {
                    FortHits(b);
                    if (Defend(b, fl.Team))
                        continue;
                }
                keep.Add(fl);
            }
            S.Flying.Clear();
            S.Flying.AddRange(keep);
        }

        /// <summary>neighbor_siege.gd:1148-1163 _fort_hits.</summary>
        void FortHits(EntityBase b)
        {
            var x = X(b.Eid);
            var hit = x.Hit ??= new List<int>();
            int by = LastToucher(b);
            foreach (var h in Gs.Physics.Capsule(b.Position, 0.55f, 1.1f, 0xFFFFFFFFu, null, 8))
            {
                if (!h.IsRigid || !(h.Entity is EntityBase piece) || !Pieces.TryGetValue(piece.Eid, out var sp) || !sp.HasSlot || hit.Contains(piece.Eid))
                    continue;
                hit.Add(piece.Eid);
                HitPiece(piece, b.LastV, by);
                // The hut soaks most of it; a bit still shakes the tower (once per shot).
                int ft = sp.FortTeam ?? -1;
                if (ft >= 0 && ft != (x.LiveTeam >= 0 ? x.LiveTeam : ft) && !hit.Contains(-1))
                {
                    hit.Add(-1);
                    double dmg = GdMath.Clamp(b.Mass * b.LastV.Length() * R.DmgK, R.MinDmg, R.MaxDmg) * R.HutBleed;
                    Rules(() => R.Damage(S, Scoring, ft, dmg, by, true));
                }
            }
        }

        /// <summary>neighbor_siege.gd:1179-1196 _landed.</summary>
        void Landed(EntityBase b)
        {
            var sp = Pieces.TryGetValue(b.Eid, out var s0) ? s0 : null;
            var x = X(b.Eid);
            double damp = 0.0;
            if (!(b is PlayerBody) && b.Meta.TryGetValue("damp", out var dv)) damp = GdVar.Float(dv);
            else if (!(b is PlayerBody)) damp = 0.05;
            b.SetLinearDamp(damp, false);
            x.Hit = null;
            if (x.Live != null)
            {
                x.Live = null;
                // Delivery pay: junk (or a teammate) that lands in the enemy yard earns allowance.
                int lt = x.LiveTeam;
                if (x.Robot != null && lt >= 0)
                    x.RobotTeam = lt;   // (a fired robot marches for whoever fired it: the ammo meta flips below)
                bool inside = Math.Abs(b.Position.X) < 21.0f && Math.Abs(b.Position.Z) < 12.0f;
                if (lt >= 0 && (b.Position.X > 0.5f) == (lt == 0) && inside)
                    S.Money[lt] += R.Delivery * (b is PlayerBody ? 2.0 : 1.0);
            }
            // Junk that lands in a yard belongs to that yard now: send it back!
            if (sp?.AmmoTeam != null && Math.Abs(b.Position.X) > 0.5f)
            {
                sp.AmmoTeam = b.Position.X < 0.0f ? 0 : 1;
                b.Meta["ammo"] = (long)sp.AmmoTeam;
            }
        }

        /// <summary>neighbor_siege.gd:1200-1251 _defend: catch it, bat it away with a lid, or a special bursts in your hands.
        /// True when the body stops flying.</summary>
        bool Defend(EntityBase b, int launchTeam)
        {
            if (b is PlayerBody)
                return false;
            var bp = b.Position;
            foreach (var p in Players())
            {
                if (p.Knocked > 0.0 || p.Vehicle != null || TeamOf(p.PeerId) == launchTeam)
                    continue;
                double d = Vec3.Distance(bp, p.Position + Vec3.UnitY * 0.3f);
                if (Shielded(p))
                {
                    var lid = (EntityBase)p.GrabTarget!;
                    var n = bp - lid.Position;
                    if (n.Length() < 1.3f && Vec3.Dot(b.Velocity, n) < 0.0f)
                    {
                        var nn = Vec3.Normalize(n);
                        b.Velocity = (b.Velocity - 2f * Vec3.Dot(b.Velocity, nn) * nn) * 0.45f;   // (bounce(n))
                        b.LastV = b.Velocity;
                        S.Blocks[p.PeerId] = S.Blocks.Get(p.PeerId, 0) + 1;
                        S.Money[TeamOf(p.PeerId)] += 2.0;
                        Game.Fx("poof", bp, 0.8);
                        Game.Announce("BLOCKED!");
                        Landed(b);
                        return true;
                    }
                    continue;
                }
                int held = Read(p).B;
                // facing the shot: where you look vs where it comes from
                var from = -new Vec3(b.Velocity.X, 0, b.Velocity.Z);
                bool facing = from.Length() < 0.5f || Vec3.Dot(p.AimFlat, Vec3.Normalize(from)) >= R.CatchFace;
                bool boom = b.Meta.TryGetValue("boom", out var bk);
                if ((held & 2) != 0 && p.GrabTarget == null && d < R.CatchR && facing && boom)
                {
                    // a special bursts in your hands: the melon splats, the toilet lands on you, the ball flattens you
                    string kind = (string)bk!;
                    int by = LastToucher(b);
                    Landed(b);
                    if (kind == "bowling")
                    {
                        p.Knock(1.6);
                        p.ApplyCentralImpulse(b.Velocity * Math.Min(b.Mass, 20f) * 0.3f);
                    }
                    else
                    {
                        Burst(kind, bp, by);
                        b.Meta.Remove("boom");
                        if (Pieces.TryGetValue(b.Eid, out var bs)) bs.Boom = false;
                        if (kind != "toilet")
                        {
                            X(b.Eid).Dead = true;
                            Gs.Despawn(b.Eid);
                        }
                    }
                    return true;
                }
                if ((held & 2) != 0 && p.GrabTarget == null && d < R.CatchR && facing)
                {
                    b.Velocity = p.Velocity;
                    b.AngularVelocity = Vec3.Zero;
                    b.LastV = b.Velocity;
                    Landed(b);
                    p.DoGrab(b);
                    S.Catches[p.PeerId] = S.Catches.Get(p.PeerId, 0) + 1;
                    S.Money[TeamOf(p.PeerId)] += 3.0;
                    Game.Announce("CAUGHT!");
                    return true;
                }
            }
            return false;
        }

        public const double RobotWind = 20.0;   // (neighbor_siege.gd:1325)

        /// <summary>neighbor_siege.gd:1328-1363 _robot_tick: a wind-up robot in the enemy yard marches to their tower.</summary>
        void RobotTick(double dt)
        {
            foreach (var kv in new List<KeyValuePair<int, IEntity>>(Game.Entities))
            {
                if (!(kv.Value is EntityBase e) || !e.Valid || IsDead(e.Eid) || !Ext.TryGetValue(e.Eid, out var x) || x.Robot == null || x.Live != null)
                    continue;
                var pos = e.Position;
                int enemy = pos.X < 0.0f ? 0 : 1;   // it works for whoever's yard it isn't in...
                int ownerT = x.RobotTeam ?? (Pieces.TryGetValue(e.Eid, out var sp) ? sp.AmmoTeam ?? 0 : 0);
                if (enemy == ownerT || Grabbers(e) > 0 || S.Hp[enemy] <= 0.0)
                    continue;   // ...so only marches in their yard, and not while someone holds it
                double marched = x.Robot.Value;
                if (marched > RobotWind)
                    continue;
                x.Robot = marched + dt;
                if (marched + dt > RobotWind)
                {
                    Game.Fx("poof", pos, 0.5);
                    continue;
                }
                var up = Vec3.Transform(Vec3.UnitY, e.Rotation);
                if (Vec3.Dot(up, Vec3.UnitY) < 0.5f)
                {
                    e.ApplyTorque(Vec3.Cross(up, Vec3.UnitY) * e.Mass * 6.0f);   // (tries to stand back up)
                    continue;
                }
                var best = R.TowerPos(enemy);
                var to = new Vec3(best.X - pos.X, 0, best.Z - pos.Z);
                var hv = new Vec3(e.Velocity.X, 0, e.Velocity.Z);
                var tn = to.Length() > 1e-6f ? Vec3.Normalize(to) : Vec3.Zero;
                e.ApplyCentralForce((tn * 1.3f - hv) * 8.0f * e.Mass);
                e.ApplyTorque(Vec3.Cross(up, Vec3.UnitY) * e.Mass * 4.0f - e.AngularVelocity * e.Mass * 0.5f);
                var fwd = Vec3.Transform(new Vec3(0, 0, -1), e.Rotation);
                fwd.Y = 0f;
                if (fwd.Length() > 0.1f && to.Length() > 1e-6f)
                {
                    var fn = Vec3.Normalize(fwd);
                    double ang = Math.Atan2(Vec3.Dot(Vec3.Cross(fn, tn), Vec3.UnitY), Vec3.Dot(fn, tn));   // (signed_angle_to about UP)
                    var av = e.AngularVelocity;
                    av.Y = (float)GdMath.Clamp(ang * 4.0, -4.0, 4.0);
                    e.AngularVelocity = av;
                }
                if (to.Length() < R.TowerW * 0.5 + 0.55 && S.Clock - x.BonkT > 0.8)
                {
                    x.BonkT = S.Clock;
                    Game.Fx("poof", pos + Vec3.UnitY * 0.5f, 0.4);
                    RobotDmgSum[ownerT] += R.RobotDmg;
                    int lt = LastToucher(e);
                    Rules(() => R.Damage(S, Scoring, enemy, R.RobotDmg, lt, true));
                }
            }
        }

        /// <summary>neighbor_siege.gd:1388-1425 _tower_tick: anything of theirs reaching a tower at speed takes HP off it.</summary>
        void TowerTick()
        {
            var mem = new Dictionary<int, Vec3>();
            for (int t = 0; t < 2; t++)
            {
                if (S.Hp[t] <= 0.0)
                    continue;
                var c = R.TowerPos(t) + Vec3.UnitY * (float)(R.TowerH * 0.5);
                foreach (var h in Gs.Physics.Capsule(c, 3.4f, 6.8f, 1u, null, 48))
                {
                    if (!h.IsRigid || !(h.Entity is EntityBase b) || !b.Valid || b.Freeze || b is PlayerBody || IsDead(b.Eid))
                        continue;
                    var vNow = b.Velocity;
                    var vWas = _vmem.TryGetValue(b.Eid, out var vw) ? vw : vNow;
                    mem[b.Eid] = vNow;
                    var l = b.Position - c;
                    RollOff(t, b, vNow);
                    double rr = R.Reach(PieceOf(b)) + 0.12;
                    if (Math.Abs(l.X) > R.TowerW * 0.5 + rr || Math.Abs(l.Z) > R.TowerW * 0.5 + rr || l.Y > R.TowerH * 0.5 + rr)
                        continue;
                    double sp = Math.Max(vNow.Length(), vWas.Length());
                    var x = X(b.Eid);
                    if (sp < R.MinHitV || S.Clock - x.TowerT < 0.8)
                        continue;
                    // Only the other team's stuff counts: a shot of theirs, or something one of them threw.
                    int by = LastToucher(b);
                    int fromT = x.Live != null ? x.LiveTeam : Teams.Get(by, -1);
                    if (fromT != 1 - t)
                        continue;
                    x.TowerT = S.Clock;
                    double dmg = GdMath.Clamp(b.Mass * sp * R.DmgK, R.MinDmg, R.MaxDmg);
                    if (Lab != "")
                    {
                        var hits = LabM.TryGetValue("hits", out var hv) && hv is List<object?> hl ? hl : new List<object?>();
                        string nm = b is PropBody pr && pr.PName != "" ? pr.PName : (x.Model != "" ? System.IO.Path.GetFileName(x.Model) : "junk");
                        hits.Add(GdFormat.F("%s %.0fkg %.1fm/s %.1f", nm, (double)b.Mass, sp, dmg * (S.Owned[fromT].Has("spiked") ? R.SpikedMul : 1.0)));
                        LabM["hits"] = hits;
                    }
                    int tt = t;
                    Rules(() => R.Damage(S, Scoring, tt, dmg, by));
                }
            }
            _vmem = mem;
        }

        /// <summary>neighbor_siege.gd:1428-1438 _roll_off: junk resting on a hut roof slides off sideways.</summary>
        void RollOff(int t, EntityBase b, Vec3 v)
        {
            if (v.Length() > 1.0f || X(b.Eid).Live != null || Grabbers(b) > 0 || b.Position.Y < R.RoofY + 0.1)
                return;
            var l = b.Position - R.TowerPos(t);
            if (Math.Abs(l.X) > 2.1f || Math.Abs(l.Z) > 1.4f)
                return;
            float side = l.Z >= 0.0f ? 1.0f : -1.0f;
            b.Velocity = new Vec3(0, 1.5f, side * 3.0f);
            b.LastV = b.Velocity;
        }
    }
}

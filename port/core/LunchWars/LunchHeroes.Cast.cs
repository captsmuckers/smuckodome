using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_heroes.gd 749-1019 (P4-LW-05): every hero's four abilities (_cast).</summary>
    public sealed partial class LunchHeroes
    {
        static bool Near2(Vector3 a, Vector3 b, double r) => new Vector2(a.X - b.X, a.Z - b.Z).LengthSquared() < r * r;

        string CastOne(ILunchBody p, int pid, int t, string id, string s, int r, double pw, double am, Vector3 pos, Vector3 fa, Vector3 spot, ILunchBody? target)
        {
            var up = GdVec.Up;
            switch (id + "." + s)
            {
                // ---------------- BOX KEV
                case "kev.q":   // BOX BASH
                {
                    p.ApplyImpulse((fa * 11.0f + up * 1.0f) * p.Mass);
                    bool hitKid = false;
                    foreach (var e in M.EnemiesIn(t, pos + fa * 0.5f, fa, 6.0, 25.0))
                    {
                        if (e.IsPlayer)
                        {
                            if (hitKid)
                                continue;
                            hitKid = true;
                            M.HitKid(e, pw * am, t, pid);
                            e.Knock(1.0);
                        }
                        else
                            M.HitToy(e.Eid, pw * am * 1.2, t, pid, pos, true);
                    }
                    M.HitBuildings(t, pos, fa, 4.0, 35.0, pw * am * ABIL_BLDG, 1, pid);
                    M.Fx("poof", pos + fa * 2.0f, 1.2);
                    break;
                }
                case "kev.e":   // NYAH NYAH!
                {
                    Shield(pid, pw * am, 3.0);
                    double secs = TAUNT_T[r];
                    foreach (var q in M.Players())
                    {
                        if (M.TeamOf(q.PeerId, -1) == 1 - t && !M.Napping(q.PeerId) && Near2(q.Position, pos, TAUNT_R) && !TimedOut(q.PeerId))
                        {
                            var qd = Kid(q.PeerId);
                            qd.TauntT = M.Clock + secs;
                            qd.TauntBy = pid;
                            Stats.Taunts = (Stats.Taunts ?? 0) + 1;
                        }
                    }
                    foreach (int tid in new List<int>(M.ToyIds()))
                    {
                        var b = M.ToyBody(tid);
                        if (M.ToyTeam(tid) == 1 - t && b != null && b.Valid && Near2(b.Position, pos, TAUNT_R))
                            M.ForceToy(tid, p, M.Clock + secs);
                    }
                    M.ZoneFx(pos, TAUNT_R, 0.5, "taunt");
                    M.Fx("tape", pos + up, 1.6);
                    break;
                }
                case "kev.r":   // BELLY FLOP
                {
                    foreach (var e in M.EnemiesIn(t, pos, fa, 3.0, 180.0))
                    {
                        Vector3 push = e.Position - pos;
                        push.Y = 0f;
                        if (e.IsPlayer)
                        {
                            e.ApplyImpulse((push.Normalized() * 4.0f + up * 2.0f) * e.Mass);
                            M.HitKid(e, pw * am, t, pid);
                            Slow(e.PeerId, 0.7, 1.5);
                        }
                        else
                            M.HitToy(e.Eid, pw * am * 2.0, t, pid, pos, true);
                    }
                    M.HitBuildings(t, pos, fa, 3.0, 180.0, pw * am * ABIL_BLDG, 99, pid);
                    p.ApplyImpulse(up * 3.0f * p.Mass);
                    M.Fx("boom", pos, 1.1);
                    break;
                }
                case "kev.f":   // FORT TIME
                    M.Fort(t, spot, pw, pid);
                    break;
                // ---------------- BAND-AID BRI
                case "bri.q":   // GROUP HUG
                {
                    foreach (var q in M.Players())
                        if (M.TeamOf(q.PeerId, -1) == t && q.Position.DistanceTo(pos) < 4.5)
                            Heal(q.PeerId, pw);
                    M.HealToys(t, pos, 4.5, pw);
                    M.Fx("tape", pos + up, 2.2);
                    break;
                }
                case "bri.e":   // STICKER SHIELD
                    Shield(target!.PeerId, pw * am, 4.0);
                    Kid(target.PeerId).SlowT = 0.0;
                    M.Fx("tape", target.Position + up, 1.2);
                    break;
                case "bri.r":   // JUICE SPLASH
                {
                    M.ShotFx(pos + up, spot + up * 0.3f, 0.35, "juice");
                    M.Later(0.35, () =>
                    {
                        M.ZoneFx(spot, 3.0, 0.8, "juice");
                        M.Fx("splash", spot + up * 0.4f, 1.4);
                        foreach (var q in M.Players())
                        {
                            int qt = M.TeamOf(q.PeerId, -1);
                            if (Near2(q.Position, spot, 3.0))
                            {
                                if (qt == t)
                                    Heal(q.PeerId, pw * am);
                                else if (qt == 1 - t)
                                    Slow(q.PeerId, 0.75, 2.0);
                            }
                        }
                    });
                    break;
                }
                case "bri.f":   // NOT NAP TIME
                {
                    foreach (var q in M.Players())
                    {
                        if (M.TeamOf(q.PeerId, -1) == t && q.Position.DistanceTo(pos) < 12.0)
                        {
                            double secs = new[] { 4.0, 4.5, 5.0 }[r];
                            HealOver(q.PeerId, pw, secs);
                            Kid(q.PeerId).NonapT = M.Clock + secs;
                        }
                    }
                    M.ZoneFx(pos, 12.0, 1.0, "heal");
                    M.Fx("tape", pos + up * 1.5f, 3.0);
                    break;
                }
                // ---------------- SLINGSHOT SADIE
                case "sadie.q":   // PEA VOLLEY
                {
                    foreach (double a in new[] { -14.0, 0.0, 14.0 })
                    {
                        var dir = fa.Rotated(up, GdMath.DegToRad(a));
                        var tgt = M.FirstInLine(t, pos, dir, 6.0, 0.7, true);
                        Vector3 to = tgt != null ? tgt.Position + up * 0.3f : pos + up * 0.5f + dir * 6.0f;
                        double dur = pos.DistanceTo(to) / 24.0;
                        M.ShotFx(pos + up * 0.5f, to, dur, "pea");
                        if (tgt != null)
                        {
                            var tg = tgt;
                            M.Later(dur, () => AbilityHit(pid, t, tg, pw * am, pos));
                        }
                    }
                    break;
                }
                case "sadie.e":   // HOPSCOTCH
                {
                    p.ApplyImpulse((fa * 8.0f + up * 3.0f) * p.Mass);
                    var d = Kid(pid);
                    d.Next = pw;
                    d.NextT = M.Clock + 3.0;
                    d.NextKb = false;
                    M.Fx("poof", pos, 0.8);
                    break;
                }
                case "sadie.r":   // MARBLE SPILL
                    M.AddZone(new LunchZone { Pos = spot, R = 3.0, T = t, Until = M.Clock + 3.0, Dps = pw * am, By = pid, Slow = 0.6, Kind = "marbles" });
                    break;
                case "sadie.f":   // SUPER SLINGSHOT: the telegraph, then the shot from where she stands
                {
                    M.LineFx(pos + up * 0.05f, pos + fa * 25.0f + up * 0.05f, 0.8, 0.4, "warn");
                    var me = p;
                    M.Later(0.4, () =>
                    {
                        if (!me.Valid || me.Knocked > 0.0)
                            return;
                        Vector3 at = me.Position;
                        var tgt = M.FirstInLine(t, at, fa, 25.0, 0.8, false);
                        Vector3 to = tgt != null ? tgt.Position + up * 0.3f : at + up * 0.5f + fa * 25.0f;
                        double dur = at.DistanceTo(to) / 40.0;
                        M.ShotFx(at + up * 0.5f, to, dur, "rock");
                        if (tgt != null)
                        {
                            var tg = tgt;
                            M.Later(dur, () =>
                            {
                                if (tg.Valid)
                                {
                                    tg.ApplyImpulse((fa * 9.0f + up * 4.0f) * tg.Mass);
                                    tg.Knock(0.6);
                                    M.HitKid(tg, pw * am, t, pid);
                                    M.Fx("boom", tg.Position, 1.0);
                                }
                            });
                        }
                    });
                    break;
                }
                // ---------------- PJ PIP
                case "pip.q":   // PILLOW SMACK
                {
                    var d = Kid(pid);
                    d.Next = pw * am;
                    d.NextT = M.Clock + 4.0;
                    d.NextKb = true;
                    d.Atk = Math.Min(d.Atk, M.Clock);
                    M.Fx("poof", pos + up, 0.6);
                    break;
                }
                case "pip.e":   // SNEAK
                    Kid(pid).SneakT = M.Clock + 3.0;
                    M.Fx("poof", pos, 1.0);
                    break;
                case "pip.r":   // TACKLE
                {
                    Vector3 to = target!.Position - pos;
                    to.Y = 0f;
                    p.ApplyImpulse((to.Normalized() * (float)GdMath.Clamp(to.LengthGd() * 2.2, 4.0, 13.0) + up * 1.5f) * p.Mass);
                    var tg = target;
                    M.Later(0.25, () =>
                    {
                        if (tg.Valid)
                        {
                            M.HitKid(tg, pw * am, t, pid);
                            tg.Knock(0.5);
                            M.Fx("poof", tg.Position, 1.0);
                        }
                    });
                    break;
                }
                case "pip.f":   // PILLOW FIGHT
                {
                    var tg = target!;
                    Vector3 land = tg.Position - (tg.Position - pos).Normalized() * 0.9f;
                    M.Respawn(p, new Vector3(land.X, Math.Max(tg.Position.Y, 1.0f), land.Z));
                    var me = p;
                    Action fn = () =>
                    {
                        if (tg.Valid && me.Valid)
                        {
                            tg.Knock(0.35);
                            M.HitKid(tg, pw * am / 4.0, t, pid);
                            M.Fx("poof", tg.Position + up * 0.5f, 0.8);
                        }
                    };
                    for (int i = 0; i < 4; i++)
                        M.Later(0.3 * i + 0.05, fn);
                    break;
                }
                // ---------------- FIZZY FINN
                case "finn.q":   // SODA GEYSER
                {
                    foreach (var e in M.EnemiesIn(t, pos, fa, 4.5, 50.0))
                    {
                        Vector3 push = e.Position - pos;
                        push.Y = 0f;
                        if (e.IsPlayer)
                        {
                            e.ApplyImpulse((push.Normalized() * 6.0f + up * 2.5f) * e.Mass);
                            M.HitKid(e, pw * am, t, pid);
                        }
                        else
                        {
                            M.HitToy(e.Eid, pw * am, t, pid, pos, true);
                            if (M.HasToy(e.Eid) && M.ToyArm(e.Eid) == "elec")
                                M.StunToy(e.Eid, 2.0);
                        }
                    }
                    M.HitBuildings(t, pos, fa, 4.5, 50.0, pw * am * ABIL_BLDG, 3, pid);
                    M.Fx("splash", pos + fa * 2.0f + up * 0.6f, 1.8);
                    break;
                }
                case "finn.e":   // FIZZ BOMB
                {
                    M.ShotFx(pos + up, spot + up * 0.3f, 0.6, "bottle");
                    M.ZoneFx(spot, 3.0, 1.0, "warn");
                    M.Later(1.0, () =>
                    {
                        M.Fx("boom", spot, 1.4);
                        foreach (var e in M.EnemiesIn(t, spot, GdVec.Forward, 3.0, 180.0))
                        {
                            if (e.IsPlayer)
                                M.HitKid(e, pw * am, t, pid);
                            else
                                M.HitToy(e.Eid, pw * am, t, pid, spot, true);
                        }
                        M.HitBuildings(t, spot, GdVec.Forward, 3.0, 180.0, pw * am * ABIL_BLDG, 3, pid);
                    });
                    break;
                }
                case "finn.r":   // STATIC SOCKS: the 3 nearest enemies
                {
                    var near = M.EnemiesIn(t, pos, fa, 5.0, 180.0);
                    GdSort.Custom(near, (a, b) => a.Position.DistanceTo(pos) < b.Position.DistanceTo(pos));
                    if (near.Count == 0)
                        return "no target";
                    for (int i = 0; i < Math.Min(3, near.Count); i++)
                    {
                        var e = near[i];
                        M.ShotFx(pos + up * 0.8f, e.Position + up * 0.4f, 0.08, "zap");
                        if (e.IsPlayer)
                            M.HitKid(e, pw * am, t, pid);
                        else
                        {
                            M.HitToy(e.Eid, pw * am, t, pid, pos, false);
                            if (M.HasToy(e.Eid) && M.ToyArm(e.Eid) == "elec")
                                M.StunToy(e.Eid, 2.0);
                        }
                    }
                    break;
                }
                case "finn.f":   // VOLCANO PROJECT
                    M.AddZone(new LunchZone { Pos = spot, R = 3.0, T = t, Until = M.Clock + 5.0, Dps = pw * am, By = pid, Kind = "volcano", Toss = true });
                    break;
                // ---------------- BUILDER BEA
                case "bea.q":   // GLUE PUDDLE
                {
                    var at = pos + fa * 4.0f;
                    M.AddZone(new LunchZone { Pos = new Vector3(at.X, 0, at.Z), R = 2.5, T = t, Until = M.Clock + 5.0, Dps = pw * am, By = pid, Slow = 0.45, Kind = "glue", Ground = true });
                    break;
                }
                case "bea.e":   // BLOCK TURRET
                    M.Turret(t, spot, pw * am, pid, r >= 3 ? 3 : 2);
                    break;
                case "bea.r":   // RALLY
                    M.Rally(t, pos, 8.0, pw / 100.0, 5.0);
                    M.Fx("tape", pos + up * 1.2f, 2.0);
                    break;
                case "bea.f":   // BIG BLOCK BUDDY
                    M.Golem(t, pos, pw, new[] { 40.0, 50.0, 60.0 }[r], pid);
                    break;
                // ---------------- BUBBLES BO
                case "bo.q":   // BUBBLE TRAP
                {
                    var tgt = M.FirstInLine(t, pos, fa, 12.0, 0.8, false);
                    Vector3 to = tgt != null ? tgt.Position + up * 0.5f : pos + up * 0.8f + fa * 12.0f;
                    double dur = pos.DistanceTo(to) / 11.0;
                    M.ShotFx(pos + up * 0.8f, to, dur, "bubble");
                    if (tgt != null)
                    {
                        var tg = tgt;
                        M.Later(dur, () => M.FloatKid(tg, pw, t, pid));
                    }
                    break;
                }
                case "bo.e":   // BUBBLE BOOST
                    Haste(target!.PeerId, pw / 100.0, 3.0);
                    Kid(target.PeerId).SlowT = 0.0;
                    Kid(target.PeerId).PopT = M.Clock + 3.0;
                    M.Fx("splash", target.Position + up, 0.8);
                    break;
                case "bo.r":   // SUDS
                    M.AddZone(new LunchZone { Pos = spot, R = 4.0, T = t, Until = M.Clock + 3.0, Dps = pw * am / 3.0, By = pid, Slow = 0.65, Kind = "suds", AllyHaste = 0.15 });
                    break;
                // ---------------- WOOF WES (the pets: the mode)
                case "wes.q":   // FETCH!
                {
                    var tg = target ?? M.TargetAtAim(t, pos, fa, 12.0, 20.0);
                    if (tg != null && !(tg.IsPlayer || M.HasToy(tg.Eid)))
                        tg = null;
                    return M.PetFetch(pid, tg, spot, pw * am);
                }
                case "wes.e":   // GOOD BOY!
                    return M.PetTreat(pid, pw, new[] { 0.2, 0.25, 0.3, 0.35 }[r]);
                case "wes.r":   // GOOD AS NEW
                    return M.PetRaise(pid, (int)pw, pos);
                case "wes.f":   // THE WHOLE STREET'S DOGS
                {
                    var tg2 = target ?? KidAtAim(p, 1 - t, 14.0, 30.0);
                    return M.PetUlt(pid, pw, new[] { 2, 3, 4 }[r], tg2);
                }
                case "bo.f":   // GIANT BUBBLE
                {
                    bool any = false;
                    foreach (var q in M.Players())
                    {
                        if (M.TeamOf(q.PeerId, -1) == 1 - t && q.Knocked <= 0.0 && Near2(q.Position, spot, 4.0))
                        {
                            M.FloatKid(q, pw, t, pid);
                            any = true;
                        }
                    }
                    M.ZoneFx(spot, 4.0, 0.8, "bubble");
                    if (!any)
                        M.Fx("splash", spot + up, 1.5);
                    break;
                }
                default:
                    return "not built";
            }
            return "";
        }
    }
}

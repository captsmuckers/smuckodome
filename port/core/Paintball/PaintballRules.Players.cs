using System;
using System.Numerics;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>
    /// The server shot (paintball.gd:858-897 _fire: rays, lag compensation, tracers) stays in Unity (PC PB-12); the
    /// player tick calls it through this.
    /// </summary>
    public interface IPbFire
    {
        void Fire(PbBody p, PbPlayer s, GunStats wd);
    }

    /// <summary>
    /// scripts/modes/paintball.gd part C (card P4-PB-04): per-player state. 654-788 _tick_players (buttons, ADS blend,
    /// input buffer, sprint / raise, slide and dive, speed mods, staged reload, fire, bloom, regen, the kiddie pool),
    /// 820-831 _heal, 1024-1077 _damage / _eliminate, 1248-1273 _take. The body goes in and out as PbBody (see
    /// PaintballTypes.cs); impulses, angular velocity, knock-downs and respawns are PbState.Log calls.
    /// Golden: port/golden/paintball_rules/players.json.
    /// </summary>
    public static partial class PaintballRules
    {
        static Vector3 F3(Vector3 v, double k) => v * (float)k;

        /// <summary>weapon_feel.gd:138-147 buf_press / buf_want / buf_take on the player's ordered "buf" dict.</summary>
        static bool BufWant(GdDict<string, double> buf, string action, double now)
            => buf.Has(action) && now - buf[action] <= WeaponFeel.BufferT;

        /// <summary>
        /// paintball.gd:654-786 _tick_players. input(pid) = the tick's (b, m) for that player (absent: (0, zero)).
        /// (The world-button filter 655-656 runs in the Unity mode before this.)
        /// stale(pid): for how many ticks that input is only the last one said again, because nothing newer has come (null: never). A trigger
        /// held in such an input may long be up: it starts no further ball. A tap of 0.08 s whose release came 0.04 s late fired two, and
        /// the one who tapped had seen one (2026-12-23). Held for real, the ball comes with the next input and the one after it sooner.
        /// </summary>
        public const int StaleTicks = 2;
        /// <summary>See <see cref="StaleTicks"/>.</summary>
        public static void TickPlayers(PbState s, double dt, Func<int, (int B, Vector2 M)> input, GodotGlobalRandom g, IPbFire fire,
            Func<int, int>? stale = null)
        {
            double clock = s.Clock;
            foreach (var p in Players(s))
            {
                int pid = p.Pid;
                var ps = Ps(s, pid);
                var inp = input(pid);
                int b = inp.B;
                int prev = s.PrevB.Get(pid, 0);
                int pressed = b & ~prev;
                int released = prev & ~b;
                s.PrevB[pid] = b;
                if ((released & 2) != 0 && !s.Out.Get(pid, false))
                    PaintballCodec.TellCount(s, p, ps, 0);   // (the trigger came up: the shooter's client checks its shot count)
                if (s.Out.Get(pid, false))
                {
                    p.FaceAim = false;   // (button_mask: _tick_balloons, the throw cooldown)
                    if (p.Mods.Has("speed") || p.Mods.Has("grip"))
                        p.Mods = new GdDict<string, double>();
                    if (s.OutT.Has(pid))
                    {
                        s.OutT[pid] = s.OutT[pid] - dt;
                        if (s.OutT[pid] <= 0.0)
                        {
                            s.OutT.Remove(pid);
                            Vector3 where = DeckPoint(s, p.Pos.Z < 0 ? -1.0 : 1.0, g);
                            s.Log.Add(new PbCall("respawn", pid, where));
                            p.Pos = where;
                        }
                    }
                    continue;
                }
                p.ButtonMask = ~ButtonsMine;
                p.FaceAim = p.Knocked <= 0.0;
                var wd = Guns.W(ps.W);
                ps.Cd = Math.Max(ps.FireWaits ? -wd.Cd : -dt, ps.Cd - dt);   // (may dip below 0 by a tick: the fire rate doesn't round down to ticks; further while a ball waits for a new input)
                ps.SlideCd = Math.Max(0.0, ps.SlideCd - dt);
                ps.DiveCd = Math.Max(0.0, ps.DiveCd - dt);
                var hv = new Vector3(p.Vel.X, 0f, p.Vel.Z);
                Vector2 mv = inp.M;
                ps.Ads = (b & (4 | 64)) != 0 && p.Knocked <= 0.0;
                // (game feel 2026-12-07, weapon_feel.gd: the sights blend in over the class's ads_in, out over ads_out; the
                // input buffer keeps an early trigger / reload press for BUFFER_T; firing ends a sprint, and the first
                // shot after one waits for the marker to come up: the class's "raise")
                ps.AdsK = WeaponFeel.AdsStep(ps.AdsK ?? 0.0, ps.Ads, WeaponFeel.Paintball, ps.W, dt);
                ps.Buf ??= new GdDict<string, double>();
                var buf = ps.Buf;
                if ((pressed & 2) != 0)
                    buf["fire"] = clock;
                if ((pressed & 128) != 0)
                    buf["reload"] = clock;
                if ((b & 2) != 0)
                    ps.Nosprint = clock + 0.35;
                bool crouchHeld = (b & 256) != 0;
                bool wasRun = ps.Run ?? false;
                ps.Sprint = (b & 16) != 0 && mv.LengthGd() > 0.3 && !ps.Ads && !crouchHeld && clock >= (ps.Nosprint ?? -9.0);
                if (wasRun && !ps.Sprint)
                    ps.Raise = Math.Max(ps.Raise ?? 0.0, WeaponFeel.Cls(WeaponFeel.Paintball, ps.W).Raise);
                else if (ps.Sprint && !wasRun && ps.Rl > 0.0)
                    ps.Rl = 0.0;   // (a run cancels what's left of a reload: paint already in stays in)
                ps.Run = ps.Sprint;
                ps.Raise = Math.Max(0.0, (ps.Raise ?? 0.0) - dt);
                // Slide: crouch while sprinting. Jump mid-slide: a dive (the old ragdoll dodge).
                if (ps.Slide > 0.0)
                {
                    ps.Slide = Math.Max(0.0, ps.Slide - dt);
                    if ((pressed & 1) != 0 && ps.DiveCd <= 0.0)
                    {
                        Vector3 d3 = hv.LengthGd() > 1.0 ? hv.Normalized() : p.AimFlat;
                        s.Log.Add(new PbCall("imp", pid, F3(F3(d3, 6.0) + F3(GdVec.Up, 3.0), p.Mass)));
                        p.AngVel += F3(d3.Cross(GdVec.Down), 4.0);
                        s.Log.Add(new PbCall("knock", pid, 0.55));
                        ps.Slide = 0.0;
                        ps.DiveCd = DiveCd;
                        s.Dives[pid] = s.Dives.Get(pid, 0) + 1;
                    }
                }
                else if ((pressed & 256) != 0 && (b & 16) != 0 && hv.LengthGd() > 5.5 && ps.SlideCd <= 0.0 && p.Knocked <= 0.0)
                {
                    ps.Slide = SlideTime;
                    ps.SlideCd = SlideCd;
                    s.Log.Add(new PbCall("imp", pid, F3(F3(hv.Normalized(), 3.5), p.Mass)));
                    s.Dives[pid] = s.Dives.Get(pid, 0) + 1;
                }
                ps.Crouch = crouchHeld || ps.Slide > 0.0;
                // Speed: aiming / crouching slow you down; firing or aiming cancels the sprint.
                double k = 1.0;
                bool firedRecently = clock - ps.Bt < 0.3 || clock < (ps.Nosprint ?? -9.0);
                if (ps.Slide > 0.0)
                {
                    if (p.Mods.Get("grip", 1.0) != 0.1)
                    {
                        p.Mods = new GdDict<string, double>();
                        p.Mods["speed"] = 0.2;
                        p.Mods["grip"] = 0.1;
                    }
                }
                else
                {
                    if (ps.Ads)
                        k *= AdsSpeed;
                    if (crouchHeld)
                        k *= CrouchSpeed;
                    if ((b & 16) != 0 && (ps.Ads || crouchHeld || firedRecently))
                    {
                        k /= Profiles.Move["shooter"].Sprint;
                        ps.Sprint = false;
                    }
                    if (Math.Abs(k - 1.0) < 0.001)
                    {
                        if (p.Mods.Has("speed") || p.Mods.Has("grip"))
                            p.Mods = new GdDict<string, double>();
                    }
                    else if (p.Mods.Get("speed", 1.0) != k || p.Mods.Has("grip"))
                    {
                        p.Mods = new GdDict<string, double>();
                        p.Mods["speed"] = k;
                    }
                }
                // Reload: R, or on its own when the magazine runs dry. Staged (weapon_feel.gd STAGES): the paint counts
                // when the hopper goes back on (the "in" share of the time); a run or a new weapon cancels the rest.
                if (ps.Rl > 0.0)
                {
                    ps.Rl = ps.Rl - dt;
                    if (!(ps.RlInDone ?? true) && wd.Reload - ps.Rl >= (ps.RlIn ?? 0.0))
                    {
                        ps.RlInDone = true;
                        int need = wd.Mag - ps.Mag;
                        int take = Math.Min(need, ps.Res);
                        ps.Mag = ps.Mag + take;
                        ps.Res = ps.Res - take;
                    }
                    if (ps.Rl <= 0.0)
                        ps.Rl = 0.0;
                }
                else if (ps.Res > 0 && ps.Mag < wd.Mag && (BufWant(buf, "reload", clock) || ps.Mag == 0))
                {
                    buf.Remove("reload");
                    ps.Rl = wd.Reload;
                    ps.RlIn = WeaponFeel.ReloadPlanFor(WeaponFeel.Paintball, ps.W, wd.Reload).In;
                    ps.RlInDone = false;
                    s.Reloads += 1;
                }
                // Fire: hold LMB / RT (a tap a moment early is buffered).
                bool fresh = BufWant(buf, "fire", clock);
                bool unsure = !fresh && (b & 2) != 0 && stale != null && stale(pid) >= StaleTicks;
                ps.FireWaits = unsure && ps.Cd <= 0.0;
                if (!ps.FireWaits && ((b & 2) != 0 || fresh) && ps.Cd <= 0.0 && (ps.Raise ?? 0.0) <= 0.0)
                {
                    if (ps.Rl <= 0.0 && p.Knocked <= 0.0 && !p.InVehicle && ps.Mag > 0)
                    {
                        buf.Remove("fire");
                        fire.Fire(p, ps, wd);
                    }
                    else if (fresh)
                    {
                        buf.Remove("fire");
                        PaintballCodec.TellCount(s, p, ps, ps.Rl > 0.0 ? 2 : (p.Knocked > 0.0 ? 1 : 4));
                    }
                }
                // Bloom decays once you let off.
                if (clock - ps.Bt > Guns.BloomHold)
                    ps.Bloom = Math.Max(0.0, ps.Bloom - Guns.BloomDecay * dt);
                // Paint health comes back after a quiet moment.
                ps.Regen = false;
                if (ps.Hp < Guns.Hp && clock - ps.Hurt > RegenDelay)
                {
                    ps.Hp = Math.Min(Guns.Hp, ps.Hp + RegenRate * dt);
                    ps.Regen = true;
                }
                // (Reserve paint: hold LMB on your base's paint bucket, on_hold; a paint jug.)
                // Kiddie pool: washes paint off (heals)
                if (s.Map!.Pool.HasValue)
                {
                    Vector3 pool = s.Map.Pool.Value;
                    bool inPool = new Vector2(p.Pos.X - pool.X, p.Pos.Z - pool.Z).LengthGd() < s.Map.PoolR - 0.2 && p.Pos.Y < 1.6;
                    if (inPool && ps.Hp < Guns.Hp)
                        Heal(s, p, PoolHeal * dt, false);
                }
            }
        }

        /// <summary>paintball.gd:820-829 _heal.</summary>
        public static void Heal(PbState s, PbBody p, double amount, bool fx = true)
        {
            var ps = Ps(s, p.Pid);
            if (ps.Hp >= Guns.Hp || s.Overtime)
                return;
            ps.Hp = Math.Min(Guns.Hp, ps.Hp + amount);
            if (fx)
            {
                s.Log.Add(new PbCall("all", "_c_wash", new object?[] { p.Eid }));
                s.Log.Add(new PbCall("fx", "splash", p.Pos + F3(GdVec.Up, 0.3), 0.6));
            }
        }

        /// <summary>paintball.gd:1024-1044 _damage (by null = no shooter).</summary>
        public static void Damage(PbState s, PbBody q, PbBody? by, double dmg, Vector3 dir, bool head, GunStats wd, GodotGlobalRandom g)
        {
            var qs = Ps(s, q.Pid);
            int bpid = by != null ? by.Pid : 0;
            qs.Hp = qs.Hp - dmg;
            qs.Hurt = s.Clock;
            s.Painted[q.Pid] = s.Painted.Get(q.Pid, 0) + 1;
            s.Tags[bpid] = s.Tags.Get(bpid, 0) + 1;
            s.DmgBy[bpid] = s.DmgBy.Get(bpid, 0.0) + dmg;
            if (by != null && s.Teams.Has(bpid) && by.Team != q.Team)
                s.RoundDmg[s.Teams[bpid]] += dmg;
            if (head)
                s.Heads[bpid] = s.Heads.Get(bpid, 0) + 1;
            s.HitsLanded += 1;
            Vector3 push = new Vector3(dir.X, 0f, dir.Z).Normalized();
            if (by != null)
                PaintballCodec.HurtNote(s, q.Pid, by.Pos, (int)GdMath.RoundI(dmg));
            if (qs.Hp <= 0.0)
                Eliminate(s, q, bpid, head, g);
            else
                s.Log.Add(new PbCall("imp", q.Pid, F3(F3(F3(push, wd.Push) + F3(GdVec.Up, 0.3), q.Mass), 0.25)));
            s.BoardDirty = true;
        }

        /// <summary>paintball.gd:1047-1072 _eliminate (global randf_range for the push and the spin).</summary>
        public static void Eliminate(PbState s, PbBody q, int by, bool head, GodotGlobalRandom g)
        {
            int pid = q.Pid;
            var qs = Ps(s, pid);
            qs.Hp = 0.0;
            qs.Rl = 0.0;
            s.Out[pid] = true;
            q.Eliminated = true;
            s.OutT[pid] = OutToDeck;
            double px = g.RandfRange(-1, 1);
            double pz = g.RandfRange(-1, 1);
            Vector3 push = new Vector3((float)px, 0f, (float)pz).Normalized();
            PbBody? bp = s.Bodies.Has(by) ? s.Bodies[by] : null;
            if (bp != null && !bp.Dead)
                push = new Vector3(q.Pos.X - bp.Pos.X, 0f, q.Pos.Z - bp.Pos.Z).Normalized();
            s.Log.Add(new PbCall("imp", pid, F3(F3(push, 6.0) + F3(GdVec.Up, 5.0), q.Mass)));
            double ax = g.RandfRange(-6, 6);
            double az = g.RandfRange(-6, 6);
            q.AngVel += new Vector3((float)ax, 0f, (float)az);
            s.Log.Add(new PbCall("knock", pid, 2.0));
            q.Mods = new GdDict<string, double>();
            q.ButtonMask = -1;
            q.FaceAim = false;
            if (by != 0)
                s.OutsBy[by] = s.OutsBy.Get(by, 0) + 1;
            s.Deaths[pid] = s.Deaths.Get(pid, 0) + 1;
            int bw = by != 0 && s.Pl.Has(by) ? Array.IndexOf(Guns.Ids, Ps(s, by).W) : 0;
            s.Log.Add(new PbCall("all", "_c_feed", new object?[] { by, pid, bw, head, s.Teams.Get(by, -1), s.Teams.Get(pid, -1) }));
            s.NetBytes += 30;
            s.BoardDirty = true;
        }

        /// <summary>paintball.gd:1248-1273 _take: a jug or a weapon; false = nothing changed.</summary>
        public static bool Take(PbState s, PbBody p, string kind)
        {
            var ps = Ps(s, p.Pid);
            if (kind == "jug")
            {
                var wd = Guns.W(ps.W);
                if (ps.Res >= wd.Reserve)
                    return false;
                ps.Res = wd.Reserve;
                s.Log.Add(new PbCall("fx", "splash", p.Pos, 0.6));
                return true;
            }
            if (!Guns.Weapons.ContainsKey(kind))
                return false;
            var nd = Guns.W(kind);
            if (ps.W == kind && ps.Res >= nd.Reserve)
                return false;
            ps.W = kind;
            ps.Mag = nd.Mag;
            ps.Res = nd.Reserve;
            ps.Rl = 0.0;
            ps.Bloom = 0.0;
            s.Log.Add(new PbCall("fx", "poof", p.Pos, 0.6));
            return true;
        }
    }
}

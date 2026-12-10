using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd bots (card P4-NS-05): bot_input 3006-3033 (roles: gunner, shopper, builder), _bot_press
    /// 3036-3061, _bot_shop_pick 3064-3077, _bot_gun 3080-3104, _bot_catch 3107-3143 (arc prediction of enemy shots),
    /// _bot_build 3146-3193, unstuck_allowed 3196-3200. BotBrain calls go through ISiegeBrain, world buttons and the
    /// bucket's shape query through ISiegeWorld; global randf (shop timer, catch pick) through g.
    /// </summary>
    public static class SiegeBots
    {
        /// <summary>neighbor_siege.gd:3006-3033 bot_input</summary>
        public static SgBotInput BotInput(SgState s, ISiegeWorld w, ISiegeBrain brain, int pid, GodotGlobalRandom g)
        {
            var p = PlayerOf(s, pid);
            int t = s.Teams.Get(pid, -1);
            if (p == null || t < 0 || s.Winner >= 0 || p.Knocked > 0.0)
                return SgBotInput.None;
            var bm = brain.Mem(pid);
            var crew = new List<SgPlayer>();
            foreach (var q in s.Players)
                if (q.Team == t)
                    crew.Add(q);
            var c = s.Cats[t];
            // The gunner: the first player on the team who is a bot, unless a person already mans it.
            var mine = brain.Driven(crew);
            var gunnerBot = mine.Count > 0 ? mine[0] : p;
            bool gunnerFree = c.Gunner == 0 || c.Gunner == pid || PlayerOf(s, c.Gunner) == null;
            if (s.BuildT <= 0.0 && ReferenceEquals(gunnerBot, p) && gunnerFree)
                return BotGun(s, w, brain, p, bm, t);
            if (c.Gunner == pid)
                return new SgBotInput { M = Vector2.Zero, B = brain.Press(bm, 8, true) };   // (not my job any more: get off)
            // Shopper: the second bot (or the gunner's mate) spends the allowance now and then.
            if (s.BuildT <= 0.0 && JobOf(bm) == "" && s.Clock > GdVar.Float(bm.Get("shop_t", 0.0)))
            {
                bm["shop_t"] = s.Clock + g.RandfRange(4.0, 8.0);
                string bid = BotShopPick(s, t);
                int at = mine.IndexOf(p);
                if (bid != "" && (at == 1 || mine.Count <= 2) && at != 0)
                    bm["job"] = bid;
            }
            if (JobOf(bm) != "")
            {
                var r = BotPress(s, w, brain, p, bm, JobOf(bm));
                if (!r.Empty)
                    return r;
            }
            return BotBuild(s, w, brain, p, bm, t, g);
        }

        static SgPlayer? PlayerOf(SgState s, int pid)
        {
            foreach (var q in s.Players)
                if (q.Pid == pid)
                    return q;
            return null;
        }

        /// <summary>str(bm.get("job", ""))</summary>
        static string JobOf(GdDict<string, object?> bm) => GdVar.Str(bm.Get("job", ""));

        static SgBotInput Move(Vector2 m, int b) => new SgBotInput { M = m, B = b };

        /// <summary>neighbor_siege.gd:3036-3061 _bot_press: walk up to a world button and press it (Empty when done).</summary>
        public static SgBotInput BotPress(SgState s, ISiegeWorld w, ISiegeBrain brain, SgPlayer p, GdDict<string, object?> bm, string bid)
        {
            string key = SiegeRules.BKey(bid);
            Vector3 spot = w.SpotFor(key);
            if (p.Held != null)
                return Move(Vector2.Zero, 0);
            if (GdVar.Float(bm.Get("job_since", -1.0)) < 0.0)
                bm["job_since"] = s.Clock;
            if (s.Clock - GdVar.Float(bm["job_since"]) > 12.0 || !spot.IsFinite())
            {
                bm.Remove("job");
                bm["job_since"] = -1.0;
                return SgBotInput.None;
            }
            // Stand in front of it (where a person would: the press needs sight of its face), aim, press once.
            if (new Vector2(spot.X - p.Pos.X, spot.Z - p.Pos.Z).LengthGd() < 0.6)
            {
                if (s.Clock >= GdVar.Float(bm.Get("press_t", 0.0)))
                {
                    bm["press_t"] = s.Clock + 0.5;
                    w.AimAt(p.Pid, key);
                    string why = w.Press(p.Pid, "m", bid);
                    w.AimAt(p.Pid, "");
                    if (why != "sight" && why != "range" && why != "rate")
                    {
                        bm.Remove("job");
                        bm["job_since"] = -1.0;
                        return SgBotInput.None;
                    }
                }
                return Move(Vector2.Zero, 0);
            }
            var st = brain.Steer(p, spot, 0.3);
            return Move(st.M, st.B);
        }

        /// <summary>neighbor_siege.gd:3064-3077 _bot_shop_pick ("" = save up)</summary>
        public static string BotShopPick(SgState s, int t)
        {
            int want = -1;
            if (!s.Owned[t].Has("reload"))
                want = 1;
            else if (!s.Owned[t].Has("spiked"))
                want = 2;
            else if (s.Hp[t] < SiegeRules.TowerHp - SiegeRules.PatchHp && (int)s.Owned[t].Get("patch", 0) < SiegeRules.PatchMax)
                want = 0;
            if (want >= 0)
                return s.Money[t] >= SiegeRules.UpgCost(s, t, want) + 5 ? GdFormat.F("upg.%d.%d", (long)t, (long)want) : "";
            for (int i = SiegeRules.Shop.Length - 1; i >= 0; i--)
                if (s.Money[t] >= SiegeRules.Shop[i].Cost + 5)
                    return GdFormat.F("shop.%d.%d", (long)t, (long)i);
            return "";
        }

        static SgBotInput BotGun(SgState s, ISiegeWorld w, ISiegeBrain brain, SgPlayer p, GdDict<string, object?> bm, int t)
        {
            var c = s.Cats[t];
            if (c.Gunner != p.Pid)
            {
                if (p.Held != null)
                    return Move(Vector2.Zero, 0);
                string lid = GdFormat.F("gun.%d", (long)t);
                bm["job"] = lid;
                var r = BotPress(s, w, brain, p, bm, lid);
                return !r.Empty ? r : Move(Vector2.Zero, 0);
            }
            // On the post: pick an aim point on their tower (a new error after each shot), steer the ring there.
            if (!bm.Has("aim_pt") || GdVar.Int(bm.Get("aim_shot", -1L)) != s.Shots.Get(p.Pid, 0))
            {
                bm["aim_shot"] = s.Shots.Get(p.Pid, 0);
                bm["aim_pt"] = SiegeRules.TowerPos(1 - t) + brain.AimError(p.Pid, 4.0);
                bm["aim_wait"] = s.Clock + brain.Reaction(p.Pid);
            }
            Vector3 tgt = SiegeRules.ClampTgt(t, (Vector3)bm["aim_pt"]!);
            Vector3 d = tgt - c.Tgt;
            d.Y = 0f;
            var m = Vector2.Zero;
            if (d.LengthGd() > 0.15)
                m = new Vector2(d.X, d.Z).Normalized() * (float)GdMath.Clamp(d.LengthGd() / 1.5, 0.15, 1.0);
            bool ready = d.LengthGd() <= 0.4 && SiegeRules.AimSettled(s, t) && c.Cd <= 0.0 && c.Swing <= 0.0
                && s.Clock > GdVar.Float(bm["aim_wait"]) && SiegeRules.Bucket(s, w, t, SiegeRules.Yaw(s, t)).Count > 0;
            return Move(m, brain.Press(bm, 4, ready));
        }

        /// <summary>_bot_catch 3107-3143: an enemy shot coming down within reach in the next ~0.8 s.</summary>
        static SgBotInput BotCatch(SgState s, SgPlayer p, GdDict<string, object?> bm, int t, GodotGlobalRandom g)
        {
            if (p.Held != null || s.BuildT > 0.0)
                return SgBotInput.None;
            Vector3 chest = p.Pos + GdVec.Up * 0.3f;
            var gv = new Vector3(0f, (float)-SiegeRules.Gravity, 0f);
            foreach (var f in s.Flying)
            {
                var b = f.Body;
                if (f.Team == t)
                    continue;
                Vector3 v = b.Vel;
                double bestD = 1e9;
                Vector3 bestAt = Vector3.Zero;
                double tau = 0.0;
                while (tau < 0.8)
                {
                    Vector3 at = b.Pos + v * (float)tau + gv * (float)(0.5 * tau * tau);
                    double dd = at.DistanceTo(chest);
                    if (dd < bestD)
                    {
                        bestD = dd;
                        bestAt = at;
                    }
                    tau += 0.05;
                }
                if (bestD > 2.5)
                    continue;
                Vector3 away = chest - bestAt;
                away.Y = 0f;
                if (b.Boom)
                    return Move(new Vector2(away.X, away.Z).Normalized(), 0);
                string key = GdFormat.F("catch%d", (long)b.Eid);
                if (!bm.Has(key))
                {
                    double sk = GdVar.Float(bm["_sk"]);
                    bm[key] = sk > 0.5 && g.Randf() < sk * 0.8;
                }
                if (!GdVar.Truthy(bm[key]))
                    continue;
                Vector3 from = -new Vector3(v.X, 0f, v.Z);
                Vector3 aim = from.LengthGd() > 0.5 ? from.Normalized() : p.AimFlat;
                var mv = new Vector2(-away.X, -away.Z);
                mv = mv.LengthGd() > 0.2 ? mv.LimitLength(1.0) : Vector2.Zero;
                return new SgBotInput { M = mv, A = aim, B = bestD < 1.8 ? 2 : 0 };
            }
            return SgBotInput.None;
        }

        static SgBotInput BotBuild(SgState s, ISiegeWorld w, ISiegeBrain brain, SgPlayer p, GdDict<string, object?> bm, int t, GodotGlobalRandom g)
        {
            var held = p.Held;
            var caught = BotCatch(s, p, bm, t, g);
            if (!caught.Empty)
                return caught;
            Vector3 tower = SiegeRules.TowerPos(t);
            if (held != null && held.FortTeam.HasValue && held.FortTeam.Value == t && !held.HasSlot)
            {
                if (SiegeRules.FreeSlot(s, t) < 0)
                    return Move(Vector2.Zero, 0);   // hut is full: put it down
                if (SiegeRules.AtTower(s, t, p.Pos, SiegeRules.SnapR - 0.6))
                    return Move(Vector2.Zero, 2 | brain.Press(bm, 8, true));
                var st = brain.Steer(p, tower + new Vector3((float)(SiegeRules.F(t) * 0.7), 0f, 0f), SiegeRules.SnapR - 0.8);
                return Move(st.M, 2 | st.B);
            }
            if (held != null)
                return Move(Vector2.Zero, 0);
            // BRACE when half the hut is gone (after the build).
            if (s.BuildT <= 0.0 && s.BraceCd[t] <= 0.0 && SiegeRules.FreeSlotCount(s, t) >= SiegeRules.Slots.Length / 2)
            {
                bm["job"] = GdFormat.F("brace.%d", (long)t);
                return Move(Vector2.Zero, 0);
            }
            if (SiegeRules.FreeSlot(s, t) < 0)
            {
                // Hut done: hang about near the tower (between it and the fence: the shots come from there).
                var st2 = brain.Steer(p, tower + new Vector3((float)(SiegeRules.F(t) * 3.0), 0f, (float)((GdVar.Float(bm["_sk"]) - 0.5) * 6.0)), 1.0);
                return Move(st2.M, st2.B);
            }
            // The nearest loose fort piece of ours that a teammate isn't already carrying.
            SgPiece? best = null;
            double bd = 1e9;
            foreach (var e in s.Entities)
            {
                if (!e.FortTeam.HasValue || e.FortTeam.Value != t)
                    continue;
                if (e.ShieldMeta || e.HasSlot || e.Freeze || e.Grabbers > 0)
                    continue;
                if (Math.Abs(e.Pos.X) < 1.0 || e.Pos.X * SiegeRules.F(t) > 0.0 || e.Pos.Y < -2.0)
                    continue;
                double dd = e.Pos.DistanceTo(p.Pos);
                if (dd < bd)
                {
                    bd = dd;
                    best = e;
                }
            }
            if (best == null)
            {
                var st3 = brain.Steer(p, tower + new Vector3((float)(SiegeRules.F(t) * 3.0), 0f, 2f), 1.0);
                return Move(st3.M, st3.B);
            }
            Vector3 to = best.Pos - p.Pos;
            to.Y = 0f;
            if (to.LengthGd() < 1.3)
                return new SgBotInput { M = new Vector2(to.X, to.Z).Normalized() * 0.25f, A = (to.Normalized() + new Vector3(0f, -0.4f, 0f)).Normalized(), B = 2 };
            var st4 = brain.Steer(p, best.Pos, 1.0);
            return Move(st4.M, st4.B);
        }

        /// <summary>neighbor_siege.gd:3196-3200 unstuck_allowed ("" = allowed)</summary>
        public static string UnstuckAllowed(SgState s, SgPlayer p)
        {
            foreach (var c in s.Cats)
                if (c.Gunner == p.Pid)
                    return "You're on the catapult: press Use to get off first.";
            return "";
        }
    }
}

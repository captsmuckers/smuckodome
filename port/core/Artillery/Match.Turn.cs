using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Artillery
{
    /// <summary>The turn machine of games/artillery/game.gd:566-985 (card P4-ART-03): round_tick phases, the world step,
    /// drowning and damage, the active unit's controls, firing, blasts, and the turn end / next turn / rotation
    /// (game.gd:887-985: ported here too because round_tick's settle phase needs them; P4-ART-04 keeps the
    /// ctl/pick/fix requests, the state packing and the results).</summary>
    public sealed partial class Match
    {
        /// <summary>game.gd:566-606 round_tick.</summary>
        public void RoundTick(double dt)
        {
            if (!_started)
                StartMatch();
            Lab?.Tick(dt);
            if (TPhase == "over")
                return;
            StepWorld(dt);
            switch (TPhase)
            {
                case "start":
                    PhaseT -= dt;
                    if (PhaseT <= 0.0)
                    {
                        TPhase = "aim";
                        PhaseT = GdVar.Float(Opt("turn_time"));
                    }
                    break;
                case "aim":
                case "retreat":
                {
                    PhaseT -= dt;
                    Control(dt);
                    var u = UnitById(Active);
                    if (u == null || !u.Alive || u.Hp <= 0)
                    {
                        ToSettle();
                    }
                    else if (PhaseT <= 0.0)
                    {
                        if (TPhase == "aim" && Charge >= 0.0)
                            Fire();   // (time ran out mid-charge: it goes off at that power)
                        else if (TPhase == "retreat" || !Fired)
                            ToSettle();
                        else
                            ToRetreat();
                    }
                    break;
                }
                case "settle":
                {
                    _settleT -= dt;
                    bool rest = Shots.Count == 0;
                    foreach (var u in Units)
                    {
                        if (!u.AtRest())
                            rest = false;
                    }
                    foreach (var p in Props)
                    {
                        if (p.Alive && (p.Fuse >= 0.0 || p.Vy != 0.0))
                            rest = false;
                    }
                    if ((rest && _settleT < SettleMax - SettleMin) || _settleT <= 0.0)
                        EndTurn();
                    break;
                }
            }
            _snapT += 1;
            if (_snapT >= 2)   // 30 Hz
            {
                _snapT = 0;
                Host.SendState();
            }
        }

        /// <summary>game.gd:610-613 _to_retreat.</summary>
        void ToRetreat()
        {
            TPhase = "retreat";
            PhaseT = GdVar.Float(Opt("retreat"));
            Charge = -1.0;
        }

        /// <summary>game.gd:616-630 _to_settle.</summary>
        void ToSettle()
        {
            if ((TPhase == "aim" || TPhase == "retreat") && ActiveSq >= 0 && ActiveSq < Squads.Count)
            {
                int opid = Squads[ActiveSq].Pid;
                if (PhaseT <= 0.0 && !_turnInput && !IsAi(opid))   // (the turn clock ran out)
                {
                    _idle[opid] = true;   // a whole turn with nothing pressed: the bot plays their turns until they press
                    Host.LogLine(GdFormat.F("Artillery: %s pressed nothing this turn: their squad is on autopilot", Host.PNameOf(opid)));
                }
            }
            TPhase = "settle";
            _settleT = SettleMax;
            Charge = -1.0;
            _bot = null;
            var u = UnitById(Active);
            if (u != null)
                u.Jet = false;
            _aliveAtSettle = AliveSquads();
        }

        /// <summary>game.gd:633-661 _step_world: physics for everything that moves (every tick, whatever the phase).</summary>
        void StepWorld(double dt)
        {
            var uAct = TPhase == "aim" || TPhase == "retreat" ? UnitById(Active) : null;
            foreach (var u in Units)
            {
                if (!u.Alive)
                    continue;
                int dir = 0;
                var thrust = Vector2.Zero;
                if (u == uAct && Charge < 0.0)
                {
                    var c = Ctl.Get(Squads[u.Squad].Pid, null!);
                    dir = c != null ? c.Dir : 0;
                    thrust = new Vector2(dir, ((c != null ? c.B : 0) & 1) != 0 ? 1.0f : 0.0f);
                }
                int fall = Sim.StepUnit(Terrain, u, dir, thrust, dt);
                if (fall > 0)
                {
                    Hurt(u, fall, -1);
                    Emit("f", u.Id, fall);
                }
                if (u.Y < Sea)
                    Drown(u);
            }
            PropsTick(dt);
            var alive = AliveUnits();
            foreach (var s in new List<Shot>(Shots))
            {
                if (ShotMode == "flight" && s.Age > 0.75)
                    continue;   // (screenshot staging: hold the shot mid-air)
                string r = Sim.StepShot(Terrain, s, Wind, Sea, alive, dt);
                if (r == "hit" || r == "fuse")
                {
                    Shots.Remove(s);
                    Explode(new Vector2((float)s.X, (float)s.Y), ArtBlast.Of(Weapons.GetW(s.W)), s.Owner, s.Id);
                }
                else if (r == "sea" || r == "out")
                {
                    Shots.Remove(s);
                    Emit("s", s.Id, s.X, s.Y);
                }
            }
        }

        /// <summary>units.filter(func(x): return x.alive).</summary>
        public List<Unit> AliveUnits()
        {
            var output = new List<Unit>();
            foreach (var u in Units)
            {
                if (u.Alive)
                    output.Add(u);
            }
            return output;
        }

        /// <summary>game.gd:664-679 _drown.</summary>
        void Drown(Unit u)
        {
            if (GdVar.Truthy(LabCfg.Get("no_drown", false)))   // (art_net: the match must outlast the clients' checks)
            {
                u.X = GdMath.Clamp(u.X, 4.0, Terrain.WidthM() - 4.0);
                u.Y = Terrain.TopAt(u.X);
                u.Vx = 0.0;
                u.Vy = 0.0;
                u.Ground = true;
                return;
            }
            u.Alive = false;
            u.Drowned = true;
            u.Hp = 0;
            Stats[u.Squad].Drowned += 1;
            Emit("d", u.Id, 1);
            Lab?.OnEvent("drown", new GdDict<string, object?> { ["u"] = u.Id });
        }

        /// <summary>game.gd:682-691 _hurt.</summary>
        void Hurt(Unit u, int n, int bySquad)
        {
            if (n <= 0 || !u.Alive)
                return;
            u.Hp = System.Math.Max(0, u.Hp - n);
            u.DmgTurn += n;
            if (bySquad >= 0)
            {
                if (bySquad == u.Squad)
                    Stats[bySquad].Self += n;
                else
                    Stats[bySquad].Dmg += n;
            }
        }

        /// <summary>game.gd:695-744 _control: the active unit's controls (a lab driver, the bot, or the person).</summary>
        void Control(double dt)
        {
            var u = UnitById(Active)!;
            var sq = Squads[ActiveSq];
            if (Lab != null && Lab.Drives(u))
            {
                Ctl[sq.Pid] = Lab.Drive(u, dt);
            }
            else if (IsAi(sq.Pid))
            {
                if (_bot == null && TPhase == "aim" && !Fired)
                    _bot = new Bot(this, u);
                if (_bot != null)
                    Ctl[sq.Pid] = _bot.Tick(dt);
            }
            var c = Ctl.Get(sq.Pid, null!) ?? new ArtCtl();
            int b = c.B;
            int pb = _prevB.Get(sq.Pid, 0);
            _prevB[sq.Pid] = b;
            int pressed = b & ~pb;
            Vector2 ap = c.Aim ?? new Vector2((float)(u.X + u.Facing * 4.0), (float)(u.Y + 1.0));
            AimPt = ap;
            var o = Muzzle(u);
            var ad = ap - o;
            if (ad.LengthGd() > 0.2)
            {
                Aim = ad.Normalized();
                if (!u.Walking && System.Math.Abs(Aim.X) > 0.05)
                    u.Facing = Aim.X > 0.0 ? 1 : -1;
            }
            // jump: a second press soon after the first is a backflip
            if ((pressed & 1) != 0 && !u.Jet)
            {
                if (_jumpWait >= 0.0)
                {
                    Sim.DoJump(u, true);
                    _jumpWait = -1.0;
                }
                else if (u.Ground)
                {
                    _jumpWait = FlipWindow;
                }
            }
            if (_jumpWait >= 0.0)
            {
                _jumpWait -= dt;
                if (_jumpWait < 0.0)
                    Sim.DoJump(u, false);
            }
            if (TPhase != "aim" || (Fired && ShotsLeft <= 0))
                return;
            var w = Weapons.GetW(Weapon);
            switch (w.Kind)
            {
                case "launched":
                case "thrown":
                    if ((b & 2) != 0 && Charge < 0.0 && u.Ground && (pressed & 2) != 0)
                        Charge = 0.0;
                    if (Charge >= 0.0)
                    {
                        Charge += dt;
                        if ((b & 2) == 0 || Charge >= ChargeT)
                            Fire(c.Pw ?? -1.0);
                    }
                    break;
                default:
                    if ((pressed & 2) != 0)
                        Fire();
                    break;
            }
        }

        /// <summary>game.gd:752-858 _fire.</summary>
        void Fire(double pw = -1.0)
        {
            var u = UnitById(Active)!;
            var sq = Squads[ActiveSq];
            var w = Weapons.GetW(Weapon);
            int ammo = sq.Locker.Get(Weapon, -1);
            if (ammo == 0)
            {
                Charge = -1.0;
                return;
            }
            double power = pw >= 0.0 ? pw : GdMath.Clamp(Charge / ChargeT, 0.05, 1.0);
            Charge = -1.0;
            var o = Muzzle(u);
            bool endsTurn = true;
            switch (w.Kind)
            {
                case "launched":
                case "thrown":
                {
                    var s = new Shot();
                    _shotId += 1;
                    s.Id = _shotId;
                    s.W = Weapon;
                    s.Owner = u.Id;
                    var start = o + Aim * 0.6f;
                    s.X = start.X;
                    s.Y = start.Y;
                    var v = Aim * (float)(w.Speed ?? 0.0) * (float)power;
                    s.Vx = v.X;
                    s.Vy = v.Y;
                    s.WindK = w.Wind ?? 0.0;
                    s.Bounce = w.Bounce ?? 0.0;
                    s.Fuse = w.Kind == "thrown" ? Fuse : -1.0;
                    s.HitsUnits = w.Kind == "launched";
                    s.Radius = w.Radius ?? 0.0;
                    Shots.Add(s);
                    Emit("l", s.Id, Weapon, s.X, s.Y, s.Vx, s.Vy, s.Fuse, Wind, u.Id);
                    Lab?.OnEvent("launch", new GdDict<string, object?> { ["id"] = s.Id, ["w"] = w.Id, ["p"] = new Vector2((float)s.X, (float)s.Y),
                        ["v"] = v, ["power"] = power, ["fuse"] = s.Fuse });
                    if (Terrain.IsSolid(s.X, s.Y))   // muzzle in the dirt
                    {
                        Shots.Remove(s);
                        Explode(new Vector2((float)s.X, (float)s.Y), ArtBlast.Of(w), u.Id, s.Id);
                    }
                    break;
                }
                case "hitscan":
                {
                    if (ShotsLeft <= 0)
                        ShotsLeft = w.Shots ?? 1;
                    ShotsLeft -= 1;
                    var alive = AliveUnits();
                    var hit = Sim.Trace(Terrain, o, Aim, w.Range ?? 0.0, alive, u.Id);
                    Emit("g", u.Id, o.X, o.Y, hit.P.X, hit.P.Y);
                    if (hit.Unit != 0)
                    {
                        var tu = UnitById(hit.Unit)!;
                        Hurt(tu, w.Dmg ?? 0, u.Squad);
                        Sim.Knock(tu, Aim * (float)(w.Knock ?? 0.0) + new Vector2(0, 2.0f));
                    }
                    if (!hit.Miss)
                        Explode(hit.P, ArtBlast.Of(w), u.Id, 0, hit.Unit == 0 ? 1.0 : 0.5, hit.Unit == 0);
                    Lab?.OnEvent("hitscan", new GdDict<string, object?> { ["unit"] = hit.Unit, ["p"] = hit.P, ["left"] = ShotsLeft });
                    endsTurn = ShotsLeft <= 0;
                    break;
                }
                case "strike":
                {
                    int n = w.Bombs ?? 0;
                    var ids = new List<int>();
                    double dirx = AimPt.X >= u.X ? 1.0 : -1.0;
                    for (int k = 0; k < n; k++)
                    {
                        var s = new Shot();
                        _shotId += 1;
                        s.Id = _shotId;
                        s.W = Weapon;
                        s.Owner = u.Id;
                        s.X = AimPt.X + (k - (n - 1) * 0.5) * (w.Spacing ?? 0.0) - dirx * 6.0;
                        s.Y = Terrain.HeightMeters() + 6.0 + k * 0.6;
                        s.Vx = dirx * 4.0;
                        s.Vy = -8.0;
                        s.WindK = w.Wind ?? 0.0;
                        s.Radius = w.Radius ?? 0.0;
                        Shots.Add(s);
                        ids.Add(s.Id);
                        Emit("l", s.Id, Weapon, s.X, s.Y, s.Vx, s.Vy, -1.0, Wind, u.Id);
                    }
                    Lab?.OnEvent("strike", new GdDict<string, object?> { ["x"] = (double)AimPt.X, ["n"] = n, ["ids"] = ids });
                    break;
                }
                case "jetpack":
                    u.Jet = true;
                    u.Fuel = w.Fuel ?? 0.0;
                    u.Ground = false;
                    u.Vy = 2.0;
                    endsTurn = false;
                    Lab?.OnEvent("jet", new GdDict<string, object?> { ["u"] = u.Id });
                    break;
                case "plate":
                {
                    var c = AimPt;
                    if (c.DistanceTo(o) > (w.Reach ?? 0.0))
                        c = o + (c - o).Normalized() * (float)(w.Reach ?? 0.0);
                    double hw = (w.Len ?? 0.0) * 0.5;
                    double hh = (w.Thick ?? 0.0) * 0.5;
                    foreach (var v in Units)
                    {
                        if (v.Alive && System.Math.Abs(v.X - c.X) < hw + 0.3 && v.Y - 0.2 < c.Y + hh && v.Y + 1.3 > c.Y - hh)
                            return;   // (not through a body: nothing used)
                    }
                    int[] qa = { Terrain.Q(c.X), Terrain.Q(c.Y), Terrain.Q(hw), Terrain.Q(hh) };
                    Terrain.PlateQ(qa[0], qa[1], qa[2], qa[3]);
                    Terrain.Seq += 1;
                    Emit("p", Terrain.Seq, qa[0], qa[1], qa[2], qa[3]);
                    endsTurn = false;
                    Lab?.OnEvent("plate", new GdDict<string, object?> { ["p"] = c });
                    break;
                }
                case "skip":
                    ToSettle();
                    return;
            }
            if (ammo > 0)
                sq.Locker[Weapon] = ammo - 1;
            if (!(w.Kind == "jetpack" || w.Kind == "plate"))
                Fired = true;
            if (endsTurn)
                ToRetreat();
        }

        /// <summary>game.gd:863-884 _explode: the crater (an ordered event every peer stamps), then damage and
        /// knockback (hurt = false: a gun's direct hit already dealt its damage).</summary>
        void Explode(Vector2 c, ArtBlast w, int ownerUid, int sid, double crater = 1.0, bool hurt = true)
        {
            double r = w.Radius;
            int qx = Terrain.Q(c.X);
            int qy = Terrain.Q(c.Y);
            int qr = Terrain.Q(r * crater);
            Terrain.CraterQ(qx, qy, qr);
            Terrain.Seq += 1;
            Emit("c", Terrain.Seq, qx, qy, qr, sid);
            int by = -1;
            var ou = UnitById(ownerUid);
            if (ou != null)
                by = ou.Squad;
            foreach (var u in Units)
            {
                if (!u.Alive || !hurt)
                    continue;
                var hit = Sim.BlastOn(u, c, r, w.Dmg, w.Knock);
                if (hit.Dmg > 0)
                {
                    Hurt(u, hit.Dmg, by);
                    Sim.Knock(u, hit.Knock);
                }
            }
            foreach (var p in Props)   // chain reactions: drums and mines in the blast go off a moment later
            {
                if (p.Alive && p.Fuse < 0.0 && new Vector2((float)p.X, (float)(p.Y + 0.3)).DistanceTo(c) < r + 0.6)
                    p.Fuse = Weapons.Hazards[p.Kind].Fuse * (p.Kind == "mine" ? 0.2 : 1.0);
            }
            Lab?.OnEvent("boom", new GdDict<string, object?> { ["p"] = c, ["w"] = w.Id, ["sid"] = sid });
        }

        /// <summary>game.gd:887-913 _end_turn: the dead drop (HP 0 after the settle), then: over, or the next turn.</summary>
        void EndTurn()
        {
            foreach (var u in Units)
            {
                if (u.Alive && u.Hp <= 0)
                {
                    u.Alive = false;
                    Emit("d", u.Id, 0);
                }
                u.DmgTurn = 0;
            }
            for (int k = 0; k < Squads.Count; k++)
            {
                if (!Squads[k].Out && !SquadAlive(k))
                    Squads[k].Out = true;
            }
            if (TurnN > 0)
            {
                Emit("h", TurnN, Terrain.Seq, Terrain.AllHashes());
                Lab?.OnEvent("turn_end", new GdDict<string, object?> { ["n"] = TurnN });
            }
            var left = AliveSquads();
            if (left.Count <= 1 && _started)
            {
                var winSq = left.Count == 1 ? left : (_aliveAtSettle.Count > 0 ? _aliveAtSettle : _aliveTurnStart);
                var ids = new List<int>();
                foreach (int k in winSq)
                    ids.Add(Squads[k].Pid);
                TPhase = "over";
                Emit("o", winSq);
                Lab?.OnEvent("over", new GdDict<string, object?> { ["squads"] = winSq });
                Host.EndRound(ids);
                return;
            }
            NextTurn();
        }

        /// <summary>game.gd:916-966 _next_turn: the next squad in the cycle; a rotation ends when every living squad
        /// has had a turn.</summary>
        void NextTurn()
        {
            int n = Squads.Count;
            int k = ActiveSq;
            for (int i = 0; i < n; i++)
            {
                k = (int)GdMath.PosMod(k + 1, n);
                if (SquadAlive(k))
                    break;
            }
            if (_rotHad.Has(k))
            {
                _rotHad.Clear();
                RotationN += 1;
                OnRotation();
                if (TPhase == "over")
                    return;
            }
            _rotHad[k] = true;
            ActiveSq = k;
            var sq = Squads[k];
            var ids = sq.Units;
            Unit? u = null;
            for (int i = 0; i < ids.Count; i++)
            {
                var cand = UnitById(ids[(sq.Next + i) % ids.Count])!;
                if (cand.Alive)
                {
                    u = cand;
                    sq.Next = (sq.Next + i + 1) % ids.Count;
                    break;
                }
            }
            Active = u!.Id;
            _aliveTurnStart = AliveSquads();
            TurnN += 1;
            TPhase = "start";
            PhaseT = StartT;
            Fired = false;
            _turnInput = false;
            ShotsLeft = 0;
            Charge = -1.0;
            _jumpWait = -1.0;
            _bot = null;
            Weapon = 0;
            Fuse = 3;
            Ctl.Remove(sq.Pid);
            _prevB.Remove(sq.Pid);
            double wm = WindMax.Get(GdVar.Str(Opt("wind")), 5.0);
            Wind = GdMath.Snapped(_rng.RandfRange((float)-wm, (float)wm), 0.1);
            if (LabCfg.Has("wind_fixed"))
                Wind = GdVar.Float(LabCfg["wind_fixed"]);
            if (Sudden)
            {
                Sea += SdRate;
                Emit("w", Sea);
                foreach (var uu in Units)
                {
                    if (uu.Alive && uu.Y < Sea)
                        Drown(uu);
                }
            }
            Lab?.OnEvent("turn", new GdDict<string, object?> { ["n"] = TurnN, ["u"] = Active, ["sq"] = ActiveSq, ["rot"] = RotationN });
        }

        /// <summary>game.gd:969-985 _on_rotation: sudden death starts after sd_rotations; then every unit loses SD_DAMAGE.</summary>
        void OnRotation()
        {
            int sdr = (int)GdVar.Int(Opt("sd_rotations"));
            if (!Sudden && RotationN >= sdr)
            {
                Sudden = true;
                int alive = AliveSquads().Count;
                double top = Terrain.TopY() + 2.0;
                SdRate = System.Math.Max(0.4, (top - Sea) / (double)(4 * System.Math.Max(alive, 1)));
                _sdStartSea = Sea;
                Lab?.OnEvent("sudden", new GdDict<string, object?> { ["rot"] = RotationN, ["rate"] = SdRate, ["top"] = top });
            }
            if (Sudden)
            {
                foreach (var u in Units)
                {
                    if (u.Alive)
                        u.Hp = System.Math.Max(1, u.Hp - SdDamage);
                }
            }
        }
    }
}

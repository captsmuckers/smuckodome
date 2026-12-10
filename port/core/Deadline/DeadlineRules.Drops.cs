using System;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-25: power-up drops, traps, the shaft and money: game.gd:2758-2925 (_set_wet's floor slabs are the
    /// engine's: DlSeams.WetFloors). Golden: deadline_econ/sessions (tools/port_export/deadline_econ.gd, card P4-DL-21);
    /// gate: DeadlineEconTests.Sessions (with card 24).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:2758-2788 a power-up's effect for everyone (by = who took it).</summary>
        public void DropEffect(int k, int by)
        {
            var row = DeadlineTables.Drops[k];
            switch (k)
            {
                case 0:
                    foreach (var kv in S.Pl)
                    {
                        foreach (var w in kv.Value.Slots)
                            if (MagOf(w) > 0)
                                Fill(w);
                        kv.Value.Nades = DeadlineTables.NadeMax;
                    }
                    break;
                case 1:
                    S.DoubleT = 30.0;
                    break;
                case 2:
                    S.PinkT = 30.0;
                    break;
                case 3:
                    foreach (int id in Crowd.Z.Keys())
                        if (Crowd.Z.ContainsKey(id) && Crowd.Z[id].K != (int)ZKind.Ceo)
                            Crowd.Kill(id, new Vector2(0f, 1f), 0, "drop");
                    foreach (var kv in S.Pl)
                        if (kv.Value.St != DlSt.Out)
                            Earn(kv.Key, 400);
                    break;
                case 4:
                    for (int i = 0; i < S.Boards.Count; i++)
                        S.Boards[i] = Floor.BoardsPerWindow;
                    foreach (var kv in S.Pl)
                        if (kv.Value.St != DlSt.Out)
                            Earn(kv.Key, 200);
                    break;
                case 5:
                    S.SurplusT = 30.0;
                    SaleOpen();
                    break;
            }
            if (by > 0)
                Host.Announce(GdFormat.F("%s!  %s", row.Name, row.Line), true);
        }

        /// <summary>game.gd:2791-2796 a kill may leave a power-up (randf, capped per round).</summary>
        public void MaybeDrop(DlZed d)
        {
            if (S.DropsRound >= DeadlineTables.DropsPerRound || S.Now - S.DropT < 6.0 || Rand.Randf() > DeadlineTables.DropChance
                || Floor.RoomAt(d.X, d.Z) < 0)
                return;
            S.DropT = S.Now;
            S.DropsRound += 1;
            S.Drops.Add(new DlDrop
            {
                K = (int)(Rand.Randi() % (uint)DeadlineTables.Drops.Length), Pos = new Vector2((float)d.X, (float)d.Z), T = DeadlineTables.DropLife,
            });
        }

        /// <summary>game.gd:2799-2815</summary>
        public void UseTrap(int pid, int i)
        {
            var s = S.Pl[pid];
            var tr = S.Traps[i];
            if (!S.Power)
            {
                Seams.Nope(pid, "NO POWER");
                return;
            }
            if (tr.State != "ready")
                return;
            if (!Spend(pid, DeadlineTables.TrapPrice))
            {
                Seams.Nope(pid, GdFormat.F("NEED $%d", DeadlineTables.TrapPrice));
                return;
            }
            tr.State = "on";
            tr.T = DeadlineTables.TrapOn;
            tr.By = pid;
            s.Traps = s.Traps + 1;
            Host.Announce(GdFormat.F("%s!", Floor.Traps[i].Name), true);
            if (i == 0)
                SetWet(true);
        }

        /// <summary>game.gd:2818-2830</summary>
        public void SetWet(bool on)
        {
            Seams.WetFloors(on);
            S.Wet = on;
        }

        /// <summary>game.gd:2833-2847</summary>
        public void TrapTick(double dt)
        {
            for (int i = 0; i < S.Traps.Length; i++)
            {
                var tr = S.Traps[i];
                if (tr.State == "ready")
                    continue;
                tr.T = tr.T - dt;
                if (tr.State == "on")
                {
                    TrapEffect(i, tr.By, dt);
                    if (tr.T <= 0.0)
                    {
                        tr.State = "cool";
                        tr.T = DeadlineTables.TrapCool;
                        if (i == 0)
                            SetWet(S.FireDrill);
                    }
                }
                else if (tr.T <= 0.0)
                    tr.State = "ready";
            }
        }

        /// <summary>game.gd:2850-2884</summary>
        public void TrapEffect(int i, int by, double dt)
        {
            switch (i)
            {
                case 0:
                    foreach (int id in Crowd.Z.Keys())
                    {
                        if (!Crowd.Z.ContainsKey(id))
                            continue;
                        var d = Crowd.Z[id];
                        if (Floor.RoomAt(d.X, d.Z) == (int)Room.Farm && d.St != CrowdSim.SOut && d.St != CrowdSim.STear)
                        {
                            double sx = Rand.RandfRange(-1, 1);
                            double sz = Rand.RandfRange(-1, 1);
                            Vector2 slide = new Vector2((float)sx, (float)sz) * 3.0f * (float)dt;
                            HitTrap(by, id, 40.0 * dt, slide * 20.0f);
                        }
                    }
                    break;
                case 1:
                {
                    var t = Floor.Traps[1];
                    var c = new Vector2((float)t.ZoneX, (float)t.ZoneZ);
                    foreach (int id in Crowd.Z.Keys())
                        if (Crowd.Z.ContainsKey(id) && new Vector2((float)Crowd.Z[id].X, (float)Crowd.Z[id].Z).DistanceTo(c) < t.ZoneR)
                            HitTrap(by, id, 160.0 * dt, Vector2.Zero);
                    foreach (var q in Host.Players())
                        if (new Vector2(q.Pos.X, q.Pos.Z).DistanceTo(c) < t.ZoneR && S.Pl.Has(q.Pid))
                            S.Pl[q.Pid].StinkT = S.Now;
                    break;
                }
                case 2:
                {
                    Vector2 sc = (Floor.ShaftLo + Floor.ShaftHi) * 0.5f;
                    foreach (int id in Crowd.Z.Keys())
                    {
                        if (!Crowd.Z.ContainsKey(id))
                            continue;
                        var d = Crowd.Z[id];
                        var q2 = new Vector2((float)d.X, (float)d.Z);
                        if (InRect(q2, Floor.ShaftLo, Floor.ShaftHi))
                            Crowd.Kill(id, new Vector2(0f, 2f), by, "trap");
                        else if (q2.DistanceTo(sc) < 3.0)
                        {
                            d.Vx += ((double)sc.X - q2.X) * 2.0 * dt;
                            d.Vz += ((double)sc.Y - q2.Y) * 2.0 * dt;
                        }
                    }
                    foreach (int pid in S.Pl.Keys())
                    {
                        var q = Host.Body(pid);
                        if (q != null && S.Pl[pid].St == DlSt.Up && InRect(new Vector2(q.Pos.X, q.Pos.Z), Floor.ShaftLo, Floor.ShaftHi) && q.Pos.Y < 2.0)
                            Shafted(pid, by);
                    }
                    break;
                }
            }
        }

        /// <summary>game.gd:2887-2888</summary>
        public static bool InRect(Vector2 v, Vector2 lo, Vector2 hi) => v.X >= lo.X && v.X <= hi.X && v.Y >= lo.Y && v.Y <= hi.Y;

        /// <summary>game.gd:2891-2893</summary>
        public void HitTrap(int by, int id, double dmg, Vector2 push) => Crowd.Damage(id, dmg, push, by, "trap");

        /// <summary>game.gd:2896-2907 a player shoved down the shaft.</summary>
        public void Shafted(int pid, int by)
        {
            var s = S.Pl[pid];
            if (Host.Body(pid) != null)
                Host.Respawn(pid, Floor.Lobby);
            Host.Announce(GdFormat.F("%s: DOWN THE SHAFT", s.Name), false);
            if (by > 0 && by != pid && S.Pl.Has(by))
                S.Pl[by].Blame = S.Pl[by].Blame + 1;
            s.Hp = 0;
            GoDown(pid);
        }

        /// <summary>game.gd:2920-2925</summary>
        public bool Spend(int pid, int n)
        {
            if (!S.Pl.TryGetValue(pid, out var s) || s.Money < n)
                return false;
            s.Money = s.Money - n;
            return true;
        }
    }

    public partial class DlSeams
    {
        /// <summary>_set_wet's floor slabs (engine, game.gd:2819-2829).</summary>
        public virtual void WetFloors(bool on) { }
    }
}

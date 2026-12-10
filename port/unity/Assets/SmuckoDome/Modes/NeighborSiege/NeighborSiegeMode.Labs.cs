using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd's labs (cards P4-NS-13..18): the dispatch (_lab_siege 1933-1971, from server_tick), and here
    /// siege / siege_solo / siege_aim (2062-2123: a new player walks to the post, MANs IT through the button path, steers
    /// the ring onto the target and fires; the shot is tracked against its predicted landing, _lab_track 2034-2049).
    /// </summary>
    public sealed partial class NeighborSiegeMode
    {
        public GdDict<string, object?> LabM => S.LabM;
        public bool LabDone;
        int _labPhase;
        double _labFired = -1.0;
        EntityBase? _labProj;

        void LabReport() => LabDone = true;

        partial void LabSiegeImpl(double dt)
        {
            if (!Lab.StartsWith("siege", StringComparison.Ordinal) || LabDone)
                return;
            var me = PlayerOf(1);
            if (me == null || S.Clock < 0.3)
                return;
            switch (Lab)
            {
                case "siege": case "siege_solo": case "siege_aim":
                    LabGunner(dt, me);
                    break;
                default:
                    LabMore(dt, me);
                    break;
            }
        }

        partial void LabMoreImpl(double dt, PlayerBody me);
        void LabMore(double dt, PlayerBody me) => LabMoreImpl(dt, me);

        static double Snap2(double v) => GdMath.Snapped(v, 0.01);

        /// <summary>neighbor_siege.gd:2034-2049 _lab_track: a launched thing against its predicted landing and the tower.</summary>
        void LabTrack(int t)
        {
            if (_labFired < 0.0 && S.Cats[t].Swing > 0.0)
            {
                _labFired = S.Clock;
                LabM["_pred"] = R.Shot(t, R.Yaw(S, t), S.Cats[t].Dist).Target;
            }
            if (_labFired > 0.0 && _labProj != null && _labProj.Valid && !IsDead(_labProj.Eid))
            {
                var pos = _labProj.Position;
                LabM["max_y"] = Math.Max(LabM.TryGetValue("max_y", out var my) ? Convert.ToDouble(my) : 0.0, Snap2(pos.Y));
                var tc = R.TowerPos(1 - t) + Vec3.UnitY * (float)(R.TowerH * 0.5);
                LabM["tower_miss"] = Math.Min(LabM.TryGetValue("tower_miss", out var tm) ? Convert.ToDouble(tm) : 99.0, Snap2(Vec3.Distance(pos, tc)));
                if (Math.Abs(pos.X) < 0.4f)
                    LabM["y_at_fence"] = Snap2(pos.Y);
                if (!LabM.ContainsKey("land_err"))
                {
                    var pred = (Vec3)LabM["_pred"]!;
                    if (pos.Y < pred.Y + 0.4f && _labProj.Velocity.Y < 0.0f && S.Clock - _labFired > 0.4)
                    {
                        LabM["land_err"] = Snap2(new Vec2(pos.X - pred.X, pos.Z - pred.Z).Length());
                        LabM["flight_s"] = Snap2(S.Clock - _labFired);
                    }
                }
            }
        }

        /// <summary>neighbor_siege.gd:2052-2058 _lab_done.</summary>
        bool LabDoneCheck(int t)
        {
            bool settled = LabM.ContainsKey("flight_s") && S.Clock - _labFired > Convert.ToDouble(LabM["flight_s"]) + 2.0;
            if (settled || S.Clock > 25.0)
            {
                LabM["tower_dmg"] = GdMath.Snapped(R.TowerHp - S.Hp[1 - t], 0.1);
                LabReport();
                return true;
            }
            return false;
        }

        /// <summary>neighbor_siege.gd:2062-2123 _lab_gunner.</summary>
        void LabGunner(double dt, PlayerBody me)
        {
            var goal = R.TowerPos(1);
            if (Lab == "siege_aim")
                goal = R.Yard(1, new Vec2((float)R.AimFar, (float)-R.AimSide));
            if (_labPhase == 0)
            {
                S.BuildT = 0.0;
                Teams[1] = 0;
                Respawn(me, SpawnPoint(1, 0));
                // One known piece of junk in the bucket, so the result doesn't hang on what the pile happened to drop.
                foreach (var e in Bucket(0, R.Yaw(S, 0)))
                    if (e is PropBody pe) ResetProp(pe, R.Yard(0, new Vec2(12.0f, 0.0f), 0.5));
                Ammo(0, Lab == "siege_solo" ? "tire" : "block", false, R.RestBucket(0, R.Yaw(S, 0)) + new Vec3(0, 0.4f, 0));
                LabM["_t0"] = S.Clock;
                _labPhase = 1;
                return;
            }
            var m = Vec2.Zero;
            int b = 0;
            var seat = R.SeatPos(0);
            switch (_labPhase)
            {
                case 1:   // walk to the post
                {
                    var to = new Vec2(seat.X - me.Position.X, seat.Z - me.Position.Z);
                    if (to.Length() < 0.5f) _labPhase = 2;
                    else m = Vec2.Normalize(to);
                    break;
                }
                case 2:   // take it: MAN IT, through the server path (what the client's click sends)
                    WorldBtns.AimAt(1, R.BKey("gun.0"));
                    LabM["man_it"] = WorldBtns.Press(1, "m", "gun.0");
                    WorldBtns.AimAt(1, "");
                    _labPhase = 3;
                    break;
                case 3:   // steer the ring onto the target
                {
                    if (S.Cats[0].Gunner != 1)
                    {
                        LabM["error"] = "didn't get the post";
                        LabReport();
                        return;
                    }
                    LabM["took_post"] = true;
                    var err = new Vec2(goal.X - S.Cats[0].Tgt.X, goal.Z - S.Cats[0].Tgt.Z);
                    LabM["post_drift"] = Math.Max(LabM.TryGetValue("post_drift", out var pd) ? Convert.ToDouble(pd) : 0.0,
                        Snap2(new Vec2(me.Position.X - seat.X, me.Position.Z - seat.Z).Length()));
                    if (err.Length() < 0.12f)
                    {
                        _labPhase = 4;
                        LabM["ring_err"] = Snap2(err.Length());
                    }
                    else
                        m = Vec2.Normalize(err) * (float)GdMath.Clamp(err.Length() / 2.0, 0.15, 1.0);
                    break;
                }
                case 4:   // fire
                {
                    if (S.Cats[0].Cd <= 0.0 && R.AimSettled(S, 0))
                    {
                        var load = Bucket(0, R.Yaw(S, 0));
                        if (load.Count > 0)
                        {
                            _labProj = load[0];
                            var lsp = Pieces.TryGetValue(_labProj.Eid, out var ls) ? ls : null;
                            LabM["ammo"] = X(_labProj.Eid).Model != "" ? System.IO.Path.GetFileName(X(_labProj.Eid).Model) : "block";
                            LabM["ammo_kg"] = (double)_labProj.Mass;
                            b = 1;
                            LabM["time_to_fire"] = Snap2(S.Clock - Convert.ToDouble(LabM["_t0"]));
                            _labPhase = 5;
                        }
                    }
                    break;
                }
            }
            Game.Inputs[1] = new InputFrame { Move = m, Held = (Buttons)b, Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
            LabTrack(0);
            if (_labPhase >= 5)
                LabDoneCheck(0);
            else if (S.Clock > 25.0)
            {
                LabM["error"] = GdFormat.F("never fired (phase %d)", (long)_labPhase);
                LabReport();
            }
        }
    }
}

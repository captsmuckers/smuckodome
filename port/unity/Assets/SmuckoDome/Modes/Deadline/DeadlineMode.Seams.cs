using System;
using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Deadline
{
    public sealed partial class DeadlineMode
    {
        /// <summary>
        /// The engine half of Core's <see cref="DlSeams"/> (cards 32 / 36 / 51 and the shooting seams in .Shoot.cs): the
        /// filler squad (game.gd:593-622), the bots' button presses (7526-7561), the balcony heckle (7355-7380, without the
        /// pie pile for now), doors and the elevator's colliders (3648-3658, 803-810), LED flashes, the seed to a late
        /// joiner, the out-of-bounds check (1165-1197).
        /// </summary>
        public sealed partial class DlEngineSeams : DlSeams
        {
            readonly DeadlineMode M;
            public DlEngineSeams(DeadlineMode m, DeadlineRules r) : base(r) { M = m; }

            /// <summary>game.gd:593-622 _fill_squad: filler bots top the squad up to SQUAD (real games; labs pick their
            /// own bots unless forced); too many: the newest filler goes home.</summary>
            public override void FillSquad(bool force)
            {
                if (!M.Game.IsServer || (M.Lab != "" && !force))
                    return;
                if (!force && M.Setting("bots") is bool on && !on)
                    return;
                var S = M.S;
                int n = M.Game.PlayersByPeer.Count;
                while (n > DeadlineTables.Squad && S.Fillers.Count > 0)
                {
                    int pid = S.Fillers[S.Fillers.Count - 1];
                    S.Fillers.RemoveAt(S.Fillers.Count - 1);
                    M.Bots.Remove(pid);
                    S.Pl.Remove(pid);
                    M.Game.Inputs.Remove(pid);
                    if (M.PlayerOf(pid) is PlayerBody b)
                        M.Game.Despawn(b.Eid);
                    n--;
                }
                while (n < DeadlineTables.Squad)
                {
                    int pid = 940;
                    while (M.Game.PlayersByPeer.ContainsKey(pid) || S.Fillers.Contains(pid))
                        pid++;
                    int k = pid - 940;
                    M.SpawnBotBody(pid, DeadlineRules.SpawnPoint(pid, n) + new Vec3(0, 0.3f, 0), DeadlineTables.FillerNames[k % DeadlineTables.FillerNames.Length], M.BotColor(k));
                    S.Fillers.Add(pid);
                    M.Bots.Add(pid);
                    M.RefreshBodies();
                    var st = R.PState(pid);
                    if (S.RoundNo >= 1)
                        st.Money = DeadlineTables.StartMoney + 150 * S.RoundNo;
                    n++;
                }
            }

            /// <summary>game.gd:7526-7537 _bot_press: rate-limited, only when in reach and enabled (no refusal spam).</summary>
            public override void BotPress(int pid, DlPlayer s, string bid)
            {
                if (!R.BotMem.TryGetValue(pid, out var bm))
                    R.BotMem[pid] = bm = new Dictionary<string, double>();
                string key = "press_" + bid;
                if (M.S.Now < (bm.TryGetValue(key, out var t) ? t : -9.0))
                    return;
                if (!PressOk(pid, s, bid))
                {
                    bm[key] = M.S.Now + 2.0;
                    return;
                }
                R.BotFreeHand(s, bid);
                string why = M.WorldBtns.Press(pid, "m", bid);
                bm[key] = M.S.Now + (why == "" ? 0.6 : 3.0);
            }

            /// <summary>game.gd:7540-7561 _bot_press_ok.</summary>
            bool PressOk(int pid, DlPlayer s, string bid)
            {
                var p = M.PlayerOf(pid);
                if (p == null)
                    return false;
                var at = M.WorldBtns.PosOf("m|" + bid);
                if (!at.IsFinite() || p.Position.DistanceTo(at) > WorldButtonRules.Reach - 0.1)
                    return false;
                if (!R.ButtonEnabled(pid, bid))
                    return false;
                if (bid.StartsWith("box.", StringComparison.Ordinal))
                {
                    var bo = R.BoxAt(int.Parse(bid.Split('.')[1]));
                    if (bo == null)
                        return false;
                    return bo.State switch
                    {
                        "offer" => bo.Owner == pid,
                        "idle" => s.Money >= (M.S.SurplusT > 0.0 ? DeadlineTables.SurplusPrice : DeadlineTables.BoxPrice) || s.FreeSpin > 0,
                        _ => false,
                    };
                }
                return true;
            }

            /// <summary>game.gd:7355-7380 _bot_heckle (benched bots; the balcony's pie pile is not spawned yet: they aim
            /// at the nearest coworker and wait).</summary>
            public override DlBotInput BotHeckle(DlBody p, double t)
            {
                var o = new DlBotInput { M = Vec2.Zero, A = new Vec3(0, 0, 1), B = 0 };
                R.BWhy = "heckle";
                int z = R.NearestZ(new Vec2(p.Pos.X, p.Pos.Z), 30.0);
                if (z > 0 && M.Crowd.Z.TryGetValue(z, out var d))
                    o.A = new Vec3((float)(d.X - p.Pos.X), -0.4f, (float)(d.Z - p.Pos.Z)).Normalized();
                return o;
            }

            public override void AimAt(int pid, string key) => M.WorldBtns.AimAt(pid, key == "" ? "" : "m|" + key);

            /// <summary>game.gd:7558-7561 _bot_spot.</summary>
            public override Vec2 BotSpot(string bid)
            {
                var at = M.WorldBtns.SpotFor("m|" + bid, 1.0);
                return at.IsFinite() ? new Vec2(at.X, at.Z) : Vec2.Zero;
            }

            public override bool LabStays(int pid) => M.LabStays(pid);

            public override void DoorNode(int d, bool closed)
            {
                if (d >= 0 && d < M.Fl.Doors.Count)
                    FloorBuild.SetClosed(M.Fl.Doors[d], closed);
            }

            public override void ElevatorNode(bool closed) => FloorBuild.SetClosed(M.Fl.Elevator, closed);

            public override void WetFloors(bool on) => M.WetOn = on;

            public override void Flash(int pid, string zone, string bid, string text, double t, Rgba col) =>
                M.WorldBtns.Flash(pid, zone, bid, text, t, col);

            public override void SendSeed(int pid) => M.SendSeed(pid);

            /// <summary>game.gd:1165-1197 _oob_tick: a player standing in a room that isn't open yet got through a wall:
            /// back to the nearest open doorway (every half second).</summary>
            public override void OobTick(double dt) => M.OobTick(dt);
        }

        /// <summary>The DECON SHOWERS' wet floors (game.gd _set_wet; the slip itself is not wired yet).</summary>
        public bool WetOn;
        double _oobT;
        public int OobMoves;

        void OobTick(double dt)
        {
            _oobT -= dt;
            if (_oobT > 0.0 || !(S.Stage == "wave" || S.Stage == "break" || S.Stage == "elevator"))
                return;
            _oobT = 0.5;
            foreach (var kv in S.Pl)
            {
                var p = PlayerOf(kv.Key);
                if (p == null || kv.Value.St != DlSt.Up || p.Position.Y > 3.0f)
                    continue;
                int r = Floor.RoomAt(p.Position.X, p.Position.Z);
                if (r < 0 || r == (int)Room.Cab || S.RoomOpen[r])
                    continue;
                var best = new Vec2(Floor.Start.X, Floor.Start.Z);
                double bd = 1e9;
                var at = new Vec2(p.Position.X, p.Position.Z);
                for (int d = 0; d < Floor.Doors.Length; d++)
                {
                    var dd = Floor.Doors[d];
                    if (dd.RoomA != r && dd.RoomB != r)
                        continue;
                    int other = dd.RoomA == r ? dd.RoomB : dd.RoomA;
                    if (!S.RoomOpen[other])
                        continue;
                    var c = Floor.DoorCenter(dd);
                    var o = Floor.RoomCenter(other);
                    var side = c + (dd.Axis == "z" ? new Vec2(0, Math.Sign(o.Y - c.Y)) : new Vec2(Math.Sign(o.X - c.X), 0)) * 1.2f;
                    if (side.DistanceTo(at) < bd)
                    {
                        bd = side.DistanceTo(at);
                        best = side;
                    }
                }
                Respawn(p, new Vec3(best.X, 1.0f, best.Y));
                OobMoves++;
            }
        }
    }
}

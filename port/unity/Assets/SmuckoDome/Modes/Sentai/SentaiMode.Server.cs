using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.Sentai;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using SR = SmuckoDome.Core.Modes.Sentai.SentaiRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Sentai
{
    /// <summary>
    /// games/sentai/game.gd server wiring (card P4-SEN-17) over Core <see cref="SentaiRules"/>: one <see cref="SentaiState"/>
    /// per match (its city is the same seed's: SentaiRules.BuildCity next to the engine's). Each tick: the bodies in (Pos,
    /// Vel, Knocked, AirT, AimFlat; a persistent SentaiBody per player), the inputs in, Core's round tick, the bodies out
    /// (Pos, Vel, LastV, Freeze, ButtonMask, FaceAim, GrabImmune, Frozen, Facing, SnapYaw), the fillers' and the lab host's
    /// bot inputs back to the engine, then the calls (Cap / Snd / Fx / FlatAll / St -> the rpcs, Show -> _show_building,
    /// Knock / Respawn / Say / Left -> the engine). The round machine is the engine's: Core asks through the hooks (PickIts,
    /// BaseEndRound, BaseBenchTick, BotSkill); the machine's own clock end goes through Core's end_round once (game.gd's
    /// override). Engine side as in game.gd: _fill_to (TV-crew filler bots), the first play tick's kaiju re-pick,
    /// extra_results.
    /// </summary>
    public sealed partial class SentaiMode
    {
        public readonly SentaiState S = new SentaiState();
        bool _repick, _coreEnd, _machineEnd;
        public int CallsRun;
        GameSession Gs => (GameSession)Game;
        bool BotsOn => !(Setting("bots") is bool b) || b;

        void ServerConfigure()
        {
            S.Rng = Game.Rng;
            S.PickIts = st =>
            {
                Rounds.PickIts();
                st.Its.Clear();
                st.Its.AddRange(Rounds.Its);
                st.Calls.Add(new SentaiCall { Kind = SentaiCallKind.PickIts, Ids = new List<int>(st.Its) });
            };
            S.BaseEndRound = (st, w) =>
            {
                LabOnEnd(w);   // (game.gd:826 labs.on_end, before super.end_round)
                if (_machineEnd)
                    return;   // (the machine is ending this round itself: it carries on after its BeforeEndRound)
                _coreEnd = true;
                try { Rounds.EndRound(w); }
                finally { _coreEnd = false; }
                st.Phase = PhaseName();
            };
            S.BaseBenchTick = st =>
            {
                foreach (var kv in st.Bodies)
                    kv.Value.Frozen = st.Phase == "countdown";
            };
            S.BotSkill = pid => Core.Bots.BotRules.Skill(pid, Game.Roster.Players.TryGetValue(pid, out var e) ? e.Name : PNameOf(pid), null, Game.Rng);
            Rounds.BeforeEndRound = w =>
            {
                if (_coreEnd)
                    return;
                _machineEnd = true;
                try
                {
                    SyncIn();
                    SR.EndRound(S, w);
                    ApplyOut();
                }
                finally { _machineEnd = false; }
            };
        }

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;
        string PhaseName() => Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Post ? "post" : "done";

        // ================================================================== the rules' view

        void SyncIn()
        {
            S.NetPlayers.Clear();
            foreach (var kv in Game.Roster.Players)
                S.NetPlayers[kv.Key] = new SentaiNetPlayer { Name = kv.Value.Name, Bot = kv.Value.Bot };
            var gone = new List<int>();
            foreach (var kv in S.Bodies)
                if (PlayerOf(kv.Key) == null) gone.Add(kv.Key);
            foreach (int pid in gone) S.Bodies.Remove(pid);
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                if (!S.Bodies.TryGetValue(kv.Key, out var b))
                    S.Bodies[kv.Key] = b = new SentaiBody { Pid = kv.Key };
                b.PName = pb.PName;
                b.Pos = pb.Position;
                b.Vel = pb.Velocity;
                b.AngVel = pb.AngularVelocity;
                b.Knocked = pb.Knocked;
                b.AirT = pb.AirT;
                b.AimFlat = pb.AimFlat;
                b.Facing = pb.Facing;
                b.Freeze = pb.Freeze;
                b.ButtonMask = pb.ButtonMask;
                b.FaceAim = pb.FaceAim;
                b.GrabImmune = pb.GrabImmune;
                b.Frozen = pb.Frozen;
                b.LastV = pb.LastV;
                b.SnapYaw = -99.0;
            }
            S.Lab = Lab;
            S.Phase = PhaseName();
            S.RoundN = Rounds.RoundN;
            S.PhaseT = Rounds.PhaseT;
            S.Its.Clear();
            S.Its.AddRange(Rounds.Its);
            foreach (var kv in Game.Inputs)
                S.Inputs[kv.Key] = new SentaiInput { M = kv.Value.Move, R = kv.Value.Raw, A = kv.Value.Aim == Vec3.Zero ? (Vec3?)null : kv.Value.Aim, B = (int)kv.Value.Held };
        }

        void ApplyOut()
        {
            foreach (var kv in S.Bodies)
            {
                var pb = PlayerOf(kv.Key);
                if (pb == null)
                    continue;
                var b = kv.Value;
                if (b.Freeze != pb.Freeze) pb.Freeze = b.Freeze;
                if (b.Pos != pb.Position) pb.Position = b.Pos;
                if (b.Vel != pb.Velocity && !pb.Freeze) pb.Velocity = b.Vel;
                pb.LastV = b.LastV;
                pb.ButtonMask = (int)b.ButtonMask;
                pb.FaceAim = b.FaceAim;
                pb.GrabImmune = b.GrabImmune;
                pb.Frozen = b.Frozen;
                pb.Facing = b.Facing;
                if (b.SnapYaw > -98.0)
                {
                    pb.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)b.SnapYaw);
                    b.SnapYaw = -99.0;
                }
            }
            foreach (int pid in S.Fill)
                if (S.Inputs.TryGetValue(pid, out var fi))
                    Game.Inputs[pid] = Frame(fi);
            if (S.LabHostBot && S.Inputs.TryGetValue(1, out var hi))
                Game.Inputs[1] = Frame(hi);
            RunCalls();
        }

        static InputFrame Frame(SentaiInput i) => new InputFrame { Move = i.M, Raw = i.R, Held = (Buttons)i.B, Aim = i.A ?? Vec3.Zero, CamOrigin = GdVec.Inf };

        void RunCalls()
        {
            var calls = new List<SentaiCall>(S.Calls);
            S.Calls.Clear();
            foreach (var c in calls)
            {
                CallsRun++;
                switch (c.Kind)
                {
                    case SentaiCallKind.Cap:
                        Out(new SentaiCapMsg { Text = c.Text, Sub = c.Sub, Color = c.Color, Vo = c.Vo }, Delivery.Reliable);
                        break;
                    case SentaiCallKind.Snd:
                        Out(new SentaiSndMsg { Ev = c.Text, At = c.A, Size = (float)c.Size, Pitch = (float)c.Pitch, Ui = c.Flag }, Delivery.Reliable);
                        break;
                    case SentaiCallKind.Fx:
                        Out(new SentaiFxMsg { Kind = c.Text, A = c.A, B = c.B, Color = c.Color, Size = (float)c.Size, Word = c.Sub }, Delivery.Reliable);
                        break;
                    case SentaiCallKind.FlatAll:
                        Out(new SentaiFlatMsg { Ids = new List<int>(c.Ids ?? new List<int>()) }, Delivery.Reliable);
                        break;
                    case SentaiCallKind.St:
                        if (c.State != null)
                            Out(new SentaiStMsg { M = c.State }, Delivery.UnreliableOrdered, 1);
                        break;
                    case SentaiCallKind.Show:
                        if (c.I >= 0 && c.I < City.Count)
                            ShowBuilding(c.I, c.Flag, c.Anim);
                        break;
                    case SentaiCallKind.Knock:
                        PlayerOf(c.Pid)?.Knock(c.T);
                        break;
                    case SentaiCallKind.Say:
                        Game.Announce(c.Text, c.Flag);
                        break;
                    case SentaiCallKind.Respawn:
                        if (PlayerOf(c.Pid) is PlayerBody rp)
                            Respawn(rp, c.A);
                        break;
                    case SentaiCallKind.Left:
                        base.OnPlayerLeft(c.Pid);
                        break;
                    case SentaiCallKind.End:
                    case SentaiCallKind.PickIts:
                        break;   // (done through the hooks)
                }
            }
        }

        void Out<T>(T m, Delivery d, int channel = 0) where T : INetMessage, new()
        {
            if (!Game.Roster.Dedicated)
                OnClientMsg(m);
            Game.Net.ToSome(p => p != 1, m, d, channel);
        }

        // ================================================================== filler bots, the round (game.gd:627-717)

        /// <summary>game.gd:695-717 _fill_to: TV-crew filler bots up to n players (not network peers).</summary>
        public void FillTo(int n)
        {
            int have = Game.PlayersByPeer.Count;
            foreach (var kv in Game.Roster.Players)
                if (!Game.PlayersByPeer.ContainsKey(kv.Key))
                    have++;
            while (have > n && S.Fill.Count > 0)
            {
                int pid = S.Fill[S.Fill.Count - 1];
                S.Fill.RemoveAt(S.Fill.Count - 1);
                Game.Inputs.Remove(pid);
                if (PlayerOf(pid) is PlayerBody b)
                    Gs.Despawn(b.Eid);
                have--;
            }
            while (have < n)
            {
                int pid = 940;
                while (Game.PlayersByPeer.ContainsKey(pid) || S.Fill.Contains(pid))
                    pid++;
                int k = pid - 940;
                var col = Rgba.FromHsv((k * 0.23 + 0.05) % 1.0, 0.5, 0.85);
                Gs.SpawnAt("player", Plaza + new Vec3(k * 1.5f - 4.0f, 0.5f, 6.0f), Quat.Identity, new GdDict<string, object?>
                {
                    ["peer"] = (long)pid, ["name"] = SR.FillerNames[k % SR.FillerNames.Length],
                    ["color"] = new List<object?> { (double)col.R, (double)col.G, (double)col.B },
                });
                S.Fill.Add(pid);
                have++;
            }
        }

        public override void ServerStart()
        {
            if (Lab.StartsWith("sentai_", StringComparison.Ordinal))
            {
                S.LabHostBot = true;
                if (!LabServerStart())
                    return;
            }
            else if (BotsOn)
                FillTo(SR.FillTo);
            base.ServerStart();
            _repick = !Lab.StartsWith("sentai_", StringComparison.Ordinal);
        }

        public override void SetupRound(int n)
        {
            SyncIn();
            SR.SetupRound(S, n);
            LabAfterSetup();
            ApplyOut();
        }

        public override void ServerTick(double dt)
        {
            if (_repick)
            {
                SyncIn();
                SR.RepickKaiju(S);
                ApplyOut();
                _repick = false;
            }
            if (LabServerHold(dt))
                return;
            SyncIn();
            SR.LaterTick(S, dt);
            ApplyOut();
            base.ServerTick(dt);
            SyncIn();
            if (Phase == RoundPhase.Countdown)
                SR.AssignLate(S);
            SR.BenchTick(S);
            ApplyOut();
            LabServerAfter(dt);
            HostViewTick(dt);
        }

        public override void RoundTick(double dt)
        {
            SyncIn();
            SR.RoundTick(S, dt);
            LabTick(dt);   // (game.gd:941 labs.tick: see SentaiMode.Labs.cs)
            ApplyOut();
        }

        public override List<int> TimeoutWinners()
        {
            SyncIn();
            return SR.TimeoutWinners(S);
        }

        public override Vec3 RoundSpawn(int pid, int i)
        {
            SyncIn();
            return SR.RoundSpawn(S, pid, i);
        }

        public override Vec3 SpawnPoint(int pid, int idx) => RoundSpawn(pid, idx);

        public override void OnPlayerLeft(int pid)
        {
            SyncIn();
            SR.OnPlayerLeft(S, pid);
            ApplyOut();
        }

        public override InputFrame? BotInput(int pid, double t)
        {
            SyncIn();
            return SR.BotInput(S, pid, t) is SentaiInput si ? Frame(si) : new InputFrame { CamOrigin = GdVec.Inf };
        }

        public override HudData Hud()
        {
            var h = base.Hud();
            SyncIn();
            var sh = SR.Hud(S);
            h.Lines = sh.Lines;
            if (sh.Timer is double tm) h.Timer = tm;
            if (sh.Center != null) h.Center = sh.Center;
            return h;
        }

        public override List<string> RoundLines() => SR.RoundLines();

        static GdDict<int, double> D(GdDict<int, double> d) => d;

        /// <summary>game.gd:3222-3232 extra_results.</summary>
        public override List<string> ExtraResults()
        {
            var lines = new List<string>();
            Award(lines, S.Dealt, "Hero of the Episode: %s (%d damage)");
            Award(lines, S.Smashed, "Kaiju of the Week: %s (%d buildings)");
            Award(lines, S.Specials, "Special Move Showoff: %s (%d specials)");
            Award(lines, S.Combos, "Launch Master: %s (%d launchers)");
            Award(lines, S.Flung, "Hero Flinger: %s (%d heroes flung)");
            Award(lines, S.Collateral, "Collateral Damage: %s (%d buildings stepped on)", AwardKind.Shame);
            Award(lines, S.Trips, "Two Left Feet: %s (%d trips)", AwardKind.Shame);
            lines.Add(CityName());
            return lines;
        }

        public override string UnstuckAllowed(IPlayer p)
        {
            SyncIn();
            return S.Bodies.TryGetValue(p.PeerId, out var b) ? SR.UnstuckAllowed(b) : "";
        }

        public override Vec3 UnstuckPoint(IPlayer p) => RoundSpawn(p.PeerId, 0);

        // (labs: SentaiMode.Labs.cs)
        partial void LabAfterSetupImpl();
        void LabAfterSetup() => LabAfterSetupImpl();
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The dartboard in LILITH'S lounge, to play (2026-12-22): 301 over Core <see cref="DartsGame"/>, <see cref="DartHand"/> and
    /// <see cref="DartBoard"/>, alone or for two (<see cref="DuelTable"/>). The hand's sway comes out of a seed and how drunk the thrower is
    /// (the bar's own number), so the thrower's screen and the server see the same hand; the server says where the dart went. A dart is a
    /// number, not a body: nobody can stand in its way. This file is the server half; DartsTable.Client.cs has the hands, eyes and looks.
    /// </summary>
    public sealed partial class DartsTable : DuelTable
    {
        public const string Tid = "darts";
        public override string Id => Tid;
        public override string PlayName() => "DARTS";

        // ------------------------------------------------------------------ geometry

        /// <summary>The face of the board, its bull; from there to the line you throw from (2.37 m).</summary>
        public static readonly Vec3 Bull = CasinoRoom.DartsAt + new Vec3(-0.022f, 0, 0);
        public const float Oche = 2.37f;
        /// <summary>A point on the board (metres from the bull, right and up as you face it) in the world.</summary>
        public static Vec3 OnBoard(double x, double y, double off = 0) => L.At(Bull) + new Vec3((float)-off, (float)y, (float)x);

        protected override (Vec3 At, Vec3 Normal, Vec3 Right) Slate(int i)
        {
            const float a = 14f * MathF.PI / 180f;
            return (L.At(new Vec3(CasinoRoom.LoungeX1 - 0.09f, 1.275f, CasinoRoom.DartsAt.Z + (i == 0 ? -0.21f : 0.21f))), new Vec3(-MathF.Cos(a), MathF.Sin(a), 0), new Vec3(0, 0, 1));
        }
        /// <summary>On a little brass ledge along the foot of each plate.</summary>
        protected override Vec3? ChipsAt(int i)
        {
            var (at, n, _) = Slate(i);
            return at + n * 0.034f - Vec3.UnitY * 0.092f;
        }

        protected override Vec3 FoldTo(int i) => default;   // (they hang under the board, out of everybody's way)

        public override void Build()
        {
            BuildSlates();
            BuildLook();
        }

        /// <summary>The board, the slates and the scores beside it; each place its half.</summary>
        public override IEnumerable<(Vec3 Center, Vec3 Size, float Yaw)> PlayZone(string place)
        {
            float z0 = PlaceI(place) == 0 ? CasinoRoom.DartsAt.Z - 0.45f : CasinoRoom.DartsAt.Z, z1 = PlaceI(place) == 0 ? CasinoRoom.DartsAt.Z : ScoreZ + ScoreW * 0.5f;
            yield return (L.At(new Vec3(CasinoRoom.LoungeX1 - 0.1f, 1.58f, (z0 + z1) * 0.5f)), new Vec3(0.2f, 0.9f, z1 - z0), 0f);
        }

        // ------------------------------------------------------------------ server

        public readonly DartsGame Gm = new DartsGame();
        System.Random _rnd = new System.Random();
        Func<double> _gauss = null!;
        /// <summary>The dart in hand: its number, the hand's seed, how drunk they are, how long it's been up (s).</summary>
        public int No;
        int _seed;
        double _buzz, _up, _pause;
        readonly List<(double X, double Y)> _stuck = new List<(double, double)>();
        readonly double[] _shown = new double[3];
        public int ThrownN, RefusedN, LateN;
        /// <summary>Server: the last dart (labs, her remarks).</summary>
        public (double X, double Y, int Points) LastDart;
        /// <summary>Between turns: the thrower walks up and pulls them.</summary>
        public const double Pull = 2.8, PullAt = 1.5, Flight = 0.24;
        /// <summary>A leg's fewest darts alone, by wallet; kept in a file.</summary>
        readonly GdDict<string, long> _best = new GdDict<string, long>();
        public static bool BestPersist = !Application.isEditor;

        public void LabSeed(int seed) => _rnd = new System.Random(seed);

        int Thrower => D.Stage == DuelStage.Practice ? D.Practiser : Gm.Turn;
        protected override int TurnOf => Math.Clamp(Thrower, 0, 1);

        public override void ServerStart()
        {
            base.ServerStart();
            _gauss = DartHand.Gauss(() => _rnd.NextDouble());
            LoadBest();
        }

        string BestPath => "darts_best" + Casino.Session.Wallets.Store.LabTag() + ".json";

        void LoadBest()
        {
            _best.Clear();
            if (!BestPersist)
                return;
            try
            {
                if (Casino.Session.Wallets.Files.ReadOrNull(BestPath) is string txt && GdJson.Parse(txt) is GdDict<string, object?> d)
                    foreach (var kv in d)
                        _best[kv.Key] = I(kv.Value);
            }
            catch (Exception e) { Debug.LogWarning("darts: best legs unreadable: " + e.Message); }
        }

        void SaveBest()
        {
            if (!BestPersist)
                return;
            var d = new GdDict<string, object?>();
            foreach (var kv in _best)
                d[kv.Key] = kv.Value;
            try { Casino.Session.Wallets.Files.WriteAtomic(BestPath, GdJson.Stringify(d)); }
            catch (Exception e) { Debug.LogWarning("darts: best legs not saved: " + e.Message); }
        }

        static string BestKey(int pid) => Store.Keys.TryGetValue(pid, out var k) && !string.IsNullOrEmpty(k) ? k : "pid" + pid;
        public long BestOf(int pid) => _best.Get(BestKey(pid), 0);

        protected override void Begin(bool alone)
        {
            Gm.Start(alone, D.First);
            _stuck.Clear();
            _pause = 0;
            Up();
            SendGameTo(-1);
        }

        /// <summary>The next dart comes up to the eye: another hand's sway, as drunk as they are now.</summary>
        void Up()
        {
            No++;
            _seed = _rnd.Next(1 << 20);
            _up = 0;
            _buzz = Math.Round(Casino.Bar?.BuzzOf((int)D.P[Thrower].Pid) ?? 0);
            _shown[0] = _shown[1] = _shown[2] = 0;
        }

        protected override void Ended() => _pause = 0;

        protected override void PlayTick(double dt)
        {
            if (_pause > 0)
            {
                _pause -= dt;
                if (_pause <= 0)
                {
                    if (Gm.Winner >= 0)
                    {
                        Decided();
                        return;
                    }
                    if (Gm.Over)
                    {
                        _stuck.Clear();
                        Gm.Next();
                    }
                    Up();
                    SendGameTo(-1);
                }
                return;
            }
            _up += dt;
            if (Napping)
                return;
            if (Gm.TickClock(dt))
            {
                LateN++;
                _pause = Gm.Over ? Pull : 0.8;
                SendGameTo(-1);
            }
        }

        void Decided()
        {
            if (D.Stage == DuelStage.Play)
            {
                D.Won(Gm.Winner);
                return;
            }
            int pid = (int)D.P[D.Practiser].Pid;
            long was = BestOf(pid), now = Gm.Thrown[0];
            if (was == 0 || now < was)
            {
                _best[BestKey(pid)] = now;
                SaveBest();
            }
            SendGameTo(-1);
            D.EndPractice();
        }

        protected override void OnAsk(int pid, int place, string op, List<object?> a)
        {
            if (D.Stage != DuelStage.Practice && D.Stage != DuelStage.Play || place != Thrower || _pause > 0)
                return;
            switch (op)
            {
                case "s_aim":
                    if (a.Count >= 3)
                    {
                        for (int i = 0; i < 3; i++)
                            _shown[i] = Math.Clamp(Fin(F(a[i])), -1, 1);
                        Stream(pid, "_c_aim", (long)No, _shown[0], _shown[1], _shown[2]);
                    }
                    break;
                case "s_throw":
                    if (a.Count >= 7 && I(a[0]) == No && Arrived(place) && _up > 0.25)
                        Throw(a);
                    else
                    {
                        RefusedN++;
                        SendGameTo(pid);
                    }
                    break;
            }
        }

        static double Fin(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;

        /// <summary>[dart no, aim x, y, pressed, let go, breath from, to] on the hand's clock.</summary>
        void Throw(List<object?> a)
        {
            var d = new DartThrow { AimX = Lim(F(a[1]), 0.5), AimY = Lim(F(a[2]), 0.5), Press = Lim(F(a[3]), 1e4), Release = Lim(F(a[4]), 1e4), BreathFrom = Lim(F(a[5]), 1e4), BreathTo = Lim(F(a[6]), 1e4) };
            // (their clock started when they heard of this dart: a little behind ours. A time that can't be is made ours)
            if (d.Release > _up + 0.3 || d.Release < _up - 2.0)
            {
                double held = Math.Clamp(d.Release - d.Press, 0, 10);
                d.Release = _up;
                d.Press = _up - held;
            }
            if (d.Press < 0 || d.Press > d.Release)
                d.Press = Math.Max(0, d.Release - 0.05);
            var (x, y) = DartHand.Land(d, _seed, _buzz, _gauss);
            x = Math.Clamp(x, -0.55, 0.55);
            y = Math.Clamp(y, -0.6, 0.6);
            x = Math.Round(x * 1e4) / 1e4;
            y = Math.Round(y * 1e4) / 1e4;
            int pts = DartBoard.Points(x, y);
            LastDart = (x, y, pts);
            ThrownN++;
            int seat = Thrower;
            Gm.Score(pts);
            _stuck.Add((x, y));
            _pause = Gm.Over ? Pull : 0.75;
            Bcast("_c_throw", (long)No, (long)seat, x, y);
            SendGameTo(-1);
            Remark(d);
        }

        static double Lim(double v, double m) => Math.Clamp(Fin(v), -m, m);

        void Remark(DartThrow d)
        {
            int pid = (int)D.P[Thrower].Pid;
            double r = Math.Sqrt(LastDart.X * LastDart.X + LastDart.Y * LastDart.Y), off = Math.Sqrt((LastDart.X - d.AimX) * (LastDart.X - d.AimX) + (LastDart.Y - d.AimY) * (LastDart.Y - d.AimY));
            Her(pid, LoungeRemarks.OfDart(LastDart.X, LastDart.Y, off, Gm.Bust, Gm.Winner >= 0, Gm.Alone, _buzz, Casino.Voice.Rnd), OnBoard(0, 0), r > DartBoard.Edge);
        }

        protected override void SendGame(int pid)
        {
            if (No > 0)
                SendGameTo(pid);
        }

        void SendGameTo(int pid)
        {
            var pack = new List<object?>();
            foreach (long v in Gm.Pack())
                pack.Add(v);
            var scored = new List<object?>();
            foreach (int v in Gm.Scored)
                scored.Add((long)v);
            var st = new List<object?>();
            foreach (var (x, y) in _stuck)
            {
                st.Add(x);
                st.Add(y);
            }
            var args = new object?[] { (long)No, pack, (long)_seed, _buzz, scored, _up, st, D.P[0].Pid != 0 ? BestOf((int)D.P[0].Pid) : 0L, D.P[1].Pid != 0 ? BestOf((int)D.P[1].Pid) : 0L, _pause };
            if (pid < 0)
                Bcast("_c_darts", args);
            else
                ToPeerMsg(pid, "_c_darts", args);
        }

        // ------------------------------------------------------------------ the players' bodies (server)

        static Vec3 FloorAt(float x, float z) => L.At(new Vec3(x, 0, z));

        protected override (Vec3 Foot, Vec3 Facing) StanceOf(int i)
        {
            float z = CasinoRoom.DartsAt.Z, wall = CasinoRoom.LoungeX1;
            var east = new Vec3(1, 0, 0);
            if (D.Stage != DuelStage.Practice && D.Stage != DuelStage.Play)
                return (FloorAt(wall - 0.86f, z + (i == 0 ? -0.36f : 0.36f)), east);
            if (i == Thrower)
            {
                // (three thrown: up to the board to pull them, and back)
                if (_pause > 0 && Gm.Over && _pause < Pull - 0.45)
                    return (FloorAt(wall - 0.70f, z - 0.44f), Vec3.Normalize(new Vec3(0.7f, 0, 0.44f)));   // (from the side: the board and the scores stay in sight)
                return (FloorAt(wall - 0.09f - Oche - 0.22f, z - 0.13f), east);
            }
            return (FloorAt(wall - 3.05f, z + 1.15f), Vec3.Normalize(new Vec3(2.2f, 0, -1.1f)));
        }

        protected override Vec3 StepTo(Vec3 from, Vec3 to, float most)
        {
            var d = new Vec3(to.X - from.X, 0, to.Z - from.Z);
            float l = d.Length();
            return l <= most ? to : from + d / l * most;
        }
    }
}

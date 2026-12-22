using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Kart
{
    /// <summary>The ground of a track as the handling feels it, without an engine: its heights, the two built ramps (Mount Kaboom's, the
    /// lake jump's), holes where there's water or lava, and its walls (rooms, tunnels, shells). Null track: a flat field.</summary>
    sealed class SimWorld : IKartWorld
    {
        readonly KartTrack? _t;
        readonly List<(Vector2 A, Vector2 B)> _walls = new List<(Vector2, Vector2)>();
        public Func<Vector2, double>? Extra;

        public SimWorld(KartTrack? t, bool walls = true)
        {
            _t = t;
            if (t == null || !walls)
                return;
            void Line(List<Vector2> w)
            {
                for (int i = 0; i < w.Count - 1; i++)
                    _walls.Add((w[i], w[i + 1]));
            }
            foreach (var (a, b, _) in t.Walls())
                _walls.Add((a, b));
            foreach (var d in t.Dips)
                foreach (double side in new[] { -1.0, 1.0 })
                    Line(t.Offset(d.S0 + 4.0, d.S1 - 4.0, side * d.HalfW));
            foreach (var sh in t.Shells)
            {
                var (l, r) = t.ShellWalls(sh);
                Line(l);
                Line(r);
            }
        }

        public void AddWall(Vector2 a, Vector2 b) => _walls.Add((a, b));

        public double H(Vector2 p)
        {
            double e = Extra?.Invoke(p) ?? double.NaN;
            if (!double.IsNaN(e))
                return e;
            if (_t == null)
                return 0.0;
            if (_t is VolcanoTrack && Math.Abs(p.X - VolcanoTrack.RampX) < _t.W * 0.5 && p.Y > VolcanoTrack.RampZ0 && p.Y < VolcanoTrack.RampZ1)
                return 0.05 + (p.Y - VolcanoTrack.RampZ0) * 0.13;
            if (_t is ParkTrack pk && Math.Abs(p.X - ParkTrack.RampTop.X) < ParkTrack.RampW * 0.5)
            {
                double u = p.Y - ParkTrack.RampTop.Y + ParkTrack.RampLen;
                if (u > 0.0 && u < ParkTrack.RampLen)
                    return Math.Max(_t.GroundH(p), GdMath.Lerp(pk.RampFootY, pk.RampLipY, u / ParkTrack.RampLen));
            }
            if (_t is VolcanoTrack && _t.IsWater(p))   // (the others' water has a bed: their heights)
                return -60.0;
            return _t.GroundH(p);
        }

        public bool Ray(Vector3 from, Vector3 to, out Vector3 pos, out Vector3 nrm)
        {
            nrm = GdVec.Up;
            pos = to;
            var d = to - from;
            double Over(double k)
            {
                var p = from + d * (float)k;
                return p.Y - H(new Vector2(p.X, p.Z));
            }
            double a = Over(0.0), b = Over(1.0);
            if (a < 0.0 || b > 0.0)
                return false;
            double lo = 0.0, hi = 1.0, k = 0.5;
            for (int i = 0; i < 12; i++)
            {
                k = i < 3 && a - b > 1e-6 ? lo + (hi - lo) * a / (a - b) : (lo + hi) * 0.5;
                double o = Over(k);
                if (Math.Abs(o) < 0.0005)
                    break;
                if (o > 0.0) { lo = k; a = o; }
                else { hi = k; b = o; }
            }
            pos = from + d * (float)k;
            var q = new Vector2(pos.X, pos.Z);
            const float E = 0.05f;
            double gx = (H(q + new Vector2(E, 0)) - H(q - new Vector2(E, 0))) / (2 * E), gz = (H(q + new Vector2(0, E)) - H(q - new Vector2(0, E))) / (2 * E);
            if (Math.Abs(gx) < 1.5 && Math.Abs(gz) < 1.5)   // (a lip: flat)
                nrm = Vector3.Normalize(new Vector3((float)-gx, 1f, (float)-gz));
            return true;
        }

        public bool Wall(in KartPose at, Vector3 up, Vector3 vel, double dt, out Vector3 nrm)
        {
            nrm = Vector3.Zero;
            if (_walls.Count == 0)
                return false;
            var p = new Vector2(at.P.X, at.P.Z) + new Vector2(vel.X, vel.Z) * (float)(dt * 1.5);
            double best = 0.8;
            foreach (var (a, b) in _walls)
            {
                var r = KartTrack.Seg(p, a, b);
                if (r.D >= best)
                    continue;
                best = r.D;
                var n = p - (a + (b - a) * (float)r.T);
                if (n.LengthSquared() > 1e-6f)
                    nrm = Vector3.Normalize(new Vector3(n.X, 0f, n.Y));
            }
            return nrm != Vector3.Zero;
        }
    }

    /// <summary>One kart in the simulator: the real handling, moved as the engine moves it.</summary>
    sealed class SimKart : IKartBody
    {
        public KartPose Pose = new KartPose { Q = Quaternion.Identity };
        public KartDriveState D;
        public KartRacer R;
        public string Surface = "road";
        public int Sc = -1;
        public Vector3 Position => Pose.P;
        public Vector3 Velocity { get => Pose.V; set => Pose.V = value; }
        public Vector3 BasisZ => Vector3.Transform(GdVec.Back, Pose.Q);
        public Vector2 At => new Vector2(Pose.P.X, Pose.P.Z);
        public Vector2 Nose { get { var z = BasisZ; return new Vector2(-z.X, -z.Z).Normalized(); } }
        public double Speed => new Vector2(Pose.V.X, Pose.V.Z).LengthGd();
        /// <summary>The body's angle across the way it's going (degrees).</summary>
        public double SlipDeg => Speed < 1.0 ? 0.0 : Math.Abs(Nose.AngleTo(new Vector2(Pose.V.X, Pose.V.Z).Normalized())) * 180.0 / Math.PI;

        public SimKart(int pid = 2, bool cpu = true, KartTune? tune = null)
        {
            R = new KartRacer { Pid = pid, Cpu = cpu, Kart = this };
            R.C.Tune = tune ?? KartTune.Default;
            R.C.Top = R.C.BaseTop = R.C.Tune.Top;
            D = new KartDriveState(R.C);
        }

        public void Put(Vector3 p, double yaw, double speed = 0.0)
        {
            Pose.P = p;
            Pose.Q = Quaternion.CreateFromAxisAngle(GdVec.Up, (float)yaw);
            Pose.V = -Vector3.Transform(GdVec.Back, Pose.Q) * (float)speed;
            Pose.W = Vector3.Zero;
            D.Clear();
        }

        /// <summary>The handling, then what PhysX does with it (its damping, the move, the turn).</summary>
        public void Step(KartInput inp, double dt, IKartWorld w)
        {
            KartHandling.Step(ref Pose, D, inp, dt, w);
            Pose.V *= (float)(1.0 - 0.1 * dt);
            Pose.P += Pose.V * (float)dt;
            double a = Pose.W.LengthGd() * dt;
            if (a > 1e-7)
                Pose.Q = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(Pose.W), (float)a) * Pose.Q);
        }
    }

    /// <summary>A race in the simulator: the mode's own tick (Unity's KartRaceMode.RacerTick) without an engine.</summary>
    sealed class KartSim
    {
        public const double Dt = 1.0 / 60.0;

        public sealed class Host : IKartRaceHost
        {
            public string LabName = "kart_sim";
            public double Skill = 0.75;
            public readonly Dictionary<int, double> Skills = new Dictionary<int, double>();
            public string Lab => LabName;
            public void Announce(string text, bool big) { }
            public void Snd(string ev, Vector3 pos, double size, double pitch) { }
            public void SndTo(int pid, string ev, double vol) { }
            public void SndX(string ev, Vector3 pos, double size, double pitch, int skip) { }
            public void Fx(string kind, Vector3 pos, double size) { }
            public void LogLine(string line) { }
            public bool IsBot(int pid) => false;
            public bool InRoster(int pid) => false;
            public bool HasBody(int pid) => false;
            public void RecordStats() { }
            public double BotSkill(int pid) => Skills.TryGetValue(pid, out double s) ? s : Skill;
        }

        public readonly KartTrack T;
        public readonly KartRace Race;
        public readonly SimWorld World;
        public readonly List<SimKart> Karts = new List<SimKart>();
        public readonly GodotGlobalRandom G;
        public readonly List<string> Log = new List<string>();
        public bool Hazards = true;
        /// <summary>A CPU's pace (share of the top speed): Unity's CpuPace.</summary>
        public double Pace = 0.95;
        public int Hits, Fell, Rescues, Walls, Stuck;
        /// <summary>Drives a kart instead of the CPU driver.</summary>
        public Func<SimKart, KartInput>? Driver;
        /// <summary>People among the CPUs: who drives this kart (its pid); the CPUs' own paces and skills (<see cref="People"/>).</summary>
        public readonly Dictionary<int, Func<SimKart, KartInput>> By = new Dictionary<int, Func<SimKart, KartInput>>();
        readonly Dictionary<int, double> _pace = new Dictionary<int, double>();

        /// <summary>A live race: this kart is a person's, the others CPUs of these skills, at the pace the game gives them.</summary>
        public void People(int pid, Func<SimKart, KartInput> drive, params double[] skills)
        {
            var h = (Host)Race.H;
            h.LabName = "";
            By[pid] = drive;
            Race.ByPid[pid].Cpu = false;
            int i = 0;
            foreach (var k in Karts)
            {
                if (k.R.Pid == pid)
                    continue;
                double sk = skills[i++ % skills.Length];
                h.Skills[k.R.Pid] = sk;
                k.R.Sk = null;
                _pace[k.R.Pid] = KartRace.CpuPace(sk);
            }
        }
        public Action<SimKart>? Each;
        readonly Dictionary<int, (double Prog, double T)> _stuck = new Dictionary<int, (double, double)>();

        public KartSim(string track, uint seed, KartTune? tune = null, int karts = 1, bool walls = true) : this(KartTracks.Make(track)!, seed, tune, karts, walls) { }

        public KartSim(KartTrack track, uint seed, KartTune? tune = null, int karts = 1, bool walls = true)
        {
            T = track;
            World = new SimWorld(T, walls);
            Race = new KartRace(new Host(), T, track.Id) { Laps = 99, BotWants = (_, __) => (false, false) };
            Race.SetTune(tune ?? KartTune.Default);
            G = new GodotGlobalRandom(seed);
            for (int i = 0; i < karts; i++)
            {
                var k = new SimKart(2 + i, true, Race.Tune);
                Race.Add(k.R);
                var at = T.GridPos(i);
                k.Put(new Vector3(at.X, (float)(at.Y - 0.3), at.Z), 0.0);
                k.R.Lane = G.RandfRange(-2.8, 2.8);
                Race.Reroll(k.R, G);
                Karts.Add(k);
            }
        }

        void Reset(SimKart k, double s)
        {
            int i = Race.BehindWp(k.R, s);
            var face = (T.Wp[(i + 1) % T.Wp.Count] - T.Wp[i]).Normalized();
            k.Put(T.G3(T.Wp[i], 0.6), KartTrack.YawOf(face));
            k.R.RouteI = -1;
            k.R.SpinT = 0.0;
            k.Surface = "road";
            Race.HazardGrace(k.R);
        }

        public void Tick()
        {
            Race.RaceT += Dt;
            Race.Clock += Dt;
            Race.Bumps();
            foreach (var k in Karts)
            {
                var r = k.R;
                var pos = k.At;
                double rd = T.RoadDist(pos).D;
                var sd = T.ShortcutDist(pos);
                if (rd < T.W * 0.5 + 0.6)
                    k.Surface = "road";
                else if (sd.K >= 0 && sd.D < T.Shortcuts[sd.K].W * 0.5 + 0.4)
                {
                    k.Surface = "shortcut";
                    k.Sc = sd.K;
                }
                else if (!T.NoGrass(pos))
                    k.Surface = "grass";
                if (T.Fallen(pos, k.Pose.P.Y))
                {
                    Fell++;
                    Log.Add("kart " + r.Pid + " fell at " + pos.ToString("0.0") + " t " + Race.RaceT.ToString("0.0") + " v " + k.Speed.ToString("0.0"));
                    Reset(k, r.S);
                    continue;
                }
                Race.Progress(r, pos);
                if (Race.OffTrack(r, pos, Dt, T.OnRoof(pos, k.Pose.P.Y)))
                {
                    Rescues++;
                    Log.Add("kart " + r.Pid + " rescued at " + pos.ToString("0.0") + " s " + r.S.ToString("0") + " t " + Race.RaceT.ToString("0.0"));
                    Reset(k, Race.RescueS(r));
                    Race.Rescued(r);
                    continue;
                }
                if (Hazards && Race.HazardTick(r, pos, Dt, k.Pose.P.Y - T.GroundH(pos)))
                    Hits++;
                double top = Race.Tune.Top * (Driver != null ? 1.0 : By.ContainsKey(r.Pid) ? 1.0 + 0.06 * r.Rank / Math.Max(1, Karts.Count - 1)
                    : _pace.TryGetValue(r.Pid, out double pc) ? pc * Race.CpuBand(r) : Pace);
                var fx = Race.EffectTick(r, Dt);
                top *= fx.Speed;
                top *= Race.DraftPull(r);
                k.R.C.BaseTop = top;
                k.D.AccelK = r.KickT > 0.0 ? KartRace.KickAccel : 1.0;
                if (k.Surface == "grass")
                {
                    top *= T.Offroad;
                    k.D.AccelK = 0.55;
                }
                else if (k.Surface == "shortcut")
                    top *= T.Shortcuts[k.Sc].Speed;
                k.R.C.Top = top;
                k.D.BeltK = T.BeltK(pos, Race.RaceT);
                k.D.GripK = fx.Grip;
                k.D.SteerK = fx.Steer;
                r.SlickT = Math.Max(0.0, r.SlickT - Dt);
                r.SpinT = Math.Max(0.0, r.SpinT - Dt);
                k.D.SpinT = r.SpinT;
                Race.Pads(r, pos, Dt);
                Race.Draft(r, Dt);
                KartInput inp;
                if (Driver != null)
                    inp = Driver(k);
                else if (By.TryGetValue(r.Pid, out var by))
                    inp = by(k);
                else
                {
                    Race.BotDrive(r, Dt, G);
                    inp = KartInput.From(r.Inp);
                }
                k.Step(inp, Dt, World);
                foreach (var e in k.D.Events)
                {
                    if (e.Name == "wall")
                        Walls++;
                    string key = "ev_" + e.Name + (e.Name is "boost" or "trick" ? ((int)e.K).ToString() : "");
                    Race.LabM[key] = (Race.LabM.TryGetValue(key, out var o) ? Convert.ToInt64(o) : 0L) + 1;
                }
                Each?.Invoke(k);
                k.D.Events.Clear();
                var st = _stuck.TryGetValue(r.Pid, out var q) ? q : (-1e9, Race.RaceT);
                if (r.Prog > st.Item1 + 2.0 || k.Surface == "shortcut")
                    _stuck[r.Pid] = (r.Prog, Race.RaceT);
                else if (Race.RaceT - st.Item2 > 5.0)
                {
                    Stuck++;
                    Log.Add("kart " + r.Pid + " stuck at " + pos.ToString("0.0"));
                    Reset(k, r.S);
                    _stuck[r.Pid] = (r.Prog, Race.RaceT);
                }
            }
            Race.Rank();
        }

        public void Run(double secs)
        {
            for (int i = 0; i < secs / Dt; i++)
                Tick();
        }

        public long M(string k) => Race.LabM.TryGetValue(k, out var v) ? Convert.ToInt64(v) : 0L;

        public string Counts()
        {
            var o = new List<string>();
            foreach (var kv in new SortedDictionary<string, object?>(ToDict()))
                o.Add(kv.Key + " " + kv.Value);
            return string.Join(", ", o);
        }

        Dictionary<string, object?> ToDict()
        {
            var d = new Dictionary<string, object?>();
            foreach (var kv in Race.LabM)
                d[kv.Key] = kv.Value;
            return d;
        }
    }
}

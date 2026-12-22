using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// kart_race.gd's rpcs, block <see cref="SmuckoDome.Net.MessageIds.Kart"/> (340): 341 _c_track, 342 _c_snd, 343 _c_snd2,
    /// 344 _c_sparks, 345 _c_me, 346 _c_standings, 347 _s_kin (client -&gt; server, unreliable ordered), 348 _c_ack
    /// (unreliable ordered), 349 _s_lab_net (net_lab.gd: the client's report), 350 the hazard clock (port).
    /// </summary>
    public sealed class KartTrackMsg : INetMessage
    {
        public string T = "";
        public int Cols = 2;
        public long Bs;
        /// <summary>(port) the cup label for the client's HUD and standings ("" = a single race).</summary>
        public string Cup = "";
        public int CupRace;
        public void Write(NetWriter w) { w.String(T); w.Int(Cols); w.Long(Bs); w.String(Cup); w.Int(CupRace); }
        public void Read(NetReader r) { T = r.String(); Cols = r.Int(); Bs = r.Long(); Cup = r.String(); CupRace = r.Int(); }
    }

    public sealed class KartSndMsg : INetMessage
    {
        public string Ev = "";
        public Vec3 Pos;
        public float Size = 1f, Pitch = 1f;
        public void Write(NetWriter w) { w.String(Ev); w.Vec3(Pos); w.Float(Size); w.Float(Pitch); }
        public void Read(NetReader r) { Ev = r.String(); Pos = r.Vec3(); Size = r.Float(); Pitch = r.Float(); }
    }

    public sealed class KartSparksMsg : INetMessage
    {
        public Vec3 Pos;
        public int Lvl;
        public float Size = 1f;
        public Vec3 Right;
        public void Write(NetWriter w) { w.Vec3(Pos); w.Int(Lvl); w.Float(Size); w.Vec3(Right); }
        public void Read(NetReader r) { Pos = r.Vec3(); Lvl = r.Int(); Size = r.Float(); Right = r.Vec3(); }
    }

    /// <summary>kart_race.gd:2440-2446 _send_me's dictionary: one player's own kart status (the prompt line).</summary>
    public sealed class KartMeMsg : INetMessage
    {
        public KartMe Me = new KartMe();
        public int K = -1;
        public void Write(NetWriter w)
        {
            w.Long(Me.Pos); w.Long(Me.N); w.Long(Me.Lap); w.Long(Me.Laps); w.String(Me.Item); w.Bool(Me.Roll); w.Bool(Me.Fin);
            w.Long(Me.Drift); w.String(Me.State); w.Int(K); w.Bool(Me.Jet); w.Bool(Me.Spin); w.Bool(Me.Shield); w.Bool(Me.Fined); w.Bool(Me.Slick); w.Bool(Me.Off);
        }
        public void Read(NetReader r)
        {
            Me = new KartMe
            {
                Pos = r.Long(), N = r.Long(), Lap = r.Long(), Laps = r.Long(), Item = r.String(), Roll = r.Bool(), Fin = r.Bool(), Drift = r.Long(),
                State = r.String(),
            };
            K = r.Int();
            Me.Jet = r.Bool(); Me.Spin = r.Bool(); Me.Shield = r.Bool(); Me.Fined = r.Bool(); Me.Slick = r.Bool(); Me.Off = r.Bool();
        }
    }

    /// <summary>(port) the race clock, to everyone watching: for a track's timed hazards (KartRaceMode.Clock.cs) and the start lights (.Lights.cs).</summary>
    public sealed class KartClockMsg : INetMessage
    {
        public float T;
        /// <summary>False before GO (the clock stands at 0).</summary>
        public bool Run;
        /// <summary>Seconds until the lights go green (0: they are).</summary>
        public float Green;
        /// <summary>How many karts are home.</summary>
        public byte Home;
        public void Write(NetWriter w) { w.Float(T); w.Bool(Run); w.Float(Green); w.Byte(Home); }
        public void Read(NetReader r) { T = r.Float(); Run = r.Bool(); Green = r.Float(); Home = r.Byte(); }
    }

    /// <summary>kart_race.gd:913-928 standings (the board between cup races).</summary>
    public sealed class KartStandingsMsg : INetMessage
    {
        public KartStandings S = new KartStandings();
        public void Write(NetWriter w)
        {
            w.String(S.Cup); w.Int(S.Race); w.String(S.Track); w.String(S.Next); w.String(S.NextTitle); w.Bool(S.Final);
            w.Int(S.Rows.Count);
            foreach (var row in S.Rows)
            {
                w.Int(row.Pid); w.String(row.Name); w.Bool(row.Cpu); w.Long(row.Pts); w.Long(row.Got);
                w.Int(row.Places.Count);
                foreach (var p in row.Places) w.Long(p);
            }
        }
        public void Read(NetReader r)
        {
            S = new KartStandings { Cup = r.String(), Race = r.Int(), Track = r.String(), Next = r.String(), NextTitle = r.String(), Final = r.Bool() };
            int n = r.Int();
            for (int i = 0; i < n; i++)
            {
                var row = new KartStandingRow { Pid = r.Int(), Name = r.String(), Cpu = r.Bool(), Pts = r.Long(), Got = r.Long() };
                int m = r.Int();
                for (int k = 0; k < m; k++) row.Places.Add(r.Long());
                S.Rows.Add(row);
            }
        }
    }

    /// <summary>kart_race.gd:1690-1701 _s_kin: one tick's numbered input from a predicting client.</summary>
    public sealed class KartKinMsg : INetMessage
    {
        public int Seq;
        public Vec2 Raw;
        public int B;
        public void Write(NetWriter w) { w.Int(Seq); w.Vec2(Raw); w.Int(B); }
        public void Read(NetReader r) { Seq = r.Int(); Raw = r.Vec2(); B = r.Int(); }
    }

    /// <summary>kart_race.gd:1704-1715 _c_ack: 21 floats (the acked seq, position, rotation, velocity, boost_t, boost_pow,
    /// spin_t, top, base_top, accel_k, grip_k, steer_k, locked, drafting).</summary>
    public sealed class KartAckMsg : INetMessage
    {
        public const int Len = 21;
        public readonly float[] A = new float[Len];
        public void Write(NetWriter w) { for (int i = 0; i < Len; i++) w.Float(A[i]); }
        public void Read(NetReader r) { for (int i = 0; i < Len; i++) A[i] = r.Float(); }
    }

    /// <summary>net_lab.gd: the --join client's measurements, to the server.</summary>
    public sealed class KartLabNetMsg : INetMessage
    {
        public GdDict<string, object?> D = new GdDict<string, object?>();
        public void Write(NetWriter w) => w.Var(D);
        public void Read(NetReader r) => D = (r.Var() as GdDict<string, object?>) ?? new GdDict<string, object?>();
    }
}

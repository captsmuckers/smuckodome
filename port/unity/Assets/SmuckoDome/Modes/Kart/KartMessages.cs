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
    /// (unreliable ordered), 349 _s_lab_net (net_lab.gd: the client's report), 350 the hazard clock (port),
    /// 351-358 the items (port): the hooks, a snatch, a kart's weapons, a thing made / gone, an item used, where a steered thing is,
    /// a theft, 359 the handling set (KartRaceMode.Feel.cs), 340 Lilith at the track.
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
            w.Long(Me.Drift); w.String(Me.State); w.Int(K); w.Bool(Me.Jet); w.Bool(Me.Spin); w.Bool(Me.Shield); w.Bool(Me.Slowed); w.Bool(Me.Slick); w.Bool(Me.Off);
        }
        public void Read(NetReader r)
        {
            Me = new KartMe
            {
                Pos = r.Long(), N = r.Long(), Lap = r.Long(), Laps = r.Long(), Item = r.String(), Roll = r.Bool(), Fin = r.Bool(), Drift = r.Long(),
                State = r.String(),
            };
            K = r.Int();
            Me.Jet = r.Bool(); Me.Spin = r.Bool(); Me.Shield = r.Bool(); Me.Slowed = r.Bool(); Me.Slick = r.Bool(); Me.Off = r.Bool();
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
        /// <summary>Seconds the rest have left, -1 = no hurry yet.</summary>
        public float Left = -1f;
        public void Write(NetWriter w) { w.Float(T); w.Bool(Run); w.Float(Green); w.Byte(Home); w.Float(Left); }
        public void Read(NetReader r) { T = r.Float(); Run = r.Bool(); Green = r.Float(); Home = r.Byte(); Left = r.Float(); }
    }

    /// <summary>(port) every hook, on any change: the kind on it (bits 0-1), 8 = it's there, 16 = the last lap: two on each. Empty: items are off.</summary>
    public sealed class KartHooksMsg : INetMessage
    {
        public readonly List<byte> H = new List<byte>();
        public void Write(NetWriter w) { w.VarInt(H.Count); foreach (var h in H) w.Byte(h); }
        public void Read(NetReader r) { H.Clear(); long n = r.VarInt(); for (int i = 0; i < n; i++) H.Add(r.Byte()); }
    }

    /// <summary>(port) a kart tore a weapon off a hook (looks only).</summary>
    public sealed class KartSnatchMsg : INetMessage
    {
        public int Pid, Hook;
        public void Write(NetWriter w) { w.VarInt(Pid); w.VarInt(Hook); }
        public void Read(NetReader r) { Pid = (int)r.VarInt(); Hook = (int)r.VarInt(); }
    }

    /// <summary>(port) what one kart carries and shows; sent when it changes, and all of them to a late joiner.</summary>
    public sealed class KartArmsMsg : INetMessage
    {
        public KartArmsState S = new KartArmsState();
        public void Write(NetWriter w)
        {
            w.VarInt(S.Pid); w.VarInt(S.Eid); w.VarInt(S.Flags);
            for (int i = 0; i < 2; i++)
            {
                w.Byte((byte)(S.Roll[i] >= 0 ? 200 + S.Roll[i] : KartRace.ItemIndex(S.Id[i]) + 1));   // (0 = empty)
                w.Byte((byte)S.Ammo[i]);
            }
        }
        public void Read(NetReader r)
        {
            S = new KartArmsState { Pid = (int)r.VarInt(), Eid = (int)r.VarInt(), Flags = (int)r.VarInt() };
            for (int i = 0; i < 2; i++)
            {
                int k = r.Byte();
                S.Ammo[i] = r.Byte();
                if (k >= 200)
                    S.Roll[i] = k - 200;
                else if (k > 0 && k <= KartRace.ItemTable.Count)
                    S.Id[i] = KartRace.ItemTable[k - 1].Id;
            }
        }
    }

    /// <summary>(port) something an item left in the world: enough to draw it from here on.</summary>
    public sealed class KartThingMsg : INetMessage
    {
        public KartThing T = new KartThing();
        public static KartThingMsg Of(KartThing t) => new KartThingMsg { T = t };
        public void Write(NetWriter w)
        {
            w.VarInt(T.Id); w.VarInt(T.Owner); w.String(T.Kind); w.Vec3(T.Pos); w.Vec3(T.Vel); w.Vec3(T.From); w.Vec3(T.To); w.Float((float)T.Age); w.Float((float)T.Life);
            w.Float((float)T.R); w.String(T.Item); w.Byte((byte)T.Ammo); w.Byte((byte)T.Class); w.VarInt(T.Target); w.Bool(T.Lost);
        }
        public void Read(NetReader r)
        {
            T = new KartThing
            {
                Id = (int)r.VarInt(), Owner = (int)r.VarInt(), Kind = r.String(), Pos = r.Vec3(), Vel = r.Vec3(), From = r.Vec3(), To = r.Vec3(), Age = r.Float(), Life = r.Float(),
                R = r.Float(), Item = r.String(), Ammo = r.Byte(), Class = (KartClass)r.Byte(), Target = (int)r.VarInt(), Lost = r.Bool(),
            };
        }
    }

    public sealed class KartThingGoneMsg : INetMessage
    {
        public int Id;
        /// <summary>"fade", "taken", "blast", "burn" or "blown" (KartRace.Remove).</summary>
        public string How = "";
        public void Write(NetWriter w) { w.VarInt(Id); w.String(How); }
        public void Read(NetReader r) { Id = (int)r.VarInt(); How = r.String(); }
    }

    /// <summary>(port) where a thing that steers itself is now (the missile, the gunship), ten times a second.</summary>
    public sealed class KartThingMoveMsg : INetMessage
    {
        public int Id;
        public Vec3 Pos, Vel;
        public void Write(NetWriter w) { w.VarInt(Id); w.Vec3(Pos); w.Vec3(Vel); }
        public void Read(NetReader r) { Id = (int)r.VarInt(); Pos = r.Vec3(); Vel = r.Vec3(); }
    }

    /// <summary>(port) a weapon was stolen (looks only).</summary>
    public sealed class KartStoleMsg : INetMessage
    {
        public int Thief, Victim, Item;
        public void Write(NetWriter w) { w.VarInt(Thief); w.VarInt(Victim); w.VarInt(Item); }
        public void Read(NetReader r) { Thief = (int)r.VarInt(); Victim = (int)r.VarInt(); Item = (int)r.VarInt(); }
    }

    /// <summary>(port) an item was used: its sound and flash (looks only).</summary>
    public sealed class KartUseMsg : INetMessage
    {
        public int Pid, Item;
        public bool Back;
        public void Write(NetWriter w) { w.VarInt(Pid); w.VarInt(Item); w.Bool(Back); }
        public void Read(NetReader r) { Pid = (int)r.VarInt(); Item = (int)r.VarInt(); Back = r.Bool(); }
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
        /// <summary>Whose: the kart's own number, new for every kart of every race. (An input of a cup's last race still on its way when the next one was loaded: its number was the
        /// newest there, and the joined driver, who counts from 1 again, wasn't heard for the whole race. 2026-12-23.)</summary>
        public int Kart;
        /// <summary>The newest one's number.</summary>
        public int Seq;
        /// <summary>The newest, and the few before it again (newest first): one lost on the way comes with the next.</summary>
        public readonly List<KartInputLine.One> Ins = new List<KartInputLine.One>();
        public const int Again = 2;

        public void Write(NetWriter w)
        {
            w.Int(Kart);
            w.Int(Seq);
            w.Int(Ins.Count);
            foreach (var o in Ins)
            {
                w.Vec2(o.Raw); w.Int(o.B);
                if ((o.B & KartHelp.Bit) == 0) continue;
                w.Float((float)o.Did.Steer); w.Float((float)o.Did.Thr); w.Float((float)o.Did.Hand); w.Bool(o.Did.LetGo);
            }
        }

        public void Read(NetReader r)
        {
            Kart = r.Int();
            Seq = r.Int();
            Ins.Clear();
            for (int n = System.Math.Min(r.Int(), Again + 1); n > 0; n--)
            {
                var o = new KartInputLine.One { Raw = r.Vec2(), B = r.Int() };
                if ((o.B & KartHelp.Bit) != 0)
                    o.Did = new KartHelp.Did { Steer = r.Float(), Thr = r.Float(), Hand = r.Float(), LetGo = r.Bool() };
                Ins.Add(o);
            }
        }
    }

    /// <summary>kart_race.gd:1704-1715 _c_ack: 30 floats (the acked seq, position, rotation, velocity, boost_t, boost_pow,
    /// spin_t, top, base_top, accel_k, grip_k, steer_k, locked, drafting; and since the new handling: which way it drifts, its charge, boosts stacked, the race time it was at, how often it's been put back on the road; and what decides about the drifts to come: the clean ones in a row and
    /// how long the next may take, no drift until, how young this one may still change sides).</summary>
    public sealed class KartAckMsg : INetMessage
    {
        public const int Len = 30;
        public readonly float[] A = new float[Len];
        /// <summary>For which kart (as <see cref="KartKinMsg.Kart"/>): an answer from the race before is none.</summary>
        public int Kart;
        public void Write(NetWriter w) { w.Int(Kart); for (int i = 0; i < Len; i++) w.Float(A[i]); }
        public void Read(NetReader r) { Kart = r.Int(); for (int i = 0; i < Len; i++) A[i] = r.Float(); }
    }

    /// <summary>net_lab.gd: the --join client's measurements, to the server.</summary>
    public sealed class KartLabNetMsg : INetMessage
    {
        public GdDict<string, object?> D = new GdDict<string, object?>();
        public void Write(NetWriter w) => w.Var(D);
        public void Read(NetReader r) => D = (r.Var() as GdDict<string, object?>) ?? new GdDict<string, object?>();
    }
}

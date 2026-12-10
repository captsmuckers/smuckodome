// Shared by the Elevator golden tests: the set-up tools/port_export/elevator.gd's _mode() / _player() make, and the
// call log / transform shapes the exporter writes.
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Elevator;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.Elevator
{
    public static class ElevatorKit
    {
        /// <summary>Floats from Vector3/Transform3D maths: 32-bit, after a few dozen operations.</summary>
        public static readonly Tol Tol32 = new Tol(2e-4, 1e-4);

        /// <summary>_mode(n, floors, demo): the grid for n, the platform (tiles intact), riders 2..n+1 on their spots.</summary>
        public static ElevatorRules Mode(int n, int floors = 10, bool demo = true, long seed = 0)
        {
            var m = new ElevatorRules(new GodotGlobalRandom(seed));
            m.Title = "ELEVATOR OF DOOM";
            m.SetGrid(ElevatorRules.GridFor(n));
            m.Floors = floors;
            m.FloorN = floors;
            m.Demo = demo;
            m.BuildPlatform();
            for (int k = 0; k < n; k++)
                Player(m, 2 + k, true);
            return m;
        }

        /// <summary>_player(m, pid, rider)</summary>
        public static ElvBody Player(ElevatorRules m, int pid, bool rider)
        {
            var p = new ElvBody { Tag = "p" + pid, IsPlayer = true, Pid = pid, PName = "Rider" + pid, Mass = 60.0 };
            m.Players[pid] = p;
            if (rider)
            {
                p.Pos = m.SpawnPoint(pid, pid - 2);
                m.Alive[pid] = true;
            }
            else
            {
                p.Eliminated = true;
                p.Pos = ElevatorRules.Balcony + new Vector3(0f, 1.2f, 0.3f);
            }
            return p;
        }

        /// <summary>The exporter's _players_in rows: [pid, pos, vel, eliminated, mass(, in vehicle)].</summary>
        public static void SetPlayers(ElevatorRules m, JsonElement rows)
        {
            foreach (var r in rows.EnumerateArray())
            {
                var p = m.Players[r[0].GetInt32()];
                p.Pos = ModeJson.Vec(r[1]);
                p.Vel = ModeJson.Vec(r[2]);
                if (r.GetArrayLength() > 3)
                {
                    p.Eliminated = r[3].GetBoolean();
                    p.Mass = r[4].GetDouble();
                }
                if (r.GetArrayLength() > 5)
                    p.InVehicle = r[5].GetBoolean();
            }
        }

        public static object[] Xf(ElvXf x) => new object[] { ModeJson.V3(x.X), ModeJson.V3(x.Y), ModeJson.V3(x.Z), ModeJson.V3(x.Origin) };

        public static List<object> Calls(ElevatorRules m)
        {
            var o = new List<object>();
            foreach (var c in m.Log)
            {
                switch (c.Kind)
                {
                    case "slip": o.Add(new object[] { "slip", c.Text, c.B }); break;
                    case "force":
                    case "imp": o.Add(new object[] { c.Kind, c.Text, ModeJson.V3(c.V) }); break;
                    case "knock": o.Add(new object[] { "knock", c.Text, c.X }); break;
                    case "spawn": o.Add(new object[] { "spawn", c.Text, ModeJson.V3(c.V), c.Text2, c.X }); break;
                    case "despawn": o.Add(new object[] { "despawn", c.Text }); break;
                    case "say": o.Add(new object[] { "say", c.Text, c.B }); break;
                    case "fx": o.Add(new object[] { "fx", c.Text, ModeJson.V3(c.V), c.X }); break;
                    case "sfx": o.Add(new object[] { "sfx", c.Text, c.X }); break;
                    case "led": o.Add(new object[] { "led", c.Text, c.Text2 }); break;
                    case "flash": o.Add(new object[] { "flash", c.I, c.Text, c.Text2 }); break;
                    case "respawn": o.Add(new object[] { "respawn", c.Text, ModeJson.V3(c.V) }); break;
                    case "pies": o.Add(new object[] { "pies", c.I }); break;
                    case "reskin": o.Add(new object[] { "reskin", c.I, c.Text }); break;
                    case "flag": o.Add(new object[] { "flag", c.I, c.B }); break;
                    case "event": o.Add(new object[] { "event", c.Text }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            m.Log.Clear();
            return o;
        }

        public static List<object[]> Pairs<T>(GdDict<int, T> d)
        {
            var o = new List<object[]>();
            foreach (var kv in d)
                o.Add(new object[] { kv.Key, kv.Value! });
            return o;
        }

        public static List<object[]> PairsV(GdDict<int, Vector3> d)
        {
            var o = new List<object[]>();
            foreach (var kv in d)
                o.Add(new object[] { kv.Key, ModeJson.V3(kv.Value) });
            return o;
        }
    }
}

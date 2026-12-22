// scripts/modes/kart_race.gd:1773-2032 (the CPU driver) -> port/core/Kart/KartBot.cs (P4-KART-08), against
// golden/kart_bot (tools/port_export/kart_bot.gd: the real functions cut into one flat script, scripted kart states
// every tick). Replays the exporter's scripts exactly.
// 2026-12-21: the items were redesigned in the port. RETIRED: golden/kart_bot/item.json (when a CPU used the old twelve; the new
// rules: KartItemTests). The drives still replay: OldWants below is Godot's item clock, which shares the random draws.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartBotTests
    {
        sealed class Body : IKartBody
        {
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public Vector3 BasisZ { get; set; } = Vector3.UnitZ;
        }

        sealed class Host : IKartRaceHost
        {
            public string LabName = "";
            public readonly Dictionary<int, double> Skills = new Dictionary<int, double>();
            public string Lab => LabName;
            public void Announce(string text, bool big) { }
            public void Snd(string ev, Vector3 pos, double size, double pitch) { }
            public void SndTo(int pid, string ev, double vol) { }
            public void SndX(string ev, Vector3 pos, double size, double pitch, int skip) { }
            public void Fx(string kind, Vector3 pos, double size) { }
            public void LogLine(string line) { }
            public bool IsBot(int pid) => false;
            public bool InRoster(int pid) => Skills.ContainsKey(pid);
            public bool HasBody(int pid) => false;
            public void RecordStats() { }
            public double BotSkill(int pid) => GdMath.Clamp(Skills[pid], 0.0, 1.0);   // (bot_brain.gd skill: the roster's "skill")
        }

        /// <summary>Basis(Vector3.UP, yaw).z in Godot: sinf / cosf of the float angle.</summary>
        static Vector3 YawZ(double yaw) => new Vector3(MathF.Sin((float)yaw), 0f, MathF.Cos((float)yaw));

        static (KartRace Race, Host Host) Fresh(string track, string lab)
        {
            var h = new Host { LabName = lab };
            return (new KartRace(h, GoldenTracks.Make(track), track), h);
        }

        static KartRacer Racer(KartRace o, Host h, int pid, double skill, double lane)
        {
            var r = new KartRacer { Pid = pid, Cpu = true, Lane = lane, Kart = new Body() };
            o.Add(r);
            h.Skills[pid] = skill;
            return r;
        }

        static List<double[]> J(List<Vector2> vs)
        {
            var o = new List<double[]>();
            foreach (var v in vs) o.Add(new double[] { v.X, v.Y });
            return o;
        }

        [Test]
        public void Reroll() => Golden.Run("kart_bot", "reroll", item =>
        {
            var (o, h) = Fresh(item.In.Str("track"), item.In.Str("lab"));
            var r = Racer(o, h, 901, item.In.Double("skill"), 0.0);
            var g = new GodotGlobalRandom(0);
            g.Seed(item.In.Long("seed"));
            var outs = new List<object>();
            for (int k = 0; k < 6; k++)
            {
                o.Reroll(r, g, k == 5);
                outs.Add(new Dictionary<string, object?> { ["take"] = new List<bool>(r.ScTake), ["route"] = J(r.Route), ["narrow"] = new List<bool>(r.Narrow) });
            }
            return outs;
        });

        static Vector2 AtS(KartTrack t, double s, double lat)
        {
            int n = t.Wp.Count;
            double ss = GdMath.FPosMod(s, t.LapLen);
            int i = 0;
            while (i < n - 1 && t.Cum[i + 1] <= ss)
                i++;
            Vector2 a = t.Wp[i], b = t.Wp[(i + 1) % n];
            double f = (ss - t.Cum[i]) / Math.Max(t.Cum[i + 1] - t.Cum[i], 0.001);
            var d = (b - a).Normalized();
            return a.Lerp(b, f) + new Vector2(-d.Y, d.X) * (float)lat;
        }

        static Vector2 DirS(KartTrack t, double s)
        {
            int n = t.Wp.Count;
            double ss = GdMath.FPosMod(s, t.LapLen);
            int i = 0;
            while (i < n - 1 && t.Cum[i + 1] <= ss)
                i++;
            return (t.Wp[(i + 1) % n] - t.Wp[i]).Normalized();
        }
    }
}

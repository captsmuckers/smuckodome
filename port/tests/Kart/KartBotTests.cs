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

        static readonly string[] Items = { "pie", "sprinkler", "horn", "floatie", "cart", "gnome", "hoa", "blower" };

        /// <summary>kart_race.gd _bot_drive's item clock and _bot_item_now for the old items, as Godot had them.</summary>
        static bool OldWants(KartRace o, KartRacer r, GodotGlobalRandom g)
        {
            if (r.Item == "" || (r.BotT > 0.0 && !OldItemNow(o, r)))
                return false;
            r.BotT = g.RandfRange(1.5, 4.0) * (o.BotVary() ? GdMath.Lerp(0.6, 2.2, o.BotSk(r)) : 1.0);
            return true;
        }

        static bool OldItemNow(KartRace race, KartRacer r)
        {
            var v = r.Kart!;
            var fw = -v.BasisZ;
            foreach (var o in race.Racers)
            {
                if (o == r)
                    continue;
                var d = o.Kart!.Position - v.Position;
                d.Y = 0f;
                double dot = d.Normalized().Dot(fw), len = d.LengthGd();
                if (r.Item is "pie" or "cart" or "blower" ? len < 22.0 && dot > 0.85 : r.Item is "sprinkler" or "gnome" ? len < 14.0 && dot < -0.7 : r.Item == "horn" && len < 6.0)
                    return true;
            }
            return r.Item is "floatie" or "hoa";
        }

        [Test]
        public void Drive() => Golden.Run("kart_bot", "drive", item =>
        {
            var (o, h) = Fresh(item.In.Str("track"), item.In.Str("lab"));
            var rs = new List<KartRacer>();
            for (int k = 0; k < 3; k++)
                rs.Add(Racer(o, h, 901 + k, new[] { 0.2, 0.6, 0.95 }[k], new[] { -1.5, 0.0, 2.0 }[k]));
            o.Avoid.Add((new Vector2(1, -40), 0.6));
            var used = new List<object>();
            o.BotWants = (r, rng) =>
            {
                bool now = OldWants(o, r, rng);
                if (now && (r.PrevB & KartRace.ItemBtn) == 0)
                {
                    used.Add(new List<object> { r.Pid, r.Item });
                    r.Slots[0].Clear();
                }
                return (now, false);
            };
            var g = new GodotGlobalRandom(0);
            g.Seed(item.In.Long("seed"));
            foreach (var r in rs) o.Reroll(r, g);
            double dt = item.In.Double("dt");
            double lap = o.T.LapLen;
            var ticks = new List<object>();
            for (int t = 0; t < item.In.Int("ticks"); t++)
            {
                o.Clock += dt;
                var row = new List<object>();
                for (int ri = 0; ri < rs.Count; ri++)
                {
                    var r = rs[ri];
                    var c = r.C;
                    var body = (Body)r.Kart!;
                    double spMs = 11.0 + ri * 1.5 + 3.0 * Math.Sin(t * 0.05 + ri);
                    double s = GdMath.FPosMod(-5.0 + t * dt * spMs + ri * 9.0, lap);
                    double lat = 2.5 * Math.Sin(t * 0.11 + ri * 2.0);
                    var pos = AtS(o.T, s, lat);
                    var dir = DirS(o.T, s);
                    double yaw = Math.Atan2(-(double)dir.X, -(double)dir.Y) + 0.35 * Math.Sin(t * 0.17 + ri);
                    if (t % 97 == 40 + ri)
                        yaw += 2.0;   // knocked sideways
                    body.BasisZ = YawZ(yaw);
                    body.Position = new Vector3(pos.X, 0.5f, pos.Y);
                    var fw = -body.BasisZ;
                    body.Velocity = fw * (float)spMs;
                    c.Gnd = t % 23 != 0;
                    c.YawW = 0.6 * Math.Sin(t * 0.21 + ri);
                    int phase = (t + ri * 7) % 60;
                    c.Drift = phase > 20 && phase < 45;
                    c.Dir = (t / 60 + ri) % 2 == 0 ? 1.0 : -1.0;
                    c.Lvl = c.Drift ? Math.Clamp((phase - 20) / 8, 0, 3) : 0;
                    c.Charge = c.Drift ? (phase - 20) * 0.12 : 0.0;
                    r.SpinT = t % 131 == 70 + ri ? 0.6 : Math.Max(0.0, r.SpinT - dt);
                    if (t % 50 == 5 + ri * 3)
                        r.Slots[0].Id = Items[(t / 50 + ri) % 8];
                    used.Clear();
                    o.BotDrive(r, dt, g);
                    row.Add(new Dictionary<string, object?>
                    {
                        ["inp"] = new Dictionary<string, object?> { ["steer"] = r.Inp.Steer, ["thr"] = r.Inp.Thr, ["drift"] = r.Inp.Drift, ["drift_p"] = r.Inp.DriftP },
                        ["route_i"] = r.RouteI, ["bot_t"] = r.BotT, ["hop_cd"] = r.BotHopCd, ["prev_b"] = r.PrevB, ["used"] = new List<object>(used),
                        ["route_n"] = r.Route.Count, ["take"] = new List<bool>(r.ScTake),
                    });
                }
                ticks.Add(row);
            }
            return ticks;
        });
    }
}

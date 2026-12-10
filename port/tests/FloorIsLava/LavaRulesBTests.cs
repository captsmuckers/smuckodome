// Cards P4-FIL-09/10/11: the seeded rounds of golden/lava_rules/sessions.json (tools/port_export/lava_rules.gd, card
// P4-FIL-02) replayed through LavaRules: the engine calls tick by tick and the snapshots (B), the round's end (C).
// LavaRulesReplay reproduces the exporter's session loop (_session / _decide) from the recorded events.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    /// <summary>The exporter's roster: no Net.players; a body's name; nobody is a bot (is_bot_id is shimmed false).</summary>
    sealed class LavaRoster : IRosterView
    {
        public LavaRules? R;
        public bool IsBotClient(int pid) => false;
        public bool InRoster(int pid) => R != null && R.PlayersByPeer.Has(pid);
        public bool HasBody(int pid) => R != null && R.PlayersByPeer.Has(pid);
        public bool InLab => false;
        public string NameOf(int pid) => R != null && R.PlayersByPeer.Has(pid) && R.PlayersByPeer[pid].Pname != "" ? R.PlayersByPeer[pid].Pname : "someone";
    }

    static class LavaRulesJson
    {
        public const double DT = 1.0 / 60.0;
        static readonly Dictionary<long, LavaBuild> Built = new Dictionary<long, LavaBuild>();

        public static object? J(object? v)
        {
            switch (v)
            {
                case Vector3 v3: return LavaBuildJson.V3(v3);
                case Vector2 v2: return new[] { v2.X, v2.Y };
                case double d: return LavaBuildJson.D(d);
                case List<int> li: return li;
                case object?[] arr: return arr.Select(J).ToList();
            }
            return v;
        }

        public static object?[] Call(LavaCall c)
        {
            var o = new object?[c.Args.Length + 1];
            o[0] = c.Kind;
            for (int i = 0; i < c.Args.Length; i++)
                o[i + 1] = J(c.Args[i]);
            return o;
        }

        /// <summary>The exporter's _drain: the game's calls, the critters', each player's, each body's.</summary>
        public static List<object?[]> Drain(LavaRules m)
        {
            var all = new List<LavaCall>();
            all.AddRange(m.Log); m.Log.Clear();
            all.AddRange(m.EnLog); m.EnLog.Clear();
            foreach (var p in m.PlayersByPeer.Values()) { all.AddRange(p.Log); p.Log.Clear(); }
            foreach (var e in m.Made) { all.AddRange(e.Log); e.Log.Clear(); }
            return all.Select(Call).ToList();
        }

        public static List<object> Pairs<TV>(GdDict<int, TV> d, Func<TV, object?>? f = null)
        {
            var o = new List<object>();
            foreach (var k in d.Keys())
                o.Add(new object?[] { k, f != null ? f(d[k]) : J(d[k]) });
            return o;
        }

        public static object?[] PieceOut(LavaPiece pc)
        {
            var e = pc.E;
            return new object?[] { e.Eid, pc.K, pc.Wet, pc.B, pc.Tipped, pc.WetT, pc.Pushed, LavaBuildJson.V3(e.Pos), e.LinearDamp,
                e.AngularDamp, e.Health, e.State, e.Dead };
        }

        /// <summary>The exporter's _mk: tower s built dedicated (FIL-07), a LavaRules on it.</summary>
        public static LavaRules Mk(long s, long rseed = 0)
        {
            var b = new LavaBuild(true);
            b.BuildLayout(s);
            var roster = new LavaRoster();
            var m = new LavaRules(b, roster, new GodotGlobalRandom(rseed));
            roster.R = m;
            return m;
        }

        /// <summary>The exporter's _add_players: pids 2.., named P2.., at round_spawn.</summary>
        public static void AddPlayers(LavaRules m, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var p = new LavaPlayer { PeerId = i + 2, Pname = "P" + (i + 2).ToString(System.Globalization.CultureInfo.InvariantCulture) };
                p.Pos = m.RoundSpawn(p.PeerId, i);
                m.PlayersByPeer[p.PeerId] = p;
            }
        }
    }

    /// <summary>One session of the exporter, replayed: calls per tick, snapshots, the end.</summary>
    sealed class LavaRulesReplay
    {
        public readonly List<object> Calls = new List<object>();
        public readonly List<object> Snaps = new List<object>();
        public Dictionary<string, object?> End = new Dictionary<string, object?>();

        public LavaRulesReplay(GoldenItem item)
        {
            var m = LavaRulesJson.Mk(item.In.Long("s"));
            LavaRulesJson.AddPlayers(m, item.In.Int("n"));
            foreach (var p in m.PlayersByPeer.Values())
                p.Ground = LavaPlayer.Static;
            m.Phase = "play";
            m.RoundN = 1;
            m.G.Seed(item.In.Long("rseed"));
            m.SetupRound(1);
            Calls.Add(new object[] { 0, LavaRulesJson.Drain(m) });
            var events = item.In.List("events");
            int ei = 0;
            int ticks = item.In.Int("ticks");
            for (int t = 1; t <= ticks; t++)
            {
                bool snap = t % 120 == 0;
                m.LogForces = snap;
                if (t % 60 == 1)
                    while (ei < events.Count && events[ei].Int("t") == t)
                        Apply(m, events[ei++]);
                foreach (var pid in m.PlayersByPeer.Keys())
                {
                    var p = m.PlayersByPeer[pid];
                    if (m.Toast.Has(pid))
                    {
                        m.Inputs[pid] = m.LurkerBot(p, pid, m.Clock);
                        p.Pos += p.LinearVelocity * (float)LavaRulesJson.DT;
                    }
                }
                if (m.Phase == "play")
                    m.RoundTick(LavaRulesJson.DT);
                m.ParkourSfx(LavaRulesJson.DT);
                if (m.Phase == "post")
                    m.LurkTick(LavaRulesJson.DT);
                m.PiecesTick(LavaRulesJson.DT);
                var c = LavaRulesJson.Drain(m);
                if (c.Count > 0)
                    Calls.Add(new object[] { t, c });
                if (snap || m.Phase != "play")
                    Snaps.Add(Snap(m, t));
                if (m.Phase != "play")
                    break;
            }
            var winners = m.Ended ?? m.TimeoutWinners();
            End = new Dictionary<string, object?>
            {
                ["winners"] = winners, ["round_len"] = m.RoundLen, ["clock"] = m.Clock, ["rank"] = LavaRulesJson.Pairs(m.ResultsRank()),
                ["unit"] = LavaRules.ResultsUnit(), ["lines"] = m.RoundLines(),
                ["records"] = new object[] { LavaRulesJson.Pairs(m.RecHi), LavaRulesJson.Pairs(m.RecRoof) },
                ["firsts"] = LavaRulesJson.Pairs(m.Firsts), ["hotfoots"] = LavaRulesJson.Pairs(m.Hotfoots),
                ["first_in"] = LavaRulesJson.Pairs(m.FirstIn), ["pushed_in"] = LavaRulesJson.Pairs(m.PushedIn),
                ["swaps"] = LavaRulesJson.Pairs(m.Swaps), ["lurker_toasts"] = LavaRulesJson.Pairs(m.LurkerToasts),
                ["splashes"] = LavaRulesJson.Pairs(m.Splashes), ["splash_hits"] = LavaRulesJson.Pairs(m.SplashHits),
                ["arr"] = LavaRulesJson.Pairs(m.Arr, l => l), ["toast_on"] = LavaRulesJson.Pairs(m.ToastOn), ["open_t"] = LavaRulesJson.Pairs(m.OpenT),
                ["toasts_total"] = m.ToastsTotal, ["wall_bad"] = m.WallBad, ["peak"] = m.PeakPieces,
            };
            var per = new List<object>();
            foreach (var pid in m.PlayersByPeer.Keys())
            {
                var p = m.PlayersByPeer[pid];
                foreach (var ph in new[] { "play", "post" })
                {
                    m.Phase = ph;
                    per.Add(new object?[] { pid, ph, m.VoiceFx(pid), m.ClipSkip(pid), LavaBuildJson.V3(m.UnstuckPoint(p)), m.UnstuckAllowed(p) });
                }
            }
            m.Phase = "play";
            End["per"] = per;
            End["lines_play"] = m.RoundLines();
            End["extra"] = m.ExtraResults();
            End["awarded"] = m.Scoring.Awarded.Select(a => (object)new object[] { a.Peer, a.Title, a.Kind }).ToList();
        }

        static void Apply(LavaRules m, JsonElement ev)
        {
            if (ev.Has("slap"))
            {
                var ab = ev.Get("slap").IntList();
                m.OnSlap(m.PlayersByPeer[ab[0]], m.PlayersByPeer[ab[1]]);
                return;
            }
            if (ev.Has("fell"))
            {
                m.OnPlayerFell(m.PlayersByPeer[ev.Int("fell")]);
                return;
            }
            if (ev.Has("splat"))
            {
                var sv = ev.Get("splat").IntList();
                var blob = m.Made.First(e => e.Eid == sv[0]);
                m.OnSplat(blob, m.PlayersByPeer[sv[1]]);
                return;
            }
            var p = m.PlayersByPeer[ev.Int("pid")];
            if (ev.Has("pos"))
                p.Pos = LavaBuildJson.ReadV3(ev.Get("pos"));
            var g = ev.Get("ground");
            if (g.ValueKind == JsonValueKind.String)
                p.Ground = g.GetString() == "s" ? LavaPlayer.Static : null;
            else
                p.Ground = m.Pieces[g[1].GetInt32()].E;
            p.Climbing = ev.Bool("climb");
            p.AirT = ev.Double("air");
            p.LinearVelocity = LavaBuildJson.ReadV3(ev.Get("vel"));
            p.Mantles = ev.Int("mantles");
        }

        static Dictionary<string, object?> Snap(LavaRules m, int t)
        {
            var pls = new List<object>();
            foreach (var pid in m.PlayersByPeer.Keys())
            {
                var p = m.PlayersByPeer[pid];
                pls.Add(new object?[] { pid, LavaBuildJson.V3(p.Pos), LavaBuildJson.V3(p.LinearVelocity), p.Eliminated, p.Parkour,
                    p.CollisionLayer, p.GravityScale, p.GrabLock });
            }
            return new Dictionary<string, object?>
            {
                ["t"] = t, ["clock"] = m.Clock, ["lava_y"] = m.LavaY, ["lk"] = new List<int>(m.Lk), ["pause"] = m.Pause, ["rising"] = m.Rising,
                ["fire"] = m.Fire.Keys(), ["toast"] = m.Toast.Keys(), ["touch"] = LavaRulesJson.Pairs(m.Touch),
                ["immune"] = LavaRulesJson.Pairs(m.ImmuneT), ["best"] = LavaRulesJson.Pairs(m.Best),
                ["last_perch"] = LavaRulesJson.Pairs(m.LastPerch),
                ["drag"] = LavaRulesJson.Pairs(m.Drag, d => new Dictionary<string, object?> { ["t"] = d[0], ["cd"] = d[1] }),
                ["splash_cd"] = LavaRulesJson.Pairs(m.SplashCdT), ["pieces"] = m.Pieces.Select(pc => (object)LavaRulesJson.PieceOut(pc)).ToList(),
                ["players"] = pls,
            };
        }
    }

    public class LavaRulesBTests
    {
        static readonly Dictionary<string, LavaRulesReplay> Cache = new Dictionary<string, LavaRulesReplay>();

        internal static LavaRulesReplay Replay(GoldenItem item)
        {
            if (!Cache.TryGetValue(item.Id, out var r))
                Cache[item.Id] = r = new LavaRulesReplay(item);
            return r;
        }

        /// <summary>Every engine call of 20 seeded rounds, tick by tick, in order (lava machine, touch, toast, lurkers,
        /// furniture, floors, bounds).</summary>
        [Test]
        public void SessionCalls() 
        {
            foreach (var item in Golden.Items("lava_rules", "sessions"))
                Golden.Check(item, Replay(item).Calls, "calls", Tol.Float32);
        }

        /// <summary>The state every 2 s (and at the end): lava, lids, fire / toast sets, timers, pieces, players.</summary>
        [Test]
        public void SessionSnaps() 
        {
            foreach (var item in Golden.Items("lava_rules", "sessions"))
                Golden.Check(item, Replay(item).Snaps, "snaps", Tol.Float32);
        }
    }
}

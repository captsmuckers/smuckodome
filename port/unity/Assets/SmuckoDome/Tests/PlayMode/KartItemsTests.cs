using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// The redesigned kart items in the real physics and over the real wire (2026-12-21; the rules alone:
    /// port/tests/Kart/KartItemTests.cs). Every item hits a kart that's in its way and misses one that got out of it; nobody is
    /// out of control for more than 1.2 s or touched in the two seconds after; two slots in order; a wreck's weapon taken
    /// by another kart; whole races of sixteen with everything on; a late joiner who sees it all.
    /// </summary>
    public class KartItemsTests
    {
        static long L(GdDict<string, object?> m, string k) => m.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;
        static double D(GdDict<string, object?> m, string k) => m.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v) : 0.0;

        static SessionPeer Host(string lab, string track = "")
        {
            KartRaceMode.LabOverride = lab;
            KartRaceMode.TrackArg = track;
            KartRaceMode.CupState = null;
            KartRaceMode.LastTrack = "";
            var srv = SessionPeer.Server(LabPort.At(19), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("kart");
            return srv;
        }

        static void Done()
        {
            KartRaceMode.LabOverride = "";
            KartRaceMode.TrackArg = "";
            KartRaceMode.CupState = null;
            KartRaceMode.Riot = false;
            KartRaceMode.ItemsOff = false;
        }

        /// <summary>The stage: Maple Court's first straight (it runs up -Z), nobody driving, no weapons in hand.</summary>
        static KartRaceMode Stage(SessionPeer srv)
        {
            var m = (KartRaceMode)srv.Session.Mode!;
            for (int i = 0; i < 60 * 8 && m.Race!.State != "race"; i++)
                srv.Session.Tick();
            Assert.AreEqual("race", m.Race!.State);
            Assert.GreaterOrEqual(m.Racers.Count, 3);
            m.Race.Hooks.Clear();   // (no surprises in the way)
            return m;
        }

        static void Clean(KartRaceMode m)
        {
            foreach (var t in m.Race!.Things.ToArray())
                m.Race.Remove(t, "fade");
            for (int i = 0; i < m.Racers.Count; i++)
            {
                var r = m.Racers[i];
                KartRace.Disarm(r.R);
                KartRace.ClearEffects(r.R);
                r.R.HazT = r.R.ShieldT = r.R.GapT = 0.0;
                r.R.C.BoostT = 0.0;
                r.R.Spun = r.R.Hits = 0;
                r.R.OutRun = r.R.OutMax = 0.0;
                r.R.Rank = i;
                r.R.LabMv = Vec2.Zero;
                Put(r, 30, -20 - i * 6);
            }
        }

        static void Put(KartRaceMode.Racer r, double x, double z, double v = 0.0)
        {
            r.Kart.Position = new Vec3((float)x, 0.5f, (float)z);
            r.Kart.Rotation = System.Numerics.Quaternion.Identity;
            r.Kart.Velocity = new Vec3(0, 0, (float)-v);
            r.Kart.AngularVelocity = Vec3.Zero;
        }

        /// <summary>Everything a kart can suffer, watched every tick: never out of control for more than 1.2 s on end, never spun or
        /// set sliding in the two seconds after.</summary>
        sealed class Watch
        {
            readonly KartRaceMode _m;
            readonly Dictionary<int, (bool Out, double T, double EndedAt)> _s = new Dictionary<int, (bool, double, double)>();
            public double Longest, SoonestAgain = 99.0;
            public int Outs;
            /// <summary>How many weapons have been handed out (HandOut).</summary>
            public int Given;
            /// <summary>Not before this for a second try at one nobody used.</summary>
            public double Again;
            /// <summary>The most often one kart was put back on the road (fell, stuck, off the track).</summary>
            public int Put;
            public double OutT, AllT;
            /// <summary>Kart-seconds once the field is on its way (20 s), those with nothing in hand (not even in the cylinder), and
            /// the weapons carried then.</summary>
            public double WayT, EmptyT, HeldT;
            double _clock;
            public Watch(KartRaceMode m) { _m = m; }
            public void Tick(double dt = 1.0 / 60.0)
            {
                _clock += dt;
                foreach (var r in _m.Racers)
                {
                    if (r.R.Fin)
                        continue;
                    var s = _s.TryGetValue(r.R.Pid, out var was) ? was : (false, 0.0, -99.0);
                    bool now = r.R.SpinT > 0.0 || r.R.SlickT > 0.0;
                    AllT += dt;
                    if (now)
                        OutT += dt;
                    if (_m.Race!.RaceT > 20.0)
                    {
                        int held = r.R.Slots.Count(x => !x.Empty);
                        WayT += dt;
                        EmptyT += held == 0 ? dt : 0.0;
                        HeldT += held * dt;
                    }
                    if (now && !s.Item1)
                    {
                        Outs++;
                        SoonestAgain = Math.Min(SoonestAgain, _clock - s.Item3);
                        s = (true, 0.0, s.Item3);
                    }
                    if (now)
                        s = (true, s.Item2 + dt, s.Item3);
                    else if (s.Item1)
                        s = (false, 0.0, _clock);
                    Longest = Math.Max(Longest, s.Item2);
                    _s[r.R.Pid] = s;
                }
            }
            public void Check()
            {
                Assert.LessOrEqual(Longest, KartRace.SpinCap + 0.05, "never out of control for longer");
                Assert.GreaterOrEqual(SoonestAgain, KartRace.Mercy - 0.05, "never again in the two seconds after");
            }
        }

        // item, behind?, the victim: across and up the road from the user at (0, -10), its speed; where it is when it gets away
        static readonly (string Item, bool Back, double X, double Z, double V, double MissX, double MissZ)[] Scenes =
        {
            ("minigun", false, 0, -30, 0, 4.4, -26), ("shotgun", false, 1, -17, 0, 0, -23), ("shotgun", true, 0, -3, 0, 0, 3),
            ("uzis", false, 3.5, -10, 0, 3.5, -16), ("rpg", false, 0, -34, 0, 4.4, -34), ("rpg", true, 0, 6, 0, 4.2, 6),
            ("molotov", false, 0, -24, 0, 4.4, -24), ("molotov", true, 0, -5, 0, 4, -3), ("speaker", false, 3.5, -13, 0, 3.5, -20),
            ("crude", false, 0, 14, 13, 4.2, 14), ("mines", false, 0, 14, 13, 4.2, 14), ("decoy", false, 0, 14, 13, 4.2, 14), ("strapon", false, 0.6, -22, 0, 4.4, -22),
        };

        [UnityTest]
        public IEnumerator EveryItemHitsAndCanBeDodged()
        {
            try
            {
                using var srv = Host("kart_items");
                var m = Stage(srv);
                var R = m.Race!;
                Racer(m, out var me, out var o);
                var log = new List<string>();
                foreach (var c in Scenes)
                    foreach (bool hit in new[] { true, false })
                    {
                        Clean(m);
                        yield return null;
                        Put(me, 0, -10);
                        Put(o, hit ? c.X : c.MissX, hit ? c.Z : c.MissZ, c.V);
                        if (c.V > 0.0)
                            o.R.LabMv = new Vec2(0, -1);
                        for (int i = 0; i < 6; i++)
                            srv.Session.Tick();
                        long slips = L(R.LabM, "slips"), tires = L(R.LabM, "hit_uzis"), used = L(R.LabM, "used_" + c.Item);
                        Assert.IsTrue(R.Give(me.R, c.Item));
                        Assert.IsTrue(R.UseFront(me.R, c.Back), c.Item + " fires");
                        if (c.Item == "strapon")
                            me.R.LabMv = new Vec2(0, -1);
                        var w = new Watch(m);
                        float sideways = 0f;
                        for (int i = 0; i < 60 * 3; i++)
                        {
                            if (c.V > 0.0)
                                me.R.HazT = 1.0;   // (the user sits still beside its own trap; the test is who comes along)
                            srv.Session.Tick();
                            w.Tick();
                            if (c.V <= 0.0)
                                sideways = Math.Max(sideways, new Vec2(o.Kart.Velocity.X, o.Kart.Velocity.Z).Length());
                        }
                        bool got = c.Item == "crude" ? L(R.LabM, "slips") > slips : c.Item == "uzis" ? L(R.LabM, "hit_uzis") > tires : o.R.Spun > 0;
                        log.Add(c.Item + (c.Back ? " behind" : "") + (hit ? " hit " : " miss ") + (got ? "yes" : "no"));
                        Assert.AreEqual(hit, got, string.Join(", ", log));
                        Assert.AreEqual(used + 1, L(R.LabM, "used_" + c.Item));
                        if (c.Item != "strapon")   // (karts still bump softly: that one drives into it)
                            Assert.Less(sideways, 0.8f, c.Item + " shoves nobody");
                        Assert.AreEqual(0, me.R.Spun, c.Item + " leaves its user alone");
                        w.Check();
                    }
                Debug.Log("PCLAB kart_items: " + string.Join(", ", log));
                // the last ones have nobody to hit: a boost, and the shield against each kind of hit
                Clean(m);
                Put(me, 0, 0);
                me.R.LabMv = new Vec2(0, -1);
                for (int i = 0; i < 150; i++)
                    srv.Session.Tick();
                double v0 = me.Kart.Velocity.LengthGd(), top = 0.0;
                R.Give(me.R, "huffer");
                R.UseFront(me.R, false);
                for (int i = 0; i < 60; i++)
                {
                    srv.Session.Tick();
                    top = Math.Max(top, me.Kart.Velocity.LengthGd());
                }
                Assert.Greater(top, v0 * 1.25, "HUFFER: " + v0 + " to " + top);
                Clean(m);
                Put(me, 0, -10);
                Put(o, 0, -30);
                R.Give(o.R, "shield");
                R.UseFront(o.R, false);
                srv.Session.Tick();
                Assert.IsTrue(m.Arms[o.R.Pid].Has(KartArmsState.Shield));
                R.Give(me.R, "rpg");
                R.UseFront(me.R, false);
                for (int i = 0; i < 60; i++)
                    srv.Session.Tick();
                Assert.AreEqual(0, o.R.Spun, "NOT TODAY takes the rocket");
                Assert.IsFalse(m.Arms[o.R.Pid].Has(KartArmsState.Shield), "and is gone");
            }
            finally { Done(); }
        }

        /// <summary>What hunts you or falls on you (wave 2), in the real physics: each gets a kart that carries on as it was and misses
        /// one that does the right thing about it.</summary>
        [UnityTest]
        public IEnumerator WhatHuntsYouHitsAndCanBeDodged()
        {
            try
            {
                using var srv = Host("kart_items");
                var m = Stage(srv);
                var R = m.Race!;
                R.RaceT = 60.0;
                Racer(m, out var me, out var o);
                var log = new List<string>();
                // item, behind?, the victim's z and speed (the user stands at -10, or drives behind it), how long; what a clever victim does
                var up = new Vec2(0, -1);
                var scenes = new (string Item, double Z, double V, double Secs, Action<KartThing?> Dodge)[]
                {
                    ("clingy", -40, 0, 8.5, t => { if (t != null && t.Age > 1.0 && t.Age < 1.05) R.Put("smoke", o.R, new Vec3(0, 0, -32)); }),
                    ("safe", 20, 17, 3.0, _ => { if (o.R.LabMv == up) o.R.LabMv = Vec2.Zero; }),
                    ("sticky", -24, 0, 7.0, t => { if (t != null && t.Age > 4.0 && t.Target == o.R.Pid) { KartRace.Disarm(o.R); R.Give(o.R, "speaker"); R.UseFront(o.R, false); } }),
                    ("revolver", -24, 0, 1.0, _ => { }), ("flamer", -5, 0, 2.5, _ => { }),
                    ("gunship", 60, 17, 9.0, t => { if (o.R.LabMv == up && R.Things.Exists(x => x.Kind == "strike")) o.R.LabMv = Vec2.Zero; }),
                };
                foreach (var c in scenes)
                    foreach (bool hit in new[] { true, false })
                    {
                        Clean(m);
                        R.Rank();
                        yield return null;
                        // (places by hand: the victim leads, the user is next)
                        o.R.Laps = 1;
                        me.R.Laps = 1;
                        Put(o, !hit && (c.Item == "revolver" || c.Item == "flamer") ? 4.4 : 0, c.Z, c.V);
                        Put(me, 0, c.V > 0.0 ? c.Z + 30 : -10);
                        if (c.V > 0.0)
                            o.R.LabMv = up;
                        for (int i = 0; i < 6; i++)
                            srv.Session.Tick();
                        for (int i = 0; i < m.Racers.Count; i++)
                            m.Racers[i].R.Rank = m.Racers[i] == o ? 0 : m.Racers[i] == me ? 1 : 2;
                        long stolen = L(R.LabM, "stolen");
                        if (c.Item == "revolver")
                            R.Give(o.R, "mines", 2);
                        o.R.Prog = me.R.Prog + 30.0;
                        Assert.IsTrue(R.Give(me.R, c.Item));
                        var th = R.Things.Count;
                        Assert.IsTrue(R.UseFront(me.R, false), c.Item + " goes off");
                        var thing = R.Things.LastOrDefault();
                        if (thing != null && (c.Item == "clingy" || c.Item == "gunship"))
                            thing.Target = o.R.Pid;
                        var w = new Watch(m);
                        double soonest = 99.0;
                        for (int i = 0; i < 60 * c.Secs; i++)
                        {
                            if (!hit)
                                c.Dodge(thing);
                            srv.Session.Tick();
                            w.Tick();
                            if (o.R.Spun > 0)
                                soonest = Math.Min(soonest, i / 60.0);
                        }
                        bool got = c.Item == "revolver" ? L(R.LabM, "stolen") > stolen : o.R.Spun > 0;
                        log.Add(c.Item + (hit ? " hit " : " miss ") + (got ? soonest < 99.0 ? "at " + soonest.ToString("0.0") + " s" : "yes" : "no"));
                        Assert.AreEqual(hit, got, string.Join(", ", log));
                        if (c.Item != "revolver" && c.Item != "flamer")
                            Assert.GreaterOrEqual(soonest, 1.15, c.Item + ": time to see it coming");
                        Assert.AreEqual(0, me.R.Spun, c.Item + " leaves its user alone");
                        w.Check();
                        R.Things.ToArray().ToList().ForEach(x => R.Remove(x, "fade"));
                        for (int i = 0; i < 60 * 27 && c.Item == "gunship"; i++)
                            R.ItemsTick(1.0 / 60.0, srv.Session.Rng);   // (until another may come)
                    }
                Debug.Log("PCLAB kart_hunters: " + string.Join(", ", log));
            }
            finally { Done(); }
        }

        /// <summary>The ridiculous ones (wave 3) in the real physics: each does its thing to a kart in its way and nothing to one that got
        /// out of it.</summary>
        [UnityTest]
        public IEnumerator TheRidiculousOnesHitAndCanBeDodged()
        {
            try
            {
                using var srv = Host("kart_items");
                var m = Stage(srv);
                var R = m.Race!;
                R.RaceT = 60.0;
                Racer(m, out var me, out var o);
                var log = new List<string>();
                var up = new Vec2(0, -1);
                // item, the victim: across, up the road from the user at (0, -10), its speed; where it is when it's out of the way; seconds
                foreach (var c in new[] { ("tank", 0.0, -30.0, 0.0, 4.6, -30.0, 4.0), ("zombies", 0.8, 10.0, 12.0, 4.8, 10.0, 3.0), ("police", 0.0, -40.0, 0.0, 4.4, -40.0, 5.0), ("ball", 3.0, -10.0, 0.0, 4.9, -16.0, 5.5) })
                    foreach (bool hit in new[] { true, false })
                    {
                        Clean(m);
                        yield return null;
                        Put(me, 0, -10);
                        Put(o, hit ? c.Item2 : c.Item5, hit ? c.Item3 : c.Item6, c.Item4);
                        if (c.Item4 > 0.0)
                            o.R.LabMv = up;
                        for (int i = 0; i < 6; i++)
                            srv.Session.Tick();
                        long grabbed = L(R.LabM, "grabbed");
                        o.R.Prog = me.R.Prog + 30.0;
                        Assert.IsTrue(R.Give(me.R, c.Item1));
                        Assert.IsTrue(R.UseFront(me.R, false), c.Item1 + " goes off");
                        if (c.Item1 == "police")
                            R.Things.Last().Wait = 0.0;   // (its lane: the middle)
                        if (c.Item1 == "tank")
                        {
                            me.R.LabMv = up;
                            srv.Session.Tick();
                            Assert.IsTrue(m.Arms[me.R.Pid].Has(KartArmsState.Tank), "every screen knows");
                        }
                        var w = new Watch(m);
                        for (int i = 0; i < 60 * c.Item7; i++)
                        {
                            if (c.Item1 == "zombies")
                                me.R.HazT = 1.0;
                            srv.Session.Tick();
                            w.Tick();
                        }
                        bool got = c.Item1 == "zombies" ? L(R.LabM, "grabbed") > grabbed : o.R.Spun > 0;
                        log.Add(c.Item1 + (hit ? " hit " : " miss ") + (got ? "yes" : "no"));
                        Assert.AreEqual(hit, got, string.Join(", ", log));
                        Assert.AreEqual(0, me.R.Spun, c.Item1 + " leaves its user alone");
                        w.Check();
                    }
                Debug.Log("PCLAB kart_riot: " + string.Join(", ", log));
            }
            finally { Done(); }
        }

        /// <summary>TOP DOG TAX on every reworked track, called by the last kart of a real race whenever one may come: it flies in, bombs the road in
        /// front of the leader, waits while there's a roof over them (never a bomb through one), and leaves. And how much of each lap is
        /// under a roof: never so much that it can't do its job.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator TheGunshipDoesItsJob([Values("court", "volcano", "alley", "haunted", "park", "jungle", "harbour", "factory", "snow")] string track)
        {
            KartRaceMode.BotSkillArg = true;
            try
            {
                using var srv = Host("kart16", track);
                var m = (KartRaceMode)srv.Session.Mode!;
                for (int i = 0; i < 60 * 8 && m.Race!.State != "race"; i++)
                    srv.Session.Tick();
                var R = m.Race!;
                R.Hooks.Clear();   // (only this)
                Physics.SyncTransforms();
                int roofed = 0, all = 0;
                for (double s = 0.0; s < R.T.LapLen; s += 4.0, all++)
                    roofed += R.Roofed(R.RoadAt(s, 0.0)) ? 1 : 0;
                var log = new List<string>();
                int calls = 0, bombs = 0, under = 0, full = 0;
                KartThing? ship = null;
                double at = 0.0, wait = 0.0;
                var seen = new HashSet<int>();
                int mine = 0;
                for (int tick = 0; tick < 60 * 200 && R.State == "race" && !m.LabDone; tick++)
                {
                    srv.Session.Tick();
                    foreach (var x in R.Things)
                        if (x.Kind == "strike" && seen.Add(x.Id))
                        {
                            bombs++;
                            mine++;
                            under += R.Roofed(x.Pos) ? 1 : 0;
                        }
                    if (ship != null)
                    {
                        wait = Math.Max(wait, ship.Wait);
                        if (ship.Gone)
                        {
                            log.Add(string.Format("at {0:0} s, leader at {1}: {2} bombs, waited {3:0.0} s, gone after {4:0} s", at, where, mine, wait, R.RaceT - at));
                            full += mine == KartRace.ShipBombs ? 1 : 0;
                            Assert.Less(R.RaceT - at, 36.0, "it leaves");
                            ship = null;
                        }
                    }
                    else if (R.ShipOk())
                    {
                        var last = m.Racers.Where(r => !r.R.Fin).OrderBy(r => r.R.Rank).Last().R;
                        if (last.SpinT > 0.0 || last.Rank == 0)
                            continue;
                        KartRace.Disarm(last);
                        last.GapT = 0.0;
                        R.Give(last, "gunship");
                        if (!R.UseFront(last, false))
                            continue;
                        ship = R.Things.Last(x => x.Kind == "gunship");
                        where = R.TopDog(last.Pid)!.S.ToString("0") + " m";
                        at = R.RaceT;
                        wait = 0.0;
                        mine = 0;
                        calls++;
                    }
                    if (tick % 240 == 0)
                        yield return null;
                }
                Debug.Log(string.Format("PCLAB gunship {0}: {1:0}% of the lap roofed; {2} calls, {3} bombs, {4} hits; ", track, 100.0 * roofed / all, calls, bombs, L(R.LabM, "hit_gunship")) + string.Join("; ", log));
                Assert.GreaterOrEqual(log.Count, 2, "it can be called, and called again");
                Assert.GreaterOrEqual(full, 2, "and drops all three");
                Assert.AreEqual(0, under, "never through a roof");
            }
            finally
            {
                KartRaceMode.BotSkillArg = false;
                Done();
            }
        }
        static string where = "";

        static void Racer(KartRaceMode m, out KartRaceMode.Racer me, out KartRaceMode.Racer other)
        {
            me = m.ByPid[1];
            var mine = me;
            other = m.Racers.Find(r => r != mine)!;
        }

        /// <summary>Over the wire, as the host's own screen has it: a hook torn off, the roll, the second one waits behind, the front
        /// fires first; a wreck's weapon lies on the road and another kart picks it up.</summary>
        [UnityTest]
        public IEnumerator HooksSlotsAndDrops()
        {
            try
            {
                using var srv = Host("kart_items");
                var m = Stage(srv);
                var R = m.Race!;
                Racer(m, out var me, out var o);
                Clean(m);
                R.SetHooks(false);
                me.R.Laps = 1;
                o.R.Laps = 1;   // (well on their way)
                srv.Session.Tick();
                Assert.AreEqual(R.Hooks.Count, m.SeenHooks.Count);
                CollectionAssert.AreEqual(R.Hooks.Select(h => h.Class), m.SeenHooks.Select(h => h.Class));
                var a = R.Hooks[0];
                var b = R.Hooks.Find(h => h.Row != a.Row && h.Class != a.Class)!;
                var (ca, cb) = (a.Class, b.Class);
                me.Kart.Position = a.Pos;
                srv.Session.Tick();
                Assert.IsFalse(m.SeenHooks[0].Up, "torn off, on every screen");
                Assert.AreEqual((int)ca, m.Arms[1].Roll[0], "its kind in the cylinder");
                me.Kart.Position = b.Pos;
                for (int i = 0; i < 70; i++)
                {
                    srv.Session.Tick();
                    Put(me, 30, -20);
                }
                var s = m.Arms[1];
                Assert.AreEqual(ca, KartRace.ItemOf(s.Id[0])!.Class);
                Assert.AreEqual(cb, KartRace.ItemOf(s.Id[1])!.Class);
                Assert.IsTrue(R.Spin(me.R, 1.0, null, "test"));
                srv.Session.Tick();
                Assert.AreEqual(s.Id[1], m.Arms[1].Id[0], "the back one slid up");
                Assert.AreEqual("", m.Arms[1].Id[1]);
                var loose = m.SeenThings.Values.Single();
                Assert.AreEqual(("loose", s.Id[0]), (loose.Kind, loose.Item));
                yield return null;
                Put(me, 30, -60);
                o.Kart.Position = loose.Pos + new Vec3(0, 0.4f, 0);
                for (int i = 0; i < 20; i++)
                    srv.Session.Tick();
                Assert.AreEqual(s.Id[0], m.Arms[o.R.Pid].Id[0], "another kart has it now");
                Assert.AreEqual(0, m.SeenThings.Count);
                for (int i = 0; i < 160; i++)
                    srv.Session.Tick();
                Assert.IsTrue(m.SeenHooks[0].Up && m.SeenHooks[0].Class != ca, "and the hook has another kind");
            }
            finally { Done(); }
        }

        /// <summary>A whole race of sixteen on CPU autopilot, everything on; the same without items to compare. Also what a tick and a
        /// frame of the items cost here.</summary>
        static IEnumerator Race(string track, bool items, Action<string, GdDict<string, object?>, Watch, List<double>> then)
        {
            KartRaceMode.ItemsOff = !items;
            KartRaceMode.BotSkillArg = true;
            try
            {
                using var srv = Host("kart16", track);
                var m = (KartRaceMode)srv.Session.Mode!;
                m.RaceLaps = m.Race!.Laps = 5;   // (three laps are over in under two minutes now: too soon for the rarer weapons)
                var w = new Watch(m);
                var sw = new System.Diagnostics.Stopwatch();
                int ticks = 0, most = 0;
                double wall = Time.realtimeSinceStartupAsDouble;
                while (!m.LabDone && ticks < 60 * 420 && srv.Session.State != "results")
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                    {
                        srv.Session.Tick();
                        if (m.Race!.State != "race")
                            continue;
                        if (items)
                            HandOut(m, w);
                        w.Tick();
                        most = Math.Max(most, m.Race.Things.Count);
                        w.Put = Math.Max(w.Put, m.Racers.Max(r => r.R.Respawns));
                    }
                    yield return null;
                }
                wall = Time.realtimeSinceStartupAsDouble - wall;
                var laps = new List<double>();
                foreach (var r in m.Racers)
                    laps.AddRange(r.R.LapTimes);
                var lm = m.LabM;
                long n = Math.Max(1, laps.Count);
                Debug.Log(GdFormat.F("PCLAB kart16 %s items=%s: %d karts, %d laps, avg lap %.1f s, %.2f wrecks a lap, %.1f%% of the time out of control, longest %.2f s, soonest again %.2f s, most things %d, tick %.2f ms, empty-handed %.0f%%, %.1f weapons on the field, one put back %d times: ",
                    track, items ? "on" : "off", (long)m.Racers.Count, n, laps.Count > 0 ? laps.Average() : 0.0, (double)w.Outs / n, 100.0 * w.OutT / Math.Max(1.0, w.AllT), w.Longest, w.SoonestAgain,
                    (long)most, wall * 1000.0 / Math.Max(1, ticks), 100.0 * w.EmptyT / Math.Max(1.0, w.WayT), 16.0 * w.HeldT / Math.Max(1.0, w.WayT), (long)w.Put) + GdJson.Stringify(lm));
                then(track, lm, w, laps);
            }
            finally
            {
                KartRaceMode.BotSkillArg = false;
                Done();
            }
        }

        /// <summary>Every weapon once into a CPU's hands at a set time, whatever the hooks gave out: from 25 s on, one every 3 s, to the
        /// last kart (a trap: to the leader) with both hands emptied, which then uses it as it likes.</summary>
        static void HandOut(KartRaceMode m, Watch w)
        {
            var R = m.Race!;
            if (R.RaceT < 25.0 + 3.0 * w.Given || R.RaceT < w.Again)
                return;
            // (all of them handed out: once more whatever nobody got to use, a gunship that Lilith's run held up, say, or a weapon lost in a wreck)
            var d = w.Given < KartRace.ItemTable.Count ? KartRace.ItemTable[w.Given] : KartRace.ItemTable.Find(x => (R.Riot || !x.Riot) && L(R.LabM, "used_" + x.Id) == 0L);
            if (d == null)
                return;
            if (d.Riot && !R.Riot)
            {
                w.Given++;   // (wave 3 is off)
                return;
            }
            if (d.Id != KartRace.Phone && d.Rolls != null && !d.Rolls(R))
                return;   // (a gunship or a tank: when one may come)
            var racing = m.Racers.Where(r => !r.R.Fin && r.R.Cpu && r.R.SpinT <= 0.0 && r.R.TankT <= 0.0).OrderBy(r => r.R.Rank).ToList();
            if (racing.Count == 0)
                return;
            var to = (d.BotDefault < 0 ? racing[0] : racing[racing.Count - 1]).R;
            if (d.Id == KartRace.Phone && !R.PhoneCan(to))
                return;   // (Lilith is out already: one of the hooks was the phone)
            KartRace.Disarm(to);
            to.HazT = Math.Max(to.HazT, 3.0);   // (and it gets the time to use it)
            Assert.IsTrue(R.Give(to, d.Id));
            if (w.Given < KartRace.ItemTable.Count)
                w.Given++;
            else
                w.Again = R.RaceT + 6.0;
        }

        [UnityTest, Category("Slow")]
        public IEnumerator SixteenWithEverythingOn([Values("court", "volcano", "alley", "haunted", "park", "jungle", "harbour", "factory", "snow", "neon", "beach", "space")] string track) => Sixteen(track, false);

        /// <summary>The same with --kart-wave3.</summary>
        [UnityTest, Category("Slow")]
        public IEnumerator SixteenWithWaveThree([Values("court", "volcano", "alley", "haunted", "park", "jungle", "harbour", "factory", "snow", "space", "neon", "beach")] string track) => Sixteen(track, true);

        IEnumerator Sixteen(string track, bool riot)
        {
            double plain = 0.0;
            long stuck = 0, most = 0;
            yield return Race(track, false, (_, lm, __, laps) => { plain = laps.Average(); stuck = L(lm, "unstuck"); });
            KartRaceMode.Riot = riot;   // (Done puts it back after each race)
            yield return Race(track, true, (_, lm, w, laps) =>
            {
                most = w.Put;
                Assert.AreEqual(16L, L(lm, "racers"));
                Assert.GreaterOrEqual(L(lm, "finished"), 16L, "everyone gets home");
                w.Check();
                Assert.Less(w.OutT / w.AllT, 0.15, "most of a race is driving");
                Assert.Greater((double)w.Outs / laps.Count, 0.3, "and there is chaos");
                Assert.Less(laps.Average(), plain * 1.3, "laps against " + plain + " without items");
                Assert.AreEqual(KartRace.ItemTable.Count, w.Given, "every weapon was handed out once");
                foreach (var d in KartRace.ItemTable)
                    if (riot || !d.Riot)
                        Assert.Greater(L(lm, "used_" + d.Id), 0L, d.Id + " was used");
                    else
                        Assert.AreEqual(0L, L(lm, "used_" + d.Id) + L(lm, "got_" + d.Id), d.Id + " is held back");
                Assert.Greater(L(lm, "dropped"), 0L);
                Assert.Greater(L(lm, "loose_taken"), 0L, "someone picks up what's dropped");
                var things = new List<string> { "hit_clingy", "strikes", "hit_safe", "hit_sticky", "passed", "stolen", "hit_flamer", "doubles", "hit_lilith" };
                if (riot)
                    things.AddRange(new[] { "grabbed", "hit_police", "hit_ball", "hit_tank" });
                Assert.GreaterOrEqual(things.Count(k => L(lm, k) > 0L), things.Count - 3, "and what they did: " + string.Join(", ", things.Where(k => L(lm, k) == 0L)) + " never");
                Assert.AreEqual(riot ? 1L : 0L, L(lm, "truck"), "the arms truck");
                Assert.AreEqual(riot, L(lm, "spilled") > 0L, "and someone got something out of it");
                Assert.LessOrEqual(L(lm, "unstuck"), stuck + 3L, "nobody gets stuck");
                Assert.LessOrEqual(L(lm, "fell"), 6L, "hardly a fall");
                Assert.LessOrEqual(L(lm, "offtrack"), 12L, "or a rescue");
                Assert.LessOrEqual(most, 4L, "and never the same kart over and over");
            });
        }

        /// <summary>The owner: "don't spin the camera when a kart spins". The real rig behind a kart that's wrecked at speed, for the
        /// longest spin: it keeps looking where the kart was going (within 15 degrees), never turns fast, and the kart comes
        /// out of it facing the way it went in; put back on the road elsewhere the view is simply there, with no turn round.</summary>
        [UnityTest]
        public IEnumerator TheCameraNeverSpins()
        {
            GameObject? rigGo = null;
            try
            {
                using var srv = Host("kart_items");
                var m = Stage(srv);
                Racer(m, out var me, out _);
                Clean(m);
                var rig = SmuckoDome.Game.Camera.CameraRig.Create(srv.Session, null);
                rigGo = rig.gameObject;
                rig.enabled = false;   // (framed by hand after each tick)
                srv.Session.RigImpl = rig;
                Put(me, 0, 10);
                me.R.LabMv = new Vec2(0, -1);
                void Tick()
                {
                    srv.Session.Tick();
                    rig.Frame(1.0 / 60.0, false);
                }
                double Diff(double a, double b) => Math.Abs(SmuckoDome.Game.Camera.VehicleChaseCam.AngleDiff(a, b)) * 180.0 / Math.PI;
                for (int i = 0; i < 150; i++)
                    Tick();
                foreach (double t in new[] { 0.8, 1.0, 1.2 })
                {
                    Put(me, 0, 10);   // (from the start of the straight each time)
                    for (int i = 0; i < 120; i++)   // (short of the straight's boost pad)
                        Tick();
                    me.R.HazT = 0.0;
                    double travel = 0.0;   // (up the straight: heading 0)
                    Assert.IsTrue(m.Race!.Spin(me.R, t, null, "test"));
                    double off = 0.0, rate = 0.0, fov = rig.ExtraFov, kick = 0.0, last = rig.Yaw;
                    for (int i = 0; i < 60 * 2.2; i++)
                    {
                        Tick();
                        off = Math.Max(off, Diff(travel, rig.Yaw));
                        rate = Math.Max(rate, Diff(last, rig.Yaw) * 60.0);
                        kick = Math.Max(kick, rig.ExtraFov - fov);
                        last = rig.Yaw;
                    }
                    Debug.Log(GdFormat.F("PCLAB spin_cam %.1f s: %.1f deg off the way it went, at most %.0f deg/s, fov +%.1f", t, off, rate, kick));
                    Assert.Less(off, 15.0, "through the spin and out of it");
                    Assert.Less(rate, 60.0, "never fast");
                    Assert.Less(kick, 1.0, "no kick");
                }
                // put down elsewhere, facing another way (and rescued from there): the view turns in the same frame the kart is moved,
                // the short way, or hardly at all
                Put(me, 60, -100);
                me.Kart.Rotation = System.Numerics.Quaternion.CreateFromAxisAngle(Vec3.UnitY, 2.8f);
                double was = rig.Yaw;
                var at = new Vec3(0, 0, -60);
                for (int i = 0; i < 90; i++)
                {
                    Tick();
                    double turned = Diff(was, rig.Yaw);
                    Assert.IsTrue(Vec3.Distance(at, me.Kart.Position) > 1f || turned < 5.0, "frame " + i + ": " + turned + " degrees");
                    was = rig.Yaw;
                    at = me.Kart.Position;
                }
                yield return null;
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.Destroy(rigGo);
                Done();
            }
        }

        /// <summary>Every track, the classic rows and some seeded ones: a hook hangs clear over its road (what's overhead there is at
        /// least 3.6 m up: a rail and a weapon at kart height), and the way from one hook to the next isn't through a wall.</summary>
        [UnityTest]
        public IEnumerator EveryRowHasRoomForItsHooks()
        {
            var log = new List<string>();
            var bad = new List<string>();
            foreach (var id in KartRace.TrackIds)
            {
                try
                {
                    using var srv = Host("kart_track_" + id);
                    var m = (KartRaceMode)srv.Session.Mode!;
                    Physics.SyncTransforms();
                    double least = 99.0;
                    foreach (long seed in new long[] { 0, 3, 11, 12, 40 })
                    {
                        var t = KartTracks.Make(id)!;
                        t.ApplyRows(seed);
                        var hooks = KartRace.MakeHooks(t, seed);
                        for (int i = 0; i < hooks.Count; i++)
                        {
                            var p = hooks[i].Pos;
                            double up = 0.6 + 5.4 * m.Ray(p + new Vec3(0, 0.6f, 0), p + new Vec3(0, 6f, 0)) + 1.1;
                            least = Math.Min(least, up);
                            if (up < 3.6)
                                bad.Add(id + " seed " + seed + " " + p + ": " + up.ToString("0.0") + " m");
                            if (i > 0 && hooks[i - 1].Row == hooks[i].Row && m.Ray(hooks[i - 1].Pos, p) < 1.0)
                                bad.Add(id + " seed " + seed + " " + p + ": a wall in the row");
                        }
                    }
                    log.Add(id + " " + (least > 7.0 ? "open" : least.ToString("0.0") + " m"));
                }
                finally { Done(); }
                yield return null;
            }
            Debug.Log("PCLAB kart_rails: " + string.Join(", ", log));
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>A real client through 120 ms of lag, joining a race that's on: it has every hook, every kart's weapons and what
        /// lies on the road; it sees the server's changes; its own button shows at once; it drives on without a snap.</summary>
        [UnityTest]
        public IEnumerator ALateJoinerSeesItAll()
        {
            KartRaceMode.LabOverride = "kart_net";
            KartRaceMode.TrackArg = "court";
            KartRaceMode.CupState = null;
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(1), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("kart");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is KartRaceMode, 10, "the mode loaded");
                var m = (KartRaceMode)srv.Session.Mode!;
                using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("120,10,1", new GodotRng(77))!);
                int relay = proxy.StartManual("127.0.0.1", LabPort.At(1));
                srv.PumpEachTick(proxy);
                srv.Node.MaxFrameTicks = 1;
                var first = DeadlineLabTests.Join(LabPort.At(1), "First", kids, LabPort.At(1));
                first.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => m.Race != null && m.Race.State == "race" && m.Racers.Count == 1, 40, "one is racing");
                var R = m.Race!;
                R.SetHooks(false);
                var a = m.Racers[0];
                R.Give(a.R, "mines", 2);
                R.Give(a.R, "rpg");
                a.R.ShieldT = 60.0;
                R.Put("oil", a.R, new Vec3(3, 0, -40), t => t.Uses = 3);
                R.Hooks[2].T = 60.0;   // (torn off a moment ago)
                R.HooksRev++;
                var cl = DeadlineLabTests.Join(LabPort.At(1), "Late", kids, relay);
                cl.Node.MaxFrameTicks = 1;
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is KartRaceMode x && x.T != null && x.Arms.Count >= 2 && x.Me != null && x.Own != null, 40, "the late joiner is in");
                var c = (KartRaceMode)cl.Session.Mode!;
                int pid = a.R.Pid;
                Assert.AreEqual(("mines", 2, "rpg"), (c.Arms[pid].Id[0], c.Arms[pid].Ammo[0], c.Arms[pid].Id[1]), "everyone's weapons");
                Assert.IsTrue(c.Arms[pid].Has(KartArmsState.Shield));
                Assert.IsNotNull(c.KartOf(pid), "on the kart it belongs to");
                Assert.AreEqual("oil", c.SeenThings.Values.Single().Kind);
                Assert.AreEqual(R.Hooks.Count, c.SeenHooks.Count);
                Assert.IsFalse(c.LastLapHooks);
                CollectionAssert.AreEqual(R.Hooks.Select(h => (h.Class, h.Up)), c.SeenHooks.Select(h => (h.Class, h.Up)), "every hook");
                // what hunts and what's stuck on someone: the same thing, on the same kart, in the same place, as it goes
                R.RaceT = Math.Max(R.RaceT, 60.0);
                R.Put("sticky", a.R, a.Kart.Position, t => { t.Target = pid; t.Life = 60.0; });
                R.Put("gunship", a.R, a.Kart.Position + new Vec3(0, 12, 30), t => { t.Target = cl.Net.MyId; t.Uses = 3; t.Since = 1.0; });
                yield return NetHandshakeTests.Until(() => c.SeenThings.Values.Any(t => t.Kind == "sticky" && t.Target == pid), 5, "the bomb on the first one's roof");
                yield return NetHandshakeTests.Until(() => c.SeenThings.Values.Any(t => t.Kind == "strike"), 12, "a circle on the road");
                R.Put("zombie", a.R, a.Kart.Position + new Vec3(0, 0, 30), t => { t.Target = pid; t.Since = 0.0; });
                a.R.TankT = 60.0;
                yield return NetHandshakeTests.Until(() => c.SeenThings.Values.Any(t => t.Kind == "zombie" && t.Target == pid) || R.Things.All(t => t.Kind != "zombie"), 5, "a zombie on its back");
                yield return NetHandshakeTests.Until(() => c.Arms[pid].Has(KartArmsState.Tank), 5, "and it's a tank");
                a.R.TankT = 0.0;
                var ship = R.Things.First(t => t.Kind == "gunship");
                yield return NetHandshakeTests.Until(() => c.Got.TryGetValue("move", out int n) && n > 10 && c.SeenThings.TryGetValue(ship.Id, out var x) && Vec3.Distance(x.Pos, ship.Pos) < 6f, 5, "the gunship where it is");
                foreach (var t in R.Things.ToArray())
                    if (t.Kind != "oil")
                        R.Remove(t, "fade");
                yield return NetHandshakeTests.Until(() => c.SeenThings.Count == 1, 5, "and gone again");
                R.DoubleHooks = true;
                R.HooksRev++;
                yield return NetHandshakeTests.Until(() => c.LastLapHooks, 5, "two on every hook");
                R.DoubleHooks = false;
                R.HooksRev++;
                foreach (var r in m.Racers)
                    r.R.HazT = r.R.SpinT = 0.0;
                // the late one gets a rocket and fires it itself, over the lag
                var mine = m.ByPid[cl.Net.MyId];
                R.Give(mine.R, "rpg");
                yield return NetHandshakeTests.Until(() => c.Arms[cl.Net.MyId].Id[0] == "rpg", 10, "my own weapon");
                bool press = false;
                cl.Session.LocalBot = (p, t) =>
                {
                    var f = InputFrame.Of(Vec2.Zero, press ? Buttons.Slap : Buttons.None);
                    f.Raw = new Vec2(0, -1);
                    f.Human = true;
                    return f;
                };
                yield return NetHandshakeTests.Until(() => c.Own!.Velocity.LengthGd() > 8.0, 15, "driving");
                press = true;
                yield return NetHandshakeTests.Until(() => R.Things.Any(t => t.Kind == "rocket"), 5, "the server fired it");
                yield return NetHandshakeTests.Until(() => c.SeenThings.Values.Any(t => t.Kind == "rocket") || L(R.LabM, "used_rpg") > 0 && c.Got.ContainsKey("gone"), 5, "and I see it fly");
                yield return NetHandshakeTests.Until(() => c.Arms[cl.Net.MyId].Id[0] == "", 5, "spent");
                // a wreck: the server spins it, its client spins too, no snap
                R.Give(mine.R, "huffer");
                for (int i = 0; i < 30; i++)
                    yield return null;
                mine.R.HazT = 0.0;
                R.Spin(mine.R, 1.0, null, "test");
                yield return NetHandshakeTests.Until(() => c.Pc!.SpinT > 0.0, 5, "my kart spins");
                Assert.IsTrue(c.OutOfControl(c.Own!), "and my camera knows");
                a.R.ShieldT = a.R.HazT = 0.0;
                R.Spin(a.R, 1.0, null, "test");
                yield return NetHandshakeTests.Until(() => c.OutOfControl(c.KartOf(pid)!), 5, "and for anyone else's kart, if I watch it");
                yield return NetHandshakeTests.Until(() => c.SeenThings.Values.Any(t => t.Kind == "loose" && t.Item == "huffer"), 5, "and my weapon lies there");
                yield return NetHandshakeTests.Until(() => c.Arms[cl.Net.MyId].Has(KartArmsState.Mercy), 5, "then I can't be touched");
                Debug.Log("PCLAB kart_items_net: " + GdJson.Stringify(c.LabPredStats()));
                Assert.AreEqual(0L, L(c.LabPredStats(), "snaps"));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Done();
            }
        }
    }
}

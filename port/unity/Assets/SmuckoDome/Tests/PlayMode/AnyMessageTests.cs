using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Bugs;
using SmuckoDome.Game.Chat;
using SmuckoDome.Game.Economy;
using SmuckoDome.Game.Feel;
using SmuckoDome.Game.Kick;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Voice;
using SmuckoDome.Modes.Artillery;
using SmuckoDome.Modes.CritterCourt;
using SmuckoDome.Modes.Deadline;
using SmuckoDome.Modes.FloorIsLava;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Modes.LunchWars;
using SmuckoDome.Modes.Paintball;
using SmuckoDome.Modes.Sentai;
using SmuckoDome.Modes.TowerWars;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Every message the host takes from a client, sent wrong: empty, cut short, random bytes, wild numbers, NaN, huge counts, lists in
    /// lists, long texts; by somebody who hasn't joined, by a player in the yard and by one in each game that has messages of its own
    /// (and in every game all the others' too). No handler may fault, memory may not jump, and the game goes on for the others. A
    /// message that isn't in <see cref="All"/> fails here: give it a few examples.
    /// </summary>
    public class AnyMessageTests
    {
        /// <summary>Bytes as they are, under whatever number it's registered for.</summary>
        sealed class Raw : INetMessage
        {
            public byte[] B = Array.Empty<byte>();
            public void Write(NetWriter w) { foreach (var b in B) w.Byte(b); }
            public void Read(NetReader r) { }
        }

        static readonly int[] Ints = { -1, 0, 1, 2, 33, 1000, int.MinValue, int.MaxValue };
        static readonly string Long = new string('x', 3000), Mark = "<size=999>\n%s‮{0}\0";

        static object? Deep(int n)
        {
            object? o = 1L;
            for (int i = 0; i < n; i++) o = new List<object?> { o };
            return o;
        }

        static IEnumerable<object?[]> Args()
        {
            yield return new object?[] { };
            yield return new object?[] { null, null, null };
            yield return new object?[] { 1L, 2L, new List<object?> { 1L, 2L, 3L } };
            yield return new object?[] { 1L, long.MinValue, new List<object?> { 1L, 2L, 3L } };
            yield return new object?[] { 1L, long.MaxValue, new List<object?> { null, "x", 1.5 } };
            yield return new object?[] { Long, new GdDict<string, object?> { [Mark] = Long } };
            yield return new object?[] { 0L, 1e300, -1e300, 0.0, 1.0, 1.0, 1.0, 1.0 };
            yield return new object?[] { 1L, long.MaxValue, long.MinValue, long.MaxValue, long.MaxValue, long.MaxValue, long.MaxValue, long.MaxValue };
            yield return new object?[] { "a", "b", "c", "d", "e", "f", "g", "h" };
            yield return new object?[] { Deep(60) };
        }

        static IEnumerable<string> Texts(params string[] known)
        {
            foreach (var k in known) yield return k;
            yield return "";
            yield return Mark;
            yield return Long;
        }

        static IEnumerable<INetMessage> Many<A>(IEnumerable<A> of, Func<A, INetMessage> make)
        {
            foreach (var a in of) yield return make(a);
        }

        static IEnumerable<INetMessage> Pairs(IEnumerable<int> a, Func<int, int, INetMessage> make)
        {
            foreach (int x in a)
                foreach (int y in Ints)
                    yield return make(x, y);
        }

        static IEnumerable<int> Orders()
        {
            for (int i = 0; i < 112; i += 3) yield return i;
            foreach (int i in new[] { 32, 33, -1, int.MinValue, int.MaxValue }) yield return i;
        }

                static IEnumerable<INetMessage> Inputs()
        {
            foreach (float v in new[] { 1f, 1e30f, float.MaxValue, float.NaN, float.PositiveInfinity })
                foreach (uint seq in new uint[] { 1, 5, uint.MaxValue, int.MaxValue })
                {
                    var m = new InputMsg { Count = 3 };
                    for (int i = 0; i < 3; i++)
                        m.Frames[i] = new InputFrame { Seq = seq - (uint)i, Move = new Vec2(v, -v), Raw = new Vec2(-v, v), Aim = new Vec3(v, v, -v), Held = (Buttons)(-1), PressCounters = -1, GrabFrames = -1, ThrowFrames = -1, CamOrigin = new Vec3(v, v, v) };
                    yield return m;
                }
        }

        /// <summary>The number of the kart they drive, in a race (inputs for any other aren't taken).</summary>
        static int _kart;

        static IEnumerable<INetMessage> Karts()
        {
            foreach (int seq in Ints)
                foreach (float v in new[] { 1f, 1e30f, float.NaN })
                {
                    var m = new KartKinMsg { Kart = _kart, Seq = seq };
                    m.Ins.Add(new KartInputLineOne().Make(v));
                    yield return m;
                }
        }

        /// <summary>(KartInputLine.One lives in Core.Kart)</summary>
        struct KartInputLineOne
        {
            public Core.Kart.KartInputLine.One Make(float v) => new Core.Kart.KartInputLine.One { Raw = new Vec2(v, v), B = -1, Did = new Core.Kart.KartHelp.Did { Steer = v, Thr = v, Hand = v } };
        }

        static readonly (ushort Id, string What, Func<IEnumerable<INetMessage>> Some)[] All =
        {
            (MessageIds.Register, "join", () => Many(Texts("Bob"), t => new RegisterMsg { Name = t, Pass = t, Version = t, Bot = true })),
            (MessageIds.SetLook, "look", () => Many(Texts("chef"), t => new SetLookMsg { Look = t })),
            (MessageIds.Input, "input", Inputs),
            (MessageIds.ButtonPress, "button", () => Many(Texts("casino_door", "vote"), t => new ButtonMsg { Kind = (byte)t.Length, A = t, B = t })),
            (MessageIds.PregameAsk, "pre-match", () => Many(Texts("ready", "start", "set:", "set:bots", "set:bots:x", "lock:", "default:", "map", "map:9", "vote:", "practice", "practice_end", "back", "take", "suggest:"), t => new PrematchAskMsg { What = t })),
            (MessageIds.AskEndMatch, "end", () => new INetMessage[] { new EndAskMsg() }),
            (MessageIds.Lobby, "vote", () => Many(Texts("ltw", "random"), t => new VoteMsg { Id = t, Start = t.Length % 2 == 0 })),
            (MessageIds.WalletHello, "wallet", () => Many(Texts("0123456789abcdef"), t => new WalletHelloMsg { Token = t, Copies = { new Core.Economy.SignedCopy { Server = t, Data = t, Sig = t } } })),
            (MessageIds.ShopBuy, "buy", () => Many(Texts("hardhat"), t => new ShopBuyMsg { Id = t })),
            (MessageIds.ShopWear, "wear", () => Many(Texts("head"), t => new ShopWearMsg { Slot = t, Id = t })),
            (MessageIds.ShotPong, "pong", () => Many(Ints, n => new ShotPongMsg { N = n, T = n % 2 == 0 ? double.NaN : -1e300 })),
            (MessageIds.ChatSay, "chat", () => Many(Texts("hi"), t => new ChatSayMsg { Text = t, Team = t.Length == 2 })),
            (MessageIds.KickAsk, "kick", () => Pairs(Ints, (a, b) => new KickAskMsg { Kind = a, Target = b, Yes = true })),
            (MessageIds.VoiceFrame, "voice", () => Many(new[] { 0, 1, VoiceCodec.Bytes, 4000 }, n => { var b = new byte[n]; for (int i = 0; i < n; i++) b[i] = 255; return new VoiceFrameMsg { Mode = 255, Data = b }; })),
            (MessageIds.BugReport, "report", () => Many(Texts("The yard", "{", "[[[["), t => new BugReportMsg { Cat = "The yard", Text = t, Ctx = t + new string('[', 9000), Re = long.MinValue })),
            (MessageIds.UnstuckAsk, "unstuck", () => Many(Texts("{}", "[]", "{\"log\":{\"a\":[1e999]}}"), t => new UnstuckAskMsg { Ctx = t.Length == 2 ? t : new string('[', 9000) })),
            (CasinoMsgs.Ready, "casino", () => new INetMessage[] { new CasinoReadyMsg(), new CasinoReadyMsg { Up = true } }),
            (CasinoMsgs.PressReq, "press", () => Many(Texts("bj", "pinball", "slots", "roulette"), t => new CbtnPressReq { Tid = t, Bid = t })),
            (CasinoMsgs.EnterReq, "enter", () => Many(Texts("bj", "pinball", "pool", "darts", "?", "|"), t => new CbtnEnterReq { Tid = t, Place = t.Length > 5 ? "?" : t })),
            (CasinoMsgs.LeaveReq, "leave", () => new INetMessage[] { new CbtnLeaveReq() }),
            (CasinoMsgs.HoverReq, "hover", () => Many(Texts("@", "@|", "|"), t => new CbtnHoverReq { Key = t })),
            (CasinoMsgs.PinballReq, "pinball", () => Reqs((op, a) => new PinballReq { Op = op, Args = new List<object?>(a) }, "s_in", "s_lab", Mark, "s_quit")),
            (CasinoMsgs.DuelReq, "pool, darts", () => Reqs((op, a) => new DuelReq { Tid = a.Length % 2 == 0 ? "pool" : "darts", Op = op, Args = new List<object?>(a) }, "s_aim", "s_shot", "s_throw", "s_end", Mark)),
            (MessageIds.Ltw + 11, "tower order", () => Pairs(Orders(), (a, b) => new TwReqMsg { A = a, Arg = b })),
            (MessageIds.Ltw + 12, "tower orders", () => Many(Orders(), a => new TwReqManyMsg { A = a, Cells = (int[])Ints.Clone() })),
            (MessageIds.Ltw + 10, "race", () => Many(Ints, n => new TwPickMsg { R = n })),
            (MessageIds.Lunch + 6, "act", () => Pairs(new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, int.MaxValue }, (a, b) => new LwActMsg { Kind = a, Arg = b })),
            (MessageIds.Lunch + 10, "ping", () => Many(new[] { 0f, 1e30f, float.MinValue, float.NaN }, v => new LwPingAskMsg { At = new Vec3(v, v, -v) })),
            (MessageIds.Artillery, "aim", () => Many(Ints, n => new ArtCtlMsg { Dir = n, B = n, Ap = new Vec2(n, n % 2 == 0 ? float.NaN : 1e30f) })),
            (MessageIds.Artillery + 1, "weapon", () => Pairs(Ints, (a, b) => new ArtPickMsg { W = a, Fz = b })),
            (MessageIds.Artillery + 2, "repair", () => new INetMessage[] { new ArtFixMsg { Cids = new List<int>(Ints) }, new ArtFixMsg { Cids = new List<int>(new int[900]) } }),
            (MessageIds.Artillery + 3, "lab", () => new INetMessage[] { new ArtLabReportMsg { Rep = { [Mark] = Deep(50) } } }),
            (MessageIds.Kart + 7, "kart", Karts),
            (MessageIds.Kart + 9, "lab", () => new INetMessage[] { new KartLabNetMsg { D = { [Mark] = Deep(50) } } }),
            (MessageIds.Kart + 19, "handling", () => new INetMessage[] { new KartTuneMsg { Set = 255 }, new KartTuneMsg { Set = 0, Show = true } }),
            (MessageIds.CritterCourt + 7, "lab", () => new INetMessage[] { new CcSeedRepMsg { Seed = long.MinValue, Hash = Long, Covers = -1 } }),
            (MessageIds.Deadline + 20, "lab", () => new INetMessage[] { new DlLabRepMsg { Lab = Mark, Text = Long, V = { ["x"] = 1e300, [""] = double.NaN } } }),
            (MessageIds.FloorIsLava + 2, "lab", () => Many(Texts("seed", "pkc", "heard"), t => new LavaLabMsg { Tag = t, Json = t == "heard" ? "{\"a\":null,\"b\":[1],\"c\":1e99}" : new string('[', 9000) + " 1 2" })),
            (MessageIds.Paintball + 12, "lab", () => Many(Texts("a:1;b"), t => new PbLabHeardMsg { Tally = t })),
            (MessageIds.Sentai + 6, "lab", () => Many(Texts("{}", "[1]", "{\"x\":null}"), t => new SentaiLabRepMsg { Json = t })),
        };

        static IEnumerable<INetMessage> Reqs(Func<string, object?[], INetMessage> make, params string[] ops)
        {
            foreach (var op in ops)
                foreach (var a in Args())
                    yield return make(op, a);
        }

        /// <summary>What goes out under this number: the examples, each cut short and with wild numbers written over it, and bytes that mean nothing.</summary>
        static List<byte[]> Bodies(ushort id, Func<IEnumerable<INetMessage>> some, System.Random rnd)
        {
            var o = new List<byte[]> { Array.Empty<byte>() };
            var good = new List<byte[]>();
            foreach (var m in some())
            {
                var w = new NetWriter();
                m.Write(w);
                var s = w.ToSegment();
                var b = new byte[s.Count];
                Array.Copy(s.Array!, s.Offset, b, 0, s.Count);
                good.Add(b);
            }
            o.AddRange(good);
            for (int k = 0; k < 40; k++)
            {
                var g = good[rnd.Next(good.Count)];
                if (g.Length == 0) break;
                var b = (byte[])g.Clone();
                switch (k % 4)
                {
                    case 0: Array.Resize(ref b, rnd.Next(b.Length)); break;
                    case 1: Put(b, rnd.Next(b.Length), 0, 0, 0xC0, 0x7F); break;                       // NaN
                    case 2: Put(b, rnd.Next(b.Length), 0xFE, 0xFF, 0xFF, 0xFF, 0x0F); break;           // a count of 2,147,483,647
                    case 3: Put(b, rnd.Next(b.Length), 5, 0x80, 0x80, 0x80, 0x80, 0x04); break;        // a list of half a billion
                }
                o.Add(b);
            }
            for (int k = 0; k < 25; k++)
            {
                var b = new byte[rnd.Next(1, 200)];
                rnd.NextBytes(b);
                o.Add(b);
            }
            var deep = new byte[18_000];
            for (int i = 0; i < deep.Length; i += 2) { deep[i] = 5; deep[i + 1] = 2; }
            o.Add(deep);                                                                                 // lists in lists, as deep as a client can send
            return o;
        }

        static void Put(byte[] b, int at, params byte[] v)
        {
            for (int i = 0; i < v.Length && at + i < b.Length; i++) b[at + i] = v[i];
        }

        static HashSet<ushort> Heard(FishNetFacade f)
        {
            var o = new HashSet<ushort>();
            var d = (IDictionary)typeof(FishNetFacade).GetField("_serverHandlers", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(f);
            foreach (DictionaryEntry kv in d)
                if (((ICollection)kv.Value).Count > 0) o.Add((ushort)kv.Key);
            return o;
        }

        [UnityTest]
        public IEnumerator FromSomebodyOutside() => Run("lobby", LabPort.At(1), false);

        [UnityTest]
        public IEnumerator FromAPlayerIn([Values("lobby", "ltw", "tltw", "lunch", "artillery", "paintball", "sentai", "deadline", "critter_court", "floor_is_lava", "kart")] string mode)
            => Run(mode, LabPort.At(2), true);

        static IEnumerator Run(string mode, ushort port, bool joined)
        {
            using var srv = SessionPeer.Server(port, false, new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            if (mode != "lobby")
                srv.Session.ServerLoadMode(mode);
            using var ann = SessionPeer.Client("Ann");
            ann.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2 && ann.Net.MyId != 0, 20, "Ann in");
            using var bad = HostMessagesTests.Stranger("bad");
            bad.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => bad.Facade.MyId != 0, 20, "the other one connected");
            int pid = bad.Facade.MyId;
            if (joined)
            {
                bad.Facade.ToServer(new RegisterMsg { Name = "Bad", Version = "dev" }, Delivery.Reliable);
                bad.Facade.ToServer(new WalletHelloMsg { Token = "the_other_one's_token" }, Delivery.Reliable);
                yield return NetHandshakeTests.Until(() => srv.Session.PlayersByPeer.ContainsKey(pid), 20, "and in");
                if (srv.Session.Mode is LobbyMode y)
                {
                    y.Area!.GoIn(srv.Session.PlayersByPeer[pid]);   // (down in the casino: its tables listen too)
                    yield return srv.WaitTicks(0.5);
                    var c = y.Casino!;
                    c.WalletOf(pid)!.Chips = 1000;
                    y.Respawn(srv.Session.PlayersByPeer[pid], PinballTable.StandPos());
                    yield return srv.WaitTicks(0.5);
                    Assert.AreEqual("", c.Btn.Use(pid, PinballTable.Tid, "g10"), "at the pinball machine, a game on: its inputs count");
                }
            }
            _kart = joined && srv.Session.Mode is KartRaceMode race && race.ByPid.TryGetValue(pid, out var racer) ? racer.Kart.Eid : 0;
            var known = new HashSet<ushort>();
            foreach (var a in All) known.Add(a.Id);
            foreach (ushort id in Heard(srv.Net))
                Assert.IsTrue(known.Contains(id) || id == MessageIds.TestPing, "message " + id + " (" + mode + ") has no examples here");
            yield return srv.WaitTicks(1.0);
            LogAssert.ignoreFailingMessages = true;   // (a mode without its art packs may log on its own: faults are counted below)
            var faults = new List<string>();
            Application.LogCallback watch = (text, stack, type) =>
            {
                if (type == LogType.Exception && faults.Count < 12) faults.Add(text + "\n" + Top(stack));
            };
            Application.logMessageReceived += watch;
            try
            {
                var rnd = new System.Random(20261223);
                GC.Collect();
                long before = GC.GetTotalMemory(true), peak = 0;
                double slowest = 0;
                long t0 = srv.Ticks;
                int sent = 0;
                bad.Facade.Register<Raw>(9999);
                srv.Net.DearKept = 1000;   // (every example has to be read: how many a second is HostMessagesTests')
                srv.Roster.RoomPass = "sesame";
                var order = new List<(ushort Id, string What, Func<IEnumerable<INetMessage>> Some)>(All);
                order.Add(order[0]);   // (the request to join last: refused, that is the end of the connection)
                order.RemoveAt(0);
                foreach (var (id, what, some) in order)
                {
                    long f0 = srv.Net.Faults;
                    bad.Facade.Register<Raw>(id);
                    int k = 0;
                    foreach (var b in Bodies(id, some, rnd))
                    {
                        bad.Facade.ToServer(new Raw { B = b }, Delivery.Reliable);
                        sent++;
                        if (++k % 12 == 0)
                        {
                            double t = Time.realtimeSinceStartupAsDouble;
                            yield return null;
                            slowest = Math.Max(slowest, Time.realtimeSinceStartupAsDouble - t);
                            peak = Math.Max(peak, GC.GetTotalMemory(false) - before);
                        }
                    }
                    yield return srv.WaitTicks(0.1);
                    if (srv.Net.Faults != f0)
                        faults.Add("^ " + (srv.Net.Faults - f0) + " faults in \"" + what + "\" (" + id + ")");
                }
                yield return srv.WaitTicks(1.0);
                Debug.Log(GdFormat.F("PCLAB any message, %s %s: %d sent, %d not read, %d from outside, %d over the rate, memory +%d MB, slowest frame %d ms, mode now %s",
                    joined ? "in" : "outside", mode, (long)sent, srv.Net.Unreadable, srv.Net.FromStrangers, srv.Net.TooMany, peak / 1_000_000, (long)(slowest * 1000), srv.Session.ModeId));
                Assert.IsEmpty(faults, string.Join("\n", faults));
                Assert.Less(peak, 300_000_000, "memory");
                Assert.AreEqual(0, srv.Net.TooMany, "(the test itself stays under the rate)");
                if (!joined)
                {
                    Assert.IsFalse(srv.Roster.Players.ContainsKey(pid), "still outside");
                    Assert.Greater(srv.Net.FromStrangers, sent * 3 / 4, "and nothing of it was read");
                }
                // Ann plays on: she's in, she's heard, the ticks go on
                Assert.IsTrue(srv.Roster.Players.ContainsKey(ann.Net.MyId), "Ann is still in");
                int relayed = srv.Session.Chat.Relayed;
                ann.Session.Chat.Send("still here");
                yield return srv.UntilTicks(() => srv.Session.Chat.Relayed > relayed, 5, "Ann is heard");
                Assert.Greater(srv.Ticks, t0 + 60);
                foreach (var p in srv.Session.PlayersByPeer.Values())
                    Assert.IsTrue(float.IsFinite(p.Position.X) && float.IsFinite(p.Position.Y) && float.IsFinite(p.Position.Z), "a body is nowhere");
            }
            finally
            {
                Application.logMessageReceived -= watch;
                LogAssert.ignoreFailingMessages = false;
            }
        }


        static string Top(string stack)
        {
            var l = stack.Split('\n');
            var o = new StringBuilder();
            for (int i = 0; i < Math.Min(6, l.Length); i++) o.Append("    ").Append(l[i]).Append('\n');
            return o.ToString();
        }
    }
}

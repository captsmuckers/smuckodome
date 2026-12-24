using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Bugs;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Players;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game;
using SmuckoDome.Game.Bugs;
using SmuckoDome.Game.Chat;
using SmuckoDome.Game.Economy;
using SmuckoDome.Game.Kick;
using SmuckoDome.Game.Voice;
using SmuckoDome.Modes.Artillery;
using SmuckoDome.Modes.Kart;
using SmuckoDome.Modes.TowerWars;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The longest an honest game ever sends of each message arrives: under our own limit for it (MessageLimits) and under FishNet's, which
    /// is silent about what it doesn't send.</summary>
    public class HonestMessagesTests
    {
        string _tmp = "";
        Func<string, string>? _was;

        [SetUp]
        public void Temp()
        {
            _tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sd_honest_" + Guid.NewGuid().ToString("N"));
            _was = BugsNet.RootFactory;
            BugsNet.RootFactory = name => System.IO.Path.Combine(_tmp, name);
        }

        [TearDown]
        public void Back()
        {
            BugsNet.RootFactory = _was!;
            try { System.IO.Directory.Delete(_tmp, true); } catch (System.IO.IOException) { }
        }

        /// <summary>Three bytes a letter, as long as they may be.</summary>
        static string Wide(int n) => new string('語', n);

        static Wallet FullWallet()
        {
            var w = new Wallet
            {
                Coins = long.MaxValue, Earned = long.MaxValue, Rev = long.MaxValue, Chips = long.MaxValue, PityT = long.MaxValue, ChipsBought = long.MaxValue,
                ChipsCashed = long.MaxValue, ChipsGift = long.MaxValue, ChipsDay = "2026-12-31", ChipsBoughtDay = "2026-12-31", ChipsCashedDay = "2026-12-31", Name = Wide(16),
            };
            foreach (var kv in Cosmetics.Items)
            {
                w.Owned.Add(kv.Key);
                w.Outfit[kv.Value.Slot] = kv.Key;
            }
            return w;
        }

        static List<(ushort Id, string What, INetMessage M)> Longest(WalletStore store)
        {
            var all = new List<(ushort, string, INetMessage)>();
            var hello = new WalletHelloMsg { Token = new string('f', 128) };
            for (int i = 0; i < 8; i++) hello.Copies.Add(store.SignedCopy(new string('f', 32), FullWallet()));
            all.Add((MessageIds.WalletHello, "eight full wallets", hello));

            // a log full of long lines, a report as long as can be typed, nothing in Latin letters (four times the bytes of the same in English)
            var lines = new List<object?>();
            for (int i = 0; i < BugRules.LogLines; i++) lines.Add(Wide(400));
            var ctx = new GdDict<string, object?> { ["where"] = "The yard", ["log"] = lines, ["errors"] = lines.GetRange(0, 10) };
            string text = Wide(BugRules.MaxText);
            all.Add((MessageIds.BugReport, "a report", new BugReportMsg { Cat = "Other", Text = text, Ctx = BugRules.FitContext(ctx, "Other", text), Re = long.MaxValue }));
            all.Add((MessageIds.UnstuckAsk, "I'm stuck", new UnstuckAskMsg { Ctx = BugRules.FitContext(ctx) }));

            var t = new Core.Artillery.Terrain();
            t.Generate("island", 7, 6);
            var fix = new ArtFixMsg();
            for (int i = 0; i < t.ChunksX() * t.ChunksY() + 1; i++) fix.Cids.Add(i);
            all.Add((MessageIds.Artillery + 2, "every piece of the largest island", fix));
            var many = new TwReqManyMsg { A = 100, Cells = new int[Math.Max(LtwRules.ManyMax, TltwRules.ManyMax)] };
            Array.Fill(many.Cells, 4 * TltwGrid.MaxLanes * TltwGrid.N);
            all.Add((MessageIds.Ltw + 12, "as many towers as can be picked", many));

            var inp = new InputMsg { Count = 3 };
            for (int i = 0; i < 3; i++)
                inp.Frames[i] = new InputFrame { Seq = uint.MaxValue, Move = Vec2.One, Raw = Vec2.One, Aim = Vec3.One, Held = (Buttons)(-1), CamOrigin = Vec3.One };
            all.Add((MessageIds.Input, "inputs", inp));
            var kin = new KartKinMsg { Kart = int.MaxValue, Seq = int.MaxValue };
            for (int i = 0; i <= KartKinMsg.Again; i++) kin.Ins.Add(new KartInputLine.One { Raw = Vec2.One, B = -1 });
            all.Add((MessageIds.Kart + 7, "kart inputs", kin));
            all.Add((MessageIds.VoiceFrame, "voice", new VoiceFrameMsg { Mode = 1, Data = new byte[VoiceCodec.Bytes] }));
            all.Add((MessageIds.ChatSay, "chat", new ChatSayMsg { Text = Wide(ChatNet.MaxLen) }));
            all.Add((MessageIds.Register, "the request to join", new RegisterMsg { Name = Wide(200), Pass = Wide(200), Version = Wide(64) }));
            all.Add((CasinoMsgs.PinballReq, "pinball", new PinballReq { Op = "s_in", Args = new List<object?> { long.MaxValue, long.MaxValue, new List<object?> { 15L, 15L, 15L, 15L, 15L, 15L, 15L, 15L } } }));
            return all;
        }

        sealed class Raw : INetMessage
        {
            public byte[] B = Array.Empty<byte>();
            public void Write(NetWriter w) { foreach (var b in B) w.Byte(b); }
            public void Read(NetReader r) { }
        }

        [UnityTest]
        public IEnumerator TheLongestOfEachArrives()
        {
            ushort port = LabPort.At(1);
            using var srv = SessionPeer.Server(port);
            using var ann = SessionPeer.Client("Ann");
            ann.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1 && ann.Net.MyId != 0, 10, "Ann in");
            var log = new List<string>();
            int pings = 0;
            srv.Net.OnServer<PingMsg>((pid, m) => pings++);
            ann.Net.Register<Raw>(9999);
            foreach (var (id, what, m) in Longest(srv.Session.Wallets.Store))
            {
                var w = new NetWriter();
                m.Write(w);
                var b = w.ToSegment().ToArray();
                log.Add(what + " " + b.Length);
                Assert.LessOrEqual(b.Length, MessageLimits.MaxBytes(id), what);
                m.Read(new NetReader(new ArraySegment<byte>(b), finite: true));   // (what it can't read, it throws)
                if (id == MessageIds.BugReport)
                    continue;   // (one every 30 s: it goes the whole way below)
                ann.Net.Register<Raw>(id);
                ann.Net.ToServer(new Raw { B = b }, Delivery.Reliable);
            }
            ann.Net.ToServer(new PingMsg { N = 1 }, Delivery.Reliable);
            yield return NetHandshakeTests.Until(() => pings == 1, 10, "all of them there");
            Debug.Log("PCLAB longest honest messages, bytes: " + string.Join(", ", log));
            Assert.AreEqual(0, srv.Net.TooLong + srv.Net.Unreadable + srv.Net.TooMany + srv.Net.Faults);

            // a report as long as it can get, all the way and back
            var lines = new List<object?>();
            for (int i = 0; i < BugRules.LogLines; i++) lines.Add(Wide(400));
            var answers = new List<(bool, string)>();
            ann.Session.Bugs.ReportResult += (ok, n, msg) => answers.Add((ok, msg));
            ann.Session.Bugs.SendReport("Other", Wide(BugRules.MaxText), new GdDict<string, object?> { ["where"] = "The yard", ["log"] = lines, ["errors"] = lines });
            yield return NetHandshakeTests.Until(() => answers.Count > 0, 10, "the host's answer to the longest report");
            Assert.AreEqual((true, ""), answers[0]);
            Assert.AreEqual(0, srv.Net.TooLong + srv.Net.Unreadable + srv.Net.TooMany);
        }

        /// <summary>What FishNet does with more than it takes: the honest game's own doesn't send it, and nobody is disconnected. Ours fit below that.</summary>
        [UnityTest]
        public IEnumerator FishNetTakesOurLongestAndSendsNothingLonger()
        {
            ushort port = LabPort.At(2);
            using var srv = SessionPeer.Server(port);
            var got = new List<int>();
            srv.Net.OnServer<UnstuckAskMsg>((pid, m) => got.Add(m.Ctx.Length));
            using var ann = SessionPeer.Client("Ann");
            ann.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1 && ann.Net.MyId != 0, 10, "Ann in");
            int body = MessageLimits.Long - 3;   // (its own length takes three)
            ann.Net.ToServer(new UnstuckAskMsg { Ctx = new string('x', body) }, Delivery.Reliable);
            yield return NetHandshakeTests.Until(() => got.Count == 1, 10, "the longest we allow");
            Assert.AreEqual(body, got[0]);
            LogAssert.Expect(LogType.Error, new Regex("cannot be sent because it exceeds the maximum packet size"));
            ann.Net.ToServer(new UnstuckAskMsg { Ctx = new string('x', 21_000) }, Delivery.Reliable);
            yield return srv.WaitTicks(1.0);
            Assert.AreEqual(1, got.Count, "never left");
            Assert.AreEqual(1, srv.Roster.Players.Count, "and she stays");
        }
    }
}

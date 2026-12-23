using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Economy;
using SmuckoDome.Game.Voice;
using SmuckoDome.Modes.Artillery;
using SmuckoDome.Modes.Deadline;
using SmuckoDome.Modes.TowerWars;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The messages a client sends that carry a list: a list longer than the message is refused before anything is set aside for
    /// it (NetReader.Count).</summary>
    public class MessageCountTests
    {
        static readonly (string Name, Func<INetMessage> Make, Action<NetWriter, long> Claim)[] Lists =
        {
            ("tower orders", () => new TwReqManyMsg(), (w, n) => { w.VarInt(1); w.VarInt(n); }),
            ("terrain repair", () => new ArtFixMsg(), (w, n) => w.VarInt(n)),
            ("pinball", () => new PinballReq(), (w, n) => { w.String("s_in"); w.VarInt(n); }),
            ("pool and darts", () => new DuelReq(), (w, n) => { w.String("pool"); w.String("s_aim"); w.VarInt(n); }),
            ("voice", () => new VoiceFrameMsg(), (w, n) => { w.Byte(0); w.VarInt(n); }),
            ("wallet copies", () => new WalletHelloMsg(), (w, n) => { w.String("0123456789abcdef"); w.Int((int)n); }),
            ("a lab's numbers", () => new DlLabRepMsg(), (w, n) => { w.String(""); w.String(""); w.VarInt(n); }),
            ("inputs", () => new InputMsg(), (w, n) => w.Byte((byte)Math.Min(n, 255))),
        };

        [Test]
        public void AClaimedLengthSetsNothingAside()
        {
            var bad = new List<string>();
            foreach (var (name, make, claim) in Lists)
                foreach (long n in new[] { 3L, 60_000_000L })
                {
                    var w = new NetWriter();
                    claim(w, n);
                    var m = make();
                    GC.Collect();
                    long before = GC.GetTotalMemory(true);
                    bool threw = false;
                    try { m.Read(new NetReader(w.ToSegment())); }
                    catch (Exception) { threw = true; }
                    long took = GC.GetTotalMemory(false) - before;
                    if (!threw)
                        bad.Add(name + ": " + n + " read");
                    if (took > 1_000_000)
                        bad.Add(name + ": " + n + " claimed, " + took / 1_000_000 + " MB set aside");
                }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}

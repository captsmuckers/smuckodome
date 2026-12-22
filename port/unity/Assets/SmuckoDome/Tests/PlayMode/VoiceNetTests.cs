using System.Collections;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.UI;
using SmuckoDome.Game.Voice;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Voice chat (scripts/voice.gd) between a host and a client on loopback, with no microphone: the client's capture
    /// is a QueueCapture fed the codec's test tone (a fake mic). The gate (push-to-talk held or not, open mic over the
    /// threshold), frames reaching the host's speaker (positional when near, the playout queue filling, the server's
    /// level), out of range then heard again with a range boost, muting by name, the effects table (an explicit effect,
    /// the mode's own voice_fx: eliminated = ghost), the per-peer frame cap, and the speaker's audio pull.
    /// </summary>
    public class VoiceNetTests
    {
        [SetUp]
        public void Fresh() => UserSettings.UseMemory();

        [TearDown]
        public void Back() => UserSettings.UseMemory();

        static void Feed(QueueCapture c, int frames, int start = 0) => c.Push(VoiceCodec.Tone(start, VoiceCodec.Frame * frames, 0.5));

        /// <summary>Who hosts and plays is heard by whoever listens on the server (Lilith), only while the talk key is held. (2026-12-22: the
        /// owner talked to her in every playtest and she never heard a word.)</summary>
        [UnityTest]
        public IEnumerator TheHostsOwnVoiceIsHeardOnTheServer()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            yield return null;
            var v = srv.Session.Voice;
            var mic = new QueueCapture();
            v.Capture = mic;
            int heard = 0, who = 0;
            v.FrameIn += (pid, data) => { heard++; who = pid; Assert.AreEqual(VoiceCodec.Bytes, data.Length); };
            Feed(mic, 3);
            v.ClientTick(0.12, false, false);
            Assert.AreEqual(0, heard, "the key isn't held");
            Feed(mic, 3, 3 * 640);
            v.ClientTick(0.12, true, false);
            Assert.AreEqual((3, srv.Net.MyId), (heard, who));
        }

        [UnityTest]
        public IEnumerator HostHearsTheClient()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            srv.Session.ServerLoadMode("lobby");
            var node = SmuckoDome.Net.NetNode.Client("cl_Voice", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Talker" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(0));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2, 10, "the client registered");
            int pid = cl.Net.MyId;
            yield return NetHandshakeTests.Until(() => srv.Session.PlayersByPeer.ContainsKey(1) && srv.Session.PlayersByPeer.ContainsKey(pid), 10, "two bodies");
            var hv = srv.Session.Voice;
            var cv = cl.Session.Voice;
            var me = srv.Session.PlayersByPeer[1];
            var him = srv.Session.PlayersByPeer[pid];
            me.Position = new Vec3(0, 1, 0);
            him.Position = new Vec3(6, 1, 0);
            var mic = new QueueCapture();
            cv.Capture = mic;

            // push-to-talk (the default): not held, nothing goes out
            Assert.AreEqual("ptt", VoiceNet.Pref("input"));
            Feed(mic, 3);
            cv.ClientTick(0.12, false, false);
            Assert.AreEqual(0, cv.Sent, "not held: silent");
            // held: three frames
            Feed(mic, 3, 3 * 640);
            cv.ClientTick(0.12, true, false);
            Assert.AreEqual(3, cv.Sent);
            Assert.IsTrue(cv.Transmitting);
            // typing: nothing even when held
            Feed(mic, 2);
            cv.ClientTick(0.08, true, true);
            Assert.AreEqual(3, cv.Sent, "typing in a box: silent");
            yield return NetHandshakeTests.Until(() => hv.Rx.TryGetValue(pid, out var n) && n >= 3, 10, "the host hears 3 frames");
            Assert.Greater(hv.RxPos, 0, "near: positional");
            var sp = hv.SpeakersOf(pid).Single();
            Assert.IsTrue(sp.Positional);
            Assert.Greater(sp.Playout.Buffered + (sp.Playout.Holding ? 640 : 0), 0, "queued to play");
            Assert.Greater(hv.Level(pid), 0.1, "the server's level of a tone (~0.3)");
            Assert.AreEqual(0, cv.Rx.Count, "never your own voice");
            var pull = new float[256];
            sp.OnRead(pull);
            Assert.Greater(pull.Select(System.Math.Abs).Max(), 0.01f, "the audio thread gets the voice");

            // open mic: only over the threshold
            VoiceNet.SetPref("input", "open");
            int sent = cv.Sent;
            mic.Push(new float[640 * 2]);   // silence
            cv.ClientTick(0.08, false, false);
            Assert.AreEqual(sent, cv.Sent, "silence: closed");
            Feed(mic, 1);
            cv.ClientTick(0.04, false, false);
            Assert.AreEqual(sent + 1, cv.Sent, "a tone: open");
            VoiceNet.SetPref("input", "ptt");

            // out of range: the host stops hearing; a range boost brings it back
            him.Position = new Vec3(45, 1, 0);
            int rx = hv.Rx[pid];
            Feed(mic, 2);
            cv.ClientTick(0.08, true, false);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(rx, hv.Rx[pid], "45 m: not relayed");
            srv.Session.Mode!.VoiceRangeBoost(pid, 20);
            Feed(mic, 2);
            cv.ClientTick(0.08, true, false);
            yield return NetHandshakeTests.Until(() => hv.Rx[pid] > rx, 10, "a megaphone: heard at 45 m");
            Assert.AreEqual(20.0, hv.Boost[pid], "the table carries the boost");
            srv.Session.Mode.VoiceRangeBoost(pid, 0);
            him.Position = new Vec3(6, 1, 0);

            // muted by name: still counted as talking, not played
            VoiceNet.SetMuted("Talker", true);
            Assert.IsTrue(hv.IsMuted(pid));
            rx = hv.Rx[pid];
            int buffered = sp.Playout.Buffered;
            sp.OnRead(new float[VoicePlayout.Cap]);
            Feed(mic, 3);
            cv.ClientTick(0.12, true, false);
            yield return NetHandshakeTests.Until(() => hv.Rx[pid] > rx, 10, "frames still arrive");
            Assert.AreEqual(0, sp.Playout.Buffered, "muted: nothing queued");
            Assert.IsTrue(hv.IsTalking(pid), "the talking light still shows");
            VoiceNet.SetMuted("Talker", false);

            // effects: an explicit one reaches everyone's table; the speaker sounds like it
            srv.Session.Mode.VoiceEffect(pid, "helium");
            yield return NetHandshakeTests.Until(() => cv.Fx.TryGetValue(pid, out var f) && f == "helium", 10, "the client's table");
            Assert.AreEqual("helium", hv.Fx[pid]);
            Assert.AreEqual("helium", sp.Fx);
            Assert.AreEqual(1.6f, sp.Src.pitch, 1e-4f);
            srv.Session.Mode.VoiceEffect(pid, "kazoo");
            LogAssert.Expect(LogType.Warning, "voice: unknown effect 'kazoo'");
            Assert.AreEqual("helium", hv.FxSent[pid].Fx, "an unknown name changes nothing");
            srv.Session.Mode.ClearVoiceEffect(pid);
            Assert.IsFalse(hv.FxSent.ContainsKey(pid));
            // the mode's own: eliminated = ghost (mode.gd voice_fx)
            him.Eliminated = true;
            hv.FxPoll();
            Assert.AreEqual("ghost", hv.FxSent[pid].Fx);
            him.Eliminated = false;
            hv.FxPoll();
            Assert.IsFalse(hv.FxSent.ContainsKey(pid));
            // effects off: everyone dry
            srv.Session.Mode.VoiceEffect(pid, "radio");
            Assert.AreEqual("radio", sp.Fx);
            VoiceNet.SetPref("fx_on", "0");
            hv.ApplyPrefs();
            Assert.AreEqual("", sp.Fx, "Settings > Voice effects off");
            VoiceNet.SetPref("fx_on", "1");

            // the server's frame cap: 40 a second from one peer
            long t = 900000;
            hv.Ms = () => t;
            int relayed = hv.Relayed.TryGetValue(1, out var rl) ? rl : 0;
            var enc = new VoiceCodec();
            var frame = enc.Encode(VoiceCodec.Tone(0, 640));
            for (int i = 0; i < 50; i++)
                hv.OnFrame(pid, 0, frame);
            Assert.AreEqual(relayed + 40, hv.Relayed[1], "40 relayed, 10 dropped");
            hv.OnFrame(pid, 0, new byte[100]);
            Assert.AreEqual(relayed + 40, hv.Relayed[1], "a wrong size: dropped");
        }

        [UnityTest]
        public IEnumerator ModesUseVoice()
        {
            using var srv = SessionPeer.Server(LabPort.At(0), dedicated: false, modes: new ModeRegistry());
            var v = srv.Session.Voice;
            // Fuse Box: the garage echoes (game.gd:215), and the zone goes with the mode
            srv.Session.ServerLoadMode("fuse_box");
            yield return NetHandshakeTests.Until(() => srv.Session.ModeId == "fuse_box" && srv.Session.Mode != null, 15, "fuse box");
            var fb = srv.Session.Mode!;
            Assert.IsTrue(v.EchoZones.Any(z => ReferenceEquals(z.Owner, fb) && z.Amount == 0.5), "the garage's echo zone");
            // Deadline: a downed player is heard 12 m further, a clocked-out one everywhere (_voice_tick, every 0.3 s)
            srv.Session.ServerLoadMode("deadline");
            yield return NetHandshakeTests.Until(() => srv.Session.ModeId == "deadline" && srv.Session.Mode is SmuckoDome.Modes.Deadline.DeadlineMode dm && dm.S.Pl.ContainsKey(1), 20, "deadline with a player row");
            Assert.IsFalse(v.EchoZones.Any(z => ReferenceEquals(z.Owner, fb)), "the old mode's zone is gone as the next mode loads (no prune needed: it kept old modes alive)");
            var d = (SmuckoDome.Modes.Deadline.DeadlineMode)srv.Session.Mode!;
            // (Godot runs _voice_tick inside the floor's play tick, so drive the seam directly, 0.3 s apart)
            d.S.Pl[1].St = SmuckoDome.Core.Deadline.DlSt.Down;
            d.R.Seams.VoiceTick(0.31);
            Assert.AreEqual(12.0, v.FxSent[1].Boost, "downed: +12 m");
            d.S.Pl[1].St = SmuckoDome.Core.Deadline.DlSt.Out;
            d.R.Seams.VoiceTick(0.1);
            Assert.AreEqual(12.0, v.FxSent[1].Boost, "not before 0.3 s");
            d.R.Seams.VoiceTick(0.21);
            Assert.AreEqual(400.0, v.FxSent[1].Boost, "clocked out: the walkie");
            d.S.Pl[1].St = SmuckoDome.Core.Deadline.DlSt.Up;
            d.S.Pl[1].PaT = d.S.Now + 5.0;
            d.R.Seams.VoiceTick(0.31);
            Assert.AreEqual(400.0, v.FxSent[1].Boost, "on the PA desk mic: the whole floor");
            d.S.Pl[1].PaT = -9.0;
            d.S.Pl[1].SpeakT = -9.0;
            d.R.Seams.VoiceTick(0.31);
            Assert.IsFalse(v.FxSent.ContainsKey(1), "up: normal again");
            // a new mode clears the explicit effects and boosts (voice.gd _check_mode)
            d.VoiceRangeBoost(1, 30);
            Assert.AreEqual(30.0, v.FxSent[1].Boost);
            srv.Session.ServerLoadMode("lobby");
            yield return NetHandshakeTests.Until(() => srv.Session.ModeId == "lobby", 15, "back to the yard");
            v.FxPoll();
            Assert.IsFalse(v.FxSent.ContainsKey(1), "the yard: no boost left over");
        }
    }
}

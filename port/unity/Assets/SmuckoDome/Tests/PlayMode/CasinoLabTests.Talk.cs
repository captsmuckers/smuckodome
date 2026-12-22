using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Gd;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Talking to Lilith (port, the owner 2026-12-19; BarTalk over Core TalkRouter / MouthMap / LineAudio).</summary>
    public partial class CasinoLabTests
    {
        /// <summary>A brain that answers at once with a 1 s 24 kHz tone and three cues, and records what it was asked.</summary>
        sealed class FakeBrain : IBarBrain
        {
            public string Tier => "full";
            public readonly List<TalkRequest> Asked = new List<TalkRequest>();
            public string Wav = "";
            public SmuckoDome.Core.Bartender.TalkReply Refused(string reason, string heard) => new SmuckoDome.Core.Bartender.TalkReply { Say = "Refused: " + reason + ".", Mood = "smirk", Action = "refuse", Refusal = reason, Heard = heard };
            public Task<TalkReply> TalkAsync(TalkRequest req, CancellationToken ct)
            {
                lock (Asked)
                    Asked.Add(req);
                return Task.FromResult(new TalkReply
                {
                    Say = "Evening, " + req.Player + ".", Mood = "sultry", Action = "pour", Heard = req.Text, WavPath = Wav,
                    Cues = new List<MouthCue> { new MouthCue(0, 0.3, "X"), new MouthCue(0.3, 0.7, "D"), new MouthCue(0.7, 1.0, "B") },
                });
            }
        }

        static string ToneWav()
        {
            int rate = 24000, n = rate;
            var pcm = new byte[n * 2];
            for (int i = 0; i < n; i++)
            {
                short v = (short)(Math.Sin(2 * Math.PI * 200 * i / rate) * 9000);
                pcm[i * 2] = (byte)(v & 0xff);
                pcm[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            string p = Path.Combine(Application.temporaryCachePath, "lilith_test_tone.wav");
            File.WriteAllBytes(p, Wav.Write(pcm, rate));
            return p;
        }

        /// <summary>Chat at the counter reaches her and her reply comes back once: the line (say, mood, action, cues) to the
        /// casino, 25 audio frames (1 s of 16-bit PCM at the wav's 24 kHz) to a player in range, the chat line from Lilith; chat from across the room doesn't
        /// reach her; push-to-talk near the counter is cut into one utterance (a 16 kHz WAV for speech-to-text); with the
        /// scripted brain (tests / headless: --bartender off) she still answers in text.</summary>
        [UnityTest]
        public IEnumerator BarTalk() => Run("bar_talk", 30, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            bar.Talk.ClientTick(1.0 / 60.0);   // (the client's frame: one line after the other)
            if (lab.At(0.3))
            {
                var fb = new FakeBrain { Wav = ToneWav() };
                m["_fb"] = fb;
                bar.Talk.Brain = fb;
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
                m["_chat0"] = gs.Chat.Log.Count;
            }
            else if (lab.At(0.6))
                gs.Chat.Say(1, "Evening. Can I get a whiskey sour?", false);
            else if (lab.At(1.5))
            {
                var fb = (FakeBrain)m["_fb"]!;
                m["asked"] = (long)fb.Asked.Count;
                m["asked_text"] = fb.Asked.Count > 0 ? fb.Asked[0].Text : "";
                m["said"] = (long)bar.Talk.Said;
                m["to"] = (long)bar.Talk.LastTo;
                m["client_say"] = bar.Talk.LastSay;
                m["client_mood"] = bar.Talk.LastMood;
                m["client_action"] = bar.Talk.LastAction;
                m["client_frames"] = (long)bar.Talk.LastFrames;
                m["client_cues"] = (long)bar.Talk.LastCues;
                m["client_rate"] = (long)bar.Talk.LastRate;
                m["audio_bytes"] = (long)bar.Talk.AudioBytes;
                bool chat = false;
                for (int i = (int)m["_chat0"]!; i < gs.Chat.Log.Count; i++)
                    chat |= gs.Chat.Log[i].Name == "Lilith" && gs.Chat.Log[i].Text == "Evening, Smucko." || gs.Chat.Log[i].Name == "Lilith" && gs.Chat.Log[i].Text.StartsWith("Evening, ", StringComparison.Ordinal);
                m["chat_line"] = chat;
                // across the room: not to her
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(-6.0f, 1.0f, 0));
            }
            else if (lab.At(1.8))
                gs.Chat.Say(1, "Hello over there?", false);
            else if (lab.At(2.6))
            {
                m["far_said"] = (long)bar.Talk.Said;
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
            }
            else if (lab.T > 2.8 && lab.T < 3.6)
            {
                // push-to-talk: 0.8 s of frames (any content), then a pause
                // (through the host's own talk key, as the owner has it: the fake microphone, voice chat's codec, the server's ear)
                var mic = m.TryGetValue("_mic", out var mo) ? (SmuckoDome.Game.Voice.QueueCapture)mo! : new SmuckoDome.Game.Voice.QueueCapture();
                m["_mic"] = mic;
                gs.Voice.Capture = mic;
                mic.Push(SmuckoDome.Core.Net.VoiceCodec.Tone(0, SmuckoDome.Core.Net.VoiceCodec.Frame, 0.3));
                gs.Voice.ClientTick(0.0, true, false);
                m["listening"] = (m.TryGetValue("listening", out var li) && (bool)li!) || SmuckoDome.Game.Entities.Lilith.Current == null || SmuckoDome.Game.Entities.Lilith.Current.Listening;
                m["_frames_sent"] = (m.TryGetValue("_frames_sent", out var n) ? (long)n! : 0L) + 1;
            }
            else if (lab.At(5.5))
            {
                var fb = (FakeBrain)m["_fb"]!;
                var v = fb.Asked.Count > 1 ? fb.Asked[1] : null;
                m["voice_asked"] = v != null && v.Wav != null && v.Text == "";
                m["voice_wav_rate"] = v?.Wav != null ? (long)Wav.Read(v.Wav).rate : 0L;
                m["utterances"] = (long)bar.Talk.Router.Utterances;
                m["said_after_voice"] = (long)bar.Talk.Said;
                m["heard_signs"] = (long)bar.Talk.Heard;
                bar.Talk.Brain = HostBrain.For(false);   // (the real one: tests and headless are --bartender off = scripted text)
                m["host_tier"] = bar.Talk.Brain.Tier;
                m["_said_s"] = bar.Talk.Said;
                gs.Chat.Say(1, "Can I get a beer?", false);
            }
            else if (lab.T > 5.6 && m.ContainsKey("_said_s") && !lab.Done && (bar.Talk.Said > (int)m["_said_s"]! && bar.Talk.InLine == 0 && bar.Talk.SaidHere == bar.Talk.Said || lab.T > 9.0))
            {
                var r = bar.Talk.LastReply;
                m["scripted_say"] = r != null && r.Say != "" && r.Fallback != "" && r.WavPath == "";
                m["scripted_frames"] = (long)bar.Talk.LastFrames;
                lab.Ok = (long)m["asked"]! == 1 && (string)m["asked_text"]! == "Evening. Can I get a whiskey sour?" && (long)m["said"]! == 1 && (long)m["to"]! == 1
                    && ((string)m["client_say"]!).StartsWith("Evening, ", StringComparison.Ordinal) && (string)m["client_mood"]! == "sultry" && (string)m["client_action"]! == "pour"
                    && (long)m["client_frames"]! == 25 && (long)m["client_cues"]! == 3 && (long)m["audio_bytes"]! == 48000 && (long)m["client_rate"]! == 24000
                    && (bool)m["chat_line"]! && (long)m["far_said"]! == 1 && (bool)m["voice_asked"]! && (bool)m["listening"]! && (long)m["heard_signs"]! >= 2 && (long)m["voice_wav_rate"]! == 16000 && (long)m["utterances"]! == 1
                    && (long)m["said_after_voice"]! == 2 && (string)m["host_tier"]! == "off" && (bool)m["scripted_say"]! && (long)m["scripted_frames"]! == 0;
                lab.Done = true;
            }
        }, "port only: asked 1, said 1 to 1, client line (sultry, pour, 25 frames, 3 cues), 48000 audio bytes (16-bit PCM at 24 kHz), chat line from Lilith, far chat ignored, one push-to-talk utterance as a 16 kHz WAV, host brain off -> scripted text, ok", prebuilt: true);

        /// <summary>2026-12-22 (the owner's default microphone was a capture card): a press of the talk key with only silence in it gets her
        /// "can't hear you" line, not the brain; another one right after gets nothing.</summary>
        [UnityTest]
        public IEnumerator BarSilentMicrophone() => Run("bar_silent_mic", 20, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            void Press()
            {
                var mic = new SmuckoDome.Game.Voice.QueueCapture();
                mic.Push(new float[SmuckoDome.Core.Net.VoiceCodec.Frame]);
                gs.Voice.Capture = mic;
                gs.Voice.ClientTick(0.0, true, false);
            }
            if (lab.At(0.3))
            {
                bar.Talk.Brain = HostBrain.For(false);
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
            }
            else if (lab.T > 0.6 && lab.T < 1.4 || lab.T > 2.8 && lab.T < 3.6)
                Press();
            else if (lab.At(2.6))
            {
                string say = bar.Talk.LastReply?.Say ?? "";
                m["first"] = (long)bar.Talk.Said;
                m["hers"] = say != "" && File.ReadAllText(Path.Combine(HostBrain.ShippedDir(), "persona.json")).Contains("\"" + say + "\"");
            }
            else if (lab.At(5.0))
            {
                m["said"] = (long)bar.Talk.Said;
                m["presses"] = (long)bar.Talk.SilentPresses;
                m["signs"] = (long)bar.Talk.Heard;
                lab.Ok = (long)m["first"]! == 1 && (bool)m["hers"]! && (long)m["said"]! == 1 && (long)m["presses"]! == 2 && (long)m["signs"]! == 0;
                lab.Done = true;
            }
        }, "port only: one can't-hear line for two silent presses, no listening sign", prebuilt: true);

        /// <summary>Port (2026-12-20): passing out at LILITH'S gets her "passed_out" bark (persona events, gender-neutral), said
        /// like her other lines (to the player, positional, the casino's chat; with the AI off: the scripted text); with no brain
        /// she says nothing and the nap still happens.</summary>
        [UnityTest]
        public IEnumerator BarPassOutBark() => Run("bar_pass_out_bark", 20, (lab, gs, y, me) =>
        {
            var c = y.Casino;
            if (c == null)
                return;
            var bar = c.Bar;
            var m = lab.M;
            if (lab.At(0.3))
            {
                bar.Talk.Brain = HostBrain.For(false);   // (tests: --bartender off = scripted text)
                y.Respawn(me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
            }
            else if (lab.At(0.6))
            {
                int barks = bar.Talk.Barks, said = bar.Talk.Said, chat0 = gs.Chat.Log.Count;
                bar.Buzz[1] = 99.0;
                bar.LabTickPlayer(me, 0.0);
                var r = bar.Talk.LastReply;
                string say = r?.Say ?? "";
                string persona = File.ReadAllText(Path.Combine(HostBrain.ShippedDir(), "persona.json"));
                m["asleep"] = bar.Asleep.ContainsKey(1);
                m["barked"] = (long)(bar.Talk.Barks - barks);
                m["said"] = (long)(bar.Talk.Said - said);
                m["to"] = (long)bar.Talk.LastTo;
                m["say"] = say;
                m["mood"] = r?.Mood ?? "";
                m["from_persona"] = say != "" && persona.Contains("\"" + say + "\"");
                m["neutral"] = !System.Text.RegularExpressions.Regex.IsMatch(say, @"\b(he|him|his|she|her)\b");
                bool chat = false;
                for (int i = chat0; i < gs.Chat.Log.Count; i++)
                    chat |= gs.Chat.Log[i].Name == "Lilith" && gs.Chat.Log[i].Text == say;
                m["chat_line"] = chat;
            }
            else if (lab.At(1.0))
            {
                m["client_say"] = bar.Talk.LastSay == (string)m["say"]!;
                // no brain (nobody listening): no line, the nap as before
                bar.Talk.Brain = null;
                bar.Asleep.Remove(1);
                int barks = bar.Talk.Barks;
                bar.Buzz[1] = 99.0;
                bar.LabTickPlayer(me, 0.0);
                m["asleep2"] = bar.Asleep.ContainsKey(1);
                m["barked2"] = (long)(bar.Talk.Barks - barks);
                lab.Ok = (bool)m["asleep"]! && (long)m["barked"]! == 1 && (long)m["said"]! == 1 && (long)m["to"]! == 1 && (string)m["mood"]! == "amused"
                    && (bool)m["from_persona"]! && (bool)m["neutral"]! && (bool)m["chat_line"]! && (bool)m["client_say"]! && (bool)m["asleep2"]! && (long)m["barked2"]! == 0;
                lab.Done = true;
            }
        }, "port only: asleep, barked 1, said 1 to 1, mood amused, a persona passed_out line, gender-neutral, chat line, the client got it; no brain: asleep, no bark, ok", prebuilt: true);
    }
}

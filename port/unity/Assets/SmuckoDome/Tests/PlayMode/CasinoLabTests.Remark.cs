using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>LILITH in the middle of a remark on somebody's game when a customer talks to her (2026-12-22): never cut off in the middle of
    /// a word, and nobody's order lost. With her own recordings where they are (StreamingAssets/lilith_lounge, not in git), else with
    /// tones as long as a line.</summary>
    public partial class CasinoLabTests
    {
        [UnityTest]
        public IEnumerator RemarkGivesWay() => Played("remark_gives_way", 90, GivesWayScript);

        static byte[] LongTone(double secs)
        {
            int rate = 24000, n = (int)(rate * secs);
            var pcm = new byte[n * 2];
            for (int i = 0; i < n; i++)
            {
                short v = (short)(Math.Sin(2 * Math.PI * 200 * i / rate) * 9000);
                pcm[i * 2] = (byte)(v & 0xff);
                pcm[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            return SmuckoDome.Core.Bartender.Wav.Write(pcm, rate);
        }

        static IEnumerator Remark(Hand h, LoungeMoment m)
        {
            var v = h.C.Voice;
            int was = v.Remarks, here = h.C.Bar.Talk.SaidHere;
            for (int i = 0; i < 60 * 20 && v.Remarks == was; i++)   // (she may be on her way to a glass)
            {
                yield return null;
                v.Tick(60);
                v.Offer(1, m, false);
            }
            h.Check("a remark", v.Remarks == was + 1, v.Remarks);
            yield return Until(h, () => h.C.Bar.Talk.SaidHere > here, 3, "she says it");
        }

        static IEnumerator GivesWayScript(Hand h)
        {
            string real = LoungeVoice.Dir, tones = "";
            if (!File.Exists(Path.Combine(real, "01.wav")))
            {
                tones = LoungeVoice.Dir = Path.Combine(Application.temporaryCachePath, "lines_lab3");
                Directory.CreateDirectory(tones);
                foreach (var l in LoungeLines.All)
                    File.WriteAllBytes(Path.Combine(tones, l.File), LongTone(4.5));
            }
            h.Lab.M["recordings"] = tones == "";
            try
            {
                var talk = h.C.Bar.Talk;
                h.C.Voice.LabForget();
                talk.Brain = new FakeBrain { Wav = ToneWav() };
                h.C.WalletOf(1)!.Chips = 1000;
                h.Y.Respawn(h.Me, BarTable.DrinkSpot(3) + new Vec3(0, 1.0f, 0));
                yield return Secs(1);

                // an order right at the start: she breaks off softly, and then the answer; the order's in
                yield return Remark(h, LoungeMoment.Scratch);
                string remark = talk.LastSay;
                yield return Secs(0.5);
                h.Check("still on it", talk.OnLeft > SmuckoDome.App.Lobby.BarTalk.FinishS, talk.OnLeft);
                int orders = talk.Orders, chips = (int)h.C.ChipsOf(1);
                h.Gs.Chat.Say(1, "Can I get a beer?", false);
                yield return Secs(0.1);
                h.Check("gives way", talk.Hushed == 1 && talk.Faded == 1 && talk.Fading && talk.LastSay == remark, talk.Hushed + " " + talk.Faded + " " + talk.LastSay);
                yield return Secs(0.35);
                yield return Until(h, () => talk.LastSay.StartsWith("Evening", StringComparison.Ordinal), 1.5, "the answer");
                h.Check("ordered", talk.Orders == orders + 1 && talk.LastOrderResult == "", talk.LastOrderResult);
                h.Check("paid", h.C.ChipsOf(1) < chips, h.C.ChipsOf(1));
                h.C.Bar.LabClearOrders();
                yield return Until(h, () => talk.OnLeft <= 0 && h.C.Voice.Free == false || talk.OnLeft <= 0, 4, "answered");

                // nearly done: she finishes, and only then answers
                yield return Secs(1);
                h.C.Bar.LabClearOrders();
                yield return Until(h, () => h.C.Bar.MakingNow == null, 30, "her hands free");
                h.C.Voice.Tick(60);
                yield return Remark(h, LoungeMoment.Scratch);
                remark = talk.LastSay;
                yield return Until(h, () => talk.OnLeft < SmuckoDome.App.Lobby.BarTalk.FinishS - 0.2, 9, "nearly done");
                int faded = talk.Faded;
                double left = talk.OnLeft;
                h.Gs.Chat.Say(1, "Evening, Lilith.", false);
                yield return Secs(left - 0.15);
                h.Check("finished first", talk.LastSay == remark && talk.OnLeft > 0 && talk.Faded == faded && !talk.Fading, talk.LastSay + " " + talk.OnLeft);
                yield return Until(h, () => talk.LastSay.StartsWith("Evening", StringComparison.Ordinal), 2, "then the answer");
                yield return Until(h, () => talk.OnLeft <= 0, 4, "said");

                // somebody's voice stops her too, and while they talk she starts no other
                yield return Remark(h, LoungeMoment.Scratch);
                h.Check("looks at him", LoungeVoice.Looked is Vec3 at && Vec3.Distance(at, h.Me.Position + new Vec3(0, 0.66f, 0)) < 0.2f, LoungeVoice.Looked?.ToString());
                int hushed = talk.Hushed;
                var loud = new SmuckoDome.Core.Net.VoiceCodec().Encode(SmuckoDome.Core.Net.VoiceCodec.Tone(0, SmuckoDome.Core.Net.VoiceCodec.Frame, 0.3));
                talk.OnVoice(1, loud);
                yield return Secs(0.1);
                h.Check("hears a voice", talk.Hushed == hushed + 1 && talk.Fading, talk.Hushed);
                yield return Secs(0.4);
                h.Check("quiet", talk.OnLeft <= 0, talk.OnLeft);
                int n = h.C.Voice.Remarks;
                for (int i = 0; i < 20; i++)
                {
                    talk.OnVoice(1, loud);
                    h.C.Voice.Tick(60);
                    h.C.Pool.LabHer(1, LoungeMoment.Scratch);
                }
                h.Check("not over somebody", h.C.Voice.Remarks == n, h.C.Voice.Remarks - n);

                // two answers one after the other: both are said, whole
                yield return Secs(2);
                int here = talk.SaidHere, f2 = talk.Faded;
                talk.Say(1, new SmuckoDome.Core.Bartender.TalkReply { Say = "One.", WavPath = ToneWav() });
                talk.Say(1, new SmuckoDome.Core.Bartender.TalkReply { Say = "Two.", WavPath = ToneWav() });
                yield return Secs(0.6);
                h.Check("one", talk.LastSay == "One." && talk.InLine == 1, talk.LastSay + " " + talk.InLine);
                yield return Secs(1.0);
                h.Check("two", talk.LastSay == "Two." && talk.SaidHere == here + 2 && talk.Faded == f2, talk.LastSay);
            }
            finally
            {
                LoungeVoice.Dir = real;
                h.C.Voice.LabForget();
                if (tones != "")
                    Directory.Delete(tones, true);
            }
        }
    }
}

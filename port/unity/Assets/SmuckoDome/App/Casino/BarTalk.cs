using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>Her voice for one line, to one client in range (reliable, in order): a run of N 40 ms frames of 16-bit mono
    /// PCM at Rate (Core LineAudio.EncodePcm: the TTS wav's own rate, 24 kHz from Qwen3-TTS) starting at frame First.
    /// 2026-12-20 owner: "staticky, like an old radio": it used to be the voice chat's 16 kHz IMA ADPCM frames, under the
    /// retired id Casino + 27; this format has its own id (<see cref="CasinoMsgs.LilithAudio"/> = Casino + 28).</summary>
    public sealed class LilithAudioMsg : INetMessage
    {
        public int Seq, First, N, Rate;
        public byte[] Data = Array.Empty<byte>();
        public void Write(NetWriter w)
        {
            w.VarInt(Seq);
            w.VarInt(First);
            w.VarInt(N);
            w.VarInt(Rate);
            w.VarInt(Data.Length);
            foreach (var b in Data) w.Byte(b);
        }
        public void Read(NetReader r)
        {
            Seq = (int)r.VarInt();
            First = (int)r.VarInt();
            N = (int)Math.Min(r.VarInt(), BarTalk.ChunkBytes / LineAudio.PcmFrameBytes(LineAudio.MinRate));
            Rate = (int)Math.Clamp(r.VarInt(), LineAudio.MinRate, LineAudio.MaxRate);
            int n = (int)Math.Min(r.VarInt(), BarTalk.ChunkBytes);
            Data = new byte[n];
            for (int i = 0; i < n; i++) Data[i] = r.Byte();
        }
    }

    /// <summary>
    /// Talking to Lilith (the owner, 2026-12-19). Server: a player's chat line while at the counter (standing or on a
    /// stool) and push-to-talk voice near it go through Core <see cref="TalkRouter"/> (one reply at a time, one waiting line
    /// each) to the brain (<see cref="HostBrain"/>: her sidecar or scripted lines; the demo's set under --lilith-demo). Her
    /// reply goes out once: <c>_c_say</c> (line, mood, action, the Rhubarb cues packed, how many audio frames this client
    /// gets) to every player in the casino, the audio (her WAV as 16-bit PCM at its own rate, LineAudio.EncodePcm, ~48 KB a
    /// second at 24 kHz, in chunks of at most <see cref="ChunkBytes"/>)
    /// only to those within <see cref="TalkRouter.HearRange"/> of her, and the line as a chat line from "Lilith" to them.
    /// Client: the chunks are put together and played as positional audio from her mouth (Lilith.Speak), her mouth on the
    /// cues, the mood held, the action played; out of range, the mouth moves on the cues without sound.
    /// </summary>
    public sealed class BarTalk
    {
        /// <summary>Bytes of line audio in one message at most (whole 40 ms frames: 4 at 24 kHz, 7680 bytes).</summary>
        public const int ChunkBytes = 8192;
        public const string Name = "Lilith";
        public static readonly Rgba ChatColor = new Rgba(0.95f, 0.3f, 0.45f);
        /// <summary>A client waits this long for a line's audio before saying it silently.</summary>
        public const float AudioWait = 2.0f;

        readonly BarTable _bar;
        Casino C => _bar.Casino;
        public readonly TalkRouter Router = new TalkRouter();
        /// <summary>Server: what answers (null: nobody's listening; labs set one).</summary>
        public IBarBrain? Brain;
        readonly ConcurrentQueue<(TalkJob Job, TalkReply? Reply, string Err)> _done = new ConcurrentQueue<(TalkJob, TalkReply?, string)>();
        readonly CancellationTokenSource _cts = new CancellationTokenSource();
        double _now;
        /// <summary>Server: the talk clock (seconds).</summary>
        public double Now => _now;
        int _seq;
        /// <summary>Server stats (labs): lines said, audio bytes sent, chat lines heard, voice utterances heard, failures.</summary>
        public int Said, AudioBytes, HeardText, Failed;
        /// <summary>Server: the last line sent (labs).</summary>
        public TalkReply? LastReply;
        public int LastTo = -1;
        /// <summary>Server: what drink each player ordered last (her small talk, "another one").</summary>
        public readonly GdDict<int, string> LastOrder = new GdDict<int, string>();
        /// <summary>Server: when each player last shouted at the counter (BarTable: a loud push-to-talk order jumps the queue).</summary>
        public readonly GdDict<int, double> LoudAt = new GdDict<int, double>();
        /// <summary>Server: when each player was last told to type (push-to-talk with no speech-to-text: once in 30 s).</summary>
        readonly GdDict<int, double> _toldType = new GdDict<int, double>();
        /// <summary>Server (labs): orders taken by talking, and the last one's drink index (-1 none) and result.</summary>
        public int Orders;
        public int LastOrderDrink = -1;
        public string LastOrderResult = "";
        /// <summary>Server (labs): orders that failed after her line, and were answered with her refusal instead.</summary>
        public int Refusals;

        public BarTalk(BarTable bar) { _bar = bar; }

        // ------------------------------------------------------------------ server

        /// <summary>At the counter: in front of it or at its north return (stools included: they're there).</summary>
        bool AtCounter(int pid) => C.PlayerOf(pid) is IPlayer p && CasinoRoom.InCasino(p.Position) && BarTable.AtCounter(p.Position);

        /// <summary>Near it for push-to-talk: at the counter or within 3.5 m of her.</summary>
        bool NearCounter(int pid)
        {
            if (!(C.PlayerOf(pid) is IPlayer p) || !CasinoRoom.InCasino(p.Position))
                return false;
            return BarTable.AtCounter(p.Position) || Vec3.Distance(p.Position, Mouth()) < 3.5f;
        }

        /// <summary>Her mouth (server: where she stands at home; the clients play it from her real head).</summary>
        static Vec3 Mouth() => L.At(new Vec3(CasinoRoom.LilithX, 1.6f, BarTable.HomeZ));

        public void OnChat(int pid, string text, bool team)
        {
            if (Brain == null || team)
                return;
            if (Router.OfferText(pid, text, AtCounter(pid), _now))
            {
                HeardText++;
                Hush();
            }
        }

        // ---- a remark gives way (2026-12-22): whoever talks to her comes before what she had to say about somebody's game

        int _remark;
        double _remarkEnd = -1.0, _spokenTo = -100.0;
        /// <summary>Server (labs): remarks that gave way.</summary>
        public int Hushed;
        /// <summary>Server: somebody is talking to her right now (their words aren't in the queue before they pause).</summary>
        public bool SpokenTo => _now - _spokenTo < 1.5;

        /// <summary>Server: somebody talks to her in the middle of a remark: every screen ends it decently (<see cref="OnHush"/>).</summary>
        void Hush()
        {
            if (_now >= _remarkEnd)
                return;
            _remarkEnd = -1.0;
            Hushed++;
            foreach (var p in C.InsidePlayers())
                _bar.ToPeerMsg(p.PeerId, "_c_hush", (long)_remark);
        }

        public void OnVoice(int pid, byte[] frame)
        {
            if (Brain == null)
                return;   // (no speech-to-text in the off / prerender tiers: she asks them to type, BarTalk.Start)
            bool near = NearCounter(pid);
            Router.OfferFrame(pid, frame, near, _now);
            // she shows that she hears them: by what's in the frames, not by the key (Lilith.Listen, on every screen in there)
            bool talks = near && SmuckoDome.Core.Net.VoiceCodec.Level(frame) > Hears;
            if (talks)
            {
                _spokenTo = _now;
                Hush();
            }
            if (talks && _now - _heardAt.Get(pid, -100.0) >= 0.4)
            {
                _heardAt[pid] = _now;
                Heard++;
                foreach (var p in C.InsidePlayers())
                    _bar.ToPeerMsg(p.PeerId, "_c_hear", (long)pid);
            }
        }

        /// <summary>A voice frame this loud is somebody talking; a whole press under <see cref="Silence"/> is a dead microphone.</summary>
        public const double Hears = 0.006, Silence = 0.002, CantHearEvery = 30.0;
        readonly GdDict<int, double> _heardAt = new GdDict<int, double>(), _toldDeaf = new GdDict<int, double>();
        /// <summary>(labs) signs given, silent presses, her lines about them.</summary>
        public int Heard, SilentPresses, ToldDeaf;

        static bool Silent(List<byte[]> frames)
        {
            foreach (var f in frames)
                if (SmuckoDome.Core.Net.VoiceCodec.Level(f) > Silence)
                    return false;
            return true;
        }

        /// <summary>Client: she turns to whoever she hears.</summary>
        public void OnHear(int pid)
        {
            if (C.PlayerOf(pid) is SmuckoDome.Game.Entities.EntityBase e && e != null)
                Lilith.Current?.Listen(e.transform);
        }

        /// <summary>(labs, which tick faster than real time) Waits for the worker's reply to the line she's answering, if any.</summary>
        public void LabAwaitReply()
        {
            if (Router.Busy >= 0)
                SpinWait.SpinUntil(() => !_done.IsEmpty, 10000);
        }

        public void ServerTick(double dt)
        {
            _now += dt;
            if (Brain == null)
                return;
            Router.Tick(_now);
            while (_done.TryDequeue(out var d))
            {
                Router.Done();
                if (d.Reply == null)
                {
                    Failed++;
                    UnityEngine.Debug.LogWarning("bartender: reply failed: " + d.Err);
                    continue;
                }
                if (C.PlayerOf(d.Job.Pid) != null)
                {
                    var reply = d.Reply;
                    string failed = TakeOrder(d.Job, reply);
                    if (failed != "")
                    {
                        // the order failed after her line was written (the server's check is the last word): she says so instead
                        Refusals++;
                        reply = Brain.Refused(failed, reply.Heard);
                    }
                    Say(d.Job.Pid, reply);
                }
            }
            var job = Router.Next();
            if (job != null)
                Start(job);
        }

        /// <summary>The order in an exchange, if any (2026-12-20: ordering is only by talking): the drink her brain named or
        /// the player's words name (Core BarMenu.Resolve; never anything the client claims), paid from their wallet like
        /// the old buttons; a loud push-to-talk order jumps the queue. Returns "" (no order, or it went in) or why the order
        /// failed ("chips", "cheat", "queued").</summary>
        string TakeOrder(TalkJob job, TalkReply r)
        {
            if (LilithDemo.On)
                return "";   // (the recorded demo places its own orders, on the house: LilithDemo)
            int d = SmuckoDome.Core.Casino.BarMenu.Resolve(r.Heard, r.Action, r.Drink, LastOrder.Get(job.Pid, ""));
            LastOrderDrink = d;
            if (d < 0)
                return "";
            bool shout = job.Voice && LoudAt.TryGetValue(job.Pid, out var la) && la >= job.At - 0.2;
            LastOrderResult = _bar.OrderByTalk(job.Pid, d, shout);
            Orders++;
            // ("a beer and a shot": her line named both; if the second fails after all, the rail says why)
            int also = LastOrderResult == "" ? SmuckoDome.Core.Casino.BarMenu.ById(r.Also) : -1;
            if (also >= 0 && _bar.OrderByTalk(job.Pid, also, false, true) == "")
                Orders++;
            return LastOrderResult;
        }

        /// <summary>The customer's state for her brain: chips, last order, what they've spent here, and whether an order would
        /// be refused (caught cheating, one already waiting), so her line says what really happens; how drunk, and whether they
        /// passed out tonight or just woke up (no cut-off, the owner 2026-12-20: she mocks it, and insults more booze after a nap).</summary>
        BarState StateOf(int pid)
        {
            bool waiting = false;
            foreach (var q in _bar.O.Queue)
                waiting |= q.Pid == pid;
            return new BarState
            {
                Chips = C.ChipsOf(pid), LastOrder = LastOrder.Get(pid, ""), Tab = _bar.O.Tab.Get(pid, 0),
                Cheat = _bar.O.Cheats.Has(pid), Waiting = waiting,
                JustWokeUp = _bar.Woke.Has(pid), KnockedOut = _bar.KnockedOut.Get(pid, 0),
                // (2026-12-20 PC take 5/6: how drunk they really are, material for her instead of an invented past)
                Buzz = BuzzName(_bar.LevelOf(pid)),
            };
        }

        /// <summary>A bar level (BarTable.LevelOf) as her line is told it: "TIPSY" ... "LEGLESS"; sober is "" (nothing to tell, a shorter prompt).</summary>
        public static string BuzzName(int level) =>
            level >= 1 && level < SmuckoDome.Core.Casino.BarRules.LevelNames.Length ? SmuckoDome.Core.Casino.BarRules.LevelNames[level] : "";

        /// <summary>Lab: the state her brain gets for a player.</summary>
        public BarState StateFor(int pid) => StateOf(pid);

        void Start(TalkJob j)
        {
            var brain = Brain!;
            if (j.Voice && !LilithDemo.On && Silent(j.Frames!))
            {
                // (2026-12-22: the owner's default microphone was a capture card; to them she just ignored every word)
                SilentPresses++;
                if (_now - _toldDeaf.Get(j.Pid, -100.0) >= CantHearEvery && brain.CantHear() is { } deaf && deaf.Say != "")
                {
                    _toldDeaf[j.Pid] = _now;
                    ToldDeaf++;
                    Say(j.Pid, deaf);
                }
                Router.Done();
                return;
            }
            if (j.Voice && (brain.Tier == "off" || brain.Tier == "prerender"))
            {
                // (no speech-to-text: she tells them to type, once in a while; the rest is ignored)
                if (_now - _toldType.Get(j.Pid, -100.0) < 30.0)
                {
                    Router.Done();
                    return;
                }
                _toldType[j.Pid] = _now;
            }
            var req = new TalkRequest
            {
                Player = C.Mode.PNameOf(j.Pid), Text = j.Text, Wav = j.Voice ? LineAudio.ToWav(j.Frames!) : null, Voice = true,
                State = StateOf(j.Pid),
            };
            var ct = _cts.Token;
            Task.Run(async () =>
            {
                try
                {
                    var r = await brain.TalkAsync(req, ct).ConfigureAwait(false);
                    _done.Enqueue((j, r, ""));
                }
                catch (Exception e)
                {
                    _done.Enqueue((j, null, e.Message));
                }
            });
        }

        /// <summary>Server: her line to a player (toPid; -1 = to the room) to everyone in the casino, audio to those in range. write: in the chat too (an answer
        /// is, they may have typed; a remark at the tables is only heard: the owner, 2026-12-22, no text on the screen).</summary>
        public void Say(int toPid, TalkReply r, bool write = true)
        {
            var frames = new List<byte[]>();
            int rate = 0;
            if (r.WavPath != "" && File.Exists(r.WavPath))
            {
                // (her wav as it is, 16-bit PCM at its own rate: the voice chat's ADPCM made her sound like an old radio)
                try { (rate, frames) = LineAudio.EncodePcm(File.ReadAllBytes(r.WavPath)); }
                catch (Exception e) { UnityEngine.Debug.LogWarning("bartender: " + r.WavPath + ": " + e.Message); }
            }
            double dur = frames.Count > 0 ? frames.Count * LineAudio.PcmFrameS(rate) : r.Cues.Count > 0 ? r.Cues[r.Cues.Count - 1].End : BartenderService.ExpectedAudioS(r.Say);
            _seq++;
            Said++;
            LastReply = r;
            LastTo = toPid;
            bool remark = r.Fallback == "lounge";   // (LoungeVoice: a word about somebody's game)
            _remark = _seq;
            _remarkEnd = remark ? _now + dur + 0.5 : -1.0;
            string cues = MouthMap.Pack(r.Cues);
            var inside = new List<(int, Vec3)>();
            foreach (var p in C.InsidePlayers())
                inside.Add((p.PeerId, p.Position));
            var hear = new HashSet<int>(TalkRouter.Hearers(inside, Mouth()));
            foreach (var (pid, _) in inside)
            {
                bool h = hear.Contains(pid);
                _bar.ToPeerMsg(pid, "_c_say", (long)_seq, (long)toPid, r.Say, r.Mood, r.Action, cues, h ? (long)frames.Count : 0L, dur, remark);
                if (!h || frames.Count == 0)
                    continue;
                int fb = LineAudio.PcmFrameBytes(rate), per = Math.Max(1, ChunkBytes / fb);
                for (int i = 0; i < frames.Count; i += per)
                {
                    int n = Math.Min(per, frames.Count - i);
                    var data = new byte[n * fb];
                    for (int k = 0; k < n; k++)
                        Buffer.BlockCopy(frames[i + k], 0, data, k * fb, fb);
                    C.ToPeer(pid, new LilithAudioMsg { Seq = _seq, First = i, N = n, Rate = rate, Data = data }, Delivery.Reliable);
                    AudioBytes += data.Length;
                }
            }
            if (!write)
                return;
            Written++;
            C.Session.Chat.NpcLine(Name, ChatColor, r.Say, hear);
        }

        /// <summary>Server (labs): lines of hers that went into the chat.</summary>
        public int Written;

        /// <summary>Server (labs): event lines said (Bark).</summary>
        public int Barks;

        /// <summary>Server: her line on a game event for a player ("passed_out": BarTable.PassOut), said like her other lines
        /// (positional voice, the casino's chat). Nothing without a brain, in the recorded demo, or when the brain has no line.</summary>
        public bool Bark(int pid, string eventId)
        {
            if (Brain == null || LilithDemo.On)
                return false;
            TalkReply? r;
            try { r = Brain.Bark(eventId); }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("bartender: bark " + eventId + " failed: " + e.Message);
                return false;
            }
            if (r == null || r.Say == "")
                return false;
            Barks++;
            Say(pid, r);
            return true;
        }

        public void Teardown() => _cts.Cancel();

        // ------------------------------------------------------------------ client

        sealed class Line
        {
            public int Seq, To, Frames, Rate;
            public string Say = "", Mood = "", Action = "";
            public List<MouthCue> Cues = new List<MouthCue>();
            public double Dur;
            public byte[][] Audio = Array.Empty<byte[]>();
            public int Got;
            public float Since;
            public bool Remark;
        }

        Line? _pending;
        UnityEngine.AudioClip? _clip;
        /// <summary>Client (labs): lines said here, and the last one's (say, mood, action, audio frames got, cues).</summary>
        public int SaidHere;
        public string LastSay = "", LastMood = "", LastAction = "";
        public int LastFrames, LastCues, LastRate;
        public bool LastPlayedAudio;

        public void OnSay(List<object?> a)
        {
            if (a.Count < 8)
                return;
            if (_pending != null)
                Turn(_pending);   // (the one before never got all its audio: say it now)
            var l = new Line
            {
                Seq = (int)GdVar.Int(a[0]), To = (int)GdVar.Int(a[1]), Say = a[2] as string ?? "", Mood = a[3] as string ?? "", Action = a[4] as string ?? "",
                Cues = MouthMap.Unpack(a[5] as string ?? ""), Frames = (int)Math.Min(GdVar.Int(a[6]), 2000), Dur = GdVar.Float(a[7]),
                Remark = a.Count > 8 && a[8] is bool rm && rm,
            };
            l.Audio = new byte[l.Frames][];
            _pending = null;
            if (l.Frames == 0)
                Turn(l);
            else
                _pending = l;
        }

        public void OnAudio(LilithAudioMsg m)
        {
            var l = _pending;
            if (l == null || m.Seq != l.Seq || m.First < 0 || (l.Rate != 0 && m.Rate != l.Rate))
                return;
            l.Rate = m.Rate;
            int fb = LineAudio.PcmFrameBytes(m.Rate);
            for (int k = 0; k < m.N && m.First + k < l.Frames && (k + 1) * fb <= m.Data.Length; k++)
            {
                if (l.Audio[m.First + k] != null)
                    continue;
                var f = new byte[fb];
                Buffer.BlockCopy(m.Data, k * fb, f, 0, fb);
                l.Audio[m.First + k] = f;
                l.Got++;
            }
            if (l.Got >= l.Frames)
            {
                _pending = null;
                Turn(l);
            }
        }

        // ---- one line after the other (2026-12-22: a new one used to cut the old one off in the middle of a word)

        /// <summary>A line with no more than this left is finished; one that has to give way fades out in <see cref="FadeS"/>.</summary>
        public const double FinishS = 1.5, FadeS = 0.3;
        readonly Queue<Line> _next = new Queue<Line>();
        Line? _on;
        double _onLeft, _fade;
        /// <summary>Client (labs): lines that gave way, seconds left of the one she's on, lines waiting for it.</summary>
        public int Faded;
        public double OnLeft => _on != null ? _onLeft : 0.0;
        public int InLine => _next.Count;
        public bool Fading => _fade > 0.0;

        /// <summary>Client: this line is hers to say: now, or once the one she's on is over.</summary>
        void Turn(Line l)
        {
            _next.Enqueue(l);
            Go();
        }

        void Go()
        {
            // (a remark gives way to anything; an answer is somebody's, and gives way only when they pile up)
            if (_on != null && _next.Count > 0 && (_on.Remark || _next.Count > 1))
                GiveWay();
            if (_on != null || _next.Count == 0)
                return;
            _on = _next.Dequeue();
            _onLeft = Math.Max(0.1, _on.Dur) + 0.08;   // (the sound starts a moment after the picture)
            if (_on.Remark)
            {
                _onLeft += LookFirst;
                _lookAgain = 0.0;
                LookOver(0.0);
            }
            Play(_on);
        }

        /// <summary>Seconds she looks at whoever a remark is for before she says it. The quiet is part of the line: speaking, she starts no
        /// chore of hers in it.</summary>
        public const double LookFirst = 0.5;
        double _lookAgain;

        /// <summary>Client: her head to the one she's remarking on, wherever they walk, till a second after the line. Asked again and again:
        /// she doesn't take it while her hands are busy (Lilith.Glance).</summary>
        void LookOver(double dt)
        {
            _lookAgain -= dt;
            if (_lookAgain > 0.0 || !(C.PlayerOf(_on!.To) is IPlayer p))
                return;
            _lookAgain = 0.2;
            LoungeVoice.LookAt(p.Position + new Vec3(0, 0.66f, 0), (float)(_onLeft + 1.0));
        }

        void GiveWay()
        {
            if (_on == null || _onLeft <= FinishS || _fade > 0.0)
                return;
            _fade = FadeS;
            Faded++;
        }

        /// <summary>Client: somebody talks to her: the remark ends (almost done, it's finished; not begun yet, it's dropped).</summary>
        public void OnHush(int seq)
        {
            if (_pending != null && _pending.Seq == seq)
                _pending = null;
            else if (_on != null && _on.Seq == seq)
                GiveWay();
            else
                for (int n = _next.Count; n > 0; n--)
                    if (_next.Dequeue() is var l && l.Seq != seq)
                        _next.Enqueue(l);
        }

        void LineTick(double dt)
        {
            if (_on == null)
                return;
            if (_on.Remark && _fade <= 0.0)
                LookOver(dt);
            _onLeft -= dt;
            var her = Lilith.Current;
            if (_fade > 0.0)
            {
                _fade -= dt;
                if (her != null)
                    LilithVoiceMix.On(her).Fade = (float)Math.Clamp(_fade / FadeS, 0.0, 1.0);
                if (_fade <= 0.0)
                {
                    _fade = 0.0;
                    _onLeft = 0.0;
                    if (her != null)
                    {
                        LilithVoiceMix.On(her).Stop();
                        if (_next.Count == 0)
                            her.Speak(null, new List<MouthCue>(), "neutral", "pour", 0.5f, 0f);   // (her mouth shut; a nod to whoever it is)
                    }
                }
            }
            if (_onLeft > 0.0)
                return;
            _on = null;
            Go();
        }

        public void ClientTick(double dt)
        {
            LineTick(dt);
            if (_pending == null)
                return;
            _pending.Since += (float)dt;
            if (_pending.Since >= AudioWait)
            {
                var l = _pending;
                _pending = null;
                Turn(l);
            }
        }

        /// <summary>Her line up to a steady level (peak 0.89, at most x4): the rendered voices come in quiet, and she has to
        /// sit over the casino's bed up close (2026-12-20: 11-15 dB under it in the first video).</summary>
        public static float Normalize(float[] pcm)
        {
            float peak = 0f;
            foreach (var x in pcm)
                peak = Math.Max(peak, Math.Abs(x));
            if (peak < 1e-4f)
                return 1f;
            float k = Math.Min(4f, 0.89f / peak);
            for (int i = 0; i < pcm.Length; i++)
                pcm[i] *= k;
            return k;
        }

        void Play(Line l)
        {
            SaidHere++;
            LastSay = l.Say;
            LastMood = l.Mood;
            LastAction = l.Action;
            LastFrames = l.Got;
            LastCues = l.Cues.Count;
            LastRate = l.Rate;
            LastPlayedAudio = false;
            var her = Lilith.Current;
            if (her == null)
                return;   // (no model here: the chat line is all)
            if (_clip != null)
                UnityEngine.Object.Destroy(_clip);
            _clip = null;
            UnityEngine.AudioClip? clip = null;
            float vol = SmuckoDome.Game.Audio.AudioSystem.Silent ? 0f : (float)SmuckoDome.Game.Audio.Volumes.Gain("SFX");
            if (l.Got > 0 && l.Rate > 0 && vol > 0f)
            {
                var pcm = LineAudio.DecodePcm(l.Audio, l.Rate);   // (a lost chunk is silence; the cues line up, same timeline)
                Normalize(pcm);
                if (l.Remark)
                {
                    var late = new float[pcm.Length + (int)(l.Rate * LookFirst)];
                    Array.Copy(pcm, 0, late, late.Length - pcm.Length, pcm.Length);
                    pcm = late;
                }
                clip = UnityEngine.AudioClip.Create("lilith_line_" + l.Seq, pcm.Length, 1, l.Rate, false);
                clip.SetData(pcm, 0);
                _clip = clip;
                LastPlayedAudio = true;
            }
            var mix = LilithVoiceMix.On(her);
            mix.Fade = 1f;
            mix.Remark = l.Remark ? vol : 0f;
            double wait = l.Remark ? LookFirst : 0.0;
            her.Speak(clip, l.Remark ? l.Cues.ConvertAll(q => new MouthCue(q.Start + wait, q.End + wait, q.Value)) : l.Cues, l.Mood, l.Action, (float)(l.Dur + wait), vol);
            mix.Apply();
        }
    }
}

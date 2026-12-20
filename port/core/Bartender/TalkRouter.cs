using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>One thing a player said to her: typed text, or a push-to-talk utterance (voice frames).</summary>
    public sealed class TalkJob
    {
        public int Pid;
        public string Text = "";
        /// <summary>Voice chat frames (Core VoiceCodec, 16 kHz) of a push-to-talk utterance; null for text.</summary>
        public List<byte[]>? Frames;
        public double At;
        public bool Voice => Frames != null;
    }

    /// <summary>
    /// Who gets to talk to the bartender, and in what order (the game server, BarTable's talk): typed chat from a player
    /// at the counter (standing or on a stool), and push-to-talk voice from one near it, cut into utterances at a
    /// <see cref="PttGap"/> pause. One reply at a time (the sidecar serves one request at a time anyway), first come first
    /// served, one waiting line per player, a short queue (extra lines are dropped: she's busy), and the players in
    /// <see cref="HearRange"/> of her mouth get the audio.
    /// </summary>
    public sealed class TalkRouter
    {
        public const double PttGap = 0.7, PttMin = 0.4, PttMax = 12.0, HearRange = 14.0;
        public const int MaxQueue = 4, MaxText = 200;

        readonly List<TalkJob> _queue = new List<TalkJob>();
        readonly Dictionary<int, (List<byte[]> Frames, double First, double Last)> _ptt = new Dictionary<int, (List<byte[]>, double, double)>();
        /// <summary>The player whose line she's answering now (-1 none).</summary>
        public int Busy { get; private set; } = -1;
        public int Dropped, Utterances;

        public int Waiting => _queue.Count;

        bool Has(int pid)
        {
            if (Busy == pid)
                return true;
            foreach (var j in _queue)
                if (j.Pid == pid)
                    return true;
            return false;
        }

        bool Enqueue(TalkJob j)
        {
            if (Has(j.Pid) || _queue.Count >= MaxQueue)
            {
                Dropped++;
                return false;
            }
            _queue.Add(j);
            return true;
        }

        /// <summary>A chat line: queued when they're at the counter and have nothing waiting. False when not.</summary>
        public bool OfferText(int pid, string text, bool atCounter, double now)
        {
            text = (text ?? "").Trim();
            if (!atCounter || text == "")
                return false;
            if (text.Length > MaxText)
                text = text.Substring(0, MaxText);
            return Enqueue(new TalkJob { Pid = pid, Text = text, At = now });
        }

        /// <summary>One voice frame from a player (any send mode); kept only while they're near the counter.</summary>
        public void OfferFrame(int pid, byte[] frame, bool nearCounter, double now)
        {
            if (!nearCounter)
            {
                _ptt.Remove(pid);
                return;
            }
            if (!_ptt.TryGetValue(pid, out var u))
                u = (new List<byte[]>(), now, now);
            u.Frames.Add(frame);
            u.Last = now;
            _ptt[pid] = u;
            if (u.Frames.Count * LineAudio.FrameS >= PttMax)
                Cut(pid);
        }

        void Cut(int pid)
        {
            var u = _ptt[pid];
            _ptt.Remove(pid);
            if (u.Frames.Count * LineAudio.FrameS < PttMin)
                return;
            Utterances++;
            Enqueue(new TalkJob { Pid = pid, Frames = u.Frames, At = u.First });
        }

        /// <summary>Ends the utterances that have paused for <see cref="PttGap"/>.</summary>
        public void Tick(double now)
        {
            List<int>? done = null;
            foreach (var kv in _ptt)
                if (now - kv.Value.Last >= PttGap)
                    (done ??= new List<int>()).Add(kv.Key);
            if (done != null)
                foreach (var pid in done)
                    Cut(pid);
        }

        /// <summary>The next line to answer, when she's free (marks her busy with it), else null.</summary>
        public TalkJob? Next()
        {
            if (Busy >= 0 || _queue.Count == 0)
                return null;
            var j = _queue[0];
            _queue.RemoveAt(0);
            Busy = j.Pid;
            return j;
        }

        /// <summary>Her reply to the current line is out (or failed): she's free.</summary>
        public void Done() => Busy = -1;

        /// <summary>A player left: their waiting line and utterance go.</summary>
        public void Forget(int pid)
        {
            _queue.RemoveAll(j => j.Pid == pid);
            _ptt.Remove(pid);
        }

        /// <summary>Who hears her line (within range of her mouth), nearest first.</summary>
        public static List<int> Hearers(IEnumerable<(int Pid, Vector3 Pos)> players, Vector3 mouth, double range = HearRange)
        {
            var l = new List<(int Pid, float D)>();
            foreach (var (pid, pos) in players)
            {
                float d = Vector3.Distance(pos, mouth);
                if (d <= range)
                    l.Add((pid, d));
            }
            l.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.Pid.CompareTo(b.Pid));
            return l.ConvertAll(x => x.Pid);
        }
    }
}

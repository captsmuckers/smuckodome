using System;
using System.Collections.Generic;
using SmuckoDome.Core.Net;
using UnityEngine;

namespace SmuckoDome.Game.Voice
{
    /// <summary>Where a client's outgoing voice comes from: 16 kHz mono samples in -1..1 (scripts/mic.gd read()).</summary>
    public interface IVoiceCapture
    {
        bool Running { get; }
        /// <summary>Append everything captured since the last call.</summary>
        void Read(List<float> into, double dt);
        void Start();
        void Stop();
    }

    /// <summary>Tests: samples pushed in by hand come out in order (a fake microphone).</summary>
    public sealed class QueueCapture : IVoiceCapture
    {
        readonly Queue<float> _q = new Queue<float>();
        public bool Running { get; private set; } = true;
        public void Push(IEnumerable<float> s) { foreach (var x in s) _q.Enqueue(x); }
        public void Read(List<float> into, double dt) { while (_q.Count > 0) into.Add(_q.Dequeue()); }
        public void Start() => Running = true;
        public void Stop() => Running = false;
    }

    /// <summary>voice.gd:358-363 --voice-test-tone: VoiceCodec.Tone at real time (16 000 samples a second).</summary>
    public sealed class ToneCapture : IVoiceCapture
    {
        double _due;
        int _n;
        public bool Running { get; private set; } = true;
        public void Read(List<float> into, double dt)
        {
            _due += dt * VoiceCodec.Rate;
            int n = (int)_due;
            _due -= n;
            into.AddRange(VoiceCodec.Tone(_n, n));
            _n += n;
        }
        public void Start() => Running = true;
        public void Stop() => Running = false;
    }

    /// <summary>
    /// scripts/mic.gd on Unity's Microphone: a looping 1 s clip from the chosen device ("Default" = the system's), read
    /// from the last position each frame, box-filtered down to 16 kHz mono (VoiceCodec.Resampler) with the mic gain.
    /// Never made on servers, bots or headless runs (VoiceNet.CanCapture).
    /// </summary>
    public sealed class MicCapture : IVoiceCapture
    {
        string? _device;
        AudioClip? _clip;
        int _last;
        VoiceCodec.Resampler? _rs;
        public double Gain = 1.0;
        float[] _tmp = new float[0];

        public bool Running => _clip != null && Microphone.IsRecording(_device);

        /// <summary>The device names to pick from (Settings &gt; Voice), "Default" first.</summary>
        public static List<string> Devices()
        {
            var o = new List<string> { "Default" };
            o.AddRange(Microphone.devices);
            return o;
        }

        public void SetDevice(string name)
        {
            string? d = name == "Default" || Array.IndexOf(Microphone.devices, name) < 0 ? null : name;
            if (d == _device)
                return;
            bool was = Running;
            Stop();
            _device = d;
            if (was)
                Start();
        }

        public void Start()
        {
            if (Running || Microphone.devices.Length == 0)
                return;
            Microphone.GetDeviceCaps(_device, out int min, out int max);
            int rate = max == 0 ? 48000 : Math.Max(min, Math.Min(max, 48000));
            _clip = Microphone.Start(_device, true, 1, rate);
            _last = 0;
            _rs = new VoiceCodec.Resampler(rate);
        }

        public void Stop()
        {
            if (_clip != null)
                Microphone.End(_device);
            _clip = null;
        }

        public void Read(List<float> into, double dt)
        {
            if (_clip == null || _rs == null)
                return;
            int pos = Microphone.GetPosition(_device);
            int n = pos - _last;
            if (n < 0)
                n += _clip.samples;
            if (n <= 0)
                return;
            if (_tmp.Length < n * _clip.channels)
                _tmp = new float[n * _clip.channels];
            // (a wrap: read the tail, then the head)
            int first = Math.Min(n, _clip.samples - _last);
            var a = new float[first * _clip.channels];
            _clip.GetData(a, _last);
            Array.Copy(a, 0, _tmp, 0, a.Length);
            if (first < n)
            {
                var b = new float[(n - first) * _clip.channels];
                _clip.GetData(b, 0);
                Array.Copy(b, 0, _tmp, a.Length, b.Length);
            }
            _last = pos;
            var lr = new List<System.Numerics.Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                float l = _tmp[i * _clip.channels];
                float r = _clip.channels > 1 ? _tmp[i * _clip.channels + 1] : l;
                lr.Add(new System.Numerics.Vector2(l, r));
            }
            _rs.Push(lr, Gain, into);
        }
    }
}

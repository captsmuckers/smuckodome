using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using SmuckoDome.Core.Bartender;
using SmuckoDome.Core.Casino;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// LILITH on the pool and the darts (server): Core <see cref="LoungeRemarks"/> says when and which; a line is said like her others
    /// (<see cref="BarTalk.Say"/>: her voice from her mouth, to those in earshot), only when nobody is being served or talked to, and only
    /// one that has been recorded: StreamingAssets/lilith_lounge/&lt;nn&gt;.wav, made by tools/bartender/lounge_lines.py, not in git. Without
    /// the recordings she keeps quiet and nothing is written anywhere.
    /// </summary>
    public sealed class LoungeVoice
    {
        public static string Dir = Path.Combine(Application.streamingAssetsPath, "lilith_lounge");
        readonly Casino _c;
        public readonly LoungeRemarks R = new LoungeRemarks();
        System.Random _rnd = new System.Random();
        int _said;
        double _quiet = 99.0;
        /// <summary>(labs) what she said last, how many remarks, every moment offered to her.</summary>
        public LoungeLines.Line? Last;
        public int Remarks, Offered;
        readonly Dictionary<int, bool> _have = new Dictionary<int, bool>();

        public LoungeVoice(Casino c) { _c = c; }
        public void LabSeed(int seed) => _rnd = new System.Random(seed);
        public double Rnd() => _rnd.NextDouble();

        public void Tick(double dt)
        {
            R.Tick(dt);
            _quiet += dt;
            if (_c.Bar != null && _c.Bar.Talk.Said != _said)
            {
                _said = _c.Bar.Talk.Said;
                _quiet = 0;
            }
        }

        /// <summary>Not serving, not talking, nobody waiting for her, and her last line well over.</summary>
        public bool Free => _c.Bar is BarTable b && b.MakingNow == null && b.O.Queue.Count == 0 && b.Talk.Router.Busy < 0 && b.Talk.Router.Waiting == 0 && _quiet > 7.0 && !LilithDemo.On;

        bool Have(LoungeLines.Line l)
        {
            if (!_have.TryGetValue(l.No, out bool h))
                _have[l.No] = h = File.Exists(Path.Combine(Dir, l.File));
            return h;
        }

        /// <summary>Something happened at the table (darts: at the board). hitWall: a dart that missed the whole board. true: she remarked on it.</summary>
        public bool Offer(int pid, LoungeMoment? m, bool darts, bool hitWall = false)
        {
            if (m == null)
                return false;
            Offered++;
            var l = R.Say(m.Value, darts, Free, x => Have(x) && (x.No != 4 || hitWall), Rnd);
            if (l == null)
                return false;
            Last = l;
            Remarks++;
            _c.Bar!.Talk.Say(pid, new TalkReply { Say = l.Text, Mood = MoodOf(l.At), Action = "none", Fallback = "lounge", WavPath = Path.Combine(Dir, l.File), Cues = Cues(l) });
            return true;
        }

        static string MoodOf(LoungeMoment m)
        {
            switch (m)
            {
                case LoungeMoment.Great:
                case LoungeMoment.Bullseye:
                case LoungeMoment.Win: return "sultry";
                case LoungeMoment.Lucky: return "eyeroll";
                case LoungeMoment.Loss:
                case LoungeMoment.EightLost: return "amused";
                default: return "smirk";
            }
        }

        /// <summary>The mouth's shapes for a line (nn.cues beside it: start, end, shape a line); none: BarTalk's own.</summary>
        static List<MouthCue> Cues(LoungeLines.Line l)
        {
            var o = new List<MouthCue>();
            try
            {
                string p = Path.Combine(Dir, Path.ChangeExtension(l.File, ".cues"));
                if (File.Exists(p))
                    foreach (var row in File.ReadAllLines(p))
                    {
                        var f = row.Split(' ');
                        if (f.Length == 3)
                            o.Add(new MouthCue(double.Parse(f[0], CultureInfo.InvariantCulture), double.Parse(f[1], CultureInfo.InvariantCulture), f[2]));
                    }
            }
            catch (Exception e) { Debug.LogWarning("lilith_lounge: " + e.Message); }
            return o;
        }

        // ------------------------------------------------------------------ client

        static MethodInfo? _glance;
        static bool _looked;

        /// <summary>Client, the one place that turns her head to the table: Lilith.Glance(Vector3, float), once she has it (the PC's file);
        /// nothing until then.</summary>
        public static void LookAt(Vec3 at, float secs)
        {
            if (!_looked)
            {
                _looked = true;
                _glance = typeof(Lilith).GetMethod("Glance", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(Vector3), typeof(float) }, null);
            }
            if (_glance != null && Lilith.Current != null)
                _glance.Invoke(Lilith.Current, new object[] { at.ToUnity(), secs });
        }
    }
}

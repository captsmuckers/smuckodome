using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// The tracks' pictures drawn in code: each is painted once, on worker threads, and kept until kart is left for good
    /// (<see cref="Drop"/>). While a track is being built (<see cref="Begin"/> .. <see cref="Finish"/>) a picture is handed out at once,
    /// still empty, and filled when its painter is done, so the build goes on meanwhile; outside a build it's finished when it's handed out.
    /// A painter must depend on nothing but its pixel's place and fixed numbers (no shared random numbers, no Unity objects): the pixels
    /// are the same whatever order the threads run in. A picture's name says everything it depends on.
    /// </summary>
    public static class Pics
    {
        interface IStop { bool Stop { get; } }
        /// <summary>The picture this thread is painting.</summary>
        [ThreadStatic] static IStop? _stop;

        /// <summary>A picture's pixels, to be painted: `paint` gets them all black and see-through.</summary>
        public sealed class Sheet<T> : IStop where T : struct
        {
            readonly int _n;
            readonly Action<T[]>? _paint;
            readonly Sheet<T>? _with;
            readonly Action<T[], T[]>? _both;
            T[]? _px, _second;
            Task? _job;
            volatile bool _dropped;

            public Sheet(int n, Action<T[]> paint)
            {
                _n = n;
                _paint = paint;
            }

            /// <summary>Two pictures painted in one go (a wall and what of it glows).</summary>
            public Sheet(int n, Action<T[], T[]> both, out Sheet<T> second)
            {
                _n = n;
                _both = both;
                second = new Sheet<T>(this);
            }

            Sheet(Sheet<T> first)
            {
                _n = first._n;
                _with = first;
            }

            Task Job
            {
                get
                {
                    if (_with != null)
                        return _with.Job;
                    if (_job == null)
                    {
                        _px = new T[_n];
                        if (_both != null)
                            _second = new T[_n];
                        var (px, second) = (_px, _second);
                        _job = Crew.Run(() =>
                        {
                            if (_dropped)
                                return;
                            _stop = this;
                            try
                            {
                                if (_both != null)
                                    _both(px, second!);
                                else
                                    _paint!(px);
                            }
                            finally
                            {
                                _stop = null;
                            }
                        });
                    }
                    return _job;
                }
            }

            internal void Start() => _ = Job;
            bool IStop.Stop => _dropped;
            /// <summary>Nobody wants it any more: not begun, it never is; begun, it stops at its next row.</summary>
            internal void Forget()
            {
                if (_with != null)
                    _with.Forget();
                else
                    _dropped = true;
            }
            internal bool Done => Job.IsCompleted;

            internal T[] Take()
            {
                Job.GetAwaiter().GetResult();   // (a painter's own exception comes out here)
                var px = _with != null ? _with._second! : _px!;
                if (_with != null)
                    _with._second = null;
                else
                    _px = null;
                return px;
            }
        }

        static readonly Dictionary<string, Texture2D> _kept = new Dictionary<string, Texture2D>();
        static readonly List<(Func<bool> Done, Action Fill, Action Forget)> _wet = new List<(Func<bool>, Action, Action)>();
        /// <summary>Who is building (null: nobody).</summary>
        static object? _by;

        /// <summary>How many pictures are kept, and their memory (bytes, mipmaps too).</summary>
        public static (int N, long Bytes) Kept
        {
            get
            {
                long b = 0;
                int n = 0;
                foreach (var t in _kept.Values)
                    if (t != null)
                    {
                        n++;
                        long one = (long)t.width * t.height * (t.format == TextureFormat.RGBAHalf ? 8 : 4);
                        b += t.mipmapCount > 1 ? one * 4 / 3 : one;
                    }
                return (n, b);
            }
        }

        /// <summary>(tests) a picture's pixels as they go into its texture: name, width, Color[] or Color32[].</summary>
        public static Action<string, int, Array>? Seen;
        static bool _calm;
        /// <summary>Before a track is built: if "Reduce flashing" has changed since the last one, its pictures are painted anew (it takes effect with the next track).</summary>
        public static void Fresh()
        {
            if (_calm != Calm.On)
                Anew();
            _calm = Calm.On;
        }

        /// <summary>Every picture is painted anew by whoever wants it next.</summary>
        public static void Anew()
        {
            _kept.Clear();
            Dropped?.Invoke();
        }

        /// <summary>Pictures still being painted.</summary>
        public static int Wet => _wet.Count;

        /// <summary>The picture called name, painted if it hasn't been. make: the empty texture (size, format, how it wraps).</summary>
        public static Texture2D Of<T>(string name, Sheet<T> sheet, Func<Texture2D> make) where T : struct
        {
            if (_kept.TryGetValue(name, out var t) && t != null)
                return t;
            Crew.MainOnly("making the picture " + name);
            t = make();
            t.name = name;
            _kept[name] = t;
            sheet.Start();
            void Fill()
            {
                try
                {
                    var px = sheet.Take();
                    if (t == null)
                        return;
                    Seen?.Invoke(name, t.width, px);
                    if (px is Color32[] small)
                        t.SetPixels32(small);
                    else
                        t.SetPixels((Color[])(object)px);
                    t.Apply(t.mipmapCount > 1, true);
                }
                catch (Exception e)
                {
                    Failed(name, t, e);
                }
            }
            if (_by != null)
                _wet.Add((() => sheet.Done, Fill, () =>
                {
                    sheet.Forget();
                    if (_kept.TryGetValue(name, out var had) && ReferenceEquals(had, t))
                        _kept.Remove(name);
                }));
            else
                Fill();
            return t;
        }

        /// <summary>A painter failed: this track goes without (plain white, so what's tinted by its material still has its color), and the
        /// next one that wants the picture has it painted again.</summary>
        static void Failed(string name, Texture2D t, Exception e)
        {
            Debug.LogError("kart picture " + name + " failed");
            Debug.LogException(e);
            if (_kept.TryGetValue(name, out var had) && ReferenceEquals(had, t))
                _kept.Remove(name);
            Dropped?.Invoke();   // (kept materials have it on them)
            if (t == null || !t.isReadable)
                return;
            var white = new Color[t.width * t.height];
            for (int i = 0; i < white.Length; i++)
                white[i] = Color.white;
            t.SetPixels(white);
            t.Apply(t.mipmapCount > 1, true);
        }

        /// <summary>A picture asked for by name alone (null: not painted yet).</summary>
        public static Texture2D? Find(string name) => _kept.TryGetValue(name, out var t) && t != null ? t : null;

        /// <summary>The picture by that name, if it can be shown: filled, not only handed out.</summary>
        public static Texture2D? Dry(string name) => Find(name) is { } t && !t.isReadable ? t : null;

        /// <summary>The usual kind: four bytes a pixel, mipmaps.</summary>
        public static Texture2D Of<T>(string name, int w, int h, Sheet<T> sheet, TextureWrapMode wrap, int aniso) where T : struct
            => Of(name, sheet, () => new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = wrap, anisoLevel = aniso });

        /// <summary>A painter's rows, on as many cores as the tracks may have (<see cref="Crew"/>).</summary>
        public static void Rows(int n, Action<int> row)
        {
            var mine = _stop;
            Crew.Rows(n, row, mine == null ? null : () => mine.Stop);
        }

        /// <summary>A track's build starts: its pictures may come later. (Another one's, given up half way, leaves its wet ones to this.)</summary>
        public static void Begin(object by) => _by = by;

        /// <summary>Fill one picture whose painter is done; false when none is.</summary>
        public static bool Fill()
        {
            for (int i = 0; i < _wet.Count; i++)
                if (_wet[i].Done())
                {
                    var fill = _wet[i].Fill;
                    _wet.RemoveAt(i);
                    fill();
                    return true;
                }
            return false;
        }

        /// <summary>by's build is over: every picture is filled when this returns. (Nothing happens if somebody else is building now.)</summary>
        public static void Finish(object by)
        {
            if (_by != by)
                return;
            _by = null;
            try
            {
                foreach (var (_, fill, _) in _wet)
                    fill();
            }
            finally
            {
                _wet.Clear();
            }
        }

        /// <summary>by goes with its build half done. Nobody waits for the painters: what isn't there yet is forgotten, and painted again when
        /// it's wanted. (If somebody else is building by now, the pictures are theirs too: nothing happens.)</summary>
        public static void Leave(object by)
        {
            if (_by != by)
                return;
            _by = null;
            if (_wet.Count == 0)
                return;
            foreach (var (_, _, forget) in _wet)
                forget();
            _wet.Clear();
            Dropped?.Invoke();
        }

        /// <summary>Materials kept with a picture on them are to be forgotten too.</summary>
        public static event Action? Dropped;

        /// <summary>Kart is left for good: nothing here holds the pictures any more (Unity frees what nobody uses after the next load).</summary>
        public static void Drop()
        {
            if (_kept.Count == 0)
                return;
            _kept.Clear();
            Dropped?.Invoke();
        }
    }
}

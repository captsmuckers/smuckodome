using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Shapes worked out on another thread. The work may read anything of the track that stands still (its data, heights, places) and fill
    /// its own lists; what has to be done with Unity's objects it hands to <see cref="Post"/>, and that is run afterwards, in order, on the
    /// main thread (TrackView.Later.cs). <see cref="RockMesh.Commit"/>, <see cref="WildMesh.Commit"/> and the views' ground sheets post
    /// themselves, and give back null.
    /// </summary>
    public sealed class Away
    {
        [ThreadStatic] static List<Action>? _here;
        /// <summary>This is another thread, at such work.</summary>
        public static bool On => _here != null;

        /// <summary>Has the one it's for left meanwhile? Then the rest of the work is for nobody.</summary>
        public static bool ForNobody => _for is { Left: true };
        [ThreadStatic] static Whose? _for;

        /// <summary>Who the work is for: once they've left, what hasn't begun never does.</summary>
        public sealed class Whose
        {
            volatile bool _left;
            public bool Left => _left;
            public void Leave() => _left = true;
        }

        readonly Whose _whose;
        readonly List<Action> _posts = new List<Action>();
        readonly Action _work;
        Task? _job;
        int _next;

        public Away(Action work, Whose whose)
        {
            _work = work;
            _whose = whose;
        }

        public void Start() => _job ??= Crew.Run(() =>
        {
            if (_whose.Left)
                return;
            _here = _posts;
            _for = _whose;
            try
            {
                _work();
            }
            finally
            {
                _here = null;
                _for = null;
            }
        });

        /// <summary>For the main thread, when this work is done.</summary>
        public static void Post(Action a) => _here!.Add(a);

        public bool Done => _job is { IsCompleted: true };

        bool _told;

        /// <summary>One of its posts, on the main thread; null when there are no more. Waits for the work. If that failed, it says so once, then
        /// gives what had been posted till then.</summary>
        public Action? Next()
        {
            Start();
            if (!_told)
            {
                _told = true;
                _job!.GetAwaiter().GetResult();   // (what went wrong over there comes out here)
            }
            if (_next >= _posts.Count)
                return null;
            var a = _posts[_next];
            _posts[_next++] = null!;
            return a;
        }
    }

    /// <summary>The other cores: threads of the tracks' own for all their painters and shapes, in the order they were asked for. They come after the
    /// game's own threads wherever the system knows of priorities; with cores to spare two are left alone too (its ticks, its messages, what
    /// draws it). They go when there has been nothing to do for a while.</summary>
    public static class Crew
    {
        /// <summary>A small machine: every core works on the track, and the main thread rests rather than draw one more picture of the flag.</summary>
        public static readonly bool Few = Environment.ProcessorCount <= 4;
        public static readonly int Hands = Few ? Math.Max(1, Environment.ProcessorCount) : Environment.ProcessorCount - 2;
        const int IdleMs = 3000;
        static readonly Queue<Task> _jobs = new Queue<Task>();
        static int _threads, _idle;

        public static Task Run(Action work)
        {
            var job = new Task(work);
            lock (_jobs)
            {
                _jobs.Enqueue(job);
                if (_idle >= _jobs.Count || _threads >= Hands)
                    Monitor.Pulse(_jobs);
                else
                {
                    _threads++;
                    new Thread(Work) { IsBackground = true, Name = "kart track", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
                }
            }
            return job;
        }

        static void Work()
        {
            while (true)
            {
                Task job;
                lock (_jobs)
                {
                    while (_jobs.Count == 0)
                    {
                        _idle++;
                        bool called = Monitor.Wait(_jobs, IdleMs);
                        _idle--;
                        if (!called && _jobs.Count == 0)
                        {
                            _threads--;
                            return;
                        }
                    }
                    job = _jobs.Dequeue();
                }
                job.RunSynchronously(TaskScheduler.Default);   // (what it throws stays in it, for whoever asks)
            }
        }

        /// <summary>row(0) .. row(n - 1), shared out among whoever has a hand free; the caller does its part, and at the end waits only for rows
        /// somebody is at already (so it may be called from the crew's own work: nobody waits for a hand). stop: leave the rest.</summary>
        public static void Rows(int n, Action<int> row, Func<bool>? stop = null)
        {
            if (n <= 0)
                return;
            int next = 0, done = 0;
            Exception? bad = null;
            var all = new ManualResetEventSlim();
            void Go()
            {
                int i;
                while ((i = Interlocked.Increment(ref next) - 1) < n)
                {
                    try
                    {
                        if (Volatile.Read(ref bad) == null && !(stop != null && stop()))
                            row(i);
                    }
                    catch (Exception e)
                    {
                        Interlocked.CompareExchange(ref bad, e, null);
                    }
                    if (Interlocked.Increment(ref done) == n)
                        all.Set();
                }
            }
            for (int k = Math.Min(Hands, n) - 1; k > 0; k--)
                Run(Go);
            Go();
            all.Wait();
            if (bad != null)
                throw new AggregateException(bad);
        }

        static int _main;
        /// <summary>This is the game's own thread (said once a build, by whoever builds).</summary>
        public static void ThisIsMain() => _main = Thread.CurrentThread.ManagedThreadId;

        /// <summary>What touches Unity's objects says so: called on another thread, or on one a shape's work has started itself, it shouts
        /// (editor and development builds; a release says nothing, and goes wrong quietly).</summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        public static void MainOnly(string what)
        {
            if (_main != 0 && Thread.CurrentThread.ManagedThreadId != _main)
                UnityEngine.Debug.LogError("kart track: " + what + " on a worker thread; only the main thread may (Away.Post)");
        }
    }
}

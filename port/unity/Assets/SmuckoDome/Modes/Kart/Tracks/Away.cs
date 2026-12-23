using System;
using System.Collections.Generic;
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

        readonly List<Action> _posts = new List<Action>();
        readonly Action _work;
        Task? _job;
        int _next;

        public Away(Action work) => _work = work;

        public void Start() => _job ??= Task.Run(() =>
        {
            _here = _posts;
            try
            {
                _work();
            }
            finally
            {
                _here = null;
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
}

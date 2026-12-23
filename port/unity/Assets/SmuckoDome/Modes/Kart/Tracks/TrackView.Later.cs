using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// A track's looks, built over the frames after it's loaded, a few milliseconds each, so the picture never stops. What a kart can
    /// touch, and every random number the peers share, is made at once in <see cref="Build_"/>, in the same order as ever; a view hands
    /// what is only seen to <see cref="Later(Action)"/>. The pieces are built one after another in the order they were handed over.
    /// Until <see cref="Ready"/> the view's own <see cref="Frame"/> isn't called. Where nothing draws, nothing handed over is built.
    /// </summary>
    public abstract partial class TrackView
    {
        /// <summary>Everything at once, before the load returns (App/KartFilm: its pictures want the whole track).</summary>
        public static bool AtOnce;
        /// <summary>How long a frame may go on building (ms). A piece that takes longer is finished anyway.</summary>
        public const double LaterMs = 10.0;
        /// <summary>The same while the flag hangs over it (KartFlag.cs).</summary>
        public const double LaterCovered = 20.0;

        readonly Queue<Action> _later = new Queue<Action>();
        bool _built, _queueing;
        /// <summary>Everything is built and painted: the track can move.</summary>
        public bool Ready { get; private set; }
        /// <summary>Pieces still to build.</summary>
        public int Left => _later.Count;

        /// <summary>What this view built straight under the mode, in order (karts and props come under it too: they aren't in here).</summary>
        protected readonly List<Transform> Mine = new List<Transform>();
        /// <summary>The start gate's and the pads' places in <see cref="Mine"/>.</summary>
        protected int GateFrom, GateTo;

        /// <summary>All of it so far, this piece's own too.</summary>
        protected IEnumerable<Transform> Scenery()
        {
            foreach (var t in Mine)
                if (t != null)
                    yield return t;
            for (int i = _from; i < Root.childCount; i++)
                yield return Root.GetChild(i);
        }
        int _from;

        /// <summary>Something that's only looked at: built in one of the next frames (never where nothing draws).</summary>
        protected void Later(Action looks)
        {
            if (!Draws)
                return;
            if (_queueing)
                _later.Enqueue(looks);
            else
                looks();   // (a piece of a piece)
        }

        void Own(Action build)
        {
            _from = Root.childCount;
            build();
            for (int i = _from; i < Root.childCount; i++)
                Mine.Add(Root.GetChild(i));
        }

        /// <summary>track.gd:281-285 build: what's solid now, the looks from the next frame on (<see cref="BuildMore"/>).</summary>
        public void Build_()
        {
            Pics.Begin(this);   // (the pictures are painted meanwhile, on other cores)
            _queueing = true;
            try
            {
                Own(BuildScene);
                GateFrom = Mine.Count;
                Own(BuildStart);
                Own(BuildPads);
                GateTo = Mine.Count;
            }
            finally
            {
                _queueing = false;
            }
            _built = true;
            if (AtOnce || !Draws)
                BuildMore(double.PositiveInfinity);
        }

        /// <summary>Every drawn frame until <see cref="Ready"/>: the next pieces, then the pictures as they get dry.</summary>
        public void BuildMore(double ms = LaterMs)
        {
            if (Ready || !_built)
                return;
            long t0 = Stopwatch.GetTimestamp();
            bool Time() => (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency < ms;
            while (_later.Count > 0 && Time())
                Own(_later.Dequeue());
            if (double.IsPositiveInfinity(ms))
                Pics.Finish(this);
            while (Pics.Wet > 0 && Time() && Pics.Fill()) { }
            if (_later.Count > 0 || Pics.Wet > 0)
                return;
            Pics.Finish(this);
            Ready = true;
        }

        /// <summary>The mode is going, perhaps with half the track unbuilt.</summary>
        public void Leave()
        {
            _later.Clear();
            Pics.Finish(this);   // (not if another track has begun its own: that one fills what's left)
            Gone();
        }
    }
}

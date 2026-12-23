using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// A track's looks, built over the frames after it's loaded, a few milliseconds each, so the picture never stops. What a kart can
    /// touch, and every random number the peers share, is made at once in <see cref="Build_"/>, in the same order as ever; a view hands
    /// what is only seen to <see cref="Later"/>. The pieces are built one after another in the order they were handed over; the sums
    /// behind the big shapes are done meanwhile on other cores (<see cref="Elsewhere"/>), and what comes of them is put up as it's ready.
    /// Until <see cref="Ready"/> the view's own <see cref="Frame"/> isn't called. Where nothing draws, nothing handed over is built.
    /// A piece, shape or picture that fails is told to the log and left out: the rest is built, the flag opens, the race goes on.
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
        readonly Queue<Away> _away = new Queue<Away>();
        readonly List<Action> _parts = new List<Action>();
        bool _built, _queueing, _piece;
        /// <summary>Everything is built and painted: the track can move.</summary>
        public bool Ready { get; private set; }
        /// <summary>Lilith's model, for the ones who'll meet her: a sixth of a second and more in one piece, so it's read off this thread, once
        /// everything else is built (any other load would have to wait for it), and kept from the moment it's there.</summary>
        static ResourceRequest? _her;
        static bool HerIsHere
        {
            get
            {
                if (_her == null)
                {
                    string model = SmuckoDome.Game.Entities.Lilith.Model;
                    _her = Resources.LoadAsync<GameObject>(SmuckoDome.Game.World.Models.ResourceDir + model);
                    _her.completed += _ => SmuckoDome.Game.World.Models.Load(model);
                }
                return _her.isDone;
            }
        }

        /// <summary>And Lilith's model has been read: nothing big is left to come (the weapons are made now, the flag may go).</summary>
        public bool Settled => Ready && (AtOnce || !Draws || HerIsHere);
        /// <summary>Pieces still to build.</summary>
        public int Left => _later.Count + _away.Count;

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

        /// <summary>Are looks built at all? (Where something draws; a test's own view says yes without a screen.)</summary>
        protected virtual bool Shown => Draws;

        /// <summary>Something that's only looked at: built in one of the next frames (never where nothing draws). Handed over by a piece
        /// being built, it's a part of that piece: the next thing to be built.</summary>
        protected void Later(Action looks)
        {
            if (!Shown)
                return;
            if (_piece)
                _parts.Add(looks);
            else if (_queueing)
                _later.Enqueue(looks);
            else
                looks();
        }

        /// <summary>A piece that waits till all that was sent elsewhere before it is back: it changes something they may be reading (what
        /// stands where), or needs what they made.</summary>
        protected void AfterAll(Action looks)
        {
            if (Shown)
                _waits[looks] = () => _away.Count == 0;
            Later(looks);
        }
        readonly Dictionary<Action, Func<bool>> _waits = new Dictionary<Action, Func<bool>>();

        /// <summary>A piece with Lilith in it: it waits till her model has been read (off this thread).</summary>
        protected void WithHer(Action looks)
        {
            if (Draws && !AtOnce)
                _waits[looks] = () => _away.Count == 0 && HerIsHere;
            Later(looks);
        }

        /// <summary>Shapes that are only looked at, worked out on another thread (<see cref="Away"/>) while the building goes on: the work
        /// may set nothing another piece reads.</summary>
        protected void Elsewhere(Action shapes)
        {
            if (Away.On)
                shapes();   // (already there)
            else if (_queueing && !_piece)
                Later(() => Elsewhere(shapes));
            else if (Shown)
            {
                _away.Enqueue(new Away(shapes, _whose));
                Send();
            }
        }

        readonly Away.Whose _whose = new Away.Whose();

        /// <summary>How many of the shapes elsewhere may be under way or waiting to be fetched: what they hold in memory in between.</summary>
        static readonly int Abroad = Math.Min(Crew.Hands, 10);

        void Send()
        {
            int n = 0;
            foreach (var a in _away)
            {
                if (n++ >= Abroad)
                    break;
                a.Start();
            }
        }

        /// <summary>The next piece, its parts after it and before all others.</summary>
        void Next()
        {
            var a = _later.Dequeue();
            _piece = true;
            try
            {
                Own(a);
            }
            catch (Exception e)
            {
                Failed(e);   // (the parts it had handed over still come)
            }
            finally
            {
                _piece = false;
            }
            if (_parts.Count == 0)
                return;
            var rest = _later.ToArray();
            _later.Clear();
            foreach (var p in _parts)
                _later.Enqueue(p);
            foreach (var p in rest)
                _later.Enqueue(p);
            _parts.Clear();
        }

        /// <summary>One thing that came of the shapes worked out elsewhere (in their order); false when the next isn't done yet.</summary>
        bool Fetch(bool wait)
        {
            while (_away.Count > 0 && (wait || _away.Peek().Done))
            {
                var a = _away.Peek();
                try
                {
                    if (a.Next() is { } put)
                    {
                        Own(put);
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Failed(e);
                    return true;   // (that one put is lost, or it was the work itself: Next goes on with what it had posted)
                }
                _away.Dequeue();
                Send();
            }
            return false;
        }

        void Own(Action build)
        {
            _from = Root.childCount;
            try
            {
                build();
            }
            finally
            {
                for (int i = _from; i < Root.childCount; i++)
                    Mine.Add(Root.GetChild(i));
            }
        }

        /// <summary>track.gd:281-285 build: what's solid now, the looks from the next frame on (<see cref="BuildMore"/>).</summary>
        public void Build_()
        {
            Crew.ThisIsMain();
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
            if (AtOnce || !Shown)
                BuildMore(double.PositiveInfinity);
        }

        /// <summary>Every drawn frame until <see cref="Ready"/>: the next pieces, then the pictures as they get dry.</summary>
        public void BuildMore(double ms = LaterMs)
        {
            if (Ready || !_built || _whose.Left)
                return;
            try
            {
                More(ms);
            }
            catch (Exception e)
            {
                // (every piece has its own net: this is for what nobody thought of. Not for ever: the track is as it is, then)
                Failed(e);
                if (++_faults < 5)
                    return;
                _later.Clear();
                _away.Clear();
                Pics.Finish(this);
                Ready = true;
            }
        }
        int _faults;

        void Failed(Exception e)
        {
            UnityEngine.Debug.LogError("kart track " + T?.Id + ": a piece of its looks failed and is left out");
            UnityEngine.Debug.LogException(e);
        }

        /// <summary><see cref="Frame"/> with a net: a track with a piece missing may trip over it every frame, and the karts, the weapons and
        /// the signs come after it. Told once.</summary>
        public void Move(double t, double dt)
        {
            if (_gone)
                return;
            try
            {
                Frame(t, dt);
            }
            catch (Exception e)
            {
                if (!_tripped)
                    Failed(e);
                _tripped = true;
            }
        }
        bool _tripped;

        void More(double ms)
        {
            long t0 = Stopwatch.GetTimestamp();
            bool Time() => (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency < ms;
            bool all = double.IsPositiveInfinity(ms);
            // (a small machine, under the flag: rather than draw it once more, rest till the workers have something)
            bool rest = Crew.Few && ms >= LaterCovered && !all;
            while (Time())
            {
                bool put = Fetch(false), hold = _later.Count > 0 && _waits.TryGetValue(_later.Peek(), out var till) && !till();
                if (hold && all)
                    put = Fetch(true);
                else if (_later.Count > 0 && !hold)
                    Next();
                else if (!put && !(Pics.Wet > 0 && Pics.Fill()))
                {
                    if (!rest || _away.Count == 0 && Pics.Wet == 0)
                        break;
                    System.Threading.Thread.Sleep(1);
                }
            }
            while (all && Fetch(true)) { }
            if (all)
                Pics.Finish(this);
            while (Pics.Wet > 0 && Time() && Pics.Fill()) { }
            if (_later.Count > 0 || _away.Count > 0 || Pics.Wet > 0)
                return;
            Pics.Finish(this);
            Grove.Clear();
            Ready = true;
        }

        /// <summary><see cref="Gone"/>, once: when the next track's look comes (that's before this mode has gone, in a cup), or with the mode.
        /// It doesn't move after that, or it would take the next one's light for its own.</summary>
        public void GoOnce()
        {
            if (_gone)
                return;
            _gone = true;
            Gone();
        }
        bool _gone;

        /// <summary>The mode is going, perhaps with half the track unbuilt: nothing is waited for.</summary>
        public void Leave()
        {
            if (_whose.Left)
                return;
            _whose.Leave();   // (the shapes still being worked out are for nobody now)
            try
            {
                _later.Clear();
                _away.Clear();
                Pics.Leave(this);
                Grove.Clear();
            }
            finally
            {
                GoOnce();
            }
        }
    }
}

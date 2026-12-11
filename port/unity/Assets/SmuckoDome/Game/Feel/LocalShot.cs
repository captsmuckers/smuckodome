using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.Feel
{
    /// <summary>
    /// S-SHOOT (card P4-S-SHOOT-01): scripts/feel/local_shot.gd. Client: the effects of MY OWN shots, played on the frame
    /// of the press (game_feel_guide.md tier 1), kept on a short leash so a shot the server refuses can be cut short:
    /// its sound stops and its tracer / flash objects go. The server never sends the shooter its own echo (the modes
    /// skip that peer), so nothing plays twice.
    /// Every effect belongs to a shot (<see cref="Begin"/> returns its number); <see cref="Refuse"/> compares the
    /// server's count of shots it fired for me with mine, leaving out the shots still on their way to it, and cuts the
    /// newest ones the server never fired. Sounds go to <see cref="SoundSink"/> (null until S-AUD: counted only) and
    /// count in <see cref="Tally"/> (the labs' Audio.tally).
    /// </summary>
    public sealed class LocalShot
    {
        public readonly Dictionary<string, int> Stats = new Dictionary<string, int> { ["shots"] = 0, ["cut"] = 0, ["cut_shots"] = 0, ["sounds"] = 0, ["nodes"] = 0 };
        /// <summary>(labs) [usec, what], newest last, capped at 64.</summary>
        public readonly List<(long Us, string What)> Log = new List<(long, string)>();
        /// <summary>Shots I've played (comparable with the server's count).</summary>
        public int N;
        /// <summary>(labs) event -> times played (Audio.tally).</summary>
        public readonly Dictionary<string, int> Tally = new Dictionary<string, int>();
        /// <summary>Plays a flat sound (event, volume, pitch) and returns a handle to stop it, or null. Null sink: none.</summary>
        public Func<string, double, double, Action?>? SoundSink;
        /// <summary>The clock in microseconds (Time.get_ticks_usec).</summary>
        public Func<long> Usec = () => (long)(Time.realtimeSinceStartupAsDouble * 1e6);

        readonly List<(int N, long Us)> _shots = new List<(int, long)>();
        readonly List<(Action? Stop, int Shot)> _sounds = new List<(Action?, int)>();
        sealed class Fx { public GameObject? Go; public int Shot; public long End; }
        readonly List<Fx> _fx = new List<Fx>();
        int _cur;

        void Mark(string what)
        {
            Log.Add((Usec(), what));
            if (Log.Count > 64)
                Log.RemoveAt(0);
        }

        /// <summary>A new shot of mine: the effects that follow belong to it.</summary>
        public int Begin()
        {
            N += 1;
            _cur = N;
            Stats["shots"] += 1;
            _shots.Add((N, Usec()));
            if (_shots.Count > 32)
                _shots.RemoveAt(0);
            Mark("shot");
            return N;
        }

        /// <summary>Effects that aren't a shot (a dry click, a reload) from here on.</summary>
        public void End() => _cur = 0;

        /// <summary>A sound of mine, flat (the gun is at my shoulder), stoppable while it belongs to a shot.</summary>
        public void Sound(string ev, double vol = 1.0, double pitch = 1.0)
        {
            Tally[ev] = (Tally.TryGetValue(ev, out int c) ? c : 0) + 1;
            Stats["sounds"] += 1;
            Mark("sound:" + ev);
            _fx.Add(new Fx { Go = null, Shot = _cur, End = Usec() + 450000 });
            Trim();
            var stop = SoundSink != null ? SoundSink(ev, vol, pitch) : Audio.AudioSystem.UiStop(ev, vol, pitch);   // (S-AUD: the shared player)
            _sounds.Add((stop, _cur));
            if (_sounds.Count > 6)
                _sounds.RemoveAt(0);
        }

        /// <summary>A tracer / flash object of the current shot (destroyed after `life` s, or early by a cut).</summary>
        public void Track(GameObject? go, string what = "fx", double life = 0.25)
        {
            Stats["nodes"] += 1;
            Mark(what);
            _fx.Add(new Fx { Go = go, Shot = _cur, End = Usec() + (long)(life * 1e6) });
            Trim();
        }

        void Trim()
        {
            if (_fx.Count > 48)
                _fx.RemoveAt(0);
        }

        /// <summary>Destroy tracked objects whose time is up (call once a frame).</summary>
        public void Tick()
        {
            long now = Usec();
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var e = _fx[i];
                if (e.Go != null && e.End <= now)
                {
                    UnityEngine.Object.Destroy(e.Go);
                    e.Go = null;
                }
            }
        }

        /// <summary>The server refused a pull and has fired `serverN` shots for me in all. Shots of mine from the last
        /// `inFlight` seconds hadn't reached it when it said so; of the older ones, any past its count never happened:
        /// cut them. Returns how many shots were cut.</summary>
        public int Refuse(int serverN, double inFlight) => RefuseAt(serverN, Usec() - (long)(inFlight * 1e6));

        /// <summary>The same with the cut-off as a clock (usec): shots after it are still on their way.</summary>
        public int RefuseAt(int serverN, long lim)
        {
            var cut = new HashSet<int>();
            var keep = new List<(int N, long Us)>();
            var newer = new List<(int N, long Us)>();
            foreach (var sh in _shots)
            {
                if (sh.Us > lim)
                    newer.Add(sh);
                else if (sh.N > serverN)
                    cut.Add(sh.N);
                else
                    keep.Add(sh);
            }
            if (cut.Count > 0)
            {
                Cut(cut);
                Stats["cut_shots"] += cut.Count;
            }
            // in step again: the shots still on their way are numbered on from the server's count
            var remap = new Dictionary<int, int>();
            for (int i = 0; i < newer.Count; i++)
            {
                int nid = serverN + i + 1;
                remap[newer[i].N] = nid;
                keep.Add((nid, newer[i].Us));
            }
            if (remap.Count > 0)
            {
                for (int i = 0; i < _sounds.Count; i++)
                    if (remap.TryGetValue(_sounds[i].Shot, out int v))
                        _sounds[i] = (_sounds[i].Stop, v);
                foreach (var e in _fx)
                    if (remap.TryGetValue(e.Shot, out int v))
                        e.Shot = v;
            }
            _shots.Clear();
            _shots.AddRange(keep);
            N = serverN + newer.Count;
            Stats["cut"] += 1;
            Mark("refuse:" + cut.Count);
            return cut.Count;
        }

        void Cut(HashSet<int> ids)
        {
            for (int i = 0; i < _sounds.Count; i++)
                if (ids.Contains(_sounds[i].Shot))
                {
                    _sounds[i].Stop?.Invoke();
                    _sounds[i] = (null, 0);
                }
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                if (!ids.Contains(_fx[i].Shot))
                    continue;
                if (_fx[i].Go != null)
                    UnityEngine.Object.Destroy(_fx[i].Go);
                _fx.RemoveAt(i);
            }
        }

        /// <summary>Effects of mine still playing (labs: after a refusal its shot's must be gone). shot 0 = all.</summary>
        public int Alive(int shot = 0)
        {
            long now = Usec();
            int c = 0;
            foreach (var e in _fx)
                if ((shot == 0 || e.Shot == shot) && e.End > now)
                    c++;
            return c;
        }
    }
}

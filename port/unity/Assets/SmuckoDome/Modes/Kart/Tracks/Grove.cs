using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Thousands of copies of a few <see cref="WildMesh"/>es (a wood, a far forest), one mesh for each square of ground. Each copy is only
    /// noted down; a square's mesh is then counted, and written in one go into arrays that are used again for the next one: a jungle is
    /// some four million corners, and growing lists of them kept the garbage collector stopping the game.
    /// </summary>
    public sealed class Grove
    {
        sealed class Square
        {
            public WildMesh? First;
            public readonly List<(WildMesh Of, Matrix4x4 M)> Put = new List<(WildMesh, Matrix4x4)>();
        }

        readonly double _cell;
        readonly Dictionary<(int, int), Square> _at = new Dictionary<(int, int), Square>();

        /// <summary>cell: a square's side (m).</summary>
        public Grove(double cell) => _cell = cell;

        Square At(Vec2 p)
        {
            var k = ((int)Math.Floor(p.X / _cell), (int)Math.Floor(p.Y / _cell));
            return _at.TryGetValue(k, out var s) ? s : _at[k] = new Square();
        }

        /// <summary>A mesh of its own at the head of p's square, to be drawn into.</summary>
        public WildMesh First(Vec2 p) => At(p).First ??= new WildMesh();

        /// <summary>A copy of `of`, placed by m, in p's square.</summary>
        public void Add(Vec2 p, WildMesh of, Matrix4x4 m) => At(p).Put.Add((of, m));

        /// <summary>Every square's mesh under root, in the order they were begun, each worked out by `elsewhere` (TrackView.Elsewhere).
        /// Called where the grove was planted, on another thread or on the main one.</summary>
        public void Commit(Action<Action> elsewhere, Transform root, string name, Func<Material> mat, bool shadow)
        {
            void All()
            {
                foreach (var s in _at.Values)
                    elsewhere(() => One(s, root, name, mat, shadow));
            }
            if (Away.On)
                Away.Post(All);   // (a square each, on as many cores as there are)
            else
                All();
        }

        static void One(Square s, Transform root, string name, Func<Material> mat, bool shadow)
        {
            if (Away.ForNobody)
                return;
            var (nv, nt) = WildMesh.Count(s.First, s.Put);
            if (nt == 0 || Away.ForNobody)
                return;
            Vector3[] v = Arrays<Vector3>.Rent(nv), n = Arrays<Vector3>.Rent(nv);
            var uv = Arrays<Vector2>.Rent(nv);
            var t = Arrays<int>.Rent(nt);
            WildMesh.Write(s.First, s.Put, v, n, uv, t);
            Away.Post(() =>
            {
                var m = new Mesh { name = name, indexFormat = nv > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v, 0, nv);
                m.SetNormals(n, 0, nv);
                m.SetUVs(0, uv, 0, nv);
                m.SetTriangles(t, 0, nt, 0);
                m.RecalculateBounds();
                Arrays<Vector3>.Back(v);
                Arrays<Vector3>.Back(n);
                Arrays<Vector2>.Back(uv);
                Arrays<int>.Back(t);
                RockMesh.Put(root, name, m, mat(), shadow);
            });
        }

        /// <summary>The arrays in between are let go (a track is ready).</summary>
        public static void Clear()
        {
            Arrays<Vector3>.Clear();
            Arrays<Vector2>.Clear();
            Arrays<int>.Clear();
        }

        /// <summary>Arrays to write in, used again and again; from any thread.</summary>
        static class Arrays<T>
        {
            static readonly List<T[]> _free = new List<T[]>();

            public static T[] Rent(int n)
            {
                lock (_free)
                {
                    int best = -1;
                    for (int i = 0; i < _free.Count; i++)
                        if (_free[i].Length >= n && (best < 0 || _free[i].Length < _free[best].Length))
                            best = i;
                    if (best >= 0)
                    {
                        var a = _free[best];
                        _free.RemoveAt(best);
                        return a;
                    }
                }
                return new T[Mathf.NextPowerOfTwo(Math.Max(n, 1024))];
            }

            public static void Back(T[] a)
            {
                lock (_free)
                    _free.Add(a);
            }

            public static void Clear()
            {
                lock (_free)
                    _free.Clear();
            }
        }
    }
}

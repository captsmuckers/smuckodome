using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// People drawn between ticks (2026-12-22; the karts had it first, EntityBase.Between): at 120 frames a second somebody walking was drawn twice in
    /// one place and then jumped. What hangs on the body (the character, what it wears) is put where it's drawn this frame, right after
    /// the frame's ticks and before anybody poses it or looks where it is, and put back before the next. The body itself never moves: hits,
    /// hands and prediction don't know of it. Loose things (<see cref="PropBody"/>), vehicles and moving platforms are drawn the same way, held or not: a rolling ball stood still every other
    /// picture at 120 a second. What of them was moved for the picture is back in its place before a tick looks (<see cref="BeforeTick"/>).
    /// Whoever sits in one is drawn in its seat (VehicleBody.SeatRiders). Not somebody holding on to something that isn't: <see cref="EntityBase.DrawnStill"/>.
    /// </summary>
    [DefaultExecutionOrder(-4900)]
    public sealed class WalkDraw : MonoBehaviour
    {
        /// <summary>(tests) off: drawn at the last tick's pose, as it was.</summary>
        public static bool On = true;
        EntityBase _b = null!;
        /// <summary>Loose things whose picture isn't where the body is just now.</summary>
        static readonly List<WalkDraw> Out = new List<WalkDraw>();
        readonly List<(Transform T, Vector3 P, Quaternion Q, Vector3 P1, Quaternion Q1)> _moved = new List<(Transform, Vector3, Quaternion, Vector3, Quaternion)>();

        public static void For(EntityBase b)
        {
            if (!On || !Application.isPlaying || b.Between)
                return;
            b.Between = true;
            b.gameObject.AddComponent<WalkDraw>()._b = b;
            b.Walks = true;
        }

        /// <summary>Somebody else draws this one between ticks (a race's kart: its look).</summary>
        public static void Leave(EntityBase b)
        {
            if (b.GetComponent<WalkDraw>() is WalkDraw w && w != null)
            {
                w.Undo();
                w._b = null!;
                b.Walks = false;
                w.enabled = false;
                Destroy(w);
            }
        }

        void Update() => Draw();

        /// <summary>GameSession, before each tick: the loose things' pictures are where their bodies are again, so a tick sees what it always saw.</summary>
        internal static void BeforeTick()
        {
            foreach (var w in Out)
                if (w != null)
                    w.Undo();
            Out.Clear();
        }

        void Undo()
        {
            foreach (var (t, p, q, p1, q1) in _moved)
            {
                if (t == null || t.parent != transform)
                    continue;
                // (only what nobody has set since: the mirror turns the character, a seat lowers it)
                if (t.localPosition == p1) t.localPosition = p;
                if (t.localRotation == q1) t.localRotation = q;
            }
            _moved.Clear();
        }

        /// <summary>One drawn frame (public for the tests).</summary>
        public void Draw()
        {
            Undo();
            if (_b != null && !(_b is PlayerBody) && _b.AtRest)
                return;   // (lies still: drawn exactly where it is, and nothing to work out)
            if (_b is PlayerBody p && p.Valid && p.HeldNow is PropBody held && held.Valid)
                For(held);
            if (_b == null || !_b.Valid)
                return;
            if (_b.DrawnOn != null && _b.DrawnOn.Valid ? !_b.DrawnOn.Walks : _b.DrawnStill)
                return;   // (a race's driver: their kart's look puts them in the seat)
            var at = _b.DrawnPose;
            var back = Quaternion.Inverse(transform.rotation);
            var dp = back * (at.position - transform.position);
            var dq = back * at.rotation;
            if (dp.sqrMagnitude < 1e-10f && Quaternion.Angle(dq, Quaternion.identity) < 0.01f)
                return;
            for (int i = 0; i < transform.childCount; i++)
            {
                var t = transform.GetChild(i);
                if (t.GetComponentInChildren<Collider>(true) != null)
                    continue;   // (part of the body, not of the picture)
                var (lp, lq) = (t.localPosition, t.localRotation);
                t.SetLocalPositionAndRotation(dp + dq * lp, dq * lq);
                _moved.Add((t, lp, lq, t.localPosition, t.localRotation));
            }
            if (!(_b is PlayerBody) && _moved.Count > 0)
                Out.Add(this);
        }
    }
}

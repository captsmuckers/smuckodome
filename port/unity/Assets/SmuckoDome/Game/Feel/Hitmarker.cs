using System;
using System.Collections.Generic;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Feel
{
    /// <summary>
    /// S-SHOOT (card P4-S-SHOOT-01): scripts/feel/hitmarker.gd's logic. Client: the symbols at the crosshair (no text,
    /// ever): a predicted marker from the client's own ray on the frame of the shot, confirmed or cancelled by the
    /// server; distinct marks + sounds for a hit, a headshot, a kill and a headshot kill; hurt arcs. A mode makes one,
    /// feeds it, and supplies the sounds (<see cref="SoundCb"/>, kind 0 = the predicted tick). Headless-safe: the labs
    /// read <see cref="Stats"/>; <see cref="Draw"/> (placeholder: IMGUI lines) is called from a mode's OnGUI.
    /// </summary>
    public sealed class Hitmarker
    {
        public const int Pred = 0, Hit = 1, Kill = 2, HeadKill = 3, Head = 4;
        public Action<int>? SoundCb;
        public double ConfirmWindow = 0.35;
        public const double Margin = 0.08;
        public const double LateOk = 0.6;
        public bool TicksOn;
        public double SpreadPx;
        public bool Dim;
        public readonly Dictionary<string, int> Stats = new Dictionary<string, int>
        {
            ["pred"] = 0, ["confirmed"] = 0, ["cancelled"] = 0, ["server"] = 0, ["hurt"] = 0, ["upgraded"] = 0, ["late"] = 0,
        };
        public int LastCancelMs = -1;
        readonly List<(double T, double Deadline)> _pending = new List<(double, double)>();
        readonly List<double> _gaveUp = new List<double>();
        (double T, int Kind, string State)? _mk;
        readonly List<(Vec3 From, double T)> _arcs = new List<(Vec3, double)>();
        double _pulse = -10.0;
        World.CalmLamp _mark;
        float _markA;
        int _markKind;
        static int Rank(int kind) => kind == HeadKill ? 3 : kind == Kill ? 2 : kind == Head ? 1 : 0;
        public Func<double> Now = () => Time.realtimeSinceStartupAsDouble;

        /// <summary>hitmarker.gd window_for(rtt): the round trip plus MARGIN and one server tick.</summary>
        public static double WindowFor(double rtt) => Math.Max(0.0, rtt) + Margin + 1.0 / 60.0;

        /// <summary>The client's own ray hit something it may damage: show a marker now (dim until confirmed), tick.</summary>
        public void Predict(double window = -1.0)
        {
            double t = Now();
            _pending.Add((t, t + (window >= 0.0 ? window : ConfirmWindow)));
            _mk = (t, Hit, "pred");
            Stats["pred"] += 1;
            SoundCb?.Invoke(Pred);
        }

        /// <summary>The server says a shot of mine hit (Hit / Kill / HeadKill / Head).</summary>
        public void Confirm(int kind)
        {
            double t = Now();
            Expire(t);
            Stats["server"] += 1;
            bool had = _pending.Count > 0;
            if (had)
            {
                _pending.RemoveAt(0);
                Stats["confirmed"] += 1;
            }
            else
            {
                while (_gaveUp.Count > 0 && t - _gaveUp[0] > LateOk)
                    _gaveUp.RemoveAt(0);
                if (_gaveUp.Count > 0)
                {
                    _gaveUp.RemoveAt(0);
                    Stats["late"] += 1;
                    had = true;
                }
            }
            _mk = (t, kind, "ok");
            if (had)
            {
                if (kind != Hit)
                {
                    Stats["upgraded"] += 1;
                    SoundCb?.Invoke(kind);
                }
                return;
            }
            SoundCb?.Invoke(kind);
        }

        /// <summary>The server refused the shot: drop any waiting prediction now.</summary>
        public void CancelPending()
        {
            if (_pending.Count == 0)
                return;
            Stats["cancelled"] += _pending.Count;
            LastCancelMs = (int)((Now() - _pending[_pending.Count - 1].T) * 1000.0);
            _pending.Clear();
            if (_mk != null && _mk.Value.State == "pred")
                _mk = null;
        }

        public void Hurt(Vec3 from)
        {
            _arcs.Add((from, Now()));
            if (_arcs.Count > 6)
                _arcs.RemoveAt(0);
            Stats["hurt"] += 1;
        }

        public void Pulse() => _pulse = Now();
        public int Pending() => _pending.Count;
        public string Showing() => _mk == null ? "" : _mk.Value.State;

        /// <summary>Call every frame (hitmarker.gd _process): predictions past their window are given up.</summary>
        public void Tick() => Expire(Now());

        void Expire(double t)
        {
            while (_pending.Count > 0 && t > _pending[0].Deadline)
            {
                var p = _pending[0];
                _pending.RemoveAt(0);
                Stats["cancelled"] += 1;
                LastCancelMs = (int)((t - p.T) * 1000.0);
                _gaveUp.Add(t);
                if (_gaveUp.Count > 8)
                    _gaveUp.RemoveAt(0);
                if (_pending.Count == 0 && _mk != null && _mk.Value.State == "pred")
                    _mk = null;
            }
        }

        /// <summary>Placeholder look (IMGUI, from a mode's OnGUI): the four spread ticks and the marker's X.</summary>
        public void Draw()
        {
            if (Application.isBatchMode)
                return;
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            double now = Now();
            bool calm = Flashing.Reduced;
            if (TicksOn)
            {
                float g = (float)Math.Max(4.0, SpreadPx) + (!calm && now - _pulse < 0.08 ? 3f : 0f);
                var col = Dim ? new Color(1, 1, 1, 0.35f) : new Color(1, 1, 1, 0.85f);
                Rect(cx - 1, cy - g - 7, 2, 7, col);
                Rect(cx - 1, cy + g, 2, 7, col);
                Rect(cx - g - 7, cy - 1, 7, 2, col);
                Rect(cx + g, cy - 1, 7, 2, col);
            }
            // (Reduce flashing: hits in a row are one steady mark: it comes up in a moment, stays, and fades; while it's up its kind only rises,
            // so the colour doesn't hop from shot to shot)
            bool on = _mk != null && now - _mk.Value.T < 0.28;
            if (Event.current.type == EventType.Repaint)
                _markA = _mark.Step(on, Time.unscaledDeltaTime);
            if (_mark.V <= 0f)
                _markKind = Hit;
            if (on)
                _markKind = Rank(_mk!.Value.Kind) > Rank(_markKind) ? _mk.Value.Kind : _markKind;
            if (calm ? _markA > 0f : on)
            {
                int kind = calm ? _markKind : _mk!.Value.Kind;
                var c = kind == Head || kind == HeadKill ? new Color(1f, 0.8f, 0.2f) : kind == Kill ? new Color(1f, 0.25f, 0.2f) : Color.white;
                c.a = calm ? 0.8f * _markA : _mk!.Value.State == "pred" ? 0.45f : 1f;
                float s = kind == Kill || kind == HeadKill ? 10f : 7f;
                for (int i = 2; i < s; i++)
                {
                    Rect(cx - i - 1, cy - i - 1, 2, 2, c);
                    Rect(cx + i - 1, cy - i - 1, 2, 2, c);
                    Rect(cx - i - 1, cy + i - 1, 2, 2, c);
                    Rect(cx + i - 1, cy + i - 1, 2, 2, c);
                }
            }
        }

        static void Rect(float x, float y, float w, float h, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}

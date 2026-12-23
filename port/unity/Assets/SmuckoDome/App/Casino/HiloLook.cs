using System.Collections.Generic;
using UnityEngine;
using V2 = UnityEngine.Vector2;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// HI-LO's looks (2026-12-23): a little velvet stage behind the glass with one big card on a brass easel. A new card slides down out of
    /// the slot above, face down, while the last one drops into the row at the bottom; then it turns over, all the way round, in the open.
    /// The times are the table's own (<see cref="Card.Slide"/>, <see cref="Card.FlipTime"/>): the word "RIGHT" and the bust come as the face
    /// does. Machine-local Unity space (+X to the player, +Z to their right).
    /// </summary>
    internal sealed class HiloLook
    {
        /// <summary>The card's place, its height, how deep the stage is cut into the cabinet (its face is at x 0.41).</summary>
        static readonly Vector3 Spot = new Vector3(0.20f, 1.60f, 0f);
        const float H = 0.62f, HistH = 0.155f;
        public const float StageY0 = 1.235f, StageY1 = 1.985f, StageW = 0.52f, StageX = -0.10f;
        const float Slide = Card.Slide, Turn = Card.FlipTime;

        readonly CardLook.One _big, _old;
        readonly CardLook.One[] _hist = new CardLook.One[6];
        readonly List<int> _shown = new List<int>();
        int _deals = -1, _card = -1;
        float _t = -1f, _clock;

        /// <summary>Cards stand facing the player: the card's own +Z along the machine's +X.</summary>
        static readonly Quaternion Front = Quaternion.LookRotation(Vector3.right, Vector3.up);

        public HiloLook(Transform m)
        {
            Stage(m);
            _old = new CardLook.One(m, "hilo card leaving", H) { On = false };
            _big = new CardLook.One(m, "hilo card", H);
            _big.T.localPosition = Spot;
            _big.T.localRotation = Front * Quaternion.Euler(0, 180f, 0);
            for (int i = 0; i < _hist.Length; i++)
            {
                _hist[i] = new CardLook.One(m, "hilo history " + i, HistH) { On = false };
                _hist[i].T.localPosition = HistAt(i);
                _hist[i].T.localRotation = HistRot;
            }
        }

        static readonly Quaternion HistRot = Quaternion.AngleAxis(12f, Vector3.forward) * Front;
        /// <summary>The row under the stage, newest on the right (as hilo.gd's: 0.22 m apart).</summary>
        static Vector3 HistAt(int i) => new Vector3(0.452f, 1.125f, 0.55f - i * 0.22f);

        static void Stage(Transform m)
        {
            var p = new WingPile();
            float w = StageW * 0.5f, x0 = StageX, x1 = 0.40f, y0 = StageY0, y1 = StageY1;
            // velvet: a curved back in folds, floor, ceiling
            var velvet = new Color(0.030f, 0.105f, 0.075f);
            const int N = 60;
            for (int i = 0; i < N; i++)
            {
                float Z(int k) => Mathf.Lerp(-w, w, (float)k / N);
                float X(int k) => x0 + 0.018f * Mathf.Sin(k * 1.05f) + 0.012f * Mathf.Sin(k * 0.41f);
                float s = Mathf.Cos(i * 1.05f);
                var n = new Vector3(1f, 0, -0.8f * s).normalized;
                float k = 0.75f + 0.45f * Mathf.Sin(i * 1.05f);
                p.Quad(WingMats.Paint, new Vector3(X(i), y0, Z(i)), new Vector3(X(i + 1), y0, Z(i + 1)), new Vector3(X(i + 1), y1, Z(i + 1)), new Vector3(X(i), y1, Z(i)), n, velvet * k, velvet * (k * 1.5f));
            }
            p.Quad(WingMats.Wood, new Vector3(x0, y0, -w), new Vector3(x0, y0, w), new Vector3(x1, y0, w), new Vector3(x1, y0, -w), Vector3.up, Color.white);
            p.Quad(WingMats.Dark, new Vector3(x0, y1, -w), new Vector3(x0, y1, w), new Vector3(x1, y1, w), new Vector3(x1, y1, -w), Vector3.down, Color.white);
            foreach (float s in new[] { -1f, 1f })
                p.Quad(WingMats.Wood, new Vector3(x0, y0, s * w), new Vector3(x1, y0, s * w), new Vector3(x1, y1, s * w), new Vector3(x0, y1, s * w), new Vector3(0, 0, -s), Color.white);
            // the easel: two brass feet and a ledge
            float ly = Spot.y - H * 0.5f - 0.004f;
            p.Lathe(WingMats.Brass, new[] { new V2(0, 0), new V2(0.11f, 0), new V2(0.115f, 0.008f), new V2(0.10f, 0.018f), new V2(0.03f, 0.024f), new V2(0.018f, 0.04f), new V2(0.018f, ly - y0), new V2(0, ly - y0) }, new Vector3(Spot.x - 0.02f, y0, 0), Color.white, null, 28);
            p.Box(WingMats.Brass, new Vector3(0.05f, 0.012f, 0.30f), new Vector3(Spot.x, ly - 0.004f, 0), Color.white, null, 0.004f);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Ball(WingMats.Brass, 0.012f, new Vector3(Spot.x + 0.02f, ly + 0.006f, s * 0.145f), Color.white, null, 10);
                // footlights in the front corners
                p.Lathe(WingMats.Brass, new[] { new V2(0.022f, 0), new V2(0.028f, 0.018f), new V2(0.024f, 0.02f) }, new Vector3(0.36f, y0, s * 0.2f), Color.white, null, 12);
                p.Ball(WingMats.Lum, 0.016f, new Vector3(0.36f, y0 + 0.018f, s * 0.2f), new Color(1.5f, 1.0f, 0.5f), null, 10);
            }
            // light on the velvet and the floor, from the lamps
            foreach (float s in new[] { -1f, 1f })
                p.Pool(WingMats.Glow, new Vector3(x0 + 0.04f, y0 + 0.2f, s * 0.2f), new Vector3(0, 0, 0.18f), new Vector3(0, 0.34f, 0), new Color(0.55f, 0.42f, 0.2f, 0.20f));
            p.Pool(WingMats.Glow, new Vector3(0.2f, y0 + 0.003f, 0), new Vector3(0, 0, 0.26f), new Vector3(0.2f, 0, 0), new Color(0.6f, 0.4f, 0.2f, 0.16f));
            // the slot the cards come out of
            p.Box(WingMats.Brass, new Vector3(0.07f, 0.022f, 0.48f), new Vector3(Spot.x, y1 - 0.008f, 0), Color.white, null, 0.006f);
            p.Box(WingMats.Dark, new Vector3(0.03f, 0.024f, 0.45f), new Vector3(Spot.x, y1 - 0.010f, 0), Color.white, null, 0.001f);
            // the ledge the last cards stand on
            p.Box(WingMats.Brass, new Vector3(0.06f, 0.012f, 1.32f), new Vector3(0.445f, 1.125f - HistH * 0.5f - 0.004f, 0), Color.white, null, 0.004f);
            p.Box(WingMats.Brass, new Vector3(0.010f, 0.018f, 1.32f), new Vector3(0.477f, 1.125f - HistH * 0.5f + 0.004f, 0), Color.white, null, 0.003f);
            p.Put(m, "hilo stage");
            WingMats.Lamp(m, new Vector3(0.30f, 1.90f, 0f), new Color(1f, 0.82f, 0.58f), 0.55f, 0.72f);
        }

        /// <summary>One drawn frame: how often a card was dealt, the card in the window, the ones before it (newest first).</summary>
        public void Tick(double dt, int deals, int card, List<int> hist)
        {
            float d = Mathf.Min((float)dt, 0.1f);
            _clock += d;
            if (deals != _deals)
            {
                bool first = _deals < 0 && deals == 0;
                _deals = deals;
                if (!first)
                {
                    if (hist.Count == 0)
                        _shown.Clear();   // (a new round: an empty row)
                    _old.Set(_card);
                    _old.On = _card >= 0;
                    _card = card;
                    _big.Set(card);
                    _t = 0f;
                }
            }
            if (hist.Count > 0 && !Same(hist))
            {
                // (the row stays as it was when the round is over, beside the card that ended it)
                _shown.Clear();
                _shown.AddRange(hist);
            }
            if (_t >= 0f)
            {
                _t += d;
                if (_t >= Slide + Turn)
                    _t = -1f;
            }
            float t = _t < 0f ? 99f : _t;
            // the one before: down off the easel into the row
            float o = Mathf.Clamp01(t / Slide);
            if (_t < 0f || o >= 1f)
                _old.On = false;
            else if (_old.Card >= 0)
            {
                float e = Mathf.SmoothStep(0, 1, o);
                bool kept = _shown.Count > 0;
                var to = kept ? HistAt(0) : Spot + new Vector3(0, -0.8f, 0);
                _old.T.localPosition = Vector3.Lerp(Spot + new Vector3(0.03f, 0, 0), to, e) + new Vector3(Mathf.Sin(e * Mathf.PI) * 0.07f, 0, 0);
                _old.T.localRotation = Quaternion.Slerp(Front, HistRot, kept ? e : 0f);
                _old.T.localScale = Vector3.one * (kept ? Mathf.Lerp(H, HistH, e) : H);
            }
            for (int i = 0; i < _hist.Length; i++)
            {
                bool on = i < _shown.Count && !(i == 0 && _t >= 0f && o < 1f && _old.Card >= 0);
                _hist[i].On = on;
                if (!on)
                    continue;
                _hist[i].Set(_shown[i]);
                // (the others move over as it comes)
                float over = _t >= 0f && i > 0 ? 1f - Mathf.SmoothStep(0, 1, o) : 0f;
                _hist[i].T.localPosition = Vector3.Lerp(HistAt(i), HistAt(Mathf.Max(0, i - 1)), over);
            }
            // the new one: down out of the slot with its back to you, then round
            if (_card < 0)
            {
                _big.T.localRotation = Front * Quaternion.Euler(0, 180f + Mathf.Sin(_clock * 0.7f) * 5f, 0);
                return;
            }
            float s = Mathf.Clamp01(t / Slide), es = 1f - Mathf.Pow(1f - s, 3f);
            float f = Mathf.Clamp01((t - Slide) / Turn), ef = Mathf.SmoothStep(0, 1, f);
            float ang = 180f * (1f - ef);
            _big.T.localPosition = Spot + new Vector3(Mathf.Sin(ef * Mathf.PI) * 0.03f, (1f - es) * 0.72f + Mathf.Sin(ef * Mathf.PI) * 0.018f, 0);
            _big.T.localRotation = Front * Quaternion.Euler(0, ang, 0);
            _big.Lit(Mathf.Lerp(0.30f, 1f, Mathf.Abs(Mathf.Cos(ang * Mathf.Deg2Rad))));
            _big.On = t > 0.02f;
        }

        bool Same(List<int> h)
        {
            if (h.Count != _shown.Count)
                return false;
            for (int i = 0; i < h.Count; i++)
                if (h[i] != _shown[i])
                    return false;
            return true;
        }
    }
}

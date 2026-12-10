using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.Sentai
{
    /// <summary>The rules' outputs (game.gd:2645-2722 _fx_all / _cap / _snd / _snd_ui / _fx, _show_building's state part)
    /// and the Godot maths game.gd uses that Core.Gd does not have (rotate_toward, angle_difference, hash(Vector2i),
    /// Color.to_html, Vector3.snappedf).</summary>
    public static partial class SentaiRules
    {
        // ------------------------------------------------------------------ outputs (every screen)

        /// <summary>_cap: a telop (caption) on every screen, with a sting; vo = a shouted word over it.</summary>
        public static void Cap(SentaiState s, string text, string sub, Rgba c, string vo = "")
            => s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.Cap, Text = text, Sub = sub, Color = c, Vo = vo });

        /// <summary>_snd: a one-off sound at a spot on every client.</summary>
        public static void Snd(SentaiState s, string ev, Vector3 at, double size = 1.0, double pitch = 1.0)
            => s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.Snd, Text = ev, A = at, Size = size, Pitch = pitch });

        /// <summary>_snd_ui: a one-off interface sound (stingers) on every client.</summary>
        public static void SndUi(SentaiState s, string ev, double vol = 1.0)
            => s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.Snd, Text = ev, A = Vector3.Zero, Size = vol, Pitch = 1.0, Flag = true });

        /// <summary>_fx: an effect on every screen (kind, a, b, colour, size, word).</summary>
        public static void Fx(SentaiState s, string kind, Vector3 a, Vector3 b, Rgba c, double size = 1.0, string word = "")
        {
            s.LabCount?.Invoke("fx_" + kind);
            s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.Fx, Text = kind, A = a, B = b, Color = c, Size = size, Sub = word });
        }

        /// <summary>_fx_all("_c_flat_all", [list]): the whole flattened list.</summary>
        public static void FlatAll(SentaiState s, List<int> list)
            => s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.FlatAll, Ids = list });

        /// <summary>_show_building's rules part: building i standing or flattened (the engine shows it, animated or not).</summary>
        public static void ShowBuilding(SentaiState s, int i, bool up, bool anim = true)
        {
            s.City[i].Up = up;
            s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.Show, I = i, Flag = up, Anim = anim });
        }

        /// <summary>body.knock(t) (player.gd:296: knocked = max(knocked, t), and it lets go of what it holds).</summary>
        public static void KnockBody(SentaiState s, SentaiBody p, double t)
        {
            p.Knocked = Math.Max(p.Knocked, t);
            s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.Knock, Pid = p.Pid, T = t });
        }

        /// <summary>mode.gd respawn(p, where): the body goes there and stops.</summary>
        public static void Respawn(SentaiState s, SentaiBody p, Vector3 where)
        {
            p.Pos = where;
            p.Vel = Vector3.Zero;
            s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.Respawn, Pid = p.Pid, A = where });
        }

        /// <summary>game.announce(text, big)</summary>
        public static void Announce(SentaiState s, string text, bool big)
            => s.Calls.Add(new SentaiCall { Kind = SentaiCallKind.Say, Text = text, Flag = big });

        // ------------------------------------------------------------------ Godot maths

        /// <summary>@GlobalScope angle_difference(from, to).</summary>
        public static double AngleDifference(double from, double to)
        {
            double d = (to - from) % GdMath.TAU;
            return (2.0 * d) % GdMath.TAU - d;
        }

        /// <summary>@GlobalScope rotate_toward(from, to, delta).</summary>
        public static double RotateToward(double from, double to, double delta)
        {
            double diff = AngleDifference(from, to);
            double ad = Math.Abs(diff);
            double c = delta < ad - Math.PI ? ad - Math.PI : (delta > ad ? ad : delta);
            return from + c * (diff >= 0.0 ? 1.0 : -1.0);
        }

        static uint Murmur(uint v, uint seed)
        {
            unchecked
            {
                v *= 0xcc9e2d51;
                v = (v << 15) | (v >> 17);
                v *= 0x1b873593;
                seed ^= v;
                seed = (seed << 13) | (seed >> 19);
                return seed * 5 + 0xe6546b64;
            }
        }

        /// <summary>hash(Vector2i(x, y)) (Variant::hash: murmur3 of x then y, fmix32).</summary>
        public static long HashVector2i(int x, int y)
        {
            unchecked
            {
                uint h = Murmur((uint)x, 0x7F07C65);
                h = Murmur((uint)y, h);
                h ^= h >> 16;
                h *= 0x85ebca6b;
                h ^= h >> 13;
                h *= 0xc2b2ae35;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>Color.to_html() (with alpha): rrggbbaa, each round(c * 255) clamped.</summary>
        public static string ToHtml(Rgba c)
        {
            static string H(float v)
            {
                int i = (int)MathF.Round(v * 255.0f, MidpointRounding.AwayFromZero);
                i = Math.Max(0, Math.Min(255, i));
                return i.ToString("x2");
            }
            return H(c.R) + H(c.G) + H(c.B) + H(c.A);
        }

        /// <summary>Vector3.snappedf(step) (float maths).</summary>
        public static Vector3 SnappedF(Vector3 v, double step)
        {
            float st = (float)step;
            static float Sn(float x, float s) => s != 0f ? MathF.Floor(x / s + 0.5f) * s : x;
            return new Vector3(Sn(v.X, st), Sn(v.Y, st), Sn(v.Z, st));
        }

        /// <summary>Vector3 * float in GDScript: the scalar becomes a 32-bit float first.</summary>
        static Vector3 Mul(Vector3 v, double k) => v * (float)k;

        static Vector3 V3(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        static readonly Vector3 Up = new Vector3(0, 1, 0);
    }
}

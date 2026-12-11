using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/win_fx.gd: a bet's result shown where it happened, and the casino's pop-up words (casino.gd
    /// pop). WIN: lights, confetti and "+250" rising in gold for everyone in the room (a BIG win: more of everything);
    /// LOSE: only you see yours ("-50" sinking in red); PUSH: only you, a grey "PUSH". No screen text.
    /// P4-CAS-19 calls it; what each one looks like is P4-CAS-25's. Every call is kept in <see cref="Casino.FxLog"/>
    /// (labs, and what CAS-25 draws from).
    /// </summary>
    public static class WinFx
    {
        public enum Kind { Win, Lose, Push, Word }

        public struct Shown
        {
            public Kind Kind;
            public Vec3 Pos;
            public string Text;
            public Rgba Col;
            public bool Mine, Big, Lights;
        }

        /// <summary>win_fx.gd:19-20 big: 5x the stake, or 500+.</summary>
        public static bool Big(long stake, long net) => net >= 500 || (stake > 0 && net >= stake * 5);

        /// <summary>win_fx.gd:25-32 play: mine = my result (losses and pushes show only to me); lights false = no lamps (the
        /// copy in front of my own camera).</summary>
        public static void Play(Casino c, Vec3 pos, long stake, long pay, bool mine, bool lights = true)
        {
            long net = pay - stake;
            if (net > 0)
                Add(c, new Shown { Kind = Kind.Win, Pos = pos, Text = "+" + SmuckoDome.Core.Economy.ChipsRules.Fmt(net), Mine = mine, Big = Big(stake, net), Lights = lights });
            else if (mine && net < 0)
                Add(c, new Shown { Kind = Kind.Lose, Pos = pos, Text = "-" + SmuckoDome.Core.Economy.ChipsRules.Fmt(-net), Mine = true });
            else if (mine && stake > 0)
                Add(c, new Shown { Kind = Kind.Push, Pos = pos, Text = "PUSH", Col = new Rgba(0.85f, 0.85f, 0.85f), Mine = true });
        }

        /// <summary>win_fx.gd:101-103 word: a word or two that rises and fades.</summary>
        public static void Word(Casino c, Vec3 pos, string text, Rgba col, double size = 1.0) =>
            Add(c, new Shown { Kind = Kind.Word, Pos = pos, Text = text, Col = col });

        static void Add(Casino c, Shown s)
        {
            if (c.FxLog.Count >= 200)
                c.FxLog.RemoveAt(0);
            c.FxLog.Add(s);
        }
    }
}

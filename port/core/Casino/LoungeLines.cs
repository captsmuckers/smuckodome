using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Casino
{
    /// <summary>What just happened at the pool table or the dartboard that LILITH may have something to say about.</summary>
    public enum LoungeMoment { Miss, Scratch, Lucky, Great, EightLost, Bust, Bullseye, Drunk, Win, Loss, Alone }

    /// <summary>
    /// What LILITH says about the pool and the darts (the owner's list, 2026-12-22, word for word: "they're all good. keep them"). Text
    /// only: her voice is rendered from it once by tools/bartender/lounge_lines.py (a file is its line's number: 07.wav), isn't in git (the
    /// voice sample's licence is open) and travels in a build's StreamingAssets/lilith_lounge. Without a line's recording she doesn't say
    /// it. Within a moment every line that fits the game is as likely as the others.
    /// </summary>
    public static class LoungeLines
    {
        public sealed class Line
        {
            public readonly int No;
            public readonly LoungeMoment At;
            /// <summary>Only at the pool table ('P'), only at the dartboard ('D'), at both (' ').</summary>
            public readonly char Where;
            public readonly string Text;
            public Line(int no, LoungeMoment at, char where, string text) { No = no; At = at; Where = where; Text = text; }
            public string File => No.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ".wav";
        }

        static Line L(int no, LoungeMoment at, char where, string text) => new Line(no, at, where, text);

        public static readonly Line[] All =
        {
            L(1, LoungeMoment.Miss, ' ', "Mm, such a long, slow stroke. Shame about the finish."),
            L(2, LoungeMoment.Miss, ' ', "I've had centuries of disappointing men and women, darling. You still managed to stand out."),
            L(3, LoungeMoment.Miss, 'P', "All that chalk on your tip and you still couldn't find the hole."),
            L(4, LoungeMoment.Miss, 'D', "You hit the wall. It's the most action it's had in years."),
            L(5, LoungeMoment.Miss, ' ', "So close. That's what they all tell themselves in the dark."),
            L(6, LoungeMoment.Scratch, 'P', "Wrong ball, wrong hole. I'm sensing a pattern with you."),
            L(7, LoungeMoment.Scratch, 'P', "You sank the white one, sweetheart. Do you always finish yourself off first?"),
            L(8, LoungeMoment.Scratch, 'P', "Down it goes, straight into the pocket. Like your dignity."),
            L(9, LoungeMoment.Lucky, ' ', "Oh, don't smirk. Even a blind bat finds a neck now and then."),
            L(10, LoungeMoment.Lucky, ' ', "That was an accident, darling. So were you, I imagine."),
            L(11, LoungeMoment.Lucky, ' ', "Look at that, luck finally went down on you."),
            L(12, LoungeMoment.Lucky, ' ', "You didn't mean that. I'll let you pretend, if you ask me nicely."),
            L(13, LoungeMoment.Great, ' ', "Mm. Do that again, slower. I almost felt something."),
            L(14, LoungeMoment.Great, ' ', "Well. So you do know what to do with your hands."),
            L(15, LoungeMoment.Great, ' ', "Firm, deep, right on the spot. Who taught you, and are they free tonight?"),
            L(16, LoungeMoment.Great, ' ', "Lovely. Now I'll have to find something else to mock. Give me a second. There, your shoes."),
            L(17, LoungeMoment.EightLost, 'P', "The black one goes in last, darling. You never could hold on till the end."),
            L(18, LoungeMoment.EightLost, 'P', "Too early. And I bet that's not the first time you've heard it."),
            L(19, LoungeMoment.EightLost, 'P', "I've waited three hundred years for good things. You couldn't wait two more shots."),
            L(20, LoungeMoment.Bust, 'D', "Bust. You got greedy, and not even in the fun way."),
            L(21, LoungeMoment.Bust, 'D', "Too much, too fast. Slow down, or go home and practice alone."),
            L(22, LoungeMoment.Bust, 'D', "You only needed a little prick, sweetheart. You overdid it."),
            L(23, LoungeMoment.Bullseye, 'D', "Right in the middle. Careful, I get hungry when something's pierced that well."),
            L(24, LoungeMoment.Bullseye, 'D', "Oh, dead centre. I felt that one from here."),
            L(25, LoungeMoment.Bullseye, 'D', "Bullseye. Enjoy it, it's the only thing you'll nail tonight."),
            L(26, LoungeMoment.Drunk, ' ', "You're swaying, darling. Is it the music, or everything I've poured down you?"),
            L(27, LoungeMoment.Drunk, ' ', "Three of everything, aren't there? Aim for the one that isn't laughing at you."),
            L(28, LoungeMoment.Drunk, ' ', "I like you loose. The game doesn't."),
            L(29, LoungeMoment.Drunk, ' ', "Can't keep it straight, can you? The drink does that to everyone, sweetheart."),
            L(30, LoungeMoment.Win, ' ', "A winner. Come here and let me see that throat, you've earned the attention."),
            L(31, LoungeMoment.Win, ' ', "You won. Buy yourself something strong, and me something expensive."),
            L(32, LoungeMoment.Win, ' ', "Mm, victory suits you. It's a pity it's only a rental."),
            L(33, LoungeMoment.Loss, ' ', "You lose so beautifully. It's the only thing you do with rhythm."),
            L(34, LoungeMoment.Loss, ' ', "Beaten in front of me. I'd kiss it better, but I don't do leftovers."),
            L(35, LoungeMoment.Loss, ' ', "Take it like a grown-up, darling. On your knees, if that helps."),
            L(36, LoungeMoment.Loss, ' ', "Lost again? I'd suck out the sorrow, but I can smell what you've been drinking."),
            L(37, LoungeMoment.Alone, ' ', "Playing with yourself again? Don't stop on my account."),
            L(38, LoungeMoment.Alone, 'P', "All alone with a stick in your hands. I've seen sadder, but not this century."),
            L(39, LoungeMoment.Alone, ' ', "Nobody to play with? I'd offer, but I like a challenge."),
            L(40, LoungeMoment.Alone, ' ', "You're losing to nobody, darling. That takes real talent."),
        };

        /// <summary>The lines that fit a moment at this game (darts, or the pool table).</summary>
        public static List<Line> For(LoungeMoment at, bool darts)
        {
            var o = new List<Line>();
            foreach (var l in All)
                if (l.At == at && (l.Where == ' ' || l.Where == (darts ? 'D' : 'P')))
                    o.Add(l);
            return o;
        }
    }

    /// <summary>When she speaks: now and then, not at every shot (the owner, 2026-12-22: "it felt like she responded to every move"). An ordinary
    /// moment has to wait <see cref="Gap"/> after her last line, a big one (<see cref="Big"/>) only <see cref="BigGap"/>. Never the line she said last.</summary>
    public sealed class LoungeRemarks
    {
        public const double Gap = 50.0, BigGap = 20.0;
        /// <summary>A buzz she'll mention (BUZZED).</summary>
        public const double DrunkAt = 45.0;
        double _since = 1e9;
        int _last;

        public void Tick(double dt) => _since += dt;

        /// <summary>What nobody at the table would let pass.</summary>
        public static bool Big(LoungeMoment m) => m == LoungeMoment.Win || m == LoungeMoment.Loss || m == LoungeMoment.EightLost || m == LoungeMoment.Scratch || m == LoungeMoment.Bullseye;

        /// <summary>How likely she is to say something at all.</summary>
        public static double Chance(LoungeMoment m)
        {
            switch (m)
            {
                case LoungeMoment.Miss: return 0.3;
                case LoungeMoment.Alone: return 0.35;
                case LoungeMoment.Drunk: return 0.45;
                case LoungeMoment.Great: return 0.6;
                default: return 0.95;
            }
        }

        /// <summary>Her line for this moment, or null. has: is it recorded? free: is she (not serving, not talking)?</summary>
        public LoungeLines.Line? Say(LoungeMoment m, bool darts, bool free, Func<LoungeLines.Line, bool> has, Func<double> rnd)
        {
            if (!free || _since < (Big(m) ? BigGap : Gap) || rnd() >= Chance(m))
                return null;
            var fit = LoungeLines.For(m, darts);
            fit.RemoveAll(l => !has(l) || l.No == _last && fit.Count > 1);
            if (fit.Count == 0)
                return null;
            var pick = fit[Math.Min(fit.Count - 1, (int)(rnd() * fit.Count))];
            _last = pick.No;
            _since = 0;
            return pick;
        }

        /// <summary>What a pool shot was, to her (null: nothing much).</summary>
        public static LoungeMoment? OfPool(PoolGame.Result r, bool alone, bool stakes, double buzz, Func<double> rnd)
        {
            if (r.EightLost) return LoungeMoment.EightLost;
            if (r.Foul == "scratch") return LoungeMoment.Scratch;
            if (r.Call == PoolCall.Win) return LoungeMoment.Win;
            if (r.Foul == "clock") return null;
            if (r.Own > 0 && r.Foul == "")
            {
                if (r.WasBreak) return r.Own > 1 ? LoungeMoment.Great : (LoungeMoment?)null;
                if (r.Detours >= 2) return LoungeMoment.Lucky;
                return r.Own > 1 || r.Long ? LoungeMoment.Great : (LoungeMoment?)null;
            }
            if (r.WasBreak) return null;
            if (buzz >= DrunkAt && rnd() < 0.5) return LoungeMoment.Drunk;
            if (alone && rnd() < 0.35) return LoungeMoment.Alone;
            return r.Foul != "" || rnd() < 0.6 ? LoungeMoment.Miss : (LoungeMoment?)null;
        }

        /// <summary>What a dart was, to her. aimed: how far it came down from where they aimed (metres).</summary>
        public static LoungeMoment? OfDart(double x, double y, double aimed, bool bust, bool won, bool alone, double buzz, Func<double> rnd)
        {
            var (n, times) = DartBoard.At(x, y);
            if (won) return LoungeMoment.Win;
            if (bust) return LoungeMoment.Bust;
            if (n == 25 && times == 2) return LoungeMoment.Bullseye;
            if (n == 0)
                return buzz >= DrunkAt && rnd() < 0.5 ? LoungeMoment.Drunk : LoungeMoment.Miss;
            if (times == 3 && n >= 15) return aimed > 0.045 ? LoungeMoment.Lucky : LoungeMoment.Great;
            if (aimed > 0.07)
                return buzz >= DrunkAt ? LoungeMoment.Drunk : alone && rnd() < 0.4 ? LoungeMoment.Alone : LoungeMoment.Miss;
            return null;
        }
    }
}

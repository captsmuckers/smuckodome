using System.Collections.Generic;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game.World;

namespace SmuckoDome.Modes.Deadline
{
    /// <summary>game.gd:6861-6930 results_text / extra_results (card 32: the award lines need the kit's award()).</summary>
    public sealed partial class DeadlineMode
    {
        public override string ResultsText()
        {
            if (R == null)
                return "";
            var lines = new List<string>();
            if (S.LaidOff && S.Rode.IsEmpty)
            {
                lines.Add("EVERYONE GOT LAID OFF");
                lines.Add(GdFormat.F("Made it to %s (round %d)", DeadlineRules.ClockText(S.RoundNo), (long)S.RoundNo));
            }
            else if (S.LaidOff)
                lines.Add("THE OVERTIME CREW GOT LAID OFF at " + DeadlineRules.ClockText(S.RoundNo));
            else
                lines.Add("SHIFT OVER: made it to " + DeadlineRules.ClockText(S.RoundNo + 1));
            foreach (var kv in S.Rode)
                lines.Add(PNameOf(kv.Key) + " clocked out at " + kv.Value);
            foreach (var kv in S.Pl)
                if (!S.Rode.Has(kv.Key) && Game.PlayersByPeer.ContainsKey(kv.Key))
                    lines.Add(PNameOf(kv.Key) + ": " + (S.OtCrew.Contains(kv.Key) ? "left behind" : "laid off"));
            lines.Add("");
            lines.AddRange(ExtraResults());
            lines.Add(LevelSeedSync.Label(LevelSeed, "Shift"));
            return string.Join("\n", lines);
        }

        public override List<string> ExtraResults()
        {
            var lines = new List<string>();
            if (R == null)
                return lines;
            var kills = new GdDict<int, double>();
            var revs = new GdDict<int, double>();
            var downs = new GdDict<int, double>();
            var spins = new GdDict<int, double>();
            var blame = new GdDict<int, double>();
            foreach (var kv in S.Pl)
            {
                var s = kv.Value;
                kills[kv.Key] = s.Kills;
                if (s.Revives > 0) revs[kv.Key] = s.Revives;
                if (s.Downs > 0) downs[kv.Key] = s.Downs;
                if (s.Spins > 0) spins[kv.Key] = s.Spins;
                if (s.Blame > 0) blame[kv.Key] = s.Blame;
            }
            Award(lines, kills, "EMPLOYEE OF THE MONTH: %s (%d kills)");
            Award(lines, revs, "TEAM PLAYER: %s (%d revives)");
            Award(lines, downs, "FIRED: %s (down %d times)", AwardKind.Shame);
            Award(lines, spins, "HIGH ROLLER: %s (%d Black Budget spins)");
            Award(lines, blame, "BLOATER POPPER: %s (%d friends knocked flat)", AwardKind.Shame);
            var shown = new HashSet<string>();
            foreach (var a in Scoring.Awarded)
            {
                if (a.Title != "MADE IT TO LUNCH" && a.Title != "WORKAHOLIC" && a.Title != "LEFT BEHIND" && a.Title != "OVERTIME")
                    continue;
                if (!shown.Add(a.Title + ":" + a.Peer))
                    continue;
                lines.Add(a.Title + ": " + PNameOf(a.Peer));
            }
            return lines;
        }
    }
}

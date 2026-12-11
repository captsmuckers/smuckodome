using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Yard
{
    /// <summary>THE YARD's HUD rows (lobby.gd:993-1016 hud) and the prompt line for your own player
    /// (lobby.gd:941-966 in_wardrobe / prompt_for, without the casino), with vote_menu.gd:706-831 tally_text /
    /// voted_order / nice_name / _title_of.</summary>
    public sealed class YardHudRows
    {
        public string Title = "";
        public double Timer;
        public string Chips = "";
        public bool HostTag;
        public List<string> Lines = new List<string>();
        public string Voted = "";
        public string Center = "";
        /// <summary>vote entry -&gt; voter names, in vote order.</summary>
        public GdDict<string, List<string>> Votes = new GdDict<string, List<string>>();
    }

    public static class YardHud
    {
        /// <summary>lobby.gd:186 WARDROBE (the mirror booth).</summary>
        public static readonly Vector3 Wardrobe = new Vector3(-5.5f, 0, 3.5f);

        /// <summary>lobby.gd:993-1016 hud. hostName: Net.host_name(); pnameOf: mode.pname_of.</summary>
        public static YardHudRows Hud(YardVote v, string hostName, Func<int, string> pnameOf) => throw new NotImplementedException();

        /// <summary>vote_menu.gd:779-786 tally_text.</summary>
        public static string TallyText(YardVote v, GdDict<string, List<string>> byGame, string sep = " · ", int most = 3) => throw new NotImplementedException();

        /// <summary>vote_menu.gd:706-715 voted_order.</summary>
        public static List<string> VotedOrder(YardVote v, GdDict<string, List<string>> byGame) => throw new NotImplementedException();

        /// <summary>vote_menu.gd:790-804 nice_name.</summary>
        public static string NiceName(YardVote v, string id) => throw new NotImplementedException();

        /// <summary>vote_menu.gd:827-831 _title_of.</summary>
        public static string TitleOf(YardVote v, string id) => throw new NotImplementedException();

        /// <summary>lobby.gd:941-945 in_wardrobe.</summary>
        public static bool InWardrobe(Vector3 pos) => throw new NotImplementedException();

        /// <summary>lobby.gd:950-966 prompt_for without the casino: the mirror booth line, then the toys', the courts'
        /// and the throws' prompts. A part's line starting with "=" replaces the default carry prompt.</summary>
        public static string PromptFor(Vector3 pos, string toysLine, string courtsLine, string throwsLine) => throw new NotImplementedException();
    }
}

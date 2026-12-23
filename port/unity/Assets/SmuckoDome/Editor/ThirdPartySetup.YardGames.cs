using System;

namespace SmuckoDome.Editor
{
    /// <summary>THE YARD: hoops, bowling, cornhole, tin cans (ThirdPartySetup.Yard.cs calls this).</summary>
    public static partial class ThirdPartySetup
    {
        /// <summary>(package file, the paths to take, its folder in the package, its folder under Assets/ThirdParty).</summary>
        static readonly (string pkg, string take, string from, string dest)[] YardGamesPackages = Array.Empty<(string, string, string, string)>();

        /// <summary>The pieces: <c>yard/&lt;name&gt;</c>, facing +Z.</summary>
        static readonly Prop[] YardGamesProps = Array.Empty<Prop>();

        static void YardGames()
        {
            MakeProps(YardGamesProps);
        }
    }
}

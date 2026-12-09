using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Players
{
    /// <summary>One pickable character look (scripts/looks.gd:5 LIST row <c>[id, nice name]</c>).</summary>
    public sealed record Look(string Id, string Nice);

    /// <summary>
    /// scripts/looks.gd: character looks players can pick. "" = picked from the player's name. The ids are the old
    /// Mini Characters file names, kept so saved picks, props and modes that name a look keep working.
    /// </summary>
    public static class Looks
    {
        /// <summary>looks.gd:5-10 LIST.</summary>
        public static readonly IReadOnlyList<Look> List = new[]
        {
            new Look("character-male-a", "Gary"), new Look("character-female-a", "Linda"), new Look("character-male-b", "Todd"),
            new Look("character-female-b", "Barb"), new Look("character-male-c", "Big Ron"), new Look("character-female-c", "Denise"),
            new Look("character-male-d", "Kevin"), new Look("character-female-d", "Tiffany"), new Look("character-male-e", "Dwayne"),
            new Look("character-female-e", "Brenda"), new Look("character-male-f", "Uncle Rick"), new Look("character-female-f", "Aunt Pam"),
        };

        /// <summary>looks.gd:14-21 BUILD: body build per look (x width, y height, z depth). Visual only.</summary>
        public static readonly GdDict<string, Vector3> Build = new GdDict<string, Vector3>
        {
            ["character-male-c"] = new Vector3(1.14f, 1.02f, 1.12f),     // Big Ron
            ["character-male-f"] = new Vector3(1.08f, 1.0f, 1.08f),      // Uncle Rick
            ["character-female-f"] = new Vector3(1.06f, 0.97f, 1.06f),   // Aunt Pam
            ["character-female-d"] = new Vector3(0.95f, 0.98f, 0.95f),   // Tiffany
            ["character-male-d"] = new Vector3(0.96f, 1.0f, 0.96f),      // Kevin
            ["character-male-e"] = new Vector3(1.04f, 1.03f, 1.0f),      // Dwayne
        };

        /// <summary>looks.gd:24-28 valid.</summary>
        public static bool Valid(string look) => IndexOf(look) >= 0;

        /// <summary>looks.gd:31-35 index_of.</summary>
        public static int IndexOf(string look)
        {
            for (int i = 0; i < List.Count; i++)
                if (List[i].Id == look)
                    return i;
            return -1;
        }

        /// <summary>looks.gd:38-40 nice.</summary>
        public static string Nice(string look)
        {
            int i = IndexOf(look);
            return i >= 0 ? List[i].Nice : "Surprise me";
        }

        /// <summary>looks.gd:43-44 build_of.</summary>
        public static Vector3 BuildOf(string look) => Build.Get(look, Vector3.One);

        /// <summary>looks.gd:48-51 resolve: the player's pick, or one chosen from their name
        /// (<c>absi(hash(pname)) % LIST.size()</c>; hash(String) is djb2, <see cref="GdMath.HashString"/>).</summary>
        public static string Resolve(string look, string pname)
        {
            if (Valid(look))
                return look;
            long h = GdMath.HashString(pname);
            return List[(int)(System.Math.Abs(h) % List.Count)].Id;
        }
    }
}

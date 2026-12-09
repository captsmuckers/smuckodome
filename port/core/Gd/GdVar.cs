using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// GDScript's conversions for loosely typed values (<c>object?</c> holding long, double, string, bool, null, List,
    /// GdDict): what <c>int(x)</c>, <c>float(x)</c>, <c>str(x)</c> and truthiness do. Use them only at the loose
    /// boundaries (JSON files, settings values, META tables); typed code never needs them.
    /// JSON numbers from Godot's parser are always doubles (JSON.parse_string("{\"a\": 3}") gives 3.0), so
    /// int(d.get("coins", 150)) in wallet.gd:72 becomes <c>GdVar.Int(d.Get("coins", 150L))</c>.
    /// Bodies: local model, phase 1 card L1-000c, with the golden file golden/gd/var.json.
    /// </summary>
    public static class GdVar
    {
        /// <summary><c>int(x)</c>: double truncates toward zero; bool 0/1; a String follows Godot's
        /// String.to_int() exactly (its handling of stray characters is unusual: take the cases from the golden file,
        /// do not guess); null throws (GDScript errors).</summary>
        public static long Int(object? v) => throw new NotImplementedException();

        /// <summary><c>float(x)</c>: ints widen; String uses String.to_float(); bool 0/1.</summary>
        public static double Float(object? v) => throw new NotImplementedException();

        /// <summary><c>str(x)</c>: same as <see cref="GdFormat.Str(object)"/>.</summary>
        public static string Str(object? v) => GdFormat.Str(v);

        /// <summary>GDScript truthiness (<c>if x:</c>): null, false, 0, 0.0, "", empty Array / Dictionary are false.</summary>
        public static bool Truthy(object? v) => throw new NotImplementedException();

        /// <summary>GDScript <c>==</c> between loose values: 3 == 3.0 is true; int vs String is false (no error in 4.x for ==).</summary>
        public static bool Equal(object? a, object? b) => throw new NotImplementedException();
    }

    /// <summary>
    /// JSON with Godot 4.7's rules: parse gives GdDict&lt;string, object?&gt; / List&lt;object?&gt; / double / string / bool / null
    /// (numbers are ALWAYS double); stringify sorts dictionary keys (Godot's default sort_keys = true), writes whole
    /// doubles as "2.0" and integers as "2", no spaces when indent is "" ({"a":2.0,"b":1,"c":[1.5,"x"]}), and with an
    /// indent puts each entry on its own line with ": " (checked on godot 4.7.2).
    /// Byte-identical output only matters where a test compares text; files the Godot server wrote must load.
    /// Bodies: local model, phase 1 card L1-000d (System.Text.Json is NOT available in Unity's netstandard2.1 profile
    /// without a package: write a small hand parser/writer).
    /// </summary>
    public static class GdJson
    {
        /// <summary><c>JSON.parse_string(text)</c>: null on a parse error (as Godot).</summary>
        public static object? Parse(string text) => throw new NotImplementedException();

        /// <summary><c>JSON.stringify(v, indent)</c>.</summary>
        public static string Stringify(object? v, string indent = "") => throw new NotImplementedException();
    }
}

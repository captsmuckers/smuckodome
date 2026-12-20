using System;
using System.Collections;
using System.Globalization;
using System.Text;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Bartender
{
    /// <summary>
    /// Strict JSON writer for the sidecar HTTP bodies (GdJson.Stringify copies Godot and leaves control characters
    /// unescaped, which a player's chat line could contain). Reads go through GdJson.Parse.
    /// </summary>
    public static class Json
    {
        public static string Write(object? v)
        {
            var sb = new StringBuilder();
            W(sb, v);
            return sb.ToString();
        }

        static void W(StringBuilder sb, object? v)
        {
            switch (v)
            {
                case null: sb.Append("null"); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case string s: Str(sb, s); return;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); return;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); return;
                case double d:
                    if (double.IsNaN(d) || double.IsInfinity(d)) throw new ArgumentException("JSON cannot hold " + d);
                    sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); return;
                case float f: W(sb, (double)f); return;
                case GdDict<string, object?> dict:
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Str(sb, kv.Key);
                        sb.Append(':');
                        W(sb, kv.Value);
                    }
                    sb.Append('}');
                    return;
                }
                case IList list:
                {
                    sb.Append('[');
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        W(sb, list[i]);
                    }
                    sb.Append(']');
                    return;
                }
                default: throw new ArgumentException("cannot write " + v.GetType().Name + " as JSON");
            }
        }

        static void Str(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        /// <summary>Walks a parsed JSON tree: Path(tree, "choices", 0, "message", "content").</summary>
        public static object? Path(object? node, params object[] keys)
        {
            foreach (var k in keys)
            {
                if (k is string s && node is GdDict<string, object?> d) node = d.Get(s, null);
                else if (k is int i && node is System.Collections.Generic.List<object?> l && i >= 0 && i < l.Count) node = l[i];
                else return null;
            }
            return node;
        }
    }
}

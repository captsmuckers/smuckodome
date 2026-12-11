using System;
using System.Collections;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Casino
{
    public sealed partial class PokerTable
    {
        /// <summary>poker.gd:1074-1110 _state: the public state (no hole card in it until shown). Values: see the card.</summary>
        public GdDict<string, object?> State()
        {
            var rows = new List<object?>();
            for (int i = 0; i < Seats; i++)
            {
                PkSeat? o = Occ[i];
                PkHand h = Hs[i];
                long fl = 0;
                if (o != null)
                {
                    fl |= FSeat;
                    if (o.Out)
                        fl |= FOut;
                    if (o.New)
                        fl |= FNew;
                }
                if (h.Live)
                    fl |= FLive;
                if (h.Fold)
                    fl |= FFold;
                if (h.Allin)
                    fl |= FAllin;
                var cards = new List<int>();
                if (h.Live && !h.Fold)
                {
                    if (h.Shown)
                    {
                        fl |= FShown;
                        cards = new List<int>(h.Cards);
                    }
                    else
                    {
                        cards = new List<int> { -1, -1 };
                    }
                }
                rows.Add(new List<object?>
                {
                    o?.Pid ?? 0L,
                    o?.Name ?? "",
                    o?.Stack ?? 0L,
                    h.Bet,
                    fl,
                    h.Last,
                    cards,
                    Claims.Get(i, 0),
                });
            }
            var s = new GdDict<string, object?>
            {
                ["h"] = HandNo,
                ["ph"] = Stage,
                ["d"] = Dealer,
                ["a"] = Actor,
                ["b"] = new List<int>(Board),
                ["pot"] = PotTotal(),
                ["s"] = rows,
            };
            if (Stage == "bet" && Actor >= 0)
            {
                PkOptions op = OptionsFor(Actor);
                s["o"] = new List<object?> { op.Call, op.Min, op.Max, op.Raise };
                s["t"] = GdMath.Snapped(Math.Max(ActT, 0.0), 0.1);
            }
            if (Result != null)
            {
                var rd = new GdDict<string, object?>();
                var won = new List<object?>();
                foreach (var w in Result.Won)
                    won.Add(new List<long> { w.Place, w.Net });
                rd["won"] = won;
                if (Result.Name != null)
                    rd["name"] = Result.Name;
                if (Result.Desc != null)
                    rd["desc"] = Result.Desc;
                s["r"] = rd;
            }
            return s;
        }

        /// <summary>poker.gd:1117-1136 pack: the state on the wire. Returns object?[12]: [0] long hand, [1] int phase, [2] int dealer, [3] int actor, [4] long pot, [5] byte[] board, [6] int[] nums (6 per place), [7] byte[] cards (2 per place), [8] string[] names, [9] int[] options (0 or 4 ints), [10] double clock, [11] object?[] result (empty, or [string name, int[] won pairs]).</summary>
        public static object?[] Pack(GdDict<string, object?> s)
        {
            var rows = (List<object?>)s["s"]!;
            var nums = new List<int>(rows.Count * 6);
            var cards = new List<byte>(rows.Count * 2);
            var names = new List<string>(rows.Count);
            foreach (var rowObj in rows)
            {
                var row = (List<object?>)rowObj!;
                nums.Add((int)Convert.ToInt64(row[0]));   // pid
                nums.Add((int)Convert.ToInt64(row[2]));   // stack
                nums.Add((int)Convert.ToInt64(row[3]));   // bet
                nums.Add((int)Convert.ToInt64(row[4]));   // flags
                nums.Add(Math.Max(0, Array.IndexOf(Lasts, (string)row[5]!)));   // last
                nums.Add((int)Convert.ToInt64(row[7]));   // claim
                var c = (List<int>)row[6]!;
                for (int k = 0; k < 2; k++)
                    cards.Add(c.Count == 0 ? (byte)255 : (c[k] < 0 ? (byte)254 : (byte)c[k]));
                names.Add((string)row[1]!);
            }
            var o = new int[0];
            if (s.Has("o"))
            {
                var op = (List<object?>)s["o"]!;
                o = new[]
                {
                    (int)Convert.ToInt64(op[0]),
                    (int)Convert.ToInt64(op[1]),
                    (int)Convert.ToInt64(op[2]),
                    (bool)op[3]! ? 1 : 0,
                };
            }
            object?[] r = new object?[0];
            if (s.Has("r"))
            {
                var rd = (GdDict<string, object?>)s["r"]!;
                var won = new List<int>();
                if (rd.Get("won", null) is IEnumerable wonSrc)
                {
                    foreach (var w in wonSrc)
                        if (w is IEnumerable pair)
                            foreach (var v in pair)
                                won.Add((int)Convert.ToInt64(v));
                }
                r = new object?[] { (string)rd.Get("name", "")!, won.ToArray() };
            }
            var board = (List<int>)s["b"]!;
            var boardBytes = new byte[board.Count];
            for (int i = 0; i < board.Count; i++)
                boardBytes[i] = (byte)board[i];
            return new object?[]
            {
                Convert.ToInt64(s["h"]),                 // [0] hand
                Array.IndexOf(Phases, (string)s["ph"]!), // [1] phase
                (int)Convert.ToInt64(s["d"]),            // [2] dealer
                (int)Convert.ToInt64(s["a"]),            // [3] actor
                Convert.ToInt64(s["pot"]),               // [4] pot
                boardBytes,                              // [5] board (bytes)
                nums.ToArray(),                          // [6] nums
                cards.ToArray(),                         // [7] cards (bytes)
                names.ToArray(),                         // [8] names
                o,                                       // [9] options
                s.Has("t") ? (double)s["t"]! : 0.0,      // [10] clock
                r,                                       // [11] result
            };
        }

        /// <summary>poker.gd:1139-1162 unpack: the inverse of Pack (a is what Pack returned).</summary>
        public static GdDict<string, object?> Unpack(object?[] a)
        {
            var nums = (int[])a[6]!;
            var cards = (byte[])a[7]!;
            var names = (string[])a[8]!;
            var rows = new List<object?>();
            for (int i = 0; i < names.Length; i++)
            {
                var c = new List<int>();
                if (cards[i * 2] != 255)
                {
                    for (int k = 0; k < 2; k++)
                        c.Add(cards[i * 2 + k] == 254 ? -1 : cards[i * 2 + k]);
                }
                rows.Add(new List<object?>
                {
                    nums[i * 6],
                    names[i],
                    nums[i * 6 + 1],
                    nums[i * 6 + 2],
                    nums[i * 6 + 3],
                    Lasts[nums[i * 6 + 4]],
                    c,
                    nums[i * 6 + 5],
                });
            }
            var boardBytes = (byte[])a[5]!;
            var board = new List<int>(boardBytes.Length);
            for (int i = 0; i < boardBytes.Length; i++)
                board.Add(boardBytes[i]);
            var s = new GdDict<string, object?>
            {
                ["h"] = (long)a[0]!,
                ["ph"] = Phases[(int)a[1]!],
                ["d"] = (int)a[2]!,
                ["a"] = (int)a[3]!,
                ["pot"] = (long)a[4]!,
                ["b"] = board,
                ["s"] = rows,
            };
            var o = (int[])a[9]!;
            if (o.Length == 4)
            {
                s["o"] = new List<object?> { o[0], o[1], o[2], o[3] != 0 };
                s["t"] = (double)a[10]!;
            }
            var r = (object?[])a[11]!;
            if (r.Length > 0)
            {
                var won = new List<object?>();
                var wp = (int[])r[1]!;
                for (int k = 0; k < wp.Length; k += 2)
                    won.Add(new List<int> { wp[k], wp[k + 1] });
                s["r"] = new GdDict<string, object?> { ["name"] = r[0]!, ["won"] = won };
            }
            return s;
        }
    }
}
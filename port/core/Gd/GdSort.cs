using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// GDScript <c>Array.sort()</c> / <c>Array.sort_custom(func(a, b): return a &lt; b)</c>.
    /// Godot's SortArray (core/templates/sort_array.h) runs a plain insertion sort for 16 elements or fewer, which is
    /// STABLE for a strict "less than" callback (checked on godot 4.7.2: [[3,a],[1,b],[3,c],[1,d],[2,e]] sorted on [0]
    /// gives b, d, e, a, c). List&lt;T&gt;.Sort is unstable, so never use it for ported sorts. <see cref="Custom"/> is a stable
    /// sort: identical to Godot for &lt;= 16 elements, and for longer lists identical whenever the callback has no ties.
    /// A longer list WITH ties can differ from Godot's introsort; if a golden test catches that, report it (do not
    /// try to imitate introsort).
    /// </summary>
    public static class GdSort
    {
        /// <summary><c>arr.sort_custom(lessThan)</c>, in place. lessThan(a, b) must be the GDScript lambda's body.</summary>
        public static void Custom<T>(List<T> list, Func<T, T, bool> lessThan)
        {
            if (list.Count <= 16)
            {
                for (int i = 1; i < list.Count; i++)
                {
                    T v = list[i];
                    int j = i - 1;
                    while (j >= 0 && lessThan(v, list[j]))
                    {
                        list[j + 1] = list[j];
                        j--;
                    }
                    list[j + 1] = v;
                }
                return;
            }
            T[] buf = list.ToArray();
            T[] tmp = new T[buf.Length];
            MergeSort(buf, tmp, 0, buf.Length, lessThan);
            for (int i = 0; i < buf.Length; i++) list[i] = buf[i];
        }

        static void MergeSort<T>(T[] a, T[] tmp, int lo, int hi, Func<T, T, bool> less)
        {
            if (hi - lo < 2) return;
            int mid = (lo + hi) / 2;
            MergeSort(a, tmp, lo, mid, less);
            MergeSort(a, tmp, mid, hi, less);
            int i = lo, j = mid, k = lo;
            while (i < mid && j < hi) tmp[k++] = less(a[j], a[i]) ? a[j++] : a[i++];
            while (i < mid) tmp[k++] = a[i++];
            while (j < hi) tmp[k++] = a[j++];
            Array.Copy(tmp, lo, a, lo, hi - lo);
        }

        /// <summary><c>arr.sort()</c> on ints.</summary>
        public static void Natural(List<long> list) => Custom(list, (a, b) => a < b);
        public static void Natural(List<int> list) => Custom(list, (a, b) => a < b);
        public static void Natural(List<double> list) => Custom(list, (a, b) => a < b);
        /// <summary><c>arr.sort()</c> on Strings: Godot compares code points, i.e. string.CompareOrdinal (never culture).</summary>
        public static void Natural(List<string> list) => Custom(list, (a, b) => string.CompareOrdinal(a, b) < 0);
    }
}

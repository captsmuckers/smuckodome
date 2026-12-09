using System;
using System.Collections;
using System.Collections.Generic;

namespace SmuckoDome.Core.Gd
{
    /// <summary>
    /// A Dictionary with GDScript's ordering rules: iteration is insertion order, <c>Remove</c> takes the key out and a
    /// later <c>this[k] = v</c> puts it at the END (System.Collections.Generic.Dictionary reuses freed slots, so its
    /// order after a removal is not insertion order). Several rules depend on this order: mode.gd top_of / bump
    /// (scripts/modes/mode.gd:316-332, ties go to whoever reached the value first), ranking lists, HUD lines.
    /// Use GdDict for every GDScript Dictionary that is iterated; a plain Dictionary is fine for lookup-only maps.
    /// Assigning to an existing key keeps its place (as in GDScript).
    /// </summary>
    public sealed class GdDict<TKey, TValue> : IEnumerable<KeyValuePair<TKey, TValue>>, IDictionary where TKey : notnull
    {
        readonly Dictionary<TKey, int> _index = new Dictionary<TKey, int>();
        readonly List<TKey> _keys = new List<TKey>();
        readonly List<TValue> _values = new List<TValue>();
        readonly List<bool> _live = new List<bool>();
        int _count;

        public GdDict() { }

        public GdDict(IEnumerable<KeyValuePair<TKey, TValue>> items)
        {
            foreach (var kv in items) this[kv.Key] = kv.Value;
        }

        public int Count => _count;
        public bool IsEmpty => _count == 0;

        public TValue this[TKey key]
        {
            get => _values[_index[key]];
            set
            {
                if (_index.TryGetValue(key, out int i)) { _values[i] = value; return; }
                _index[key] = _keys.Count;
                _keys.Add(key);
                _values.Add(value);
                _live.Add(true);
                _count++;
            }
        }

        /// <summary>GDScript <c>d.has(k)</c>.</summary>
        public bool Has(TKey key) => _index.ContainsKey(key);
        public bool ContainsKey(TKey key) => _index.ContainsKey(key);

        /// <summary>GDScript <c>d.get(k, default)</c>.</summary>
        public TValue Get(TKey key, TValue fallback) => _index.TryGetValue(key, out int i) ? _values[i] : fallback;

        public bool TryGetValue(TKey key, out TValue value)
        {
            if (_index.TryGetValue(key, out int i)) { value = _values[i]; return true; }
            value = default!;
            return false;
        }

        /// <summary>GDScript <c>d.erase(k)</c>: true if it was there.</summary>
        public bool Remove(TKey key)
        {
            if (!_index.TryGetValue(key, out int i)) return false;
            _index.Remove(key);
            _live[i] = false;
            _keys[i] = default!;
            _values[i] = default!;
            _count--;
            if (_keys.Count > 32 && _count < _keys.Count / 2) Compact();
            return true;
        }

        public void Clear()
        {
            _index.Clear();
            _keys.Clear();
            _values.Clear();
            _live.Clear();
            _count = 0;
        }

        void Compact()
        {
            int w = 0;
            for (int r = 0; r < _keys.Count; r++)
            {
                if (!_live[r]) continue;
                _keys[w] = _keys[r];
                _values[w] = _values[r];
                _live[w] = true;
                _index[_keys[w]] = w;
                w++;
            }
            int extra = _keys.Count - w;
            _keys.RemoveRange(w, extra);
            _values.RemoveRange(w, extra);
            _live.RemoveRange(w, extra);
        }

        /// <summary>GDScript <c>d.keys()</c>: a NEW list in insertion order (safe to modify the dictionary while looping it).</summary>
        public List<TKey> Keys()
        {
            var o = new List<TKey>(_count);
            for (int i = 0; i < _keys.Count; i++) if (_live[i]) o.Add(_keys[i]);
            return o;
        }

        /// <summary>GDScript <c>d.values()</c>: a new list in insertion order.</summary>
        public List<TValue> Values()
        {
            var o = new List<TValue>(_count);
            for (int i = 0; i < _keys.Count; i++) if (_live[i]) o.Add(_values[i]);
            return o;
        }

        /// <summary>GDScript <c>d.duplicate()</c> (shallow).</summary>
        public GdDict<TKey, TValue> Duplicate() => new GdDict<TKey, TValue>(this);

        /// <summary>GDScript <c>d.merge(other, overwrite)</c>.</summary>
        public void Merge(GdDict<TKey, TValue> other, bool overwrite = false)
        {
            foreach (var kv in other)
                if (overwrite || !Has(kv.Key)) this[kv.Key] = kv.Value;
        }

        public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator()
        {
            for (int i = 0; i < _keys.Count; i++)
                if (_live[i]) yield return new KeyValuePair<TKey, TValue>(_keys[i], _values[i]);
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        // ---- non-generic IDictionary (read-mostly; lets GdFormat.Str and JSON writers walk it)
        object? IDictionary.this[object key]
        {
            get => key is TKey k && Has(k) ? this[k] : null;
            set => this[(TKey)key] = (TValue)value!;
        }
        ICollection IDictionary.Keys => Keys();
        ICollection IDictionary.Values => Values();
        bool IDictionary.IsReadOnly => false;
        bool IDictionary.IsFixedSize => false;
        bool ICollection.IsSynchronized => false;
        object ICollection.SyncRoot => this;
        void IDictionary.Add(object key, object? value) => this[(TKey)key] = (TValue)value!;
        bool IDictionary.Contains(object key) => key is TKey k && Has(k);
        void IDictionary.Remove(object key) { if (key is TKey k) Remove(k); }
        void ICollection.CopyTo(Array array, int index)
        {
            foreach (var kv in this) array.SetValue(new DictionaryEntry(kv.Key, kv.Value), index++);
        }
        IDictionaryEnumerator IDictionary.GetEnumerator() => new Enumerator(this);

        sealed class Enumerator : IDictionaryEnumerator
        {
            readonly IEnumerator<KeyValuePair<TKey, TValue>> _e;
            public Enumerator(GdDict<TKey, TValue> d) { _e = d.GetEnumerator(); }
            public DictionaryEntry Entry => new DictionaryEntry(_e.Current.Key, _e.Current.Value);
            public object Key => _e.Current.Key;
            public object? Value => _e.Current.Value;
            public object Current => Entry;
            public bool MoveNext() => _e.MoveNext();
            public void Reset() => _e.Reset();
        }
    }
}

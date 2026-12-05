using System;

namespace ArchUnitNET.Loader.Metadata
{
    /// <summary>
    /// Interns tuples of integers into dense ids. All tuples live in one shared pool, so a
    /// tuple costs no object of its own.
    /// </summary>
    internal sealed class TupleTable
    {
        private int[] _pool = new int[1 << 14];
        private int _poolUsed;
        private int[] _start = new int[1 << 11];
        private int[] _length = new int[1 << 11];
        private int[] _hash = new int[1 << 11];
        private int[] _buckets = new int[1 << 12];
        private int _count;

        public int Count => _count;

        public int Intern(int[] tuple, int length)
        {
            var hash = Hash(tuple, length);
            var mask = _buckets.Length - 1;
            var bucket = hash & mask;
            while (true)
            {
                var entry = _buckets[bucket];
                if (entry == 0)
                {
                    break;
                }

                var id = entry - 1;
                if (_hash[id] == hash && _length[id] == length && EqualsAt(id, tuple, length))
                {
                    return id;
                }

                bucket = (bucket + 1) & mask;
            }

            if (_count == _start.Length)
            {
                var capacity = _start.Length * 2;
                Array.Resize(ref _start, capacity);
                Array.Resize(ref _length, capacity);
                Array.Resize(ref _hash, capacity);
            }

            if (_poolUsed + length > _pool.Length)
            {
                Array.Resize(ref _pool, Math.Max(_pool.Length * 2, _poolUsed + length));
            }

            Array.Copy(tuple, 0, _pool, _poolUsed, length);
            var newId = _count++;
            _start[newId] = _poolUsed;
            _length[newId] = length;
            _hash[newId] = hash;
            _poolUsed += length;
            _buckets[bucket] = newId + 1;
            if (_count * 2 > _buckets.Length)
            {
                Rehash();
            }

            return newId;
        }

        public int Length(int id) => _length[id];

        public int this[int id, int index] => _pool[_start[id] + index];

        private static int Hash(int[] tuple, int length)
        {
            unchecked
            {
                var hash = 2166136261;
                for (var i = 0; i < length; i++)
                {
                    hash = (hash ^ (uint)tuple[i]) * 16777619;
                }

                return (int)(hash & 0x7fffffff);
            }
        }

        private bool EqualsAt(int id, int[] tuple, int length)
        {
            var start = _start[id];
            for (var i = 0; i < length; i++)
            {
                if (_pool[start + i] != tuple[i])
                {
                    return false;
                }
            }

            return true;
        }

        private void Rehash()
        {
            var buckets = new int[_buckets.Length * 2];
            var mask = buckets.Length - 1;
            for (var id = 0; id < _count; id++)
            {
                var bucket = _hash[id] & mask;
                while (buckets[bucket] != 0)
                {
                    bucket = (bucket + 1) & mask;
                }

                buckets[bucket] = id + 1;
            }

            _buckets = buckets;
        }
    }
}

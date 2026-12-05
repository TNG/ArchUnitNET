using System;
using System.Text;

namespace ArchUnitNET.Loader.Metadata
{
    /// <summary>
    /// A per-thread reusable <see cref="StringBuilder"/> for building names.
    /// </summary>
    internal static class NameBuilder
    {
        [ThreadStatic]
        private static StringBuilder _cached;

        public static StringBuilder Acquire()
        {
            var builder = _cached;
            if (builder == null)
            {
                return new StringBuilder(256);
            }

            _cached = null;
            builder.Clear();
            return builder;
        }

        public static string Release(StringBuilder builder)
        {
            var result = builder.ToString();
            if (builder.Capacity <= 4096)
            {
                _cached = builder;
            }

            return result;
        }
    }
}

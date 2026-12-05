using System.Reflection.Metadata.Ecma335;
using ArchUnitNET.Loader.Metadata.Modules;

namespace ArchUnitNET.Loader.Metadata.Types
{
    /// <summary>
    /// Caches the result of decoding a metadata row whose result may depend on the generic
    /// context it is read in (TypeSpec, MemberRef, MethodSpec). A result that does not depend
    /// on the context is stored in the module's row-indexed cache; one that does is stored
    /// per context in <see cref="ModuleData.ContextualRows"/>.
    /// <para>
    /// Whether a result depends on the context is detected by decoding it in a
    /// <see cref="SignatureProvider.DecodeScope"/>. Usage:
    /// <code>
    /// var lookup = new ContextualRowLookup(module, module.TypeSpecificationCache, TableIndex.TypeSpec, row, context);
    /// if (lookup.TryGetCached(out var result)) return result;
    /// result = Decode(...);
    /// return lookup.Store(result);
    /// </code>
    /// </para>
    /// </summary>
    internal struct ContextualRowLookup
    {
        private readonly ModuleData _module;
        private readonly int[] _cache;
        private readonly TableIndex _table;
        private readonly int _row;
        private readonly GenericContext _context;
        private SignatureProvider.DecodeScope _scope;

        public ContextualRowLookup(
            ModuleData module,
            int[] cache,
            TableIndex table,
            int row,
            GenericContext context
        )
        {
            _module = module;
            _cache = cache;
            _table = table;
            _row = row;
            _context = context;
            _scope = default;
        }

        private ContextualRowKey Key => new ContextualRowKey((int)_table << 24 | _row, _context);

        /// <summary>
        /// Returns true with the cached result if there is one. Otherwise prepares decoding
        /// the row: the caller must decode it and pass the result to <see cref="Store"/>.
        /// </summary>
        public bool TryGetCached(out int result)
        {
            var cached = _cache[_row];
            if (cached > 0)
            {
                result = cached - 1;
                return true;
            }

            var provider = _module.SignatureProvider;
            if (cached < 0 && _module.ContextualRows.TryGetValue(Key, out result))
            {
                // The result depends on the generic context, so whatever uses it does too.
                provider.MarkContextDependent();
                return true;
            }

            _scope = provider.BeginDecode();
            result = -1;
            return false;
        }

        /// <summary>Caches the decoded result and returns it.</summary>
        public int Store(int result)
        {
            if (_scope.Complete())
            {
                _cache[_row] = -1;
                _module.ContextualRows[Key] = result;
            }
            else
            {
                _cache[_row] = result + 1;
            }

            return result;
        }
    }
}

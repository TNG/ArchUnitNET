namespace ArchUnitNET.Loader
{
    /// <summary>
    /// Type of delegate to control assemblies loading
    /// </summary>
    /// <param name="assembly">The assembly to decide about</param>
    public delegate FilterResult FilterFunc(AssemblyCandidate assembly);

    /// <summary>
    /// Filter function result options
    /// </summary>
    public struct FilterResult
    {
        /// <summary>
        /// Load this assembly and traverse its dependencies
        /// </summary>
        public static readonly FilterResult LoadAndContinue = new FilterResult(true, true);

        /// <summary>
        /// Do not load this assembly, but traverse its dependencies
        /// </summary>
        public static readonly FilterResult SkipAndContinue = new FilterResult(true, false);

        /// <summary>
        /// Load this assembly and do not traverse its dependencies
        /// </summary>
        public static readonly FilterResult LoadAndStop = new FilterResult(false, true);

        /// <summary>
        /// Do not load this assembly and do not traverse its dependencies
        /// </summary>
        public static readonly FilterResult DontLoadAndStop = new FilterResult(false, false);

        private FilterResult(bool traverseDependencies, bool loadThisAssembly)
        {
            TraverseDependencies = traverseDependencies;
            LoadThisAssembly = loadThisAssembly;
        }

        internal bool TraverseDependencies { get; }

        internal bool LoadThisAssembly { get; }
    }
}

using System.Collections.Generic;
using System.Linq;
using ArchUnitNET.Domain;

namespace ArchUnitNET.Fluent.Freeze
{
    public class FreezingArchRule : IArchRule
    {
        private readonly IArchRule _frozenRule;
        private readonly IViolationStore _violationStore;

        private FreezingArchRule(IArchRule rule, IViolationStore violationStore)
        {
            _frozenRule = rule;
            _violationStore = violationStore;
        }

        public string Description => "Freeze(" + _frozenRule.Description + ")";

        public bool HasNoViolations(Architecture architecture)
        {
            return Evaluate(architecture).All(result => result.Passed);
        }

        public IEnumerable<EvaluationResult> Evaluate(Architecture architecture)
        {
            var evalResults = _frozenRule.Evaluate(architecture).ToList();
            var evalResultsIgnoringFrozen = new List<EvaluationResult>();
            var identifiersOfFailedResults = evalResults
                .Where(result => !result.Passed)
                .Select(result => result.EvaluatedObjectIdentifier);

            if (!_violationStore.RuleAlreadyFrozen(_frozenRule))
            {
                _violationStore.StoreCurrentViolations(_frozenRule, identifiersOfFailedResults);
                evalResultsIgnoringFrozen.AddRange(evalResults.Select(MarkAsPassed));
            }
            else
            {
                var frozenViolations = new HashSet<string>(
                    _violationStore
                        .GetFrozenViolations(_frozenRule)
                        .Select(violation => violation.Identifier)
                );
                var stillUnresolvedViolations = new List<StringIdentifier>();
                foreach (var evalResult in evalResults)
                {
                    if (!evalResult.Passed && IsFrozen(evalResult, frozenViolations))
                    {
                        evalResultsIgnoringFrozen.Add(MarkAsPassed(evalResult));
                        stillUnresolvedViolations.Add(evalResult.EvaluatedObjectIdentifier);
                    }
                    else
                    {
                        evalResultsIgnoringFrozen.Add(evalResult);
                    }
                }

                _violationStore.StoreCurrentViolations(_frozenRule, stillUnresolvedViolations);
            }

            return evalResultsIgnoringFrozen;
        }

        public CombinedArchRuleDefinition And()
        {
            return new CombinedArchRuleDefinition(this, LogicalConjunctionDefinition.And);
        }

        public CombinedArchRuleDefinition Or()
        {
            return new CombinedArchRuleDefinition(this, LogicalConjunctionDefinition.Or);
        }

        public IArchRule And(IArchRule archRule)
        {
            return new CombinedArchRule(this, LogicalConjunctionDefinition.And, archRule);
        }

        public IArchRule Or(IArchRule archRule)
        {
            return new CombinedArchRule(this, LogicalConjunctionDefinition.Or, archRule);
        }

        public static FreezingArchRule Freeze(IArchRule rule, IViolationStore violationStore)
        {
            return new FreezingArchRule(rule, violationStore);
        }

        public static FreezingArchRule Freeze(IArchRule rule, string storagePath)
        {
            return new FreezingArchRule(rule, new JsonViolationStore(storagePath));
        }

        public static FreezingArchRule Freeze(IArchRule rule)
        {
            return new FreezingArchRule(rule, new JsonViolationStore());
        }

        /// <summary>
        /// Decides whether a failing result is covered by the frozen violations.
        /// </summary>
        /// <remarks>
        /// Temporary: remove this fallback, together with <see cref="LegacyIdentifier"/> and
        /// <c>FreezeMigrationTests</c>, in the next breaking release.
        ///
        /// Rules frozen before assembly-aware identifiers contain only the full name of a type or
        /// member. Such a legacy entry freezes every failing object with that full name, also if
        /// there are several of them in different assemblies; the old identifiers could not tell
        /// them apart either. The next write replaces the entry with the new identifiers of all
        /// these objects, so each rule migrates on its first run.
        ///
        /// Likewise, the target framework rules used to identify an assembly by its full name,
        /// including version, culture and public key token, and now use its simple name. A legacy
        /// entry with the full name freezes the assembly and is migrated the same way.
        ///
        /// Only results whose identifier is exactly the new form of their evaluated object take
        /// part in this fallback; see <see cref="LegacyIdentifier"/>.
        /// Custom rules may pair an analyzed object with an identifier of their own, whose earlier
        /// form was not necessarily the full name.
        ///
        /// Legacy entries need no marker: an identifier in the new form always contains
        /// <c>", "</c> before the assembly name, while full names never do (Mono.Cecil and the
        /// loader separate parameters and generic arguments with a bare <c>","</c>). So an entry
        /// can only equal a full name if it was written in the legacy form. This also migrates
        /// entries of custom stores.
        /// </remarks>
        private static bool IsFrozen(EvaluationResult result, HashSet<string> frozenViolations)
        {
            if (frozenViolations.Contains(result.EvaluatedObjectIdentifier.Identifier))
            {
                return true;
            }

            var legacyIdentifier = LegacyIdentifier(result);
            return legacyIdentifier != null && frozenViolations.Contains(legacyIdentifier);
        }

        /// <summary>
        /// The identifier the result would have had in a legacy store, if the result identifies
        /// its evaluated object in the form the built-in rules use:
        /// <list type="bullet">
        /// <item>for a type or member identified as <c>FullName, Assembly</c>, its full name;</item>
        /// <item>for an assembly identified by its simple name, its full assembly name.</item>
        /// </list>
        /// Otherwise <c>null</c>, and the result can only match a frozen entry exactly.
        /// </summary>
        /// <remarks>
        /// A legacy assembly entry contains <c>", Version="</c>, which a simple assembly name
        /// never does, so a new-form entry can't be mistaken for a legacy one.
        /// </remarks>
        private static string LegacyIdentifier(EvaluationResult result)
        {
            var identifier = result.EvaluatedObjectIdentifier.Identifier;
            switch (result.EvaluatedObject)
            {
                case ICanBeAnalyzed analyzedObject
                    when identifier
                        == analyzedObject.FullName + ", " + (analyzedObject.Assembly?.Name ?? ""):
                    return analyzedObject.FullName;
                case Assembly assembly when identifier == assembly.Name:
                    return assembly.FullName;
                default:
                    return null;
            }
        }

        private static EvaluationResult MarkAsPassed(EvaluationResult evaluationResult)
        {
            return new EvaluationResult(
                evaluationResult.EvaluatedObject,
                evaluationResult.EvaluatedObjectIdentifier,
                true,
                evaluationResult.Description,
                evaluationResult.ArchRule,
                evaluationResult.Architecture
            );
        }
    }
}

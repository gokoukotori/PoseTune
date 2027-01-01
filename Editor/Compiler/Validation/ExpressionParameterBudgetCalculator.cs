using System;
using System.Collections.Generic;
using System.Linq;

namespace Gokoukotori.PoseTune.Editor.Compiler.Validation
{
    internal readonly struct ExistingExpressionParameterSnapshot
    {
        public ExistingExpressionParameterSnapshot(
            string name,
            PoseTuneParameterValueType valueType,
            bool networkSynced,
            int bitWidth = 8)
        {
            Name = name ?? "";
            BitWidth = valueType == PoseTuneParameterValueType.Bool ? 1 : bitWidth;
            NetworkSynced = networkSynced;
        }

        public string Name { get; }
        public int BitWidth { get; }
        public bool NetworkSynced { get; }
    }

    internal readonly struct ExpressionParameterBudget
    {
        public ExpressionParameterBudget(
            int existingCount,
            int additionalCount,
            int existingSyncedCost,
            int additionalSyncedCost)
        {
            ExistingCount = existingCount;
            AdditionalCount = additionalCount;
            ExistingSyncedCost = existingSyncedCost;
            AdditionalSyncedCost = additionalSyncedCost;
        }

        public int ExistingCount { get; }
        public int AdditionalCount { get; }
        public int TotalCount => ExistingCount + AdditionalCount;
        public int ExistingSyncedCost { get; }
        public int AdditionalSyncedCost { get; }
        public int TotalSyncedCost => ExistingSyncedCost + AdditionalSyncedCost;
    }

    internal static class ExpressionParameterBudgetCalculator
    {
        public static ExpressionParameterBudget Calculate(
            IEnumerable<ExistingExpressionParameterSnapshot> existingParameters,
            IEnumerable<ParameterDefinition> generatedParameters)
        {
            var existing = (existingParameters ?? Enumerable.Empty<ExistingExpressionParameterSnapshot>())
                .GroupBy(parameter => parameter.Name, StringComparer.Ordinal)
                .Select(group => group.OrderByDescending(parameter => parameter.NetworkSynced)
                    .ThenByDescending(parameter => parameter.BitWidth).First())
                .ToList();
            var generatedByName = (generatedParameters ?? Enumerable.Empty<ParameterDefinition>())
                .Where(parameter => parameter != null && !parameter.AnimatorOnly && parameter.Name != null)
                .GroupBy(parameter => parameter.Name, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var existingNames = new HashSet<string>(existing.Select(parameter => parameter.Name), StringComparer.Ordinal);

            var existingSyncedCost = existing
                .Where(parameter => parameter.NetworkSynced)
                .Sum(parameter => parameter.BitWidth);

            var mergedExistingSyncedCost = existing.Sum(parameter =>
            {
                generatedByName.TryGetValue(parameter.Name, out var generated);
                // MA merges the sync flag with OR and only overrides an explicitly configured width.
                return parameter.NetworkSynced || generated?.NetworkSynced == true
                    ? generated?.UnsignedBitWidth ?? parameter.BitWidth
                    : 0;
            });

            var additionalParameters = generatedByName.Values
                .Where(parameter => parameter.SyncType != PoseTuneParameterSyncType.NotSynced &&
                                    !existingNames.Contains(parameter.Name))
                .ToList();
            var newSyncedCost = additionalParameters.Sum(parameter => parameter.SyncedCost);

            return new ExpressionParameterBudget(
                existing.Count,
                additionalParameters.Count,
                existingSyncedCost,
                mergedExistingSyncedCost - existingSyncedCost + newSyncedCost);
        }
    }
}

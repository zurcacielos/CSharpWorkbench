using PracticeDev.Cli.Models;

namespace PracticeDev.Cli.Services;

public sealed class JdAnalysisService
{
    public static JdCoverageReport Analyze(
        string jdName,
        JdMatrixDocument? matrix,
        CatalogDocument catalog,
        PracticeLogDocument log)
    {
        if (matrix is null || matrix.Requirements.Count == 0)
        {
            return new JdCoverageReport(
                JdName: jdName,
                HasMatrix: false,
                TotalRequirements: 0,
                CoveredRequirements: 0,
                PartialRequirements: 0,
                MissingRequirements: 0,
                RequiredDrillsCount: 0,
                PracticedDrillsCount: 0,
                RecallPassedDrillsCount: 0,
                WeightedCatalogCoveragePercent: 0,
                WeightedPracticedReadinessPercent: 0,
                Gaps: [],
                OrderedDrillIds: []);
        }

        var catalogIds = catalog.Drills
            .Select(d => d.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var totalWeight = matrix.Requirements.Sum(r => Math.Max(1, r.Weight));
        double catalogCoveragePoints = 0;
        double practicedReadinessPoints = 0;

        int covered = 0;
        int partial = 0;
        int missing = 0;
        var gaps = new List<JdRequirement>();
        var orderedDrillIds = new List<string>();
        var seenDrillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var req in matrix.Requirements.OrderByDescending(r => r.Weight))
        {
            var weight = Math.Max(1, req.Weight);
            var validDrillIds = req.DrillIds
                .Where(id => catalogIds.Contains(id))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var drillId in validDrillIds)
            {
                if (seenDrillIds.Add(drillId))
                {
                    orderedDrillIds.Add(drillId);
                }
            }

            var status = req.Status.Trim();
            if (status.Equals("Covered", StringComparison.OrdinalIgnoreCase))
            {
                covered++;
                catalogCoveragePoints += weight;
            }
            else if (status.Equals("Partial", StringComparison.OrdinalIgnoreCase))
            {
                partial++;
                catalogCoveragePoints += weight * 0.5;
                gaps.Add(req);
            }
            else
            {
                missing++;
                gaps.Add(req);
            }

            if (validDrillIds.Count > 0)
            {
                // Weight readiness by how many drills in this requirement reached recall/twist vs copy-only
                double reqDrillScore = 0;
                foreach (var drillId in validDrillIds)
                {
                    var progress = log.Entries.GetValueOrDefault(drillId);
                    var mastery = SpacedRepetitionService.GetMastery(progress);
                    reqDrillScore += mastery switch
                    {
                        MasteryLevel.Mastered => 1.0,
                        MasteryLevel.Learning => 0.75,
                        MasteryLevel.CopyOnly => 0.35,
                        _ => 0.0
                    };
                }

                var reqCompletionRatio = reqDrillScore / validDrillIds.Count;
                var coverageCap = status.Equals("Covered", StringComparison.OrdinalIgnoreCase) ? 1.0
                    : status.Equals("Partial", StringComparison.OrdinalIgnoreCase) ? 0.5
                    : 0.0;
                practicedReadinessPoints += weight * coverageCap * reqCompletionRatio;
            }
        }

        int practicedCount = orderedDrillIds.Count(id =>
            log.Entries.TryGetValue(id, out var p) && p.TotalReps > 0);
        int recallPassedCount = orderedDrillIds.Count(id =>
            log.Entries.TryGetValue(id, out var p) && (p.RecallReps > 0 || p.TwistReps > 0));

        return new JdCoverageReport(
            JdName: jdName,
            HasMatrix: true,
            TotalRequirements: matrix.Requirements.Count,
            CoveredRequirements: covered,
            PartialRequirements: partial,
            MissingRequirements: missing,
            RequiredDrillsCount: orderedDrillIds.Count,
            PracticedDrillsCount: practicedCount,
            RecallPassedDrillsCount: recallPassedCount,
            WeightedCatalogCoveragePercent: Math.Round(catalogCoveragePoints / totalWeight * 100.0, 1),
            WeightedPracticedReadinessPercent: Math.Round(practicedReadinessPoints / totalWeight * 100.0, 1),
            Gaps: gaps,
            OrderedDrillIds: orderedDrillIds);
    }
}

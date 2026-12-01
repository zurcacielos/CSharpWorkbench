using PracticeDev.Cli.Models;

namespace PracticeDev.Cli.Services;

public sealed record NextRecommendation(
    string Kind, // ActiveSession | Drill | JdGap | MapJd | AllCaughtUp
    string Reason,
    string SuggestedCommand,
    string? DrillId = null,
    string? GapArea = null,
    PracticeMode? RecommendedMode = null);

public sealed class SpacedRepetitionService
{
    private static readonly int[] IntervalDays = [1, 3, 7, 14, 30];

    public static PracticeMode ParseMode(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "copy" => PracticeMode.Copy,
            "twist" => PracticeMode.Twist,
            _ => PracticeMode.Recall
        };

    public static string FormatMode(PracticeMode mode) =>
        mode switch
        {
            PracticeMode.Copy => "copy",
            PracticeMode.Twist => "twist",
            _ => "recall"
        };

    public static MasteryLevel GetMastery(DrillProgress? progress)
    {
        if (progress is null || progress.TotalReps == 0)
        {
            return MasteryLevel.New;
        }

        if (progress.RecallReps == 0 && progress.TwistReps == 0)
        {
            return MasteryLevel.CopyOnly;
        }

        if (progress.RecallReps >= 2 || (progress.RecallReps >= 1 && progress.TwistReps >= 1))
        {
            return MasteryLevel.Mastered;
        }

        return MasteryLevel.Learning;
    }

    public static bool IsDue(DrillProgress? progress, DateTimeOffset nowUtc)
    {
        if (progress is null || progress.TotalReps == 0)
        {
            return false;
        }

        return progress.NextDueUtc is not null && progress.NextDueUtc.Value <= nowUtc;
    }

    public static void RecordSuccess(
        PracticeLogDocument log,
        string drillId,
        PracticeMode mode,
        int? durationSeconds,
        string? note,
        DateTimeOffset nowUtc)
    {
        if (!log.Entries.TryGetValue(drillId, out var progress))
        {
            progress = new DrillProgress();
            log.Entries[drillId] = progress;
        }

        switch (mode)
        {
            case PracticeMode.Copy:
                progress.CopyReps++;
                // Copy drills review next day to trigger closed-book recall
                progress.NextDueUtc = nowUtc.AddDays(1);
                break;

            case PracticeMode.Recall:
                progress.RecallReps++;
                progress.Streak++;
                progress.NextDueUtc = nowUtc.AddDays(GetIntervalDays(progress.Streak));
                break;

            case PracticeMode.Twist:
                progress.TwistReps++;
                progress.Streak++;
                progress.NextDueUtc = nowUtc.AddDays(GetIntervalDays(progress.Streak));
                break;
        }

        progress.LastPracticedUtc = nowUtc;

        if (durationSeconds is > 0)
        {
            progress.LastDurationSeconds = durationSeconds;
            if (progress.BestDurationSeconds is null || durationSeconds < progress.BestDurationSeconds)
            {
                progress.BestDurationSeconds = durationSeconds;
            }
        }

        if (!string.IsNullOrWhiteSpace(note))
        {
            progress.Notes.Add($"[{nowUtc:yyyy-MM-dd}] {note.Trim()}");
        }
    }

    public static NextRecommendation GetNextRecommendation(
        CatalogDocument catalog,
        PracticeLogDocument log,
        PracticeStateDocument state,
        JdCoverageReport? activeJdReport,
        DateTimeOffset nowUtc)
    {
        // 1. Finish active practice session first
        if (state.ActiveSession is not null)
        {
            return new NextRecommendation(
                Kind: "ActiveSession",
                Reason: $"Active {state.ActiveSession.Mode} session in progress for '{state.ActiveSession.DrillId}'.",
                SuggestedCommand: "pd check",
                DrillId: state.ActiveSession.DrillId);
        }

        // 2. If active JD exists without a generated matrix, prompt to map it first
        if (!string.IsNullOrWhiteSpace(state.ActiveJd) && activeJdReport is { HasMatrix: false })
        {
            return new NextRecommendation(
                Kind: "MapJd",
                Reason: $"Active JD '{state.ActiveJd}' has no matrix yet. Ask Antigravity IDE or Rider Air to generate jds/{state.ActiveJd}.matrix.local.json.",
                SuggestedCommand: $"pd jd gaps {state.ActiveJd}");
        }

        var drillById = catalog.Drills.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);

        // 3. Overdue drills inside active JD
        if (activeJdReport is { HasMatrix: true })
        {
            var overdueJdDrill = activeJdReport.OrderedDrillIds
                .Where(id => drillById.ContainsKey(id))
                .Select(id => (Id: id, Progress: log.Entries.GetValueOrDefault(id)))
                .Where(x => IsDue(x.Progress, nowUtc))
                .OrderBy(x => x.Progress!.NextDueUtc)
                .FirstOrDefault();

            if (overdueJdDrill.Id is not null)
            {
                var mode = overdueJdDrill.Progress!.RecallReps >= 2 ? PracticeMode.Twist : PracticeMode.Recall;
                var modeText = FormatMode(mode);
                return new NextRecommendation(
                    Kind: "Drill",
                    Reason: $"Overdue drill for active JD '{activeJdReport.JdName}' ({overdueJdDrill.Id}).",
                    SuggestedCommand: $"pd start {overdueJdDrill.Id} --mode {modeText}",
                    DrillId: overdueJdDrill.Id,
                    RecommendedMode: mode);
            }

            // 4. Unpracticed or copy-only drills inside active JD
            var unmasteredJdDrill = activeJdReport.OrderedDrillIds
                .Where(id => drillById.ContainsKey(id))
                .Select(id => (Id: id, Progress: log.Entries.GetValueOrDefault(id)))
                .FirstOrDefault(x => GetMastery(x.Progress) is MasteryLevel.New or MasteryLevel.CopyOnly);

            if (unmasteredJdDrill.Id is not null)
            {
                var mode = unmasteredJdDrill.Progress is null ? PracticeMode.Copy : PracticeMode.Recall;
                var modeText = FormatMode(mode);
                var reason = unmasteredJdDrill.Progress is null
                    ? $"Highest-weight unpracticed drill for active JD '{activeJdReport.JdName}'."
                    : $"Promote '{unmasteredJdDrill.Id}' from copy-drill to closed-book recall for active JD '{activeJdReport.JdName}'.";

                return new NextRecommendation(
                    Kind: "Drill",
                    Reason: reason,
                    SuggestedCommand: $"pd start {unmasteredJdDrill.Id} --mode {modeText}",
                    DrillId: unmasteredJdDrill.Id,
                    RecommendedMode: mode);
            }

            // 5. Missing JD gaps to implement
            var topGap = activeJdReport.Gaps
                .OrderByDescending(g => g.Weight)
                .FirstOrDefault();

            if (topGap is not null)
            {
                return new NextRecommendation(
                    Kind: "JdGap",
                    Reason: $"Active JD '{activeJdReport.JdName}' has a {topGap.Status.ToLowerInvariant()} gap: '{topGap.Area}' (weight {topGap.Weight}).",
                    SuggestedCommand: "pd jd gaps",
                    GapArea: topGap.Area);
            }
        }

        // 6. Overdue global drills
        var overdueGlobal = catalog.Drills
            .Select(d => (Drill: d, Progress: log.Entries.GetValueOrDefault(d.Id)))
            .Where(x => IsDue(x.Progress, nowUtc))
            .OrderBy(x => x.Progress!.NextDueUtc)
            .FirstOrDefault();

        if (overdueGlobal.Drill is not null)
        {
            var mode = overdueGlobal.Progress!.RecallReps >= 2 ? PracticeMode.Twist : PracticeMode.Recall;
            var modeText = FormatMode(mode);
            return new NextRecommendation(
                Kind: "Drill",
                Reason: $"Overdue spaced-repetition review for '{overdueGlobal.Drill.Title}'.",
                SuggestedCommand: $"pd start {overdueGlobal.Drill.Id} --mode {modeText}",
                DrillId: overdueGlobal.Drill.Id,
                RecommendedMode: mode);
        }

        // 7. Next unpracticed drill in catalog (prioritize Practical -> Refactoring -> EF -> Fundamentals -> EasyCS)
        var nextGlobal = catalog.Drills
            .OrderBy(d => GetCategoryPriority(d.Category))
            .ThenBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(d => GetMastery(log.Entries.GetValueOrDefault(d.Id)) is MasteryLevel.New or MasteryLevel.CopyOnly);

        if (nextGlobal is not null)
        {
            var progress = log.Entries.GetValueOrDefault(nextGlobal.Id);
            var mode = progress is null ? PracticeMode.Copy : PracticeMode.Recall;
            var modeText = FormatMode(mode);
            return new NextRecommendation(
                Kind: "Drill",
                Reason: $"Next unmastered catalog drill ({nextGlobal.Category}).",
                SuggestedCommand: $"pd start {nextGlobal.Id} --mode {modeText}",
                DrillId: nextGlobal.Id,
                RecommendedMode: mode);
        }

        return new NextRecommendation(
            Kind: "AllCaughtUp",
            Reason: "All catalog drills are practiced and none are due today. Run a constraint twist or mock interview.",
            SuggestedCommand: "pd drill list");
    }

    private static int GetIntervalDays(int streak)
    {
        var index = Math.Clamp(streak - 1, 0, IntervalDays.Length - 1);
        return IntervalDays[index];
    }

    private static int GetCategoryPriority(string category) =>
        category switch
        {
            "PracticalCSharpExercises" => 0,
            "Refactoring" => 1,
            "EF" => 2,
            "CSharpFundamentals" => 3,
            "EasyCSDataStructures" => 4,
            _ => 5
        };
}

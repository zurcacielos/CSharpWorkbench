namespace PracticeDev.Cli.Models;

public enum PracticeMode
{
    Copy,
    Recall,
    Twist
}

public enum MasteryLevel
{
    New,
    CopyOnly,
    Learning,
    Mastered
}

public sealed class PracticeLogDocument
{
    public string Version { get; set; } = "1.0";
    public Dictionary<string, DrillProgress> Entries { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class DrillProgress
{
    public int CopyReps { get; set; }
    public int RecallReps { get; set; }
    public int TwistReps { get; set; }
    public int Streak { get; set; }
    public DateTimeOffset? LastPracticedUtc { get; set; }
    public DateTimeOffset? NextDueUtc { get; set; }
    public int? LastDurationSeconds { get; set; }
    public int? BestDurationSeconds { get; set; }
    public List<string> Notes { get; set; } = [];

    public int TotalReps => CopyReps + RecallReps + TwistReps;
}

public sealed class PracticeStateDocument
{
    public string? ActiveJd { get; set; }
    public ActiveSession? ActiveSession { get; set; }
}

public sealed class ActiveSession
{
    public string DrillId { get; set; } = string.Empty;
    public string Mode { get; set; } = "recall";
    public string PracticeFile { get; set; } = string.Empty;
    public string PracticeTestFilter { get; set; } = string.Empty;
    public DateTimeOffset StartedAtUtc { get; set; }
}

public sealed class GlobalConfigDocument
{
    public string? DefaultWorkspace { get; set; }
    public string? EditorCommand { get; set; }
}

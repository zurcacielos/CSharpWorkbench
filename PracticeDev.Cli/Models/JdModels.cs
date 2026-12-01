namespace PracticeDev.Cli.Models;

public sealed class JdMatrixDocument
{
    public string JdName { get; set; } = string.Empty;
    public string SourceFile { get; set; } = string.Empty;
    public DateTimeOffset GeneratedAtUtc { get; set; }
    public List<JdRequirement> Requirements { get; set; } = [];
}

public sealed class JdRequirement
{
    public string Area { get; set; } = string.Empty;
    public string Priority { get; set; } = "Medium";
    public int Weight { get; set; } = 10;
    public string Status { get; set; } = "Missing"; // Covered | Partial | Missing
    public List<string> DrillIds { get; set; } = [];
    public string GapNotes { get; set; } = string.Empty;
}

public sealed record JdCoverageReport(
    string JdName,
    bool HasMatrix,
    int TotalRequirements,
    int CoveredRequirements,
    int PartialRequirements,
    int MissingRequirements,
    int RequiredDrillsCount,
    int PracticedDrillsCount,
    int RecallPassedDrillsCount,
    double WeightedCatalogCoveragePercent,
    double WeightedPracticedReadinessPercent,
    List<JdRequirement> Gaps,
    List<string> OrderedDrillIds);

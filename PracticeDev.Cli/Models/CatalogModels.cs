namespace PracticeDev.Cli.Models;

public sealed class CatalogDocument
{
    public string Version { get; set; } = "1.0";
    public string TestProject { get; set; } = "CSharpWorkbench.Tests/CSharpWorkbench.Tests.csproj";
    public List<DrillEntry> Drills { get; set; } = [];
}

public sealed class DrillEntry
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string File { get; set; } = string.Empty;
    public string TestFilter { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = [];
    public int EstimatedMinutes { get; set; } = 15;
    public PracticeContract? PracticeContract { get; set; }
}

public sealed class PracticeContract
{
    public string Kind { get; set; } = string.Empty;
    public string PracticeFile { get; set; } = string.Empty;
    public string PracticeTestFilter { get; set; } = string.Empty;
    public string TwistPrompt { get; set; } = string.Empty;
}

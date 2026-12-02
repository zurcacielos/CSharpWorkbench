using PracticeDev.Cli.Commands;
using PracticeDev.Cli.Models;
using PracticeDev.Cli.Services;

namespace PracticeDev.Cli.Tests;

public sealed class PracticeDevCliTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _workspace;
    private readonly string _outsideDir;
    private readonly string _globalConfigPath;

    public PracticeDevCliTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"practicedev-tests-{Guid.NewGuid():N}");
        _workspace = Path.Combine(_tempRoot, "workbench");
        _outsideDir = Path.Combine(_tempRoot, "unrelated-folder");
        _globalConfigPath = Path.Combine(_tempRoot, ".practicedev", "config.json");

        Directory.CreateDirectory(_workspace);
        Directory.CreateDirectory(_outsideDir);
        SeedSampleWorkspace(_workspace);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private sealed class FakeTestRunner(bool shouldPass, string output = "Passed!") : ITestRunner
    {
        public string? LastFilter { get; private set; }

        public TestRunResult RunTests(string workspaceRoot, string testProjectRelativePath, string filter)
        {
            LastFilter = filter;
            return new TestRunResult(shouldPass, shouldPass ? 0 : 1, output);
        }
    }

    private sealed class FakeFileOpener : IFileOpener
    {
        public string? LastPath { get; private set; }
        public int LastLine { get; private set; }
        public string? LastEditor { get; private set; }
        public int OpenCount { get; private set; }

        public FileOpenResult Open(string absoluteFilePath, int lineNumber, string? editorCommand)
        {
            OpenCount++;
            LastPath = absoluteFilePath;
            LastLine = lineNumber;
            LastEditor = editorCommand;
            return new FileOpenResult(true, $"Opened {absoluteFilePath}:{lineNumber}");
        }
    }

    private (int ExitCode, string StdOut, string StdErr) Invoke(
        string[] args,
        string? cwd = null,
        ITestRunner? testRunner = null,
        DateTimeOffset? now = null,
        IFileOpener? fileOpener = null)
    {
        var storage = new StorageService(_globalConfigPath);
        var locator = new WorkspaceLocator(
            storage,
            getCurrentDirectory: () => cwd ?? _workspace,
            getEnvironmentVariable: _ => null);

        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var app = new CliApplication(
            storage,
            locator,
            testRunner ?? new FakeTestRunner(true),
            clock: () => now ?? new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero),
            output: stdout,
            error: stderr,
            fileOpener: fileOpener);

        var code = app.Run(args);
        return (code, stdout.ToString(), stderr.ToString());
    }

    [Fact]
    public void InitAndStatus_WorksFromAnyDirectoryViaGlobalConfig()
    {
        var initResult = Invoke(["init", _workspace], cwd: _outsideDir);
        Assert.Equal(0, initResult.ExitCode);
        Assert.Contains("Saved default workspace", initResult.StdOut);

        var statusResult = Invoke(["status"], cwd: _outsideDir);
        Assert.Equal(0, statusResult.ExitCode);
        Assert.Contains(_workspace, statusResult.StdOut);
        Assert.Contains("Catalog drills : 0/2 practiced", statusResult.StdOut);
        Assert.Contains("pd start refactoring-dependency-injection --mode copy", statusResult.StdOut);
    }

    [Fact]
    public void SwitchingJds_PreservesAllPracticeProgressAcrossTargets()
    {
        var jdAPath = Path.Combine(_tempRoot, "company-a.md");
        var jdBPath = Path.Combine(_tempRoot, "company-b.md");
        File.WriteAllText(jdAPath, "Need DI and EF Core");
        File.WriteAllText(jdBPath, "Need DI and React");

        Assert.Equal(0, Invoke(["jd", "add", "company-a", jdAPath]).ExitCode);
        Assert.Equal(0, Invoke(["jd", "add", "company-b", jdBPath]).ExitCode);

        var storage = new StorageService(_globalConfigPath);
        storage.SaveJdMatrix(_workspace, "company-a", new JdMatrixDocument
        {
            JdName = "company-a",
            SourceFile = "jds/company-a.local.md",
            GeneratedAtUtc = DateTimeOffset.UtcNow,
            Requirements =
            [
                new JdRequirement { Area = "DI & SOLID", Priority = "High", Weight = 60, Status = "Covered", DrillIds = ["refactoring-dependency-injection"] },
                new JdRequirement { Area = "EF Core", Priority = "High", Weight = 40, Status = "Covered", DrillIds = ["ef-n-plus-one"] }
            ]
        });
        storage.SaveJdMatrix(_workspace, "company-b", new JdMatrixDocument
        {
            JdName = "company-b",
            SourceFile = "jds/company-b.local.md",
            GeneratedAtUtc = DateTimeOffset.UtcNow,
            Requirements =
            [
                new JdRequirement { Area = "DI & SOLID", Priority = "High", Weight = 50, Status = "Covered", DrillIds = ["refactoring-dependency-injection"] },
                new JdRequirement { Area = "GraphQL API", Priority = "Medium", Weight = 50, Status = "Missing", DrillIds = [], GapNotes = "No GraphQL drill yet" }
            ]
        });

        // Practice DI while company-b is active
        Assert.Equal(0, Invoke(["log", "refactoring-dependency-injection", "--mode", "recall"]).ExitCode);
        Assert.Equal(0, Invoke(["log", "refactoring-dependency-injection", "--mode", "recall"]).ExitCode);

        // Switch to company-a: DI mastery must already count toward company-a readiness
        Assert.Equal(0, Invoke(["jd", "use", "company-a"]).ExitCode);
        var statusA = Invoke(["status"]);
        Assert.Equal(0, statusA.ExitCode);
        Assert.Contains("Active JD Coverage (company-a)", statusA.StdOut);
        Assert.Contains("Practice readiness: 60.0%", statusA.StdOut);
        Assert.Contains("pd start ef-n-plus-one --mode copy", statusA.StdOut);

        // Switch back to company-b: readiness still reflects mastered DI + shows GraphQL gap
        Assert.Equal(0, Invoke(["jd", "use", "company-b"]).ExitCode);
        var statusB = Invoke(["status"]);
        Assert.Equal(0, statusB.ExitCode);
        Assert.Contains("Active JD Coverage (company-b)", statusB.StdOut);
        Assert.Contains("Practice readiness: 50.0%", statusB.StdOut);
        Assert.Contains("GraphQL API", statusB.StdOut);
    }

    [Fact]
    public void StartCheckClean_LogsRepAdvancesDueDateAndPreservesHistory()
    {
        var startTime = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var endTime = startTime.AddMinutes(6);

        var startRes = Invoke(["start", "refactoring-dependency-injection", "--mode", "recall"], now: startTime);
        Assert.Equal(0, startRes.ExitCode);

        var practicePath = Path.Combine(_workspace, "CSharpWorkbench.Tests", "Refactoring", "DependencyInjectionPractice.local.cs");
        Assert.True(File.Exists(practicePath));

        // Failing check does not record rep or clear active session
        var failRunner = new FakeTestRunner(false, "Assertion failed");
        var failCheck = Invoke(["check"], testRunner: failRunner, now: endTime);
        Assert.Equal(1, failCheck.ExitCode);
        Assert.Equal("DependencyInjectionPracticeTests", failRunner.LastFilter);

        // Passing check logs rep, records duration, clears session
        var passRunner = new FakeTestRunner(true, "Passed 3 tests");
        var passCheck = Invoke(["check", "--note", "Guarded null in constructor"], testRunner: passRunner, now: endTime);
        Assert.Equal(0, passCheck.ExitCode);
        Assert.Contains("PASSED - logged recall rep", passCheck.StdOut);
        Assert.Contains("6m 0s", passCheck.StdOut);

        // Clean removes stub file but preserves practice log
        var cleanRes = Invoke(["clean", "--all"]);
        Assert.Equal(0, cleanRes.ExitCode);
        Assert.False(File.Exists(practicePath));

        var storage = new StorageService(_globalConfigPath);
        var log = storage.LoadPracticeLog(_workspace);
        Assert.True(log.Entries.TryGetValue("refactoring-dependency-injection", out var progress));
        Assert.Equal(1, progress.RecallReps);
        Assert.Equal(360, progress.BestDurationSeconds);
        Assert.Equal(startTime.AddMinutes(6).AddDays(1), progress.NextDueUtc);
    }

    [Fact]
    public void CatalogValidate_DetectsValidAndMissingFiles()
    {
        var ok = Invoke(["catalog", "validate"]);
        Assert.Equal(0, ok.ExitCode);
        Assert.Contains("Catalog valid: 2 drills verified", ok.StdOut);

        File.Delete(Path.Combine(_workspace, "CSharpWorkbench.Tests", "EF", "NPlusOneEfTest.cs"));
        var broken = Invoke(["catalog", "validate"]);
        Assert.Equal(1, broken.ExitCode);
        Assert.Contains("references missing file", broken.StdErr);
    }

    [Fact]
    public void DrillListCurrentAndPractice_ResumeUnfinishedWithoutOverwritingAndAdvanceOnFinish()
    {
        // `pd drill list` lists all catalog drills
        var listRes = Invoke(["drill", "list"]);
        Assert.Equal(0, listRes.ExitCode);
        Assert.Contains("refactoring-dependency-injection", listRes.StdOut);
        Assert.Contains("ef-n-plus-one", listRes.StdOut);

        // `pd drill` / `pd current` when idle is read-only and shows next recommendation
        var idleCurrent = Invoke(["drill"]);
        Assert.Equal(0, idleCurrent.ExitCode);
        Assert.Contains("No active unfinished drill", idleCurrent.StdOut);
        Assert.Contains("refactoring-dependency-injection", idleCurrent.StdOut);

        var practiceFile = Path.Combine(_workspace, "CSharpWorkbench.Tests", "Refactoring", "DependencyInjectionPractice.local.cs");
        Assert.False(File.Exists(practiceFile));

        // `pd practice` with no arguments starts the next recommended drill (copy mode on first rep)
        var firstStart = Invoke(["practice"]);
        Assert.Equal(0, firstStart.ExitCode);
        Assert.Contains("Started drill : refactoring-dependency-injection", firstStart.StdOut);
        Assert.Contains("Mode          : copy", firstStart.StdOut);
        Assert.True(File.Exists(practiceFile));

        // Simulate user edits inside the generated stub
        File.AppendAllText(practiceFile, "// USER_EDIT_MARKER");

        // Re-running `pd practice` resumes the unfinished drill WITHOUT overwriting edits
        var resume = Invoke(["practice"]);
        Assert.Equal(0, resume.ExitCode);
        Assert.Contains("Resuming unfinished drill: refactoring-dependency-injection", resume.StdOut);
        Assert.Contains("// USER_EDIT_MARKER", File.ReadAllText(practiceFile));

        // `pd current` shows the active unfinished drill
        var activeCurrent = Invoke(["current"]);
        Assert.Equal(0, activeCurrent.ExitCode);
        Assert.Contains("Current drill : refactoring-dependency-injection", activeCurrent.StdOut);

        // Finish active drill via `pd check`
        Assert.Equal(0, Invoke(["check"], testRunner: new FakeTestRunner(true)).ExitCode);

        // Next `pd start` (with no ID) promotes same drill to closed-book recall
        var nextStart = Invoke(["start"]);
        Assert.Equal(0, nextStart.ExitCode);
        Assert.Contains("Started drill : refactoring-dependency-injection", nextStart.StdOut);
        Assert.Contains("Mode          : recall", nextStart.StdOut);
    }

    [Fact]
    public void ConfigOpenAndClickablePathLine_OpensAtFirstTodoLine()
    {
        var opener = new FakeFileOpener();

        var cfgSet = Invoke(["config", "editor", "rider"]);
        Assert.Equal(0, cfgSet.ExitCode);
        Assert.Contains("Saved editor command: rider", cfgSet.StdOut);

        var startOpen = Invoke(["practice", "--open"], fileOpener: opener);
        Assert.Equal(0, startOpen.ExitCode);

        var practiceFile = Path.Combine(_workspace, "CSharpWorkbench.Tests", "Refactoring", "DependencyInjectionPractice.local.cs");
        var expectedTodoLine = PracticeStubGenerator.FindFirstTodoLine(practiceFile);
        Assert.True(expectedTodoLine > 1);
        Assert.Contains($"{practiceFile}:{expectedTodoLine}", startOpen.StdOut);
        Assert.Equal(1, opener.OpenCount);
        Assert.Equal(practiceFile, opener.LastPath);
        Assert.Equal(expectedTodoLine, opener.LastLine);
        Assert.Equal("rider", opener.LastEditor);

        var openCmd = Invoke(["open"], fileOpener: opener);
        Assert.Equal(0, openCmd.ExitCode);
        Assert.Equal(2, opener.OpenCount);

        var cfgClear = Invoke(["config", "editor", "clear"]);
        Assert.Equal(0, cfgClear.ExitCode);
        Assert.Contains("Cleared editor command", cfgClear.StdOut);
    }

    private static void SeedSampleWorkspace(string workspaceRoot)
    {
        Directory.CreateDirectory(Path.Combine(workspaceRoot, "CSharpWorkbench.Tests", "Refactoring"));
        Directory.CreateDirectory(Path.Combine(workspaceRoot, "CSharpWorkbench.Tests", "EF"));

        File.WriteAllText(Path.Combine(workspaceRoot, "CSharpWorkbench.Tests", "Refactoring", "DependencyInjectionTest.cs"), "// ref");
        File.WriteAllText(Path.Combine(workspaceRoot, "CSharpWorkbench.Tests", "EF", "NPlusOneEfTest.cs"), "// ref");

        var catalogJson = """
            {
              "version": "1.0",
              "testProject": "CSharpWorkbench.Tests/CSharpWorkbench.Tests.csproj",
              "drills": [
                {
                  "id": "refactoring-dependency-injection",
                  "title": "Extract Interface and Apply DI",
                  "category": "Refactoring",
                  "file": "CSharpWorkbench.Tests/Refactoring/DependencyInjectionTest.cs",
                  "testFilter": "DependencyInjectionTest",
                  "tags": ["di", "solid"],
                  "estimatedMinutes": 15,
                  "practiceContract": {
                    "kind": "DependencyInjectionBase",
                    "practiceFile": "CSharpWorkbench.Tests/Refactoring/DependencyInjectionPractice.local.cs",
                    "practiceTestFilter": "DependencyInjectionPracticeTests",
                    "twistPrompt": "Add validation and logging."
                  }
                },
                {
                  "id": "ef-n-plus-one",
                  "title": "Fix N+1 Query Problem in EF Core",
                  "category": "EF",
                  "file": "CSharpWorkbench.Tests/EF/NPlusOneEfTest.cs",
                  "testFilter": "NPlusOneEfTest",
                  "tags": ["ef-core", "sql"],
                  "estimatedMinutes": 15
                }
              ]
            }
            """;

        File.WriteAllText(Path.Combine(workspaceRoot, "catalog.json"), catalogJson);
    }
}

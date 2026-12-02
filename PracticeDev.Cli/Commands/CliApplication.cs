using PracticeDev.Cli.Models;
using PracticeDev.Cli.Services;

namespace PracticeDev.Cli.Commands;

public sealed class CliApplication
{
    private readonly StorageService _storage;
    private readonly WorkspaceLocator _locator;
    private readonly ITestRunner _testRunner;
    private readonly IFileOpener _fileOpener;
    private readonly Func<DateTimeOffset> _clock;
    private readonly TextWriter _out;
    private readonly TextWriter _err;

    public CliApplication(
        StorageService storage,
        WorkspaceLocator locator,
        ITestRunner testRunner,
        Func<DateTimeOffset>? clock = null,
        TextWriter? output = null,
        TextWriter? error = null,
        IFileOpener? fileOpener = null)
    {
        _storage = storage;
        _locator = locator;
        _testRunner = testRunner;
        _fileOpener = fileOpener ?? new SystemFileOpener();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _out = output ?? Console.Out;
        _err = error ?? Console.Error;
    }

    public int Run(string[] rawArgs)
    {
        var (args, explicitWorkspace) = ExtractWorkspaceOption(rawArgs);
        if (args.Count == 0)
        {
            return RunStatus(explicitWorkspace);
        }

        var command = args[0].ToLowerInvariant();
        var rest = args.Skip(1).ToList();

        try
        {
            return command switch
            {
                "help" or "-h" or "--help" => RunHelp(),
                "init" => RunInit(rest, explicitWorkspace),
                "config" => RunConfig(rest),
                "status" => RunStatus(explicitWorkspace),
                "current" => RunCurrent(explicitWorkspace),
                "next" => RunNext(explicitWorkspace),
                "drill" => RunDrill(rest, explicitWorkspace),
                "list" => RunList(rest, explicitWorkspace),
                "practice" => RunPractice(rest, explicitWorkspace),
                "open" => RunOpen(explicitWorkspace),
                "jd" => RunJd(rest, explicitWorkspace),
                "start" => RunStart(rest, explicitWorkspace),
                "check" or "verify" => RunCheck(rest, explicitWorkspace),
                "log" => RunLog(rest, explicitWorkspace),
                "clean" => RunClean(rest, explicitWorkspace),
                "catalog" => RunCatalog(rest, explicitWorkspace),
                _ => UnknownCommand(command)
            };
        }
        catch (Exception ex)
        {
            _err.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    private int RunHelp()
    {
        _out.WriteLine("PracticeDev CLI (pd) - Senior C#/.NET Interview Workbench");
        _out.WriteLine("=========================================================");
        _out.WriteLine();
        _out.WriteLine("Usage: pd <command> [options]");
        _out.WriteLine();
        _out.WriteLine("Core Commands:");
        _out.WriteLine("  pd init [path]                           Save workbench path globally so 'pd' works from any folder");
        _out.WriteLine("  pd config [editor <cmd|clear>]           Show or set preferred editor command for 'pd open' / '--open'");
        _out.WriteLine("  pd status                                Show global progress, active JD coverage, and next command");
        _out.WriteLine("  pd current                               Show current unfinished drill (or next recommended drill, read-only)");
        _out.WriteLine("  pd next                                  Show only the single highest-priority next action (read-only)");
        _out.WriteLine("  pd drill                                 Alias for 'pd current' (read-only)");
        _out.WriteLine("  pd drill list [--due] [--jd] [--category <c>] [--tag <t>]");
        _out.WriteLine("                                           List drills with copy/recall/twist reps and due status (alias: pd list)");
        _out.WriteLine();
        _out.WriteLine("Practice Loop:");
        _out.WriteLine("  pd practice [--mode copy|recall|twist] [--open]");
        _out.WriteLine("                                           Resume active unfinished drill, or auto-start the next recommended drill");
        _out.WriteLine("  pd start [drill-id] [--mode copy|recall|twist] [--open]");
        _out.WriteLine("                                           Start/reset a specific drill stub (or auto-pick next if ID omitted)");
        _out.WriteLine("  pd open                                  Open active practice file in configured editor at first TODO line");
        _out.WriteLine("  pd check [drill-id] [--note \"...\"]       Run practice tests and record rep + next due date on pass");
        _out.WriteLine("  pd log <drill-id> [--mode copy|recall|twist] [--minutes <n>] [--note \"...\"]");
        _out.WriteLine("                                           Record a manual/whiteboard rep without running a stub");
        _out.WriteLine("  pd clean [drill-id | --all]              Remove temporary *Practice.local.cs files (keeps history)");
        _out.WriteLine();
        _out.WriteLine("Multi-JD Management (no git branch switching required):");
        _out.WriteLine("  pd jd list                               List all JDs with catalog coverage and practiced readiness");
        _out.WriteLine("  pd jd add <name> <file-path>             Register a JD in jds/<name>.local.md and set it active");
        _out.WriteLine("  pd jd use <name>                         Switch active JD without losing any practice progress");
        _out.WriteLine("  pd jd gaps [name]                        Show missing/partial JD requirements + IDE agent prompt");
        _out.WriteLine();
        _out.WriteLine("Maintenance:");
        _out.WriteLine("  pd catalog validate                      Verify every catalog.json entry points to a valid file");
        _out.WriteLine();
        _out.WriteLine("Global Options:");
        _out.WriteLine("  --workspace <path>                       Override detected workbench directory");
        return 0;
    }

    private int RunInit(List<string> args, string? explicitWorkspace)
    {
        var candidate = args.Count > 0 ? args[0] : explicitWorkspace ?? Directory.GetCurrentDirectory();
        var fullPath = Path.GetFullPath(candidate);

        if (!WorkspaceLocator.IsValidWorkspace(fullPath))
        {
            _err.WriteLine($"Error: '{fullPath}' does not contain {WorkspaceLocator.CatalogFileName}.");
            _err.WriteLine("Run `pd init` from inside the CSharpWorkbench repository, or pass the repo path.");
            return 1;
        }

        var config = _storage.LoadGlobalConfig();
        config.DefaultWorkspace = fullPath;
        _storage.SaveGlobalConfig(config);

        _out.WriteLine($"Saved default workspace: {fullPath}");
        _out.WriteLine($"Global config file: {_storage.GlobalConfigPath}");
        _out.WriteLine("You can now run `pd status` from any folder.");
        return 0;
    }

    private int RunStatus(string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var now = _clock();
        var catalog = _storage.LoadCatalog(workspace);
        var log = _storage.LoadPracticeLog(workspace);
        var state = _storage.LoadPracticeState(workspace);

        var totalDrills = catalog.Drills.Count;
        var practicedDrills = catalog.Drills.Count(d => log.Entries.TryGetValue(d.Id, out var p) && p.TotalReps > 0);
        var recallDrills = catalog.Drills.Count(d => log.Entries.TryGetValue(d.Id, out var p) && (p.RecallReps > 0 || p.TwistReps > 0));
        var masteredDrills = catalog.Drills.Count(d => SpacedRepetitionService.GetMastery(log.Entries.GetValueOrDefault(d.Id)) == MasteryLevel.Mastered);
        var dueDrills = catalog.Drills.Count(d => SpacedRepetitionService.IsDue(log.Entries.GetValueOrDefault(d.Id), now));
        var totalReps = log.Entries.Values.Sum(e => e.TotalReps);

        JdCoverageReport? activeJdReport = null;
        if (!string.IsNullOrWhiteSpace(state.ActiveJd))
        {
            var matrix = _storage.LoadJdMatrix(workspace, state.ActiveJd);
            activeJdReport = JdAnalysisService.Analyze(state.ActiveJd, matrix, catalog, log);
        }

        _out.WriteLine("PracticeDev Status");
        _out.WriteLine("==================");
        _out.WriteLine($"Workspace : {workspace}");
        _out.WriteLine($"Active JD : {(string.IsNullOrWhiteSpace(state.ActiveJd) ? "(none - run `pd jd add <name> <file>`)" : state.ActiveJd)}");
        _out.WriteLine();

        var practicedPct = totalDrills == 0 ? 0 : Math.Round(practicedDrills * 100.0 / totalDrills, 1);
        var recallPct = totalDrills == 0 ? 0 : Math.Round(recallDrills * 100.0 / totalDrills, 1);
        _out.WriteLine("Global Progress:");
        _out.WriteLine($"  Catalog drills : {practicedDrills}/{totalDrills} practiced ({practicedPct}%) | {recallDrills}/{totalDrills} recalled ({recallPct}%) | {masteredDrills} mastered");
        _out.WriteLine($"  Total reps     : {totalReps} | Due today: {dueDrills}");
        _out.WriteLine();

        if (activeJdReport is not null)
        {
            _out.WriteLine($"Active JD Coverage ({activeJdReport.JdName}):");
            if (!activeJdReport.HasMatrix)
            {
                _out.WriteLine($"  Matrix not generated yet (expected jds/{activeJdReport.JdName}.matrix.local.json).");
                _out.WriteLine($"  Run `pd jd gaps {activeJdReport.JdName}` for the Antigravity IDE / Rider Air prompt.");
            }
            else
            {
                _out.WriteLine($"  Requirements      : {activeJdReport.CoveredRequirements} Covered, {activeJdReport.PartialRequirements} Partial, {activeJdReport.MissingRequirements} Missing (total {activeJdReport.TotalRequirements})");
                _out.WriteLine($"  Catalog coverage  : {activeJdReport.WeightedCatalogCoveragePercent:0.0}% (weighted)");
                _out.WriteLine($"  Practice readiness: {activeJdReport.WeightedPracticedReadinessPercent:0.0}% (weighted) | Drills: {activeJdReport.PracticedDrillsCount}/{activeJdReport.RequiredDrillsCount} practiced, {activeJdReport.RecallPassedDrillsCount}/{activeJdReport.RequiredDrillsCount} recalled");

                if (activeJdReport.Gaps.Count > 0)
                {
                    _out.WriteLine("  Top JD Gaps:");
                    foreach (var gap in activeJdReport.Gaps.OrderByDescending(g => g.Weight).Take(3))
                    {
                        _out.WriteLine($"    - [{gap.Status}] {gap.Area} (weight {gap.Weight})");
                    }
                }
            }

            _out.WriteLine();
        }

        if (state.ActiveSession is not null)
        {
            var elapsed = now - state.ActiveSession.StartedAtUtc;
            var absFile = Path.Combine(workspace, state.ActiveSession.PracticeFile.Replace('/', Path.DirectorySeparatorChar));
            _out.WriteLine("Active Session:");
            _out.WriteLine($"  Drill   : {state.ActiveSession.DrillId} (mode: {state.ActiveSession.Mode})");
            _out.WriteLine($"  File    : {PracticeStubGenerator.FormatClickablePath(absFile)}");
            _out.WriteLine($"  Elapsed : {(int)Math.Max(0, elapsed.TotalMinutes)}m {Math.Max(0, elapsed.Seconds)}s");
            _out.WriteLine();
        }

        var next = SpacedRepetitionService.GetNextRecommendation(catalog, log, state, activeJdReport, now);
        _out.WriteLine("Next Action:");
        _out.WriteLine($"  Why : {next.Reason}");
        _out.WriteLine($"  Run : {next.SuggestedCommand}");
        if (next.Kind == "Drill")
        {
            _out.WriteLine("  Tip : Or simply run `pd practice` to start it without typing the drill ID.");
        }
        return 0;
    }

    private int RunConfig(List<string> args)
    {
        var config = _storage.LoadGlobalConfig();

        if (args.Count == 0)
        {
            _out.WriteLine($"Config file       : {_storage.GlobalConfigPath}");
            _out.WriteLine($"Default workspace : {config.DefaultWorkspace ?? "(not set - run `pd init`)"}");
            _out.WriteLine($"Editor command    : {config.EditorCommand ?? "(OS default - set via `pd config editor rider` or `pd config editor antigravity`)"}");
            return 0;
        }

        if (args[0].Equals("editor", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Count < 2)
            {
                _out.WriteLine($"Editor command: {config.EditorCommand ?? "(OS default)"}");
                return 0;
            }

            var value = string.Join(" ", args.Skip(1)).Trim();
            if (value.Equals("clear", StringComparison.OrdinalIgnoreCase) || value.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                config.EditorCommand = null;
                _storage.SaveGlobalConfig(config);
                _out.WriteLine("Cleared editor command. `pd open` will use the OS default handler.");
                return 0;
            }

            config.EditorCommand = value;
            _storage.SaveGlobalConfig(config);
            _out.WriteLine($"Saved editor command: {config.EditorCommand}");
            _out.WriteLine("Run `pd practice --open` or `pd open` to open the active practice file directly.");
            return 0;
        }

        return UnknownCommand($"config {args[0]}");
    }

    private int RunOpen(string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var state = _storage.LoadPracticeState(workspace);
        if (state.ActiveSession is null)
        {
            _err.WriteLine("No active practice drill to open. Run `pd practice --open` to start one.");
            return 1;
        }

        var absFile = Path.Combine(workspace, state.ActiveSession.PracticeFile.Replace('/', Path.DirectorySeparatorChar));
        return OpenPracticeFile(absFile);
    }

    private int OpenPracticeFile(string absolutePath)
    {
        var line = PracticeStubGenerator.FindFirstTodoLine(absolutePath);
        var config = _storage.LoadGlobalConfig();
        var result = _fileOpener.Open(absolutePath, line, config.EditorCommand);
        if (result.Launched)
        {
            _out.WriteLine(result.Message);
            return 0;
        }

        _err.WriteLine(result.Message);
        return 1;
    }

    private int RunDrill(List<string> args, string? explicitWorkspace)
    {
        if (args.Count == 0)
        {
            return RunCurrent(explicitWorkspace);
        }

        var sub = args[0].ToLowerInvariant();
        var rest = args.Skip(1).ToList();

        return sub switch
        {
            "list" => RunList(rest, explicitWorkspace),
            "current" => RunCurrent(explicitWorkspace),
            "next" => RunNext(explicitWorkspace),
            _ => UnknownCommand($"drill {sub}")
        };
    }

    private int RunCurrent(string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var now = _clock();
        var catalog = _storage.LoadCatalog(workspace);
        var state = _storage.LoadPracticeState(workspace);

        if (state.ActiveSession is not null)
        {
            var drill = catalog.Drills.FirstOrDefault(d =>
                d.Id.Equals(state.ActiveSession.DrillId, StringComparison.OrdinalIgnoreCase));
            var absFile = Path.Combine(workspace, state.ActiveSession.PracticeFile.Replace('/', Path.DirectorySeparatorChar));
            var elapsed = now - state.ActiveSession.StartedAtUtc;

            _out.WriteLine($"Current drill : {state.ActiveSession.DrillId}{(drill is not null ? $" - {drill.Title}" : string.Empty)}");
            _out.WriteLine($"Mode          : {state.ActiveSession.Mode}");
            _out.WriteLine($"Practice file : {PracticeStubGenerator.FormatClickablePath(absFile)}");
            _out.WriteLine($"Elapsed       : {(int)Math.Max(0, elapsed.TotalMinutes)}m {Math.Max(0, elapsed.Seconds)}s");
            if (state.ActiveSession.Mode.Equals("copy", StringComparison.OrdinalIgnoreCase) && drill is not null)
            {
                _out.WriteLine($"Reference file: {Path.Combine(workspace, drill.File.Replace('/', Path.DirectorySeparatorChar))}");
            }
            _out.WriteLine();
            _out.WriteLine("When done, run:");
            _out.WriteLine("  pd check");
            return 0;
        }

        _out.WriteLine("No active unfinished drill.");
        return RunNext(explicitWorkspace);
    }

    private int RunNext(string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var now = _clock();
        var catalog = _storage.LoadCatalog(workspace);
        var log = _storage.LoadPracticeLog(workspace);
        var state = _storage.LoadPracticeState(workspace);

        JdCoverageReport? activeJdReport = null;
        if (!string.IsNullOrWhiteSpace(state.ActiveJd))
        {
            var matrix = _storage.LoadJdMatrix(workspace, state.ActiveJd);
            activeJdReport = JdAnalysisService.Analyze(state.ActiveJd, matrix, catalog, log);
        }

        var next = SpacedRepetitionService.GetNextRecommendation(catalog, log, state, activeJdReport, now);
        _out.WriteLine($"Next [{next.Kind}]: {next.Reason}");
        _out.WriteLine($"Command: {next.SuggestedCommand}");
        if (next.Kind == "Drill")
        {
            _out.WriteLine("Shortcut: pd practice");
        }
        return 0;
    }

    private int RunPractice(List<string> args, string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var shouldOpen = args.Any(a => a.Equals("--open", StringComparison.OrdinalIgnoreCase));
        var now = _clock();
        var catalog = _storage.LoadCatalog(workspace);
        var log = _storage.LoadPracticeLog(workspace);
        var state = _storage.LoadPracticeState(workspace);

        // If an unfinished session already exists, resume it without overwriting user edits
        if (state.ActiveSession is not null)
        {
            var activeDrill = catalog.Drills.FirstOrDefault(d =>
                d.Id.Equals(state.ActiveSession.DrillId, StringComparison.OrdinalIgnoreCase));
            var absFile = Path.Combine(workspace, state.ActiveSession.PracticeFile.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(absFile) && activeDrill is not null)
            {
                var mode = SpacedRepetitionService.ParseMode(state.ActiveSession.Mode);
                PracticeStubGenerator.Generate(workspace, activeDrill, mode);
                _out.WriteLine($"Regenerated missing practice file for active drill '{activeDrill.Id}'.");
            }
            else
            {
                _out.WriteLine($"Resuming unfinished drill: {state.ActiveSession.DrillId}{(activeDrill is not null ? $" - {activeDrill.Title}" : string.Empty)}");
            }

            var elapsed = now - state.ActiveSession.StartedAtUtc;
            _out.WriteLine($"Mode          : {state.ActiveSession.Mode}");
            _out.WriteLine($"Practice file : {PracticeStubGenerator.FormatClickablePath(absFile)}");
            _out.WriteLine($"Elapsed       : {(int)Math.Max(0, elapsed.TotalMinutes)}m {Math.Max(0, elapsed.Seconds)}s");
            if (state.ActiveSession.Mode.Equals("copy", StringComparison.OrdinalIgnoreCase) && activeDrill is not null)
            {
                _out.WriteLine($"Reference file: {Path.Combine(workspace, activeDrill.File.Replace('/', Path.DirectorySeparatorChar))}");
            }
            if (shouldOpen)
            {
                OpenPracticeFile(absFile);
            }
            _out.WriteLine();
            _out.WriteLine("When done, run:");
            _out.WriteLine("  pd check");
            _out.WriteLine($"(To reset this stub from scratch, run: pd start {state.ActiveSession.DrillId} --mode {state.ActiveSession.Mode})");
            return 0;
        }

        JdCoverageReport? activeJdReport = null;
        if (!string.IsNullOrWhiteSpace(state.ActiveJd))
        {
            var matrix = _storage.LoadJdMatrix(workspace, state.ActiveJd);
            activeJdReport = JdAnalysisService.Analyze(state.ActiveJd, matrix, catalog, log);
        }

        var next = SpacedRepetitionService.GetNextRecommendation(catalog, log, state, activeJdReport, now);
        if (next.Kind != "Drill" || string.IsNullOrWhiteSpace(next.DrillId))
        {
            _out.WriteLine($"Next [{next.Kind}]: {next.Reason}");
            _out.WriteLine($"Run: {next.SuggestedCommand}");
            return 0;
        }

        var explicitModeRaw = GetOptionValue(args, "--mode");
        var modeToUse = !string.IsNullOrWhiteSpace(explicitModeRaw)
            ? SpacedRepetitionService.ParseMode(explicitModeRaw)
            : next.RecommendedMode ?? PracticeMode.Recall;

        return StartSpecificDrill(workspace, catalog, next.DrillId, modeToUse, shouldOpen);
    }

    private int RunList(List<string> args, string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        bool onlyDue = args.Any(a => a.Equals("--due", StringComparison.OrdinalIgnoreCase));
        bool onlyActiveJd = args.Any(a => a.Equals("--jd", StringComparison.OrdinalIgnoreCase));
        string? category = GetOptionValue(args, "--category");
        string? tag = GetOptionValue(args, "--tag");

        var now = _clock();
        var catalog = _storage.LoadCatalog(workspace);
        var log = _storage.LoadPracticeLog(workspace);
        var state = _storage.LoadPracticeState(workspace);

        IEnumerable<DrillEntry> drills = catalog.Drills;

        if (onlyActiveJd)
        {
            if (string.IsNullOrWhiteSpace(state.ActiveJd))
            {
                _err.WriteLine("No active JD selected. Run `pd jd list` or `pd jd add <name> <file>`.");
                return 1;
            }

            var matrix = _storage.LoadJdMatrix(workspace, state.ActiveJd);
            var report = JdAnalysisService.Analyze(state.ActiveJd, matrix, catalog, log);
            var jdSet = report.OrderedDrillIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
            drills = drills.Where(d => jdSet.Contains(d.Id));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            drills = drills.Where(d => d.Category.Contains(category, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(tag))
        {
            drills = drills.Where(d => d.Tags.Any(t => t.Equals(tag, StringComparison.OrdinalIgnoreCase)));
        }

        if (onlyDue)
        {
            drills = drills.Where(d => SpacedRepetitionService.IsDue(log.Entries.GetValueOrDefault(d.Id), now));
        }

        var list = drills.ToList();
        if (list.Count == 0)
        {
            _out.WriteLine("No drills matched the specified filters.");
            return 0;
        }

        _out.WriteLine($"{"ID",-34} {"Category",-24} {"C/R/T",-7} {"Mastery",-10} {"Next Due",-12}");
        _out.WriteLine(new string('-', 91));

        foreach (var drill in list)
        {
            var progress = log.Entries.GetValueOrDefault(drill.Id);
            var reps = progress is null ? "0/0/0" : $"{progress.CopyReps}/{progress.RecallReps}/{progress.TwistReps}";
            var mastery = SpacedRepetitionService.GetMastery(progress).ToString();
            var dueText = progress?.NextDueUtc is null
                ? "-"
                : SpacedRepetitionService.IsDue(progress, now)
                    ? "DUE"
                    : progress.NextDueUtc.Value.ToString("yyyy-MM-dd");

            _out.WriteLine($"{drill.Id,-34} {drill.Category,-24} {reps,-7} {mastery,-10} {dueText,-12}");
        }

        _out.WriteLine();
        _out.WriteLine($"Shown: {list.Count} drill(s). C/R/T = Copy / Recall / Twist reps.");
        return 0;
    }

    private int RunJd(List<string> args, string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        if (args.Count == 0)
        {
            return RunJdList(workspace);
        }

        var sub = args[0].ToLowerInvariant();
        var rest = args.Skip(1).ToList();

        return sub switch
        {
            "list" => RunJdList(workspace),
            "add" => RunJdAdd(workspace, rest),
            "use" => RunJdUse(workspace, rest),
            "gaps" => RunJdGaps(workspace, rest),
            _ => UnknownCommand($"jd {sub}")
        };
    }

    private int RunJdList(string workspace)
    {
        var catalog = _storage.LoadCatalog(workspace);
        var log = _storage.LoadPracticeLog(workspace);
        var state = _storage.LoadPracticeState(workspace);
        var jdNames = _storage.ListJdNames(workspace);

        if (jdNames.Count == 0)
        {
            _out.WriteLine("No JDs registered yet.");
            _out.WriteLine("Add one with: pd jd add <name> <path-to-jd-file>");
            return 0;
        }

        _out.WriteLine($"{"Active",-7} {"JD Name",-22} {"Matrix",-8} {"Catalog Cov",-12} {"Readiness",-10} {"Drills"}");
        _out.WriteLine(new string('-', 76));

        foreach (var name in jdNames)
        {
            var isActive = string.Equals(state.ActiveJd, name, StringComparison.OrdinalIgnoreCase);
            var matrix = _storage.LoadJdMatrix(workspace, name);
            var report = JdAnalysisService.Analyze(name, matrix, catalog, log);

            var activeMark = isActive ? "*" : "";
            var matrixState = report.HasMatrix ? "Yes" : "Pending";
            var cov = report.HasMatrix ? $"{report.WeightedCatalogCoveragePercent:0.0}%" : "-";
            var ready = report.HasMatrix ? $"{report.WeightedPracticedReadinessPercent:0.0}%" : "-";
            var drills = report.HasMatrix ? $"{report.PracticedDrillsCount}/{report.RequiredDrillsCount}" : "-";

            _out.WriteLine($"{activeMark,-7} {name,-22} {matrixState,-8} {cov,-12} {ready,-10} {drills}");
        }

        _out.WriteLine();
        _out.WriteLine("Switch active JD anytime without losing progress: pd jd use <name>");
        return 0;
    }

    private int RunJdAdd(string workspace, List<string> args)
    {
        if (args.Count < 2)
        {
            _err.WriteLine("Usage: pd jd add <name> <file-path>");
            return 1;
        }

        var name = StorageService.SanitizeName(args[0]);
        var inputPath = args[1];

        var resolvedInput = File.Exists(inputPath)
            ? Path.GetFullPath(inputPath)
            : Path.GetFullPath(Path.Combine(workspace, inputPath));

        if (!File.Exists(resolvedInput))
        {
            _err.WriteLine($"JD file not found: {inputPath}");
            return 1;
        }

        var targetPath = _storage.GetJdSourcePath(workspace, name);
        Directory.CreateDirectory(_storage.GetJdsDirectory(workspace));
        File.Copy(resolvedInput, targetPath, overwrite: true);

        var state = _storage.LoadPracticeState(workspace);
        state.ActiveJd = name;
        _storage.SavePracticeState(workspace, state);

        _out.WriteLine($"Registered JD '{name}' -> jds/{name}.local.md");
        _out.WriteLine($"Active JD set to: {name}");
        _out.WriteLine();
        _out.WriteLine("Next step - paste this prompt into Antigravity IDE or JetBrains Rider (Air):");
        _out.WriteLine($"  Read jds/{name}.local.md and catalog.json. Generate jds/{name}.matrix.local.json following the schema in jds/example-jd.matrix.json, mapping each JD requirement to matching drillIds and flagging Covered, Partial, or Missing gaps.");
        return 0;
    }

    private int RunJdUse(string workspace, List<string> args)
    {
        if (args.Count < 1)
        {
            _err.WriteLine("Usage: pd jd use <name>");
            return 1;
        }

        var name = StorageService.SanitizeName(args[0]);
        var available = _storage.ListJdNames(workspace);
        if (!available.Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            _err.WriteLine($"JD '{name}' not found in jds/. Available: {(available.Count == 0 ? "(none)" : string.Join(", ", available))}");
            return 1;
        }

        var state = _storage.LoadPracticeState(workspace);
        state.ActiveJd = name;
        _storage.SavePracticeState(workspace, state);

        _out.WriteLine($"Switched active JD to '{name}'. All practice progress in practice-log.local.json is preserved.");
        _out.WriteLine("Run `pd status` to see coverage and next actions for this JD.");
        return 0;
    }

    private int RunJdGaps(string workspace, List<string> args)
    {
        var state = _storage.LoadPracticeState(workspace);
        var jdName = args.Count > 0 ? StorageService.SanitizeName(args[0]) : state.ActiveJd;

        if (string.IsNullOrWhiteSpace(jdName))
        {
            _err.WriteLine("No active JD. Pass a JD name or run `pd jd add <name> <file>`.");
            return 1;
        }

        var catalog = _storage.LoadCatalog(workspace);
        var log = _storage.LoadPracticeLog(workspace);
        var matrix = _storage.LoadJdMatrix(workspace, jdName);
        var report = JdAnalysisService.Analyze(jdName, matrix, catalog, log);

        if (!report.HasMatrix)
        {
            _out.WriteLine($"JD '{jdName}' does not have a matrix file yet.");
            _out.WriteLine("Paste this prompt into Antigravity IDE or JetBrains Rider (Air):");
            _out.WriteLine($"  Read jds/{jdName}.local.md and catalog.json. Generate jds/{jdName}.matrix.local.json following jds/example-jd.matrix.json.");
            return 0;
        }

        _out.WriteLine($"JD Gaps for '{jdName}' (Catalog Coverage: {report.WeightedCatalogCoveragePercent:0.0}%, Practice Readiness: {report.WeightedPracticedReadinessPercent:0.0}%)");
        _out.WriteLine(new string('-', 88));

        if (report.Gaps.Count == 0)
        {
            _out.WriteLine("No Missing or Partial requirements. All JD requirements are covered in catalog.json.");
            return 0;
        }

        foreach (var gap in report.Gaps.OrderByDescending(g => g.Weight))
        {
            _out.WriteLine($"[{gap.Status,-7}] (weight {gap.Weight,2}, {gap.Priority}) {gap.Area}");
            if (!string.IsNullOrWhiteSpace(gap.GapNotes))
            {
                _out.WriteLine($"          Note: {gap.GapNotes}");
            }
        }

        var topGap = report.Gaps.OrderByDescending(g => g.Weight).First();
        _out.WriteLine();
        _out.WriteLine("IDE Agent prompt to close the highest-weight gap:");
        _out.WriteLine($"  Create a new Bad vs. Refactored xUnit drill for '{topGap.Area}' (context: {topGap.GapNotes}), register it in catalog.json, and update jds/{jdName}.matrix.local.json.");
        return 0;
    }

    private int RunStart(List<string> args, string? explicitWorkspace)
    {
        var positional = GetPositionalArgs(args, "--mode");
        if (positional.Count < 1)
        {
            return RunPractice(args, explicitWorkspace);
        }

        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var shouldOpen = args.Any(a => a.Equals("--open", StringComparison.OrdinalIgnoreCase));
        var drillId = positional[0];
        var mode = SpacedRepetitionService.ParseMode(GetOptionValue(args, "--mode"));
        var catalog = _storage.LoadCatalog(workspace);
        return StartSpecificDrill(workspace, catalog, drillId, mode, shouldOpen);
    }

    private int StartSpecificDrill(
        string workspace,
        CatalogDocument catalog,
        string drillId,
        PracticeMode mode,
        bool shouldOpen = false)
    {
        var drill = catalog.Drills.FirstOrDefault(d => d.Id.Equals(drillId, StringComparison.OrdinalIgnoreCase));
        if (drill is null)
        {
            _err.WriteLine($"Drill '{drillId}' not found in catalog.json. Run `pd drill list` to see available IDs.");
            return 1;
        }

        var generated = PracticeStubGenerator.Generate(workspace, drill, mode);
        var state = _storage.LoadPracticeState(workspace);
        state.ActiveSession = new ActiveSession
        {
            DrillId = drill.Id,
            Mode = SpacedRepetitionService.FormatMode(mode),
            PracticeFile = generated.RelativePracticeFile,
            PracticeTestFilter = generated.PracticeTestFilter,
            StartedAtUtc = _clock()
        };
        _storage.SavePracticeState(workspace, state);

        _out.WriteLine($"Started drill : {drill.Id} - {drill.Title}");
        _out.WriteLine($"Mode          : {state.ActiveSession.Mode}");
        _out.WriteLine($"Practice file : {PracticeStubGenerator.FormatClickablePath(generated.AbsolutePracticeFile)}");
        if (mode == PracticeMode.Copy)
        {
            _out.WriteLine($"Reference file: {Path.Combine(workspace, drill.File.Replace('/', Path.DirectorySeparatorChar))}");
        }
        else if (mode == PracticeMode.Recall)
        {
            _out.WriteLine("Rule          : Closed-book recall. Keep the reference file closed.");
        }
        else if (!string.IsNullOrWhiteSpace(drill.PracticeContract?.TwistPrompt))
        {
            _out.WriteLine($"Twist         : {drill.PracticeContract.TwistPrompt}");
        }

        if (shouldOpen)
        {
            OpenPracticeFile(generated.AbsolutePracticeFile);
        }

        _out.WriteLine();
        _out.WriteLine("When done, run:");
        _out.WriteLine("  pd check");
        return 0;
    }

    private int RunCheck(List<string> args, string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var note = GetOptionValue(args, "--note");
        var explicitDrillId = GetPositionalArgs(args, "--note").FirstOrDefault();

        var catalog = _storage.LoadCatalog(workspace);
        var state = _storage.LoadPracticeState(workspace);

        string drillId;
        string filter;
        PracticeMode mode;
        int? elapsedSeconds = null;
        bool matchedActiveSession = false;

        if (state.ActiveSession is not null
            && (string.IsNullOrWhiteSpace(explicitDrillId)
                || state.ActiveSession.DrillId.Equals(explicitDrillId, StringComparison.OrdinalIgnoreCase)))
        {
            drillId = state.ActiveSession.DrillId;
            filter = state.ActiveSession.PracticeTestFilter;
            mode = SpacedRepetitionService.ParseMode(state.ActiveSession.Mode);
            elapsedSeconds = (int)Math.Max(1, (_clock() - state.ActiveSession.StartedAtUtc).TotalSeconds);
            matchedActiveSession = true;
        }
        else if (!string.IsNullOrWhiteSpace(explicitDrillId))
        {
            var drill = catalog.Drills.FirstOrDefault(d => d.Id.Equals(explicitDrillId, StringComparison.OrdinalIgnoreCase));
            if (drill is null)
            {
                _err.WriteLine($"Drill '{explicitDrillId}' not found in catalog.json.");
                return 1;
            }

            drillId = drill.Id;
            filter = drill.PracticeContract?.PracticeTestFilter ?? PracticeStubGenerator.BuildDefaultPracticeClassName(drill);
            mode = PracticeMode.Recall;
        }
        else
        {
            _err.WriteLine("No active practice session. Run `pd start <drill-id>` first, or pass `pd check <drill-id>`.");
            return 1;
        }

        _out.WriteLine($"Running practice tests for '{drillId}' (filter: {filter})...");
        var result = _testRunner.RunTests(workspace, catalog.TestProject, filter);

        if (!result.Passed)
        {
            _out.WriteLine("FAILED - practice tests did not pass yet.");
            if (!string.IsNullOrWhiteSpace(result.Output))
            {
                _out.WriteLine(result.Output);
            }

            _out.WriteLine();
            _out.WriteLine("Fix the practice implementation and re-run `pd check`.");
            return 1;
        }

        var now = _clock();
        var log = _storage.LoadPracticeLog(workspace);
        SpacedRepetitionService.RecordSuccess(log, drillId, mode, elapsedSeconds, note, now);
        _storage.SavePracticeLog(workspace, log);

        if (matchedActiveSession)
        {
            state.ActiveSession = null;
            _storage.SavePracticeState(workspace, state);
        }

        var entry = log.Entries[drillId];
        var durationText = elapsedSeconds.HasValue ? $"{elapsedSeconds.Value / 60}m {elapsedSeconds.Value % 60}s" : "n/a";
        _out.WriteLine($"PASSED - logged {SpacedRepetitionService.FormatMode(mode)} rep for '{drillId}' (duration: {durationText}).");
        _out.WriteLine($"Reps (Copy/Recall/Twist): {entry.CopyReps}/{entry.RecallReps}/{entry.TwistReps} | Mastery: {SpacedRepetitionService.GetMastery(entry)} | Next due: {entry.NextDueUtc:yyyy-MM-dd}");
        _out.WriteLine();
        _out.WriteLine("Run `pd status` to see updated JD readiness and the next drill.");
        return 0;
    }

    private int RunLog(List<string> args, string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var positional = GetPositionalArgs(args, "--mode", "--minutes", "--note");
        if (positional.Count < 1)
        {
            _err.WriteLine("Usage: pd log <drill-id> [--mode copy|recall|twist] [--minutes <n>] [--note \"...\"]");
            return 1;
        }

        var drillId = positional[0];
        var catalog = _storage.LoadCatalog(workspace);
        var drill = catalog.Drills.FirstOrDefault(d => d.Id.Equals(drillId, StringComparison.OrdinalIgnoreCase));
        if (drill is null)
        {
            _err.WriteLine($"Drill '{drillId}' not found in catalog.json.");
            return 1;
        }

        var mode = SpacedRepetitionService.ParseMode(GetOptionValue(args, "--mode"));
        var note = GetOptionValue(args, "--note");
        var minutesRaw = GetOptionValue(args, "--minutes");
        int? durationSeconds = int.TryParse(minutesRaw, out var mins) && mins > 0 ? mins * 60 : null;

        var now = _clock();
        var log = _storage.LoadPracticeLog(workspace);
        SpacedRepetitionService.RecordSuccess(log, drill.Id, mode, durationSeconds, note, now);
        _storage.SavePracticeLog(workspace, log);

        var entry = log.Entries[drill.Id];
        _out.WriteLine($"Logged manual {SpacedRepetitionService.FormatMode(mode)} rep for '{drill.Id}'.");
        _out.WriteLine($"Reps (Copy/Recall/Twist): {entry.CopyReps}/{entry.RecallReps}/{entry.TwistReps} | Next due: {entry.NextDueUtc:yyyy-MM-dd}");
        return 0;
    }

    private int RunClean(List<string> args, string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var cleanAll = args.Any(a => a.Equals("--all", StringComparison.OrdinalIgnoreCase));
        var drillId = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
        var state = _storage.LoadPracticeState(workspace);
        var removed = new List<string>();

        if (cleanAll)
        {
            var testsDir = Path.Combine(workspace, "CSharpWorkbench.Tests");
            if (Directory.Exists(testsDir))
            {
                foreach (var file in Directory.GetFiles(testsDir, "*Practice.local.cs", SearchOption.AllDirectories))
                {
                    File.Delete(file);
                    removed.Add(Path.GetRelativePath(workspace, file));
                }
            }

            state.ActiveSession = null;
            _storage.SavePracticeState(workspace, state);
        }
        else if (!string.IsNullOrWhiteSpace(drillId))
        {
            var catalog = _storage.LoadCatalog(workspace);
            var drill = catalog.Drills.FirstOrDefault(d => d.Id.Equals(drillId, StringComparison.OrdinalIgnoreCase));
            if (drill is null)
            {
                _err.WriteLine($"Drill '{drillId}' not found in catalog.json.");
                return 1;
            }

            var relFile = drill.PracticeContract?.PracticeFile ?? PracticeStubGenerator.BuildDefaultPracticeFilePath(drill);
            var absFile = Path.Combine(workspace, relFile.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(absFile))
            {
                File.Delete(absFile);
                removed.Add(relFile);
            }

            if (state.ActiveSession?.DrillId.Equals(drill.Id, StringComparison.OrdinalIgnoreCase) == true)
            {
                state.ActiveSession = null;
                _storage.SavePracticeState(workspace, state);
            }
        }
        else if (state.ActiveSession is not null)
        {
            var absFile = Path.Combine(workspace, state.ActiveSession.PracticeFile.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(absFile))
            {
                File.Delete(absFile);
                removed.Add(state.ActiveSession.PracticeFile);
            }

            state.ActiveSession = null;
            _storage.SavePracticeState(workspace, state);
        }
        else
        {
            _out.WriteLine("Nothing to clean. Pass a drill ID or `--all` to remove all *Practice.local.cs files.");
            return 0;
        }

        if (removed.Count == 0)
        {
            _out.WriteLine("No practice stub files found to remove. Active session cleared.");
        }
        else
        {
            _out.WriteLine($"Removed {removed.Count} practice file(s) (practice history preserved):");
            foreach (var f in removed)
            {
                _out.WriteLine($"  - {f}");
            }
        }

        return 0;
    }

    private int RunCatalog(List<string> args, string? explicitWorkspace)
    {
        if (!TryResolveWorkspace(explicitWorkspace, out var workspace))
        {
            return 1;
        }

        var sub = args.FirstOrDefault()?.ToLowerInvariant() ?? "validate";
        if (sub != "validate")
        {
            return UnknownCommand($"catalog {sub}");
        }

        var catalog = _storage.LoadCatalog(workspace);
        var errors = new List<string>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var drill in catalog.Drills)
        {
            if (string.IsNullOrWhiteSpace(drill.Id))
            {
                errors.Add("Found drill entry with empty ID.");
                continue;
            }

            if (!seenIds.Add(drill.Id))
            {
                errors.Add($"Duplicate drill ID: {drill.Id}");
            }

            var absFile = Path.Combine(workspace, drill.File.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(absFile))
            {
                errors.Add($"Drill '{drill.Id}' references missing file: {drill.File}");
            }
        }

        if (errors.Count > 0)
        {
            _err.WriteLine($"Catalog validation failed with {errors.Count} error(s):");
            foreach (var err in errors)
            {
                _err.WriteLine($"  - {err}");
            }

            return 1;
        }

        _out.WriteLine($"Catalog valid: {catalog.Drills.Count} drills verified against files on disk.");
        return 0;
    }

    private bool TryResolveWorkspace(string? explicitWorkspace, out string workspace)
    {
        var resolved = _locator.ResolveWorkspace(explicitWorkspace);
        if (resolved is null)
        {
            _err.WriteLine("Could not locate a PracticeDev workspace (catalog.json not found).");
            _err.WriteLine("Run `pd init <path-to-CSharpWorkbench>` once, or pass `--workspace <path>`.");
            workspace = string.Empty;
            return false;
        }

        workspace = resolved;
        return true;
    }

    private int UnknownCommand(string command)
    {
        _err.WriteLine($"Unknown command: '{command}'. Run `pd help` for available commands.");
        return 1;
    }

    private static (List<string> RemainingArgs, string? Workspace) ExtractWorkspaceOption(string[] rawArgs)
    {
        var remaining = new List<string>();
        string? workspace = null;

        for (int i = 0; i < rawArgs.Length; i++)
        {
            if (rawArgs[i].Equals("--workspace", StringComparison.OrdinalIgnoreCase) && i + 1 < rawArgs.Length)
            {
                workspace = rawArgs[++i];
            }
            else
            {
                remaining.Add(rawArgs[i]);
            }
        }

        return (remaining, workspace);
    }

    private static string? GetOptionValue(List<string> args, string optionName)
    {
        for (int i = 0; i < args.Count - 1; i++)
        {
            if (args[i].Equals(optionName, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static List<string> GetPositionalArgs(List<string> args, params string[] optionsWithValues)
    {
        var valueOptions = optionsWithValues.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var positional = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (valueOptions.Contains(arg))
            {
                i++; // skip option value
                continue;
            }

            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }

            positional.Add(arg);
        }

        return positional;
    }
}

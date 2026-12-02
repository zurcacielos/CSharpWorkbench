# Developer Workflows: Antigravity IDE & JetBrains Rider (with Air)

This workbench separates deterministic tracking (`pd` CLI) from semantic analysis and coaching (your IDE agent).

## 1. One-Time Setup

Run once from the repository root:

```powershell
# Windows (PowerShell)
.\scripts\install-cli.ps1
```

```bash
# macOS / Linux
./scripts/install-cli.sh
```

This packs `PracticeDev.Cli`, installs the `pd` command globally, and saves this repository path to `~/.practicedev/config.json`. After setup, `pd status` works from any terminal directory.

Verify installation from any directory:

```bash
pd status
pd catalog validate
```

## 2. Managing Multiple Job Descriptions (No Git Branches Required)

Do **not** create separate Git branches per job description. Keep all practice history in one unified `practice-log.local.json` keyed by `drillId`, and switch active JDs with `pd jd use <name>`.

Why:
- Skills transfer across interviews (mastering `ef-n-plus-one` for Company A already counts toward Company B).
- Zero risk of losing local progress or hitting Git merge conflicts when switching targets.
- All personal files (`jds/*.local.md`, `jds/*.matrix.local.json`, `practice-log.local.json`, `practice-state.local.json`, `*Practice.local.cs`) are automatically gitignored via `*.local.*`.

### Adding a New JD

```bash
pd jd add company-a path/to/jd.md
```

Then ask your IDE agent (Antigravity IDE or Rider Air) using the prompt printed by `pd jd add`:

> Read `jds/company-a.local.md` and `catalog.json`. Generate `jds/company-a.matrix.local.json` following the exact schema in `jds/example-jd.matrix.json`. Map each JD requirement to matching `drillIds` from `catalog.json`, assign `priority` (`High`/`Medium`/`Low`) and `weight`, set `status` (`Covered`/`Partial`/`Missing`), and add concrete `gapNotes` for any `Partial` or `Missing` items.

Switch between JDs at any time:

```bash
pd jd list
pd jd use company-b
pd status
```

## 3. Daily 30-Minute Practice Loop

1. **Check status from any terminal**:
   ```bash
   pd status
   ```
   Look at the **Next Action** block - it tells you the exact command to run next.

2. **Resume or start the next drill with zero arguments**:
   ```bash
   pd practice     # Resumes unfinished drill without overwriting edits, or auto-starts the next recommended drill
   pd current      # Read-only check of current unfinished drill (alias: pd drill)
   pd drill list   # Browse all drills and Copy/Recall/Twist rep counts
   ```
   Or target a specific drill/mode explicitly:
   ```bash
   pd start refactoring-dependency-injection --mode copy    # Rep 1: read reference + build typing fluency
   pd start refactoring-dependency-injection --mode recall  # Rep 2+: closed-book from memory
   pd start refactoring-dependency-injection --mode twist   # Mastery: apply a senior constraint twist
   ```
   `pd practice` / `pd start` generates a compilable `*Practice.local.cs` file wired to the xUnit tests and starts the session timer.

3. **Implement and run tests inside your IDE**:
   - **Quick jump**: `pd practice`, `pd start`, and `pd current` print `Practice file : <path>:<todo-line>`. **Ctrl+Click** (or Cmd+Click) the path in your terminal to jump straight to the first `// TODO:` line, or configure `pd config editor rider` / `pd config editor antigravity` once and run `pd practice --open` (or `pd open`).
   - **Antigravity IDE**: Ctrl+Click the printed `path:line` (or click the link returned by the agent), implement the TODOs, and run `pd check`.
   - **JetBrains Rider (with Air)**: Open `CSharpWorkbench.sln`, Ctrl+Click the printed `path:line` (or run `pd open`), run the `*PracticeTests` class in Rider's Unit Test Explorer (red -> green), then run `pd check` in Rider's terminal to record your rep, duration, and next Leitner due date.

4. **Verify and log**:
   ```bash
   pd check --note "Remembered constructor null guard and rejected amount <= 0"
   ```
   When tests pass, `pd check` logs the rep to `practice-log.local.json`, advances `nextDueUtc` (1d -> 3d -> 7d -> 14d -> 30d), and clears the active session.

5. **Clean up temporary stubs (optional)**:
   ```bash
   pd clean --all
   ```
   Deletes temporary `*Practice.local.cs` files without touching `practice-log.local.json`.

## 4. Reusable IDE Agent Prompts (Antigravity IDE & Rider Air)

### A. Close a JD Gap (Create a New Drill)
Run `pd jd gaps` first, then paste:

> Create a new self-contained xUnit drill for `<Gap Area>` following the `*Bad` vs `*Refactored` pattern in `CSharpWorkbench.Tests/Refactoring/DependencyInjectionTest.cs`. Include an abstract `*TestsBase` class, concise English comments explaining production risks and trade-offs, register it in `catalog.json`, update `jds/<active-jd>.matrix.local.json`, and run `dotnet test` + `pd catalog validate`.

### B. Senior Code Review After `pd check`
> Review my implementation in `<path-to-Practice.local.cs>` against the reference solution as a senior .NET interviewer. Evaluate naming, edge cases, complexity, allocations, and production failure modes. Ask 2 follow-up questions I should answer in English.

### C. Constraint Twist Drill
> Give me one realistic production constraint twist for `<drill-id>` (such as concurrency, `CancellationToken`, streaming large datasets, or resilience) without showing the solution. Wait for my implementation and 60-second English explanation of the trade-off.

### D. 25-Minute Mock Panel Interview
> Act as a 3-person .NET Product Development interview panel using `jds/<active-jd>.local.md`. Give me an underspecified C# pair-programming task so I must ask clarifying questions first. Interrupt with realistic senior follow-up questions on scaling, EF Core/SQL, testing, and Azure observability. Keep all feedback strictly in English.

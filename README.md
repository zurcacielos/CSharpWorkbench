# C# .NET Workbench

Senior C#/.NET interview preparation workbench combining test-driven `*Bad` vs. `*Refactored` drills, spaced-repetition tracking (`pd` global CLI), multi-JD coverage matrices, and IDE agent workflows (Antigravity IDE and JetBrains Rider with Air).

## Quickstart (2 Minutes)

1. Install the global `pd` CLI tool and register this workspace once:
   ```powershell
   # Windows (PowerShell)
   .\scripts\install-cli.ps1
   ```
   ```bash
   # macOS / Linux
   ./scripts/install-cli.sh
   ```
2. Check your status from **any folder** on your machine:
   ```bash
   pd status
   ```
3. Start practicing with one zero-argument command (resumes any unfinished drill, or auto-starts the next recommended drill):
   ```bash
   pd practice   # Resumes unfinished drill without overwriting edits, or starts the next one
   pd check      # Run practice tests + log rep + schedule next due date
   ```

## PracticeDev CLI (`pd`) Reference

`pd` resolves your workspace automatically via `--workspace`, `PRACTICEDEV_WORKSPACE`, parent folder lookup for `catalog.json`, or `~/.practicedev/config.json` (saved by `pd init`).

| Command | Purpose |
|---|---|
| `pd init [path]` | Save workbench path globally so `pd` works from any folder |
| `pd config [editor <cmd\|clear>]` | Show or set preferred editor command (`rider`, `antigravity`, or custom) for `pd open` / `--open` |
| `pd status` | Global progress, active JD coverage %, gaps, active timer, and exact next command |
| `pd current` (or `pd drill`) | Show current unfinished drill (`path:line` for Ctrl+Click), or next recommended drill if idle |
| `pd next` | Print only the highest-priority next action (read-only) |
| `pd drill list [--due] [--jd] [--category <c>] [--tag <t>]` | List catalog drills with Copy/Recall/Twist reps and due status (alias: `pd list`) |
| `pd practice [--mode copy\|recall\|twist] [--open]` | Resume active unfinished drill (never overwrites edits), or auto-start next recommended drill |
| `pd start [drill-id] [--mode copy\|recall\|twist] [--open]` | Start/reset a specific drill stub (or behave like `pd practice` if ID omitted) |
| `pd open` | Open active practice file in your configured editor at the first `TODO` line |
| `pd check [drill-id] [--note "..."]` | Run xUnit tests on the practice stub; log rep, duration, and Leitner `nextDueUtc` on pass |
| `pd log <drill-id> [--mode copy\|recall\|twist] [--minutes <n>]` | Log a manual/whiteboard rep without a stub |
| `pd clean [drill-id \| --all]` | Remove temporary `*Practice.local.cs` stubs (keeps `practice-log.local.json`) |
| `pd jd add <name> <file>` | Register a JD into `jds/<name>.local.md`, set it active, and print the IDE agent mapping prompt |
| `pd jd list` | List all registered JDs with catalog coverage % and practiced readiness % |
| `pd jd use <name>` | Switch active JD instantly without Git branches and without losing any progress |
| `pd jd gaps [name]` | Show `Missing`/`Partial` JD requirements + IDE agent prompt to close top gap |
| `pd catalog validate` | Verify every `catalog.json` entry maps to a file on disk |

## Multi-JD & IDE Workflows

- **Switching JDs never loses progress**: All completed reps live in one unified `practice-log.local.json` keyed by `drillId`. Each JD lives in `jds/<name>.local.md` + `jds/<name>.matrix.local.json` (all `*.local.*` files are gitignored).
- **AI Agent Instructions**: See [AGENTS.md](AGENTS.md) for the committed instruction contract read by Antigravity IDE, JetBrains Rider (Air), and other coding agents.
- **Full playbook for Antigravity IDE & JetBrains Rider (with Air)**: See [docs/WORKFLOWS.md](docs/WORKFLOWS.md) for daily loops, unit test runner usage, and copy-paste agent prompts (JD mapping, gap drill authoring, senior code review, and mock panel interviews).
- **JD schema & examples**: See [jds/README.md](jds/README.md) and [jds/example-jd.matrix.json](jds/example-jd.matrix.json).

## Coverage

| Type | Priority | Weight |
|---|---:|---:|
| Practical business C# exercises | High | 60% |
| C# fundamentals, OOP, LINQ, testing | High | 25% |
| Easy CS / data-structure exercises | Medium | 15% |

## [Practical C# Exercises](CSharpWorkbench.Tests/PracticalCSharpExercises)

### [Orders Summary](CSharpWorkbench.Tests/PracticalCSharpExercises/OrdersSummaryTest.cs)

Build a component that receives a collection of orders and returns totals grouped by customer, status, and month. Include total revenue, cancelled orders, duplicate order IDs, and top customers by amount.

### Invoice Validation

Build a validator for invoice records. Validate required fields, invoice number format, dates, line items, totals, tax values, and invalid negative amounts. Return all validation errors.

### CSV Import

Build an importer that reads CSV rows, parses them into records, separates valid and invalid rows, and returns import statistics. Invalid rows should include clear error messages.

### Customer Mapper

Build a mapper that converts customer domain objects into response DTOs. Include customer data, active status, last order date, total orders, and derived display fields.

### Records Merge

Build a merge routine that combines two collections by ID. Detect new records, updated records, unchanged records, and conflicting records.

### Pagination Helper

Build a reusable pagination helper. It should support page number, page size, total count, total pages, previous/next flags, and safe handling of invalid page values.

### Pricing Rules

Build a rules component that calculates final price from base price, customer type, discounts, taxes, and special conditions. Return the calculated value and the applied rules.

### Job Queue Processor

Build a processor for queued jobs. Process pending jobs, skip invalid jobs, retry failed jobs, and return a summary of processed, skipped, failed, and retried items.

### Search Filters

Build a filtering component for a collection of records. Support search text, status, date range, sorting, pagination, and optional filters.

### Audit Log Formatter

Build a formatter that converts audit events into readable log entries. Include timestamp, user, action, target entity, previous value, new value, and severity.

### Duplicate Email Detection

Build a detector that finds duplicate email addresses. Normalize whitespace and casing before comparison. Return grouped duplicates and the affected records.

### Workflow Status Transitions

Build a component that validates workflow status changes. Define allowed transitions, rejected transitions, and transition history entries.

### Date Range Validator

Build a validator for date ranges. Check missing dates, inverted ranges, maximum allowed duration, future/past restrictions, and overlapping ranges.

### Failed Message Retry

Build a retry component for failed messages. Track retry count, maximum retries, last error, next retry time, and final failure state.

### Report Aggregator

Build an aggregator that receives raw records and produces report data grouped by category, status, date, or owner. Include totals, counts, averages, and top results.


## C# Fundamentals

- LINQ GroupBy
- LINQ SelectMany
- LINQ Join
- Dictionary Lookup
- HashSet Lookup
- DTO Mapping
- Nullable Reference Types
- Records
- Interfaces
- Dependency Injection
- Async / Await
- Task.WhenAll
- CancellationToken
- Exception Handling
- ValidationResult
- xUnit Tests
- ASP.NET Core Minimal API
- Controller API
- Swagger / OpenAPI
- EF Core Query
- Application Logging

## [Easy CS / Data Structures](CSharpWorkbench.Tests/EasyCSDataStructures)

- [Two Sum](CSharpWorkbench.Tests/EasyCSDataStructures/TwoSumTest.cs)
- [Contains Duplicate](CSharpWorkbench.Tests/EasyCSDataStructures/ContainsDuplicateTest.cs)
- [Valid Parentheses](CSharpWorkbench.Tests/EasyCSDataStructures/ValidParenthesesTest.cs)
- [First Non-Repeating Character](CSharpWorkbench.Tests/EasyCSDataStructures/FirstNonRepeatingCharacterTest.cs)
- [Merge Sorted Arrays](CSharpWorkbench.Tests/EasyCSDataStructures/MergeSortedArraysTest.cs)
- [Group Anagrams](CSharpWorkbench.Tests/EasyCSDataStructures/GroupAnagramsTest.cs)
- [Top K Frequent Elements](CSharpWorkbench.Tests/EasyCSDataStructures/TopKFrequentElementsTest.cs)
- [Binary Search](CSharpWorkbench.Tests/EasyCSDataStructures/BinarySearchTest.cs)
- [Remove Duplicates from Sorted Array](CSharpWorkbench.Tests/EasyCSDataStructures/RemoveDuplicatesFromSortedArrayTest.cs)
- [Move Zeroes](CSharpWorkbench.Tests/EasyCSDataStructures/MoveZeroesTest.cs)
- [Reverse Words in a String](CSharpWorkbench.Tests/EasyCSDataStructures/ReverseWordsInAStringTest.cs)
- [Best Time to Buy and Sell Stock](CSharpWorkbench.Tests/EasyCSDataStructures/BestTimeToBuyAndSellStockTest.cs)
- [Moving Average from Data Stream](CSharpWorkbench.Tests/EasyCSDataStructures/MovingAverageFromDataStreamTest.cs)
- [Implement Queue using Stacks](CSharpWorkbench.Tests/EasyCSDataStructures/ImplementQueueUsingStacksTest.cs)
- [Implement Stack using Queues](CSharpWorkbench.Tests/EasyCSDataStructures/ImplementStackUsingQueuesTest.cs)
- [Min Stack](CSharpWorkbench.Tests/EasyCSDataStructures/MinStackTest.cs)
- [Merge Intervals](CSharpWorkbench.Tests/EasyCSDataStructures/MergeIntervalsTest.cs)
- [Valid Palindrome](CSharpWorkbench.Tests/EasyCSDataStructures/ValidPalindromeTest.cs)
- [Intersection of Two Arrays](CSharpWorkbench.Tests/EasyCSDataStructures/IntersectionOfTwoArraysTest.cs)
- [Find Missing Number](CSharpWorkbench.Tests/EasyCSDataStructures/FindMissingNumberTest.cs)

## API Exercises

- GET Patients
- GET Patient by ID
- POST Appointment
- GET Claims by Status
- GET Claims with Paging
- PUT Status Update
- DELETE Draft Record
- Health Check Endpoint
- Request Validation
- Error Response Model

## [Refactoring](CSharpWorkbench.Tests/Refactoring)

- [Extract Interface and Apply Dependency Injection (Break tight coupling)](CSharpWorkbench.Tests/Refactoring/DependencyInjectionTest.cs)
- [Replace Complex Conditional logic with Strategy Pattern / Polymorphism](CSharpWorkbench.Tests/Refactoring/StrategyPatternTest.cs)
- [Refactor Synchronous Code to Async/Await (Fix blocking calls & deadlocks)](CSharpWorkbench.Tests/Refactoring/AsyncAwaitTest.local.cs)
- [Decompose a "God Class" / Massive Controller (Single Responsibility Principle)](CSharpWorkbench.Tests/Refactoring/GodClassTest.cs)
- Fix N+1 Query Problem in Entity Framework (Optimize data access)
- [Move Business Logic from Controllers to Services or CQRS Handlers](CSharpWorkbench.Tests/Refactoring/CqrsHandlersTest.cs)
- [Refactor Error Handling to Use the Result Pattern or Global Middleware](CSharpWorkbench.Tests/Refactoring/ResultPatternTest.cs)
- [Extract Hardcoded Values into the Options Pattern (IOptions<T>)](CSharpWorkbench.Tests/Refactoring/OptionsPatternTest.cs)
- Add Seams and Unit Tests to Legacy, Untested Code
- Introduce Caching (e.g., Redis) and Pagination to a Slow Endpoint
- [Encapsulate Business Logic into a Rich Domain Model (Fix Anemic Domain Model / God Class)](CSharpWorkbench.Tests/Refactoring/RichDomainModelTest.cs)

## Entity Framework
- Fix N+1 Query Problem in Entity Framework (Optimize data access)

## xUnit Pitfalls

- public async void MyTest()

## Testing Checklist

- Happy path
- Empty input
- Null input
- Invalid input
- Duplicate input
- Boundary dates
- Case-insensitive comparison
- Decimal precision
- Pagination limits
- Failed dependency

## Build Commands

```bash
dotnet build
dotnet test
dotnet run --project src/Workbench.Api
```

## Advanced Topics & Roadmap

- **Mocking & External Dependencies**: Implement fake repositories and API clients using `Moq` or `NSubstitute`. Build services simulating concurrent external calls with `Task.WhenAll`, handling timeouts and partial failures.
- **Architecture & Decision Logging**: Maintain decision logs for data structure choices (e.g., `HashSet` vs distributed caching like Redis). Emphasize cloud-native design patterns (Serverless Functions, Managed SQL).
- **Frontend & NoSQL Integration**: Expand API layer to support React clients and GraphQL endpoints. Explore document storage with MongoDB or Elasticsearch alongside relational databases.

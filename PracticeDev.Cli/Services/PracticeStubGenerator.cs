using System.Text;
using PracticeDev.Cli.Models;

namespace PracticeDev.Cli.Services;

public sealed record GeneratedPracticeStub(
    string RelativePracticeFile,
    string AbsolutePracticeFile,
    string PracticeTestFilter);

public sealed class PracticeStubGenerator
{
    public static GeneratedPracticeStub Generate(string workspaceRoot, DrillEntry drill, PracticeMode mode)
    {
        if (drill.PracticeContract is not null)
        {
            var relFile = drill.PracticeContract.PracticeFile.Replace('\\', '/');
            var absFile = Path.Combine(workspaceRoot, relFile.Replace('/', Path.DirectorySeparatorChar));
            var content = drill.PracticeContract.Kind switch
            {
                "DependencyInjectionBase" => BuildDependencyInjectionStub(drill, mode),
                "OrdersSummaryBase" => BuildOrdersSummaryStub(drill, mode),
                _ => BuildGenericStub(drill, mode, relFile, drill.PracticeContract.PracticeTestFilter)
            };

            WriteFile(absFile, content);
            return new GeneratedPracticeStub(relFile, absFile, drill.PracticeContract.PracticeTestFilter);
        }

        var defaultRelFile = BuildDefaultPracticeFilePath(drill);
        var defaultAbsFile = Path.Combine(workspaceRoot, defaultRelFile.Replace('/', Path.DirectorySeparatorChar));
        var defaultFilter = BuildDefaultPracticeClassName(drill);
        var genericContent = BuildGenericStub(drill, mode, defaultRelFile, defaultFilter);

        WriteFile(defaultAbsFile, genericContent);
        return new GeneratedPracticeStub(defaultRelFile, defaultAbsFile, defaultFilter);
    }

    public static string BuildDefaultPracticeFilePath(DrillEntry drill)
    {
        var normalized = drill.File.Replace('\\', '/');
        var dir = Path.GetDirectoryName(normalized)?.Replace('\\', '/') ?? "CSharpWorkbench.Tests";
        var fileNameNoExt = Path.GetFileNameWithoutExtension(normalized);
        var stem = fileNameNoExt.EndsWith("Test", StringComparison.OrdinalIgnoreCase)
            ? fileNameNoExt[..^4]
            : fileNameNoExt;
        return $"{dir}/{stem}Practice.local.cs";
    }

    public static string BuildDefaultPracticeClassName(DrillEntry drill)
    {
        var fileNameNoExt = Path.GetFileNameWithoutExtension(drill.File);
        var stem = fileNameNoExt.EndsWith("Test", StringComparison.OrdinalIgnoreCase)
            ? fileNameNoExt[..^4]
            : fileNameNoExt;
        return $"{stem}PracticeTests";
    }

    private static string BuildDependencyInjectionStub(DrillEntry drill, PracticeMode mode)
    {
        var modeBanner = BuildModeBanner(drill, mode);
        return $$"""
            // ==============================================================================
            // PRACTICE DRILL: {{drill.Title}} ({{drill.Id}})
            {{modeBanner}}
            // Verification: run `pd check` from any terminal.
            // ==============================================================================

            namespace CSharpWorkbench.Tests.Refactoring;

            public class OrderProcessorPractice : IOrderProcessor
            {
                private readonly IDatabase _database;

                public OrderProcessorPractice(IDatabase database)
                {
                    // TODO: Guard against null database and assign _database.
                    throw new NotImplementedException();
                }

                public bool ProcessOrder(string orderId, decimal amount)
                {
                    // TODO: Reject amount <= 0 without calling _database, then save via _database.
                    throw new NotImplementedException();
                }
            }

            public class DependencyInjectionPracticeTests : DependencyInjectionTestsBase
            {
                protected override IOrderProcessor CreateProcessor(IDatabase database) =>
                    new OrderProcessorPractice(database);
            }
            """;
    }

    private static string BuildOrdersSummaryStub(DrillEntry drill, PracticeMode mode)
    {
        var modeBanner = BuildModeBanner(drill, mode);
        return $$"""
            // ==============================================================================
            // PRACTICE DRILL: {{drill.Title}} ({{drill.Id}})
            {{modeBanner}}
            // Verification: run `pd check` from any terminal.
            // ==============================================================================
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace CodingChallenges.Tests.PracticalCSharpExercises;

            public static class OrdersSummaryPractice
            {
                public static OrdersSummaryResult SummarizeOrders(IEnumerable<Order> orders, int topCustomerCount = 3)
                {
                    // TODO: Implement full validation, deduplication, revenue grouping, and top customers.
                    throw new NotImplementedException();
                }
            }

            public class OrdersSummaryPracticeTests : OrdersSummaryTestsBase
            {
                protected override OrdersSummaryResult Execute(IEnumerable<Order> orders, int topCustomerCount = 3) =>
                    OrdersSummaryPractice.SummarizeOrders(orders, topCustomerCount);
            }
            """;
    }

    private static string BuildGenericStub(DrillEntry drill, PracticeMode mode, string relFile, string testClassName)
    {
        var modeBanner = BuildModeBanner(drill, mode);
        var ns = $"CSharpWorkbench.Tests.Practice.{SanitizeIdentifier(drill.Category)}";
        return $$"""
            // ==============================================================================
            // PRACTICE DRILL: {{drill.Title}} ({{drill.Id}})
            {{modeBanner}}
            // Generated file: {{relFile}}
            // Verification: run `pd check` from any terminal once your practice tests pass.
            // ==============================================================================
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using Xunit;

            namespace {{ns}};

            public class {{testClassName}}
            {
                [Fact]
                public void PracticeImplementation_PassesRequirements()
                {
                    // TODO: Implement your practice solution here (or add helper classes below)
                    // and assert happy path + edge cases before running `pd check`.
                    throw new NotImplementedException("Implement your practice drill, then run: pd check");
                }
            }
            """;
    }

    private static string BuildModeBanner(DrillEntry drill, PracticeMode mode)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"// Mode: {SpacedRepetitionService.FormatMode(mode).ToUpperInvariant()}");
        switch (mode)
        {
            case PracticeMode.Copy:
                sb.AppendLine($"// Goal: Open reference file '{drill.File}' side-by-side and type the clean solution.");
                break;
            case PracticeMode.Recall:
                sb.AppendLine("// Goal: Closed-book implementation from memory. Keep the reference file closed.");
                break;
            case PracticeMode.Twist:
                var twist = drill.PracticeContract?.TwistPrompt;
                sb.AppendLine("// Goal: Implement from memory AND apply a senior constraint twist.");
                if (!string.IsNullOrWhiteSpace(twist))
                {
                    sb.AppendLine($"// Twist: {twist}");
                }
                else
                {
                    sb.AppendLine("// Twist: Ask Antigravity IDE or Rider Air for a production constraint twist before coding.");
                }
                break;
        }

        return sb.ToString().TrimEnd();
    }

    public static int FindFirstTodoLine(string absolutePath)
    {
        if (!File.Exists(absolutePath))
        {
            return 1;
        }

        var lines = File.ReadAllLines(absolutePath);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains("TODO", StringComparison.OrdinalIgnoreCase))
            {
                return i + 1;
            }
        }

        return 1;
    }

    public static string FormatClickablePath(string absolutePath) =>
        $"{absolutePath}:{FindFirstTodoLine(absolutePath)}";

    private static string SanitizeIdentifier(string input)
    {
        var chars = input.Where(char.IsLetterOrDigit).ToArray();
        return chars.Length == 0 ? "General" : new string(chars);
    }

    private static void WriteFile(string absPath, string content)
    {
        var dir = Path.GetDirectoryName(absPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(absPath, content + Environment.NewLine);
    }
}

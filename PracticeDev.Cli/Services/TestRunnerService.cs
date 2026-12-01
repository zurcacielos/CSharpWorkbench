using System.Diagnostics;

namespace PracticeDev.Cli.Services;

public sealed record TestRunResult(bool Passed, int ExitCode, string Output);

public interface ITestRunner
{
    TestRunResult RunTests(string workspaceRoot, string testProjectRelativePath, string filter);
}

public sealed class DotnetTestRunner : ITestRunner
{
    public TestRunResult RunTests(string workspaceRoot, string testProjectRelativePath, string filter)
    {
        var projectPath = Path.Combine(
            workspaceRoot,
            testProjectRelativePath.Replace('/', Path.DirectorySeparatorChar));

        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = $"test \"{projectPath}\" --filter \"{filter}\" --nologo -v minimal",
            WorkingDirectory = workspaceRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start dotnet test process.");

        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        var combined = string.IsNullOrWhiteSpace(stderr)
            ? stdout
            : $"{stdout}{Environment.NewLine}{stderr}";

        return new TestRunResult(process.ExitCode == 0, process.ExitCode, combined.Trim());
    }
}

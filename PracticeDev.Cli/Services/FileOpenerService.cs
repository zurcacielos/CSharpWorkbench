using System.Diagnostics;

namespace PracticeDev.Cli.Services;

public sealed record FileOpenResult(bool Launched, string Message);

public interface IFileOpener
{
    FileOpenResult Open(string absoluteFilePath, int lineNumber, string? editorCommand);
}

public sealed class SystemFileOpener : IFileOpener
{
    public FileOpenResult Open(string absoluteFilePath, int lineNumber, string? editorCommand)
    {
        if (!File.Exists(absoluteFilePath))
        {
            return new FileOpenResult(false, $"File not found: {absoluteFilePath}");
        }

        try
        {
            if (string.IsNullOrWhiteSpace(editorCommand))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = absoluteFilePath,
                    UseShellExecute = true
                });
                return new FileOpenResult(true, $"Opened via OS default handler: {absoluteFilePath}");
            }

            var trimmed = editorCommand.Trim();
            string fileName;
            string arguments;

            if (trimmed.Contains("{file}", StringComparison.OrdinalIgnoreCase))
            {
                var expanded = trimmed
                    .Replace("{file}", $"\"{absoluteFilePath}\"", StringComparison.OrdinalIgnoreCase)
                    .Replace("{line}", lineNumber.ToString(), StringComparison.OrdinalIgnoreCase);
                (fileName, arguments) = SplitCommandAndArgs(expanded);
            }
            else if (trimmed.Contains("rider", StringComparison.OrdinalIgnoreCase))
            {
                (fileName, var baseArgs) = SplitCommandAndArgs(trimmed);
                arguments = $"{baseArgs} --line {lineNumber} \"{absoluteFilePath}\"".Trim();
            }
            else
            {
                (fileName, var baseArgs) = SplitCommandAndArgs(trimmed);
                arguments = $"{baseArgs} --goto \"{absoluteFilePath}:{lineNumber}\"".Trim();
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = true
            });

            return new FileOpenResult(true, $"Opened in '{trimmed}': {absoluteFilePath}:{lineNumber}");
        }
        catch (Exception ex)
        {
            return new FileOpenResult(false, $"Could not launch editor ({ex.Message}). Ctrl+Click the path above to open manually.");
        }
    }

    private static (string FileName, string Arguments) SplitCommandAndArgs(string command)
    {
        var trimmed = command.Trim();
        if (trimmed.StartsWith('"'))
        {
            var closingQuote = trimmed.IndexOf('"', 1);
            if (closingQuote > 1)
            {
                var exe = trimmed[1..closingQuote];
                var rest = trimmed[(closingQuote + 1)..].Trim();
                return (exe, rest);
            }
        }

        var firstSpace = trimmed.IndexOf(' ');
        if (firstSpace < 0)
        {
            return (trimmed, string.Empty);
        }

        return (trimmed[..firstSpace], trimmed[(firstSpace + 1)..].Trim());
    }
}

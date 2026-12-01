using PracticeDev.Cli.Models;

namespace PracticeDev.Cli.Services;

public sealed class WorkspaceLocator
{
    public const string CatalogFileName = "catalog.json";
    public const string WorkspaceEnvVar = "PRACTICEDEV_WORKSPACE";

    private readonly StorageService _storage;
    private readonly Func<string> _getCurrentDirectory;
    private readonly Func<string, string?> _getEnvironmentVariable;

    public WorkspaceLocator(
        StorageService storage,
        Func<string>? getCurrentDirectory = null,
        Func<string, string?>? getEnvironmentVariable = null)
    {
        _storage = storage;
        _getCurrentDirectory = getCurrentDirectory ?? Directory.GetCurrentDirectory;
        _getEnvironmentVariable = getEnvironmentVariable ?? Environment.GetEnvironmentVariable;
    }

    public string? ResolveWorkspace(string? explicitWorkspace = null, bool autoSaveIfFound = true)
    {
        if (!string.IsNullOrWhiteSpace(explicitWorkspace))
        {
            var full = Path.GetFullPath(explicitWorkspace);
            return IsValidWorkspace(full) ? full : null;
        }

        var envWorkspace = _getEnvironmentVariable(WorkspaceEnvVar);
        if (!string.IsNullOrWhiteSpace(envWorkspace))
        {
            var full = Path.GetFullPath(envWorkspace);
            if (IsValidWorkspace(full))
            {
                return full;
            }
        }

        var discovered = FindUpwards(_getCurrentDirectory());
        if (discovered is not null)
        {
            if (autoSaveIfFound)
            {
                var config = _storage.LoadGlobalConfig();
                if (string.IsNullOrWhiteSpace(config.DefaultWorkspace))
                {
                    config.DefaultWorkspace = discovered;
                    _storage.SaveGlobalConfig(config);
                }
            }

            return discovered;
        }

        var savedConfig = _storage.LoadGlobalConfig();
        if (!string.IsNullOrWhiteSpace(savedConfig.DefaultWorkspace) && IsValidWorkspace(savedConfig.DefaultWorkspace))
        {
            return Path.GetFullPath(savedConfig.DefaultWorkspace);
        }

        return null;
    }

    public static bool IsValidWorkspace(string path) =>
        !string.IsNullOrWhiteSpace(path)
        && Directory.Exists(path)
        && File.Exists(Path.Combine(path, CatalogFileName));

    private static string? FindUpwards(string startDirectory)
    {
        var current = new DirectoryInfo(startDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, CatalogFileName)))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        return null;
    }
}

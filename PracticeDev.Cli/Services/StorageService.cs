using System.Text.Json;
using System.Text.Json.Serialization;
using PracticeDev.Cli.Models;

namespace PracticeDev.Cli.Services;

public sealed class StorageService
{
    public const string PracticeLogFileName = "practice-log.local.json";
    public const string PracticeStateFileName = "practice-state.local.json";
    public const string JdsDirectoryName = "jds";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly string _globalConfigPath;

    public StorageService(string? globalConfigPath = null)
    {
        _globalConfigPath = globalConfigPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".practicedev",
            "config.json");
    }

    public string GlobalConfigPath => _globalConfigPath;

    public GlobalConfigDocument LoadGlobalConfig() =>
        ReadJsonOrDefault<GlobalConfigDocument>(_globalConfigPath);

    public void SaveGlobalConfig(GlobalConfigDocument config) =>
        WriteJson(_globalConfigPath, config);

    public CatalogDocument LoadCatalog(string workspaceRoot)
    {
        var path = Path.Combine(workspaceRoot, WorkspaceLocator.CatalogFileName);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Catalog not found at {path}", path);
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<CatalogDocument>(json, JsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize catalog.json.");
    }

    public PracticeLogDocument LoadPracticeLog(string workspaceRoot) =>
        ReadJsonOrDefault<PracticeLogDocument>(Path.Combine(workspaceRoot, PracticeLogFileName));

    public void SavePracticeLog(string workspaceRoot, PracticeLogDocument log) =>
        WriteJson(Path.Combine(workspaceRoot, PracticeLogFileName), log);

    public PracticeStateDocument LoadPracticeState(string workspaceRoot) =>
        ReadJsonOrDefault<PracticeStateDocument>(Path.Combine(workspaceRoot, PracticeStateFileName));

    public void SavePracticeState(string workspaceRoot, PracticeStateDocument state) =>
        WriteJson(Path.Combine(workspaceRoot, PracticeStateFileName), state);

    public string GetJdsDirectory(string workspaceRoot) =>
        Path.Combine(workspaceRoot, JdsDirectoryName);

    public string GetJdSourcePath(string workspaceRoot, string jdName) =>
        Path.Combine(GetJdsDirectory(workspaceRoot), $"{SanitizeName(jdName)}.local.md");

    public string GetJdMatrixPath(string workspaceRoot, string jdName) =>
        Path.Combine(GetJdsDirectory(workspaceRoot), $"{SanitizeName(jdName)}.matrix.local.json");

    public List<string> ListJdNames(string workspaceRoot)
    {
        var dir = GetJdsDirectory(workspaceRoot);
        if (!Directory.Exists(dir))
        {
            return [];
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in Directory.GetFiles(dir, "*.local.md"))
        {
            var fileName = Path.GetFileName(file);
            if (fileName.EndsWith(".local.md", StringComparison.OrdinalIgnoreCase))
            {
                names.Add(fileName[..^".local.md".Length]);
            }
        }

        foreach (var file in Directory.GetFiles(dir, "*.matrix.local.json"))
        {
            var fileName = Path.GetFileName(file);
            if (fileName.EndsWith(".matrix.local.json", StringComparison.OrdinalIgnoreCase))
            {
                names.Add(fileName[..^".matrix.local.json".Length]);
            }
        }

        return names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public JdMatrixDocument? LoadJdMatrix(string workspaceRoot, string jdName)
    {
        var path = GetJdMatrixPath(workspaceRoot, jdName);
        if (!File.Exists(path))
        {
            return null;
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<JdMatrixDocument>(json, JsonOptions);
    }

    public void SaveJdMatrix(string workspaceRoot, string jdName, JdMatrixDocument matrix) =>
        WriteJson(GetJdMatrixPath(workspaceRoot, jdName), matrix);

    public static string SanitizeName(string rawName)
    {
        var chars = rawName.Trim().ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '-')
            .ToArray();
        var cleaned = new string(chars).Trim('-');
        return string.IsNullOrWhiteSpace(cleaned) ? "default" : cleaned;
    }

    private static T ReadJsonOrDefault<T>(string path) where T : new()
    {
        if (!File.Exists(path))
        {
            return new T();
        }

        var json = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new T();
        }

        return JsonSerializer.Deserialize<T>(json, JsonOptions) ?? new T();
    }

    private static void WriteJson<T>(string path, T value)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(value, JsonOptions);
        File.WriteAllText(path, json + Environment.NewLine);
    }
}

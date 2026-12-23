using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

var root = FindRepositoryRoot(args.FirstOrDefault());
var errors = new List<string>();
var assemblies = new Dictionary<string, (string Module, string Path, bool NoEngineReferences)>(StringComparer.Ordinal);

var packageAsmdefs = Directory.EnumerateFiles(Path.Combine(root, "Packages"), "*.asmdef", SearchOption.AllDirectories);
var appDirectory = Path.Combine(root, "Assets", "Camitan", "App");
var appAsmdefs = Directory.Exists(appDirectory)
    ? Directory.EnumerateFiles(appDirectory, "*.asmdef", SearchOption.AllDirectories)
    : Enumerable.Empty<string>();
foreach (var path in packageAsmdefs.Concat(appAsmdefs))
{
    using var document = JsonDocument.Parse(File.ReadAllText(path));
    var json = document.RootElement;
    var name = json.GetProperty("name").GetString();
    if (string.IsNullOrWhiteSpace(name))
    {
        errors.Add($"{Relative(root, path)}: assembly definition has no name.");
        continue;
    }

    var module = FindModule(root, path);
    var noEngine = json.TryGetProperty("noEngineReferences", out var noEngineNode) && noEngineNode.ValueKind == JsonValueKind.True;
    if (!assemblies.TryAdd(name, (module, path, noEngine)))
        errors.Add($"Duplicate assembly definition name '{name}'.");
}

foreach (var assembly in assemblies.Values)
{
    using var document = JsonDocument.Parse(File.ReadAllText(assembly.Path));
    var references = document.RootElement.TryGetProperty("references", out var refs) && refs.ValueKind == JsonValueKind.Array
        ? refs.EnumerateArray().Select(value => value.GetString() ?? string.Empty)
        : Enumerable.Empty<string>();

    if (IsPure(assembly.Module) && !assembly.NoEngineReferences)
        errors.Add($"{Relative(root, assembly.Path)}: pure module '{assembly.Module}' must set noEngineReferences=true.");

    foreach (var reference in references)
    {
        string referenceName;
        if (reference.StartsWith("GUID:", StringComparison.Ordinal))
        {
            var target = assemblies.Values.FirstOrDefault(value => ReadGuid(value.Path) == reference[5..]);
            referenceName = string.IsNullOrEmpty(target.Module) ? string.Empty : target.Module;
        }
        else
        {
            referenceName = assemblies.TryGetValue(reference, out var target) ? target.Module : string.Empty;
        }
        if (string.IsNullOrEmpty(referenceName))
            continue;
        if (IsForbidden(assembly.Module, referenceName))
            errors.Add($"Forbidden assembly dependency: {assembly.Module} -> {referenceName} ({Relative(root, assembly.Path)}).");
    }
}

if (errors.Count > 0)
{
    Console.Error.WriteLine("Architecture checks failed:");
    foreach (var error in errors) Console.Error.WriteLine($" - {error}");
    return 1;
}

Console.WriteLine($"Architecture checks passed ({assemblies.Count} project assembly definition(s)).");
return 0;

static string FindRepositoryRoot(string? supplied)
{
    var start = string.IsNullOrWhiteSpace(supplied) ? Environment.CurrentDirectory : Path.GetFullPath(supplied);
    var directory = new DirectoryInfo(start);
    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
        directory = directory.Parent;
    return directory?.FullName ?? throw new DirectoryNotFoundException("Could not locate the repository root (AGENTS.md).");
}

static string FindModule(string root, string path)
{
    var normalized = path.Replace('\\', '/');
    var app = Path.GetFullPath(Path.Combine(root, "Assets", "Camitan", "App")).Replace('\\', '/');
    if (normalized.StartsWith(app + "/", StringComparison.OrdinalIgnoreCase))
    {
        var relative = normalized[(app.Length + 1)..];
        return relative.StartsWith("Tests/", StringComparison.OrdinalIgnoreCase) ? "App.Tests" : "App";
    }
    var marker = "/Packages/com.camitan.";
    var index = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
    if (index < 0) return "unknown";
    var start = index + marker.Length;
    var end = normalized.IndexOf('/', start);
    return end < 0 ? normalized[start..] : normalized[start..end];
}

static bool IsPure(string module) => module is "foundation" or "game" or "bots" or "session" or "online";

static bool IsForbidden(string from, string to)
{
    if (to == "App" && from != "App.Tests") return true;
    if (from == "game" && to is "bots" or "session") return true;
    if (from == "bots" && to is "session" or "presentation.board" or "presentation.ui" or "presentation.audio") return true;
    if (from is "foundation" or "game" or "bots" or "session" && to == "online") return true;
    if (from == "online" && to is "bots" or "presentation.board" or "presentation.ui" or "presentation.audio" or "content") return true;
    if (from.StartsWith("presentation.", StringComparison.Ordinal) && to == "online") return true;
    if (from == "session" && to is "presentation.board" or "presentation.ui" or "presentation.audio" or "content" or "App") return true;
    if (from == "presentation.board" && to is "bots" or "presentation.ui" or "presentation.audio") return true;
    if (from == "presentation.ui" && to is "bots" or "presentation.board" or "presentation.audio") return true;
    if (from == "presentation.audio" && to is "bots" or "presentation.board" or "presentation.ui") return true;
    return false;
}

static string ReadGuid(string path)
{
    var meta = path + ".meta";
    if (!File.Exists(meta)) return string.Empty;
    foreach (var line in File.ReadLines(meta))
        if (line.StartsWith("guid:", StringComparison.Ordinal)) return line[5..].Trim();
    return string.Empty;
}

static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

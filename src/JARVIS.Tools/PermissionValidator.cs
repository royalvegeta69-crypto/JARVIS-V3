using JARVIS.Core;

namespace JARVIS.Tools;

/// <summary>Local authorization boundary. Model output is never treated as executable code or a path authority.</summary>
public static class PermissionValidator
{
    private static readonly IReadOnlyDictionary<string, string> Applications = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["notepad"] = "notepad.exe",
        ["calculator"] = "calc.exe",
        ["paint"] = "mspaint.exe",
        ["explorer"] = "explorer.exe",
        ["browser"] = "default-browser"
    };

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv", ".json" };

    public static bool IsAllowedApplication(string? app) => !string.IsNullOrWhiteSpace(app) && Applications.ContainsKey(app.Trim());
    public static string GetExecutable(string app) => !string.IsNullOrWhiteSpace(app) && Applications.TryGetValue(app.Trim(), out var executable)
        ? executable : throw new UnauthorizedAccessException("That application is not on JARVIS's allowlist.");

    public static bool IsAllowedTextExtension(string? path) => !string.IsNullOrWhiteSpace(path) && TextExtensions.Contains(Path.GetExtension(path));

    public static bool TryResolveWorkspacePath(string workspaceRoot, string relativePath, out string fullPath)
    {
        fullPath = string.Empty;
        if (string.IsNullOrWhiteSpace(workspaceRoot) || string.IsNullOrWhiteSpace(relativePath)) return false;
        if (Path.IsPathRooted(relativePath)) return false;
        if (relativePath.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
        if (relativePath.Contains(':')) return false;
        try
        {
            var root = Path.GetFullPath(workspaceRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var candidate = Path.GetFullPath(Path.Combine(root, relativePath));
            var prefix = root + Path.DirectorySeparatorChar;
            if (!candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !string.Equals(candidate, root, StringComparison.OrdinalIgnoreCase)) return false;

            // Block existing reparse points to prevent a workspace symlink from escaping the sandbox.
            var relative = Path.GetRelativePath(root, candidate);
            var cursor = root;
            foreach (var part in relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries))
            {
                cursor = Path.Combine(cursor, part);
                if (File.Exists(cursor) || Directory.Exists(cursor))
                {
                    if ((File.GetAttributes(cursor) & FileAttributes.ReparsePoint) != 0) return false;
                }
            }
            fullPath = candidate;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    public static bool IsSafeHttpUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrWhiteSpace(uri.Host);
    }
}

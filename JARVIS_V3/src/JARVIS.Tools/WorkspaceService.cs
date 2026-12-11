using System.Text;
using JARVIS.Core;

namespace JARVIS.Tools;

public sealed class WorkspaceService
{
    public string RootPath { get; }

    public WorkspaceService(string? rootPath = null)
    {
        RootPath = Path.GetFullPath(rootPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), AssistantDefaults.WorkspaceName));
        Directory.CreateDirectory(RootPath);
        if ((File.GetAttributes(RootPath) & FileAttributes.ReparsePoint) != 0)
            throw new UnauthorizedAccessException("The JARVIS workspace folder cannot be a symbolic link or reparse point.");
    }

    public IReadOnlyList<string> List(string relativeDirectory = ".")
    {
        if (!PermissionValidator.TryResolveWorkspacePath(RootPath, relativeDirectory, out var path) || !Directory.Exists(path))
            throw new UnauthorizedAccessException("The requested folder is outside the JARVIS workspace or does not exist.");
        return Directory.EnumerateFileSystemEntries(path)
            .Take(200)
            .Select(item => (Directory.Exists(item) ? "[Folder] " : "[File] ") + Path.GetRelativePath(RootPath, item))
            .ToArray();
    }

    public string ReadText(string relativePath)
    {
        if (!PermissionValidator.IsAllowedTextExtension(relativePath)) throw new UnauthorizedAccessException("Only .txt, .md, .csv and .json files can be read.");
        if (!PermissionValidator.TryResolveWorkspacePath(RootPath, relativePath, out var path) || !File.Exists(path))
            throw new FileNotFoundException("The requested file was not found inside JARVIS_Workspace.");
        var info = new FileInfo(path);
        if (info.Length > AssistantDefaults.MaxTextFileBytes) throw new IOException("This file is larger than the 64 KB reading limit.");
        return File.ReadAllText(path, Encoding.UTF8);
    }

    public string CreateNote(string fileName, string content, Func<string, bool> confirmOverwrite)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(fileName) || !(extension.Equals(".txt", StringComparison.OrdinalIgnoreCase) || extension.Equals(".md", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Use a filename ending in .txt or .md.", nameof(fileName));
        if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || fileName.Contains(Path.DirectorySeparatorChar) || fileName.Contains(Path.AltDirectorySeparatorChar))
            throw new ArgumentException("A note name must be a plain filename, not a path.", nameof(fileName));
        if (Encoding.UTF8.GetByteCount(content ?? string.Empty) > 256 * 1024) throw new IOException("Notes are limited to 256 KB.");
        if (!PermissionValidator.TryResolveWorkspacePath(RootPath, fileName, out var path)) throw new UnauthorizedAccessException("Invalid workspace path.");

        // Re-check immediately before opening. New files use CreateNew, so a file that
        // appears after the check can never be overwritten without a separate approval.
        if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new UnauthorizedAccessException("Symbolic links and reparse points are not allowed in JARVIS_Workspace.");

        var existed = File.Exists(path);
        if (existed && !confirmOverwrite(fileName)) throw new OperationCanceledException("The existing file was not changed.");
        var mode = existed ? FileMode.Create : FileMode.CreateNew;
        using (var stream = new FileStream(path, mode, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            writer.Write(content ?? string.Empty);
        return path;
    }

    public string MoveFile(string sourceRelativePath, string destinationRelativePath, Func<string, bool> confirm)
    {
        if (!PermissionValidator.TryResolveWorkspacePath(RootPath, sourceRelativePath, out var source) || !File.Exists(source))
            throw new FileNotFoundException("The source file was not found in the workspace.");
        if (!PermissionValidator.TryResolveWorkspacePath(RootPath, destinationRelativePath, out var destination))
            throw new UnauthorizedAccessException("The destination must stay inside the workspace.");
        if (Directory.Exists(destination)) throw new IOException("The destination is a folder.");
        if (File.Exists(destination)) throw new IOException("The destination already exists. JARVIS will not overwrite or delete it.");
        if (!confirm($"Move {sourceRelativePath} to {destinationRelativePath}")) throw new OperationCanceledException("Move cancelled by user.");
        var parent = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(parent);
        File.Move(source, destination);
        return destination;
    }
}

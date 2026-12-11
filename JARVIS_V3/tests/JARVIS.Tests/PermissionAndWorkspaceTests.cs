using Xunit;
using System.Text.Json;
using JARVIS.Core;
using JARVIS.Storage;
using JARVIS.Tools;

namespace JARVIS.Tests;

public sealed class PermissionAndWorkspaceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "JarvisTests", Guid.NewGuid().ToString("N"));
    private readonly WorkspaceService _workspace;

    public PermissionAndWorkspaceTests()
    {
        Directory.CreateDirectory(_root);
        _workspace = new WorkspaceService(Path.Combine(_root, "JARVIS_Workspace"));
    }

    [Theory]
    [InlineData("notepad", true)]
    [InlineData("calculator", true)]
    [InlineData("paint", true)]
    [InlineData("explorer", true)]
    [InlineData("browser", true)]
    [InlineData("powershell", false)]
    [InlineData("cmd", false)]
    [InlineData("unknown.exe", false)]
    [InlineData("C:\\Windows\\System32\\cmd.exe", false)]
    public void ApplicationAllowlist_AllowsOnlyExplicitApps(string app, bool expected) =>
        Assert.Equal(expected, PermissionValidator.IsAllowedApplication(app));

    [Theory]
    [InlineData("notes/today.txt", true)]
    [InlineData("../outside.txt", false)]
    [InlineData("..\\outside.txt", false)]
    [InlineData("C:\\Windows\\win.ini", false)]
    [InlineData("\\\\server\\share\\secret.txt", false)]
    public void WorkspacePath_RejectsTraversalAndAbsolutePaths(string path, bool expected)
    {
        var valid = PermissionValidator.TryResolveWorkspacePath(_workspace.RootPath, path, out _);
        Assert.Equal(expected, valid);
    }

    [Fact]
    public void WorkspacePath_ResolvesValidRelativePath()
    {
        Assert.True(PermissionValidator.TryResolveWorkspacePath(_workspace.RootPath, "notes/lesson.txt", out var resolved));
        Assert.StartsWith(_workspace.RootPath, resolved, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CreateNote_CreatesNewTextNote()
    {
        var path = _workspace.CreateNote("first-note.txt", "JARVIS test note", _ => throw new Exception("Confirmation should not be requested for a new note."));
        Assert.True(File.Exists(path));
        Assert.Equal("JARVIS test note", File.ReadAllText(path));
    }

    [Fact]
    public void CreateNote_RequiresConfirmationBeforeOverwrite()
    {
        var path = _workspace.CreateNote("existing.md", "original", _ => false);
        Assert.Throws<OperationCanceledException>(() => _workspace.CreateNote("existing.md", "changed", _ => false));
        Assert.Equal("original", File.ReadAllText(path));
    }

    [Fact]
    public void CreateNote_OverwritesOnlyAfterConfirmation()
    {
        _workspace.CreateNote("replace.txt", "old", _ => true);
        _workspace.CreateNote("replace.txt", "new", _ => true);
        Assert.Equal("new", File.ReadAllText(Path.Combine(_workspace.RootPath, "replace.txt")));
    }

    [Fact]
    public void CreateNote_RejectsNonNoteExtensions()
    {
        Assert.Throws<ArgumentException>(() => _workspace.CreateNote("data.json", "{}", _ => true));
        Assert.Throws<ArgumentException>(() => _workspace.CreateNote("run.ps1", "Write-Output unsafe", _ => true));
    }

    [Fact]
    public void ReadText_RejectsUnsupportedExtensions()
    {
        _workspace.CreateNote("safe.txt", "readable", _ => false);
        Assert.Equal("readable", _workspace.ReadText("safe.txt"));
        Assert.Throws<UnauthorizedAccessException>(() => _workspace.ReadText("secret.exe"));
    }

    [Fact]
    public void ReadText_RejectsFilesOverSizeLimit()
    {
        File.WriteAllText(Path.Combine(_workspace.RootPath, "large.txt"), new string('x', AssistantDefaults.MaxTextFileBytes + 1));
        Assert.Throws<IOException>(() => _workspace.ReadText("large.txt"));
    }

    [Fact]
    public void MoveFile_RequiresApprovalAndDoesNotOverwrite()
    {
        _workspace.CreateNote("source.txt", "contents", _ => false);
        Assert.Throws<OperationCanceledException>(() => _workspace.MoveFile("source.txt", "archive/source.txt", _ => false));
        Assert.True(File.Exists(Path.Combine(_workspace.RootPath, "source.txt")));
        var target = _workspace.MoveFile("source.txt", "archive/source.txt", _ => true);
        Assert.True(File.Exists(target));
        Assert.False(File.Exists(Path.Combine(_workspace.RootPath, "source.txt")));
    }

    [Fact]
    public void MoveFile_DoesNotReplaceDestination()
    {
        _workspace.CreateNote("source.txt", "source", _ => false);
        _workspace.CreateNote("target.txt", "target", _ => false);
        Assert.Throws<IOException>(() => _workspace.MoveFile("source.txt", "target.txt", _ => true));
        Assert.Equal("target", File.ReadAllText(Path.Combine(_workspace.RootPath, "target.txt")));
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("http://localhost:8080", true)]
    [InlineData("file:///C:/Windows/win.ini", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("not a url", false)]
    public void UrlValidator_AllowsOnlyHttpAndHttps(string url, bool expected) =>
        Assert.Equal(expected, PermissionValidator.IsSafeHttpUrl(url));

    [Fact]
    public async Task UnknownTool_IsRejectedWithoutExecution()
    {
        var activity = new ActivityLogStore(Path.Combine(_root, "logs"));
        var executor = new DesktopToolExecutor(_workspace, new ReminderStore(Path.Combine(_root, "reminders")), new DenyConfirmation(), activity);
        using var args = JsonDocument.Parse("{}");
        var result = await executor.ExecuteAsync("run_shell_command", args.RootElement);
        Assert.False(result.Success);
        Assert.Contains("not available", result.Output, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private sealed class DenyConfirmation : IConfirmationService
    {
        public Task<bool> ConfirmAsync(PendingAction action, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }
}

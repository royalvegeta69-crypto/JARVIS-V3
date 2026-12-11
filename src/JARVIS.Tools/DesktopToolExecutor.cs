using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using JARVIS.Core;
using JARVIS.Storage;

namespace JARVIS.Tools;

public sealed class DesktopToolExecutor : IAssistantToolExecutor
{
    private readonly WorkspaceService _workspace;
    private readonly ReminderStore _reminders;
    private readonly IConfirmationService _confirmation;
    private readonly ActivityLogStore _activity;
    public event Action<ActivityEntry>? ActivityRecorded;

    public DesktopToolExecutor(WorkspaceService workspace, ReminderStore reminders, IConfirmationService confirmation, ActivityLogStore activity)
    {
        _workspace = workspace;
        _reminders = reminders;
        _confirmation = confirmation;
        _activity = activity;
    }

    public async Task<ToolExecutionResult> ExecuteAsync(string name, JsonElement arguments, CancellationToken cancellationToken = default)
    {
        var started = DateTimeOffset.Now;
        var confirmationRequired = false;
        ToolExecutionResult result;
        try
        {
            result = name switch
            {
                "launch_approved_app" => LaunchApp(GetString(arguments, "app")),
                "workspace_list" => ListWorkspace(GetOptionalString(arguments, "relative_directory") ?? "."),
                "workspace_read_text" => ReadText(GetString(arguments, "relative_path")),
                "workspace_create_note" => await CreateNoteAsync(GetString(arguments, "file_name"), GetString(arguments, "content"), cancellationToken),
                "workspace_move_file" => await MoveFileAsync(GetString(arguments, "source_path"), GetString(arguments, "destination_path"), cancellationToken),
                "workspace_open_file" => OpenWorkspaceFile(GetString(arguments, "relative_path")),
                "get_local_datetime" => GetDateTime(),
                "get_system_info" => GetSystemInfo(),
                "create_reminder" => CreateReminder(GetString(arguments, "text"), GetString(arguments, "due_at")),
                "list_reminders" => ListReminders(),
                _ => ToolExecutionResult.Fail("That action is not available. I can only use the named, locally approved tools.")
            };
            confirmationRequired = result.ConfirmationRequired;
        }
        catch (OperationCanceledException)
        {
            result = ToolExecutionResult.Fail("Action cancelled. No change was made.");
        }
        catch (UnauthorizedAccessException ex)
        {
            result = ToolExecutionResult.Fail(ex.Message);
        }
        catch (FileNotFoundException)
        {
            result = ToolExecutionResult.Fail("The requested file or folder could not be found inside JARVIS_Workspace.");
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or FormatException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            result = ToolExecutionResult.Fail($"The action could not be completed: {SafeMessage(ex)}");
        }

        var entry = new ActivityEntry(started, name, result.Success ? "Completed" : "Not completed", result.Success, confirmationRequired, result.Success ? "Action completed." : "Action did not complete.");
        try { _activity.Append(entry); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* UI action still returns its real result if the audit disk is unavailable. */ }
        ActivityRecorded?.Invoke(entry);
        return result;
    }

    private static ToolExecutionResult LaunchApp(string app)
    {
        app = app?.Trim() ?? string.Empty;
        if (!PermissionValidator.IsAllowedApplication(app)) return ToolExecutionResult.Fail("Blocked: that app is not on the allowlist. Allowed apps: Notepad, Calculator, Paint, File Explorer, default browser.");
        if (app.Equals("browser", StringComparison.OrdinalIgnoreCase))
        {
            if (Process.Start(new ProcessStartInfo { FileName = "https://www.google.com", UseShellExecute = true }) is null)
                return ToolExecutionResult.Fail("Windows did not start the default browser.");
            return ToolExecutionResult.Ok("Opened the default browser.");
        }
        var executable = PermissionValidator.GetExecutable(app);
        var start = new ProcessStartInfo { FileName = executable, UseShellExecute = true };
        if (app.Equals("explorer", StringComparison.OrdinalIgnoreCase)) start.ArgumentList.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        if (Process.Start(start) is null) return ToolExecutionResult.Fail($"Windows did not start {app}.");
        return ToolExecutionResult.Ok($"Opened {app}.");
    }

    private ToolExecutionResult ListWorkspace(string relativeDirectory)
    {
        var items = _workspace.List(relativeDirectory);
        return ToolExecutionResult.Ok(items.Count == 0 ? "JARVIS_Workspace is empty." : string.Join(Environment.NewLine, items));
    }

    private ToolExecutionResult ReadText(string relativePath) => ToolExecutionResult.Ok(_workspace.ReadText(relativePath));

    private async Task<ToolExecutionResult> CreateNoteAsync(string fileName, string content, CancellationToken cancellationToken)
    {
        var existing = PermissionValidator.TryResolveWorkspacePath(_workspace.RootPath, fileName, out var path) && File.Exists(path);
        var overwriteApproved = false;
        if (existing)
        {
            overwriteApproved = await _confirmation.ConfirmAsync(new PendingAction("Overwrite note", $"Replace the existing file '{fileName}' in JARVIS_Workspace?", true), cancellationToken);
            if (!overwriteApproved) return new ToolExecutionResult(false, "Overwrite declined. The existing file was left unchanged.", true);
        }
        // If a file appears after the first check, the workspace service's callback
        // denies replacement because no approval was shown for that file.
        var saved = _workspace.CreateNote(fileName, content, _ => overwriteApproved);
        return ToolExecutionResult.Ok($"Note saved as {Path.GetFileName(saved)}.", existing);
    }

    private async Task<ToolExecutionResult> MoveFileAsync(string source, string destination, CancellationToken cancellationToken)
    {
        var approved = await _confirmation.ConfirmAsync(new PendingAction("Move workspace file", $"Move '{source}' to '{destination}' within JARVIS_Workspace?", true), cancellationToken);
        if (!approved) return new ToolExecutionResult(false, "Move cancelled. No file was moved.", true);
        var moved = _workspace.MoveFile(source, destination, _ => true);
        return ToolExecutionResult.Ok($"Moved file to {Path.GetRelativePath(_workspace.RootPath, moved)}.", true);
    }

    private ToolExecutionResult OpenWorkspaceFile(string relativePath)
    {
        if (!PermissionValidator.TryResolveWorkspacePath(_workspace.RootPath, relativePath, out var path) || !File.Exists(path))
            return ToolExecutionResult.Fail("That file does not exist in JARVIS_Workspace.");
        if (!PermissionValidator.IsAllowedTextExtension(path)) return ToolExecutionResult.Fail("For safety, JARVIS can open only .txt, .md, .csv and .json workspace files.");
        if (Process.Start(new ProcessStartInfo { FileName = "notepad.exe", UseShellExecute = true, ArgumentList = { path } }) is null)
            return ToolExecutionResult.Fail("Windows did not start Notepad.");
        return ToolExecutionResult.Ok($"Opened {Path.GetFileName(path)} in Notepad.");
    }

    private static ToolExecutionResult GetDateTime() => ToolExecutionResult.Ok(DateTimeOffset.Now.ToString("dddd, dd MMMM yyyy, hh:mm tt zzz"));

    private static ToolExecutionResult GetSystemInfo() => ToolExecutionResult.Ok($"Operating system: {Environment.OSVersion}; Architecture: {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}; .NET runtime: {Environment.Version}; Processor count: {Environment.ProcessorCount}.");

    private ToolExecutionResult CreateReminder(string text, string dueAt)
    {
        if (!DateTimeOffset.TryParse(dueAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) return ToolExecutionResult.Fail("Please provide the reminder time as an ISO 8601 date and time, including a timezone offset.");
        _reminders.Add(text, parsed);
        return ToolExecutionResult.Ok($"Saved your reminder for {parsed.LocalDateTime:g}. It is stored locally; this version does not display a notification while closed.");
    }

    private ToolExecutionResult ListReminders()
    {
        var rows = _reminders.Read().OrderBy(x => x.DueAt).Take(50).ToArray();
        return ToolExecutionResult.Ok(rows.Length == 0 ? "There are no saved reminders." : string.Join(Environment.NewLine, rows.Select(x => $"{x.DueAt.LocalDateTime:g} — {x.Text}")));
    }

    private static string GetString(JsonElement args, string name)
    {
        if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            return value.GetString() ?? string.Empty;
        throw new ArgumentException($"The tool argument '{name}' is missing or invalid.");
    }

    private static string? GetOptionalString(JsonElement args, string name) => args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static string SafeMessage(Exception ex) => ex is System.ComponentModel.Win32Exception ? "Windows could not start the requested application." : ex.Message;
}

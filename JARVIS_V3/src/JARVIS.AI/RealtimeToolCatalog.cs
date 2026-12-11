using System.Text.Json;

namespace JARVIS.AI;

internal static class RealtimeToolCatalog
{
    public static JsonElement Create() => JsonSerializer.SerializeToElement(new object[]
    {
        Function("launch_approved_app", "Launch one of the explicitly approved desktop apps. Never invent another app id.", new { app = StringProperty("Application id.", new[] { "notepad", "calculator", "paint", "explorer", "browser" }) }, new[] { "app" }),
        Function("workspace_list", "List files and folders only inside JARVIS_Workspace.", new { relative_directory = StringProperty("Workspace-relative folder. Use . for the workspace root.") }, Array.Empty<string>()),
        Function("workspace_read_text", "Read a small text document only from JARVIS_Workspace.", new { relative_path = StringProperty("Workspace-relative .txt, .md, .csv or .json path.") }, new[] { "relative_path" }),
        Function("workspace_create_note", "Create a .txt or .md note inside JARVIS_Workspace. Existing files require user confirmation.", new { file_name = StringProperty("Plain filename ending in .txt or .md."), content = StringProperty("Note contents.") }, new[] { "file_name", "content" }),
        Function("workspace_move_file", "Move a file from one location to another within JARVIS_Workspace. User confirmation is required; destinations are never overwritten.", new { source_path = StringProperty("Workspace-relative existing file."), destination_path = StringProperty("Workspace-relative destination filename or path.") }, new[] { "source_path", "destination_path" }),
        Function("workspace_open_file", "Open a text file from JARVIS_Workspace in Notepad.", new { relative_path = StringProperty("Workspace-relative .txt, .md, .csv or .json path.") }, new[] { "relative_path" }),
        Function("get_local_datetime", "Get the computer's local date and time.", new { }, Array.Empty<string>()),
        Function("get_system_info", "Get non-sensitive operating system and runtime information.", new { }, Array.Empty<string>()),
        Function("create_reminder", "Save a reminder locally. The current version stores it but does not notify while the app is closed.", new { text = StringProperty("Reminder text."), due_at = StringProperty("Future ISO 8601 date-time with timezone offset.", format: "date-time") }, new[] { "text", "due_at" }),
        Function("list_reminders", "List reminders saved locally.", new { }, Array.Empty<string>())
    });

    private static object Function(string name, string description, object properties, string[] required) => new
    {
        type = "function", name, description,
        parameters = new { type = "object", properties, required, additionalProperties = false }
    };

    private static object StringProperty(string description, string[]? values = null, string? format = null)
    {
        if (values is not null) return new { type = "string", description, @enum = values };
        if (format is not null) return new { type = "string", description, format };
        return new { type = "string", description };
    }
}

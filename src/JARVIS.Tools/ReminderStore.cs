using System.Text.Json;

namespace JARVIS.Tools;

public sealed record LocalReminder(string Text, DateTimeOffset DueAt, DateTimeOffset CreatedAt);

/// <summary>Stores reminders locally. It does not create hidden scheduled tasks or background startup jobs.</summary>
public sealed class ReminderStore
{
    private readonly string _path;
    public ReminderStore(string? directory = null)
    {
        var root = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JARVIS", "V3");
        Directory.CreateDirectory(root);
        _path = Path.Combine(root, "reminders.json");
    }

    public void Add(string text, DateTimeOffset dueAt)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Reminder text is required.", nameof(text));
        if (dueAt <= DateTimeOffset.Now) throw new ArgumentOutOfRangeException(nameof(dueAt), "Reminder time must be in the future.");
        var rows = Read().ToList();
        rows.Add(new LocalReminder(text.Trim(), dueAt, DateTimeOffset.Now));
        File.WriteAllText(_path, JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true }));
    }

    public IReadOnlyList<LocalReminder> Read()
    {
        if (!File.Exists(_path)) return [];
        try { return JsonSerializer.Deserialize<List<LocalReminder>>(File.ReadAllText(_path)) ?? []; }
        catch (JsonException) { return []; }
    }
}

using System.Text.Json;
using JARVIS.Core;

namespace JARVIS.Storage;

/// <summary>Stores action metadata only. It deliberately does not store chat contents or secrets.</summary>
public sealed class ActivityLogStore
{
    private readonly string _path;
    private readonly object _sync = new();

    public ActivityLogStore(string? directory = null)
    {
        var root = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JARVIS", "V3");
        Directory.CreateDirectory(root);
        _path = Path.Combine(root, "activity.jsonl");
    }

    public void Append(ActivityEntry entry)
    {
        lock (_sync) File.AppendAllText(_path, JsonSerializer.Serialize(entry) + Environment.NewLine);
    }

    public IReadOnlyList<ActivityEntry> ReadRecent(int maximum = 50)
    {
        lock (_sync)
        {
            if (!File.Exists(_path)) return [];
            var rows = new List<ActivityEntry>();
            foreach (var line in File.ReadLines(_path).Reverse().Take(Math.Clamp(maximum, 1, 500)))
            {
                try { var item = JsonSerializer.Deserialize<ActivityEntry>(line); if (item is not null) rows.Add(item); }
                catch (JsonException) { /* Ignore a partially written/corrupt log line. */ }
            }
            return rows;
        }
    }
}

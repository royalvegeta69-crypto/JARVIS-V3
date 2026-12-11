using System.Text.Json;
using JARVIS.Core;

namespace JARVIS.Storage;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _settingsPath;

    public SettingsStore(string? directory = null)
    {
        var root = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JARVIS", "V3");
        Directory.CreateDirectory(root);
        _settingsPath = Path.Combine(root, "settings.json");
    }

    public AssistantSettings Load()
    {
        try
        {
            if (!File.Exists(_settingsPath)) return new AssistantSettings();
            var settings = JsonSerializer.Deserialize<AssistantSettings>(File.ReadAllText(_settingsPath), JsonOptions) ?? new AssistantSettings();
            return settings with
            {
                Model = AssistantDefaults.IsSupportedModel(settings.Model) ? settings.Model : AssistantDefaults.DefaultModel,
                Voice = AssistantDefaults.IsSupportedVoice(settings.Voice) ? settings.Voice : "marin"
            };
        }
        catch (IOException) { return new AssistantSettings(); }
        catch (JsonException) { return new AssistantSettings(); }
    }

    public void Save(AssistantSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var temp = _settingsPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(temp, _settingsPath, true);
    }
}

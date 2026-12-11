using System.Windows;
using JARVIS.Audio;
using JARVIS.Core;
using JARVIS.Security;
using JARVIS.Storage;
using JARVIS.Tools;

namespace JARVIS.App;

public partial class SettingsWindow : Window
{
    private readonly ProtectedSecretStore _secretStore;
    private readonly WindowsStartupManager _startupManager;
    private readonly AssistantSettings _initial;
    public AssistantSettings? SavedSettings { get; private set; }

    public SettingsWindow(AssistantSettings settings, ProtectedSecretStore secretStore, WindowsStartupManager startupManager)
    {
        InitializeComponent();
        _initial = settings;
        _secretStore = secretStore;
        _startupManager = startupManager;
        LoadSettings();
    }

    private void LoadSettings()
    {
        SelectCombo(ModelBox, _initial.Model);
        SelectCombo(VoiceBox, _initial.Voice);
        SelectCombo(LanguageBox, _initial.Language);
        var microphones = AudioDevices.GetMicrophones();
        var speakers = AudioDevices.GetSpeakers();
        MicrophoneBox.ItemsSource = microphones;
        SpeakerBox.ItemsSource = speakers;
        MicrophoneBox.SelectedValue = microphones.Any(x => x.Number == _initial.InputDeviceNumber) ? _initial.InputDeviceNumber : (microphones.FirstOrDefault()?.Number ?? -1);
        SpeakerBox.SelectedValue = speakers.Any(x => x.Number == _initial.OutputDeviceNumber) ? _initial.OutputDeviceNumber : -1;
        StartupBox.IsChecked = _startupManager.IsEnabled();
        ApiKeyStatus.Text = _secretStore.HasSecret ? "An encrypted API key is saved for this Windows account." : "No API key saved.";
    }

    private static void SelectCombo(System.Windows.Controls.ComboBox combo, string value)
    {
        foreach (var item in combo.Items.OfType<System.Windows.Controls.ComboBoxItem>())
        {
            if (string.Equals(item.Content?.ToString(), value, StringComparison.OrdinalIgnoreCase)) { combo.SelectedItem = item; return; }
        }
        combo.SelectedIndex = 0;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var key = ApiKeyBox.Password.Trim();
            if (key.Length > 0)
            {
                if (!AssistantDefaults.IsValidApiKey(key))
                {
                    MessageBox.Show(this, "The API key format does not look valid. Check the key and try again.", "JARVIS Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                _secretStore.Save(key);
                ApiKeyBox.Clear();
            }

            var settings = _initial with
            {
                Model = SelectedText(ModelBox, AssistantDefaults.DefaultModel),
                Voice = SelectedText(VoiceBox, "marin"),
                Language = SelectedText(LanguageBox, "Bangla-first"),
                InputDeviceNumber = MicrophoneBox.SelectedValue is int mic ? mic : -1,
                OutputDeviceNumber = SpeakerBox.SelectedValue is int speaker ? speaker : -1,
                LaunchAtStartup = StartupBox.IsChecked == true
            };

            var executable = Environment.ProcessPath;
            if (executable is null || !File.Exists(executable)) throw new InvalidOperationException("Windows could not locate the running JARVIS executable. Startup setting was not changed.");
            _startupManager.SetEnabled(settings.LaunchAtStartup, executable);
            SavedSettings = settings;
            DialogResult = true;
            Close();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.Cryptography.CryptographicException or PlatformNotSupportedException)
        {
            MessageBox.Show(this, ex.Message, "Could not save settings", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string SelectedText(System.Windows.Controls.ComboBox combo, string fallback) => (combo.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? fallback;

    private void RemoveKeyButton_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Remove the saved OpenAI API key from this Windows account?", "Remove API key", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            _secretStore.Remove();
            ApiKeyBox.Clear();
            ApiKeyStatus.Text = "No API key saved.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"Could not remove the saved key: {ex.Message}", "JARVIS Settings", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();
}

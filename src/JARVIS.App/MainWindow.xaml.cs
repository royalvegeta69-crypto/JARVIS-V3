using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using WpfMessageBox = System.Windows.MessageBox;
using JARVIS.AI;
using JARVIS.Audio;
using JARVIS.Core;
using JARVIS.Security;
using JARVIS.Storage;
using JARVIS.Tools;
using Forms = System.Windows.Forms;

namespace JARVIS.App;

public partial class MainWindow : Window
{
    private readonly SettingsStore _settingsStore;
    private readonly ProtectedSecretStore _secretStore;
    private readonly ActivityLogStore _activityStore;
    private readonly WorkspaceService _workspace;
    private readonly ReminderStore _reminderStore;
    private readonly WindowsStartupManager _startupManager;
    private readonly RealtimeAssistantClient _assistant;
    private readonly MicrophoneCapture _microphone;
    private AudioPlayback _playback;
    private readonly ObservableCollection<TranscriptLine> _transcript = [];
    private readonly ObservableCollection<ActivityLine> _activity = [];
    private AssistantSettings _settings;
    private Forms.NotifyIcon? _trayIcon;
    private bool _isHolding;
    private bool _isStoppingTalk;
    private bool _finalClose;
    private TranscriptLine? _currentAssistantLine;
    private readonly StringBuilder _assistantTextBuffer = new();

    public MainWindow()
    {
        InitializeComponent();
        var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JARVIS", "V3");
        Directory.CreateDirectory(appData);
        _settingsStore = new SettingsStore(appData);
        _secretStore = new ProtectedSecretStore(appData);
        _activityStore = new ActivityLogStore(appData);
        _workspace = new WorkspaceService(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), AssistantDefaults.WorkspaceName));
        _reminderStore = new ReminderStore(appData);
        _startupManager = new WindowsStartupManager();
        _settings = _settingsStore.Load();
        _playback = new AudioPlayback(_settings.OutputDeviceNumber);
        _microphone = new MicrophoneCapture();
        var confirmation = new WindowConfirmationService(this, Dispatcher);
        var tools = new DesktopToolExecutor(_workspace, _reminderStore, confirmation, _activityStore);
        tools.ActivityRecorded += AddActivity;
        _assistant = new RealtimeAssistantClient(tools);
        _assistant.StatusChanged += UpdateStatus;
        _assistant.ErrorReceived += ShowAssistantError;
        _assistant.AudioReceived += PlayAudio;
        _assistant.TranscriptReceived += HandleTranscript;
        _assistant.ResponseStarted += ResetAssistantTranscript;
        _microphone.AudioCaptured += OnAudioCaptured;
        _microphone.AudioCapturedError += ShowAssistantError;

        TranscriptItems.ItemsSource = _transcript;
        ActivityItems.ItemsSource = _activity;
        _transcript.Add(new TranscriptLine(MessageSpeaker.System, "জার্ভিস প্রস্তুত। Connect করুন, তারপর কথা বলার সময় PTT বোতামটি চেপে ধরে রাখুন।"));
        foreach (var row in _activityStore.ReadRecent(12).Reverse()) AddActivity(row);
        SetConnectionUi(false);
        SessionDetailText.Text = $"Workspace: {_workspace.RootPath}";
        InitializeTrayIcon();
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var apiKey = _secretStore.Read();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                var dialog = new SettingsWindow(_settings, _secretStore, _startupManager) { Owner = this };
                if (dialog.ShowDialog() == true && dialog.SavedSettings is { } saved)
                {
                    _settings = saved;
                    _settingsStore.Save(_settings);
                    ResetAudioDevices();
                    apiKey = _secretStore.Read();
                }
            }
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                AddTranscript(MessageSpeaker.System, "Settings-এ OpenAI API key যোগ না করা পর্যন্ত সংযোগ করা যাবে না।");
                return;
            }

            ConnectButton.IsEnabled = false;
            SessionStateText.Text = "Connecting";
            SessionDetailText.Text = "Creating a short-lived secure Realtime token…";
            await _assistant.ConnectAsync(apiKey, _settings);
            SetConnectionUi(true);
        }
        catch (Exception ex)
        {
            SetConnectionUi(false);
            ShowAssistantError(ex.Message);
        }
        finally { ConnectButton.IsEnabled = !_assistant.IsConnected; }
    }

    private async void DisconnectButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await StopTalkingAsync(sendSilence: false);
            _playback.Clear();
            await _assistant.DisconnectAsync();
        }
        catch (Exception ex) { ShowAssistantError($"Disconnect failed: {ex.Message}"); }
        finally { SetConnectionUi(_assistant.IsConnected); }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new SettingsWindow(_settings, _secretStore, _startupManager) { Owner = this };
            if (dialog.ShowDialog() != true || dialog.SavedSettings is not { } saved) return;
            var sessionConfigurationChanged = _settings.Model != saved.Model || _settings.Voice != saved.Voice || _settings.Language != saved.Language;
            _settings = saved;
            _settingsStore.Save(_settings);
            try { ResetAudioDevices(); }
            catch (Exception ex) { ShowAssistantError($"Settings saved, but audio device setup failed: {ex.Message}"); }
            if (sessionConfigurationChanged && _assistant.IsConnected)
            {
                _ = DisconnectAfterSettingsChangeAsync();
                AddTranscript(MessageSpeaker.System, "Voice/model/language settings changed. Reconnect to apply them to the next session.");
            }
            SessionDetailText.Text = $"Model: {_settings.Model} · Voice: {_settings.Voice}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            ShowAssistantError($"Could not save settings: {ex.Message}");
        }
    }

    private async Task DisconnectAfterSettingsChangeAsync()
    {
        try { await _assistant.DisconnectAsync(); }
        catch (Exception ex) { ShowAssistantError($"Disconnect after settings change: {ex.Message}"); }
        finally { SetConnectionUi(false); }
    }

    private void ResetAudioDevices()
    {
        _playback.Dispose();
        _playback = new AudioPlayback(_settings.OutputDeviceNumber);
    }

    private void SendButton_Click(object sender, RoutedEventArgs e) => _ = SendTypedMessageAsync();

    private async Task SendTypedMessageAsync()
    {
        var text = MessageInput.Text.Trim();
        if (text.Length == 0) return;
        if (!_assistant.IsConnected)
        {
            AddTranscript(MessageSpeaker.System, "আগে JARVIS-কে Connect করুন।");
            return;
        }
        MessageInput.Clear();
        AddTranscript(MessageSpeaker.User, text);
        try { await _assistant.SendTextAsync(text); }
        catch (Exception ex) { ShowAssistantError(ex.Message); }
    }

    private void MessageInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            e.Handled = true;
            _ = SendTypedMessageAsync();
        }
    }

    private void TalkButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        StartTalking();
        TalkButton.CaptureMouse();
    }

    private void TalkButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _ = StopTalkingAsync(sendSilence: true);
        if (TalkButton.IsMouseCaptured) TalkButton.ReleaseMouseCapture();
    }

    private void TalkButton_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_isHolding) _ = StopTalkingAsync(sendSilence: true);
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Space || e.IsRepeat || Keyboard.FocusedElement is System.Windows.Controls.TextBox or System.Windows.Controls.PasswordBox) return;
        e.Handled = true;
        StartTalking();
    }

    private void Window_PreviewKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Space && _isHolding)
        {
            e.Handled = true;
            _ = StopTalkingAsync(sendSilence: true);
        }
    }

    private void StartTalking()
    {
        if (_isHolding || _isStoppingTalk) return;
        if (!_assistant.IsConnected)
        {
            SessionDetailText.Text = "Connect JARVIS before using the microphone.";
            return;
        }
        try
        {
            _playback.Clear();
            _ = CancelCurrentResponseAsync();
            _microphone.Start(_settings.InputDeviceNumber);
            _isHolding = true;
            MicDot.Fill = MediaBrushes.OrangeRed;
            MicStatusText.Text = "MICROPHONE ACTIVE · YOU ARE HOLDING PTT";
            SessionStateText.Text = "Listening";
            SessionDetailText.Text = "Audio is being streamed while you hold the button.";
        }
        catch (Exception ex) { ShowAssistantError(ex.Message); }
    }

    private async Task CancelCurrentResponseAsync()
    {
        try { await _assistant.CancelResponseAsync(); } catch (Exception ex) { ShowAssistantError(ex.Message); }
    }

    private async Task StopTalkingAsync(bool sendSilence)
    {
        if (!_isHolding && !_microphone.IsCapturing) return;
        _isHolding = false;
        _isStoppingTalk = true;
        try
        {
            if (sendSilence && _assistant.IsConnected)
                await _microphone.StopAsync(pcm => _assistant.SendAudioAsync(pcm));
            else _microphone.Stop();
        }
        catch (ObjectDisposedException)
        {
            // A push-to-talk release can race the final shutdown; no additional capture is allowed.
        }
        catch (Exception ex) { ShowAssistantError($"Microphone stopped: {ex.Message}"); }
        finally
        {
            MicDot.Fill = MediaBrushes.SlateGray;
            MicStatusText.Text = "MICROPHONE OFF · PUSH-TO-TALK ONLY";
            if (_assistant.IsConnected)
            {
                SessionStateText.Text = "Connected";
                SessionDetailText.Text = "Waiting for the assistant response.";
            }
            _isStoppingTalk = false;
        }
    }

    private void OnAudioCaptured(byte[] audio)
    {
        _ = SendCapturedAudioAsync(audio);
    }

    private async Task SendCapturedAudioAsync(byte[] audio)
    {
        try { await _assistant.SendAudioAsync(audio); }
        catch (Exception ex) { ShowAssistantError(ex.Message); }
    }

    private void PlayAudio(byte[] audio)
    {
        Dispatcher.InvokeAsync(() =>
        {
            try { _playback.AddAudio(audio); }
            catch (Exception ex) { SessionDetailText.Text = ex.Message; }
        });
    }

    private void ResetAssistantTranscript()
    {
        Dispatcher.InvokeAsync(() =>
        {
            _currentAssistantLine = null;
            _assistantTextBuffer.Clear();
        });
    }

    private void HandleTranscript(string text, MessageSpeaker speaker, bool isFinal)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (speaker == MessageSpeaker.User)
            {
                if (isFinal) AddTranscript(MessageSpeaker.User, text);
                return;
            }
            if (speaker != MessageSpeaker.Assistant) return;
            if (!isFinal)
            {
                if (_currentAssistantLine is null)
                {
                    _assistantTextBuffer.Clear();
                    _currentAssistantLine = new TranscriptLine(MessageSpeaker.Assistant, string.Empty);
                    _transcript.Add(_currentAssistantLine);
                }
                _assistantTextBuffer.Append(text);
                _currentAssistantLine.Text = _assistantTextBuffer.ToString();
            }
            else
            {
                if (_currentAssistantLine is null) AddTranscript(MessageSpeaker.Assistant, text);
                else
                {
                    _currentAssistantLine.Text = text;
                    _currentAssistantLine = null;
                    _assistantTextBuffer.Clear();
                }
            }
            ScrollTranscriptToEnd();
        });
    }

    private void UpdateStatus(string status)
    {
        Dispatcher.InvokeAsync(() =>
        {
            var connected = _assistant.IsConnected;
            StatusText.Text = connected ? "ONLINE" : "OFFLINE";
            StatusDot.Fill = connected ? MediaBrushes.LimeGreen : MediaBrushes.SlateGray;
            SessionDetailText.Text = status;
            if (connected) SessionStateText.Text = "Connected";
            SetConnectionUi(connected);
        });
    }

    private void ShowAssistantError(string error)
    {
        Dispatcher.InvokeAsync(() =>
        {
            SessionStateText.Text = "Attention required";
            SessionDetailText.Text = error;
            AddTranscript(MessageSpeaker.System, "সমস্যা: " + error);
        });
    }

    private void SetConnectionUi(bool connected)
    {
        ConnectButton.IsEnabled = !connected;
        DisconnectButton.IsEnabled = connected;
        StatusText.Text = connected ? "ONLINE" : "OFFLINE";
        StatusDot.Fill = connected ? MediaBrushes.LimeGreen : MediaBrushes.SlateGray;
        if (!connected) SessionStateText.Text = "Idle";
    }

    private void AddTranscript(MessageSpeaker speaker, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        _transcript.Add(new TranscriptLine(speaker, text));
        while (_transcript.Count > 300) _transcript.RemoveAt(0);
        ScrollTranscriptToEnd();
    }

    private void ScrollTranscriptToEnd()
    {
        if (TranscriptScroll is not null) TranscriptScroll.ScrollToEnd();
    }

    private void AddActivity(ActivityEntry entry)
    {
        Dispatcher.InvokeAsync(() =>
        {
            _activity.Insert(0, new ActivityLine(entry));
            while (_activity.Count > 30) _activity.RemoveAt(_activity.Count - 1);
        });
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        _transcript.Clear();
        _transcript.Add(new TranscriptLine(MessageSpeaker.System, "Transcript view cleared. The current Realtime session context remains active until disconnect."));
        _currentAssistantLine = null;
        _assistantTextBuffer.Clear();
    }

    private void InitializeTrayIcon()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Text = "JARVIS V3 — push-to-talk assistant",
            Icon = System.Drawing.SystemIcons.Application,
            Visible = true,
            ContextMenuStrip = new Forms.ContextMenuStrip()
        };
        _trayIcon.ContextMenuStrip.Items.Add("Open JARVIS", null, (_, _) => RestoreFromTray());
        _trayIcon.ContextMenuStrip.Items.Add("Exit", null, (_, _) => Close());
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState != WindowState.Minimized) return;
        Hide();
        ShowInTaskbar = false;
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        // A lost focus while holding PTT must never leave the microphone running.
        if (_isHolding) _ = StopTalkingAsync(sendSilence: true);
    }

    private void RestoreFromTray()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = WindowState.Normal;
        Activate();
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_finalClose) return;
        e.Cancel = true;
        _finalClose = true;
        try
        {
            await StopTalkingAsync(sendSilence: false);
            _playback.Clear();
            await _assistant.DisposeAsync();
        }
        catch (Exception ex)
        {
            AddTranscript(MessageSpeaker.System, $"Shutdown warning: {ex.Message}");
        }
        finally
        {
            try { _microphone.Dispose(); } catch (Exception) { }
            try { _playback.Dispose(); } catch (Exception) { }
            if (_trayIcon is not null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            Close();
        }
    }

    private sealed class WindowConfirmationService(Window owner, System.Windows.Threading.Dispatcher dispatcher) : IConfirmationService
    {
        public async Task<bool> ConfirmAsync(PendingAction action, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return await dispatcher.InvokeAsync(() =>
            {
                var message = action.Description + "\n\nJARVIS will not continue unless you approve.";
                return WpfMessageBox.Show(owner, message, $"Confirm: {action.Name}", MessageBoxButton.YesNo, action.IsSensitive ? MessageBoxImage.Warning : MessageBoxImage.Question) == MessageBoxResult.Yes;
            });
        }
    }

    private sealed class TranscriptLine : INotifyPropertyChanged
    {
        private string _text;
        public MessageSpeaker Speaker { get; }
        public string Text { get => _text; set { _text = value; OnPropertyChanged(); } }
        public string SpeakerLabel => Speaker switch { MessageSpeaker.User => "YOU", MessageSpeaker.Assistant => "JARVIS", _ => "SYSTEM" };
        public System.Windows.Media.Brush SpeakerColor => Speaker switch { MessageSpeaker.User => MediaBrushes.LightSkyBlue, MessageSpeaker.Assistant => MediaBrushes.Aquamarine, _ => MediaBrushes.Khaki };
        public System.Windows.Media.Brush BubbleColor => Speaker switch { MessageSpeaker.User => new SolidColorBrush(MediaColor.FromRgb(20, 43, 65)), MessageSpeaker.Assistant => new SolidColorBrush(MediaColor.FromRgb(18, 52, 57)), _ => new SolidColorBrush(MediaColor.FromRgb(51, 45, 30)) };
        public TranscriptLine(MessageSpeaker speaker, string text) { Speaker = speaker; _text = text; }
        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    private sealed class ActivityLine
    {
        public string Title { get; }
        public string Description { get; }
        public ActivityLine(ActivityEntry entry)
        {
            Title = $"{(entry.Success ? "✓" : "!" )} {entry.RequestedAction}";
            Description = $"{entry.At:HH:mm:ss} · {entry.ActualAction}" + (entry.ConfirmationRequired ? " · confirmation" : string.Empty);
        }
    }
}

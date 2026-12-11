namespace JARVIS.Core;

public enum ConnectionState { Disconnected, Connecting, Connected, Listening, Reconnecting, Faulted }
public enum MessageSpeaker { User, Assistant, System }

public sealed record ChatMessage(Guid Id, MessageSpeaker Speaker, string Text, DateTimeOffset CreatedAt)
{
    public static ChatMessage Create(MessageSpeaker speaker, string text) => new(Guid.NewGuid(), speaker, text, DateTimeOffset.Now);
}

public sealed record ActivityEntry(DateTimeOffset At, string RequestedAction, string ActualAction, bool Success, bool ConfirmationRequired, string? Detail = null);

public sealed record AssistantSettings
{
    public string Model { get; init; } = "gpt-realtime-2.1";
    public string Voice { get; init; } = "marin";
    public string Language { get; init; } = "Bangla-first";
    public int InputDeviceNumber { get; init; } = -1;
    public int OutputDeviceNumber { get; init; } = -1;
    public bool LaunchAtStartup { get; init; }
}

public sealed record PendingAction(string Name, string Description, bool IsSensitive);
public sealed record ToolExecutionResult(bool Success, string Output, bool ConfirmationRequired = false)
{
    public static ToolExecutionResult Ok(string output, bool confirmationRequired = false) => new(true, output, confirmationRequired);
    public static ToolExecutionResult Fail(string output) => new(false, output);
}

public interface IAssistantToolExecutor
{
    Task<ToolExecutionResult> ExecuteAsync(string name, System.Text.Json.JsonElement arguments, CancellationToken cancellationToken = default);
}

public interface IConfirmationService
{
    Task<bool> ConfirmAsync(PendingAction action, CancellationToken cancellationToken = default);
}

public static class AssistantDefaults
{
    public const string DefaultModel = "gpt-realtime-2.1";
    public const string WorkspaceName = "JARVIS_Workspace";
    public const int AudioSampleRate = 24000;
    public const int AudioChannels = 1;
    public const int AudioBitsPerSample = 16;
    public const int MaxTextFileBytes = 64 * 1024;

    public static bool IsSupportedModel(string? model) => model is "gpt-realtime-2.1" or "gpt-realtime-2.1-mini";
    public static bool IsSupportedVoice(string? voice) => voice is "alloy" or "ash" or "ballad" or "coral" or "echo" or "sage" or "shimmer" or "verse" or "marin" or "cedar";

    public static bool IsValidApiKey(string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return false;
        var key = apiKey.Trim();
        return key.Length >= 20 && key.StartsWith("sk-", StringComparison.Ordinal) && !key.Any(char.IsWhiteSpace);
    }
}

public sealed class ConversationState
{
    private readonly object _sync = new();
    private readonly List<ChatMessage> _messages = [];
    public IReadOnlyList<ChatMessage> Snapshot { get { lock (_sync) return _messages.ToArray(); } }

    public void Add(MessageSpeaker speaker, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        lock (_sync)
        {
            _messages.Add(ChatMessage.Create(speaker, text.Trim()));
            if (_messages.Count > 200) _messages.RemoveRange(0, _messages.Count - 200);
        }
    }

    public void Clear() { lock (_sync) _messages.Clear(); }
}

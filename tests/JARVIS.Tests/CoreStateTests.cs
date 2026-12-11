using Xunit;
using JARVIS.Core;
using JARVIS.Storage;
using JARVIS.Tools;

namespace JARVIS.Tests;

public sealed class CoreStateTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "JarvisCoreTests", Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData("sk-test012345678901234567890123", true)]
    [InlineData("", false)]
    [InlineData("not-an-api-key", false)]
    [InlineData("sk-short", false)]
    [InlineData("sk-test with spaces 123456789012", false)]
    public void ApiKeyValidation_RejectsInvalidValues(string key, bool expected) =>
        Assert.Equal(expected, AssistantDefaults.IsValidApiKey(key));

    [Theory]
    [InlineData("gpt-realtime-2.1", true)]
    [InlineData("gpt-realtime-2.1-mini", true)]
    [InlineData("unknown-model", false)]
    public void RealtimeModelValidation_UsesSupportedOptions(string model, bool expected) =>
        Assert.Equal(expected, AssistantDefaults.IsSupportedModel(model));

    [Fact]
    public void ConversationState_RetainsRecentContextWithinBound()
    {
        var state = new ConversationState();
        for (var i = 0; i < 205; i++) state.Add(MessageSpeaker.User, $"message-{i}");
        Assert.Equal(200, state.Snapshot.Count);
        Assert.Equal("message-5", state.Snapshot[0].Text);
        Assert.Equal("message-204", state.Snapshot[^1].Text);
    }

    [Fact]
    public void ConversationState_IgnoresEmptyMessages()
    {
        var state = new ConversationState();
        state.Add(MessageSpeaker.User, "  ");
        Assert.Empty(state.Snapshot);
    }

    [Fact]
    public void SettingsStore_RoundTripsSettingsAndRejectsUnknownModel()
    {
        var store = new SettingsStore(_root);
        store.Save(new AssistantSettings { Model = "gpt-realtime-2.1-mini", Voice = "cedar", Language = "English", LaunchAtStartup = true });
        var loaded = store.Load();
        Assert.Equal("gpt-realtime-2.1-mini", loaded.Model);
        Assert.Equal("cedar", loaded.Voice);
        Assert.Equal("English", loaded.Language);
        Assert.True(loaded.LaunchAtStartup);
        store.Save(new AssistantSettings { Model = "not-real", Voice = "made-up" });
        Assert.Equal(AssistantDefaults.DefaultModel, store.Load().Model);
        Assert.Equal("marin", store.Load().Voice);
    }

    [Fact]
    public void ActivityLog_StoresMetadataOnly()
    {
        var store = new ActivityLogStore(_root);
        store.Append(new ActivityEntry(DateTimeOffset.Now, "launch_approved_app", "Completed", true, false, "Action completed."));
        var recent = store.ReadRecent();
        Assert.Single(recent);
        Assert.Equal("launch_approved_app", recent[0].RequestedAction);
    }

    [Fact]
    public void ReminderStore_PersistsLocalReminders()
    {
        var store = new ReminderStore(_root);
        var due = DateTimeOffset.Now.AddHours(2);
        store.Add("Review biology notes", due);
        var saved = Assert.Single(store.Read());
        Assert.Equal("Review biology notes", saved.Text);
        Assert.Equal(due, saved.DueAt);
    }

    [Fact]
    public void ReminderStore_RejectsPastTime()
    {
        var store = new ReminderStore(_root);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            store.Add("old reminder", DateTimeOffset.Now.AddMinutes(-1));
        });
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

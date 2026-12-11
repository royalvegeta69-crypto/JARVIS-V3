# JARVIS V3 — Architecture and Security Boundaries

## Runtime shape

```text
WPF desktop UI (JARVIS.App)
  ├─ RealtimeAssistantClient (JARVIS.AI)
  │    ├─ HTTPS: create short-lived Realtime client secret
  │    ├─ WebSocket: Realtime session events and PCM audio
  │    └─ Named tool calls → IAssistantToolExecutor
  ├─ MicrophoneCapture / AudioPlayback (JARVIS.Audio)
  ├─ ProtectedSecretStore (JARVIS.Security)
  ├─ SettingsStore / ActivityLogStore / ReminderStore (JARVIS.Storage)
  └─ DesktopToolExecutor (JARVIS.Tools)
       ├─ PermissionValidator
       ├─ WorkspaceService
       ├─ WindowsStartupManager
       └─ Explicit confirmation UI

Shared models and interfaces: JARVIS.Core
Automated tests: JARVIS.Tests
```

## Trust boundaries

1. **The model is not an operating-system authority.** Model-originated tool names are matched against a finite local switch. Unknown names fail closed. Tool arguments are parsed as JSON values and never treated as code.
2. **Applications are allowlisted.** Notepad, Calculator, Paint, File Explorer, and the default browser launcher are the only app identifiers accepted. No arbitrary executable path, shell, command prompt, or PowerShell tool exists.
3. **Workspace is constrained.** File operations resolve relative paths beneath `Documents\JARVIS_Workspace`, reject rooted paths, `..` traversal, colon/alternate streams, and existing reparse points. Text reads have a 64 KB cap. Note writes are limited to `.txt` and `.md`, with a 256 KB cap. A new file is opened with `CreateNew`; an existing file requires a confirmation callback before replacement. File moves require confirmation and never replace an existing destination.
4. **Secrets stay local.** The long-lived API key is encrypted using Windows DPAPI in current-user scope. It is used only to request a short-lived Realtime client secret. The secret is not written to the activity log.
5. **Microphone state is explicit.** Audio capture starts only after a user holds the PTT control or Space shortcut. Release stops capture and sends a short silence tail for server-side turn detection. PCM audio is not written to disk.
6. **Audit logs avoid content.** Activity entries contain the requested tool identifier, a generic outcome, timestamp, and confirmation flag. They do not contain prompts, note bodies, transcripts, API keys, or raw tool arguments.
7. **Startup is user-controlled.** Only one current-user Run value is written, and only when the user saves the enabled setting. It does not enable audio capture.

## Current limitations

- No model-controlled web search or arbitrary URL opening is exposed in this build. The browser is only launched as an approved desktop app.
- Reminders are persisted locally; no notification scheduler is implemented.
- Long-session summarization is not implemented.
- Audio capture requests 24 kHz, 16-bit, mono PCM from the selected driver. There is no resampling fallback for devices/drivers that reject this format.
- The application has not been built or exercised on Windows from the development container. See `VALIDATION_REPORT.md`.

## Release process

The Windows GitHub Actions pipeline restores, builds, tests, publishes self-contained `win-x64`, compiles the Inno Setup installer, and uploads `JARVIS_V3_Setup.exe`. A separate tag-only job receives `contents: write` permission to create a GitHub Release. The installer is not code-signed in this project.

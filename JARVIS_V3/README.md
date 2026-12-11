# JARVIS V3 — Windows AI Voice Assistant

A native WPF desktop assistant for Windows 10/11 x64, written in C# on .NET 10. It uses the OpenAI Realtime API for speech-to-speech conversation and exposes a small, locally enforced set of desktop tools.

> **Build status:** source project and Windows CI packaging are prepared. This development environment is Linux and does not contain the .NET SDK or Inno Setup, so a Windows executable, installer, microphone test, and Windows test run have **not** been produced or verified here. The GitHub Actions workflow builds and publishes `JARVIS_V3_Setup.exe` on a Windows runner.

## What it does

- Bangla-first voice assistant with English and Bangla-English mixed speech support instructions.
- Live Realtime voice conversation, audio response playback, transcription display, and server-side voice activity detection.
- Push-to-talk only: microphone capture starts only while the user holds the talk button (or holds Space when the main window is focused outside a text field).
- Interrupt a response by pressing push-to-talk again.
- Text chat when microphone use is unavailable.
- Secure API-key storage through Windows DPAPI (current-user scope); the long-lived API key is used to request a short-lived Realtime client secret.
- Application allowlist: Notepad, Calculator, Paint, File Explorer, and the default browser.
- `JARVIS_Workspace` inside Documents: list, read supported text files, create notes, move files within the workspace, and open text files in Notepad.
- Confirmation before overwriting an existing note or moving workspace files.
- Launch the default browser as an approved application, without model-generated URLs or in-app search.
- Local date/time and non-sensitive system information.
- Local reminder storage. **Reminders are stored but this build does not generate notifications while the app is closed.**
- Visible action history. Activity logs contain action metadata rather than conversation contents or API keys.
- System-tray minimize/restore and optional user-level Windows startup. Microphone listening is never enabled at startup.

## What it does not do

- It does not run arbitrary shell commands, PowerShell, scripts, terminals, or arbitrary executable paths.
- It does not have unrestricted file-system access, file deletion, remote desktop access, credential collection, or administrator elevation.
- Model-controlled web search and arbitrary website opening are not included. The browser can be launched as an approved app, but the assistant cannot generate search queries or destination URLs in this build.
- It does not currently summarize long conversations automatically; the Realtime session maintains conversation context and the UI keeps a bounded local transcript for the current app run.
- It does not automatically install or update software.
- It does not continuously listen or record in the background.

## Requirements

- Windows 11 x64, or a supported Windows 10 Enterprise/LTSC version. Microsoft currently lists .NET 10 as an LTS release; verify Windows edition support against Microsoft's current install matrix before deploying to older Windows 10 editions.
- Internet connection for OpenAI Realtime sessions and optional default-browser launching.
- Microphone and speakers/headphones for voice operation.
- An OpenAI API key with Realtime API access and an API billing method/project limit configured.

No Python or separately installed .NET runtime is needed for the published self-contained build. API usage is billed separately from a ChatGPT subscription. Voice and model usage can incur charges; review current API pricing and set project usage limits before use.

## Get the installer

1. Open the repository's **Actions** tab.
2. Select the latest successful **Windows build, test and installer** run.
3. Download the `JARVIS_V3_Windows_x64` artifact.
4. Extract it and run `JARVIS_V3_Setup.exe`.
5. Or use the GitHub **Releases** page after a version tag such as `v3.0.0` has been pushed; the workflow attaches the installer to that release.

The installer is per-user and installs under `%LOCALAPPDATA%\Programs\JARVIS V3`. An unsigned installer may display a Windows SmartScreen warning. Do not bypass warnings for binaries from untrusted sources; use builds from a repository/release you trust. Code signing is not configured in this project.

## First launch and API key configuration

1. Launch JARVIS V3 from the Start menu or desktop shortcut.
2. Open **Settings**.
3. Paste your OpenAI API key into the API key field.
4. Save settings. The key is encrypted for the current Windows user with DPAPI and stored under `%LOCALAPPDATA%\JARVIS\V3`.
5. Choose a Realtime model, voice, response language, microphone, and speaker.
6. Return to the main window and press **Connect**.
7. To speak, press and hold **HOLD TO TALK**. Release when finished. The app streams a short silence tail so server-side voice activity detection can close the turn.
8. Type in the message field and press **Send** to use text input instead.

The current model choices are `gpt-realtime-2.1` and `gpt-realtime-2.1-mini`. Settings contains a curated list of Realtime voices; actual availability is controlled by the API and can change. Check the official API documentation if a model or voice stops working.

## Official technical references

- [OpenAI Realtime API guide](https://platform.openai.com/docs/guides/realtime)
- [OpenAI Realtime client secrets API](https://platform.openai.com/docs/api-reference/realtime-sessions/create)
- [Microsoft .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
- [Microsoft .NET install and supported operating systems](https://learn.microsoft.com/en-us/dotnet/core/install/windows)
- [Microsoft WPF deployment documentation](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/deployment/)

## Privacy and security

- No audio capture is started during launch or ordinary idle operation.
- Microphone data is captured only during a push-to-talk hold and streamed to the configured OpenAI Realtime API session. On release, JARVIS stops capture and sends a short synthetic silence tail (not microphone audio) to finish VAD turn detection. Losing window focus also stops PTT.
- Audio is not saved to local files by this application.
- The long-lived API key is encrypted using `ProtectedData` with `DataProtectionScope.CurrentUser`; a short-lived Realtime client secret is used for the WebSocket handshake.
- The app never logs the API key or chat transcript. Activity history records requested tool names, result status, timestamps, and whether user confirmation was required.
- The tool executor validates every model-originated action locally. It does not interpret tool arguments as shell commands.
- File tools reject absolute paths and directory traversal and stay inside `Documents\JARVIS_Workspace`. Supported text reads are capped at 64 KB; note writes are capped at 256 KB. Existing note overwrites require confirmation; file moves never replace an existing destination.
- The application runs as the current user and requests no administrator privileges.
- Windows startup is optional and is changed only when the user saves the setting. Startup does not enable microphone capture.

The workspace is a restricted convenience boundary, not a substitute for Windows account permissions or full-disk encryption. Avoid placing highly sensitive material in it.

## Settings and local data

Files are stored under `%LOCALAPPDATA%\JARVIS\V3`:

| File | Purpose |
|---|---|
| `api-key.dpapi` | DPAPI-encrypted OpenAI API key |
| `settings.json` | Model, voice, language, device and startup preferences; no API key |
| `activity.jsonl` | Action metadata only |
| `reminders.json` | Locally saved reminders |

Use Settings → **REMOVE SAVED KEY** to remove the key. Disable **Launch JARVIS when Windows starts** in Settings before uninstalling to avoid leaving a stale Run entry. Uninstalling preserves the local settings and activity files; remove `%LOCALAPPDATA%\JARVIS\V3` manually only if you intentionally want to clear them.

## Build from source (Windows)

Install Visual Studio 2022 with the .NET desktop development workload, or install the .NET 10 SDK. Then:

```powershell
git clone <your-repository-url>
cd JARVIS_V3
dotnet restore .\JARVIS_V3.sln
dotnet build .\JARVIS_V3.sln -c Release
dotnet test .\tests\JARVIS.Tests\JARVIS.Tests.csproj -c Release
```

To publish the self-contained x64 app:

```powershell
dotnet publish .\src\JARVIS.App\JARVIS.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -o .\publish `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true
```

Install Inno Setup 6, then create the installer from the repository root:

```powershell
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" `
  "/DAppVersion=3.0.0" "/DSourceDir=$((Resolve-Path .\publish).Path)" `
  .\installer\JARVIS.iss
```

The output is `installer\Output\JARVIS_V3_Setup.exe`.

## GitHub Actions

`.github/workflows/windows.yml` runs on pushes, pull requests, version tags, and manual dispatch. On a Windows runner it restores, builds, executes tests, publishes a self-contained x64 app, builds the Inno Setup installer, uploads the installer and test results, and attaches the installer to GitHub Releases for `v*` tags.

To create a release:

```powershell
git tag v3.0.0
git push origin v3.0.0
```

The repository does not need a real API key or any personal data in CI. Never add your key to source files, GitHub Actions variables used by the public build, or commit history.

## Troubleshooting

- **Missing API key:** Open Settings and save your key. A ChatGPT subscription is not an API key.
- **401 / invalid key:** Confirm the key belongs to the intended OpenAI project and is active.
- **429 / billing limit:** Check project billing, usage limits, and current API pricing.
- **Realtime model unavailable:** Re-check current model availability in the official Realtime docs and choose a supported model in Settings.
- **Microphone missing:** Check Windows Settings → Privacy & security → Microphone, close other apps that exclusively occupy the input device, then select the device in JARVIS Settings.
- **Unsupported input format:** The current capture path requests 24 kHz, 16-bit, mono PCM. Some drivers may reject it; use a Windows audio device/driver that supports this format. A resampling fallback is not included yet.
- **No speaker/output:** Select a working output device in Settings and reconnect. The current output path uses 24 kHz PCM16.
- **Workspace access denied:** Keep files under `Documents\JARVIS_Workspace`; the app rejects paths that escape that folder and rejects symbolic-link/reparse-point traversal.
- **No in-app web search:** This build intentionally exposes no model-controlled search or arbitrary website-opening tool. Launch the browser yourself from the approved application tool.
- **Installer blocked by SmartScreen:** Use only a release from a trusted repository. This build is not code-signed.

## Project layout

```text
src/
  JARVIS.App/       WPF UI, settings window, system tray and lifecycle
  JARVIS.Core/      Shared models, conversation state and interfaces
  JARVIS.AI/        Realtime API, ephemeral key handshake and tool definitions
  JARVIS.Audio/     Push-to-talk microphone capture and PCM playback
  JARVIS.Tools/     Allowlist, workspace sandbox, confirmations and local utilities
  JARVIS.Security/ DPAPI API-key store
  JARVIS.Storage/   Settings, local reminders and action metadata
 tests/
  JARVIS.Tests/     Automated security, workspace and core-state tests
installer/
  JARVIS.iss        Inno Setup installer definition
.github/workflows/
  windows.yml       Windows build/test/publish/release pipeline
```

## Validation status

This source package has not been built in a Windows environment from this Linux session. Automated tests are included but have not been executed here. Do not treat the source as a signed production release until the Windows workflow passes and the app has been exercised on a clean Windows 10/11 x64 machine with real audio hardware and a test API project.

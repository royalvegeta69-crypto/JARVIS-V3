# JARVIS V3 — Validation Report

Generated during source packaging on 2026-12-12.

## What was checked in this environment

| Check | Result | Notes |
|---|---|---|
| Repository structure | PASS | Solution, app, class libraries, tests, installer, CI and docs are present. |
| XML project/XAML/manifest parsing | PASS | Parsed all `.csproj`, `.xaml` and `.manifest` files with an XML parser. |
| Static placeholder scan | PASS WITH LIMITATION | No `TODO` or `FIXME` placeholders were found in source. The search found intentional mentions of shell/PowerShell in security documentation and rejection prompts. |
| Target/runtime configuration review | REVIEWED | Projects target .NET 10; app is configured for WPF, `win-x64`, self-contained, single-file publishing. |
| Windows CI workflow review | REVIEWED | Build/test/package job has read-only contents permission; only the release job gets write permission. |
| C# build | NOT RUN | This environment has no `dotnet`, `csc`, `msbuild`, `mono` or C# compiler. |
| Automated xUnit tests | NOT RUN | Requires the Windows-targeted .NET 10 toolchain. Test sources are included. |
| Inno Setup installer compile | NOT RUN | Inno Setup / `ISCC.exe` is unavailable in this Linux environment. |
| Real microphone/speaker session | NOT RUN | Requires Windows and real audio devices. |
| Fresh-install/uninstall test | NOT RUN | Requires Windows VM or a clean Windows PC. |
| GitHub Release upload | NOT RUN | Requires pushing this source repository and a version tag to GitHub. |

## Environment evidence

The package environment is Linux x86_64. The following commands were checked and were not found: `dotnet`, `csc`, `msbuild`, `mono`, and `iscc`.

## Release gate

Do not label this source snapshot a tested Windows release. First push it to a GitHub repository, wait for the Windows Actions workflow to pass, download its installer artifact, and test installation, first run, API-key setup, voice conversation, allowlisted tools, settings, startup opt-in/opt-out, and uninstall on a clean Windows 10/11 x64 machine. Record the actual Actions run and machine test results before calling the build validated.

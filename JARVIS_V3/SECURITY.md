# Security policy

## Reporting

Do not publish API keys, personal recordings, private workspace contents, or exploitable reports in public issues. Report security concerns privately to the repository maintainers.

## Security boundaries

- Never add unrestricted shell, PowerShell, command prompt, or executable launch to the model tool list.
- Every model tool request must pass through the local executor and `PermissionValidator`.
- Keep long-lived API keys encrypted with Windows DPAPI; do not log them or send them to the Realtime socket.
- Keep microphone capture user-triggered, visible, and stopped on release, window deactivation, disconnect, and exit.
- Maintain user confirmation for overwrites and workspace moves. Do not add model-controlled browser navigation without a deliberate, explicit permission design.
- Do not add hidden startup, elevated privileges, remote control, or silent software installation.
- Activity logs should contain action metadata, not user prompts, file content, credentials, or audio.

The project is not a hardened sandbox against a malicious process already running as the same Windows user. Keep Windows Defender and system updates enabled and avoid placing highly sensitive documents in the workspace.

# Validation record — 1.0.0

Validated December 2, 2026 (America/Toronto), on the development Windows machine.

- .NET SDK 10.0.404; self-contained Windows x64 publish using .NET runtime 10.0.15.
- Release compilation succeeded with zero warnings/errors.
- **36 security / integration checks passed**: credential creation/rejection, all-field encryption, fresh nonces, exclusive writer, atomic save/previous version, restart round-trip, credential rotation, Hello envelope factor separation, recovery and key rotation, ciphertext/ID/version tampering, encrypted backup/restore, no overwrite, CSV quotes/BOM/multiline/inert formula/limits, PIN validation and persistent cooldown.
- **9 in-process WPF checks passed**: masked registration inputs, table rows/columns, masking, search by service and username, exact reveal display model, inactivity lock, removal of the table when locked, explicit session lock clearing data. Rendering used synthetic example accounts and a temporary fixture vault; no production secrets were accessed.
- Fixture images for setup, login and vault were rendered and visually inspected. `.build/previews/` is ignored by Git.
- NuGet vulnerability audit reported no known vulnerable direct/transitive packages from the configured source at validation time.
- Source inspection found no runtime HTTP, socket, subprocess-launch or clipboard API usage. This is a source-level check, not a full OS network trace.
- Generated EXE installer completed a silent per-user install in an isolated workspace folder without requesting elevation. Installed EXE matched the published EXE by SHA-256; the self-contained runtime was present. Uninstaller removed the isolated program and its uninstall registration. The test did not install over an existing user vault.

Final installer: `ZenPasswordVault-1.0.0-Setup-x64.exe`, 50,254,958 bytes.

SHA-256:

```text
151435b1560e4457b61d925ef56dd181fd551d00b186da34bdcb6ed10f0377cd
```

Not claimed: independent audit/certification, publisher signing, physical fingerprint/face hardware validation, full clean-machine/OS-version matrix, exhaustive power-failure behavior, or a cryptographically TPM-bound Windows Hello key. These release checks remain open in Linear. See [SECURITY.md](SECURITY.md).

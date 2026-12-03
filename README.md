# Zen Password Vault 1.0

A small, local-only Windows password vault by **ZENTROFUSE**. Native C# / WPF, square corners, muted glass surfaces and forest / citron colors. MIT-licensed source; no server, account service, network requests, telemetry, cloud sync or automatic updater.

## Use

Run `ZenPasswordVault-1.0.0-Setup-x64.exe`. The per-user installer includes the .NET runtime and requires no administrator rights. Supports x64 Windows 10 build 19041 or newer / Windows 11. Windows Hello requires compatible Windows configuration and hardware; a 4–6 digit vault PIN works without it.

Create a username, unique master passphrase of at least 14 characters and a vault PIN. Save the randomly generated recovery key outside the computer. Import a Google Password Manager CSV, search entries, click **Show**, or right-click a row to edit/delete. Settings controls inactivity locking, reveal verification, credentials, Windows Hello and encrypted backups. See [the user guide](docs/USER-GUIDE.md).

**Release status:** functional first release, not independently audited or publisher-signed. Do not treat a new password manager as having a proven security history. Real fingerprint/face hardware and device suspend/session-switch behavior require device testing before broad distribution. Read [the threat model](docs/SECURITY.md).

## Security design

- Argon2id: 64 MiB, three passes, one lane, independent random 32-byte salts. The master password and PIN jointly derive the wrapping key.
- Random 256-bit vault key. AES-256-GCM with a fresh 96-bit nonce and a 128-bit tag on every write. Authenticated contexts bind ciphertext to the vault ID, version and purpose.
- The entire payload is encrypted: username, service names, websites, account names, passwords, notes, settings, private question and answer. Secrets are never stored as plaintext on disk by the app.
- Recovery uses a random 256-bit bearer secret. Security questions never provide a weaker reset path. Five failed attempts impose a persisted five-minute UI cooldown; it is not claimed as offline protection.
- Windows Hello is optional and always combined with the master password at login. Windows performs biometric verification; a random alternative factor is protected with current-user Windows DPAPI. This is a convenience gate, **not a TPM-bound cryptographic Hello credential**. A malicious process already running as the same Windows user can bypass this gate; a strong master password remains essential.
- Atomic ciphertext writes, one writer, encrypted previous version, explicit encrypted backup/restore, restricted current-user data folder, no clipboard integration. Lock on inactivity, minimize, Windows session lock/disconnect and suspend. Password displays hide after 15 seconds and on focus loss.

## Build and verify

Install .NET 10 SDK and Inno Setup 7 (6 also supports this script). Build on Windows:

```powershell
.\build.ps1 -Iscc 'C:\Program Files\Inno Setup 7\ISCC.exe'
```

Use `-Dotnet <path>` for a workspace-local SDK or `-SkipInstaller` for tests plus a self-contained app folder. Build-time downloads come from NuGet; installed app operation is offline. Locked dependency versions are committed. Compiler warnings are errors. `build.ps1` runs security/integration checks and in-process WPF rendering checks with **synthetic fixtures**, then produces the installer and SHA-256 checksum in `dist/`.

No tests require real passwords, a production vault, or Windows Hello interaction. Preview renders go to `.build/previews`; they never show user data. Byte-for-byte installer reproducibility is not guaranteed (packaging timestamps/signing); the source build and package versions are reproducible.

## Source map

| Module | Responsibility |
| --- | --- |
| `src/ZenVault.Core/Cryptography.cs` | KDF, authenticated encryption, recovery key encoding |
| `src/ZenVault.Core/VaultService.cs` | Registration, authentication, key wrapping, recovery and session data |
| `src/ZenVault.Core/VaultStore.cs` | Bounded local files, atomic writes, exclusive writer, backups |
| `src/ZenVault.Core/GoogleCsvImporter.cs` | Bounded Google CSV parsing; no execution |
| `src/ZenVault.Core/AttemptLimiter.cs` | Persisted UI attempt cooldown |
| `src/ZenVault.App/MainWindow.cs` | Registration/login/recovery, session lifecycle |
| `src/ZenVault.App/VaultPage.cs` | Password table, reveal, search, CRUD and CSV workflow |
| `src/ZenVault.App/SettingsPage.cs` | Account, lock rules, Hello, backup and private prompts |
| `src/ZenVault.App/LocalPlatform.cs` | Windows Hello, DPAPI, ACLs, capture exclusion and fixed event codes |
| `src/ZenVault.App/Ui.cs`, `App.xaml` | Reusable UI primitives and design tokens |
| `tests/` | Real crypto/storage/CSV integration checks and rendered UI fixtures |
| `installer/ZenVault.iss` | Self-contained per-user installation / uninstall |

Diagnostics contain UTC timestamps and fixed event codes only. No usernames, paths, URLs, CSV values, secret values or exception dumps. Log rotation is bounded to roughly 64 KiB. The runtime never launches a browser or subprocess.

Public repository: https://github.com/yhde-oliveira-falcao/zen-password-vault · Business: https://zentrofuse.com · Contact: hello@zentrofuse.com

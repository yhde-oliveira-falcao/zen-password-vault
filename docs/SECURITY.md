# Security model and release limits

## Protected assets and trust boundary

The app protects the contents of a copied/stolen vault file when the attacker lacks its credentials and recovery key. All vault fields are inside authenticated ciphertext, rather than just the password column. The plaintext Google CSV is read only after explicit user selection and is never copied or altered by the app. Vault files and explicit encrypted backups are the only persistent password-data format.

Trusted: Windows, the executing binaries, the current interactive Windows session and build dependencies. The app is a native Windows application, not a sandboxed process. It accesses its installed files, its own per-user folder, Windows APIs and files selected explicitly by the user. “Local-only” means no application network requests or external services; it does not mean that the app replaces the Windows filesystem or OS. Windows itself or antivirus may perform their normal OS activity.

## Cryptographic format v1

`vault.zpv` is JSON with a format marker, version, random vault ID, random salts and AES-GCM envelopes. A random 32-byte data encryption key encrypts serialized `VaultData`. Argon2id over the UTF-8 JSON encoding of `[masterPassword, factor]` produces a 32-byte key. Parameters are fixed at 65,536 KiB, three iterations and one lane. The PIN is the factor on the main login path. Unambiguous serialization preserves exact Unicode password bytes; usernames are trimmed but case-sensitive. AES-GCM wraps the data key separately for PIN, recovery and optionally Hello. Every AES-GCM operation generates a fresh 12-byte nonce. AAD is `ZPV:1:{vault-id}:{purpose}`. Recovery key is 32 random bytes shown as 64 hexadecimal characters.

The encrypted payload includes the username and private question/answer, which are never used as cryptographic recovery credentials. Password/PIN changes rotate the wrapping salt and revoke Hello. Successful recovery rotates the recovery secret. Changing a credential does not revoke old backups: old credentials/recovery keys still unlock corresponding old backups. Deleted entries can remain in old ciphertext backups and the one previous version.

Hello is a Windows UserConsentVerifier UI gate plus a DPAPI-protected random factor; it is **not** an attested, TPM-bound key operation. The master password is still required at login. DPAPI belongs to the current Windows user and machine; restored vaults use PIN or recovery until Hello is enrolled again. Same-user malware can unprotect the Hello factor without going through our UI, so this must not be marketed as phishing-resistant MFA or a cryptographic passkey. No biometric templates are acquired or stored by this app. Do not implement custom camera face matching as a substitute for Windows Hello.

## Storage and session controls

The data directory is `%LOCALAPPDATA%\ZENTROFUSE\ZenPasswordVault`. Its ACL permits the current Windows user and SYSTEM. There is no network share, external database, browser database or Credential Manager dependency. The optional Hello factor alone uses current-user DPAPI.

`vault.pending` contains only ciphertext, is flushed to disk, then atomically replaces `vault.zpv`. `vault.previous.zpv` retains one ciphertext version. An exclusive file handle prevents simultaneous writers. Files are size-bounded; CSV reads are capped at 10 MiB and 20,000 records, individual fields at 64 KiB. CSV parsing is all-or-nothing before import; exact duplicate entries are skipped. A vault is capped at 20,000 records and 32 MiB serialized ciphertext. File size and record-length metadata are not hidden.

The app zeros key and temporary plaintext byte buffers where practical, removes UI rows on lock, masks passwords by default, and clears password controls. Managed strings, the CLR, Windows paging, crash dumps and process memory can retain copies; guaranteed memory erasure is not claimed. No clipboard features are supplied. Windows screen-capture exclusion is best effort; a camera, privileged capture tools or compromised OS can still see the display. The app does not read or change the clipboard.

Inactivity locks after three minutes by default; users can set 1–120 minutes or disable inactivity locking. Minimize, Windows lock, session disconnect/logoff and suspend also clear the session. UI failures close the vault. Verification failures are rate-limited, but a local file owner can reset the cooldown or manipulate their clock. The Argon2 KDF and master-password strength protect against offline guessing; a 4–6 digit PIN is never sufficient alone.

## Not protected / not yet certified

- Malware, keyloggers, memory dumps, local administrator or SYSTEM access, compromised dependencies or a compromised OS.
- Forgotten credentials when both master credentials and the recovery key are lost.
- Secure deletion on SSDs, filesystem journal/history, Windows backups or third-party sync tools. Store the vault outside synced folders and use Windows disk encryption if required.
- Whole-file rollback, deletion or replacement by a filesystem attacker. AEAD detects corruption, not rollback to a valid older ciphertext file. Keep independent encrypted backups.
- Authenticity of an unsigned installer. No publisher signing key or code-signing certificate was available for this build. SHA-256 verifies byte identity, not publisher identity.
- Independent audit, formal certification, biometric hardware behavior, or exhaustive OS power/session event testing. Automated tests cover the implemented boundaries; they are not a security audit.

## Reporting and release requirements

Report vulnerabilities privately to **hello@zentrofuse.com** without attaching real vaults or passwords. Before recommending this product for critical credentials: commission an independent design/code audit, test supported Windows versions and Hello hardware, obtain publisher signing and signed release distribution, and resolve audit findings. These are tracked in Linear rather than falsely marked complete.

Primary design references: [OWASP password storage](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html), [Microsoft UserConsentVerifier](https://learn.microsoft.com/en-us/uwp/api/windows.security.credentials.ui.userconsentverifier), [Microsoft DPAPI](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.protecteddata), [Microsoft AES-GCM](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.aesgcm).

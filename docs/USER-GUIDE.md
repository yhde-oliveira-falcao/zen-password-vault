# Using Zen Password Vault 1.0

## Install and register

Run the setup EXE. It installs for the current Windows user, includes its runtime and creates a Start menu entry. Open **Zen Password Vault**. Choose a username, a unique master passphrase of at least 14 characters and a 4–6 digit vault PIN. Confirm the password. Choose or type your own private memory question; its answer is optional and encrypted with your other data. The question is not a password-reset mechanism.

Setup displays a 64-character recovery key. Write it down or save it in a separate secure offline location. It can unlock your vault without the old credentials. Confirm that you have saved it before continuing. There is no remote account, email reset or support back door.

## Import Google passwords

Export a CSV from Google Password Manager yourself. In the app choose **Import CSV**, select the file and confirm the import count. Supported Google columns: `name,url,username,password` and optional `note`. Quoted commas, quotes and multiline notes are preserved. Exact duplicates are skipped; conflicting entries remain separate. The app does not execute formulas or open websites.

Check that entries imported correctly. Your downloaded CSV is still plaintext and is not changed by this app. Remove it from Downloads and the Recycle Bin when you no longer need it. The app deliberately does not delete unrelated user files.

## Daily use

Enter your username, master password and vault PIN. If enrolled, choose **Windows Hello** instead of the vault PIN after entering your master password. Windows may offer fingerprint, face or its device PIN. The vault PIN and Windows PIN are different credentials.

Search service names, websites or usernames. Click **Show** to reveal a password; by default you must verify with master password + PIN, or enrolled Hello, first. Click **Hide** to mask it. Passwords also hide after 15 seconds or when the window loses focus. The app does not copy secrets to the clipboard or open website links.

Choose **+ Add password** to add a record; the editor can generate a random password. Right-click a row to edit or delete it. Edits require verification when per-password verification is enabled. The table stays read-only to avoid accidental edits.

## Settings and locks

Opening settings requires verification. Set inactivity auto-lock and delay, or choose verification on every reveal/edit versus just at login. The default is three minutes with verification on every reveal. Minimize, Windows lock/disconnect and suspend always lock. **Lock vault** or **Ctrl+L** locks immediately.

To change account credentials, enter the current password and PIN, then choose a new username, password and/or PIN. Leave new secret fields blank to keep them. Account changes revoke Hello unless you enable it again during the same save. To enroll Hello, first configure it in Windows Settings, then check the option here, supply current master password/PIN and complete the Windows prompt. This app does not capture biometric data.

Five failed login/reveal verification attempts impose a five-minute cooldown, which persists across restarts. This does not lock or erase your file permanently.

## Back up and recover

Settings → **Save encrypted backup** creates a ciphertext `.zpv` file in a location you choose. Choose a new filename; existing backups are never overwritten. Keep backups separate from the computer and keep their matching credentials/recovery keys. Old backups remain unlockable with the credentials that were valid when they were created, even after you change current credentials.

On a new installation with no vault, select **Restore encrypted backup** and then log in with the credentials from that backup. Restore never overwrites an existing vault. To replace a damaged vault, close the app and preserve the entire original data folder first, then use a fresh data folder. Do not delete your only copy.

If you forget your password, choose **Use recovery key** on the login page. Enter the complete recovery key and new account credentials. Save the replacement recovery key displayed after recovery. If credentials and recovery key are both lost, the encrypted data cannot be recovered.

## Local files and uninstall

Installed program: `%LOCALAPPDATA%\Programs\ZENTROFUSE\ZenPasswordVault`.

User data: `%LOCALAPPDATA%\ZENTROFUSE\ZenPasswordVault`.

The user-data folder contains the active encrypted vault, one encrypted previous version, an instance lock, attempt cooldown and a bounded log of fixed event codes. Diagnostic logs contain no secrets. Uninstall removes program files and shortcuts, while preserving user data. Reinstalling finds the existing vault.

This release is unsigned and has not had an independent security audit. Windows may show an unknown-publisher notice. Verify the source and checksum through a trusted channel; broad distribution should use a publisher-signed audited build.

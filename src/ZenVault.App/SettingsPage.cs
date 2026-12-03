using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace ZenVault.App;

public sealed partial class MainWindow
{
    private void ShowSettings()
    {
        if (!vault.IsUnlocked || vault.Data is null) return;
        var data = vault.Data;
        var d = Ui.Dialog(this, "Vault settings", 650, 780); var p = Ui.Stack(); p.Margin = new Thickness(30);
        p.Children.Add(Ui.Heading("Vault settings", 28)); p.Children.Add(Ui.Text("Private by default. Adjust how your vault behaves.", 14, Ui.Muted));
        var auto = new CheckBox { Content = "Lock automatically after inactivity", IsChecked = data.Settings.AutoLock };
        var minutes = new ComboBox { ItemsSource = new[] { 1, 2, 3, 5, 10, 15, 30, 60, 120 }, SelectedItem = data.Settings.LockMinutes };
        p.Children.Add(auto); Ui.Field(p, "Delay in minutes", minutes);
        var reveal = new CheckBox { Content = "Verify before showing or editing each password", IsChecked = data.Settings.VerifyEachReveal }; p.Children.Add(reveal);
        p.Children.Add(Ui.Text("Passwords hide again after 15 seconds or when the app loses focus. Minimizing, Windows lock and sleep always lock the vault.", 12, Ui.Muted));
        p.Children.Add(Ui.Heading("Account", 20)); var username = Ui.Input(data.Username, 100); Ui.Field(p, "Username", username);
        var oldPassword = Ui.Secret(); var oldPin = Ui.Secret(6); var newPassword = Ui.Secret(); var confirm = Ui.Secret(); var newPin = Ui.Secret(6);
        Ui.Field(p, "Current master password · for account or Hello changes", oldPassword); Ui.Field(p, "Current PIN", oldPin);
        Ui.Field(p, "New master password · leave blank to keep it", newPassword); Ui.Field(p, "Confirm new master password", confirm); Ui.Field(p, "New PIN · leave blank to keep it", newPin);
        var hello = new CheckBox { Content = "Enable Windows Hello as an alternative to the vault PIN", IsChecked = vault.HelloEnabled }; p.Children.Add(hello);
        p.Children.Add(Ui.Text("Windows handles fingerprint, face or device PIN verification. Hello works only on this Windows account and device. Your master password is always required at login.", 12, Ui.Muted));
        var question = Ui.Input(data.SecurityQuestion, 300); var answer = Ui.Secret(); answer.Password = data.SecurityAnswer;
        Ui.Field(p, "Private memory question", question); Ui.Field(p, "Private memory answer · never used for recovery", answer);
        var error = Ui.Text("", 12); error.Margin = new Thickness(0, 20, 0, 10); p.Children.Add(error);
        var save = Ui.Button("Save settings", async (_, _) =>
        {
            if (busy || !vault.IsUnlocked) return; busy = true; int token = generation;
            try
            {
                if (minutes.SelectedItem is not int delay) throw new ArgumentException("Choose an inactivity delay.");
                if (string.IsNullOrWhiteSpace(username.Text)) throw new ArgumentException("Enter a username.");
                bool changing = username.Text.Trim() != data.Username || newPassword.Password.Length > 0 || newPin.Password.Length > 0;
                bool changeHello = hello.IsChecked == true && (!vault.HelloEnabled || changing);
                string password = newPassword.Password.Length > 0 ? newPassword.Password : oldPassword.Password;
                string pin = newPin.Password.Length > 0 ? newPin.Password : oldPin.Password;
                if (changing || changeHello)
                {
                    attempts.EnsureAllowed(); await vault.VerifyPinAsync(oldPassword.Password, oldPin.Password);
                    if (token != generation || !vault.IsUnlocked) return;
                    if (newPassword.Password != confirm.Password) throw new ArgumentException("The new passwords do not match.");
                    Core.VaultService.ValidateCredentials(username.Text, password, pin);
                    // Verify Windows Hello before changing credentials so cancellation leaves the vault untouched.
                    if (changeHello && !await LocalPlatform.VerifyHelloAsync(d)) { error.Text = "Windows Hello was cancelled. No changes were saved."; return; }
                    if (token != generation || !vault.IsUnlocked) return;
                    if (changing) await vault.ChangeCredentialsAsync(username.Text, password, pin);
                    if (token != generation || !vault.IsUnlocked) return;
                    if (changeHello)
                    {
                        string factor = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                        await vault.EnableHelloAsync(password, pin, factor, LocalPlatform.ProtectFactor(factor));
                    }
                    if (token != generation || !vault.IsUnlocked) return;
                    attempts.Succeeded();
                }
                if (hello.IsChecked != true) vault.DisableHello();
                data.Settings.AutoLock = auto.IsChecked == true; data.Settings.LockMinutes = delay; data.Settings.VerifyEachReveal = reveal.IsChecked == true;
                data.SecurityQuestion = question.Text; data.SecurityAnswer = answer.Password;
                vault.Save(); LocalPlatform.Record(store.DirectoryPath, "SETTINGS_SAVED"); d.DialogResult = true;
            }
            catch (CryptographicException) { attempts.Failed(); error.Text = "Current password or PIN is incorrect, or Windows Hello is unavailable."; if (attempts.Remaining > TimeSpan.Zero) LockVault("Too many verification attempts."); }
            catch (Exception e) { error.Text = Ui.SafeError(e); }
            finally { busy = false; }
        }); p.Children.Add(save);
        p.Children.Add(Ui.Heading("Encrypted backup", 20));
        p.Children.Add(Ui.Text("Back up the encrypted vault to a location you choose. The backup requires the credentials or recovery key that were active when it was created.", 12, Ui.Muted));
        p.Children.Add(Ui.Button("Save encrypted backup…", (_, _) =>
        {
            var picker = new SaveFileDialog { Filter = "Encrypted Zen vault (*.zpv)|*.zpv", FileName = $"ZenVault-backup-{DateTime.Now:yyyyMMdd-HHmmss}.zpv", OverwritePrompt = true };
            if (picker.ShowDialog(d) != true) return;
            try { store.ExportEncrypted(picker.FileName); LocalPlatform.Record(store.DirectoryPath, "BACKUP_SAVED"); error.Text = "Encrypted backup saved."; }
            catch (Exception e) { error.Text = Ui.SafeError(e); }
        }, true));
        p.Children.Add(Ui.Heading("Recovery key", 20));
        p.Children.Add(Ui.Text("Generate a replacement if your recovery key may have been exposed. Old keys can still open old backups.", 12, Ui.Muted));
        p.Children.Add(Ui.Button("Replace recovery key…", (_, _) =>
        {
            if (MessageBox.Show(d, "Replace the current recovery key? Save the replacement before continuing.", "Replace recovery key", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            try { ShowRecoveryKey(vault.RotateRecoveryKey()); LocalPlatform.Record(store.DirectoryPath, "RECOVERY_ROTATED"); }
            catch (Exception e) { error.Text = Ui.SafeError(e); }
        }, true));
        p.Children.Add(Ui.Text("Vault location\n" + store.DirectoryPath + "\n\nNo network code, telemetry, browser integration or automatic updates. Source: github.com/yhde-oliveira-falcao/zen-password-vault\n\nBuild 1.0.0 · Not independently audited or publisher-signed.", 11, Ui.Muted));
        d.Content = Ui.Scroll(p); bool saved = OpenDialog(d);
        oldPassword.Clear(); oldPin.Clear(); newPassword.Clear(); confirm.Clear(); newPin.Clear(); answer.Clear();
        if (saved && vault.IsUnlocked) ShowVault();
    }
}

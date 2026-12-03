using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using ZenVault.Core;

namespace ZenVault.App;

public sealed partial class MainWindow : Window
{
    private readonly VaultStore store;
    private readonly VaultService vault;
    private readonly AttemptLimiter attempts;
    private readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTimeOffset lastActivity = DateTimeOffset.UtcNow;
    private int generation;
    private bool busy;
    private bool recovering;
    private readonly List<Window> dialogs = [];
    private readonly List<Action> hideSecrets = [];

    public MainWindow(string? dataDirectory = null)
    {
        Title = "Zen Password Vault 1.0 · ZENTROFUSE"; Width = 1220; Height = 820; MinWidth = 980; MinHeight = 650;
        FontFamily = new FontFamily("Segoe UI"); FontSize = 14; Foreground = Ui.Ink;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/ZenPasswordVault;component/Assets/zentrofuse.ico"));
        store = new VaultStore(dataDirectory ?? LocalPlatform.PrepareDataDirectory()); vault = new VaultService(store); attempts = new AttemptLimiter(store.DirectoryPath);
        SourceInitialized += (_, _) => LocalPlatform.ExcludeFromScreenCapture(this);
        PreviewKeyDown += (_, e) => { lastActivity = DateTimeOffset.UtcNow; if (e.Key == Key.L && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) LockVault("Locked."); };
        PreviewMouseDown += (_, _) => lastActivity = DateTimeOffset.UtcNow;
        PreviewMouseMove += (_, _) => { if (IsActive) lastActivity = DateTimeOffset.UtcNow; };
        Deactivated += (_, _) => { foreach (var hide in hideSecrets.ToArray()) hide(); };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized) LockVault("Locked when minimized."); };
        SystemEvents.SessionSwitch += OnSessionSwitch; SystemEvents.PowerModeChanged += OnPowerChanged;
        clock.Tick += (_, _) => CheckSession(); clock.Start();
        Closed += (_, _) => { clock.Stop(); SystemEvents.SessionSwitch -= OnSessionSwitch; SystemEvents.PowerModeChanged -= OnPowerChanged; vault.Dispose(); store.Dispose(); };
        ShowAuth(!store.Exists);
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff or SessionSwitchReason.RemoteDisconnect or SessionSwitchReason.ConsoleDisconnect)
            Dispatcher.Invoke(() => LockVault("Windows session locked."));
    }
    private void OnPowerChanged(object sender, PowerModeChangedEventArgs e)
    { if (e.Mode == PowerModes.Suspend) Dispatcher.Invoke(() => LockVault("Locked before sleep.")); }
    private void CheckSession()
    {
        if (!vault.IsUnlocked || vault.Data is null) return;
        if (recovering) return;
        if (vault.Data.Settings.AutoLock && DateTimeOffset.UtcNow - lastActivity > TimeSpan.FromMinutes(vault.Data.Settings.LockMinutes)) LockVault("Locked after inactivity.");
    }
    public void LockVault(string message)
    {
        generation++; recovering = false;
        foreach (var hide in hideSecrets.ToArray()) hide(); hideSecrets.Clear();
        vault.Lock();
        foreach (var dialog in dialogs.ToArray()) dialog.Close(); dialogs.Clear();
        LocalPlatform.Record(store.DirectoryPath, "SESSION_LOCKED"); ShowAuth(!store.Exists, message);
    }
    private bool OpenDialog(Window dialog)
    {
        dialogs.Add(dialog);
        dialog.Closing += (_, e) => { if (busy && vault.IsUnlocked && dialog.DialogResult != true) e.Cancel = true; };
        dialog.PreviewKeyDown += (_, _) => lastActivity = DateTimeOffset.UtcNow;
        dialog.PreviewMouseDown += (_, _) => lastActivity = DateTimeOffset.UtcNow;
        dialog.PreviewMouseMove += (_, _) => lastActivity = DateTimeOffset.UtcNow;
        try { return dialog.ShowDialog() == true; }
        finally { dialogs.Remove(dialog); lastActivity = DateTimeOffset.UtcNow; }
    }
    private UIElement BrandPanel()
    {
        var p = Ui.Stack(); p.Margin = new Thickness(32, 38, 32, 26);
        p.Children.Add(new Image { Source = new BitmapImage(new Uri("pack://application:,,,/ZenPasswordVault;component/Assets/zentrofuse.png")), Height = 58, Width = 58, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 18) });
        p.Children.Add(Ui.Text("Z E N T R O F U S E", 12, Brushes.White));
        var label = Ui.Text("Your passwords.\nYour computer.", 31, Brushes.White); label.FontWeight = FontWeights.SemiBold; label.Margin = new Thickness(0, 75, 0, 22); p.Children.Add(label);
        p.Children.Add(Ui.Text("A private space for the keys\nto your digital life.", 15, new SolidColorBrush(Color.FromRgb(184, 206, 191))));
        var line = new Border { Height = 1, Background = new SolidColorBrush(Color.FromRgb(75, 112, 90)), Margin = new Thickness(0, 65, 0, 24) }; p.Children.Add(line);
        p.Children.Add(Ui.Text("01  /  LOCAL BY DESIGN", 11, new SolidColorBrush(Color.FromRgb(200, 222, 148))));
        p.Children.Add(Ui.Text("No cloud account. No tracking.\nEncrypted on this device.", 13, new SolidColorBrush(Color.FromRgb(184, 206, 191))));
        return new Border { Background = new LinearGradientBrush(Color.FromRgb(16, 48, 40), Color.FromRgb(40, 72, 49), 65), Child = p };
    }

    private void ShowAuth(bool setup, string message = "")
    {
        var grid = new Grid { Background = new LinearGradientBrush(Color.FromRgb(238, 243, 238), Color.FromRgb(225, 234, 222), 45) }; grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310) }); grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.Children.Add(BrandPanel());
        var p = Ui.Stack(); p.MaxWidth = 500; p.Margin = new Thickness(44, 32, 44, 32);
        p.Children.Add(Ui.Text("ZEN PASSWORD VAULT  /  1.0", 11, Ui.Muted));
        p.Children.Add(Ui.Heading(setup ? "Make it yours." : "Welcome back."));
        p.Children.Add(Ui.Text(setup ? "Create one local vault for this Windows account." : "Unlock your vault with your master password and PIN, or Windows Hello.", 14, Ui.Muted));
        var user = Ui.Input("", 100); var password = Ui.Secret(); var confirm = Ui.Secret(); var pin = Ui.Secret(6);
        Ui.Field(p, "Username", user); Ui.Field(p, "Master password" + (setup ? " · 14 characters minimum" : ""), password);
        if (setup) Ui.Field(p, "Confirm master password", confirm);
        Ui.Field(p, "Vault PIN · 4–6 digits", pin);
        ComboBox? question = null; PasswordBox? answer = null;
        if (setup)
        {
            question = new ComboBox { IsEditable = true, MaxWidth = 450, ItemsSource = new[] { "What private phrase helps me remember my password?", "What place has a special meaning to me?", "What was my first personal project?", "What is a detail only I would remember?" }.OrderBy(_ => RandomNumberGenerator.GetInt32(int.MaxValue)).ToArray() };
            question.Text = "What private phrase helps me remember my password?";
            Ui.Field(p, "Private memory question · choose or type your own", question);
            answer = Ui.Secret(); Ui.Field(p, "Private answer · optional, encrypted inside the vault", answer);
            p.Children.Add(Ui.Text("Your question cannot reset the vault. Setup gives you a recovery key—keep it somewhere safe outside this computer.", 11, Ui.Muted));
        }
        var error = Ui.Text(message, 12, new SolidColorBrush(Color.FromRgb(145, 57, 44))); error.Margin = new Thickness(0, 16, 0, 12); p.Children.Add(error);
        var actions = Ui.Row(); Button? submit = null;
        async Task Authenticate(bool hello)
        {
            if (busy) return; busy = true; submit!.IsEnabled = false; error.Text = "Unlocking securely…"; int token = generation;
            try
            {
                attempts.EnsureAllowed();
                if (setup)
                {
                    if (password.Password != confirm.Password) throw new ArgumentException("The two master passwords do not match.");
                    if (question!.Text.Length > 300) throw new ArgumentException("Keep the question under 300 characters.");
                    string recovery = await vault.CreateAsync(user.Text, password.Password, pin.Password, question.Text, answer!.Password);
                    if (token != generation) { vault.Lock(); ShowAuth(false, "Locked."); return; }
                    password.Clear(); confirm.Clear(); pin.Clear(); answer.Clear();
                    LocalPlatform.Record(store.DirectoryPath, "VAULT_CREATED"); ShowRecoveryKey(recovery);
                }
                else
                {
                    string factor = pin.Password;
                    if (hello)
                    {
                        if (!vault.HelloEnabled) throw new InvalidOperationException("Unlock with your PIN first, then enable Windows Hello in Settings.");
                        if (!await LocalPlatform.VerifyHelloAsync(this)) { error.Text = "Windows Hello was cancelled."; return; }
                        factor = LocalPlatform.UnprotectFactor(vault.GetHelloProtectedFactor());
                    }
                    await vault.UnlockAsync(user.Text, password.Password, factor, hello);
                    if (token != generation) { vault.Lock(); return; }
                    password.Clear(); pin.Clear();
                    LocalPlatform.Record(store.DirectoryPath, "SESSION_UNLOCKED");
                }
                attempts.Succeeded(); lastActivity = DateTimeOffset.UtcNow; ShowVault();
            }
            catch (CryptographicException) { attempts.Failed(); LocalPlatform.Record(store.DirectoryPath, "AUTH_FAILED"); error.Text = "Username, password, or verification is incorrect, or the vault is damaged."; }
            catch (Exception e) { error.Text = Ui.SafeError(e); }
            finally { busy = false; submit!.IsEnabled = true; }
        }
        submit = Ui.Button(setup ? "Create vault  →" : "Unlock vault  →", async (_, _) => await Authenticate(false)); submit.IsDefault = true; actions.Children.Add(submit);
        if (!setup) actions.Children.Add(Ui.Button("Windows Hello", async (_, _) => await Authenticate(true), true));
        p.Children.Add(actions);
        if (!setup) { var recovery = Ui.Button("Use recovery key", (_, _) => RecoverVault(), true); recovery.Margin = new Thickness(0, 22, 0, 0); recovery.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(recovery); }
        else
        {
            var restore = Ui.Button("Restore encrypted backup…", (_, _) =>
            {
                if (busy) return;
                var picker = new OpenFileDialog { Filter = "Encrypted Zen vault (*.zpv)|*.zpv", CheckFileExists = true };
                if (picker.ShowDialog(this) != true) return;
                try { store.RestoreEncrypted(picker.FileName); LocalPlatform.Record(store.DirectoryPath, "BACKUP_RESTORED"); ShowAuth(false, "Backup restored. Use the credentials or recovery key from that backup."); }
                catch (Exception e) { error.Text = Ui.SafeError(e); }
            }, true); restore.Margin = new Thickness(0, 20, 0, 0); p.Children.Add(restore);
        }
        var scroll = Ui.Scroll(p); Grid.SetColumn(scroll, 1); grid.Children.Add(scroll); Content = grid;
        Loaded += FocusUser;
        void FocusUser(object sender, RoutedEventArgs e) { user.Focus(); Loaded -= FocusUser; }
    }

    private void ShowRecoveryKey(string key)
    {
        var d = Ui.Dialog(this, "Save your recovery key", 560, 440); var p = Ui.Stack(); p.Margin = new Thickness(30);
        p.Children.Add(Ui.Heading("Keep this key safe.", 26));
        p.Children.Add(Ui.Text("This key can unlock your vault and reset its credentials. Store it offline, separately from your vault. Anyone with this key and your vault file can read your passwords."));
        var text = Ui.Input(key); text.IsReadOnly = true; text.TextWrapping = TextWrapping.Wrap; text.FontFamily = new FontFamily("Consolas"); text.Height = 88; p.Children.Add(text);
        var check = new CheckBox { Content = "I have stored this recovery key safely." }; p.Children.Add(check);
        var done = Ui.Button("Continue", (_, _) => d.DialogResult = true); done.IsEnabled = false; check.Checked += (_, _) => done.IsEnabled = true; check.Unchecked += (_, _) => done.IsEnabled = false; p.Children.Add(done);
        d.Closing += (_, e) => { if (d.DialogResult != true && vault.IsUnlocked) e.Cancel = true; };
        d.Content = p; OpenDialog(d); text.Clear();
    }

    private async void RecoverVault()
    {
        if (busy) return;
        var d = Ui.Dialog(this, "Recover local vault", 540, 700); var p = Ui.Stack(); p.Margin = new Thickness(28);
        p.Children.Add(Ui.Heading("Recover your vault", 25)); p.Children.Add(Ui.Text("Enter your recovery key and choose new credentials. The old PIN and Windows Hello enrollment will be revoked.", 13, Ui.Muted));
        var key = Ui.Secret(100); var username = Ui.Input("", 100); var password = Ui.Secret(); var confirm = Ui.Secret(); var pin = Ui.Secret(6);
        Ui.Field(p, "Recovery key", key); Ui.Field(p, "New username", username); Ui.Field(p, "New master password · at least 14 characters", password); Ui.Field(p, "Confirm master password", confirm); Ui.Field(p, "New PIN · 4–6 digits", pin);
        var error = Ui.Text("", 12); error.Margin = new Thickness(0, 18, 0, 12); p.Children.Add(error);
        var button = Ui.Button("Recover vault", async (_, _) =>
        {
            if (busy) return; busy = true; var token = generation;
            try
            {
                attempts.EnsureAllowed();
                if (password.Password != confirm.Password) throw new ArgumentException("The passwords do not match.");
                VaultService.ValidateCredentials(username.Text, password.Password, pin.Password);
                vault.Recover(key.Password); recovering = true;
                await vault.ChangeCredentialsAsync(username.Text, password.Password, pin.Password);
                if (token != generation) { vault.Lock(); return; }
                attempts.Succeeded(); d.DialogResult = true;
            }
            catch (CryptographicException) { attempts.Failed(); vault.Lock(); error.Text = "Recovery key is incorrect, or the vault is damaged."; }
            catch (Exception e) { vault.Lock(); error.Text = Ui.SafeError(e); }
            finally { busy = false; recovering = false; }
        }); p.Children.Add(button); d.Content = Ui.Scroll(p);
        if (OpenDialog(d) && vault.IsUnlocked)
        {
            // Rotate the bearer recovery secret after every successful recovery.
            try { ShowRecoveryKey(vault.RotateRecoveryKey()); LocalPlatform.Record(store.DirectoryPath, "VAULT_RECOVERED"); ShowVault(); }
            catch (Exception e) { LockVault(Ui.SafeError(e)); }
        }
        key.Clear(); password.Clear(); confirm.Clear(); pin.Clear();
        await Task.CompletedTask;
    }
}

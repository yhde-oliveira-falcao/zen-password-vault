using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ZenVault.Core;

namespace ZenVault.App;

public sealed partial class MainWindow
{
    public sealed class EntryRow(VaultEntry entry) : INotifyPropertyChanged
    {
        public VaultEntry Entry { get; } = entry;
        public string Name => Entry.Name;
        public string Url => Entry.Url;
        public string Username => Entry.Username;
        private bool visible;
        public string Secret => visible ? Entry.Password : "••••••••••••";
        public string Action => visible ? "Hide" : "Show";
        public bool Visible { get => visible; set { visible = value; Changed(nameof(Secret)); Changed(nameof(Action)); } }
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    }

    private void ShowVault()
    {
        if (!vault.IsUnlocked || vault.Data is null) return;
        var root = new Grid { Background = new LinearGradientBrush(Color.FromRgb(238, 243, 238), Color.FromRgb(225, 234, 222), 45) }; root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(235) }); root.ColumnDefinitions.Add(new ColumnDefinition());
        var side = Ui.Stack(); side.Margin = new Thickness(24, 30, 24, 20);
        side.Children.Add(new Image { Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/ZenPasswordVault;component/Assets/zentrofuse.png")), Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) });
        side.Children.Add(Ui.Text("Z E N T R O F U S E", 12, Brushes.White));
        var name = Ui.Text("Zen\nPassword Vault", 27, Brushes.White); name.FontWeight = FontWeights.SemiBold; name.Margin = new Thickness(0, 28, 0, 8); side.Children.Add(name);
        side.Children.Add(Ui.Text("VERSION 1.0", 10, new SolidColorBrush(Color.FromRgb(187, 211, 150))));
        var nav = Ui.Text("▣   All passwords", 15, Brushes.White); nav.Margin = new Thickness(0, 52, 0, 30); side.Children.Add(nav);
        var settings = Ui.Button("Settings", async (_, _) => { if (await VerifySensitiveAsync()) ShowSettings(); }, true); side.Children.Add(settings);
        var lockButton = Ui.Button("Lock vault   Ctrl+L", (_, _) => LockVault("Locked."), true); lockButton.Margin = new Thickness(0, 12, 8, 0); side.Children.Add(lockButton);
        var local = Ui.Text("●  STORED ON THIS DEVICE\n\nNo cloud. No tracking.", 11, new SolidColorBrush(Color.FromRgb(188, 211, 165))); local.Margin = new Thickness(0, 70, 0, 0); side.Children.Add(local);
        root.Children.Add(new Border { Child = side, Background = new LinearGradientBrush(Color.FromRgb(19, 49, 41), Color.FromRgb(37, 68, 47), 70) });
        var main = new Grid { Margin = new Thickness(34, 30, 34, 24) }; Grid.SetColumn(main, 1); root.Children.Add(main);
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); main.RowDefinitions.Add(new RowDefinition()); main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var top = Ui.Stack(); top.Children.Add(Ui.Text("PRIVATE WORKSPACE  /  " + vault.Data.Username.ToUpperInvariant(), 11, Ui.Muted)); top.Children.Add(Ui.Heading("All passwords", 32)); top.Children.Add(Ui.Text("One place. Under your control.", 14, Ui.Muted)); main.Children.Add(top);
        var tools = new Grid { Margin = new Thickness(0, 16, 0, 20) }; tools.ColumnDefinitions.Add(new ColumnDefinition()); tools.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); tools.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var search = Ui.Input(); search.Tag = "Search passwords…"; search.ToolTip = "Search names, sites and usernames"; System.Windows.Automation.AutomationProperties.SetName(search, "Search passwords"); search.Margin = new Thickness(0, 0, 16, 0); tools.Children.Add(search);
        var import = Ui.Button("Import CSV", (_, _) => ImportCsv(), true); Grid.SetColumn(import, 1); tools.Children.Add(import);
        var add = Ui.Button("+ Add password", (_, _) => EditEntry(null)); Grid.SetColumn(add, 2); tools.Children.Add(add); Grid.SetRow(tools, 1); main.Children.Add(tools);
        var table = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, CanUserDeleteRows = false, CanUserReorderColumns = false, SelectionMode = DataGridSelectionMode.Single };
        table.Columns.Add(new DataGridTextColumn { Header = "APP / SERVICE", Binding = new Binding(nameof(EntryRow.Name)), Width = new DataGridLength(1.1, DataGridLengthUnitType.Star) });
        table.Columns.Add(new DataGridTextColumn { Header = "WEBSITE", Binding = new Binding(nameof(EntryRow.Url)), Width = new DataGridLength(1.1, DataGridLengthUnitType.Star) });
        table.Columns.Add(new DataGridTextColumn { Header = "USERNAME / EMAIL", Binding = new Binding(nameof(EntryRow.Username)), Width = new DataGridLength(1.3, DataGridLengthUnitType.Star) });
        table.Columns.Add(new DataGridTextColumn { Header = "PASSWORD", Binding = new Binding(nameof(EntryRow.Secret)), Width = new DataGridLength(1.2, DataGridLengthUnitType.Star) });
        var factory = new FrameworkElementFactory(typeof(Button)); factory.SetBinding(ContentProperty, new Binding(nameof(EntryRow.Action))); factory.SetValue(StyleProperty, FindResource("QuietButton")); factory.SetValue(Control.PaddingProperty, new Thickness(10, 7, 10, 7));
        factory.AddHandler(Button.ClickEvent, new RoutedEventHandler(async (sender, _) =>
        {
            if ((sender as FrameworkElement)?.DataContext is not EntryRow row) return;
            if (row.Visible) { row.Visible = false; return; }
            if (vault.Data?.Settings.VerifyEachReveal == true && !await VerifySensitiveAsync()) return;
            if (!vault.IsUnlocked) return;
            row.Visible = true;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) }; timer.Tick += (_, _) => { row.Visible = false; timer.Stop(); }; timer.Start();
            LocalPlatform.Record(store.DirectoryPath, "SECRET_REVEALED");
        }));
        table.Columns.Add(new DataGridTemplateColumn { Header = "", CellTemplate = new DataTemplate { VisualTree = factory }, Width = 88 });
        var rows = vault.Data.Entries.Select(e => new EntryRow(e)).ToList(); table.ItemsSource = rows;
        hideSecrets.Clear(); hideSecrets.Add(() => { foreach (var row in rows) row.Visible = false; });
        search.TextChanged += (_, _) => { foreach (var row in rows) row.Visible = false; string q = search.Text; table.ItemsSource = rows.Where(r => r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || r.Url.Contains(q, StringComparison.OrdinalIgnoreCase) || r.Username.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList(); };
        var context = new ContextMenu(); var edit = new MenuItem { Header = "Edit password" }; var delete = new MenuItem { Header = "Delete password" }; context.Items.Add(edit); context.Items.Add(delete); table.ContextMenu = context;
        table.PreviewMouseRightButtonDown += (_, e) => { var source = e.OriginalSource as DependencyObject; while (source is not null && source is not DataGridRow) source = VisualTreeHelper.GetParent(source); if (source is DataGridRow row) row.IsSelected = true; };
        edit.Click += (_, _) => { if (table.SelectedItem is EntryRow row) EditEntry(row.Entry); };
        delete.Click += (_, _) =>
        {
            if (table.SelectedItem is not EntryRow row || vault.Data is null) return;
            if (MessageBox.Show(this, "Delete this password from the vault? An encrypted previous version may still contain it.", "Delete password", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            vault.Data.Entries.Remove(row.Entry); Persist("ENTRY_DELETED");
        };
        var area = new Grid(); area.Children.Add(table);
        if (rows.Count == 0)
        {
            var empty = Ui.Stack(); empty.HorizontalAlignment = HorizontalAlignment.Center; empty.VerticalAlignment = VerticalAlignment.Center; empty.MaxWidth = 360;
            empty.Children.Add(Ui.Heading("Start with your first password.", 22)); empty.Children.Add(Ui.Text("Import a Google Password Manager CSV, or add a password using the button above.", 14, Ui.Muted)); area.Children.Add(empty);
        }
        Grid.SetRow(area, 2); main.Children.Add(area);
        var footer = Ui.Text($"{rows.Count} saved {(rows.Count == 1 ? "password" : "passwords")}   ·   Encrypted locally   ·   " + (vault.Data.Settings.AutoLock ? $"Locks after {vault.Data.Settings.LockMinutes} min of inactivity" : "Automatic inactivity lock is off") + "   ·   Right-click to edit or delete", 11, Ui.Muted); footer.Margin = new Thickness(0, 16, 0, 0); Grid.SetRow(footer, 3); main.Children.Add(footer);
        Content = root;
    }

    private void Persist(string code)
    {
        try { vault.Save(); LocalPlatform.Record(store.DirectoryPath, code); ShowVault(); }
        catch (Exception e) { LockVault("Saving failed. The previous saved vault is preserved. " + Ui.SafeError(e)); }
    }

    private async Task<bool> VerifySensitiveAsync()
    {
        if (!vault.IsUnlocked || busy) return false;
        var d = Ui.Dialog(this, "Verify access", 500, 450); var p = Ui.Stack(); p.Margin = new Thickness(28);
        p.Children.Add(Ui.Heading("Verify it’s you", 25)); p.Children.Add(Ui.Text("Enter your master password and vault PIN, or verify with enrolled Windows Hello.", 13, Ui.Muted));
        var password = Ui.Secret(); var pin = Ui.Secret(6); Ui.Field(p, "Master password", password); Ui.Field(p, "Vault PIN", pin);
        var error = Ui.Text("", 12); error.Margin = new Thickness(0, 16, 0, 10); p.Children.Add(error);
        var actions = Ui.Row(); actions.Children.Add(Ui.Button("Verify", async (_, _) =>
        {
            if (busy) return; busy = true; var token = generation;
            try { attempts.EnsureAllowed(); await vault.VerifyPinAsync(password.Password, pin.Password); if (token != generation || !vault.IsUnlocked) return; attempts.Succeeded(); d.DialogResult = true; }
            catch (CryptographicException) { attempts.Failed(); error.Text = "Incorrect credentials."; if (attempts.Remaining > TimeSpan.Zero) LockVault("Too many verification attempts."); }
            catch (Exception e) { error.Text = Ui.SafeError(e); }
            finally { busy = false; }
        }));
        if (vault.HelloEnabled) actions.Children.Add(Ui.Button("Windows Hello", async (_, _) =>
        {
            if (busy) return; busy = true; var token = generation;
            try { attempts.EnsureAllowed(); if (await LocalPlatform.VerifyHelloAsync(d) && token == generation && vault.IsUnlocked) { attempts.Succeeded(); d.DialogResult = true; } }
            catch (Exception e) { error.Text = Ui.SafeError(e); }
            finally { busy = false; }
        }, true));
        p.Children.Add(actions); d.Content = p; bool result = OpenDialog(d); password.Clear(); pin.Clear(); await Task.CompletedTask; return result && vault.IsUnlocked;
    }

    private void ImportCsv()
    {
        if (!vault.IsUnlocked) return;
        var picker = new OpenFileDialog { Title = "Import Google Password Manager CSV", Filter = "CSV files (*.csv)|*.csv", CheckFileExists = true };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            using var stream = new FileStream(picker.FileName, FileMode.Open, FileAccess.Read, FileShare.Read);
            var entries = GoogleCsvImporter.Parse(stream);
            var existing = vault.Data!.Entries;
            var fingerprints = existing.Select(EntryFingerprint).ToHashSet(StringComparer.Ordinal);
            var unique = entries.Where(e => fingerprints.Add(EntryFingerprint(e))).ToList();
            if (existing.Count + unique.Count > 20_000) throw new InvalidDataException("Import would exceed the 20,000-entry limit.");
            if (MessageBox.Show(this, $"Import {unique.Count} passwords? {entries.Count - unique.Count} exact duplicates will be skipped.\n\nThe original CSV remains unencrypted. Remove it from Downloads and the Recycle Bin after checking the import.", "Confirm CSV import", MessageBoxButton.YesNo, MessageBoxImage.Information) != MessageBoxResult.Yes) return;
            existing.AddRange(unique); Persist("CSV_IMPORTED");
        }
        catch (Exception e) { MessageBox.Show(this, Ui.SafeError(e), "Import could not complete"); }
    }
    private static string EntryFingerprint(VaultEntry e) => Convert.ToHexString(SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new[] { e.Name, e.Url, e.Username, e.Password, e.Notes })));

    private async void EditEntry(VaultEntry? entry)
    {
        if (!vault.IsUnlocked) return;
        if (entry is not null && vault.Data!.Settings.VerifyEachReveal && !await VerifySensitiveAsync()) return;
        if (!vault.IsUnlocked) return;
        var d = Ui.Dialog(this, entry is null ? "Add password" : "Edit password", 560, 720); var p = Ui.Stack(); p.Margin = new Thickness(28);
        p.Children.Add(Ui.Heading(entry is null ? "Add a password" : "Edit password", 25));
        var name = Ui.Input(entry?.Name ?? "", 65_536); var url = Ui.Input(entry?.Url ?? "", 65_536); var user = Ui.Input(entry?.Username ?? "", 65_536); var password = Ui.Secret(65_536); password.Password = entry?.Password ?? "";
        Ui.Field(p, "App or service", name); Ui.Field(p, "Website · optional", url); Ui.Field(p, "Username or email", user); Ui.Field(p, "Password", password);
        var generate = Ui.Button("Generate a strong password", (_, _) => password.Password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)), true); generate.Margin = new Thickness(0, 10, 0, 0); p.Children.Add(generate);
        var notes = Ui.Input(entry?.Notes ?? "", 65_536); notes.AcceptsReturn = true; notes.Height = 90; Ui.Field(p, "Notes · optional", notes);
        var error = Ui.Text("", 12); error.Margin = new Thickness(0, 16, 0, 8); p.Children.Add(error);
        p.Children.Add(Ui.Button("Save password", (_, _) =>
        {
            if (!vault.IsUnlocked) return;
            if (string.IsNullOrWhiteSpace(name.Text)) { error.Text = "Enter an app or service name."; return; }
            if (entry is null && vault.Data!.Entries.Count >= 20_000) { error.Text = "The vault has reached its 20,000-entry limit."; return; }
            var item = new VaultEntry { Id = entry?.Id ?? Guid.NewGuid(), Name = name.Text, Url = url.Text, Username = user.Text, Password = password.Password, Notes = notes.Text };
            if (entry is not null) vault.Data!.Entries.Remove(entry);
            vault.Data!.Entries.Add(item); d.DialogResult = true;
        }));
        d.Content = Ui.Scroll(p); bool saved = OpenDialog(d); password.Clear(); notes.Clear(); if (saved && vault.IsUnlocked) Persist(entry is null ? "ENTRY_CREATED" : "ENTRY_EDITED");
    }
}

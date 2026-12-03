using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ZenVault.App;
using ZenVault.Core;

internal static class Program
{
    private static int checks;
    [STAThread]
    private static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources = new ResourceDictionary { Source = new Uri("pack://application:,,,/ZenPasswordVault;component/Theme.xaml") };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        int result = 1;
        var task = RunAsync(args.Length > 0 ? Path.GetFullPath(args[0]) : Path.GetFullPath(".build/previews"));
        task.GetAwaiter().OnCompleted(() => { try { task.GetAwaiter().GetResult(); result = 0; } catch (Exception e) { Console.Error.WriteLine(e); } Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Background); });
        Dispatcher.Run(); return result;
    }
    private static void Check(bool value, string description)
    { if (!value) throw new Exception(description); Console.WriteLine("PASS " + description); checks++; }
    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i); if (child is T item) yield return item;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }
    private static void Render(MainWindow window, string path)
    {
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        var root = (FrameworkElement)window.Content; root.Measure(new Size(1220, 780)); root.Arrange(new Rect(0, 0, 1220, 780)); root.UpdateLayout();
        var bitmap = new RenderTargetBitmap(1220, 780, 96, 96, PixelFormats.Pbgra32); bitmap.Render(root);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using var file = File.Create(path); encoder.Save(file);
    }
    private static async Task RunAsync(string output)
    {
        Directory.CreateDirectory(output);
        string fixture = Path.Combine(output, "fixture-" + Guid.NewGuid());
        var window = new MainWindow(fixture) { ShowActivated = false, ShowInTaskbar = false, Left = -20000, Top = -20000 };
        window.Show();
        var vault = (VaultService)typeof(MainWindow).GetField("vault", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
        void Call(string name, params object[] values) => typeof(MainWindow).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, values);
        try
        {
            Render(window, Path.Combine(output, "setup.png"));
            Check(Descendants<PasswordBox>((DependencyObject)window.Content).Count() == 4, "registration has masked password, confirmation, PIN and answer inputs");
            await vault.CreateAsync("Alex", "sample-only passphrase 274!", "846251", "Private question", "Fixture answer");
            vault.Data!.Entries.AddRange(new[]
            {
                new VaultEntry { Name = "Google", Url = "accounts.google.com", Username = "alex@example.com", Password = "sample-only-password-1" },
                new VaultEntry { Name = "GitHub", Url = "github.com", Username = "alex-studio", Password = "sample-only-password-2" },
                new VaultEntry { Name = "Figma", Url = "figma.com", Username = "alex@example.com", Password = "sample-only-password-3" },
                new VaultEntry { Name = "Linear", Url = "linear.app", Username = "alex@example.com", Password = "sample-only-password-4" }
            }); vault.Save(); Call("ShowVault"); Render(window, Path.Combine(output, "vault.png"));
            var table = Descendants<DataGrid>((DependencyObject)window.Content).Single();
            Check(table.Columns.Count == 5 && table.Items.Count == 4 && table.IsReadOnly, "vault renders four fixture rows with five read-only columns");
            var first = table.Items[0]; var secret = first.GetType().GetProperty("Secret")!;
            Check((string)secret.GetValue(first)! == "••••••••••••", "table masks secrets by default");
            var search = Descendants<TextBox>((DependencyObject)window.Content).Single(); search.Text = "github";
            Check(table.Items.Count == 1, "search filters service names"); search.Text = "example.com"; Check(table.Items.Count == 3, "search filters usernames"); search.Text = "";
            var visible = first.GetType().GetProperty("Visible")!; visible.SetValue(first, true); Check((string)secret.GetValue(first)! == "sample-only-password-1", "row display model reveals the exact secret"); visible.SetValue(first, false);
            vault.Data.Settings.AutoLock = true; vault.Data.Settings.LockMinutes = 1;
            typeof(MainWindow).GetField("lastActivity", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, DateTimeOffset.UtcNow.AddMinutes(-2));
            Call("CheckSession"); Check(!vault.IsUnlocked, "inactivity locks and clears the UI session");
            Render(window, Path.Combine(output, "login.png"));
            Check(!Descendants<DataGrid>((DependencyObject)window.Content).Any(), "locked page removes password table from visual tree");
            await vault.UnlockAsync("Alex", "sample-only passphrase 274!", "846251"); Call("ShowVault");
            window.LockVault("Fixture Windows-lock event"); Check(!vault.IsUnlocked && vault.Data is null, "external session lock discards decrypted data");
            Console.WriteLine($"{checks} UI checks passed. Previews: {output}");
        }
        finally { window.Close(); if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }
}

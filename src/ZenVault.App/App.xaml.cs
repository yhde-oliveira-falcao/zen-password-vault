using System.IO;
using System.Windows;

namespace ZenVault.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            // Fail closed. Never write exception messages, stack traces, or secret values to disk.
            if (MainWindow is MainWindow main) main.LockVault("The vault was locked after an unexpected error.");
            MessageBox.Show("The operation could not be completed. The vault is locked. Restart the app if the problem continues.", "Zen Password Vault");
            args.Handled = true;
        };
        try { MainWindow = new MainWindow(); MainWindow.Show(); }
        catch (IOException) { MessageBox.Show("The vault is already open in another instance, or its folder is unavailable.", "Zen Password Vault"); Shutdown(); }
        catch (UnauthorizedAccessException) { MessageBox.Show("The vault folder is not accessible to this Windows account.", "Zen Password Vault"); Shutdown(); }
    }
}

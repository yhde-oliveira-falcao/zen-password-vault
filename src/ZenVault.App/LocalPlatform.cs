using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using Windows.Security.Credentials.UI;

namespace ZenVault.App;

public static class LocalPlatform
{
    public static string PrepareDataDirectory()
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZENTROFUSE", "ZenPasswordVault");
        Directory.CreateDirectory(path);
        // Current user and SYSTEM only; excludes inherited broad read permissions.
        var sid = WindowsIdentity.GetCurrent().User ?? throw new InvalidOperationException("Windows account unavailable.");
        var acl = new DirectorySecurity(); acl.SetAccessRuleProtection(true, false);
        foreach (var identity in new[] { sid, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
            acl.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(path).SetAccessControl(acl);
        return path;
    }

    public static Task<UserConsentVerifierAvailability> HelloAvailabilityAsync() => UserConsentVerifier.CheckAvailabilityAsync().AsTask();
    public static async Task<bool> VerifyHelloAsync(Window owner)
    {
        if (await HelloAvailabilityAsync() != UserConsentVerifierAvailability.Available)
            throw new InvalidOperationException("Set up Windows Hello in Windows Settings first. Fingerprint and face recognition require compatible hardware.");
        return await UserConsentVerifierInterop.RequestVerificationForWindowAsync(new WindowInteropHelper(owner).Handle, "Verify access to Zen Password Vault") == UserConsentVerificationResult.Verified;
    }
    public static byte[] ProtectFactor(string factor) => ProtectedData.Protect(Encoding.UTF8.GetBytes(factor), Encoding.UTF8.GetBytes("ZENTROFUSE:Hello:1"), DataProtectionScope.CurrentUser);
    public static string UnprotectFactor(byte[] protectedFactor)
    {
        var bytes = ProtectedData.Unprotect(protectedFactor, Encoding.UTF8.GetBytes("ZENTROFUSE:Hello:1"), DataProtectionScope.CurrentUser);
        try { return Encoding.UTF8.GetString(bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInputInfo data);
    [StructLayout(LayoutKind.Sequential)] private struct LastInputInfo { public uint Size; public uint Tick; }
    public static TimeSpan WindowsIdleTime()
    {
        var data = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        return GetLastInputInfo(ref data) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - data.Tick)) : TimeSpan.Zero;
    }

    [DllImport("user32.dll")] private static extern uint SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    public static void ExcludeFromScreenCapture(Window window) => SetWindowDisplayAffinity(new WindowInteropHelper(window).Handle, 0x11);

    public static void Record(string directory, string eventCode)
    {
        // Callers use fixed codes only. No names, paths, exceptions, passwords, or CSV content.
        try
        {
            string path = Path.Combine(directory, "events.log");
            if (File.Exists(path) && new FileInfo(path).Length > 65_536) File.Delete(path);
            File.AppendAllText(path, $"{DateTimeOffset.UtcNow:O} {eventCode}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

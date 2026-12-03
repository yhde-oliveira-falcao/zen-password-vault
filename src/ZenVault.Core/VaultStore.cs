using System.Text.Json;

namespace ZenVault.Core;

public sealed class VaultStore : IDisposable
{
    public const int MaximumBytes = 32 * 1024 * 1024;
    public string DirectoryPath { get; }
    public string FilePath => Path.Combine(DirectoryPath, "vault.zpv");
    private readonly FileStream lease;
    public bool Exists => File.Exists(FilePath);

    public VaultStore(string directory)
    {
        DirectoryPath = Path.GetFullPath(directory);
        Directory.CreateDirectory(DirectoryPath);
        // Never allow two app instances to overwrite the same vault.
        lease = new FileStream(Path.Combine(DirectoryPath, "instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    public VaultEnvelope Read()
    {
        using var input = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length > MaximumBytes) throw new InvalidDataException("Vault exceeds the supported size.");
        var e = JsonSerializer.Deserialize<VaultEnvelope>(input) ?? throw new InvalidDataException("Vault is empty.");
        if (e.Format != "ZENTROFUSE-VAULT" || e.Version != 1 || e.Id == Guid.Empty || e.Salt is not { Length: 32 })
            throw new InvalidDataException("Unsupported vault format.");
        return e;
    }

    public void Write(VaultEnvelope envelope)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(envelope);
        if (bytes.Length > MaximumBytes) throw new InvalidDataException("Vault exceeds the supported size.");
        var temporary = Path.Combine(DirectoryPath, "vault.pending");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            { stream.Write(bytes); stream.Flush(true); }
            if (Exists) File.Replace(temporary, FilePath, Path.Combine(DirectoryPath, "vault.previous.zpv"));
            else File.Move(temporary, FilePath);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public void ExportEncrypted(string destination)
    {
        var full = Path.GetFullPath(destination);
        if (string.Equals(full, FilePath, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetDirectoryName(full), DirectoryPath, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a backup location outside the active vault folder.");
        File.Copy(FilePath, full, false);
    }
    public void RestoreEncrypted(string source)
    {
        if (Exists) throw new InvalidOperationException("A vault already exists. Restore is available only before creating a vault.");
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length > MaximumBytes) throw new InvalidDataException("Backup exceeds the supported size.");
        var e = JsonSerializer.Deserialize<VaultEnvelope>(input) ?? throw new InvalidDataException("Backup is empty.");
        if (e.Format != "ZENTROFUSE-VAULT" || e.Version != 1 || e.Id == Guid.Empty || e.Salt is not { Length: 32 } || e.PinKey is null || e.RecoveryKey is null || e.Data is null)
            throw new InvalidDataException("This is not a supported encrypted vault backup.");
        Write(e);
    }
    public void Dispose() => lease.Dispose();
}

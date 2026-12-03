namespace ZenVault.Core;

public sealed record VaultEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTimeOffset Modified { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class VaultSettings
{
    public bool AutoLock { get; set; } = true;
    public int LockMinutes { get; set; } = 3;
    public bool VerifyEachReveal { get; set; } = true;
}

public sealed class VaultData
{
    public string Username { get; set; } = "";
    public string SecurityQuestion { get; set; } = "";
    public string SecurityAnswer { get; set; } = "";
    public VaultSettings Settings { get; set; } = new();
    public List<VaultEntry> Entries { get; set; } = [];
}

// Only ciphertext and public cryptographic parameters reach the filesystem.
public sealed record CipherBox(byte[] Nonce, byte[] Ciphertext, byte[] Tag);
public sealed class VaultEnvelope
{
    public string Format { get; set; } = "ZENTROFUSE-VAULT";
    public int Version { get; set; } = 1;
    public Guid Id { get; set; } = Guid.NewGuid();
    public byte[] Salt { get; set; } = [];
    public CipherBox PinKey { get; set; } = null!;
    public byte[]? HelloSalt { get; set; }
    public CipherBox? HelloKey { get; set; }
    public byte[]? HelloProtectedFactor { get; set; }
    public CipherBox RecoveryKey { get; set; } = null!;
    public CipherBox Data { get; set; } = null!;
}

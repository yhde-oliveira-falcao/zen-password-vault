using System.Security.Cryptography;
using System.Text.Json;

namespace ZenVault.Core;

// Owns decrypted session state. UI never receives or persists an encryption key.
public sealed class VaultService(VaultStore store) : IDisposable
{
    private byte[]? sessionKey;
    private VaultEnvelope? envelope;
    public VaultData? Data { get; private set; }
    public bool IsUnlocked => sessionKey is not null;
    public bool HelloEnabled => (envelope ?? (store.Exists ? store.Read() : null))?.HelloKey is not null;
    private static string Context(VaultEnvelope e, string purpose) => $"ZPV:1:{e.Id:D}:{purpose}";

    public static void ValidateCredentials(string username, string password, string pin)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > 100) throw new ArgumentException("Choose a username of 1–100 characters.");
        if (password.Length < 14 || password.Length > 1024) throw new ArgumentException("Use a master password of at least 14 characters. A long, unique passphrase works well.");
        if (pin.Length is < 4 or > 6 || pin.Any(c => c is < '0' or > '9')) throw new ArgumentException("Use a PIN containing 4–6 digits.");
    }

    public async Task<string> CreateAsync(string username, string password, string pin, string question, string answer)
    {
        if (store.Exists) throw new InvalidOperationException("A vault already exists.");
        ValidateCredentials(username, password, pin);
        var e = new VaultEnvelope { Salt = RandomNumberGenerator.GetBytes(32) };
        var key = RandomNumberGenerator.GetBytes(32);
        string recovery = Cryptography.NewRecoveryKey();
        byte[] credentials = await Cryptography.DeriveAsync(password, pin, e.Salt), recoveryBytes = Cryptography.ParseRecoveryKey(recovery);
        try
        {
            e.PinKey = Cryptography.Encrypt(credentials, key, Context(e, "pin"));
            e.RecoveryKey = Cryptography.Encrypt(recoveryBytes, key, Context(e, "recovery"));
            envelope = e; sessionKey = key;
            Data = new VaultData { Username = username.Trim(), SecurityQuestion = question, SecurityAnswer = answer };
            Save(); return recovery;
        }
        catch { Lock(); CryptographicOperations.ZeroMemory(key); throw; }
        finally { CryptographicOperations.ZeroMemory(credentials); CryptographicOperations.ZeroMemory(recoveryBytes); }
    }

    public async Task UnlockAsync(string username, string password, string factor, bool hello = false)
    {
        if (IsUnlocked) throw new InvalidOperationException("Lock the current session first.");
        var e = store.Read();
        if (hello && (e.HelloKey is null || e.HelloSalt is not { Length: 32 })) throw new InvalidOperationException("Windows Hello is not enabled for this vault.");
        var wrapping = await Cryptography.DeriveAsync(password, factor, hello ? e.HelloSalt! : e.Salt);
        byte[]? key = null;
        try
        {
            key = Cryptography.Decrypt(wrapping, hello ? e.HelloKey! : e.PinKey, Context(e, hello ? "hello" : "pin"));
            var data = ReadData(e, key);
            if (!Cryptography.SameText(username.Trim(), data.Username)) throw new CryptographicException("Authentication failed.");
            envelope = e; Data = data; sessionKey = key; key = null;
        }
        finally { CryptographicOperations.ZeroMemory(wrapping); if (key is not null) CryptographicOperations.ZeroMemory(key); }
    }

    private static VaultData ReadData(VaultEnvelope e, byte[] key)
    {
        var bytes = Cryptography.Decrypt(key, e.Data, Context(e, "data"));
        try
        {
            var data = JsonSerializer.Deserialize<VaultData>(bytes) ?? throw new InvalidDataException("Invalid vault data.");
            if (data.Settings is null || data.Entries is null || data.Settings.LockMinutes is < 1 or > 120 || data.Entries.Count > 20_000)
                throw new InvalidDataException("Invalid vault settings or entry count.");
            return data;
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public async Task VerifyPinAsync(string password, string pin)
    {
        RequireUnlocked();
        var wrapping = await Cryptography.DeriveAsync(password, pin, envelope!.Salt);
        byte[]? candidate = null;
        try
        {
            candidate = Cryptography.Decrypt(wrapping, envelope.PinKey, Context(envelope, "pin"));
            if (!CryptographicOperations.FixedTimeEquals(candidate, sessionKey!)) throw new CryptographicException("Authentication failed.");
        }
        finally { CryptographicOperations.ZeroMemory(wrapping); if (candidate is not null) CryptographicOperations.ZeroMemory(candidate); }
    }

    public async Task ChangeCredentialsAsync(string username, string password, string pin)
    {
        RequireUnlocked(); ValidateCredentials(username, password, pin);
        var salt = RandomNumberGenerator.GetBytes(32);
        var wrapping = await Cryptography.DeriveAsync(password, pin, salt);
        try
        {
            // Mutate only after deriving successfully; rotate salt and revoke Hello enrollment.
            envelope!.PinKey = Cryptography.Encrypt(wrapping, sessionKey!, Context(envelope, "pin"));
            envelope.Salt = salt; DisableHello(); Data!.Username = username.Trim(); Save();
        }
        finally { CryptographicOperations.ZeroMemory(wrapping); }
    }

    public async Task EnableHelloAsync(string password, string pin, string factor, byte[] protectedFactor)
    {
        await VerifyPinAsync(password, pin);
        var salt = RandomNumberGenerator.GetBytes(32);
        var wrapping = await Cryptography.DeriveAsync(password, factor, salt);
        try
        {
            envelope!.HelloKey = Cryptography.Encrypt(wrapping, sessionKey!, Context(envelope, "hello"));
            envelope.HelloSalt = salt; envelope.HelloProtectedFactor = protectedFactor; Save();
        }
        finally { CryptographicOperations.ZeroMemory(wrapping); }
    }
    public byte[] GetHelloProtectedFactor() => store.Read().HelloProtectedFactor ?? throw new InvalidOperationException("Windows Hello is not enrolled.");
    public void DisableHello() { RequireUnlocked(); envelope!.HelloKey = null; envelope.HelloSalt = null; envelope.HelloProtectedFactor = null; }

    public void Recover(string recoveryKey)
    {
        if (IsUnlocked) throw new InvalidOperationException("Lock the current session first.");
        var e = store.Read(); var recovery = Cryptography.ParseRecoveryKey(recoveryKey); byte[]? key = null;
        try
        {
            key = Cryptography.Decrypt(recovery, e.RecoveryKey, Context(e, "recovery"));
            var data = ReadData(e, key);
            envelope = e; Data = data; sessionKey = key; key = null;
        }
        finally { CryptographicOperations.ZeroMemory(recovery); if (key is not null) CryptographicOperations.ZeroMemory(key); }
    }

    public string RotateRecoveryKey()
    {
        RequireUnlocked(); var text = Cryptography.NewRecoveryKey(); var key = Cryptography.ParseRecoveryKey(text);
        try { envelope!.RecoveryKey = Cryptography.Encrypt(key, sessionKey!, Context(envelope, "recovery")); Save(); return text; }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    public void Save()
    {
        RequireUnlocked();
        if (Data!.Entries.Count > 20_000) throw new InvalidDataException("A vault supports at most 20,000 entries.");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(Data);
        try { envelope!.Data = Cryptography.Encrypt(sessionKey!, bytes, Context(envelope, "data")); store.Write(envelope); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
    private void RequireUnlocked() { if (!IsUnlocked) throw new InvalidOperationException("The vault is locked."); }
    public void Lock()
    {
        if (sessionKey is not null) CryptographicOperations.ZeroMemory(sessionKey);
        sessionKey = null;
        if (Data is not null)
        {
            foreach (var entry in Data.Entries) { entry.Password = ""; entry.Username = ""; entry.Name = ""; entry.Url = ""; entry.Notes = ""; }
            Data.Entries.Clear(); Data.SecurityAnswer = "";
        }
        Data = null; envelope = null;
    }
    public void Dispose() => Lock();
}

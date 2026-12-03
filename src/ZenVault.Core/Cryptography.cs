using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Konscious.Security.Cryptography;

namespace ZenVault.Core;

public static class Cryptography
{
    // Fixed parameters: a hostile file cannot request unbounded memory or weaken the KDF.
    public const int MemoryKiB = 65_536;
    public const int Iterations = 3;
    public static async Task<byte[]> DeriveAsync(string password, string factor, byte[] salt)
    {
        if (salt.Length != 32 || password.Length > 1024 || factor.Length > 1024)
            throw new InvalidDataException("Invalid key derivation input.");
        var input = JsonSerializer.SerializeToUtf8Bytes(new[] { password, factor });
        try
        {
            using var argon = new Argon2id(input) { Salt = salt, MemorySize = MemoryKiB, Iterations = Iterations, DegreeOfParallelism = 1 };
            return await argon.GetBytesAsync(32).ConfigureAwait(false);
        }
        finally { CryptographicOperations.ZeroMemory(input); }
    }

    public static CipherBox Encrypt(byte[] key, byte[] plaintext, string context)
    {
        byte[] nonce = RandomNumberGenerator.GetBytes(12), ciphertext = new byte[plaintext.Length], tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, Encoding.UTF8.GetBytes(context));
        return new(nonce, ciphertext, tag);
    }

    public static byte[] Decrypt(byte[] key, CipherBox box, string context)
    {
        if (box is null || box.Nonce is null || box.Tag is null || box.Ciphertext is null || box.Nonce.Length != 12 || box.Tag.Length != 16)
            throw new InvalidDataException("Invalid encrypted vault.");
        byte[] plaintext = new byte[box.Ciphertext.Length];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(box.Nonce, box.Ciphertext, box.Tag, plaintext, Encoding.UTF8.GetBytes(context));
            return plaintext;
        }
        catch { CryptographicOperations.ZeroMemory(plaintext); throw; }
    }

    public static string NewRecoveryKey() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static byte[] ParseRecoveryKey(string value)
    {
        var clean = value.Replace("-", "").Replace(" ", "").Trim();
        if (clean.Length != 64) throw new ArgumentException("Enter the complete 64-character recovery key.");
        try { return Convert.FromHexString(clean); }
        catch (FormatException) { throw new ArgumentException("The recovery key must contain hexadecimal characters."); }
    }
    public static bool SameText(string a, string b) => CryptographicOperations.FixedTimeEquals(
        SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}

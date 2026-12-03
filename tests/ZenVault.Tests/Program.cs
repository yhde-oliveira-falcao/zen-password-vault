using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ZenVault.Core;

var root = Path.Combine(Path.GetTempPath(), "ZenVault-tests-" + Guid.NewGuid());
Directory.CreateDirectory(root);
int passed = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception("FAIL " + name); Console.WriteLine("PASS " + name); passed++; }
async Task Reject(Func<Task> action, string name)
{
    try { await action(); }
    catch (Exception e) when (e is CryptographicException or ArgumentException or InvalidDataException or InvalidOperationException or IOException) { Check(true, name); return; }
    throw new Exception("FAIL accepted: " + name);
}
const string user = "Sample user", password = "long sample passphrase 274!", pin = "842951";
try
{
    using var store = new VaultStore(Path.Combine(root, "vault")); using var vault = new VaultService(store);
    var recovery = await vault.CreateAsync(user, password, pin, "Private question", "secret answer marker");
    Check(recovery.Length == 64 && vault.IsUnlocked, "registration creates 256-bit recovery secret");
    await Reject(async () => { using var second = new VaultStore(store.DirectoryPath); await Task.CompletedTask; }, "second writer refused");
    vault.Data!.Entries.Add(new VaultEntry { Name = "unique site marker", Username = "unique account marker", Url = "https://local.example", Password = "unique credential marker", Notes = "unique note marker" });
    vault.Save();
    string disk = File.ReadAllText(store.FilePath);
    Check(new[] { "unique site marker", "unique account marker", "unique credential marker", "unique note marker", "secret answer marker", user, password, pin }.All(s => !disk.Contains(s, StringComparison.Ordinal)), "all fields and account details encrypted at rest");
    var nonce = store.Read().Data.Nonce; vault.Save(); Check(!nonce.SequenceEqual(store.Read().Data.Nonce), "fresh nonce on every save");
    Check(File.Exists(Path.Combine(store.DirectoryPath, "vault.previous.zpv")) && !File.Exists(Path.Combine(store.DirectoryPath, "vault.pending")), "atomic save keeps encrypted previous version");
    await vault.VerifyPinAsync(password, pin);
    await Reject(() => vault.VerifyPinAsync(password, "000000"), "incorrect reveal PIN refused");
    vault.Lock(); Check(vault.Data is null && !vault.IsUnlocked, "locking clears service state");
    await Reject(() => vault.UnlockAsync(user, password, "000000"), "wrong login PIN refused");
    await Reject(() => vault.UnlockAsync(user, "wrong password value", pin), "wrong master password refused");
    await Reject(() => vault.UnlockAsync("wrong user", password, pin), "wrong username refused");
    await vault.UnlockAsync(user, password, pin); Check(vault.Data!.Entries.Single().Password == "unique credential marker", "restart round-trip preserves exact secrets");
    await vault.ChangeCredentialsAsync("New user", "new long master passphrase 274!", "9518"); vault.Lock();
    await Reject(() => vault.UnlockAsync(user, password, pin), "credential change revokes old credentials");
    await vault.UnlockAsync("New user", "new long master passphrase 274!", "9518");
    Check(vault.Data!.Entries.Count == 1, "credential rotation preserves entries");
    await vault.EnableHelloAsync("new long master passphrase 274!", "9518", "device-protected-random-factor", [1, 2, 3]); vault.Lock();
    await vault.UnlockAsync("New user", "new long master passphrase 274!", "device-protected-random-factor", true);
    Check(vault.IsUnlocked, "Hello cryptographic envelope requires password plus device factor"); vault.Lock();
    await Reject(() => vault.UnlockAsync("New user", "new long master passphrase 274!", "wrong-factor", true), "wrong Hello factor refused");
    vault.Recover(recovery); Check(vault.Data!.Entries.Count == 1, "recovery key unlocks without old password");
    await vault.ChangeCredentialsAsync("Recovered", password, pin); Check(!vault.HelloEnabled, "credential reset revokes Hello enrollment");
    var replacement = vault.RotateRecoveryKey(); vault.Lock();
    await Reject(() => { vault.Recover(recovery); return Task.CompletedTask; }, "recovery key rotation revokes old key on current vault");
    vault.Recover(replacement); vault.Lock();
    var original = File.ReadAllText(store.FilePath); var envelope = store.Read(); envelope.Data.Ciphertext[0] ^= 1; store.Write(envelope);
    await Reject(() => vault.UnlockAsync("Recovered", password, pin), "modified ciphertext refused");
    File.WriteAllText(store.FilePath, original); envelope = store.Read(); envelope.Id = Guid.NewGuid(); store.Write(envelope);
    await Reject(() => vault.UnlockAsync("Recovered", password, pin), "envelopes cannot be transplanted across vault IDs");
    File.WriteAllText(store.FilePath, original); envelope = store.Read(); envelope.Version = 9; store.Write(envelope);
    await Reject(() => vault.UnlockAsync("Recovered", password, pin), "unknown format refused"); File.WriteAllText(store.FilePath, original);
    var backup = Path.Combine(root, "backup.zpv"); store.ExportEncrypted(backup); Check(File.ReadAllText(backup) == original, "backup is exact encrypted vault");
    await Reject(() => { store.ExportEncrypted(backup); return Task.CompletedTask; }, "backup never silently overwrites a file");
    using (var restoredStore = new VaultStore(Path.Combine(root, "restored")))
    using (var restored = new VaultService(restoredStore))
    {
        restoredStore.RestoreEncrypted(backup); await restored.UnlockAsync("Recovered", password, pin);
        Check(restored.Data!.Entries.Single().Password == "unique credential marker", "encrypted backup restores to a separate vault with its credentials");
        await Reject(() => { restoredStore.RestoreEncrypted(backup); return Task.CompletedTask; }, "restore cannot overwrite an existing vault");
    }
    List<VaultEntry> Csv(string csv) => GoogleCsvImporter.Parse(new MemoryStream(Encoding.UTF8.GetBytes(csv)));
    var rows = Csv("\uFEFFname,url,username,password,note\r\n\"Service, one\",https://example.test,user,\"p\"\"a,ss\",\"line 1\r\nline 2\"\r\n");
    Check(rows.Single().Name == "Service, one" && rows[0].Password == "p\"a,ss" && rows[0].Notes == "line 1\r\nline 2", "CSV preserves BOM, quotes, commas and multiline values");
    Check(Csv("name,url,username,password\na,b,c,=cmd.exe\n")[0].Password == "=cmd.exe", "CSV formula remains inert data");
    await Reject(() => { Csv("name,password\na,b\n"); return Task.CompletedTask; }, "missing CSV columns refused");
    await Reject(() => { Csv("name,url,username,password\na,b,c\n"); return Task.CompletedTask; }, "partial CSV row refused");
    await Reject(() => { Csv("name,url,username,password,password\na,b,c,d,e\n"); return Task.CompletedTask; }, "duplicate CSV columns refused");
    await Reject(() => { GoogleCsvImporter.Parse(new MemoryStream(new byte[GoogleCsvImporter.MaximumBytes + 1])); return Task.CompletedTask; }, "oversized CSV refused");
    await Reject(() => { VaultService.ValidateCredentials("u", "short", "1234"); return Task.CompletedTask; }, "short master password refused");
    await Reject(() => { VaultService.ValidateCredentials("u", password, "１２３４"); return Task.CompletedTask; }, "non-ASCII PIN refused");
    var limiter = new AttemptLimiter(store.DirectoryPath); for (int i = 0; i < 5; i++) limiter.Failed();
    Check(new AttemptLimiter(store.DirectoryPath).Remaining > TimeSpan.FromMinutes(4), "five failures persist a five-minute cooldown across restart");
    await Reject(() => { limiter.EnsureAllowed(); return Task.CompletedTask; }, "cooldown enforced"); limiter.Succeeded(); Check(limiter.Remaining == TimeSpan.Zero, "successful verification resets cooldown");
    Console.WriteLine($"{passed} checks passed.");
}
finally
{
    // Only this test's newly created, randomly named directory is removed.
    if (Directory.Exists(root)) Directory.Delete(root, true);
}

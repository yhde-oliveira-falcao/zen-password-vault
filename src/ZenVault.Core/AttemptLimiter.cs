using System.Text.Json;

namespace ZenVault.Core;

// UI brute-force friction; file owners can reset it. Encryption remains the offline defense.
public sealed class AttemptLimiter(string directory)
{
    private sealed record State(int Failures, DateTimeOffset BlockedUntil);
    private readonly string path = Path.Combine(directory, "attempts.json");
    public TimeSpan Remaining
    {
        get
        {
            var left = Load().BlockedUntil - DateTimeOffset.UtcNow;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }
    private State Load()
    {
        try
        {
            if (!File.Exists(path)) return new(0, DateTimeOffset.MinValue);
            if (new FileInfo(path).Length > 4096) return new(0, DateTimeOffset.MinValue);
            return JsonSerializer.Deserialize<State>(File.ReadAllText(path)) ?? new(0, DateTimeOffset.MinValue);
        }
        catch (JsonException) { return new(0, DateTimeOffset.MinValue); }
    }
    public void EnsureAllowed()
    {
        if (Remaining > TimeSpan.Zero) throw new InvalidOperationException($"Try again in {Math.Ceiling(Remaining.TotalSeconds)} seconds. Five failed attempts cause a five-minute delay.");
    }
    public void Failed()
    {
        var old = Load(); int failures = old.BlockedUntil != DateTimeOffset.MinValue && old.BlockedUntil <= DateTimeOffset.UtcNow ? 1 : old.Failures + 1;
        File.WriteAllText(path, JsonSerializer.Serialize(new State(failures, failures >= 5 ? DateTimeOffset.UtcNow.AddMinutes(5) : DateTimeOffset.MinValue)));
    }
    public void Succeeded() { if (File.Exists(path)) File.Delete(path); }
}

using Microsoft.VisualBasic.FileIO;

namespace ZenVault.Core;

public static class GoogleCsvImporter
{
    public const int MaximumBytes = 10 * 1024 * 1024;
    // Parse as data only: no formulas, URLs, subprocesses, or remote resources are executed.
    public static List<VaultEntry> Parse(Stream stream)
    {
        using var bounded = new MemoryStream();
        var buffer = new byte[8192]; int n;
        try
        {
            while ((n = stream.Read(buffer)) > 0)
            {
                if (bounded.Length + n > MaximumBytes) throw new InvalidDataException("CSV must be smaller than 10 MB.");
                bounded.Write(buffer, 0, n);
            }
            bounded.Position = 0;
            using var parser = new TextFieldParser(bounded, System.Text.Encoding.UTF8, true, true) { HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = false };
            parser.SetDelimiters(",");
            var header = parser.ReadFields() ?? throw new InvalidDataException("CSV has no header.");
            var columns = header.Select((s, i) => (Name: s.Trim().TrimStart('\uFEFF').ToLowerInvariant(), Index: i)).ToArray();
            if (columns.GroupBy(c => c.Name).Any(g => g.Count() > 1)) throw new InvalidDataException("CSV contains duplicate column names.");
            var map = columns.ToDictionary(c => c.Name, c => c.Index);
            foreach (var required in new[] { "name", "url", "username", "password" })
                if (!map.ContainsKey(required)) throw new InvalidDataException($"Missing Google CSV column: {required}.");
            List<VaultEntry> result = [];
            while (!parser.EndOfData)
            {
                var fields = parser.ReadFields()!;
                if (fields.Length != header.Length) throw new InvalidDataException("A CSV row has the wrong number of columns. Nothing was imported.");
                if (fields.Any(f => f.Length > 65_536)) throw new InvalidDataException("A CSV field exceeds 64 KB.");
                string Get(string key) => map.TryGetValue(key, out int i) ? fields[i] : "";
                result.Add(new VaultEntry { Name = Get("name"), Url = Get("url"), Username = Get("username"), Password = Get("password"), Notes = Get("note") });
                if (result.Count > 20_000) throw new InvalidDataException("CSV contains more than 20,000 entries.");
            }
            return result;
        }
        catch (MalformedLineException) { throw new InvalidDataException("CSV quoting is invalid. Nothing was imported."); }
        finally { System.Security.Cryptography.CryptographicOperations.ZeroMemory(buffer); System.Security.Cryptography.CryptographicOperations.ZeroMemory(bounded.GetBuffer()); }
    }
}

using System.Text.Json;
using deskOTP.Models;

namespace deskOTP.Services;

public static class BackupEntryParser
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const int MaxEntries = 10_000;

    public static List<OtpEntry> Parse(string json)
    {
        var entries = JsonSerializer.Deserialize<List<OtpEntry>>(json, Options) ?? [];

        if (entries.Count > MaxEntries)
            throw new InvalidOperationException(
                $"Backup contains {entries.Count} entries (max {MaxEntries}). The file may be malicious.");

        return entries
            .Where(e => e.Period > 0 && e.Digits >= 1 && e.Digits <= 10
                        && !string.IsNullOrWhiteSpace(e.Secret))
            .ToList();
    }
}

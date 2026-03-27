namespace deskOTP.Services;

public static class BackupReaderFactory
{
    private static readonly IBackupReader[] Readers =
    [
        new GpgBackupReader(),
        new AesBackupReader(),
        new PlainJsonBackupReader(), // Must be last (catches all .json)
    ];

    public static IBackupReader GetReader(string filePath)
    {
        return Readers.FirstOrDefault(r => r.CanRead(filePath))
            ?? throw new NotSupportedException($"Unsupported file format.");
    }

    public static bool RequiresPassword(string filePath)
    {
        return filePath.EndsWith(".json.aes", StringComparison.OrdinalIgnoreCase);
    }

    public static bool RequiresGpgKey(string filePath)
    {
        return filePath.EndsWith(".json.gpg", StringComparison.OrdinalIgnoreCase);
    }
}

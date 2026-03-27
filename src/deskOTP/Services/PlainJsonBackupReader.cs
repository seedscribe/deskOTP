using deskOTP.Models;

namespace deskOTP.Services;

public sealed class PlainJsonBackupReader : IBackupReader
{
    public bool CanRead(string filePath)
        => filePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
           && !filePath.EndsWith(".json.aes", StringComparison.OrdinalIgnoreCase)
           && !filePath.EndsWith(".json.gpg", StringComparison.OrdinalIgnoreCase);

    private const long MaxFileSize = 50 * 1024 * 1024; // 50 MB

    public List<OtpEntry> Read(string filePath, BackupCredentials credentials)
    {
        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Length > MaxFileSize)
            throw new InvalidOperationException(
                $"File is {fileInfo.Length / (1024 * 1024)} MB — too large for an OTP backup (max 50 MB).");

        string json = File.ReadAllText(filePath);
        return BackupEntryParser.Parse(json);
    }
}

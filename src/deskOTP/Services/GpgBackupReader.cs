using System.Security.Cryptography;
using deskOTP.Models;
using PgpCore;

namespace deskOTP.Services;

public sealed class GpgBackupReader : IBackupReader
{
    public bool CanRead(string filePath)
        => filePath.EndsWith(".json.gpg", StringComparison.OrdinalIgnoreCase);

    private const long MaxFileSize = 50 * 1024 * 1024; // 50 MB

    public List<OtpEntry> Read(string filePath, BackupCredentials credentials)
    {
        var gpg = credentials as GpgCredentials
            ?? throw new ArgumentException("GPG credentials (private key + passphrase) are required.");

        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Length > MaxFileSize)
            throw new InvalidOperationException(
                $"File is {fileInfo.Length / (1024 * 1024)} MB — too large for an OTP backup (max 50 MB).");

        using var pgp = new PGP(new EncryptionKeys(
            new FileInfo(gpg.PrivateKeyPath), gpg.Passphrase));

        using var inputStream = File.OpenRead(filePath);
        using var outputStream = new MemoryStream();
        pgp.Decrypt(inputStream, outputStream);

        byte[] plainBytes = outputStream.ToArray();
        try
        {
            string json = System.Text.Encoding.UTF8.GetString(plainBytes);
            return BackupEntryParser.Parse(json);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }
}

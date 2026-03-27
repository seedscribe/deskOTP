using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using deskOTP.Models;

namespace deskOTP.Services;

public sealed class AesBackupReader : IBackupReader
{
    public bool CanRead(string filePath)
        => filePath.EndsWith(".json.aes", StringComparison.OrdinalIgnoreCase);

    private const long MaxFileSize = 50 * 1024 * 1024; // 50 MB

    public List<OtpEntry> Read(string filePath, BackupCredentials credentials)
    {
        var password = (credentials as PasswordCredentials)?.Password
            ?? throw new ArgumentException("Password is required for encrypted backups.");

        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Length > MaxFileSize)
            throw new InvalidOperationException(
                $"File is {fileInfo.Length / (1024 * 1024)} MB — too large for an OTP backup (max 50 MB).");

        byte[] fileBytes = File.ReadAllBytes(filePath);
        string json;

        try
        {
            json = DecryptNewFormat(fileBytes, password);
        }
        catch (CryptographicException)
        {
            json = DecryptOldFormat(fileBytes, password);
        }

        return BackupEntryParser.Parse(json);
    }

    private const int MinIterations = 10_000;

    private static string DecryptNewFormat(byte[] data, string password)
    {
        // Bytes 0-3:   iterations (big-endian int32)
        // Bytes 4-15:  salt (12 bytes)
        // Bytes 16-27: IV/nonce (12 bytes)
        // Bytes 28..(N-16): ciphertext
        // Last 16 bytes: GCM auth tag

        if (data.Length < 44) // 4 + 12 + 12 + 16 minimum
            throw new CryptographicException("File is too small to be a valid encrypted backup.");

        int iterations = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(0, 4));

        if (iterations < MinIterations)
            throw new CryptographicException(
                $"Backup iteration count ({iterations}) is suspiciously low. " +
                "The file may be malicious or corrupt.");

        byte[] salt = data[4..16];
        byte[] iv = data[16..28];
        byte[] ciphertext = data[28..^16];
        byte[] tag = data[^16..];

        // Try SHA256 first (deskOTP exports), fall back to SHA1 (andOTP compat)
        return TryDecryptWithKdf(password, salt, iterations, iv, ciphertext, tag, HashAlgorithmName.SHA256)
            ?? TryDecryptWithKdf(password, salt, iterations, iv, ciphertext, tag, HashAlgorithmName.SHA1)
            ?? throw new CryptographicException("Decryption failed — wrong password or unsupported format.");
    }

    private static string? TryDecryptWithKdf(string password, byte[] salt, int iterations,
        byte[] iv, byte[] ciphertext, byte[] tag, HashAlgorithmName hashAlgorithm)
    {
        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, hashAlgorithm);
        byte[] key = pbkdf2.GetBytes(32);

        try
        {
            return AesGcmDecrypt(key, iv, ciphertext, tag);
        }
        catch (CryptographicException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static string DecryptOldFormat(byte[] data, string password)
    {
        // Key = SHA256(password)
        // Bytes 0-11: IV
        // Bytes 12..(N-16): ciphertext
        // Last 16 bytes: GCM auth tag

        if (data.Length < 28) // 12 + 16 minimum
            throw new CryptographicException("File is too small to be a valid encrypted backup.");

        byte[] key = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        byte[] iv = data[0..12];
        byte[] ciphertext = data[12..^16];
        byte[] tag = data[^16..];

        try
        {
            return AesGcmDecrypt(key, iv, ciphertext, tag);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static string AesGcmDecrypt(byte[] key, byte[] iv, byte[] ciphertext, byte[] tag)
    {
        byte[] plaintext = new byte[ciphertext.Length];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(iv, ciphertext, tag, plaintext);
            return Encoding.UTF8.GetString(plaintext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }
}

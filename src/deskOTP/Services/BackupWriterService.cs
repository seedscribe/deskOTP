using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using deskOTP.Models;
using PgpCore;

namespace deskOTP.Services;

public static class BackupWriterService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    public static void WritePlainJson(string filePath, List<OtpEntry> entries)
    {
        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(entries, SerializerOptions);
        try
        {
            File.WriteAllBytes(filePath, jsonBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(jsonBytes);
        }
    }

    public static void WriteAesEncrypted(string filePath, List<OtpEntry> entries, string password)
    {
        // andOTP new format:
        // [4B iterations BE][12B salt][12B IV][ciphertext][16B GCM tag]
        // Uses PBKDF2-HMAC-SHA256 for new exports. The reader supports both SHA1 (andOTP compat) and SHA256.
        const int iterations = 200_000;

        byte[] plaintext = JsonSerializer.SerializeToUtf8Bytes(entries, SerializerOptions);
        byte[] salt = RandomNumberGenerator.GetBytes(12);
        byte[] iv = RandomNumberGenerator.GetBytes(12);

        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256);
        byte[] key = pbkdf2.GetBytes(32);

        try
        {
            byte[] ciphertext = new byte[plaintext.Length];
            byte[] tag = new byte[16];

            using var aes = new AesGcm(key, 16);
            aes.Encrypt(iv, plaintext, ciphertext, tag);

            using var fs = File.Create(filePath);
            byte[] iterBytes = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(iterBytes, iterations);
            fs.Write(iterBytes);
            fs.Write(salt);
            fs.Write(iv);
            fs.Write(ciphertext);
            fs.Write(tag);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public static void WriteGpgEncrypted(string filePath, List<OtpEntry> entries, string publicKeyPath)
    {
        byte[] plainBytes = JsonSerializer.SerializeToUtf8Bytes(entries, SerializerOptions);

        try
        {
            using var pgp = new PGP(new EncryptionKeys(new FileInfo(publicKeyPath)));
            using var inputStream = new MemoryStream(plainBytes);
            using var outputStream = File.Create(filePath);
            pgp.Encrypt(inputStream, outputStream);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }
}

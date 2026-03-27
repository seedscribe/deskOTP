using System.Security.Cryptography;
using System.Text.Json;
using deskOTP.Models;

namespace deskOTP.Services;

public static class SecureStorage
{
    private static readonly string StorageDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "deskOTP");

    private static readonly string StoragePath =
        Path.Combine(StorageDir, "data.bin");

    /// <summary>
    /// Encrypts and saves OTP entries using Windows DPAPI (current user scope).
    /// Only the current Windows user can decrypt the data.
    /// </summary>
    public static void Save(List<OtpEntry> entries)
    {
        Directory.CreateDirectory(StorageDir);

        byte[] plainBytes = JsonSerializer.SerializeToUtf8Bytes(entries);
        try
        {
            byte[] encryptedBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
            var tempPath = StoragePath + ".tmp";
            File.WriteAllBytes(tempPath, encryptedBytes);
            File.Move(tempPath, StoragePath, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    /// <summary>
    /// Loads and decrypts stored OTP entries. Returns null if no data exists.
    /// </summary>
    public static List<OtpEntry>? Load()
    {
        if (!File.Exists(StoragePath))
            return null;

        byte[]? plainBytes = null;
        try
        {
            byte[] encryptedBytes = File.ReadAllBytes(StoragePath);
            plainBytes = ProtectedData.Unprotect(encryptedBytes, null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<List<OtpEntry>>(plainBytes) ?? [];
        }
        catch (CryptographicException)
        {
            System.Diagnostics.Debug.WriteLine("SecureStorage: Decryption failed (DPAPI key may have changed).");
            return null;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SecureStorage: Load failed: {ex.GetType().Name}");
            return null;
        }
        finally
        {
            if (plainBytes != null)
                CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    public static void Clear()
    {
        if (File.Exists(StoragePath))
            File.Delete(StoragePath);
    }
}

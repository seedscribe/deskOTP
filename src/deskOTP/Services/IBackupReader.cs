using deskOTP.Models;

namespace deskOTP.Services;

public abstract record BackupCredentials
{
    public static readonly BackupCredentials None = new NoCredentials();
}
public sealed record NoCredentials : BackupCredentials;
public sealed record PasswordCredentials(string Password) : BackupCredentials;
public sealed record GpgCredentials(string PrivateKeyPath, string Passphrase) : BackupCredentials;

public interface IBackupReader
{
    bool CanRead(string filePath);
    List<OtpEntry> Read(string filePath, BackupCredentials credentials);
}

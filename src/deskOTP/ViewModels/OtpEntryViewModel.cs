using System.Security.Cryptography;
using System.Windows.Media.Imaging;
using deskOTP.Models;
using deskOTP.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace deskOTP.ViewModels;

public sealed partial class OtpEntryViewModel : ObservableObject, IDisposable
{
    private readonly OtpEntry _entry;
    private readonly TotpGenerator _generator;
    private readonly byte[] _decodedSecret;

    private long _lastTimeStep;

    [ObservableProperty]
    private string _currentCode = "";

    [ObservableProperty]
    private string _displayName = "";

    [ObservableProperty]
    private BitmapImage? _favicon;

    public bool HasFavicon => Favicon != null;

    public OtpEntry Entry => _entry;
    public string Issuer => _entry.Issuer;
    public string Label => _entry.Label;

    public OtpEntryViewModel(OtpEntry entry, TotpGenerator generator)
    {
        _entry = entry;
        _generator = generator;
        _decodedSecret = TotpGenerator.Base32Decode(entry.Secret);
        DisplayName = string.IsNullOrEmpty(entry.Issuer)
            ? entry.Label
            : string.IsNullOrEmpty(entry.Label)
                ? entry.Issuer
                : $"{entry.Issuer} ({entry.Label})";
        Refresh();
        if (AppSettings.Instance.FetchFavicons)
            _ = LoadFaviconAsync();
    }

    public void Refresh() => Refresh(DateTimeOffset.UtcNow);

    public void Refresh(DateTimeOffset now)
    {
        long timeStep = now.ToUnixTimeSeconds() / _entry.Period;
        if (timeStep != _lastTimeStep)
        {
            _lastTimeStep = timeStep;
            CurrentCode = _generator.GenerateCode(_entry, now, _decodedSecret);
        }
    }

    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(_decodedSecret);
    }

    private async Task LoadFaviconAsync()
    {
        try
        {
            var candidates = new[] { _entry.Issuer, _entry.Thumbnail, ExtractIssuerFromLabel(_entry.Label) };

            foreach (var candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate) ||
                    string.Equals(candidate, "Default", StringComparison.OrdinalIgnoreCase))
                    continue;

                var icon = await FaviconService.FetchAsync(candidate);
                if (icon != null)
                {
                    Favicon = icon;
                    OnPropertyChanged(nameof(HasFavicon));
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Favicon: Load failed for {_entry.Issuer}: {ex.Message}");
        }
    }

    private static string? ExtractIssuerFromLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label)) return null;
        var colon = label.IndexOf(':');
        return colon > 0 ? label[..colon].Trim() : label.Trim();
    }
}

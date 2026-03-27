using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using deskOTP.Models;
using deskOTP.Services;
using deskOTP.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace deskOTP.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly TotpGenerator _totpGenerator = new();
    private readonly ClipboardService _clipboardService = new();
    private readonly Window _ownerWindow;
    private DispatcherTimer? _refreshTimer;
    private DispatcherTimer? _searchDebounce;

    [ObservableProperty]
    private ObservableCollection<OtpEntryViewModel> _entries = [];

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private bool _hasEntries;

    [ObservableProperty]
    private string _statusText = "Right-click tray icon \u2192 Open Backup...";

    [ObservableProperty]
    private int _globalRemainingSeconds;

    [ObservableProperty]
    private int _globalPeriod = 30;

    public ICollectionView? FilteredEntries { get; private set; }

    public MainViewModel(Window ownerWindow)
    {
        _ownerWindow = ownerWindow;
        TryLoadFromStorage();
    }

    private void TryLoadFromStorage()
    {
        var stored = SecureStorage.Load();
        if (stored != null && stored.Count > 0)
            LoadEntries(stored);
    }

    partial void OnSearchTextChanged(string value)
    {
        if (_searchDebounce == null)
        {
            _searchDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _searchDebounce.Tick += (s, e) =>
            {
                _searchDebounce.Stop();
                FilteredEntries?.Refresh();
            };
        }
        _searchDebounce.Stop();
        _searchDebounce.Start();
    }

    public void LoadEntries(List<OtpEntry> otpEntries)
    {
        _refreshTimer?.Stop();

        // Dispose old entries to zero cached secret bytes
        foreach (var entry in Entries)
            entry.Dispose();

        var viewModels = otpEntries
            .Where(e => e.Type.Equals("TOTP", StringComparison.OrdinalIgnoreCase))
            .Select(e => new OtpEntryViewModel(e, _totpGenerator))
            .ToList();

        Entries = new ObservableCollection<OtpEntryViewModel>(viewModels);

        FilteredEntries = CollectionViewSource.GetDefaultView(Entries);
        FilteredEntries.Filter = FilterEntry;
        OnPropertyChanged(nameof(FilteredEntries));
        HasEntries = Entries.Count > 0;
        StatusText = HasEntries
            ? $"{Entries.Count} entries loaded"
            : "No TOTP entries found in backup";

        var now = DateTimeOffset.UtcNow;
        GlobalRemainingSeconds = GlobalPeriod - (int)(now.ToUnixTimeSeconds() % GlobalPeriod);

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _refreshTimer.Tick += (s, e) =>
        {
            var now = DateTimeOffset.UtcNow;
            GlobalRemainingSeconds = GlobalPeriod - (int)(now.ToUnixTimeSeconds() % GlobalPeriod);
            foreach (var vm in Entries)
                vm.Refresh(now);
        };
        _refreshTimer.Start();
    }

    private bool FilterEntry(object obj)
    {
        if (string.IsNullOrWhiteSpace(SearchText)) return true;
        if (obj is not OtpEntryViewModel entry) return false;
        return entry.Issuer.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
            || entry.Label.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
    }

    public void PauseRefresh() => _refreshTimer?.Stop();

    public void ResumeRefresh()
    {
        if (_refreshTimer == null || Entries.Count == 0) return;
        var now = DateTimeOffset.UtcNow;
        GlobalRemainingSeconds = GlobalPeriod - (int)(now.ToUnixTimeSeconds() % GlobalPeriod);
        foreach (var vm in Entries)
            vm.Refresh(now);
        _refreshTimer.Start();
    }

    public event Action? CodeCopied;

    [RelayCommand]
    private void CopyCode(OtpEntryViewModel entry)
    {
        if (_clipboardService.CopyWithAutoClear(entry.CurrentCode))
        {
            StatusText = "Copied! Clears in 15s";
            CodeCopied?.Invoke();
        }
        else
        {
            StatusText = "Failed to copy — clipboard busy";
        }
    }

    public async Task ExportBackupAsync()
    {
        if (Entries.Count == 0) return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Plain JSON|*.json|AES Encrypted|*.json.aes|GPG Encrypted|*.json.gpg",
            Title = "Export Backup",
            FileName = "otp_accounts"
        };

        if (dialog.ShowDialog(_ownerWindow) != true) return;

        string filePath = dialog.FileName;
        var otpEntries = Entries.Select(e => e.Entry).ToList();

        try
        {
            if (filePath.EndsWith(".json.gpg", StringComparison.OrdinalIgnoreCase))
            {
                var keyDialog = new Microsoft.Win32.OpenFileDialog
                {
                    Filter = "PGP Public Key|*.asc;*.gpg;*.pub|All Files|*.*",
                    Title = "Select PGP Public Key"
                };
                if (keyDialog.ShowDialog(_ownerWindow) != true) return;
                await Task.Run(() => BackupWriterService.WriteGpgEncrypted(filePath, otpEntries, keyDialog.FileName));
            }
            else if (filePath.EndsWith(".json.aes", StringComparison.OrdinalIgnoreCase))
            {
                var passwordDialog = new PasswordPromptDialog { Owner = _ownerWindow };
                if (passwordDialog.ShowDialog() != true) return;
                await Task.Run(() => BackupWriterService.WriteAesEncrypted(filePath, otpEntries, passwordDialog.Password));
            }
            else
            {
                await Task.Run(() => BackupWriterService.WritePlainJson(filePath, otpEntries));
            }

            StatusText = "Backup exported successfully";
        }
        catch (Exception ex)
        {
            MessageBox.Show(_ownerWindow,
                $"Failed to export backup ({ex.GetType().Name}).",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public async Task OpenFileAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "andOTP Backups|*.json;*.json.aes;*.json.gpg|All Files|*.*",
            Title = "Open Backup"
        };

        if (dialog.ShowDialog(_ownerWindow) != true) return;

        string filePath = dialog.FileName;

        try
        {
            BackupCredentials credentials;

            if (BackupReaderFactory.RequiresGpgKey(filePath))
            {
                var gpgDialog = new GpgPromptDialog { Owner = _ownerWindow };
                if (gpgDialog.ShowDialog() != true) return;
                credentials = new GpgCredentials(gpgDialog.PrivateKeyPath, gpgDialog.Passphrase);
            }
            else if (BackupReaderFactory.RequiresPassword(filePath))
            {
                var passwordDialog = new PasswordPromptDialog { Owner = _ownerWindow };
                if (passwordDialog.ShowDialog() != true) return;
                credentials = new PasswordCredentials(passwordDialog.Password);
            }
            else
            {
                credentials = BackupCredentials.None;
            }

            var reader = BackupReaderFactory.GetReader(filePath);
            var entries = await Task.Run(() => reader.Read(filePath, credentials));

            LoadEntries(entries);
            await Task.Run(() => SecureStorage.Save(entries));
        }
        catch (Exception ex)
        {
            MessageBox.Show(_ownerWindow,
                $"Failed to read backup ({ex.GetType().Name}).",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void Dispose()
    {
        _refreshTimer?.Stop();
        _searchDebounce?.Stop();
        _clipboardService.Dispose();
        foreach (var entry in Entries)
            entry.Dispose();
    }
}

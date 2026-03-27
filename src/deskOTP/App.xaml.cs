using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using deskOTP.ViewModels;
using deskOTP.Views;
using deskOTP.Services;
using Hardcodet.Wpf.TaskbarNotification;
namespace deskOTP;

public partial class App : Application
{
    private static Mutex? _instanceMutex;
    private TaskbarIcon? _trayIcon;
    private MainViewModel? _viewModel;
    private Window? _hiddenWindow;
    private CodeListPopup? _popup;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceMutex = new Mutex(true, "deskOTP-SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("deskOTP is already running.", "deskOTP", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        ApplyTheme(AppSettings.Instance.Theme);

        DispatcherUnhandledException += (s, ex) =>
        {
            try
            {
                LogError(ex.Exception);
                MessageBox.Show($"An unexpected error occurred ({ex.Exception.GetType().Name}). Check crash.log for details.",
                    "deskOTP - Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { }
            ex.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
        {
            if (ex.ExceptionObject is Exception exception)
                LogError(exception);
        };

        // Hidden window to act as owner for dialogs in a tray-only app
        _hiddenWindow = new Window
        {
            Width = 0,
            Height = 0,
            Left = -10000,
            Top = -10000,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            Opacity = 0,
        };
        _hiddenWindow.Show();

        _viewModel = new MainViewModel(_hiddenWindow);
        _popup = new CodeListPopup { DataContext = _viewModel };

        _trayIcon = new TaskbarIcon
        {
            Icon = CreateTrayIcon(),
            ToolTipText = "deskOTP",
        };

        _trayIcon.TrayLeftMouseUp += (s, ev) => _popup.Toggle();
        _trayIcon.ContextMenu = BuildContextMenu();

        _viewModel.CodeCopied += () =>
        {
            if (AppSettings.Instance.CloseAfterCopy)
                _popup.Hide();
        };
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint handle);

    private static Icon CreateTrayIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        var accent = Color.FromArgb(137, 180, 250); // Catppuccin blue
        var dark = Color.FromArgb(30, 30, 46);

        // Monitor screen (fills most of the space)
        using var screenPath = new GraphicsPath();
        screenPath.AddArc(1, 0, 6, 6, 180, 90);
        screenPath.AddArc(25, 0, 6, 6, 270, 90);
        screenPath.AddArc(25, 20, 6, 6, 0, 90);
        screenPath.AddArc(1, 20, 6, 6, 90, 90);
        screenPath.CloseFigure();

        using var screenFill = new SolidBrush(accent);
        g.FillPath(screenFill, screenPath);
        using var screenBorder = new Pen(Color.FromArgb(100, 30, 30, 46), 1f);
        g.DrawPath(screenBorder, screenPath);

        // Stand
        using var standPen = new Pen(dark, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(standPen, 16, 26, 16, 29);
        g.DrawLine(standPen, 10, 29, 22, 29);

        // Padlock on screen
        float cx = 16, cy = 13;
        using var lockPen = new Pen(dark, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

        // Shackle (U-shape arc at top)
        g.DrawArc(lockPen, cx - 5, cy - 10, 10, 10, 180, 180);

        // Lock body (filled rounded rect)
        using var bodyPath = new GraphicsPath();
        bodyPath.AddArc(cx - 6, cy - 2, 3, 3, 180, 90);
        bodyPath.AddArc(cx + 3, cy - 2, 3, 3, 270, 90);
        bodyPath.AddArc(cx + 3, cy + 5, 3, 3, 0, 90);
        bodyPath.AddArc(cx - 6, cy + 5, 3, 3, 90, 90);
        bodyPath.CloseFigure();

        using var bodyFill = new SolidBrush(dark);
        g.FillPath(bodyFill, bodyPath);

        // Keyhole (light circle + slit)
        using var keyholeBrush = new SolidBrush(accent);
        g.FillEllipse(keyholeBrush, cx - 2, cy, 4, 4);
        g.FillRectangle(keyholeBrush, cx - 1, cy + 3, 2, 3);

        var handle = bitmap.GetHicon();
        var icon = (Icon)Icon.FromHandle(handle).Clone();
        DestroyIcon(handle);
        return icon;
    }

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        var openItem = new MenuItem { Header = "Open Backup..." };
        openItem.Click += (s, e) =>
        {
            _ = OpenBackupAsync();
        };
        menu.Items.Add(openItem);

        var exportItem = new MenuItem { Header = "Export Backup..." };
        exportItem.Click += (s, e) =>
        {
            _ = ExportBackupAsync();
        };
        menu.Items.Add(exportItem);

        menu.Items.Add(new Separator());

        var settingsMenu = new MenuItem { Header = "Settings" };

        var closeAfterCopyItem = new MenuItem
        {
            Header = "Minimize after copy",
            IsCheckable = true,
            IsChecked = AppSettings.Instance.CloseAfterCopy,
        };
        closeAfterCopyItem.Click += (s, e) =>
        {
            AppSettings.Instance.CloseAfterCopy = closeAfterCopyItem.IsChecked;
            AppSettings.Instance.Save();
        };
        settingsMenu.Items.Add(closeAfterCopyItem);

        var fetchFaviconsItem = new MenuItem
        {
            Header = "Fetch favicons (sends issuer names to web)",
            IsCheckable = true,
            IsChecked = AppSettings.Instance.FetchFavicons,
        };
        fetchFaviconsItem.Click += (s, e) =>
        {
            AppSettings.Instance.FetchFavicons = fetchFaviconsItem.IsChecked;
            AppSettings.Instance.Save();
        };
        settingsMenu.Items.Add(fetchFaviconsItem);

        var themeMenu = new MenuItem { Header = "Theme" };
        var currentTheme = AppSettings.Instance.Theme;

        var systemItem = new MenuItem { Header = "Use system setting", IsCheckable = true, IsChecked = currentTheme == ThemeMode.System };
        var darkItem = new MenuItem { Header = "Dark", IsCheckable = true, IsChecked = currentTheme == ThemeMode.Dark };
        var lightItem = new MenuItem { Header = "Light", IsCheckable = true, IsChecked = currentTheme == ThemeMode.Light };

        MenuItem[] themeItems = [systemItem, darkItem, lightItem];
        ThemeMode[] themeModes = [ThemeMode.System, ThemeMode.Dark, ThemeMode.Light];

        for (int i = 0; i < themeItems.Length; i++)
        {
            var mode = themeModes[i];
            var item = themeItems[i];
            item.Click += (s, e) =>
            {
                foreach (var ti in themeItems) ti.IsChecked = ti == item;
                AppSettings.Instance.Theme = mode;
                AppSettings.Instance.Save();
                ApplyTheme(mode);
            };
            themeMenu.Items.Add(item);
        }
        settingsMenu.Items.Add(themeMenu);

        menu.Items.Add(settingsMenu);
        menu.Items.Add(new Separator());

        var exitItem = new MenuItem { Header = "Exit" };
        exitItem.Click += (s, e) =>
        {
            _trayIcon?.Dispose();
            Shutdown();
        };
        menu.Items.Add(exitItem);

        return menu;
    }

    private async Task OpenBackupAsync()
    {
        try
        {
            if (_viewModel != null)
                await _viewModel.OpenFileAsync();
        }
        catch (Exception ex)
        {
            LogError(ex);
            MessageBox.Show($"An unexpected error occurred ({ex.GetType().Name}). Check crash.log for details.",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task ExportBackupAsync()
    {
        try
        {
            if (_viewModel != null)
                await _viewModel.ExportBackupAsync();
        }
        catch (Exception ex)
        {
            LogError(ex);
            MessageBox.Show($"An unexpected error occurred ({ex.GetType().Name}). Check crash.log for details.",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static void LogError(Exception ex)
    {
        try
        {
            var logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "deskOTP");
            Directory.CreateDirectory(logDir);
            var logPath = Path.Combine(logDir, "crash.log");
            // Log type + message + stack trace but not Data dictionary (may contain secrets)
            var sanitized = $"{ex.GetType().FullName}: {ex.Message}\n{ex.StackTrace}";
            if (ex.InnerException != null)
                sanitized += $"\n--- Inner: {ex.InnerException.GetType().FullName}: {ex.InnerException.Message}\n{ex.InnerException.StackTrace}";
            File.AppendAllText(logPath, $"[{DateTime.Now}] {sanitized}\n\n");
        }
        catch { }
    }

    private void ApplyTheme(ThemeMode mode)
    {
        bool dark = mode switch
        {
            ThemeMode.Dark => true,
            ThemeMode.Light => false,
            _ => IsSystemDarkMode()
        };

        var newThemeUri = new Uri(dark
            ? "Resources/DarkTheme.xaml"
            : "Resources/LightTheme.xaml", UriKind.Relative);

        var dicts = Resources.MergedDictionaries;
        for (int i = 0; i < dicts.Count; i++)
        {
            var src = dicts[i].Source?.OriginalString ?? "";
            if (src.Contains("Theme.xaml", StringComparison.OrdinalIgnoreCase))
            {
                dicts[i] = new ResourceDictionary { Source = newThemeUri };
                return;
            }
        }
        dicts.Insert(0, new ResourceDictionary { Source = newThemeUri });
    }

    private static bool IsSystemDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            return value is int i && i == 0;
        }
        catch
        {
            return true;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _viewModel?.Dispose();
        _trayIcon?.Dispose();
        _hiddenWindow?.Close();
        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}

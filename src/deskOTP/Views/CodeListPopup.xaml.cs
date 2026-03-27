using System.Windows;
using deskOTP.ViewModels;

namespace deskOTP.Views;

public partial class CodeListPopup : Window
{
    public CodeListPopup()
    {
        InitializeComponent();
        IsVisibleChanged += (s, e) =>
        {
            if (e.NewValue is false)
                (DataContext as MainViewModel)?.PauseRefresh();
        };
    }

    public void ShowNearTray()
    {
        (DataContext as MainViewModel)?.ResumeRefresh();

        // Position near the taskbar (bottom-right of the screen)
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 8;
        Top = workArea.Bottom - ActualHeight - 8;

        Show();
        Activate();

        // Re-adjust after layout since SizeToContent may change ActualHeight
        Dispatcher.InvokeAsync(() =>
        {
            Left = workArea.Right - ActualWidth - 8;
            Top = workArea.Bottom - ActualHeight - 8;
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    public void Toggle()
    {
        if (IsVisible)
            Hide();
        else
            ShowNearTray();
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        Hide();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Don't close, just hide - the app lifecycle is managed by the tray icon
        e.Cancel = true;
        Hide();
    }
}

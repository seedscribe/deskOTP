using System.Runtime.InteropServices;

namespace deskOTP.Services;

public sealed partial class ClipboardService : IDisposable
{
    private CancellationTokenSource? _clearCts;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenClipboard(nint hWndNewOwner);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseClipboard();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EmptyClipboard();

    [LibraryImport("user32.dll")]
    private static partial nint SetClipboardData(uint uFormat, nint hMem);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalAlloc(uint uFlags, nuint dwBytes);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalLock(nint hMem);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(nint hMem);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalFree(nint hMem);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormatW(string lpszFormat);

    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;
    private const uint GMEM_ZEROINIT = 0x0040;

    private static readonly uint CF_EXCLUDE_HISTORY =
        RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing");

    public bool CopyWithAutoClear(string text, int clearAfterSeconds = 15)
    {
        _clearCts?.Cancel();
        _clearCts?.Dispose();
        if (!SetClipboardText(text))
            return false;

        _clearCts = new CancellationTokenSource();
        var token = _clearCts.Token;

        Task.Delay(TimeSpan.FromSeconds(clearAfterSeconds), token)
            .ContinueWith(_ =>
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    try
                    {
                        if (Clipboard.GetText() == text)
                            Clipboard.Clear();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Clipboard: Clear failed: {ex.GetType().Name}");
                    }
                });
            }, TaskContinuationOptions.NotOnCanceled);
        return true;
    }

    private static bool SetClipboardText(string text)
    {
        // Retry with Win32 API - more reliable than WPF Clipboard.SetText
        for (int i = 0; i < 10; i++)
        {
            if (OpenClipboard(0))
            {
                try
                {
                    EmptyClipboard();
                    var chars = text.ToCharArray();
                    var byteCount = (nuint)((chars.Length + 1) * 2); // UTF-16 + null terminator
                    var hGlobal = GlobalAlloc(GMEM_MOVEABLE | GMEM_ZEROINIT, byteCount);
                    if (hGlobal != 0)
                    {
                        var ptr = GlobalLock(hGlobal);
                        Marshal.Copy(chars, 0, ptr, chars.Length);
                        GlobalUnlock(hGlobal);

                        var result = SetClipboardData(CF_UNICODETEXT, hGlobal);
                        if (result == 0)
                            GlobalFree(hGlobal);
                    }

                    // Exclude from Windows clipboard history (Win+V)
                    ExcludeFromClipboardHistory();
                    return true;
                }
                finally
                {
                    CloseClipboard();
                }
            }
            Thread.Sleep(5);
        }
        return false;
    }

    public void Dispose()
    {
        _clearCts?.Cancel();
        _clearCts?.Dispose();
    }

    private static void ExcludeFromClipboardHistory()
    {
        if (CF_EXCLUDE_HISTORY == 0) return;

        var hMem = GlobalAlloc(GMEM_MOVEABLE | GMEM_ZEROINIT, 1);
        if (hMem == 0) return;

        var ptr = GlobalLock(hMem);
        Marshal.WriteByte(ptr, 0);
        GlobalUnlock(hMem);

        if (SetClipboardData(CF_EXCLUDE_HISTORY, hMem) == 0)
            GlobalFree(hMem);
    }
}

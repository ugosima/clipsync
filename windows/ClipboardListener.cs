using System.Runtime.InteropServices;

namespace ClipSyncTray;

/// <summary>
/// A hidden native window whose sole purpose is to receive WM_CLIPBOARDUPDATE
/// messages. This is the standard, reliable way to detect clipboard changes
/// on Windows - no polling needed, the OS notifies us the instant the
/// clipboard changes, regardless of which app set it.
/// </summary>
public class ClipboardListener : Form
{
    public event Action<string>? ClipboardTextChanged;

    private const int WM_CLIPBOARDUPDATE = 0x031D;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    private string? _lastSeenText;

    public ClipboardListener()
    {
        // Never shown - this window exists only to receive the message.
        ShowInTaskbar = false;
        WindowState = FormWindowState.Minimized;
        FormBorderStyle = FormBorderStyle.None;
        Opacity = 0;
        Size = new Size(0, 0);

        // Force the native window handle to be created right now. Forms
        // normally create their handle lazily (typically triggered by
        // Show()), but this form is deliberately never shown - so without
        // this, Invoke()/BeginInvoke() throw InvalidOperationException the
        // first time something tries to marshal a call onto this control
        // before anything else has implicitly created the handle yet.
        // Accessing .Handle is the standard WinForms idiom to force this.
        _ = Handle;

        AddClipboardFormatListener(Handle);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        try { RemoveClipboardFormatListener(Handle); } catch { /* ignore */ }
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_CLIPBOARDUPDATE)
        {
            HandleClipboardUpdate();
        }
        base.WndProc(ref m);
    }

    private void HandleClipboardUpdate()
    {
        // The clipboard can still be transiently locked by the app that just
        // wrote to it when WM_CLIPBOARDUPDATE arrives - this is a documented
        // Windows race (the message is posted right as the clipboard closes,
        // but closing isn't always instant from this process's point of
        // view). Retry briefly instead of giving up after one failed read.
        TryReadClipboardWithRetry(attemptsRemaining: 5);
    }

    private void TryReadClipboardWithRetry(int attemptsRemaining)
    {
        try
        {
            if (!Clipboard.ContainsText())
            {
                return;
            }

            string text = Clipboard.GetText();
            ProcessClipboardText(text);
        }
        catch (COMException)
        {
            if (attemptsRemaining > 1)
            {
                var timer = new System.Windows.Forms.Timer { Interval = 75 };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    timer.Dispose();
                    TryReadClipboardWithRetry(attemptsRemaining - 1);
                };
                timer.Start();
            }
            // If we've exhausted retries, silently give up on this particular
            // clipboard event - the next genuine clipboard change will fire
            // its own WM_CLIPBOARDUPDATE and get a fresh set of attempts.
        }
    }

    private void ProcessClipboardText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (text == _lastSeenText) return; // dedupe repeated fires
        _lastSeenText = text;

        if (EchoGuard.IsEcho(text))
        {
            return; // this is our own echo from a remote write, don't re-broadcast
        }

        ClipboardTextChanged?.Invoke(text);
    }

    /// <summary>Call this when writing remote content into the clipboard, to suppress the echo.</summary>
    public void SetClipboardFromRemote(string content)
    {
        EchoGuard.MarkIncoming(content);
        _lastSeenText = content;
        try
        {
            Clipboard.SetText(content);
        }
        catch (COMException)
        {
            // Retry once after a short delay - clipboard can be briefly locked.
            Task.Delay(150).ContinueWith(_ =>
            {
                try { Clipboard.SetText(content); } catch { /* give up silently */ }
            });
        }
    }
}

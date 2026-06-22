namespace ClipSyncTray;

/// <summary>
/// Prevents infinite ping-pong loops, same logic as the Android side's
/// ClipboardEchoGuard. When we receive clipboard content from the phone and
/// write it into the Windows clipboard ourselves, that write fires
/// WM_CLIPBOARDUPDATE just like a real user copy would. Without this guard,
/// our own listener would immediately pick that up and re-send it to the
/// phone, which would set its clipboard again, forever.
/// </summary>
public static class EchoGuard
{
    private static string? _lastRemoteContent;
    private static DateTime _lastRemoteSetAt = DateTime.MinValue;
    private static readonly TimeSpan EchoWindow = TimeSpan.FromSeconds(2);
    private static readonly object Lock = new();

    /// <summary>Call right before we programmatically set the clipboard from a remote message.</summary>
    public static void MarkIncoming(string content)
    {
        lock (Lock)
        {
            _lastRemoteContent = content;
            _lastRemoteSetAt = DateTime.UtcNow;
        }
    }

    /// <summary>
    /// Call when we observe a clipboard change locally. Returns true if this
    /// change should be SUPPRESSED (i.e. it's our own echo from a remote write).
    /// </summary>
    public static bool IsEcho(string content)
    {
        lock (Lock)
        {
            if (_lastRemoteContent == null) return false;
            bool withinWindow = DateTime.UtcNow - _lastRemoteSetAt < EchoWindow;
            return withinWindow && _lastRemoteContent == content;
        }
    }
}

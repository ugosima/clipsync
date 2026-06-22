namespace ClipSyncTray;

/// <summary>
/// Minimal thread-safe append-only file logger. Used purely as a debugging
/// aid. Writes next to the running .exe rather than %APPDATA%, since that
/// avoids any ambiguity about which path actually gets used, and surfaces
/// write failures loudly (once) instead of silently swallowing them - a
/// silently-failing logger is worse than no logger when debugging.
/// </summary>
public static class FileLogger
{
    private static readonly object Lock = new();
    private static bool _hasShownFailureDialog;

    private static readonly string LogPath = Path.Combine(
        AppContext.BaseDirectory,
        "clipsync-debug.log"
    );

    public static void Log(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss.fff}] (thread {Environment.CurrentManagedThreadId}) {message}";
        lock (Lock)
        {
            try
            {
                File.AppendAllText(LogPath, line + Environment.NewLine);
            }
            catch (Exception ex)
            {
                if (!_hasShownFailureDialog)
                {
                    _hasShownFailureDialog = true;
                    try
                    {
                        MessageBox.Show(
                            $"Logging failed.\n\nPath: {LogPath}\n\nError: {ex.GetType().Name}: {ex.Message}",
                            "ClipSync Debug Logger Error",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning
                        );
                    }
                    catch
                    {
                        // if even showing the dialog fails, there's nothing more we can do
                    }
                }
            }
        }
    }

    /// <summary>Exposed so the tray menu can show the person exactly where to look.</summary>
    public static string GetLogPath() => LogPath;
}

using Microsoft.Win32;

namespace ClipSyncTray;

/// <summary>
/// Manages whether ClipSync launches automatically when the current user
/// logs into Windows, via the standard per-user Run registry key. This is
/// the same mechanism most lightweight tray apps use - no admin rights
/// needed, no installer required, and it's trivially toggleable.
/// </summary>
public static class StartupManager
{
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ClipSyncTray";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(ValueName) != null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Enables or disables launch-on-login. When enabling, always rewrites
    /// the path to the *current* location of this running exe - if the
    /// folder was ever moved and the toggle is flipped off then on again,
    /// this self-heals a stale path instead of silently failing forever.
    /// Returns false if the registry write failed for any reason.
    /// </summary>
    public static bool SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);

            if (enabled)
            {
                string exePath = Application.ExecutablePath;
                key.SetValue(ValueName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Couldn't update startup setting.\n\n{ex.GetType().Name}: {ex.Message}",
                "ClipSync",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
            return false;
        }
    }
}

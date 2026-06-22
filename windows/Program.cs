namespace ClipSyncTray;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Single-instance guard: don't let the user accidentally launch two
        // copies fighting over the same TCP connection and clipboard.
        bool createdNew;
        using var mutex = new Mutex(true, "ClipSyncTray_SingleInstance", out createdNew);
        if (!createdNew)
        {
            MessageBox.Show("ClipSync is already running (check your system tray).",
                "ClipSync", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApplicationContext());
    }
}

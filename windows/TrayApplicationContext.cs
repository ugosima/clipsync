namespace ClipSyncTray;

/// <summary>
/// The application's core. Owns the tray icon, the hidden clipboard listener
/// window, and the TCP client - and wires them together:
///   local clipboard change -> send to phone
///   message received from phone -> write to local clipboard
/// </summary>
public class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly ClipboardListener _clipboardListener;
    private ClipSyncClient _client;
    private AppSettings _settings;

    private readonly ToolStripMenuItem _statusMenuItem;
    private readonly ToolStripMenuItem _reconnectMenuItem;

    public TrayApplicationContext()
    {
        _settings = AppSettings.Load();

        _clipboardListener = new ClipboardListener();
        _clipboardListener.ClipboardTextChanged += OnLocalClipboardChanged;

        _client = CreateClient();

        _statusMenuItem = new ToolStripMenuItem("Status: Disconnected") { Enabled = false };
        _reconnectMenuItem = new ToolStripMenuItem("Reconnect now", null, (_, _) => Reconnect());
        var settingsMenuItem = new ToolStripMenuItem("Settings...", null, (_, _) => OpenSettings());
        var openLogMenuItem = new ToolStripMenuItem("Open log file", null, (_, _) => OpenLogFile());
        var startupMenuItem = new ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = StartupManager.IsEnabled()
        };
        startupMenuItem.Click += (_, _) =>
        {
            bool succeeded = StartupManager.SetEnabled(startupMenuItem.Checked);
            if (!succeeded)
            {
                startupMenuItem.Checked = !startupMenuItem.Checked; // revert, the write didn't actually happen
            }
        };
        var exitMenuItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitApplication());

        var menu = new ContextMenuStrip();
        menu.Items.Add(_statusMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_reconnectMenuItem);
        menu.Items.Add(settingsMenuItem);
        menu.Items.Add(startupMenuItem);
        menu.Items.Add(openLogMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitMenuItem);

        _trayIcon = new NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath),
            Text = "ClipSync - Disconnected",
            Visible = true,
            ContextMenuStrip = menu
        };
        _trayIcon.DoubleClick += (_, _) => OpenSettings();

        _client.Start();
    }

    private ClipSyncClient CreateClient()
    {
        var client = new ClipSyncClient(_settings.PhoneIp, _settings.Port);
        client.Connected += OnConnected;
        client.Disconnected += OnDisconnected;
        client.MessageReceived += OnRemoteMessageReceived;
        client.StatusMessage += OnStatusMessage;
        return client;
    }

    private void OnLocalClipboardChanged(string text)
    {
        FileLogger.Log($"OnLocalClipboardChanged: \"{text}\"");
        bool sent = _client.Send(ClipMessage.Clip(text));
        FileLogger.Log($"_client.Send returned {sent}");
    }

    private void OnRemoteMessageReceived(ClipMessage message)
    {
        FileLogger.Log($"OnRemoteMessageReceived: \"{message.Content}\"");
        // Must run on the UI thread since it touches the Clipboard API via the hidden form.
        _clipboardListener.Invoke(() => _clipboardListener.SetClipboardFromRemote(message.Content));
        FileLogger.Log("OnRemoteMessageReceived: Invoke returned");
    }

    private void OnConnected()
    {
        FileLogger.Log("OnConnected fired");
        RunOnUiThread(() =>
        {
            _trayIcon.Text = "ClipSync - Connected";
            _statusMenuItem.Text = $"Status: Connected to {_settings.PhoneIp}";
            ShowBalloon("ClipSync", "Connected to phone", ToolTipIcon.Info);
        });
    }

    private void OnDisconnected()
    {
        FileLogger.Log("OnDisconnected fired");
        RunOnUiThread(() =>
        {
            _trayIcon.Text = "ClipSync - Disconnected";
            _statusMenuItem.Text = "Status: Disconnected";
        });
    }

    private void OnStatusMessage(string status)
    {
        RunOnUiThread(() =>
        {
            if (!_client.IsConnected)
            {
                _statusMenuItem.Text = $"Status: {status}";
            }
        });
    }

    private void OpenLogFile()
    {
        string path = FileLogger.GetLogPath();
        if (File.Exists(path))
        {
            System.Diagnostics.Process.Start("notepad.exe", path);
        }
        else
        {
            MessageBox.Show(
                $"No log file yet. Expected location:\n\n{path}\n\nThis file is created the first time something is logged.",
                "ClipSync",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_settings);
        if (form.ShowDialog() == DialogResult.OK)
        {
            _settings.PhoneIp = form.ResultIp;
            _settings.Port = form.ResultPort;
            _settings.Save();
            Reconnect();
        }
    }

    private void Reconnect()
    {
        _client.Stop();
        _client.Connected -= OnConnected;
        _client.Disconnected -= OnDisconnected;
        _client.MessageReceived -= OnRemoteMessageReceived;
        _client.StatusMessage -= OnStatusMessage;
        _client.Dispose();

        _client = CreateClient();
        _client.Start();
        ShowBalloon("ClipSync", $"Reconnecting to {_settings.PhoneIp}:{_settings.Port}...", ToolTipIcon.Info);
    }

    private void ShowBalloon(string title, string text, ToolTipIcon icon)
    {
        _trayIcon.BalloonTipTitle = title;
        _trayIcon.BalloonTipText = text;
        _trayIcon.BalloonTipIcon = icon;
        _trayIcon.ShowBalloonTip(2000);
    }

    private void RunOnUiThread(Action action)
    {
        if (_clipboardListener.InvokeRequired)
        {
            _clipboardListener.Invoke(action);
        }
        else
        {
            action();
        }
    }

    private void ExitApplication()
    {
        _client.Stop();
        _client.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _clipboardListener.Close();
        Application.Exit();
    }
}

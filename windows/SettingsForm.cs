namespace ClipSyncTray;

public class SettingsForm : Form
{
    private readonly TextBox _ipTextBox;
    private readonly TextBox _portTextBox;
    public string ResultIp { get; private set; } = "";
    public int ResultPort { get; private set; }

    public SettingsForm(AppSettings current)
    {
        Text = "ClipSync Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(320, 160);

        var ipLabel = new Label
        {
            Text = "Phone IP address:",
            Location = new Point(16, 16),
            AutoSize = true
        };
        _ipTextBox = new TextBox
        {
            Text = current.PhoneIp,
            Location = new Point(16, 38),
            Width = 288
        };

        var portLabel = new Label
        {
            Text = "Port:",
            Location = new Point(16, 70),
            AutoSize = true
        };
        _portTextBox = new TextBox
        {
            Text = current.Port.ToString(),
            Location = new Point(16, 92),
            Width = 100
        };

        var okButton = new Button
        {
            Text = "Save",
            DialogResult = DialogResult.OK,
            Location = new Point(120, 124),
            Width = 90
        };
        okButton.Click += OkButton_Click;

        var cancelButton = new Button
        {
            Text = "Cancel",
            DialogResult = DialogResult.Cancel,
            Location = new Point(214, 124),
            Width = 90
        };

        Controls.AddRange(new Control[]
        {
            ipLabel, _ipTextBox, portLabel, _portTextBox, okButton, cancelButton
        });

        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    private void OkButton_Click(object? sender, EventArgs e)
    {
        string ip = _ipTextBox.Text.Trim();
        if (string.IsNullOrEmpty(ip))
        {
            MessageBox.Show("Please enter the phone's IP address.", "ClipSync",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        if (!int.TryParse(_portTextBox.Text.Trim(), out int port) || port <= 0 || port > 65535)
        {
            MessageBox.Show("Please enter a valid port number (1-65535).", "ClipSync",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        ResultIp = ip;
        ResultPort = port;
    }
}

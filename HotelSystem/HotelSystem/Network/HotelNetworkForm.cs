using System.Drawing;

namespace HotelSystem.Network;

internal sealed class HotelNetworkForm : Form
{
    private readonly TextBox _hostBox = new() { Text = "127.0.0.1", Width = 180 };
    private readonly TextBox _portBox = new() { Text = "5000", Width = 90 };
    private readonly Button _connectButton = new() { Text = "Connect", AutoSize = true };
    private readonly Button _disconnectButton = new() { Text = "Disconnect", AutoSize = true, Enabled = false };
    private readonly Label _statusLabel = new() { Text = "Ready", AutoSize = true, Padding = new Padding(10, 8, 0, 0) };
    private readonly TextBox _messageBox = new() { Dock = DockStyle.Fill };
    private readonly Button _sendButton = new() { Text = "Send to hotel server", AutoSize = true };
    private readonly RichTextBox _messagesBox = new() { Dock = DockStyle.Fill, ReadOnly = true };
    private readonly HotelNetworkClient _client = HotelNetworkClient.CreateClient();
    private bool _closingAfterDisconnect;

    public HotelNetworkForm(int clientNumber)
    {
        Text = $"Hotel Network Client #{clientNumber}";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(720, 480);
        Size = new Size(900, 600);
        Font = new Font("Segoe UI", 10F);

        BuildLayout();
        _connectButton.Click += Connect_Click;
        _disconnectButton.Click += Disconnect_Click;
        _sendButton.Click += Send_Click;
        _client.MessageReceived += Client_MessageReceived;
        _client.StatusChanged += Client_StatusChanged;
        FormClosing += HotelNetworkForm_FormClosing;
        UpdateConnectionControls(_client.IsConnected);
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(12)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        var connectionRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        connectionRow.Controls.Add(new Label { Text = "Server IP:", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
        connectionRow.Controls.Add(_hostBox);
        connectionRow.Controls.Add(new Label { Text = "Port:", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
        connectionRow.Controls.Add(_portBox);
        connectionRow.Controls.Add(_connectButton);
        connectionRow.Controls.Add(_disconnectButton);
        connectionRow.Controls.Add(_statusLabel);

        var sendRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        sendRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sendRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        sendRow.Controls.Add(_messageBox, 0, 0);
        sendRow.Controls.Add(_sendButton, 1, 0);

        root.Controls.Add(connectionRow, 0, 0);
        root.Controls.Add(_messagesBox, 0, 1);
        root.Controls.Add(sendRow, 0, 2);
        root.Controls.Add(new Label
        {
            Text = "Reservation confirmations are sent to connected hotel clients after the database transaction succeeds.",
            AutoSize = true
        }, 0, 3);
        Controls.Add(root);
    }

    private async void Connect_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_hostBox.Text))
        {
            MessageBox.Show("Enter the server IP address or host name.", "Missing server address", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_client.IsConnected)
        {
            MessageBox.Show("This client is already connected. Disconnect first.", "Hotel Network", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (!int.TryParse(_portBox.Text, out int port) || port is < 1 or > 65535)
        {
            MessageBox.Show("Enter a TCP port between 1 and 65535.", "Invalid port", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _connectButton.Enabled = false;
        _statusLabel.Text = "Connecting...";
        try
        {
            await _client.ConnectAsync(_hostBox.Text.Trim(), port);
            AppendMessage($"Connected to {_hostBox.Text.Trim()}:{port}.");
            UpdateConnectionControls(true);
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Failed";
            _connectButton.Enabled = true;
            AppendMessage($"Connection failed: {ex.Message}");
            MessageBox.Show($"Could not connect to the hotel server: {ex.Message}", "Hotel Network", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void Disconnect_Click(object? sender, EventArgs e) => await DisconnectAsync();

    private async Task DisconnectAsync()
    {
        _disconnectButton.Enabled = false;
        await _client.DisconnectAsync();
        UpdateConnectionControls(false);
    }

    private async void Send_Click(object? sender, EventArgs e)
    {
        string message = _messageBox.Text.Trim();
        if (message.Length == 0)
        {
            MessageBox.Show("Type a message before sending.", "Empty message", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!_client.IsConnected)
        {
            MessageBox.Show("Connect to the hotel server before sending a message.", "Not connected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            bool sent = await _client.TrySendAsync(HotelNetworkMessage.Create("client_message", message));
            if (sent)
            {
                AppendMessage($"[sent] {message}");
                _messageBox.Clear();
            }
            else
            {
                _statusLabel.Text = "Not connected";
                UpdateConnectionControls(false);
            }
        }
        catch (Exception ex)
        {
            AppendMessage($"Could not send message: {ex.Message}");
            _statusLabel.Text = "Send failed";
        }
    }

    private void Client_MessageReceived(string message) => AppendMessage(message);

    private void Client_StatusChanged(string status) => OnUiThread(() =>
    {
        _statusLabel.Text = status;
        UpdateConnectionControls(_client.IsConnected);
    });

    private async void HotelNetworkForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_closingAfterDisconnect)
            return;

        e.Cancel = true;
        _client.MessageReceived -= Client_MessageReceived;
        _client.StatusChanged -= Client_StatusChanged;
        await DisconnectAsync();
        _closingAfterDisconnect = true;
        Close();
    }

    private void UpdateConnectionControls(bool connected)
    {
        _hostBox.Enabled = !connected;
        _portBox.Enabled = !connected;
        _connectButton.Enabled = !connected;
        _disconnectButton.Enabled = connected;
        _sendButton.Enabled = connected;
    }

    private void AppendMessage(string message) => OnUiThread(() =>
    {
        _messagesBox.AppendText($"{DateTime.Now:HH:mm:ss} {message}{Environment.NewLine}");
        _messagesBox.SelectionStart = _messagesBox.TextLength;
        _messagesBox.ScrollToCaret();
    });

    private void OnUiThread(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        if (InvokeRequired)
        {
            try { BeginInvoke(action); }
            catch (InvalidOperationException ex) { System.Diagnostics.Debug.WriteLine($"Form closed before UI update: {ex.Message}"); }
        }
        else
        {
            action();
        }
    }
}

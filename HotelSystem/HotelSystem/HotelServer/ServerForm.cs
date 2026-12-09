using System.Net;

namespace HotelServer;

internal sealed class ServerForm : Form
{
    private readonly HotelTcpServer _server = new();
    private readonly TextBox _portBox = new() { Text = "5000", Width = 90 };
    private readonly Button _startButton = new() { Text = "Start Server", AutoSize = true };
    private readonly Button _stopButton = new() { Text = "Stop Server", AutoSize = true, Enabled = false };
    private readonly Label _statusLabel = new() { Text = "Ready", AutoSize = true, Padding = new Padding(10, 8, 0, 0) };
    private readonly ListBox _clientsList = new() { Dock = DockStyle.Fill };
    private readonly RichTextBox _logBox = new() { Dock = DockStyle.Fill, ReadOnly = true };
    private readonly TextBox _broadcastBox = new() { Dock = DockStyle.Fill };
    private readonly Button _broadcastButton = new() { Text = "Broadcast to clients", AutoSize = true, Enabled = false };
    private bool _closingAfterStop;

    public ServerForm()
    {
        Text = "Hotel TCP Server";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(800, 520);
        Size = new Size(980, 650);
        Font = new Font("Segoe UI", 10F);

        BuildLayout();
        _startButton.Click += StartServer_Click;
        _stopButton.Click += StopServer_Click;
        _broadcastButton.Click += Broadcast_Click;
        FormClosing += ServerForm_FormClosing;
        _server.LogMessage += AddLog;
        _server.ClientsChanged += UpdateClientList;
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

        var top = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
        top.Controls.Add(new Label { Text = "TCP port:", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
        top.Controls.Add(_portBox);
        top.Controls.Add(_startButton);
        top.Controls.Add(_stopButton);
        top.Controls.Add(_statusLabel);

        var split = new SplitContainer
        {
            Size = new Size(800, 500),
            Dock = DockStyle.Fill,
            FixedPanel = FixedPanel.Panel1,
            SplitterDistance = 280
        };
        split.Panel1.Controls.Add(_clientsList);
        split.Panel1.Controls.Add(new Label { Text = "Connected clients", Dock = DockStyle.Top, Height = 30, TextAlign = ContentAlignment.MiddleLeft, Font = new Font(Font, FontStyle.Bold) });
        split.Panel2.Controls.Add(_logBox);
        split.Panel2.Controls.Add(new Label { Text = "Server activity", Dock = DockStyle.Top, Height = 30, TextAlign = ContentAlignment.MiddleLeft, Font = new Font(Font, FontStyle.Bold) });

        var broadcastRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        broadcastRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        broadcastRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        broadcastRow.Controls.Add(_broadcastBox, 0, 0);
        broadcastRow.Controls.Add(_broadcastButton, 1, 0);

        root.Controls.Add(top, 0, 0);
        root.Controls.Add(split, 0, 1);
        root.Controls.Add(broadcastRow, 0, 2);
        root.Controls.Add(new Label { Text = "Messages use newline-delimited JSON over TCP. Default client endpoint: 127.0.0.1:5000.", AutoSize = true }, 0, 3);
        Controls.Add(root);
    }

    private async void StartServer_Click(object? sender, EventArgs e)
    {
        if (_server.IsRunning)
        {
            MessageBox.Show("The server is already running.", "Hotel Server", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (!int.TryParse(_portBox.Text, out int port) || port is < 1 or > 65535)
        {
            MessageBox.Show("Enter a TCP port between 1 and 65535.", "Invalid port", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _startButton.Enabled = false;
        try
        {
            await _server.StartAsync(IPAddress.Any, port);
            _statusLabel.Text = $"Listening on port {port}";
            _stopButton.Enabled = true;
            _broadcastButton.Enabled = true;
            _portBox.Enabled = false;
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Failed to start";
            _startButton.Enabled = true;
            MessageBox.Show($"The server could not start: {ex.Message}", "Hotel Server", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void StopServer_Click(object? sender, EventArgs e) => await StopServerAsync();

    private async Task StopServerAsync()
    {
        _stopButton.Enabled = false;
        try
        {
            await _server.StopAsync();
            _statusLabel.Text = "Stopped";
        }
        catch (Exception ex)
        {
            AddLog($"Stop error: {ex.Message}");
            _statusLabel.Text = "Stopped with an error";
        }
        finally
        {
            _startButton.Enabled = true;
            _portBox.Enabled = true;
            _broadcastButton.Enabled = false;
        }
    }

    private async void Broadcast_Click(object? sender, EventArgs e)
    {
        string content = _broadcastBox.Text.Trim();
        if (content.Length == 0)
        {
            MessageBox.Show("Type a message to broadcast.", "Empty message", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            await _server.BroadcastAsync(HotelNetworkMessage.Create("server_notice", content));
            _broadcastBox.Clear();
        }
        catch (Exception ex)
        {
            AddLog($"Broadcast failed: {ex.Message}");
            MessageBox.Show($"Could not send the message: {ex.Message}", "Hotel Server", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void ServerForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_closingAfterStop || !_server.IsRunning)
            return;

        e.Cancel = true;
        _closingAfterStop = true;
        await StopServerAsync();
        Close();
    }

    private void AddLog(string message) => OnUiThread(() =>
    {
        _logBox.AppendText(message + Environment.NewLine);
        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.ScrollToCaret();
    });

    private void UpdateClientList(IReadOnlyList<string> clients) => OnUiThread(() =>
    {
        _clientsList.BeginUpdate();
        _clientsList.Items.Clear();
        foreach (string client in clients)
            _clientsList.Items.Add(client);
        _clientsList.EndUpdate();
        _statusLabel.Text = _server.IsRunning ? $"Listening — {clients.Count} client(s)" : "Stopped";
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

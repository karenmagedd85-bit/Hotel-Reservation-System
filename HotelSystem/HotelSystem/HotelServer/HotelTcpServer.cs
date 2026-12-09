using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace HotelServer;

internal sealed class HotelTcpServer : IAsyncDisposable
{
    private readonly object _clientsLock = new();
    private readonly Dictionary<Guid, ClientConnection> _clients = new();
    private readonly List<Task> _handlerTasks = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _serverCancellation;
    private Task? _acceptTask;

    public bool IsRunning => _listener is not null;
    public event Action<string>? LogMessage;
    public event Action<IReadOnlyList<string>>? ClientsChanged;

    public Task StartAsync(IPAddress address, int port)
    {
        if (IsRunning)
            throw new InvalidOperationException("The server is already running.");

        var listener = new TcpListener(address, port);
        listener.Start();
        var cancellation = new CancellationTokenSource();
        _listener = listener;
        _serverCancellation = cancellation;
        _acceptTask = AcceptClientsAsync(listener, cancellation.Token);
        RaiseLog($"Listening on {address}:{port}.");
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        TcpListener? listener = _listener;
        CancellationTokenSource? cancellation = _serverCancellation;
        Task? acceptTask = _acceptTask;

        if (listener is null)
            return;

        _listener = null;
        _serverCancellation = null;
        _acceptTask = null;
        cancellation?.Cancel();
        listener.Stop();

        ClientConnection[] clients = GetClientSnapshot();
        foreach (ClientConnection client in clients)
            client.CloseSocket();

        if (acceptTask is not null)
        {
            try { await acceptTask; }
            catch (OperationCanceledException) { RaiseLog("Accept loop cancelled."); }
            catch (SocketException ex) { RaiseLog($"Listener closed: {ex.Message}"); }
        }

        clients = GetClientSnapshot();
        foreach (ClientConnection client in clients)
            client.CloseSocket();

        Task[] handlers;
        lock (_clientsLock)
            handlers = _handlerTasks.ToArray();

        try { await Task.WhenAll(handlers); }
        catch (Exception ex) { RaiseLog($"A client handler stopped with an error: {ex.Message}"); }

        foreach (ClientConnection client in GetClientSnapshot())
            client.Dispose();

        lock (_clientsLock)
        {
            _clients.Clear();
            _handlerTasks.Clear();
        }

        cancellation?.Dispose();
        PublishClientList();
        RaiseLog("Server stopped. It can be started again.");
    }

    public async Task BroadcastAsync(HotelNetworkMessage message)
    {
        if (!IsRunning)
            throw new InvalidOperationException("Start the server before broadcasting a message.");

        ClientConnection[] clients = GetClientSnapshot();
        await Task.WhenAll(clients.Select(client => SendToClientAsync(client, message)));
        RaiseLog($"Sent '{message.Type}' to {clients.Length} client(s).");
    }

    private async Task AcceptClientsAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient tcpClient = await listener.AcceptTcpClientAsync(cancellationToken);
                tcpClient.NoDelay = true;
                var connection = new ClientConnection(Guid.NewGuid(), tcpClient);

                lock (_clientsLock)
                {
                    _clients.Add(connection.Id, connection);
                    _handlerTasks.RemoveAll(task => task.IsCompleted);
                    Task handler = HandleClientAsync(connection, cancellationToken);
                    connection.HandlerTask = handler;
                    _handlerTasks.Add(handler);
                }

                RaiseLog($"{connection.DisplayName} connected from {connection.RemoteEndpoint}.");
                PublishClientList();
                await SendToClientAsync(connection,
                    HotelNetworkMessage.Create("server_notice", "Connected to the Hotel Server. Reservation updates and reception messages will appear here."));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (SocketException) when (cancellationToken.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            RaiseLog($"Server listener failed: {ex.Message}");
        }
    }

    private async Task HandleClientAsync(ClientConnection connection, CancellationToken serverToken)
    {
        try
        {
            while (!serverToken.IsCancellationRequested)
            {
                string? line = await connection.Reader.ReadLineAsync(serverToken);
                if (line is null)
                    break;

                HotelNetworkMessage? message;
                try
                {
                    message = JsonSerializer.Deserialize<HotelNetworkMessage>(line);
                }
                catch (JsonException ex)
                {
                    await SendToClientAsync(connection,
                        HotelNetworkMessage.Create("error", $"Invalid message format: {ex.Message}"));
                    continue;
                }

                if (message is null)
                    continue;

                RaiseLog($"{connection.DisplayName} sent '{message.Type}': {message.Content}");
                switch (message.Type)
                {
                    case "reservation_update":
                        await BroadcastAsync(HotelNetworkMessage.Create(
                            "reservation_update", $"{connection.DisplayName}: {message.Content}"));
                        break;
                    case "client_message":
                        await BroadcastAsync(HotelNetworkMessage.Create(
                            "server_reply", $"Reception message from {connection.DisplayName}: {message.Content}"));
                        break;
                    case "ping":
                        await SendToClientAsync(connection,
                            HotelNetworkMessage.Create("server_reply", "Hotel Server is connected."));
                        break;
                    default:
                        await SendToClientAsync(connection,
                            HotelNetworkMessage.Create("error", $"Unsupported message type '{message.Type}'."));
                        break;
                }
            }
        }
        catch (OperationCanceledException) when (serverToken.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            if (!serverToken.IsCancellationRequested)
                RaiseLog($"{connection.DisplayName} disconnected unexpectedly: {ex.Message}");
        }
        catch (Exception ex)
        {
            RaiseLog($"Error handling {connection.DisplayName}: {ex.Message}");
        }
        finally
        {
            RemoveClient(connection);
        }
    }

    private async Task SendToClientAsync(ClientConnection client, HotelNetworkMessage message)
    {
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message) + "\n");
            await client.SendLock.WaitAsync();
            try
            {
                await client.Stream.WriteAsync(bytes);
                await client.Stream.FlushAsync();
            }
            finally
            {
                client.SendLock.Release();
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            RaiseLog($"Could not send to {client.DisplayName}: {ex.Message}");
            RemoveClient(client);
        }
    }

    private void RemoveClient(ClientConnection connection)
    {
        bool removed;
        lock (_clientsLock)
            removed = _clients.Remove(connection.Id);

        if (!removed)
            return;

        connection.CloseSocket();
        connection.Dispose();
        RaiseLog($"{connection.DisplayName} disconnected.");
        PublishClientList();
    }

    private ClientConnection[] GetClientSnapshot()
    {
        lock (_clientsLock)
            return _clients.Values.ToArray();
    }

    private void PublishClientList()
    {
        string[] clients = GetClientSnapshot().Select(client =>
            $"{client.DisplayName} — {client.RemoteEndpoint}").ToArray();

        foreach (Action<IReadOnlyList<string>> handler in ClientsChanged?.GetInvocationList() ?? Array.Empty<Delegate>())
        {
            try { handler(clients); }
            catch (Exception ex) { Debug.WriteLine($"Client list UI update failed: {ex.Message}"); }
        }
    }

    private void RaiseLog(string message)
    {
        foreach (Action<string> handler in LogMessage?.GetInvocationList() ?? Array.Empty<Delegate>())
        {
            try { handler($"{DateTime.Now:HH:mm:ss} {message}"); }
            catch (Exception ex) { Debug.WriteLine($"Server log UI update failed: {ex.Message}"); }
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    private sealed class ClientConnection : IDisposable
    {
        private int _disposed;

        public ClientConnection(Guid id, TcpClient client)
        {
            Id = id;
            TcpClient = client;
            Stream = client.GetStream();
            Reader = new NetworkLineReader(Stream);
            RemoteEndpoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown endpoint";
        }

        public Guid Id { get; }
        public TcpClient TcpClient { get; }
        public NetworkStream Stream { get; }
        public NetworkLineReader Reader { get; }
        public SemaphoreSlim SendLock { get; } = new(1, 1);
        public string RemoteEndpoint { get; }
        public string DisplayName => $"Client {Id.ToString("N")[..8]}";
        public Task? HandlerTask { get; set; }

        public void CloseSocket()
        {
            try { TcpClient.Close(); }
            catch (ObjectDisposedException) { Debug.WriteLine($"{DisplayName} socket was already closed."); }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            TcpClient.Dispose();
            SendLock.Dispose();
        }
    }
}

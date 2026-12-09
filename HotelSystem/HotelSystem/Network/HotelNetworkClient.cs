using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace HotelSystem.Network;

internal sealed class HotelNetworkClient : IAsyncDisposable
{
    private static readonly object ActiveClientsLock = new();
    private static readonly HashSet<HotelNetworkClient> ActiveClients = new();
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private TcpClient? _client;
    private NetworkStream? _stream;
    private NetworkLineReader? _reader;
    private CancellationTokenSource? _readCancellation;
    private Task? _readTask;

    private HotelNetworkClient() { }

    public static HotelNetworkClient CreateClient() => new();
    public bool IsConnected => _stream is not null && _client is not null;

    public event Action<string>? MessageReceived;
    public event Action<string>? StatusChanged;

    public async Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken);
        try
        {
            if (IsConnected)
                throw new InvalidOperationException("The hotel client is already connected.");

            var client = new TcpClient();
            try
            {
                await client.ConnectAsync(host, port, cancellationToken);
                _client = client;
                _stream = client.GetStream();
                _reader = new NetworkLineReader(_stream);
                _readCancellation = new CancellationTokenSource();
                AddActiveClient(this);
                _readTask = ReadMessagesAsync(client, _reader, _readCancellation.Token);
                RaiseStatus($"Connected to {host}:{port}.");
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task<bool> TrySendAsync(HotelNetworkMessage message, CancellationToken cancellationToken = default)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            NetworkStream? stream = _stream;
            if (stream is null)
                return false;

            byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message) + "\n");
            await stream.WriteAsync(bytes, cancellationToken);
            await stream.FlushAsync(cancellationToken);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            RaiseStatus($"Connection lost: {ex.Message}");
            await DisconnectAsync();
            return false;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public static async Task<bool> TrySendThroughAnyConnectedClientAsync(
        HotelNetworkMessage message,
        CancellationToken cancellationToken = default)
    {
        HotelNetworkClient[] clients;
        lock (ActiveClientsLock)
            clients = ActiveClients.ToArray();

        foreach (HotelNetworkClient client in clients)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await client.TrySendAsync(message, cancellationToken))
                return true;
        }

        return false;
    }

    public async Task DisconnectAsync()
    {
        Task? readTask;
        CancellationTokenSource? readCancellation;
        TcpClient? client;

        await _lifecycleLock.WaitAsync();
        try
        {
            readTask = _readTask;
            readCancellation = _readCancellation;
            client = _client;

            _readTask = null;
            _readCancellation = null;
            _reader = null;
            _stream = null;
            _client = null;
            RemoveActiveClient(this);

            readCancellation?.Cancel();
            client?.Close();
        }
        finally
        {
            _lifecycleLock.Release();
        }

        if (readTask is not null)
        {
            try { await readTask; }
            catch (OperationCanceledException) { Debug.WriteLine("Receive loop cancelled."); }
            catch (IOException ex) { Debug.WriteLine($"Receive loop closed: {ex.Message}"); }
            catch (ObjectDisposedException) { Debug.WriteLine("Receive loop stream was already closed."); }
        }

        readCancellation?.Dispose();
        client?.Dispose();
        if (client is not null)
            RaiseStatus("Disconnected.");
    }

    private async Task ReadMessagesAsync(TcpClient client, NetworkLineReader reader, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(cancellationToken);
                if (line is null)
                    break;

                try
                {
                    HotelNetworkMessage? message = JsonSerializer.Deserialize<HotelNetworkMessage>(line);
                    if (message is not null)
                        RaiseMessage($"[{message.Type}] {message.Content}");
                }
                catch (JsonException ex)
                {
                    RaiseMessage($"Received an invalid server message: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            RaiseStatus($"Disconnected unexpectedly: {ex.Message}");
        }
        finally
        {
            await ClearIfCurrentAsync(client);
        }
    }

    private async Task ClearIfCurrentAsync(TcpClient client)
    {
        bool cleared = false;
        await _lifecycleLock.WaitAsync();
        try
        {
            if (ReferenceEquals(_client, client))
            {
                _client = null;
                _stream = null;
                _reader = null;
                _readTask = null;
                _readCancellation?.Dispose();
                _readCancellation = null;
                client.Dispose();
                RemoveActiveClient(this);
                cleared = true;
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }

        if (cleared)
            RaiseStatus("Disconnected.");
    }

    private void RaiseMessage(string message)
    {
        foreach (Action<string> handler in MessageReceived?.GetInvocationList() ?? Array.Empty<Delegate>())
        {
            try { handler(message); }
            catch (Exception ex) { Debug.WriteLine($"Message UI update failed: {ex.Message}"); }
        }
    }

    private static void AddActiveClient(HotelNetworkClient client)
    {
        lock (ActiveClientsLock)
            ActiveClients.Add(client);
    }

    private static void RemoveActiveClient(HotelNetworkClient client)
    {
        lock (ActiveClientsLock)
            ActiveClients.Remove(client);
    }

    private void RaiseStatus(string status)
    {
        foreach (Action<string> handler in StatusChanged?.GetInvocationList() ?? Array.Empty<Delegate>())
        {
            try { handler(status); }
            catch (Exception ex) { Debug.WriteLine($"Status UI update failed: {ex.Message}"); }
        }
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync();
}

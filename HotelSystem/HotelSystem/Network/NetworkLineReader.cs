using System.Net.Sockets;
using System.Text;

namespace HotelSystem.Network;

/// <summary>
/// Reads newline-delimited messages directly from a NetworkStream.
/// Bytes are read with NetworkStream.ReadAsync into a byte array buffer and
/// each complete line is decoded with Encoding.UTF8.GetString (message framing).
/// </summary>
internal sealed class NetworkLineReader
{
    private readonly NetworkStream _stream;
    private readonly byte[] _buffer = new byte[1024];
    private readonly List<byte> _currentLine = new();
    private int _offset;
    private int _count;

    public NetworkLineReader(NetworkStream stream) => _stream = stream;

    /// <summary>Returns the next message, or null when the remote side closed the connection.</summary>
    public async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            while (_offset < _count)
            {
                byte value = _buffer[_offset++];
                if (value == (byte)'\n')
                {
                    string line = Encoding.UTF8.GetString(_currentLine.ToArray()).TrimEnd('\r');
                    _currentLine.Clear();
                    return line;
                }

                _currentLine.Add(value);
            }

            _offset = 0;
            _count = await _stream.ReadAsync(_buffer, 0, _buffer.Length, cancellationToken);
            if (_count == 0)
                return null; // 0 bytes = the remote side disconnected.
        }
    }
}

using System.Net.WebSockets;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace ChessGame;

internal sealed class OnlineChessClient : IAsyncDisposable
{
    private const string RoomAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly Uri _baseAddress;
    private readonly string _roomCode;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly object _socketLock = new();
    private ClientWebSocket? _socket;
    private string? _token;
    private Task? _connectionTask;
    private bool _stopping;

    public event Action<string>? MessageReceived;
    public event Action<bool, string?>? ConnectionChanged;

    public OnlineChessClient(string serverAddress, string roomCode, string? token)
    {
        _baseAddress = ParseServerAddress(serverAddress);
        _roomCode = roomCode;
        _token = token;
    }

    public static string GenerateRoomCode()
        => new(Enumerable.Range(0, 6).Select(_ => RoomAlphabet[RandomNumberGenerator.GetInt32(RoomAlphabet.Length)]).ToArray());

    public static bool IsValidRoomCode(string value)
        => value.Length == 6 && value.All(RoomAlphabet.Contains);

    public static bool IsValidServerAddress(string value)
    {
        try
        {
            _ = ParseServerAddress(value);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public void Start()
    {
        if (_connectionTask is not null)
            return;
        _connectionTask = Task.Run(() => ConnectionLoopAsync(_lifetime.Token));
    }

    public void SetToken(string token) => _token = token;

    public async Task SendMoveAsync(ChessMove move, CancellationToken cancellationToken = default)
    {
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ClientWebSocket? socket;
            lock (_socketLock) socket = _socket;
            if (socket?.State != WebSocketState.Open)
                throw new InvalidOperationException("The online connection is not open.");

            string promotion = move.Promotion switch
            {
                PieceType.Queen => ",\"promotion\":\"q\"",
                PieceType.Rook => ",\"promotion\":\"r\"",
                PieceType.Bishop => ",\"promotion\":\"b\"",
                PieceType.Knight => ",\"promotion\":\"n\"",
                _ => ""
            };
            string json = $"{{\"type\":\"move\",\"from\":\"{move.From}\",\"to\":\"{move.To}\"{promotion}}}";
            byte[] payload = Encoding.UTF8.GetBytes(json);
            await socket.SendAsync(payload.AsMemory(), WebSocketMessageType.Text, true, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_stopping)
            return;
        _stopping = true;
        _lifetime.Cancel();
        ClientWebSocket? socket;
        lock (_socketLock) socket = _socket;
        socket?.Abort();
        if (_connectionTask is not null)
        {
            try { await _connectionTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        _lifetime.Dispose();
        _sendLock.Dispose();
    }

    private async Task ConnectionLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            using ClientWebSocket socket = new();
            socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
            lock (_socketLock) _socket = socket;
            try
            {
                await socket.ConnectAsync(BuildRoomUri(), cancellationToken).ConfigureAwait(false);
                ConnectionChanged?.Invoke(true, null);
                await ReceiveLoopAsync(socket, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception) when (exception is WebSocketException or HttpRequestException or InvalidOperationException)
            {
                ConnectionChanged?.Invoke(false, exception.Message);
            }
            finally
            {
                lock (_socketLock)
                {
                    if (ReferenceEquals(_socket, socket))
                        _socket = null;
                }
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                ConnectionChanged?.Invoke(false, null);
                try { await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
        }
        ConnectionChanged?.Invoke(false, null);
    }

    private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[4096];
        while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            using MemoryStream message = new();
            ValueWebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                    return;
                message.Write(buffer, 0, result.Count);
                if (message.Length > 16_384)
                    throw new WebSocketException("The room server sent an oversized message.");
            }
            while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Text)
                MessageReceived?.Invoke(Encoding.UTF8.GetString(message.ToArray()));
        }
    }

    private Uri BuildRoomUri()
    {
        UriBuilder builder = new(_baseAddress)
        {
            Path = "/ws",
            Query = $"room={Uri.EscapeDataString(_roomCode)}" +
                    (string.IsNullOrWhiteSpace(_token) ? "" : $"&token={Uri.EscapeDataString(_token)}"),
            Fragment = ""
        };
        return builder.Uri;
    }

    private static Uri ParseServerAddress(string value)
    {
        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out Uri? address))
            throw new ArgumentException("Enter a valid server address.", nameof(value));
        string scheme = address.Scheme.ToLowerInvariant();
        if (scheme is not ("http" or "https" or "ws" or "wss") || string.IsNullOrWhiteSpace(address.Host))
            throw new ArgumentException("Use an http, https, ws, or wss server address.", nameof(value));
        string socketScheme = scheme switch { "http" => "ws", "https" => "wss", _ => scheme };
        UriBuilder builder = new(address) { Scheme = socketScheme, Port = address.IsDefaultPort ? -1 : address.Port };
        return builder.Uri;
    }
}

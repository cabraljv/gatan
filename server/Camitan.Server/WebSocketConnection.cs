using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;

namespace Camitan.Server;

/// <summary>Moves text frames between one WebSocket and the game loop, and cuts off clients that flood or stall it.</summary>
public sealed class WebSocketConnection(WebSocket socket) : IClientConnection
{
    private const int MaxMessageBytes = 8 * 1024;
    private const int MaxWaitingMessages = 256;
    private const double MessagesPerSecond = 15;
    private const double MessageBurst = 40;

    private readonly Channel<string> _outgoing = Channel.CreateBounded<string>(
        new BoundedChannelOptions(MaxWaitingMessages) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

    public void Send(string message)
    {
        // A full channel means the client stopped reading; it can reconnect and resynchronize.
        if (!_outgoing.Writer.TryWrite(message)) Close();
    }

    public void Close() => _outgoing.Writer.TryComplete();

    public async Task RunAsync(GameLoop loop, CancellationToken cancellation)
    {
        loop.Post(server => server.Connected(this));
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var sending = SendAsync(ended.Token);
        try
        {
            await Task.WhenAny(ReceiveAsync(loop, ended.Token), sending);
        }
        finally
        {
            loop.Post(server => server.Disconnected(this));
            Close();
            // Give the last frames (an error code) and the close handshake a moment, then drop the socket.
            ended.CancelAfter(TimeSpan.FromSeconds(2));
            await sending;
            socket.Abort();
        }
    }

    private async Task SendAsync(CancellationToken cancellation)
    {
        try
        {
            await foreach (var message in _outgoing.Reader.ReadAllAsync(cancellation))
                await socket.SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, true, cancellation);
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, cancellation);
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            // The connection is gone; RunAsync reports it.
        }
    }

    private async Task ReceiveAsync(GameLoop loop, CancellationToken cancellation)
    {
        var buffer = new byte[MaxMessageBytes];
        var length = 0;
        var allowance = MessageBurst;
        var last = Environment.TickCount64;
        try
        {
            while (true)
            {
                var result = await socket.ReceiveAsync(buffer.AsMemory(length), cancellation);
                if (result.MessageType != WebSocketMessageType.Text) return;
                length += result.Count;
                if (!result.EndOfMessage)
                {
                    if (length == buffer.Length) return;
                    continue;
                }
                var now = Environment.TickCount64;
                allowance = Math.Min(MessageBurst, allowance + (now - last) / 1000d * MessagesPerSecond) - 1;
                last = now;
                if (allowance < 0) return;
                var text = Encoding.UTF8.GetString(buffer, 0, length);
                length = 0;
                loop.Post(server => server.Received(this, text));
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // Lost connections are routine; RunAsync reports them.
        }
    }
}

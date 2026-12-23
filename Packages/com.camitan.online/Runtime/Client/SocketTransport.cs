#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Camitan.Online
{
    /// <summary>.NET WebSocket for desktop players, the editor, and tests.</summary>
    internal sealed class SocketTransport : IOnlineTransport
    {
        private readonly ClientWebSocket _socket = new ClientWebSocket();
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();
        private readonly ConcurrentQueue<string> _received = new ConcurrentQueue<string>();
        private readonly BlockingCollection<string> _outgoing = new BlockingCollection<string>();
        private int _state = (int)TransportState.Connecting;

        public SocketTransport(Uri server) => Task.Run(() => RunAsync(server));

        public TransportState State => (TransportState)Volatile.Read(ref _state);

        public void Send(string message)
        {
            if (State == TransportState.Open) _outgoing.Add(message);
        }

        public bool TryReceive(out string message)
        {
            if (_received.TryDequeue(out var received))
            {
                message = received;
                return true;
            }
            message = string.Empty;
            return false;
        }

        public void Dispose()
        {
            Volatile.Write(ref _state, (int)TransportState.Closed);
            _closing.Cancel();
        }

        private async Task RunAsync(Uri server)
        {
            try
            {
                await _socket.ConnectAsync(server, _closing.Token).ConfigureAwait(false);
                Interlocked.CompareExchange(ref _state, (int)TransportState.Open, (int)TransportState.Connecting);
                var sending = Task.Run(SendAsync);
                await ReceiveAsync().ConfigureAwait(false);
                _closing.Cancel();
                await sending.ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is WebSocketException || exception is OperationCanceledException || exception is IOException)
            {
                // A lost connection is an expected outcome; the client sees the closed state and reconnects.
            }
            finally
            {
                Volatile.Write(ref _state, (int)TransportState.Closed);
                _socket.Dispose();
            }
        }

        private async Task SendAsync()
        {
            try
            {
                foreach (var message in _outgoing.GetConsumingEnumerable(_closing.Token))
                    await _socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)), WebSocketMessageType.Text, true, _closing.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is WebSocketException || exception is OperationCanceledException || exception is ObjectDisposedException)
            {
                // The receiving side reports the closed connection.
            }
        }

        private async Task ReceiveAsync()
        {
            var buffer = new byte[16 * 1024];
            using var frame = new MemoryStream();
            while (true)
            {
                var result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), _closing.Token).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close) return;
                frame.Write(buffer, 0, result.Count);
                if (!result.EndOfMessage) continue;
                _received.Enqueue(Encoding.UTF8.GetString(frame.GetBuffer(), 0, (int)frame.Length));
                frame.SetLength(0);
            }
        }
    }
}
#endif

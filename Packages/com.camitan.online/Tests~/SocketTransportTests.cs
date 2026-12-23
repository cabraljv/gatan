using System;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Camitan.Online.Tests
{
    public sealed class SocketTransportTests
    {
        [Test]
        public async Task FramesTravelBothWaysAndAClosedServerIsNoticed()
        {
            var port = FreePort();
            using var listener = new HttpListener();
            listener.Prefixes.Add($"http://localhost:{port}/");
            listener.Start();
            var server = Task.Run(async () =>
            {
                var context = await listener.GetContextAsync();
                var socket = (await context.AcceptWebSocketAsync(null!)).WebSocket;
                var buffer = new byte[64];
                var received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                var answer = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(buffer, 0, received.Count) + new string('é', 20000));
                await socket.SendAsync(new ArraySegment<byte>(answer), WebSocketMessageType.Text, true, CancellationToken.None);
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
            });

            using var transport = OnlineTransport.Open(new Uri($"ws://localhost:{port}/"));
            transport.Send("dropped before the connection opens");
            await Until(() => transport.State == TransportState.Open);
            Assert.That(transport.TryReceive(out _), Is.False);
            transport.Send("miau");
            await Until(() => transport.State == TransportState.Closed);
            await server;
            Assert.That(transport.TryReceive(out var message), Is.True);
            Assert.That(message, Is.EqualTo("miau" + new string('é', 20000)));
        }

        [Test]
        public async Task AnUnreachableServerEndsAsClosed()
        {
            using var transport = OnlineTransport.Open(new Uri($"ws://127.0.0.1:{FreePort()}/"));
            await Until(() => transport.State == TransportState.Closed);
        }

        private static async Task Until(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(15);
            while (!condition())
            {
                Assert.That(DateTime.UtcNow, Is.LessThan(deadline), "Timed out.");
                await Task.Delay(10);
            }
        }

        private static int FreePort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }
    }
}

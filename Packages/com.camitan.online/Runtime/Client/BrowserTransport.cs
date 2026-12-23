#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace Camitan.Online
{
    /// <summary>The browser's own WebSocket (Plugins/GatanSocket.jslib); .NET sockets do not exist in WebAssembly players.</summary>
    internal sealed class BrowserTransport : IOnlineTransport
    {
        private int _id;

        public BrowserTransport(Uri server) => _id = GatanSocketOpen(server.AbsoluteUri);

        public TransportState State => _id == 0 ? TransportState.Closed : (TransportState)GatanSocketState(_id);

        public void Send(string message)
        {
            if (State == TransportState.Open) GatanSocketSend(_id, message);
        }

        public bool TryReceive(out string message)
        {
            message = string.Empty;
            if (_id == 0 || GatanSocketPending(_id) == 0) return false;
            // The marshaller copies the returned string and frees it.
            message = GatanSocketReceive(_id);
            return true;
        }

        public void Dispose()
        {
            if (_id == 0) return;
            GatanSocketClose(_id);
            _id = 0;
        }

        [DllImport("__Internal")] private static extern int GatanSocketOpen(string url);
        [DllImport("__Internal")] private static extern int GatanSocketState(int id);
        [DllImport("__Internal")] private static extern void GatanSocketSend(int id, string message);
        [DllImport("__Internal")] private static extern int GatanSocketPending(int id);
        [DllImport("__Internal")] private static extern string GatanSocketReceive(int id);
        [DllImport("__Internal")] private static extern void GatanSocketClose(int id);
    }
}
#endif

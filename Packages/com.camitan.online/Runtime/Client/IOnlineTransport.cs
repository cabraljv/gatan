using System;

namespace Camitan.Online
{
    public enum TransportState
    {
        Connecting,
        Open,
        Closed
    }

    /// <summary>
    /// One connection carrying text frames. It is polled from the game loop and never calls back, because a browser player
    /// has no threads. A closed transport stays closed; reconnecting creates a new one.
    /// </summary>
    public interface IOnlineTransport : IDisposable
    {
        TransportState State { get; }
        void Send(string message);
        /// <summary>Takes the next received frame; frames received before the connection closed remain readable.</summary>
        bool TryReceive(out string message);
    }

    public static class OnlineTransport
    {
        /// <summary>Opens the WebSocket implementation of the running platform.</summary>
        public static IOnlineTransport Open(Uri server)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new BrowserTransport(server);
#else
            return new SocketTransport(server);
#endif
        }
    }
}

namespace Camitan.Server;

/// <summary>The sending half of one player's connection. Neither call blocks.</summary>
public interface IClientConnection
{
    void Send(string message);

    /// <summary>Closes the connection once everything already sent has left.</summary>
    void Close();
}

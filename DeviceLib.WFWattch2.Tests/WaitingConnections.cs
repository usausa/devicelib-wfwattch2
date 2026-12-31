namespace DeviceLib.WFWattch2;

using System.Net;
using System.Net.Sockets;

internal sealed class WaitingConnections : IDisposable
{
    private readonly List<Socket> sockets = [];

    public WaitingConnections(IPEndPoint endPoint)
    {
        for (var i = 0; i < 8; i++)
        {
            var socket = new Socket(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
            sockets.Add(socket);
            try
            {
                socket.Connect(endPoint);
            }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.WouldBlock or SocketError.InProgress)
            {
            }
        }
    }

    public void Dispose()
    {
        foreach (var socket in sockets)
        {
            socket.Dispose();
        }
    }
}

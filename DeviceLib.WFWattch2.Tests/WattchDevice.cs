namespace DeviceLib.WFWattch2;

using System.Net;
using System.Net.Sockets;

internal sealed class WattchDevice : IDisposable
{
    public const int Port = 60121;

    public static readonly byte[] MeasureResponse = Convert.FromHexString("AA001A18003473E26400008E091C730000E17348B300000502140101191A");

    private readonly TcpListener listener;

    private Socket? connection;

    public WattchDevice(IPAddress address)
    {
        listener = new TcpListener(address, Port);
        listener.Start();
    }

    public void Dispose()
    {
        connection?.Dispose();
        listener.Dispose();
    }

    public async ValueTask ConnectAsync(WattchClient client)
    {
        await client.ConnectAsync(TestContext.Current.CancellationToken);
        connection = await listener.AcceptSocketAsync(TestContext.Current.CancellationToken);
        connection.NoDelay = true;
    }

    public async ValueTask<byte[]> ReceiveAsync(int length)
    {
        var buffer = new byte[length];
        await using var stream = new NetworkStream(connection!);
        await stream.ReadExactlyAsync(buffer, TestContext.Current.CancellationToken);
        return buffer;
    }

    public async ValueTask SendAsync(params byte[] data) =>
        await connection!.SendAsync(data, TestContext.Current.CancellationToken);

    public void Disconnect() => connection!.Dispose();

    public void Reset()
    {
        connection!.LingerState = new LingerOption(true, 0);
        connection.Dispose();
    }
}

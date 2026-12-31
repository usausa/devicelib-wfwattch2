namespace DeviceLib.WFWattch2;

using System.Net;

public sealed class WattchClientTests
{
    [Fact]
    public async Task ReconnectAfterTimeoutIsPossible()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        client.Timeout = TimeSpan.FromMilliseconds(100);
        await device.ConnectAsync(client);
        Assert.False(await client.UpdateAsync(TestContext.Current.CancellationToken));
        Assert.False(client.IsConnected());

        // Act
        client.Timeout = TimeSpan.FromSeconds(5);
        await device.ConnectAsync(client);
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        await device.ReceiveAsync(6);
        await device.SendAsync(WattchDevice.MeasureResponse);

        // Assert
        Assert.True(await result);
    }
}

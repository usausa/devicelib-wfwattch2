namespace DeviceLib.WFWattch2;

using System.Net;
using System.Net.Sockets;

public sealed class WattchClientTests
{
    //--------------------------------------------------------------------------------
    // Measure
    //--------------------------------------------------------------------------------

    [Fact]
    public async Task MeasurementIsRead()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        var request = await device.ReceiveAsync(6);
        await device.SendAsync(WattchDevice.MeasureResponse);

        // Assert
        Assert.Equal("AA0002180065", Convert.ToHexString(request));
        Assert.True(await result);
        Assert.Equal(0, client.LastError);
        Assert.Equal(100.8846, client.Voltage!.Value, 0.0001);
        Assert.Equal(1.7986, client.Current!.Value, 0.0001);
        Assert.Equal(179.2830, client.Power!.Value, 0.0001);
        Assert.Equal(new DateTime(2025, 1, 1, 20, 2, 5), client.LastUpdate);
    }

    [Fact]
    public async Task SplitResponseIsRead()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        await device.ReceiveAsync(6);
        await device.SendAsync(WattchDevice.MeasureResponse[..2]);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        await device.SendAsync(WattchDevice.MeasureResponse[2..]);

        // Assert
        Assert.True(await result);
    }

    [Fact]
    public async Task FollowingFrameIsIgnored()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        await device.ReceiveAsync(6);
        await device.SendAsync([.. WattchDevice.MeasureResponse, .. WattchDevice.MeasureResponse]);

        // Assert
        Assert.True(await result);
        Assert.Equal(179.2830, client.Power!.Value, 0.0001);
    }

    [Fact]
    public async Task MeasureErrorIsFailure()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        await device.ReceiveAsync(6);
        await device.SendAsync(WattchFrame.Make([0x18, 0x02]));

        // Assert
        Assert.False(await result);
        Assert.Equal(2, client.LastError);
        Assert.Null(client.Power);
    }

    //--------------------------------------------------------------------------------
    // Relay
    //--------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, "AA0001126C")]
    [InlineData(false, "AA000113E9")]
    public async Task RelayIsSwitched(bool on, string expected)
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = on ? client.RelayOnAsync(TestContext.Current.CancellationToken) : client.RelayOffAsync(TestContext.Current.CancellationToken);
        var request = await device.ReceiveAsync(5);
        await device.SendAsync(WattchFrame.Make([request[3], 0x00]));

        // Assert
        Assert.Equal(expected, Convert.ToHexString(request));
        Assert.True(await result);
    }

    //--------------------------------------------------------------------------------
    // Connection
    //--------------------------------------------------------------------------------

    [Fact(Timeout = 10000)]
    public async Task ReconnectAfterDisconnectIsPossible()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);

        for (var i = 0; i < 3; i++)
        {
            // Act
            Assert.False(client.IsConnected());
            await device.ConnectAsync(client);
            var result = client.UpdateAsync(TestContext.Current.CancellationToken);
            await device.ReceiveAsync(6);
            await device.SendAsync(WattchDevice.MeasureResponse);
            device.Disconnect();

            // Assert
            Assert.True(await result);
            while (client.IsConnected())
            {
                await Task.Delay(1, TestContext.Current.CancellationToken);
            }
            Assert.False(await client.UpdateAsync(TestContext.Current.CancellationToken));
        }
    }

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

    [Fact]
    public async Task DisconnectIsFailure()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        await device.ReceiveAsync(6);
        device.Disconnect();

        // Assert
        Assert.False(await result);
        Assert.False(client.IsConnected());
        Assert.False(await client.UpdateAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResetIsFailure()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        await device.ReceiveAsync(6);
        device.Reset();

        // Assert
        Assert.False(await result);
        Assert.False(client.IsConnected());
        Assert.False(await client.UpdateAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task BrokenResponseIsFailure()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        await device.ReceiveAsync(6);
        await device.SendAsync([.. WattchDevice.MeasureResponse[..^1], 0x00]);

        // Assert
        Assert.False(await result);
        Assert.False(client.IsConnected());
    }

    [Fact]
    public async Task Ipv6DeviceIsConnected()
    {
        Assert.SkipUnless(Socket.OSSupportsIPv6, "IPv6 is not available.");

        // Arrange
        using var device = new WattchDevice(IPAddress.IPv6Loopback);
        using var client = new WattchClient(IPAddress.IPv6Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        await device.ReceiveAsync(6);
        await device.SendAsync(WattchDevice.MeasureResponse);

        // Assert
        Assert.True(await result);
    }

    [Fact]
    public async Task ConnectTimeoutIsTimeoutException()
    {
        // Arrange
        using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        var endPoint = new IPEndPoint(IPAddress.Loopback, WattchDevice.Port);
        listener.Bind(endPoint);
        listener.Listen(1);
        using var waiting = new WaitingConnections(endPoint);

        using var client = new WattchClient(IPAddress.Loopback);
        client.Timeout = TimeSpan.FromMilliseconds(200);

        // Act & Assert
        await Assert.ThrowsAsync<TimeoutException>(async () => await client.ConnectAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await client.UpdateAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CanceledConnectIsOperationCanceledException()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await client.ConnectAsync(cts.Token));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await client.UpdateAsync(TestContext.Current.CancellationToken));
    }

    //--------------------------------------------------------------------------------
    // Usage
    //--------------------------------------------------------------------------------

    [Fact]
    public async Task CanceledRequestIsOperationCanceledException()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        using var cts = new CancellationTokenSource();
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(cts.Token);
        await device.ReceiveAsync(6);
        await cts.CancelAsync();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await result);
        Assert.False(client.IsConnected());
    }

    [Fact]
    public async Task RequestBeforeConnectIsInvalidOperation()
    {
        // Arrange
        using var client = new WattchClient(IPAddress.Loopback);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await client.UpdateAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await client.RelayOnAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await client.RelayOffAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RequestAfterCloseIsInvalidOperation()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        using var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);
        client.Close();

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await client.UpdateAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RequestAfterDisposeIsObjectDisposed()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);
        client.Dispose();
        client.Dispose();

        // Act & Assert
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await client.ConnectAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await client.UpdateAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await client.RelayOnAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DisposeDuringRequestIsFailure()
    {
        // Arrange
        using var device = new WattchDevice(IPAddress.Loopback);
        var client = new WattchClient(IPAddress.Loopback);
        await device.ConnectAsync(client);

        // Act
        var result = client.UpdateAsync(TestContext.Current.CancellationToken);
        await device.ReceiveAsync(6);
        client.Dispose();

        // Assert
        Assert.False(await result);
    }
}

namespace DeviceLib.WFWattch2;

public sealed class WattchFrameTests
{
    [Fact]
    public void FollowingFrameIsIgnored()
    {
        // Arrange
        byte[] buffer = [.. WattchDevice.MeasureResponse, .. WattchDevice.MeasureResponse];

        // Act
        var result = WattchFrame.TryParse(buffer, 0x18, out var response);

        // Assert
        Assert.True(result);
        Assert.Equal(25, response.Length);
    }
}

namespace DeviceLib.WFWattch2;

public sealed class WattchFrameTests
{
    [Theory]
    [InlineData("1800", "AA0002180065")]
    [InlineData("12", "AA0001126C")]
    [InlineData("13", "AA000113E9")]
    public void CommandIsBuilt(string payload, string expected)
    {
        // Act
        var command = WattchFrame.Make(Convert.FromHexString(payload));

        // Assert
        Assert.Equal(expected, Convert.ToHexString(command));
    }

    [Fact]
    public void ResponseIsParsed()
    {
        // Act
        var result = WattchFrame.TryParse(WattchDevice.MeasureResponse, 0x18, out var response);

        // Assert
        Assert.True(result);
        Assert.Equal("003473E26400008E091C730000E17348B30000050214010119", Convert.ToHexString(response));
    }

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

    [Fact]
    public void TruncatedResponseIsRejected()
    {
        for (var length = 0; length < WattchDevice.MeasureResponse.Length; length++)
        {
            // Act & Assert
            Assert.False(WattchFrame.TryParse(WattchDevice.MeasureResponse.AsSpan(0, length), 0x18, out _));
        }
    }

    [Fact]
    public void BrokenResponseIsRejected()
    {
        for (var i = 0; i < WattchDevice.MeasureResponse.Length; i++)
        {
            // Arrange
            byte[] buffer = [.. WattchDevice.MeasureResponse];
            buffer[i] ^= 0x01;

            // Act & Assert
            Assert.False(WattchFrame.TryParse(buffer, 0x18, out _));
        }
    }

    [Fact]
    public void OtherResponseIsRejected()
    {
        // Act & Assert
        Assert.False(WattchFrame.TryParse(WattchDevice.MeasureResponse, 0x12, out _));
    }

    [Fact]
    public void EmptyFrameIsRejected()
    {
        // Act & Assert
        Assert.False(WattchFrame.TryParse([0xAA, 0x00, 0x00, 0x00, 0x00], 0x00, out _));
    }
}

namespace DeviceLib.WFWattch2;

using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

public sealed class WattchClient : IDisposable
{
    private const int Port = 60121;

    private static readonly byte[] RelayOnCommand = WattchFrame.Make([0x12]);
    private static readonly byte[] RelayOffCommand = WattchFrame.Make([0x13]);
    private static readonly byte[] MeasureCommand = WattchFrame.Make([0x18, 0x00]);

    private readonly IPEndPoint endPoint;

    private readonly byte[] buffer;

    private Socket? socket;

    private bool lost;

    private bool disposed;

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);

    public byte LastError { get; private set; }

    public DateTime? LastUpdate { get; private set; }

    public double? Voltage { get; private set; }

    public double? Current { get; private set; }

    public double? Power { get; private set; }

    public WattchClient(IPAddress address)
    {
        endPoint = new IPEndPoint(address, Port);
        buffer = ArrayPool<byte>.Shared.Rent(256);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        Close();

        ArrayPool<byte>.Shared.Return(buffer);

        disposed = true;
    }

    [MemberNotNullWhen(true, nameof(socket))]
    public bool IsConnected() =>
        (socket is not null) &&
        socket.Connected &&
        !socket.Poll(0, SelectMode.SelectRead) &&
        (socket.Available == 0);

    public async ValueTask ConnectAsync(CancellationToken cancel = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        if (IsConnected())
        {
            return;
        }

        Close();

        var current = new Socket(endPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
        {
            NoDelay = true,
            LingerState = new LingerOption(true, 0)
        };
        socket = current;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            cts.CancelAfter(Timeout);
            await current.ConnectAsync(endPoint, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException e) when (!cancel.IsCancellationRequested)
        {
            Close();
            throw new TimeoutException($"Connection timed out. address=[{endPoint.Address}], port=[{endPoint.Port}]", e);
        }
        catch
        {
            Close();
            throw;
        }
    }

    public void Close()
    {
        socket?.Close();
        socket?.Dispose();
        socket = null;
        lost = false;
    }

    private void ClearValues()
    {
        Voltage = null;
        Current = null;
        Power = null;
        LastUpdate = null;
    }

    public ValueTask<bool> RelayOnAsync(CancellationToken cancel = default)
    {
        return ProcessAsync(0x12, RelayOnCommand, cancel);
    }

    public ValueTask<bool> RelayOffAsync(CancellationToken cancel = default)
    {
        return ProcessAsync(0x13, RelayOffCommand, cancel);
    }

    public ValueTask<bool> UpdateAsync(CancellationToken cancel = default)
    {
        ClearValues();
        return ProcessAsync(0x18, MeasureCommand, cancel);
    }

    private async ValueTask<bool> ProcessAsync(byte code, byte[] command, CancellationToken cancel)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        LastError = 0;

        if ((socket is null) && !lost)
        {
            throw new InvalidOperationException("Client is not connected.");
        }

        if (!IsConnected())
        {
            return false;
        }

        var current = socket;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        cts.CancelAfter(Timeout);

        try
        {
            if (await WriteAsync(current, command.AsMemory(), cts.Token).ConfigureAwait(false) < 0)
            {
                Invalidate();
                return false;
            }

            var read = await ReadAsync(current, buffer, cts.Token).ConfigureAwait(false);
            if ((read < 0) || !WattchFrame.TryParse(buffer.AsSpan(0, read), code, out var response))
            {
                Invalidate();
                return false;
            }

            return code switch
            {
                0x12 or 0x13 => true,
                0x18 => ProcessMeasureResponse(response),
                _ => false
            };
        }
        catch (OperationCanceledException)
        {
            Invalidate();
            cancel.ThrowIfCancellationRequested();
            return false;
        }
        catch (SocketException)
        {
            Invalidate();
            return false;
        }
    }

    private void Invalidate()
    {
        Close();
        lost = true;
    }

    private bool ProcessMeasureResponse(ReadOnlySpan<byte> response)
    {
        if (response.IsEmpty)
        {
            return false;
        }

        var error = response[0];
        if (error != 0)
        {
            LastError = error;
            return false;
        }

        if (response.Length < 25)
        {
            return false;
        }

        Voltage = (double)ReadValue(response[1..7]) / (1L << 24);
        Current = (double)ReadValue(response[7..13]) / (1L << 30);
        Power = (double)ReadValue(response[13..19]) / (1L << 24);
        LastUpdate = ReadDateTime(response[19..25]);

        return true;
    }

    private static async ValueTask<int> WriteAsync(Socket socket, ReadOnlyMemory<byte> buffer, CancellationToken cancel)
    {
        var offset = 0;
        do
        {
            var write = await socket.SendAsync(buffer[offset..], SocketFlags.None, cancel).ConfigureAwait(false);
            if (write <= 0)
            {
                return -1;
            }

            offset += write;
        }
        while (offset < buffer.Length);

        return offset;
    }

    private static async ValueTask<int> ReadAsync(Socket socket, Memory<byte> buffer, CancellationToken cancel)
    {
        var offset = 0;
        do
        {
            var read = await socket.ReceiveAsync(buffer[offset..], cancel).ConfigureAwait(false);
            if (read <= 0)
            {
                return -1;
            }

            offset += read;
        }
        while (((offset < 3) || (offset < (((buffer.Span[1] << 8) + buffer.Span[2]) + 4))) && (offset < buffer.Length));

        return offset;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long ReadValue(ReadOnlySpan<byte> buffer) =>
        ((long)buffer[5] << 40) +
        ((long)buffer[4] << 32) +
        ((long)buffer[3] << 24) +
        ((long)buffer[2] << 16) +
        ((long)buffer[1] << 8) +
        buffer[0];

    private static DateTime? ReadDateTime(ReadOnlySpan<byte> buffer)
    {
        var year = buffer[5] + 2000;
        int month = buffer[4];
        int day = buffer[3];
        if ((month < 1) || (month > 12) ||
            (day < 1) || (day > DateTime.DaysInMonth(year, month)) ||
            (buffer[2] > 23) || (buffer[1] > 59) || (buffer[0] > 59))
        {
            return null;
        }

        return new DateTime(year, month, day, buffer[2], buffer[1], buffer[0]);
    }
}

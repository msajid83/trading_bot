using System.Buffers.Binary;
using System.Text.Json;

namespace TradingBot.Contracts.Ipc;

/// <summary>
/// Length-prefixed JSON message framing shared by both ends of the IPC channel: a 4-byte
/// big-endian length prefix followed by that many bytes of UTF-8 JSON. Both
/// <see cref="HealthIpcClient"/> and <see cref="HealthIpcServer"/> use this so the wire format
/// only has one implementation to get right.
/// </summary>
public static class IpcFraming
{
    /// <summary>
    /// Hard cap on an incoming message's declared length. A local IPC health message is a few
    /// hundred bytes at most; a declared length far beyond that indicates a corrupt or hostile
    /// peer, not a legitimate oversized message, so the frame is rejected before any allocation
    /// sized by the untrusted value happens.
    /// </summary>
    public const int MaxMessageBytes = 64 * 1024;

    public static async Task WriteMessageAsync<T>(Stream stream, T message, CancellationToken cancellationToken)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(message);

        if (payload.Length > MaxMessageBytes)
        {
            throw new InvalidOperationException(
                $"Refusing to send a {payload.Length}-byte IPC message; the limit is {MaxMessageBytes} bytes.");
        }

        byte[] lengthPrefix = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lengthPrefix, payload.Length);

        await stream.WriteAsync(lengthPrefix, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<T> ReadMessageAsync<T>(Stream stream, CancellationToken cancellationToken)
    {
        byte[] lengthPrefix = new byte[4];
        await ReadExactlyAsync(stream, lengthPrefix, cancellationToken).ConfigureAwait(false);
        int length = BinaryPrimitives.ReadInt32BigEndian(lengthPrefix);

        if (length is < 0 or > MaxMessageBytes)
        {
            throw new InvalidOperationException(
                $"Rejecting IPC frame declaring a {length}-byte payload; the limit is {MaxMessageBytes} bytes.");
        }

        byte[] payload = new byte[length];
        await ReadExactlyAsync(stream, payload, cancellationToken).ConfigureAwait(false);

        return JsonSerializer.Deserialize<T>(payload)
            ?? throw new InvalidOperationException($"IPC message deserialized to null for {typeof(T).Name}.");
    }

    private static async Task ReadExactlyAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        int totalRead = 0;

        while (totalRead < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(totalRead), cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                throw new EndOfStreamException("IPC stream closed before a complete frame was received.");
            }

            totalRead += read;
        }
    }
}

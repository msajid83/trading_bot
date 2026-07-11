using TradingBot.Contracts.Ipc;

namespace TradingBot.Contracts.Tests.Ipc;

public sealed class IpcFramingTests
{
    private sealed record SampleMessage(string Text, int Number);

    [Fact]
    public async Task WriteMessageAsync_ThenReadMessageAsync_RoundTrips()
    {
        using var stream = new MemoryStream();
        var message = new SampleMessage("hello", 42);

        await IpcFraming.WriteMessageAsync(stream, message, CancellationToken.None);
        stream.Position = 0;
        SampleMessage read = await IpcFraming.ReadMessageAsync<SampleMessage>(stream, CancellationToken.None);

        read.Should().Be(message);
    }

    [Fact]
    public async Task ReadMessageAsync_OnEmptyStream_ThrowsEndOfStream()
    {
        using var stream = new MemoryStream();

        Func<Task> act = () => IpcFraming.ReadMessageAsync<SampleMessage>(stream, CancellationToken.None);

        await act.Should().ThrowAsync<EndOfStreamException>();
    }

    [Fact]
    public async Task ReadMessageAsync_WithDeclaredLengthExceedingMax_Throws()
    {
        using var stream = new MemoryStream();
        byte[] oversizedLengthPrefix = [0x7F, 0xFF, 0xFF, 0xFF]; // ~2GB declared length
        await stream.WriteAsync(oversizedLengthPrefix);
        stream.Position = 0;

        Func<Task> act = () => IpcFraming.ReadMessageAsync<SampleMessage>(stream, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task ReadMessageAsync_WithNegativeDeclaredLength_Throws()
    {
        using var stream = new MemoryStream();
        byte[] negativeLengthPrefix = [0xFF, 0xFF, 0xFF, 0xFF]; // -1 as big-endian int32
        await stream.WriteAsync(negativeLengthPrefix);
        stream.Position = 0;

        Func<Task> act = () => IpcFraming.ReadMessageAsync<SampleMessage>(stream, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task WriteMessageAsync_MultipleMessagesOnSameStream_EachRoundTripsIndependently()
    {
        using var stream = new MemoryStream();
        var first = new SampleMessage("first", 1);
        var second = new SampleMessage("second", 2);

        await IpcFraming.WriteMessageAsync(stream, first, CancellationToken.None);
        await IpcFraming.WriteMessageAsync(stream, second, CancellationToken.None);
        stream.Position = 0;

        SampleMessage readFirst = await IpcFraming.ReadMessageAsync<SampleMessage>(stream, CancellationToken.None);
        SampleMessage readSecond = await IpcFraming.ReadMessageAsync<SampleMessage>(stream, CancellationToken.None);

        readFirst.Should().Be(first);
        readSecond.Should().Be(second);
    }
}

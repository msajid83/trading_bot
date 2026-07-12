using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Diagnostics;

namespace TradingBot.Infrastructure.Tests.Diagnostics;

public sealed class AsyncLocalCorrelationIdAccessorTests
{
    [Fact]
    public void Current_BeforeAnyPush_IsNull()
    {
        var sut = new AsyncLocalCorrelationIdAccessor();

        sut.Current.Should().BeNull();
    }

    [Fact]
    public void Push_MakesTheValueCurrent()
    {
        var sut = new AsyncLocalCorrelationIdAccessor();
        CorrelationId correlationId = CorrelationId.New();

        using (sut.Push(correlationId))
        {
            sut.Current.Should().Be(correlationId);
        }
    }

    [Fact]
    public void DisposingTheScope_RestoresThePreviousValue()
    {
        var sut = new AsyncLocalCorrelationIdAccessor();
        CorrelationId outer = CorrelationId.New();
        CorrelationId inner = CorrelationId.New();

        using (sut.Push(outer))
        {
            using (sut.Push(inner))
            {
                sut.Current.Should().Be(inner);
            }

            sut.Current.Should().Be(outer);
        }

        sut.Current.Should().BeNull();
    }

    [Fact]
    public async Task Push_DoesNotLeakBetweenConcurrentAsyncFlows()
    {
        var sut = new AsyncLocalCorrelationIdAccessor();

        async Task<CorrelationId?> RunScopedAsync(CorrelationId correlationId)
        {
            using (sut.Push(correlationId))
            {
                await Task.Delay(10);
                return sut.Current;
            }
        }

        CorrelationId first = CorrelationId.New();
        CorrelationId second = CorrelationId.New();

        Task<CorrelationId?> firstTask = RunScopedAsync(first);
        Task<CorrelationId?> secondTask = RunScopedAsync(second);
        CorrelationId?[] results = await Task.WhenAll(firstTask, secondTask);

        results.Should().Contain(first);
        results.Should().Contain(second);
    }
}

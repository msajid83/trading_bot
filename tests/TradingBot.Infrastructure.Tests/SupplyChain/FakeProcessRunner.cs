using TradingBot.Infrastructure.SupplyChain;

namespace TradingBot.Infrastructure.Tests.SupplyChain;

internal sealed class FakeProcessRunner(string stdoutToReturn) : IProcessRunner
{
    public string? LastFileName { get; private set; }

    public string? LastArguments { get; private set; }

    public Task<string> RunAsync(string fileName, string arguments, CancellationToken cancellationToken)
    {
        LastFileName = fileName;
        LastArguments = arguments;
        return Task.FromResult(stdoutToReturn);
    }
}

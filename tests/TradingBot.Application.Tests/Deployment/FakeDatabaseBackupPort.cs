using TradingBot.Application.Deployment;

namespace TradingBot.Application.Tests.Deployment;

internal sealed class FakeDatabaseBackupPort : IDatabaseBackupPort
{
    public bool ResultToReturn { get; set; } = true;

    public int CallCount { get; private set; }

    public Task<bool> BackupAsync(CancellationToken cancellationToken)
    {
        CallCount++;
        return Task.FromResult(ResultToReturn);
    }
}

namespace TradingBot.Infrastructure.SupplyChain;

/// <summary>Abstraction over running an external process and capturing its stdout — lets
/// <see cref="DotnetVulnerabilityScanner"/> be unit tested against canned CLI output without
/// actually shelling out to <c>dotnet</c> (no live network call or NuGet-advisory-feed dependency
/// in the test suite).</summary>
public interface IProcessRunner
{
    public Task<string> RunAsync(string fileName, string arguments, CancellationToken cancellationToken);
}

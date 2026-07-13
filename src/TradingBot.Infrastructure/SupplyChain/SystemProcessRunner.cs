using System.Diagnostics;

namespace TradingBot.Infrastructure.SupplyChain;

/// <summary>Real <see cref="IProcessRunner"/>: starts a child process, redirecting only stdout
/// (the caller parses that; stderr is not needed for <c>dotnet list package</c>'s JSON output
/// mode).</summary>
public sealed class SystemProcessRunner : IProcessRunner
{
    public async Task<string> RunAsync(string fileName, string arguments, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(fileName, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        using var process = new Process { StartInfo = startInfo };
        process.Start();

        string stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        return stdout;
    }
}

namespace TradingBot.Service;

/// <summary>DI-friendly wrapper around the startup-recovery determination made once at process
/// start in <c>Program.cs</c> — registering a bare <see cref="bool"/> singleton would be fragile
/// and collision-prone if another unrelated bool is ever registered.</summary>
public sealed record StartupRecoveryInfo(bool RecoveredFromUncleanShutdown);

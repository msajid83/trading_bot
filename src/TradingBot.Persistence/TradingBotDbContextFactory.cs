using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TradingBot.Persistence.Options;

namespace TradingBot.Persistence;

/// <summary>
/// Creates a fresh <see cref="TradingBotDbContext"/> per call from a fixed set of options — the
/// pattern recommended for a long-running Worker Service, where <see cref="DbContext"/>
/// instances must be short-lived and not shared across concurrent operations. Implements both
/// <see cref="IDbContextFactory{TContext}"/> (the runtime contract every repository in this
/// project depends on) and <see cref="IDesignTimeDbContextFactory{TContext}"/> (so <c>dotnet
/// ef</c> tooling can construct a context using the same default options without the full
/// Service host running).
/// </summary>
public sealed class TradingBotDbContextFactory(DbContextOptions<TradingBotDbContext> options)
    : IDbContextFactory<TradingBotDbContext>, IDesignTimeDbContextFactory<TradingBotDbContext>
{
    /// <summary>Parameterless constructor required by <c>dotnet ef</c> tooling, which
    /// instantiates <see cref="IDesignTimeDbContextFactory{TContext}"/> implementations
    /// directly and has no DI container to supply constructor arguments.</summary>
    public TradingBotDbContextFactory()
        : this(new DbContextOptionsBuilder<TradingBotDbContext>().UseSqlite(PersistenceOptions.Default.ConnectionString).Options)
    {
    }

    public TradingBotDbContext CreateDbContext() => new(options);

    /// <summary>Explicit <see cref="IDesignTimeDbContextFactory{TContext}"/> implementation —
    /// same behavior as <see cref="CreateDbContext()"/>, required by the tooling's interface
    /// shape (it always passes command-line args, which this factory does not need).</summary>
    TradingBotDbContext IDesignTimeDbContextFactory<TradingBotDbContext>.CreateDbContext(string[] args) => CreateDbContext();
}

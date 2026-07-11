using Microsoft.EntityFrameworkCore;
using TradingBot.Persistence.Audit;
using TradingBot.Persistence.StartupMarkers;

namespace TradingBot.Persistence;

/// <summary>The single EF Core context for the whole application. One SQLite database file per
/// stage 06's scope: the append-only audit log and the startup-marker history. Later stages add
/// further <see cref="DbSet{TEntity}"/>s to this same context as they gain durable state.</summary>
public sealed class TradingBotDbContext(DbContextOptions<TradingBotDbContext> options) : DbContext(options)
{
    public DbSet<AuditLogEntryRow> AuditLogEntries => Set<AuditLogEntryRow>();

    public DbSet<StartupMarkerRow> StartupMarkers => Set<StartupMarkerRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditLogEntryRow>(entity =>
        {
            entity.ToTable("AuditLogEntries");
            entity.HasKey(e => e.SequenceNumber);
            // Sequence numbers are assigned explicitly by AuditLogRepository (previous max + 1
            // within a transaction), not by SQLite's autoincrement, so the chain's numbering is
            // always contiguous with the hash chain it's protecting.
            entity.Property(e => e.SequenceNumber).ValueGeneratedNever();
            entity.Property(e => e.EntryType).IsRequired();
            entity.Property(e => e.Payload).IsRequired();
            entity.Property(e => e.EntryHash).IsRequired();
        });

        modelBuilder.Entity<StartupMarkerRow>(entity =>
        {
            entity.ToTable("StartupMarkers");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ProcessVersion).IsRequired();
        });
    }
}

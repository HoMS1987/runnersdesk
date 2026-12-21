using Microsoft.EntityFrameworkCore;

namespace RunnersDesk.Server.Timing;

/// <summary>EF Core context for the timing table in the SQLite file <c>runnersdesk.db</c> (ADR 0003, Spec 6.3).</summary>
/// <param name="options">Provider and connection, set up in <see cref="TimingEndpoints.AddTiming"/>.</param>
public sealed class TimingDbContext(DbContextOptions<TimingDbContext> options) : DbContext(options)
{
    /// <summary>All stored events. The code only adds rows; it offers no update or delete (Spec 6.3).</summary>
    public DbSet<TimingEvent> Events => Set<TimingEvent>();

    /// <summary>Describes the table; changes here need a new migration with <c>dotnet ef</c>.</summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<TimingEvent>(e =>
        {
            e.ToTable("TimingEvents");
            e.HasKey(x => x.Id);
            // Spec 6.3: sequence numbers are unique per device, so a resent event can be recognised and a
            // different event with a used number is refused by the database even if the code above misses it.
            e.HasIndex(x => new { x.DeviceId, x.Seq }).IsUnique();
            // Stored as text ("Tap") so the table stays readable and new values do not depend on enum numbers.
            e.Property(x => x.Type).HasConversion<string>();
        });
    }
}

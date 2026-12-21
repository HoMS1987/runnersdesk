using Microsoft.EntityFrameworkCore;

namespace RunnersDesk.Server.Timing;

public sealed class TimingDbContext(DbContextOptions<TimingDbContext> options) : DbContext(options)
{
    public DbSet<TimingEvent> Events => Set<TimingEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<TimingEvent>(e =>
        {
            e.ToTable("TimingEvents");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DeviceId, x.Seq }).IsUnique();
            e.Property(x => x.Type).HasConversion<string>();
        });
    }
}

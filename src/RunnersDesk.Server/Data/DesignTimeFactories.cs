using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace RunnersDesk.Server.Data;

/// <summary>Lets <c>dotnet ef</c> create SQLite migrations without starting the server; never used at runtime.</summary>
internal sealed class SqliteDesignTimeFactory : IDesignTimeDbContextFactory<RunnersDeskDbContext>
{
    /// <inheritdoc />
    public RunnersDeskDbContext CreateDbContext(string[] args) => new(
        new DbContextOptionsBuilder<RunnersDeskDbContext>().UseSqlite("Data Source=design-time.db").Options,
        new CurrentClub());
}

/// <summary>The same for PostgreSQL. Creating a migration does not connect, so the host does not have to exist.</summary>
internal sealed class PostgresDesignTimeFactory : IDesignTimeDbContextFactory<PostgresDbContext>
{
    /// <inheritdoc />
    public PostgresDbContext CreateDbContext(string[] args) => new(
        new DbContextOptionsBuilder<PostgresDbContext>().UseNpgsql("Host=design-time").Options,
        new CurrentClub());
}

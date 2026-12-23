using Microsoft.EntityFrameworkCore;

namespace RunnersDesk.Server.Data;

/// <summary>
/// The same model on PostgreSQL. A type of its own only because EF Core keeps one set of migrations per context type
/// (ADR 0035); do not configure anything here that is not specific to PostgreSQL.
/// </summary>
/// <param name="options">Provider and connection, set up in <see cref="DatabaseSetup"/>.</param>
/// <param name="currentClub">The club whose rows are visible.</param>
public sealed class PostgresDbContext(DbContextOptions<PostgresDbContext> options, CurrentClub currentClub)
    : RunnersDeskDbContext(options, currentClub);

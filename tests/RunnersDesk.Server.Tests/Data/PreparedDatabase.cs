using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Tests.Data;

/// <summary>
/// An SQLite file with all migrations, made once for the whole test run. Hundreds of tests start a server of their own, and running every migration
/// for each of them took most of the time.
/// </summary>
/// <remarks>It holds no row yet, like a database the server has just created. Tests of the first start and of updates begin with an empty folder.</remarks>
internal static class PreparedDatabase
{
    private static readonly Lazy<byte[]> Content = new(Create);

    /// <summary>Copies the content into an open connection, for tests that work in memory.</summary>
    /// <param name="target">The open connection to an empty database.</param>
    public static void CopyTo(SqliteConnection target)
    {
        string directory = Directory.CreateTempSubdirectory("runnersdesk-prepared-").FullName;
        try
        {
            CopyTo(directory);
            using SqliteConnection source = new($"Data Source={DatabaseSetup.SqliteFile(directory)};Pooling=False");
            source.Open();
            source.BackupDatabase(target);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Puts the file where the server looks for its database.</summary>
    /// <param name="dataDirectory">The data directory of the server; it must not have a database yet.</param>
    public static void CopyTo(string dataDirectory)
    {
        using FileStream file = new(DatabaseSetup.SqliteFile(dataDirectory), FileMode.CreateNew);
        file.Write(Content.Value);
    }

    private static byte[] Create()
    {
        string directory = Directory.CreateTempSubdirectory("runnersdesk-prepared-").FullName;
        try
        {
            string file = DatabaseSetup.SqliteFile(directory);
            // Without pooling the file is complete and closed as soon as the context is disposed.
            DbContextOptionsBuilder<RunnersDeskDbContext> options = new();
            options.UseSqlite($"Data Source={file};Pooling=False");
            using (RunnersDeskDbContext db = new(options.Options, new CurrentClub()))
            {
                db.Database.Migrate();
            }

            return File.ReadAllBytes(file);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}

using Microsoft.Data.Sqlite;
using RunnersDesk.Server.Backup;

namespace RunnersDesk.Server.Tests.Backup;

/// <summary>Proves which errors of SQLite lead to the page for restoring a backup, https://www.sqlite.org/rescode.html.</summary>
public sealed class SqliteFilesTests
{
    [Theory]
    [InlineData(11, 11, true, "CORRUPT")]
    [InlineData(11, 779, true, "CORRUPT_INDEX")]
    [InlineData(26, 26, true, "NOTADB")]
    [InlineData(10, 266, true, "IOERR_READ")]
    [InlineData(10, 522, true, "IOERR_SHORT_READ")]
    [InlineData(10, 8202, true, "IOERR_DATA")]
    [InlineData(10, 8458, true, "IOERR_CORRUPTFS")]
    // All that is left of a read error in the list of tables.
    [InlineData(10, 10, true, "IOERR")]
    [InlineData(10, 778, false, "IOERR_WRITE")]
    [InlineData(10, 1034, false, "IOERR_FSYNC")]
    [InlineData(10, 2314, false, "IOERR_RDLOCK")]
    [InlineData(10, 3850, false, "IOERR_LOCK")]
    [InlineData(10, 4874, false, "IOERR_SHMSIZE")]
    [InlineData(5, 5, false, "BUSY")]
    [InlineData(13, 13, false, "FULL")]
    [InlineData(14, 14, false, "CANTOPEN")]
    public void IsDamage_OnlyIfTheDataCannotBeRead(int code, int extended, bool expected, string name)
    {
        SqliteException error = new(name, code, extended);

        SqliteFiles.IsDamage(error).Should().Be(expected, name);
        SqliteFiles.IsUnreadable(error).Should().Be(expected, name);
    }

    // SQLite reports the same plain error as for a database it cannot read. Restoring would put a good database aside.
    [Fact]
    public void Snapshot_CopyCannotBeWritten_DoesNotBlameTheDatabase()
    {
        string folder = Directory.CreateTempSubdirectory("runnersdesk-snapshot-").FullName;
        string database = Path.Combine(folder, "good.db");
        using (SqliteConnection connection = new($"Data Source={database};Pooling=False"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE Example (Id INTEGER)";
            command.ExecuteNonQuery();
        }

        string copy = Path.Combine(folder, "copy.db");
        using FileStream disk = FailingDisk.Simulate(copy, from: 0);

        Action act = () => SqliteFiles.Snapshot(database, copy);

        act.Should().Throw<SqliteException>().Which.SqliteErrorCode.Should().Be(10);
    }
}

using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Encryption;

/// <summary>Encrypts and decrypts single values of the current club, see <see cref="FieldCipher"/>.</summary>
/// <param name="club">The current club.</param>
/// <param name="key">The open data key of that club. Belongs to the caller.</param>
internal sealed class ClubCipher(CurrentClub club, DataKey key)
{
    /// <summary>Encrypts a value; null stays null.</summary>
    /// <param name="table">Name of the table.</param>
    /// <param name="column">Name of the column.</param>
    /// <param name="id">Id of the row. It has to be there before the database gets the row, because it is part of the encryption.</param>
    /// <param name="text">The value.</param>
    public byte[]? Encrypt(string table, string column, Guid id, string? text) => text is null ? null : FieldCipher.Encrypt(key, Address(table, column, id), text);

    /// <summary>Decrypts a value; null stays null.</summary>
    /// <param name="table">Name of the table.</param>
    /// <param name="column">Name of the column.</param>
    /// <param name="id">Id of the row.</param>
    /// <param name="stored">The stored bytes.</param>
    public string? Decrypt(string table, string column, Guid id, byte[]? stored) => stored is null ? null : FieldCipher.Decrypt(key, Address(table, column, id), stored);

    // The query filter only returns rows of the current club, so its id is also right for reading.
    private FieldAddress Address(string table, string column, Guid id) =>
        new(club.ClubId ?? throw new InvalidOperationException("No current club is set."), table, column, id);
}

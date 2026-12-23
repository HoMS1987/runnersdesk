using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace RunnersDesk.Server.Data;

/// <summary>
/// Creates the ids of new rows. The same generator for both databases, because the providers have different defaults
/// and ids must stay unique when data of several installations is merged (ADR 0010).
/// </summary>
internal sealed class UuidV7Generator : ValueGenerator<Guid>
{
    /// <summary>False: the value is final, the database does not replace it.</summary>
    public override bool GeneratesTemporaryValues => false;

    /// <inheritdoc />
    public override Guid Next(EntityEntry entry) => Guid.CreateVersion7();
}

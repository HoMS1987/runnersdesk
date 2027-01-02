using System.Globalization;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using RunnersDesk.Server.Backup;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;
using RunnersDesk.Server.Scoring;

namespace RunnersDesk.Server.Tests.Backup;

/// <summary>Fills every table of the model with invented rows and reads them again.</summary>
/// <remarks>The values differ from the defaults of their types and mostly from each other, so that a forgotten or mixed-up column shows.</remarks>
internal static class ModelRows
{
    private static readonly MethodInfo ReadMethod = typeof(ModelRows).GetMethod(nameof(ReadRowsAsync), BindingFlags.Static | BindingFlags.NonPublic)!;

    /// <summary>Fills all tables for two clubs. Tables without a club get one row.</summary>
    /// <param name="open">Opens the database for a club.</param>
    /// <param name="rowsPerClub">Rows in each table of a club.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The ids of the clubs.</returns>
    public static async Task<Guid[]> FillAsync(Func<CurrentClub, RunnersDeskDbContext> open, int rowsPerClub, CancellationToken cancellationToken)
    {
        int counter = 0;
        List<Guid> clubs = [];
        foreach (bool isFirst in new[] { true, false })
        {
            CurrentClub current = new();
            await using RunnersDeskDbContext db = open(current);
            Dictionary<IEntityType, List<object>> made = [];
            foreach (IEntityType table in DatabaseCopy.InOrder(db.Model))
            {
                bool isClub = table.ClrType == typeof(Club);
                bool isClubOwned = typeof(IClubOwned).IsAssignableFrom(table.ClrType);
                // Some tables hold one row for each club, such as the logo.
                bool isSingle = table.GetIndexes().Any(index => index.IsUnique && index.Properties is [{ Name: nameof(IClubOwned.ClubId) }]);
                int rows = isClubOwned ? (isSingle ? 1 : rowsPerClub)
                    : isClub || isFirst ? 1
                    : 0;
                made[table] = [];
                for (int row = 0; row < rows; row++)
                {
                    counter++;
                    made[table].Add(Create(table, row, counter, made));
                }

                if (isClub) current.ClubId = ((Club)made[table].Single()).Id;
            }

            db.AddRange(made.Values.SelectMany(rows => rows));
            await db.SaveChangesAsync(cancellationToken);
            clubs.Add(current.ClubId!.Value);
        }

        return [.. clubs];
    }

    /// <summary>All rows of a table the current club sees.</summary>
    /// <param name="db">The database.</param>
    /// <param name="type">The class of the rows.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    public static Task<List<object>> ReadAsync(RunnersDeskDbContext db, Type type, CancellationToken cancellationToken) =>
        (Task<List<object>>)ReadMethod.MakeGenericMethod(type).Invoke(null, [db, cancellationToken])!;

    private static async Task<List<object>> ReadRowsAsync<TEntity>(RunnersDeskDbContext db, CancellationToken cancellationToken)
        where TEntity : class =>
        [.. await db.Set<TEntity>().AsNoTracking().ToListAsync(cancellationToken)];

    /// <summary>Makes one row. Its links go to the rows with the same number in the other tables, so links over several columns fit together.</summary>
    private static object Create(IEntityType table, int row, int counter, Dictionary<IEntityType, List<object>> made)
    {
        object entity = Activator.CreateInstance(table.ClrType)!;
        foreach (IProperty property in table.GetProperties())
        {
            property.PropertyInfo!.SetValue(entity, ValueFor(property, counter));
        }

        foreach (IComplexProperty property in table.GetComplexProperties())
        {
            property.PropertyInfo!.SetValue(entity, Sample(property.ClrType, property.Name, counter));
        }

        foreach (IForeignKey link in table.GetForeignKeys())
        {
            List<object> targets = made[link.PrincipalEntityType];
            object target = targets[Math.Min(row, targets.Count - 1)];
            foreach ((IProperty from, IProperty to) in link.Properties.Zip(link.PrincipalKey.Properties))
            {
                from.PropertyInfo!.SetValue(entity, to.PropertyInfo!.GetValue(target));
            }
        }

        return entity;
    }

    private static object ValueFor(IProperty property, int counter)
    {
        object value = Sample(property.ClrType, property.Name, counter);
        return value is string text && property.GetMaxLength() is { } longest && text.Length > longest ? text[^longest..] : value;
    }

    private static object Sample(Type type, string name, int counter)
    {
        Type plain = Nullable.GetUnderlyingType(type) ?? type;
        if (plain.IsEnum) return Enum.GetValues(plain).Cast<object>().Last();
        return plain switch
        {
            _ when plain == typeof(Guid) => Guid.CreateVersion7(),
            _ when plain == typeof(string) => string.Create(CultureInfo.InvariantCulture, $"{name} ä€🏃 {counter:0000}"),
            _ when plain == typeof(bool) => true,
            _ when plain == typeof(int) => counter,
            // More than 32 bits, like the milliseconds of a point in time.
            _ when plain == typeof(long) => 1_800_000_000_000 + counter,
            _ when plain == typeof(double) => 1_800_000_000_000.125 + counter,
            _ when plain == typeof(DateOnly) => new DateOnly(2027, 1, 1).AddDays(counter),
            _ when plain == typeof(TimeOnly) => new TimeOnly(13, 30).AddMinutes(counter),
            _ when plain == typeof(byte[]) => new byte[] { 0, 255, (byte)counter },
            _ when plain == typeof(List<string>) => new List<string> { $"{name} \"{counter}\"", "ö, ü" },
            _ when plain == typeof(List<Guid>) => new List<Guid> { Guid.CreateVersion7(), Guid.CreateVersion7() },
            _ when plain == typeof(RoundingRule) => RoundingRule.Track,
            _ when plain == typeof(AgeClassStandard) => new AgeClassStandard($"Klassen {counter}", AgeReference.EventDate, DlvAgeClasses.Standard.Classes),
            _ when plain == typeof(CertificateTemplate) => new CertificateTemplate([], 100 + counter, 200),
            _ => throw new InvalidOperationException($"Say here what a value of {plain} for {name} looks like."),
        };
    }
}

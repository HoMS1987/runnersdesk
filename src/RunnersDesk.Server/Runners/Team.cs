using RunnersDesk.Server.Data;
using RunnersDesk.Server.Import;

namespace RunnersDesk.Server.Runners;

/// <summary>A club, running group or team that runners start for (A-09). Not the <see cref="Club"/> that uses the software.</summary>
public sealed class Team : IClubOwned
{
    /// <summary>Longest name the database accepts.</summary>
    public const int NameMaxLength = 200;

    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The name as lists show it.</summary>
    public required string Name { get; set; }
}

/// <summary>
/// A way to write the name of a team, also the usual one. All of them are in one table, so the database itself makes sure that no spelling
/// leads to two teams.
/// </summary>
public sealed class TeamSpelling : IClubOwned
{
    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The team that is meant.</summary>
    public Guid TeamId { get; set; }

    /// <summary>The name as somebody wrote it.</summary>
    public required string Text { get; set; }

    /// <summary>The name as it is compared, see <see cref="KeyOf"/>; unique within the club.</summary>
    public required string Key { get; set; }

    /// <summary>Makes spellings comparable: case, accents, spaces and punctuation do not matter, so "SV Döbern e.V." is "sv döbern e. V.".</summary>
    /// <param name="name">The name as typed.</param>
    public static string KeyOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string simple = ColumnMapping.Simplify(name);
        // A name of signs only, such as "???", would otherwise be the same as every other one.
        return simple.Length > 0 ? simple : name.Trim();
    }
}

/// <summary>Two teams with similar names of which the club has said that they are not the same, so that nobody is asked again.</summary>
public sealed class DifferentTeams : IClubOwned
{
    /// <inheritdoc />
    public Guid Id { get; set; }

    /// <inheritdoc />
    public Guid ClubId { get; set; }

    /// <summary>The team with the smaller id, so that a pair is always stored in the same way.</summary>
    public Guid FirstId { get; set; }

    /// <summary>The other team.</summary>
    public Guid SecondId { get; set; }
}

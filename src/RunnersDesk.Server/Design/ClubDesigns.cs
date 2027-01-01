using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;

namespace RunnersDesk.Server.Design;

/// <summary>How the club appears, for the page where it is changed.</summary>
/// <param name="Name">Name of the club.</param>
/// <param name="Color">Its main colour such as <c>#1E6B3A</c>; null as long as it uses the one of RunnersDesk.</param>
/// <param name="ProductColor">The colour of RunnersDesk.</param>
/// <param name="Logo">Id of the logo; null without one.</param>
public sealed record ClubView(string Name, string? Color, string ProductColor, Guid? Logo);

/// <summary>Name, colour, logo and columns of the club (A-62, A-67).</summary>
/// <param name="db">The database.</param>
/// <param name="current">The current club.</param>
internal sealed class ClubDesigns(RunnersDeskDbContext db, CurrentClub current)
{
    /// <summary>The colour of RunnersDesk, for clubs that have not chosen one.</summary>
    public static readonly DocumentColor ProductColor = new(0x14, 0x20, 0x6B);

    private IQueryable<Club> Mine => db.Clubs.Where(c => c.Id == current.ClubId);

    /// <summary>What the settings show.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<ClubView> GetAsync(CancellationToken cancellationToken)
    {
        Club club = await Mine.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(false);
        return new ClubView(club.Name, club.MainColor, ProductColor.ToString(), await FindLogoAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>What a PDF needs.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<ClubDesign> ForDocumentsAsync(CancellationToken cancellationToken)
    {
        Club club = await Mine.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(false);
        DocumentColor color = club.MainColor is { } chosen ? DocumentColor.Parse(chosen) : ProductColor;
        return new ClubDesign(club.Name, color, await ReadLogoAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Changes name and colour.</summary>
    /// <param name="name">The name, trimmed and at most <see cref="Club.NameMaxLength"/> characters.</param>
    /// <param name="color">The colour; null for the one of RunnersDesk.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task SaveAsync(string name, DocumentColor? color, CancellationToken cancellationToken)
    {
        string? text = color?.ToString();
        return Mine.ExecuteUpdateAsync(club => club.SetProperty(c => c.Name, name).SetProperty(c => c.MainColor, text), cancellationToken);
    }

    /// <summary>The id of the logo; null without one.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task<Guid?> FindLogoAsync(CancellationToken cancellationToken) =>
        db.ClubLogos.Select(l => (Guid?)l.Id).SingleOrDefaultAsync(cancellationToken);

    /// <summary>The logo as PNG; null without one.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task<byte[]?> ReadLogoAsync(CancellationToken cancellationToken) =>
        db.ClubLogos.Select(l => l.Image).SingleOrDefaultAsync(cancellationToken);

    /// <summary>Replaces the logo.</summary>
    /// <param name="image">A picture that <see cref="LogoFile"/> has accepted; null to remove the logo.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task SetLogoAsync(byte[]? image, CancellationToken cancellationToken)
    {
        db.ClubLogos.RemoveRange(await db.ClubLogos.ToListAsync(cancellationToken).ConfigureAwait(false));
        if (image is not null) db.ClubLogos.Add(new ClubLogo { Image = image });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The columns the club leaves out of its result lists.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task<OptionalColumns> GetHiddenColumnsAsync(CancellationToken cancellationToken) =>
        Mine.Select(c => c.HiddenColumns).SingleAsync(cancellationToken);

    /// <summary>Remembers the columns for the next list.</summary>
    /// <param name="hidden">The columns to leave out.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task SaveHiddenColumnsAsync(OptionalColumns hidden, CancellationToken cancellationToken) =>
        Mine.ExecuteUpdateAsync(club => club.SetProperty(c => c.HiddenColumns, hidden), cancellationToken);
}

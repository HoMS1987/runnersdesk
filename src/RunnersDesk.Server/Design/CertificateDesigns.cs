using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Documents;

namespace RunnersDesk.Server.Design;

/// <summary>Kind of a background.</summary>
public enum BackgroundKind
{
    /// <summary>White paper.</summary>
    None,

    /// <summary>A picture.</summary>
    Picture,

    /// <summary>A PDF, which also decides about the size of the page.</summary>
    Pdf,
}

/// <summary>One design in the list.</summary>
/// <param name="Id">Identifies it.</param>
/// <param name="Name">Its name.</param>
/// <param name="PageWidth">Width of its page in millimetres.</param>
/// <param name="PageHeight">Height of its page in millimetres.</param>
/// <param name="Background">What lies behind the fields.</param>
/// <param name="NamesPlace">Whether it names a place, so that somebody has to choose which one.</param>
public sealed record CertificateDesignSummary(Guid Id, string Name, double PageWidth, double PageHeight, BackgroundKind Background, bool NamesPlace);

/// <summary>One design with everything that can be changed.</summary>
/// <param name="Id">Identifies it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Template">Its fields and the size of its page.</param>
/// <param name="Background">What lies behind the fields.</param>
/// <param name="BackgroundId">Id of the file, which changes with it; null without one.</param>
public sealed record CertificateDesignView(Guid Id, string Name, CertificateTemplate Template, BackgroundKind Background, Guid? BackgroundId);

/// <summary>The certificates the club has designed itself (A-64).</summary>
/// <param name="db">The database.</param>
internal sealed class CertificateDesigns(RunnersDeskDbContext db)
{
    /// <summary>All designs by name.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<IReadOnlyList<CertificateDesignSummary>> ListAsync(CancellationToken cancellationToken)
    {
        List<CertificateDesign> designs = await db.CertificateDesigns.AsNoTracking()
            .OrderBy(d => d.Name)
            .ThenBy(d => d.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        // Without the files, which can be several megabytes each.
        Dictionary<Guid, bool> isPdf = await db.CertificateBackgrounds
            .ToDictionaryAsync(b => b.DesignId, b => b.IsPdf, cancellationToken).ConfigureAwait(false);
        return [.. designs.Select(design => new CertificateDesignSummary(
            design.Id,
            design.Name,
            design.Template.PageWidth,
            design.Template.PageHeight,
            isPdf.TryGetValue(design.Id, out bool pdf) ? KindOf(pdf) : BackgroundKind.None,
            design.Template.NamesPlace))];
    }

    /// <summary>One design; null if there is none.</summary>
    /// <param name="id">The design.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<CertificateDesignView?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        CertificateDesign? design = await db.CertificateDesigns.AsNoTracking()
            .SingleOrDefaultAsync(d => d.Id == id, cancellationToken).ConfigureAwait(false);
        if (design is null) return null;
        var background = await db.CertificateBackgrounds
            .Where(b => b.DesignId == id)
            .Select(b => new { b.Id, b.IsPdf })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        BackgroundKind kind = background is null ? BackgroundKind.None : KindOf(background.IsPdf);
        return new CertificateDesignView(id, design.Name, design.Template, kind, background?.Id);
    }

    /// <summary>The template of a design; null if there is no such design.</summary>
    /// <param name="id">The design.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task<CertificateTemplate?> FindTemplateAsync(Guid id, CancellationToken cancellationToken) =>
        db.CertificateDesigns.Where(d => d.Id == id).Select(d => d.Template).SingleOrDefaultAsync(cancellationToken);

    /// <summary>The background of a design; null without one.</summary>
    /// <param name="id">The design.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task<CertificateBackground?> FindBackgroundAsync(Guid id, CancellationToken cancellationToken) =>
        db.CertificateBackgrounds.AsNoTracking().SingleOrDefaultAsync(b => b.DesignId == id, cancellationToken);

    /// <summary>Adds a design.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="template">Its fields.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Its id.</returns>
    public async Task<Guid> AddAsync(string name, CertificateTemplate template, CancellationToken cancellationToken)
    {
        CertificateDesign added = new()
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Template = template,
        };
        db.CertificateDesigns.Add(added);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return added.Id;
    }

    /// <summary>Adds the same design once more, with a background of its own, so that one can be changed without the other.</summary>
    /// <param name="id">The design.</param>
    /// <param name="name">Name of the copy.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Id of the copy; null if there is no such design.</returns>
    public async Task<Guid?> CopyAsync(Guid id, string name, CancellationToken cancellationToken)
    {
        if (await FindTemplateAsync(id, cancellationToken).ConfigureAwait(false) is not { } template) return null;
        CertificateBackground? background = await FindBackgroundAsync(id, cancellationToken).ConfigureAwait(false);
        Guid copy = Guid.CreateVersion7();
        db.CertificateDesigns.Add(new CertificateDesign
        {
            Id = copy,
            Name = name,
            Template = template,
        });
        if (background is not null) AddBackground(copy, background.File, background.IsPdf);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return copy;
    }

    /// <summary>Changes name and fields. The size of the page has ways of its own, because it can depend on the background.</summary>
    /// <param name="id">The design.</param>
    /// <param name="name">Its name.</param>
    /// <param name="fields">The texts.</param>
    /// <param name="logo">Where the logo stands; null without it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such design.</returns>
    public async Task<bool> ChangeAsync(
        Guid id, string name, IReadOnlyList<CertificateField> fields, LogoArea? logo, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken).ConfigureAwait(false) is not { } design) return false;
        design.Name = name;
        design.Template = design.Template with { Fields = fields, Logo = logo };
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Gives the page another size and moves the fields along.</summary>
    /// <param name="id">The design.</param>
    /// <param name="width">Width in millimetres.</param>
    /// <param name="height">Height in millimetres.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such design or a PDF decides about its size.</returns>
    public async Task<bool> ResizeAsync(Guid id, double width, double height, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken).ConfigureAwait(false) is not { } design) return false;
        if (await db.CertificateBackgrounds.AnyAsync(b => b.DesignId == id && b.IsPdf, cancellationToken).ConfigureAwait(false)) return false;
        design.Template = design.Template.Resize(width, height);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Replaces the background. A new one brings the size of the page along; without one the page stays as it is.</summary>
    /// <param name="id">The design.</param>
    /// <param name="background">The prepared file; null to remove the old one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such design.</returns>
    public async Task<bool> SetBackgroundAsync(Guid id, CertificatePaper? background, CancellationToken cancellationToken)
    {
        if (await FindAsync(id, cancellationToken).ConfigureAwait(false) is not { } design) return false;
        // Both or nothing; otherwise a failure in between would leave the design without any background.
        IDbContextTransaction all = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (all.ConfigureAwait(false))
        {
            await db.CertificateBackgrounds.Where(b => b.DesignId == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            if (background is not null)
            {
                AddBackground(id, background.File, background.IsPdf);
                design.Template = design.Template.Resize(background.Width, background.Height);
            }
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await all.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        return true;
    }

    /// <summary>Deletes a design with its background. Races that used it go back to the certificate of RunnersDesk.</summary>
    /// <param name="id">The design.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.CertificateDesigns.Where(d => d.Id == id).ExecuteDeleteAsync(cancellationToken);

    /// <summary>Remembers which design a race uses. This changes no result, so it also works after the event was closed.</summary>
    /// <param name="eventId">The event.</param>
    /// <param name="raceId">The race.</param>
    /// <param name="design">The design; null for the one of RunnersDesk.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>False if there is no such race or no such design.</returns>
    public async Task<bool> RememberAsync(Guid eventId, Guid raceId, Guid? design, CancellationToken cancellationToken)
    {
        if (!await db.Races.AnyAsync(r => r.Id == raceId && r.EventId == eventId, cancellationToken).ConfigureAwait(false)) return false;
        if (design is { } wanted && !await db.CertificateDesigns.AnyAsync(d => d.Id == wanted, cancellationToken).ConfigureAwait(false)) return false;

        CertificateChoice? choice = await db.CertificateChoices
            .SingleOrDefaultAsync(c => c.RaceId == raceId, cancellationToken).ConfigureAwait(false);
        if (design is not { } chosen)
        {
            if (choice is not null) db.CertificateChoices.Remove(choice);
        }
        else if (choice is not null)
        {
            choice.DesignId = chosen;
        }
        else
        {
            db.CertificateChoices.Add(new CertificateChoice
            {
                Id = Guid.CreateVersion7(),
                EventId = eventId,
                RaceId = raceId,
                DesignId = chosen,
            });
        }
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private Task<CertificateDesign?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.CertificateDesigns.SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    private void AddBackground(Guid design, byte[] file, bool isPdf) => db.CertificateBackgrounds.Add(new CertificateBackground
    {
        Id = Guid.CreateVersion7(),
        DesignId = design,
        IsPdf = isPdf,
        File = file,
    });

    private static BackgroundKind KindOf(bool isPdf) => isPdf ? BackgroundKind.Pdf : BackgroundKind.Picture;
}

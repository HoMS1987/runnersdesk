using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Tests.Data;

/// <summary>
/// Proves the separation of clubs (ADR 0010) on both databases. No real entity belongs to a club yet, so the tests add
/// one of their own; the rules themselves come from <see cref="RunnersDeskDbContext"/>.
/// </summary>
public sealed class ClubSeparationTests(PostgresServer postgres)
{
    private sealed class Note : IClubOwned
    {
        public Guid Id { get; set; }

        public Guid ClubId { get; set; }

        public required string Text { get; set; }
    }

    private sealed class NotesContext(DbContextOptions<NotesContext> options, CurrentClub club)
        : RunnersDeskDbContext(options, club)
    {
        public DbSet<Note> Notes => Set<Note>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Note>();
            base.OnModelCreating(modelBuilder);
        }
    }

    /// <summary>Two clubs with two notes each.</summary>
    private sealed class Clubs(TestDatabase database) : IDisposable
    {
        public Guid North { get; } = Guid.CreateVersion7();

        public Guid South { get; } = Guid.CreateVersion7();

        public NotesContext Open(Guid? club) =>
            new(database.Options<NotesContext>(), new CurrentClub { ClubId = club });

        public void Dispose() => database.Dispose();
    }

    private async Task<Clubs> CreateAsync(string type)
    {
        Clubs clubs = new(await TestDatabase.CreateAsync(type, postgres));
        await using (NotesContext db = clubs.Open(null))
        {
            await db.Database.EnsureCreatedAsync(Token);
            db.Clubs.AddRange(new Club { Id = clubs.North, Name = "Nord" }, new Club { Id = clubs.South, Name = "Süd" });
            await db.SaveChangesAsync(Token);
        }

        foreach ((Guid club, string[] texts) in new[] { (clubs.North, new[] { "n1", "n2" }), (clubs.South, ["s1", "s2"]) })
        {
            await using NotesContext db = clubs.Open(club);
            db.Notes.AddRange(texts.Select(t => new Note { Text = t }));
            await db.SaveChangesAsync(Token);
        }

        return clubs;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Query_ReturnsOnlyRowsOfCurrentClub(string type)
    {
        using Clubs clubs = await CreateAsync(type);

        await using NotesContext north = clubs.Open(clubs.North);
        await using NotesContext south = clubs.Open(clubs.South);

        (await north.Notes.Select(n => n.Text).ToListAsync(Token)).Should().BeEquivalentTo("n1", "n2");
        (await south.Notes.Select(n => n.Text).ToListAsync(Token)).Should().BeEquivalentTo("s1", "s2");
    }

    // Forgetting to choose a club must show nothing instead of everything.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Query_WithoutCurrentClub_ReturnsNothing(string type)
    {
        using Clubs clubs = await CreateAsync(type);

        await using NotesContext db = clubs.Open(null);

        (await db.Notes.ToListAsync(Token)).Should().BeEmpty();
        (await db.Notes.IgnoreQueryFilters().CountAsync(Token)).Should().Be(4);
    }

    // Bulk commands bypass SaveChanges, so here the filter alone has to protect the other club.
    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task BulkDelete_LeavesOtherClubUntouched(string type)
    {
        using Clubs clubs = await CreateAsync(type);

        await using NotesContext north = clubs.Open(clubs.North);
        await north.Notes.ExecuteDeleteAsync(Token);

        await using NotesContext south = clubs.Open(clubs.South);
        (await north.Notes.CountAsync(Token)).Should().Be(0);
        (await south.Notes.CountAsync(Token)).Should().Be(2);
    }

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Save_NewRow_GetsCurrentClubAndUuidV7(string type)
    {
        using Clubs clubs = await CreateAsync(type);
        await using NotesContext db = clubs.Open(clubs.South);
        Note note = new() { Text = "new" };

        db.Notes.Add(note);
        await db.SaveChangesAsync(Token);

        note.ClubId.Should().Be(clubs.South);
        note.Id.Version.Should().Be(7);
    }

    [Theory]
    [InlineData(DatabaseSetup.Sqlite)]
    [InlineData(DatabaseSetup.Postgres)]
    public async Task Save_WithoutCurrentClub_IsRefused(string type)
    {
        using Clubs clubs = await CreateAsync(type);
        await using NotesContext db = clubs.Open(null);
        db.Notes.Add(new Note { Text = "new", ClubId = clubs.North });

        Func<Task<int>> save = () => db.SaveChangesAsync(Token);

        await save.Should().ThrowAsync<InvalidOperationException>().WithMessage("No current club*");
    }

    /// <summary>Ways to write into another club while working for club North.</summary>
    public enum Attack
    {
        /// <summary>A new row that names the other club.</summary>
        Add,

        /// <summary>A row of the other club, attached by hand and changed.</summary>
        Update,

        /// <summary>A row of the other club, attached by hand and deleted.</summary>
        Delete,

        /// <summary>An own row handed to the other club.</summary>
        GiveAway,

        /// <summary>A row of the other club claimed as an own one.</summary>
        TakeOver,
    }

    public static TheoryData<string, Attack> Attacks()
    {
        TheoryData<string, Attack> data = new();
        foreach (Attack attack in Enum.GetValues<Attack>())
        {
            data.Add(DatabaseSetup.Sqlite, attack);
            data.Add(DatabaseSetup.Postgres, attack);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Attacks))]
    public async Task Save_RowOfOtherClub_IsRefused(string type, Attack attack)
    {
        using Clubs clubs = await CreateAsync(type);
        await using NotesContext db = clubs.Open(clubs.North);
        // Read past the filter, as faulty code could do.
        Note foreign = await db.Notes.IgnoreQueryFilters().FirstAsync(n => n.ClubId == clubs.South, Token);
        Note own = await db.Notes.FirstAsync(Token);
        switch (attack)
        {
            case Attack.Add:
                db.Notes.Add(new Note { Text = "new", ClubId = clubs.South });
                break;
            case Attack.Update:
                foreign.Text = "changed";
                break;
            case Attack.Delete:
                db.Notes.Remove(foreign);
                break;
            case Attack.GiveAway:
                own.ClubId = clubs.South;
                break;
            case Attack.TakeOver:
                foreign.ClubId = clubs.North;
                break;
        }

        Func<Task<int>> save = () => db.SaveChangesAsync(Token);

        await save.Should().ThrowAsync<InvalidOperationException>().WithMessage("*belongs to another club*");
        await using NotesContext south = clubs.Open(clubs.South);
        (await south.Notes.Select(n => n.Text).ToListAsync(Token)).Should().BeEquivalentTo("s1", "s2");
    }
}

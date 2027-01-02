using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Runners;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Data;

/// <summary>
/// The database of RunnersDesk. This type is used with SQLite and owns the SQLite migrations;
/// <see cref="PostgresDbContext"/> is the same model for PostgreSQL with its own migrations (ADR 0003, ADR 0035).
/// </summary>
/// <remarks>Everything except the database setup uses this type, so no other code knows which database runs.</remarks>
public class RunnersDeskDbContext : DbContext
{
    /// <summary>Name of the query filter that hides the rows of other clubs.</summary>
    public const string ClubFilter = "Club";

    private readonly CurrentClub _currentClub;

    /// <summary>Creates the context for SQLite.</summary>
    /// <param name="options">Provider and connection, set up in <see cref="DatabaseSetup"/>.</param>
    /// <param name="currentClub">The club whose rows are visible.</param>
    public RunnersDeskDbContext(DbContextOptions<RunnersDeskDbContext> options, CurrentClub currentClub)
        : this((DbContextOptions)options, currentClub)
    {
    }

    /// <summary>For derived contexts, which bring options of their own type.</summary>
    /// <param name="options">Provider and connection.</param>
    /// <param name="currentClub">The club whose rows are visible.</param>
    protected RunnersDeskDbContext(DbContextOptions options, CurrentClub currentClub)
        : base(options) => _currentClub = currentClub;

    /// <summary>All clubs of this installation; not filtered, see <see cref="Club"/>.</summary>
    public DbSet<Club> Clubs => Set<Club>();

    /// <summary>The logos of the clubs.</summary>
    public DbSet<ClubLogo> ClubLogos => Set<ClubLogo>();

    /// <summary>The age classes the club has made itself. Use <see cref="AgeClassStore"/>.</summary>
    public DbSet<OwnAgeClasses> OwnAgeClasses => Set<OwnAgeClasses>();

    /// <summary>The certificates the club has designed itself. Use <see cref="CertificateDesigns"/>.</summary>
    public DbSet<CertificateDesign> CertificateDesigns => Set<CertificateDesign>();

    /// <summary>Their backgrounds.</summary>
    public DbSet<CertificateBackground> CertificateBackgrounds => Set<CertificateBackground>();

    /// <summary>Which race uses which of them.</summary>
    public DbSet<CertificateChoice> CertificateChoices => Set<CertificateChoice>();

    /// <summary>The people who can sign in.</summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>The ways to open the data key of the club.</summary>
    public DbSet<KeyEnvelope> KeyEnvelopes => Set<KeyEnvelope>();

    /// <summary>The browsers somebody has signed in on.</summary>
    public DbSet<KnownBrowser> KnownBrowsers => Set<KnownBrowser>();

    /// <summary>All recorded timing events. The code only adds rows; it offers no update or delete (Spec 6.3).</summary>
    public DbSet<TimingEvent> Events => Set<TimingEvent>();

    /// <summary>The phones that may send events.</summary>
    public DbSet<DeviceAccess> DeviceAccesses => Set<DeviceAccess>();

    /// <summary>Numbers and names of the devices, also of disconnected ones.</summary>
    public DbSet<Device> Devices => Set<Device>();

    /// <summary>The code for joining; at most one row.</summary>
    public DbSet<JoinCode> JoinCodes => Set<JoinCode>();

    /// <summary>What identifies this database to the phones; exactly one row.</summary>
    public DbSet<Installation> Installations => Set<Installation>();

    /// <summary>Clubs, running groups and teams that runners start for.</summary>
    public DbSet<Team> Teams => Set<Team>();

    /// <summary>All ways to write the names of the teams.</summary>
    public DbSet<TeamSpelling> TeamSpellings => Set<TeamSpelling>();

    /// <summary>Pairs of teams with similar names that are not the same.</summary>
    public DbSet<DifferentTeams> DifferentTeams => Set<DifferentTeams>();

    /// <summary>The runners; names and contact data are encrypted. Use <see cref="RunnerStore"/>.</summary>
    public DbSet<Runner> Runners => Set<Runner>();

    /// <summary>Which runners were deleted.</summary>
    public DbSet<DeletedRunner> DeletedRunners => Set<DeletedRunner>();

    /// <summary>The events of the clubs.</summary>
    public DbSet<RaceEvent> RaceEvents => Set<RaceEvent>();

    /// <summary>The races of the events.</summary>
    public DbSet<Race> Races => Set<Race>();

    /// <summary>Who takes part in which race.</summary>
    public DbSet<RaceEntry> Entries => Set<RaceEntry>();

    /// <summary>Which files with registrations were taken over.</summary>
    public DbSet<RegistrationImport> RegistrationImports => Set<RegistrationImport>();

    /// <summary>Which files with times were taken over.</summary>
    public DbSet<TimeFile> TimeFiles => Set<TimeFile>();

    /// <summary>What those files have changed.</summary>
    public DbSet<TimeChange> TimeChanges => Set<TimeChange>();

    /// <summary>The current club. EF Core reads it for each query, so the filter follows a change.</summary>
    private Guid? CurrentClubId => _currentClub.ClubId;

    /// <inheritdoc />
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardClubRows();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GuardClubRows();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <inheritdoc />
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        // Here and not where the options are made, because backups and restoring make their own.
        optionsBuilder.AddInterceptors(SecureDelete.Instance);
    }

    /// <summary>Describes the tables; changes here need a new migration for each database (see README).</summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<Club>(e =>
        {
            e.Property(x => x.Id).HasValueGenerator<UuidV7Generator>();
            e.Property(x => x.Name).HasMaxLength(Club.NameMaxLength);
            // "#" and six digits.
            e.Property(x => x.MainColor).HasMaxLength(7);
        });

        modelBuilder.Entity<User>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(User.NameMaxLength);
            // Longer than the name: some characters become several when they are made comparable.
            e.Property(x => x.NameKey).HasMaxLength(User.NameMaxLength * 18);
            e.HasIndex(x => new { x.ClubId, x.NameKey }).IsUnique();
        });

        // One envelope of a kind per holder: a second password or recovery key would keep working unnoticed.
        modelBuilder.Entity<KeyEnvelope>(e => e.HasIndex(x => new { x.HolderId, x.Kind }).IsUnique());

        modelBuilder.Entity<KnownBrowser>(e =>
        {
            e.Property(x => x.KeyHash).HasMaxLength(64);
            e.HasIndex(x => x.KeyHash).IsUnique();
        });

        modelBuilder.Entity<TimingEvent>(e =>
        {
            e.ToTable("TimingEvents");
            e.HasKey(x => x.Id);
            // The id comes from the phone; the server never creates one.
            e.Property(x => x.Id).ValueGeneratedNever();
            // Spec 6.3: sequence numbers are unique per device, so a resent event can be recognised and a
            // different event with a used number is refused by the database even if the code above misses it.
            e.HasIndex(x => new { x.DeviceId, x.Seq }).IsUnique();
            // Stored as text ("Tap") so the table stays readable and new values do not depend on enum numbers.
            e.Property(x => x.Type).HasConversion<string>();
        });

        modelBuilder.Entity<DeviceAccess>(e =>
        {
            e.Property(x => x.Id).HasValueGenerator<UuidV7Generator>();
            // Looked up on every request of a phone.
            e.Property(x => x.KeyHash).HasMaxLength(64);
            e.HasIndex(x => x.KeyHash).IsUnique();
            e.HasIndex(x => x.DeviceId);
        });

        modelBuilder.Entity<Device>(e =>
        {
            e.HasKey(x => x.DeviceId);
            e.Property(x => x.DeviceId).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(Device.NameMaxLength);
            // As text, for the same reasons as the type of an event.
            e.Property(x => x.Kind).HasConversion<string>();
        });

        modelBuilder.Entity<JoinCode>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(DeviceAccessStore.CodeLength);
        });

        modelBuilder.Entity<Installation>(e => e.Property(x => x.Id).ValueGeneratedNever());

        ConfigureRunners(modelBuilder);
        ConfigureEvents(modelBuilder);

        // Last, so that it reaches every entity registered above and in derived contexts.
        MethodInfo configure = typeof(RunnersDeskDbContext).GetMethod(
            nameof(ConfigureClubOwned), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        foreach (Type type in modelBuilder.Model.GetEntityTypes().Select(t => t.ClrType)
            .Where(typeof(IClubOwned).IsAssignableFrom).ToList())
        {
            configure.MakeGenericMethod(type).Invoke(this, [modelBuilder]);
        }
    }

    /// <summary>Describes teams and runners.</summary>
    /// <remarks>The links here and below include the club, so that the database itself refuses one to a row of another club.</remarks>
    private static void ConfigureRunners(ModelBuilder modelBuilder)
    {
        // At most one for each club.
        modelBuilder.Entity<ClubLogo>(e => e.HasIndex(x => x.ClubId).IsUnique());

        modelBuilder.Entity<CertificateDesign>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(CertificateDesign.NameMaxLength);
            e.Property(x => x.Template).HasConversion<CertificateTemplateJson>();
        });

        // The choice goes along with the race as well as with the design.
        modelBuilder.Entity<CertificateChoice>(e =>
        {
            e.HasIndex(x => new { x.ClubId, x.RaceId }).IsUnique();
            e.HasOne<Race>()
                .WithMany()
                .HasForeignKey(x => new { x.ClubId, x.EventId, x.RaceId })
                .HasPrincipalKey(x => new { x.ClubId, x.EventId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<CertificateDesign>()
                .WithMany()
                .HasForeignKey(x => new { x.ClubId, x.DesignId })
                .HasPrincipalKey(x => new { x.ClubId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CertificateBackground>(e =>
        {
            e.HasIndex(x => new { x.ClubId, x.DesignId }).IsUnique();
            e.HasOne<CertificateDesign>()
                .WithMany()
                .HasForeignKey(x => new { x.ClubId, x.DesignId })
                .HasPrincipalKey(x => new { x.ClubId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Team>(e => e.Property(x => x.Name).HasMaxLength(Team.NameMaxLength));

        modelBuilder.Entity<TeamSpelling>(e =>
        {
            e.Property(x => x.Text).HasMaxLength(Team.NameMaxLength);
            // Longer than the name: some characters become several when they are made comparable.
            e.Property(x => x.Key).HasMaxLength(Team.NameMaxLength * 18);
            e.HasIndex(x => new { x.ClubId, x.Key }).IsUnique();
            e.HasOne<Team>().WithMany().HasForeignKey(x => new { x.ClubId, x.TeamId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DifferentTeams>(e =>
        {
            e.HasIndex(x => new { x.ClubId, x.FirstId, x.SecondId }).IsUnique();
            e.HasOne<Team>().WithMany().HasForeignKey(x => new { x.ClubId, x.FirstId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Team>().WithMany().HasForeignKey(x => new { x.ClubId, x.SecondId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Runner>(e =>
        {
            // As text, for the same reasons as the type of an event.
            e.Property(x => x.Gender).HasConversion<string>();
            // The database only changes a row that still has the version that was read.
            e.Property(x => x.Version).IsConcurrencyToken();
            // Restrict: a team in use must not take its runners along or leave them without one.
            e.HasOne<Team>().WithMany().HasForeignKey(x => new { x.ClubId, x.TeamId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
    }

    /// <summary>Describes events, races and entries.</summary>
    private static void ConfigureEvents(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OwnAgeClasses>(e => e.Property(x => x.Standard).HasConversion<AgeClassStandardJson>());

        modelBuilder.Entity<RaceEvent>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(RaceEvent.TextMaxLength);
            e.Property(x => x.Location).HasMaxLength(RaceEvent.TextMaxLength);
            e.Property(x => x.State).HasConversion<string>();
            e.Property(x => x.AgeClasses).HasConversion<AgeClassStandardJson>();
        });

        modelBuilder.Entity<Race>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(RaceEvent.TextMaxLength);
            e.Property(x => x.Surface).HasConversion<string>();
            e.Property(x => x.AgeClasses).HasConversion<AgeClassStandardJson>();
            e.ComplexProperty(x => x.Rounding, rounding =>
            {
                rounding.Property(r => r.Mode).HasConversion<string>();
                rounding.Property(r => r.Precision).HasConversion<string>();
            });
            e.HasOne<RaceEvent>().WithMany().HasForeignKey(x => new { x.ClubId, x.EventId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RegistrationImport>(e =>
            e.HasOne<RaceEvent>().WithMany().HasForeignKey(x => new { x.ClubId, x.EventId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Cascade));

        modelBuilder.Entity<RaceEntry>(e =>
        {
            // One number for one entry in the whole event, because all races finish at the same line (A-37). Empty numbers do not count.
            e.HasIndex(x => new { x.EventId, x.Number }).IsUnique();
            e.Property(x => x.Status).HasConversion<string>();
            e.Property(x => x.Gender).HasConversion<string>();
            // One person once per race; twice would take two places. Entries of deleted people have no runner and do not count.
            e.HasIndex(x => new { x.RaceId, x.RunnerId }).IsUnique();
            // With the event, so that an entry can never name one event and a race of another.
            e.HasOne<Race>().WithMany().HasForeignKey(x => new { x.ClubId, x.EventId, x.RaceId }).HasPrincipalKey(x => new { x.ClubId, x.EventId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            // Restrict: only RunnerStore deletes runners, and it also clears year and team here.
            e.HasOne<Runner>().WithMany().HasForeignKey(x => new { x.ClubId, x.RunnerId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Team>().WithMany().HasForeignKey(x => new { x.ClubId, x.TeamId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            // Restrict: emptying the link would also empty the club, which is part of it. RegistrationImports takes the entries away first.
            e.HasOne<RegistrationImport>().WithMany().HasForeignKey(x => new { x.ClubId, x.ImportId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<RegistrationImport>().WithMany().HasForeignKey(x => new { x.ClubId, x.NumberImportId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TimeFile>(e =>
            e.HasOne<RaceEvent>().WithMany().HasForeignKey(x => new { x.ClubId, x.EventId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Cascade));

        modelBuilder.Entity<TimeChange>(e =>
        {
            e.HasOne<TimeFile>().WithMany().HasForeignKey(x => new { x.ClubId, x.FileId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            // Without the entry there is no time to bring back.
            e.HasOne<RaceEntry>().WithMany().HasForeignKey(x => new { x.ClubId, x.EntryId }).HasPrincipalKey(x => new { x.ClubId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>Gives one club-owned entity its key, the link to the club and the filter.</summary>
    private void ConfigureClubOwned<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, IClubOwned =>
        modelBuilder.Entity<TEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasValueGenerator<UuidV7Generator>();
            // Restrict: deleting a club must be a deliberate step that handles its data, not a side effect.
            e.HasOne<Club>().WithMany().HasForeignKey(x => x.ClubId).OnDelete(DeleteBehavior.Restrict);
            // Without a current club the comparison is never true, so forgetting to set it shows nothing.
            e.HasQueryFilter(ClubFilter, x => x.ClubId == CurrentClubId);
        });

    /// <summary>
    /// The query filter covers reading only. This covers writing: new rows get the current club, and rows of another
    /// club are refused, for example when an object was attached by hand.
    /// </summary>
    private void GuardClubRows()
    {
        foreach (EntityEntry<IClubOwned> entry in ChangeTracker.Entries<IClubOwned>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            Guid club = CurrentClubId ?? throw new InvalidOperationException(
                $"No current club is set, so {entry.Metadata.ClrType.Name} cannot be saved.");
            if (entry.State == EntityState.Added && entry.Entity.ClubId == Guid.Empty)
            {
                // Through the entry, so that EF Core knows it at once: the club is part of the links to other rows.
                entry.Property(x => x.ClubId).CurrentValue = club;
            }

            if (entry.Entity.ClubId != club || OriginalClub(entry) != club)
            {
                throw new InvalidOperationException($"{entry.Metadata.ClrType.Name} belongs to another club.");
            }

            if (entry.State != EntityState.Deleted) GuardLengths(entry);
        }
    }

    /// <summary>
    /// PostgreSQL refuses texts that are too long, SQLite takes them. Then the move from a laptop to a server would fail, long after the mistake.
    /// </summary>
    private static void GuardLengths(EntityEntry entry)
    {
        foreach (PropertyEntry property in entry.Properties)
        {
            // The message leaves out the text, because it can end up in a log.
            if (property.CurrentValue is string text && text.Length > property.Metadata.GetMaxLength())
            {
                throw new InvalidOperationException($"{entry.Metadata.ClrType.Name}.{property.Metadata.Name} is longer than {property.Metadata.GetMaxLength()} characters.");
            }
        }
    }

    // A changed row must have belonged to the club before as well; a new row has no earlier owner.
    private static Guid OriginalClub(EntityEntry<IClubOwned> entry) =>
        entry.State == EntityState.Added
            ? entry.Entity.ClubId
            : entry.Property(x => x.ClubId).OriginalValue;
}

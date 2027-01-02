using System.Data.Common;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;
using RunnersDesk.Server.Events;
using RunnersDesk.Server.Settings;
using RunnersDesk.Server.SignIn;
using RunnersDesk.Server.Start;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Backup;

/// <summary>One backup in the list.</summary>
/// <param name="Name">File name; identifies it.</param>
/// <param name="CreatedAt">Unix milliseconds.</param>
/// <param name="Size">Size in bytes.</param>
public sealed record BackupView(string Name, long CreatedAt, long Size);

/// <summary>Answer of GET /api/backups.</summary>
/// <param name="Supported">False with PostgreSQL, which its operator backs up; everything else is empty then.</param>
/// <param name="Backups">All backups, the newest first.</param>
/// <param name="CheckedAt">When the newest backup was last compared with the data, in Unix milliseconds.</param>
/// <param name="Failed">Whether the last attempt failed.</param>
/// <param name="CopiedAt">Last copy to a USB drive in Unix milliseconds; null if there was none.</param>
/// <param name="CopyDue">Whether to remind of a copy to a USB drive.</param>
/// <param name="AtServer">Whether the page is open on the computer the server runs on; only there a USB drive helps.</param>
/// <param name="Drives">USB drives at this computer.</param>
public sealed record BackupOverview(
    bool Supported, IReadOnlyList<BackupView> Backups, long? CheckedAt, bool Failed, long? CopiedAt, bool CopyDue,
    bool AtServer, IReadOnlyList<RemovableDrive> Drives);

/// <summary>Body of POST /api/backups/copy.</summary>
/// <param name="Root">The drive, as in <see cref="BackupOverview.Drives"/>.</param>
public sealed record CopyRequest(string? Root);

/// <summary>Body of POST /api/backups/restore.</summary>
/// <param name="Name">The backup, as in <see cref="BackupOverview.Backups"/>.</param>
public sealed record RestoreRequest(string? Name);

/// <summary>Answer of GET /api/backups/limits: how long and how many backups are kept.</summary>
/// <param name="KeepDays">Days a backup is kept.</param>
/// <param name="MaxMegabytes">Size of all backups together.</param>
/// <param name="KeepDaysLimit">Largest <paramref name="KeepDays"/> that is taken.</param>
/// <param name="MaxMegabytesLimit">Largest <paramref name="MaxMegabytes"/> that is taken.</param>
/// <param name="Fixed">Whether the operator has set a value outside the file, so that the page cannot change it.</param>
public sealed record BackupLimits(int KeepDays, int MaxMegabytes, int KeepDaysLimit, int MaxMegabytesLimit, bool Fixed);

/// <summary>Body of PUT /api/backups/limits.</summary>
/// <param name="KeepDays">As in <see cref="BackupLimits"/>.</param>
/// <param name="MaxMegabytes">As in <see cref="BackupLimits"/>.</param>
public sealed record LimitsRequest(int KeepDays, int MaxMegabytes);

/// <summary>Registers and maps everything around backups (ADR 0041).</summary>
internal static class BackupEndpoints
{
    /// <summary>A copy older than this is due again if something has changed since.</summary>
    public static readonly TimeSpan CopyInterval = TimeSpan.FromDays(30);

    private const string Prefix = "/api/backups";

    /// <summary>Registers the services. With PostgreSQL there are <see cref="PostgresBackups"/> instead of <see cref="Backups"/>.</summary>
    /// <param name="builder">The application builder with all settings loaded.</param>
    /// <param name="dataDirectory">Folder of the database.</param>
    public static void AddBackups(this WebApplicationBuilder builder, string dataDirectory)
    {
        builder.Services.AddSingleton<DatabaseGate>();
        builder.Services.AddSingleton<IRemovableDrives, RemovableDrives>();
        if (DatabaseSetup.IsSqlite(builder.Configuration))
        {
            builder.Services.AddSingleton(services =>
                ActivatorUtilities.CreateInstance<Backups>(services, DatabaseSetup.SqliteFile(dataDirectory)));
            builder.Services.AddSingleton<IRestoresBackups>(services => services.GetRequiredService<Backups>());
            builder.Services.AddHostedService<BackupSchedule>();
        }
        else
        {
            string connection = builder.Configuration[DatabaseSetup.ConnectionKey] ?? "";
            builder.Services.AddSingleton(services => ActivatorUtilities.CreateInstance<PostgresBackups>(services, connection, dataDirectory));
            builder.Services.AddSingleton<IRestoresBackups>(services => services.GetRequiredService<PostgresBackups>());
        }
    }

    /// <summary>Lets requests that use the database wait while it is replaced.</summary>
    /// <remarks>
    /// Left out: the endpoints for backups, because restoring would wait for itself; the hub, whose requests last as long
    /// as the page is open; and the clock, which enters by itself so that the waiting is not measured.
    /// A request has to arrive as a whole before it enters. Otherwise one that is sent slowly, by a bad connection or on
    /// purpose, would keep a backup from being restored.
    /// </remarks>
    public static void UseDatabaseGate(this WebApplication app)
    {
        DatabaseGate gate = app.Services.GetRequiredService<DatabaseGate>();
        app.Use(async (context, next) =>
        {
            PathString path = context.Request.Path;
            if ((!path.StartsWithSegments("/api") && !path.StartsWithSegments("/health/ready"))
                || path.StartsWithSegments(Prefix) || path.StartsWithSegments("/api/clock")
                // Needs no database, but may wait minutes for somebody at the laptop.
                || path.StartsWithSegments(NetworkAccessEndpoints.Path)
                // Needs none either, and a phone with a weak connection takes long to load it.
                || path.StartsWithSegments(AndroidAppEndpoint.Path))
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            await ReceiveAsync(context).ConfigureAwait(false);
            using IDisposable inside = await gate.EnterAsync(context.RequestAborted).ConfigureAwait(false);
            // Both may have taken their time, the body and a restore, which ends every session.
            if (await Access.RefusalAfterWaitingAsync(context).ConfigureAwait(false) is { } status)
            {
                context.Response.StatusCode = status;
                return;
            }

            await next(context).ConfigureAwait(false);
        });
    }

    /// <summary>Reads the body of a request into memory and rewinds it for the endpoint.</summary>
    /// <remarks>Never into a temporary file, as ASP.NET Core does with more than 30 KB: in the container only the folder for the
    /// data can be written to (ADR 0039). The server allows no larger bodies than fit into memory here.</remarks>
    /// <param name="http">The request.</param>
    internal static async Task ReceiveAsync(HttpContext http)
    {
        // Set by the server; without it there is certainly nothing to read, as with every GET.
        if (http.Features.Get<IHttpRequestBodyDetectionFeature>() is { CanHaveBody: false })
        {
            return;
        }

        // The largest body any endpoint behind this takes: a file with registrations. Who may send one was checked before.
        const int largest = UploadedTable.MaxBytes;
        http.Request.EnableBuffering((int)Math.Min(http.Request.ContentLength ?? largest, largest));
        await http.Request.Body.CopyToAsync(Stream.Null, http.RequestAborted).ConfigureAwait(false);
        http.Request.Body.Position = 0;
    }

    /// <summary>Maps the endpoints for the laptop.</summary>
    /// <param name="app">The application.</param>
    /// <param name="settingsFile">The file changed limits are written to.</param>
    public static void MapBackups(this WebApplication app, ResilientTomlConfigurationProvider settingsFile)
    {
        MapLimits(app, settingsFile);
        app.MapGet(Prefix, async (
            HttpContext http, ServerMode mode, IRemovableDrives drives, DatabaseGate gate, RunnersDeskDbContext db, TimeProvider time,
            CancellationToken ct) =>
        {
            if (http.RequestServices.GetService<Backups>() is not { } backups)
            {
                return new BackupOverview(false, [], null, false, null, false, false, []);
            }

            IReadOnlyList<BackupFile> files = backups.List();
            Backups.LastCopy? copy = backups.LastDriveCopy;
            bool atServer = mode.IsAtLaptop(http);
            return new BackupOverview(
                true,
                [.. files.Select(f => new BackupView(f.Name, f.CreatedAt.ToUnixTimeMilliseconds(), f.Size))],
                backups.CheckedAt?.ToUnixTimeMilliseconds(),
                backups.Failed,
                copy?.At.ToUnixTimeMilliseconds(),
                copy is null
                    ? await HasDataAsync(gate, db, ct).ConfigureAwait(false)
                    : files is [BackupFile newest, ..] && newest.CreatedAt > copy.BackupFrom && time.GetUtcNow() - copy.At > CopyInterval,
                atServer,
                atServer ? drives.Find() : []);
        }).AllowSignedIn(Right.SeeBackups, Exemption.Damaged);

        // The current state in any case: whoever asks for a backup wants to see one from now.
        app.MapPost(Prefix, (HttpContext http, ILogger<Backups> logger, CancellationToken ct) =>
            RunAsync(http, logger, BackupLog.Failed, b => b.CreateAsync(onlyIfChanged: false, ct))).AllowSignedIn(Right.ManageBackups);

        // With SQLite the backups in the list are for that.
        app.MapGet(Prefix + "/export", async (HttpContext http, ILogger<PostgresBackups> logger, CancellationToken ct) =>
        {
            if (http.RequestServices.GetService<PostgresBackups>() is not { } postgres)
            {
                return Results.NotFound();
            }

            try
            {
                (string name, Stream content) = await postgres.CreateAsync(ct).ConfigureAwait(false);
                return Results.File(content, "application/gzip", name);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                BackupLog.Failed(logger, e);
                return Results.StatusCode(StatusCodes.Status500InternalServerError);
            }
        }).AllowSignedIn(Right.ManageBackups);

        app.MapGet(Prefix + "/{name}", (string name, HttpContext http) =>
            http.RequestServices.GetService<Backups>()?.Open(name) is { } file
                ? Results.File(file, "application/gzip", name)
                : Results.NotFound()).AllowSignedIn(Right.ManageBackups);

        app.MapPost(Prefix + "/copy", (
            CopyRequest request, HttpContext http, ServerMode mode, IRemovableDrives drives, ILogger<Backups> logger, CancellationToken ct) =>
            // Compared with the drives that are there now, so that nobody can write to another folder.
            mode.IsAtLaptop(http) && drives.Find().Any(d => d.Root == request.Root)
                ? RunAsync(http, logger, BackupLog.CopyFailed, b => b.CopyToDriveAsync(request.Root!, ct))
                : Task.FromResult(Results.NotFound())).AllowSignedIn(Right.ManageBackups);

        app.MapPost(Prefix + "/restore", async (
            RestoreRequest request, HttpContext http, Sessions sessions, IHubContext<TimingHub> hub, ILogger<Backups> logger, CancellationToken ct) =>
        {
            if (http.RequestServices.GetService<Backups>() is not { } backups || backups.Open(request.Name ?? "") is not { } file)
            {
                return Results.NotFound();
            }

            await using (file.ConfigureAwait(false))
            {
                return await RestoreAsync(backups, file, http, sessions, hub, logger, ct).ConfigureAwait(false);
            }
        }).AllowSignedIn(Right.ManageBackups, Exemption.Damaged);

        // PUT, so that a page from elsewhere cannot send it without the browser asking the server first.
        app.MapPut(Prefix + "/restore", async (
            HttpContext http, Visitor visitor, SetupPassword setupPassword, GuessBrake brake, IRestoresBackups backups, Sessions sessions,
            IHubContext<TimingHub> hub, ILogger<Backups> logger, CancellationToken ct) =>
        {
            // Restoring on an empty server takes it over just like setting it up. At a laptop with damaged data there is something, so nobody asks there.
            if (visitor.Session is null && await Access.HasNoDataAsync(http).ConfigureAwait(false)
                && setupPassword.Refusal(Uri.UnescapeDataString(http.Request.Headers[SetupPassword.Header].ToString()), brake, http, visitor) is { } refusal)
            {
                return refusal;
            }

            return await RestoreAsync(backups, http.Request.Body, http, sessions, hub, logger, ct).ConfigureAwait(false);
        })
            // A backup can be larger than the 30 MB a request may have otherwise.
            .WithMetadata(new DisableRequestSizeLimitAttribute())
            // A new laptop starts with the backup of the old one, and a server with the one of the laptop.
            .AllowSignedIn(Right.ManageBackups, Exemption.NoData | Exemption.Damaged);
    }

    private static void MapLimits(WebApplication app, ResilientTomlConfigurationProvider settingsFile)
    {
        IConfigurationRoot configuration = app.Configuration as IConfigurationRoot
            ?? throw new InvalidOperationException("The configuration has no providers.");

        app.MapGet(Prefix + "/limits", () =>
        {
            // A wrong value is logged by the next backup; here only what applies counts.
            BackupSettings current = BackupSettings.Read(configuration, _ => { });
            return new BackupLimits(
                current.KeepDays, current.MaxMegabytes, BackupSettings.KeepDaysLimit, BackupSettings.MaxMegabytesLimit,
                BackupSettings.IsFixed(configuration, settingsFile));
        }).AllowSignedIn(Right.ManageBackups);

        // The new limits apply from the next backup on. Until then somebody who mistyped can correct it.
        app.MapPut(Prefix + "/limits", (LimitsRequest request, HttpContext http, ILogger<Backups> logger) =>
        {
            BackupSettings settings = new(request.KeepDays, request.MaxMegabytes);
            if (http.RequestServices.GetService<Backups>() is null)
            {
                return Results.NotFound();
            }

            if (!settings.IsValid)
            {
                return Results.BadRequest();
            }

            if (BackupSettings.IsFixed(configuration, settingsFile))
            {
                return Results.Conflict(new { Reason = "Fixed" });
            }

            try
            {
                if (!settings.TrySave(settingsFile))
                {
                    return Results.Conflict(new { Reason = "SettingsFile" });
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                BackupLog.LimitsNotSaved(logger, e);
                return Results.StatusCode(StatusCodes.Status500InternalServerError);
            }

            BackupLog.LimitsChanged(logger, settings.KeepDays, settings.MaxMegabytes);
            return Results.NoContent();
        }).AllowSignedIn(Right.ManageBackups);
    }

    // Without devices there is nothing worth a USB drive, and the reminder would greet every new club.
    private static async Task<bool> HasDataAsync(DatabaseGate gate, RunnersDeskDbContext db, CancellationToken cancellationToken)
    {
        using IDisposable inside = await gate.EnterAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Times come from devices, everything typed belongs to an event. Invented data is not worth a reminder.
            return await db.Devices.AnyAsync(cancellationToken).ConfigureAwait(false) || await db.RaceEvents.AnyAsync(e => !e.IsPractice, cancellationToken).ConfigureAwait(false);
        }
        catch (DbException)
        {
            // A damaged database is when the list of backups is needed most, so it must not depend on it.
            return false;
        }
    }

    private static async Task<IResult> RunAsync(
        HttpContext http, ILogger logger, Action<ILogger, Exception> log, Func<Backups, Task> work)
    {
        if (http.RequestServices.GetService<Backups>() is not { } backups)
        {
            return Results.NotFound();
        }

        try
        {
            await work(backups).ConfigureAwait(false);
            return Results.NoContent();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log(logger, e);
            return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    private static async Task<IResult> RestoreAsync(
        IRestoresBackups backups, Stream file, HttpContext http, Sessions sessions, IHubContext<TimingHub> hub, ILogger logger,
        CancellationToken cancellationToken)
    {
        RestoreResult result;
        try
        {
            // The backup has its own users and passwords, and maybe another data key. The sessions end before anybody can use the
            // new database: the rights of a request that waits for it were checked with the old one.
            result = await backups.RestoreAsync(file, () => Access.IsStillAllowedAsync(http), sessions.EndAll, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            BackupLog.RestoreFailed(logger, e);
            return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }

        if (result == RestoreResult.NotAllowed)
        {
            return Results.Unauthorized();
        }

        if (result != RestoreResult.Done)
        {
            return Results.Conflict(new { Reason = result });
        }

        await SignInEndpoints.NotifyAsync(hub, logger).ConfigureAwait(false);
        await DeviceAccessEndpoints.NotifyAsync(hub, logger).ConfigureAwait(false);
        return Results.NoContent();
    }
}

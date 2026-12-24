namespace RunnersDesk.Server.Backup;

/// <summary>Backs up at the start and then every hour if something has changed (A-118).</summary>
/// <param name="backups">Makes the backups.</param>
/// <param name="time">Clock for the interval.</param>
/// <param name="logger">Receives failures.</param>
internal sealed class BackupSchedule(Backups backups, TimeProvider time, ILogger<Backups> logger) : BackgroundService
{
    /// <summary>Time between two runs.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            try
            {
                await backups.CreateAsync(onlyIfChanged: true, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // An exception would stop the whole server. Timing goes on, and the next run tries again.
                BackupLog.Failed(logger, e);
            }

            await Task.Delay(Interval, time, stoppingToken).ConfigureAwait(false);
        }
    }
}

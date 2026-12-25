namespace RunnersDesk.Server.Timing;

/// <summary>One reading of the <see cref="ServerClock"/>.</summary>
/// <param name="Now">Server time as Unix milliseconds.</param>
/// <param name="Base">Which stretch of the clock it belongs to. Only times with the same one can be compared directly.</param>
/// <param name="Timestamp">The monotonic clock at that moment, see <see cref="TimeProvider.GetTimestamp"/>.</param>
internal readonly record struct ServerTime(double Now, Guid Base, long Timestamp);

/// <summary>The clock every recorded time refers to (ADR 0044).</summary>
/// <remarks>
/// The clock of a computer can jump: it gets internet during a race and corrects itself, or somebody sets it. All times after
/// that would be off against those before, without anybody noticing. So the time is read once and then counted on with the
/// monotonic clock. If both have moved apart, by a jump or because the monotonic clock stood still while the computer slept, a
/// new stretch begins, as after a start of the program. The phones store the stretch with every measurement, and
/// <see cref="ClockConversion"/> joins the stretches with those that saw both sides.
/// </remarks>
/// <param name="time">The clocks of the computer.</param>
/// <param name="logger">Log for a jump.</param>
internal sealed class ServerClock(TimeProvider time, ILogger<ServerClock> logger)
{
    /// <summary>How far the two clocks may be apart, in ms. Below it nothing happens, because a correction this small does not
    /// matter for the time of day, and the recorded times do not feel it.</summary>
    private const double ToleranceMs = 1000;

    private readonly Lock _lock = new();

    // The reading the current stretch began with; its time base is empty before the first one.
    private ServerTime _start;

    /// <summary>Reads the clock.</summary>
    public ServerTime Read()
    {
        lock (_lock)
        {
            long timestamp = time.GetTimestamp();
            // Not ToUnixTimeMilliseconds, which cuts off the fraction the formulas of Spec 6.5 profit from.
            double wall = (time.GetUtcNow() - DateTimeOffset.UnixEpoch).TotalMilliseconds;
            double counted = _start.Now + time.GetElapsedTime(_start.Timestamp, timestamp).TotalMilliseconds;
            if (_start.Base != Guid.Empty && Math.Abs(wall - counted) <= ToleranceMs)
            {
                return new(counted, _start.Base, timestamp);
            }

            if (_start.Base != Guid.Empty)
            {
                TimingLog.ClockJumped(logger, Math.Round((wall - counted) / 1000, 1));
            }

            return _start = new(wall, Guid.CreateVersion7(), timestamp);
        }
    }

    /// <summary>The time now in the stretch of an earlier reading, even if another one has begun since.</summary>
    /// <param name="earlier">The earlier reading.</param>
    public double Since(ServerTime earlier) => earlier.Now + time.GetElapsedTime(earlier.Timestamp).TotalMilliseconds;
}

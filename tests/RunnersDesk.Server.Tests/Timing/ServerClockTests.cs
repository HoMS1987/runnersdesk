using Microsoft.Extensions.Logging.Abstractions;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>Proves that the clock for recorded times runs evenly and marks where it could not (ADR 0044).</summary>
public sealed class ServerClockTests
{
    private readonly TwoClocks _time = new();
    private readonly ServerClock _clock;

    public ServerClockTests() => _clock = new(_time, NullLogger<ServerClock>.Instance);

    // The operating system corrects its clock by small steps all the time; two runners would get closer or farther apart.
    [Fact]
    public void Read_SmallCorrection_IsNotFollowed()
    {
        ServerTime first = _clock.Read();
        _time.Pass(TimeSpan.FromSeconds(10));
        _time.Wall += TimeSpan.FromMilliseconds(400);

        ServerTime second = _clock.Read();

        (second.Now - first.Now).Should().BeApproximately(10_000, 0.001);
        second.Base.Should().Be(first.Base);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(-40)]
    public void Read_Jump_BeginsANewStretchWithTheNewTime(int seconds)
    {
        ServerTime first = _clock.Read();
        _time.Pass(TimeSpan.FromSeconds(10));
        _time.Wall += TimeSpan.FromSeconds(seconds);

        ServerTime second = _clock.Read();
        _time.Pass(TimeSpan.FromSeconds(1));
        ServerTime third = _clock.Read();

        second.Base.Should().NotBe(first.Base);
        second.Now.Should().BeApproximately((_time.Wall - TimeSpan.FromSeconds(1) - DateTimeOffset.UnixEpoch).TotalMilliseconds, 0.001);
        third.Base.Should().Be(second.Base, "one jump counts once");
        (third.Now - second.Now).Should().BeApproximately(1000, 0.001);
    }

    // Both times of an answer belong together, whatever happens to the clock while the server works on it.
    [Fact]
    public void Since_JumpInBetween_StaysInTheStretch()
    {
        ServerTime received = _clock.Read();
        _time.Wall += TimeSpan.FromSeconds(40);
        _time.Pass(TimeSpan.FromMilliseconds(3));
        _clock.Read();

        _clock.Since(received).Should().BeApproximately(received.Now + 3, 0.001);
    }

    /// <summary>A computer whose clock can be changed without time passing.</summary>
    private sealed class TwoClocks : TimeProvider
    {
        private long _ticks = 1000;

        public DateTimeOffset Wall { get; set; } = new(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public void Pass(TimeSpan time)
        {
            _ticks += time.Ticks;
            Wall += time;
        }

        public override DateTimeOffset GetUtcNow() => Wall;

        public override long GetTimestamp() => _ticks;
    }
}

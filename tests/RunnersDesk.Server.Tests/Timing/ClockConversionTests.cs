using System.Globalization;
using RunnersDesk.Server.Timing;

namespace RunnersDesk.Server.Tests.Timing;

/// <summary>
/// Proves the tap-to-server-time conversion of Spec 6.5: NTP formulas, nearest-sample choice per time base,
/// wall-clock fallback, per-device isolation and tolerance of malformed samples.
/// </summary>
public sealed class ClockConversionTests
{
    private static readonly Guid DeviceA = Guid.CreateVersion7();
    private static readonly Guid DeviceB = Guid.CreateVersion7();
    private static readonly Guid BaseA = Guid.CreateVersion7();
    private static readonly Guid BaseB = Guid.CreateVersion7();
    private static readonly Guid DeviceC = Guid.CreateVersion7();
    private static readonly Guid BaseC = Guid.CreateVersion7();

    /// <summary>Builds the clock sample payload JSON as the phone sends it.</summary>
    private static string Json(double t0, double t1, double t2, double t3, double w0, double w3) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $$"""{"t0":{{t0}},"t1":{{t1}},"t2":{{t2}},"t3":{{t3}},"w0":{{w0}},"w3":{{w3}}}""");

    /// <summary>A ClockSample event with an arbitrary payload; t3 becomes its monoTs.</summary>
    private static TimingEvent RawSample(
        Guid device, Guid timeBase, long seq, double t3, string? payload, double receivedAt = 0, double wallTs = 0) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            DeviceId = device,
            TimeBase = timeBase,
            Seq = seq,
            Type = TimingEventType.ClockSample,
            MonoTs = t3,
            WallTs = wallTs,
            Payload = payload,
            ReceivedAt = receivedAt,
        };

    /// <summary>
    /// A sample with exactly the given offset, round trip and wall-clock offset: the network delay is symmetric
    /// and the server needs no processing time, so the formulas return the inputs unchanged.
    /// </summary>
    private static TimingEvent Sample(
        Guid device, Guid timeBase, long seq, double t3, double offset, double rtt = 20, double wallOffset = 0,
        double receivedAt = 0, Guid? server = null)
    {
        double t0 = t3 - rtt;
        double t1 = t0 + offset + (rtt / 2);
        double w3 = t1 + (rtt / 2) - wallOffset;
        double w0 = w3 - rtt;
        string payload = Json(t0, t1, t1, t3, w0, w3);
        return RawSample(device, timeBase, seq, t3, server is null ? payload : $"{payload[..^1]},\"serverBase\":\"{server}\"}}", receivedAt, w3);
    }

    /// <summary>A Tap event; ReceivedAt defaults to a fixed value because mostly only the conversion is under test.</summary>
    private static TimingEvent Tap(
        Guid device, Guid timeBase, long seq, double monoTs, double wallTs = 0, double receivedAt = 1) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            DeviceId = device,
            TimeBase = timeBase,
            Seq = seq,
            Type = TimingEventType.Tap,
            MonoTs = monoTs,
            WallTs = wallTs,
            ReceivedAt = receivedAt,
        };

    // Proves the formulas of Spec 6.5 with hand-computed values.
    [Fact]
    public void Offset_And_RoundTrip_FollowNtpFormula()
    {
        TimingEvent sample = RawSample(DeviceA, BaseA, 1, 1030, Json(1000, 6010, 6012, 1030, 0, 0), receivedAt: 5);

        DeviceView device = ClockConversion.Devices([sample]).Single();

        device.LastOffsetMs.Should().Be(4996);
        device.LastRttMs.Should().Be(28);
    }

    // Basic case: server time = tap monoTs + offset of the sample in the same time base.
    [Fact]
    public void Tap_WithSampleOfSameTimeBase_IsExact()
    {
        TimingEvent[] events = new[] { Sample(DeviceA, BaseA, 1, t3: 1500, offset: 5000), Tap(DeviceA, BaseA, 2, 2000) };

        TapView tap = ClockConversion.Convert(events).Single();

        tap.ServerTime.Should().Be(7000);
        tap.Precision.Should().Be(Precision.Exact);
    }

    // Spec 6.1: across devices the converted server time orders the list, within a device seq. Arrival order is
    // wrong when a phone delivers late (it was offline), so device A's earlier tap arrives last.
    [Fact]
    public void Convert_OrdersAcrossDevicesByServerTime_NotByArrival()
    {
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 1000),
            Sample(DeviceB, BaseB, 1, t3: 1000, offset: 0),
            Tap(DeviceA, BaseA, 2, 5000, receivedAt: 9000), // server time 6000, arrived last
            Tap(DeviceB, BaseB, 2, 7000, receivedAt: 7100), // server time 7000
            Tap(DeviceA, BaseA, 3, 5000, receivedAt: 9001), // same server time as seq 2: seq decides
            Tap(DeviceB, BaseB, 3, 8000, receivedAt: 8100), // server time 8000
        };

        IReadOnlyList<TapView> taps = ClockConversion.Convert(events);

        taps.Select(t => (t.DeviceId, t.Seq)).Should().Equal(
            (DeviceB, 3L), (DeviceB, 2L), (DeviceA, 3L), (DeviceA, 2L));
    }

    // A tap without a usable clock has no server time; its arrival time stands in so it is still placed.
    [Fact]
    public void Convert_PlacesUnsyncedTapByArrival()
    {
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 0),
            Tap(DeviceA, BaseA, 2, 5000),                    // server time 5000
            Tap(DeviceB, BaseB, 1, 1, receivedAt: 6000),     // unsynced, arrived at 6000
        };

        IReadOnlyList<TapView> taps = ClockConversion.Convert(events);

        taps.Select(t => t.DeviceId).Should().Equal(DeviceB, DeviceA);
    }

    // Proves the rule "lowest round trip wins" inside the window of nearest samples.
    [Fact]
    public void Tap_PicksSampleWithLowestRoundTripAmongNearest()
    {
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1900, offset: 5000, rtt: 40),
            Sample(DeviceA, BaseA, 2, t3: 1950, offset: 5010, rtt: 10),
            Sample(DeviceA, BaseA, 3, t3: 2100, offset: 5020, rtt: 30),
            Tap(DeviceA, BaseA, 4, 2000),
        };

        ClockConversion.Convert(events).Single().ServerTime.Should().Be(7010);
    }

    // Proves the window limit: a better sample outside the five nearest must not be used.
    [Fact]
    public void Tap_IgnoresSamplesBeyondFiveOnEachSide()
    {
        // Seven samples before the tap; the best one (rtt 1) is the seventh nearest and must not be used.
        List<TimingEvent> samples = Enumerable.Range(1, 7)
            .Select(i => Sample(
                DeviceA, BaseA, i, t3: 100 * i, offset: 5000 + i, rtt: i == 1 ? 1 : 50))
            .ToList();
        List<TimingEvent> events = samples.Append(Tap(DeviceA, BaseA, 8, 1000)).ToList();

        TapView tap = ClockConversion.Convert(events).Single();

        tap.ServerTime.Should().NotBe(1000 + 5001);
        // Nearest five are i=3..7 with equal rtt; the tie goes to the one nearest in monoTs (i=7).
        tap.ServerTime.Should().Be(1000 + 5007);
    }

    // Proves that monotonic offsets of another time base are never mixed in; the wall clock is the fallback.
    [Fact]
    public void Tap_IgnoresSamplesOfOtherTimeBase_FallsBackToWallClock()
    {
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1500, offset: 5000, wallOffset: 300),
            Tap(DeviceA, BaseB, 2, 2000, wallTs: 50_000),
        };

        TapView tap = ClockConversion.Convert(events).Single();

        tap.ServerTime.Should().Be(50_300);
        tap.Precision.Should().Be(Precision.Approximate);
    }

    // No sample at all for the device: no server time can be given.
    [Fact]
    public void Tap_WithoutAnySampleOfDevice_IsUnsynced()
    {
        TapView tap = ClockConversion.Convert([Tap(DeviceA, BaseA, 1, 2000)]).Single();

        tap.ServerTime.Should().BeNull();
        tap.Precision.Should().Be(Precision.Unsynced);
    }

    // Proves that another device with a tempting sample cannot influence this device.
    [Fact]
    public void Tap_UsesOnlySamplesOfItsOwnDevice()
    {
        TimingEvent[] events = new[]
        {
            Sample(DeviceB, BaseA, 1, t3: 1990, offset: 9000, rtt: 1),
            Sample(DeviceA, BaseA, 1, t3: 1500, offset: 5000, rtt: 50),
            Tap(DeviceA, BaseA, 2, 2000),
        };

        ClockConversion.Convert(events).Single().ServerTime.Should().Be(7000);
    }

    // Proves that upload-valid but unusable payloads are skipped and never throw.
    [Fact]
    public void Convert_IgnoresSampleWithMalformedPayload()
    {
        TimingEvent[] events = new[]
        {
            RawSample(DeviceA, BaseA, 1, 1500, """{"t0":"x","t1":1,"t2":1,"t3":1,"w0":1,"w3":1}"""),
            RawSample(DeviceA, BaseA, 2, 1600, "[1,2]"),
            RawSample(DeviceA, BaseA, 3, 1700, "not json"),
            RawSample(DeviceA, BaseA, 4, 1800, """{"t0":1}"""),
            RawSample(DeviceA, BaseA, 5, 1900, "5"),
            Tap(DeviceA, BaseA, 6, 2000),
        };

        TapView tap = ClockConversion.Convert(events).Single();
        DeviceView device = ClockConversion.Devices(events).Single();

        tap.Precision.Should().Be(Precision.Unsynced);
        device.LastOffsetMs.Should().BeNull();
        device.LastRttMs.Should().BeNull();
    }

    // Proves that finite inputs whose derived values overflow are skipped: one such stored event must not
    // make the append-only list unserialisable.
    [Fact]
    public void Convert_IgnoresSampleWhoseValuesOverflow()
    {
        TimingEvent overflow = RawSample(
            DeviceA, BaseA, 1, 1500, Json(-1e308, 1e308, 1e308, 1500, 0, 0), receivedAt: 5);
        TimingEvent[] events = new[] { overflow, Tap(DeviceA, BaseA, 2, 2000) };

        TapView tap = ClockConversion.Convert(events).Single();
        DeviceView device = ClockConversion.Devices(events).Single();

        tap.Precision.Should().Be(Precision.Unsynced);
        tap.ServerTime.Should().BeNull();
        device.LastOffsetMs.Should().BeNull();
        device.LastRttMs.Should().BeNull();
    }

    // Proves that a tap whose converted time would overflow falls back to "no usable sample".
    [Fact]
    public void Convert_TapWhoseServerTimeOverflows_IsUnsynced()
    {
        TimingEvent[] events = new[] { Sample(DeviceA, BaseA, 1, t3: 1500, offset: 1e308), Tap(DeviceA, BaseA, 2, 1.7e308) };

        TapView tap = ClockConversion.Convert(events).Single();

        tap.ServerTime.Should().BeNull();
        tap.Precision.Should().Be(Precision.Unsynced);
    }

    // Proves the device list: tap count excludes samples, "last" means last received, order by device id.
    [Fact]
    public void Devices_CountTapsAndShowLastSample()
    {
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 100, rtt: 10, receivedAt: 10),
            Sample(DeviceA, BaseA, 2, t3: 2000, offset: 200, rtt: 20, receivedAt: 30),
            Sample(DeviceA, BaseA, 3, t3: 3000, offset: 300, rtt: 30, receivedAt: 20),
            Tap(DeviceA, BaseA, 4, 2500),
            Tap(DeviceA, BaseA, 5, 2600),
            Tap(DeviceB, BaseB, 1, 100),
        };

        IReadOnlyList<DeviceView> devices = ClockConversion.Devices(events);

        devices.Select(d => d.DeviceId).Should().Equal(
            new[] { DeviceA, DeviceB }.OrderBy(g => g.ToString(), StringComparer.Ordinal));
        DeviceView a = devices.Single(d => d.DeviceId == DeviceA);
        a.TapCount.Should().Be(2);
        a.LastOffsetMs.Should().Be(200);
        a.LastRttMs.Should().Be(20);
        a.LastContactAt.Should().Be(30, "the sample received last is not the one with the highest number");
        DeviceView b = devices.Single(d => d.DeviceId == DeviceB);
        b.TapCount.Should().Be(1);
        b.LastOffsetMs.Should().BeNull();
    }

    // The clock of the laptop is put 40 s ahead during a race, or another laptop with another clock takes over. Two runners 6 s
    // apart must stay 6 s apart, although the best sample near the second one is already from after the jump.
    [Fact]
    public void Convert_ServerClockJumps_KeepsTheDistances()
    {
        Guid before = Guid.CreateVersion7(), after = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Tap(DeviceA, BaseA, 1, 12_000),
            // Five samples keep the first tap away from those after the jump.
            Sample(DeviceA, BaseA, 2, t3: 13_000, offset: 1000, rtt: 20, receivedAt: 1, server: before),
            Sample(DeviceA, BaseA, 3, t3: 14_000, offset: 1000, rtt: 20, receivedAt: 1, server: before),
            Sample(DeviceA, BaseA, 4, t3: 15_000, offset: 1000, rtt: 20, receivedAt: 1, server: before),
            Sample(DeviceA, BaseA, 5, t3: 16_000, offset: 1000, rtt: 20, receivedAt: 1, server: before),
            Sample(DeviceA, BaseA, 6, t3: 17_000, offset: 1000, rtt: 20, receivedAt: 1, server: before),
            Tap(DeviceA, BaseA, 7, 18_000),
            Sample(DeviceA, BaseA, 8, t3: 20_000, offset: 41_000, rtt: 4, receivedAt: 2, server: after),
            Tap(DeviceA, BaseA, 9, 22_000),
        };

        ClockConversion.Convert(events).Select(t => t.ServerTime).Should().Equal([63_000, 59_000, 53_000], "the last clock counts");
    }

    // A phone that was away when the clock jumped has only seen one side; another phone knows the difference.
    [Fact]
    public void Convert_ServerClockJumps_AnotherPhoneJoinsTheTimes()
    {
        Guid before = Guid.CreateVersion7(), after = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 10_000, offset: 1000, rtt: 400, server: before),
            Sample(DeviceA, BaseA, 2, t3: 20_000, offset: 41_300, rtt: 400, receivedAt: 1, server: after),
            // The same, measured better.
            Sample(DeviceB, BaseB, 1, t3: 500, offset: 100, rtt: 4, server: before),
            Sample(DeviceB, BaseB, 2, t3: 900, offset: 40_100, rtt: 4, receivedAt: 1, server: after),
            Sample(DeviceC, BaseC, 1, t3: 700, offset: 5000, server: before),
            Tap(DeviceC, BaseC, 2, 1000),
        };

        ClockConversion.Convert(events).Single().ServerTime.Should().Be(46_000);
    }

    // Three starts of the program, and no phone has seen the first and the last.
    [Fact]
    public void Convert_ServerStartsTwice_JoinsAllTimes()
    {
        Guid first = Guid.CreateVersion7(), second = Guid.CreateVersion7(), third = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 0, server: first),
            Sample(DeviceA, BaseA, 2, t3: 2000, offset: 10_000, receivedAt: 1, server: second),
            Sample(DeviceB, BaseB, 1, t3: 1000, offset: 500, receivedAt: 1, server: second),
            Sample(DeviceB, BaseB, 2, t3: 2000, offset: -2500, receivedAt: 2, server: third),
            Tap(DeviceA, BaseA, 3, 1100),
        };

        ClockConversion.Convert(events).Single().ServerTime.Should().Be(1100 + 10_000 - 3000);
    }

    // One phone was away before the third start, the other one missed the second.
    [Fact]
    public void Convert_PhonesHaveSeenDifferentStarts_JoinsAllTimes()
    {
        Guid first = Guid.CreateVersion7(), second = Guid.CreateVersion7(), third = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 0, server: first),
            Sample(DeviceA, BaseA, 2, t3: 2000, offset: 10_000, receivedAt: 1, server: second),
            Sample(DeviceB, BaseB, 1, t3: 1000, offset: 500, server: first),
            Sample(DeviceB, BaseB, 2, t3: 2000, offset: 7500, receivedAt: 2, server: third),
            Sample(DeviceC, BaseC, 1, t3: 1000, offset: 90_000, receivedAt: 1, server: second),
            Tap(DeviceC, BaseC, 2, 1100),
        };

        ClockConversion.Convert(events).Single().ServerTime.Should().Be(91_100 - 10_000 + 7000);
    }

    // After a reload without network the time goes by the clock of the phone, but it still has to fit the others.
    [Fact]
    public void Convert_ServerClockJumps_ShiftsApproximateTimesToo()
    {
        Guid before = Guid.CreateVersion7(), after = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Tap(DeviceB, BaseC, 1, 50, wallTs: 5000),
            Sample(DeviceB, BaseB, 2, t3: 1000, offset: 0, wallOffset: 300, server: before),
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 0, server: before),
            Sample(DeviceA, BaseA, 2, t3: 2000, offset: 40_000, receivedAt: 1, server: after),
        };

        TapView tap = ClockConversion.Convert(events).Single();

        tap.ServerTime.Should().Be(45_300);
        tap.Precision.Should().Be(Precision.Approximate);
    }

    // The clocks of phone and laptop drift apart. After three hours without a measurement that is half a second, however good the
    // Wi-Fi was, so the phone that was there around the jump knows better.
    [Fact]
    public void Convert_PhoneAwayForHoursAroundTheJump_LeavesItToTheOneThatWasThere()
    {
        Guid before = Guid.CreateVersion7(), after = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 0, offset: 1000, rtt: 4, server: before),
            Sample(DeviceA, BaseA, 2, t3: 10_800_000, offset: 41_540, rtt: 4, receivedAt: 1, server: after),
            Sample(DeviceB, BaseB, 1, t3: 990_000, offset: 100, rtt: 20, server: before),
            Sample(DeviceB, BaseB, 2, t3: 1_010_000, offset: 40_100, rtt: 20, receivedAt: 1, server: after),
            Sample(DeviceC, BaseC, 1, t3: 700, offset: 5000, server: before),
            Tap(DeviceC, BaseC, 2, 1000),
        };

        ClockConversion.Convert(events).Single().ServerTime.Should().Be(46_000);
    }

    // The same within one phone: the measurement with the shortest round trip can be the one from long before.
    [Fact]
    public void Convert_BestMeasurementLongBeforeTheJump_TakesTheOneNextToIt()
    {
        Guid before = Guid.CreateVersion7(), after = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 0, offset: 460, rtt: 4, server: before),
            Sample(DeviceA, BaseA, 2, t3: 10_790_000, offset: 1000, rtt: 20, server: before),
            Sample(DeviceA, BaseA, 3, t3: 10_810_000, offset: 41_000, rtt: 20, receivedAt: 1, server: after),
            Sample(DeviceC, BaseC, 1, t3: 700, offset: 5000, server: before),
            Tap(DeviceC, BaseC, 2, 1000),
        };

        ClockConversion.Convert(events).Single().ServerTime.Should().Be(46_000);
    }

    // After the jump as well: the first measurement right after it can be a bad one, and the best one can come hours later.
    [Fact]
    public void Convert_SeveralMeasurementsAfterTheJump_TakesTheMostExactOne()
    {
        Guid before = Guid.CreateVersion7(), after = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 0, offset: 1000, rtt: 20, server: before),
            Sample(DeviceA, BaseA, 2, t3: 10_000, offset: 41_300, rtt: 700, receivedAt: 1, server: after),
            Sample(DeviceA, BaseA, 3, t3: 20_000, offset: 41_000, rtt: 20, receivedAt: 2, server: after),
            Sample(DeviceA, BaseA, 4, t3: 10_820_000, offset: 41_540, rtt: 4, receivedAt: 3, server: after),
            Sample(DeviceC, BaseC, 1, t3: 700, offset: 5000, server: before),
            Tap(DeviceC, BaseC, 2, 1000),
        };

        ClockConversion.Convert(events).Single().ServerTime.Should().Be(46_000);
    }

    // The spare laptop took over for two hours, then the first one came back, still running.
    [Fact]
    public void Convert_BackToTheFirstLaptop_MeasuresAtBothChanges()
    {
        Guid laptop = Guid.CreateVersion7(), spare = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 0, offset: 1000, receivedAt: 1, server: laptop),
            Sample(DeviceA, BaseA, 2, t3: 10_000, offset: 61_000, receivedAt: 2, server: spare),
            Tap(DeviceA, BaseA, 3, 11_000),
            Sample(DeviceA, BaseA, 4, t3: 7_200_000, offset: 61_000, receivedAt: 3, server: spare),
            Sample(DeviceA, BaseA, 5, t3: 7_210_000, offset: 1360, receivedAt: 4, server: laptop),
            Sample(DeviceA, BaseA, 6, t3: 7_220_000, offset: 1360, rtt: 2, receivedAt: 5, server: laptop),
        };

        // The spare laptop has lost 360 ms on the first one in between. The second change was measured better, so it counts.
        ClockConversion.Convert(events).Single().ServerTime.Should().Be(12_360);
    }

    // ReceivedAt comes from the clock that was wrong, so it cannot tell which stretch is the newest one.
    [Fact]
    public void Convert_ClockWasAheadForAWhile_GoesByTheStretchThatRunsNow()
    {
        Guid first = Guid.CreateVersion7(), ahead = Guid.CreateVersion7(), now = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 0, receivedAt: 1000, server: first),
            Sample(DeviceA, BaseA, 2, t3: 2000, offset: 3_600_000, receivedAt: 3_602_000, server: ahead),
            Sample(DeviceB, BaseB, 1, t3: 1000, offset: 0, receivedAt: 1000, server: first),
            Sample(DeviceB, BaseB, 2, t3: 3000, offset: 50, receivedAt: 3050, server: now),
            Tap(DeviceA, BaseA, 3, 1500),
        };

        ClockConversion.Convert(events, now).Single().ServerTime.Should().Be(1550);
    }

    // An older version does not tell the stretch, so nothing says on which side of the jump it has measured.
    [Fact]
    public void Convert_ServerClockJumps_TimesOfAnOlderVersionAreNotCalledExact()
    {
        Guid before = Guid.CreateVersion7(), after = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 0, server: before),
            Tap(DeviceA, BaseA, 2, 1100),
            Sample(DeviceA, BaseA, 3, t3: 2000, offset: 40_000, receivedAt: 1, server: after),
            Sample(DeviceB, BaseB, 1, t3: 1000, offset: 0),
            Tap(DeviceB, BaseB, 2, 1000),
        };

        ClockConversion.Convert(events).Select(t => (t.DeviceId, t.Precision)).Should().BeEquivalentTo(
            [(DeviceA, Precision.Exact), (DeviceB, Precision.Approximate)]);
    }

    // After a normal restart the clock fits, so there is nothing to warn about.
    [Fact]
    public void Convert_ServerStartsAgain_TimesOfAnOlderVersionStayExact()
    {
        Guid before = Guid.CreateVersion7(), after = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 0, server: before),
            Sample(DeviceA, BaseA, 2, t3: 2000, offset: 12, receivedAt: 1, server: after),
            Sample(DeviceB, BaseB, 1, t3: 1000, offset: 0),
            Tap(DeviceB, BaseB, 2, 1000),
        };

        ClockConversion.Convert(events).Single().Precision.Should().Be(Precision.Exact);
    }

    // A number that is not finite would break the answer with the whole list, and the measurement stays stored for ever.
    [Fact]
    public void Convert_HugeShift_KeepsEveryNumberFinite()
    {
        Guid before = Guid.CreateVersion7(), after = Guid.CreateVersion7();
        TimingEvent[] events = new[]
        {
            RawSample(DeviceA, BaseA, 1, 0, $$"""{"t0":0,"t1":-8e307,"t2":-8e307,"t3":0,"w0":0,"w3":0,"serverBase":"{{before}}"}"""),
            RawSample(DeviceA, BaseA, 2, 1, $$"""{"t0":0,"t1":8e307,"t2":8e307,"t3":0,"w0":0,"w3":0,"serverBase":"{{after}}"}""", receivedAt: 1),
            RawSample(DeviceC, BaseC, 1, 0, $$"""{"t0":0,"t1":8e307,"t2":8e307,"t3":0,"w0":0,"w3":0,"serverBase":"{{before}}"}"""),
            Tap(DeviceC, BaseC, 2, 5),
        };

        ClockConversion.Devices(events).Should().OnlyContain(d => double.IsFinite(d.LastOffsetMs ?? 0) && double.IsFinite(d.LastRttMs ?? 0));
        ClockConversion.Convert(events).Should().OnlyContain(t => double.IsFinite(t.ServerTime ?? 0));
    }

    // Two race days: no phone was on all the time, so nothing tells how the clocks differ, and each day keeps its own.
    [Fact]
    public void Convert_StretchesNoPhoneHasSeenBothOf_StayAsTheyAre()
    {
        TimingEvent[] events = new[]
        {
            Sample(DeviceA, BaseA, 1, t3: 1000, offset: 0, server: Guid.CreateVersion7()),
            Tap(DeviceA, BaseA, 2, 1100),
            Sample(DeviceA, BaseB, 3, t3: 1000, offset: 90_000, receivedAt: 1, server: Guid.CreateVersion7()),
            Tap(DeviceA, BaseB, 4, 1100),
        };

        ClockConversion.Convert(events).Select(t => t.ServerTime).Should().Equal(91_100, 1100);
    }
}

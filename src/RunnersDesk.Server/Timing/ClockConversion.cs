using System.Text.Json;

namespace RunnersDesk.Server.Timing;

/// <summary>
/// Converts the phones' tap times to server time using their clock samples.
/// </summary>
/// <remarks>
/// Spec 6.5. A pure function over the stored events: no database, no clock, so it can be tested with plain
/// objects and re-run whenever new samples arrive.
/// </remarks>
public static class ClockConversion
{
    /// <summary>How many samples on each side of a tap are considered (Spec 6.5).</summary>
    private const int SamplesPerSide = 5;

    /// <summary>How fast two clocks move apart at most, per ms: 100 millionths. An assumption with some reserve, not measured on
    /// phones.</summary>
    private const double Drift = 0.0001;

    /// <summary>From this shift on in ms, a measurement of an unknown stretch no longer counts as exact. Less than anybody notices
    /// when timing by hand.</summary>
    private const double UnknownStretchToleranceMs = 100;

    /// <summary>One usable clock sample with its derived values.</summary>
    /// <param name="Event">The stored ClockSample event (its MonoTs is t3, its WallTs is w3).</param>
    /// <param name="OffsetMs">Server time minus phone monotonic time.</param>
    /// <param name="RttMs">Network round trip without the server's processing time.</param>
    /// <param name="WallOffsetMs">Server time minus phone wall-clock time.</param>
    /// <param name="ServerBase">Stretch of the server clock it was measured with; null from a version that did not know any.</param>
    /// <param name="IsDoubtful">Whether the server clock has jumped and nobody knows on which side this was measured.</param>
    private sealed record Sample(
        TimingEvent Event, double OffsetMs, double RttMs, double WallOffsetMs, Guid? ServerBase, bool IsDoubtful = false);

    /// <summary>The samples of one phone, prepared for looking up many taps.</summary>
    /// <param name="samples">Its usable samples in any order.</param>
    private sealed class DeviceSamples(IEnumerable<Sample> samples)
    {
        /// <summary>For a phone without any.</summary>
        public static DeviceSamples None { get; } = new([]);

        /// <summary>All of them.</summary>
        public IReadOnlyList<Sample> All { get; } = [.. samples];

        /// <summary>Those of each time base, the earliest first. MonoTs of different time bases cannot be compared.</summary>
        public Dictionary<Guid, Sample[]> ByTimeBase => field ??= All
            .GroupBy(s => s.Event.TimeBase)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.Event.MonoTs).ToArray());
    }

    /// <summary>What the samples of one phone tell about two stretches of the server clock.</summary>
    /// <param name="Earlier">The stretch the phone saw first.</param>
    /// <param name="Later">The stretch after it.</param>
    /// <param name="ShiftMs">What a time of the earlier one needs to become a time of the later one.</param>
    /// <param name="ErrorMs">Largest error of that, from the round trips and the time between the two measurements.</param>
    private sealed record Link(Guid Earlier, Guid Later, double ShiftMs, double ErrorMs);

    /// <summary>Builds the tap list, newest first, with server time and precision per tap.</summary>
    /// <param name="events">All stored events of all devices.</param>
    /// <param name="current">The stretch the server clock is in now; all times that can be joined with it are told in it.</param>
    /// <returns>
    /// One view per Tap event, newest first. Across devices the converted server time orders the list (the arrival
    /// time stands in for a tap without one); within a device <c>Seq</c> decides (Spec 6.1). Never ordered by the
    /// phone-made id, whose timestamp comes from a clock that can be wrong.
    /// </returns>
    public static IReadOnlyList<TapView> Convert(IReadOnlyList<TimingEvent> events, Guid? current = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        // Prepared once for each phone. The live list asks every second, and a phone measures its clock thousands of times on race day.
        Dictionary<Guid, DeviceSamples> samplesByDevice = ParseSamples(events, current)
            .GroupBy(s => s.Event.DeviceId)
            .ToDictionary(g => g.Key, g => new DeviceSamples(g));
        return events
            .Where(e => e.Type == TimingEventType.Tap)
            .Select(tap => ToView(tap, samplesByDevice.GetValueOrDefault(tap.DeviceId) ?? DeviceSamples.None))
            // WHY: arrival order is wrong for a phone that delivers late after being offline. The device id is a
            // stable tiebreak between devices; seq orders the taps of one device with equal server time.
            .OrderByDescending(v => v.ServerTime ?? v.ReceivedAt).ThenBy(v => v.DeviceId).ThenByDescending(v => v.Seq)
            .ToList();
    }

    /// <summary>Lists every device that sent at least one event, with its tap count and latest clock sample.</summary>
    /// <param name="events">All stored events of all devices.</param>
    /// <param name="current">As for <see cref="Convert"/>.</param>
    /// <returns>One view per device, ordered by the device id as a string.</returns>
    public static IReadOnlyList<DeviceView> Devices(IReadOnlyList<TimingEvent> events, Guid? current = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        ILookup<Guid, Sample> samplesByDevice = ParseSamples(events, current).ToLookup(s => s.Event.DeviceId);
        return events
            .Select(e => e.DeviceId).Distinct()
            .OrderBy(d => d.ToString(), StringComparer.Ordinal)
            .Select(device =>
            {
                // "Last" means last received, not highest monoTs: monoTs of different time bases is not comparable.
                Sample? last = samplesByDevice[device]
                    .OrderByDescending(s => s.Event.ReceivedAt).ThenByDescending(s => s.Event.Seq)
                    .FirstOrDefault();
                int taps = events.Count(e => e.DeviceId == device && e.Type == TimingEventType.Tap);
                return new DeviceView(
                    device, taps, last?.OffsetMs, last?.RttMs, events.Where(e => e.DeviceId == device).Max(e => e.ReceivedAt));
            })
            .ToList();
    }

    /// <summary>Converts one tap and wraps the result with the tap's own fields.</summary>
    private static TapView ToView(TimingEvent tap, DeviceSamples deviceSamples)
    {
        (double? serverTime, Precision precision) = ConvertTap(tap, deviceSamples);
        return new TapView(tap.Id, tap.DeviceId, tap.Seq, tap.WallTs, tap.ReceivedAt, serverTime, precision);
    }

    /// <summary>Chooses the conversion route for one tap: same time base, else wall clock, else none.</summary>
    /// <param name="tap">The tap to convert.</param>
    /// <param name="deviceSamples">Usable samples of the tap's device.</param>
    /// <returns>The server time in Unix milliseconds (null if unsynced) and how precise it is.</returns>
    private static (double? ServerTime, Precision Precision) ConvertTap(TimingEvent tap, DeviceSamples deviceSamples)
    {
        if (deviceSamples.ByTimeBase.TryGetValue(tap.TimeBase, out Sample[]? sameBase))
        {
            // Spec 6.5: offset = server time minus phone monotonic time, valid within one time base.
            Sample best = PickBestNear(sameBase, tap.MonoTs);
            double exact = tap.MonoTs + best.OffsetMs;
            // WHY: adding a huge tap time to a huge offset can overflow; treat that as "no usable sample".
            if (double.IsFinite(exact))
            {
                return (exact, best.IsDoubtful ? Precision.Approximate : Precision.Exact);
            }
        }

        if (deviceSamples.All.Count > 0 && sameBase is null)
        {
            // WHY: the monotonic clock restarted (new time base), so only the wall clock links tap and sample.
            // The wall clock can jump (user, NTP, time zone), so the result is only approximate.
            // Nearest in wall-clock time, because monoTs of another time base cannot be compared.
            Sample nearest = deviceSamples.All.MinBy(s => Math.Abs(s.Event.WallTs - tap.WallTs))!;
            double approximate = tap.WallTs + nearest.WallOffsetMs;
            if (double.IsFinite(approximate))
            {
                return (approximate, Precision.Approximate);
            }
        }

        return (null, Precision.Unsynced);
    }

    /// <summary>
    /// Takes up to five samples at or before and up to five after the tap, and among them the one with the
    /// lowest round trip.
    /// </summary>
    /// <remarks>
    /// Spec 6.5. A short round trip bounds the error of the offset estimate, so it beats mere closeness in time;
    /// the window keeps the offset from drifting far from the moment of the tap. Ties go to the sample nearest
    /// in monoTs.
    /// </remarks>
    /// <param name="sameBase">Samples of one time base, the earliest first.</param>
    /// <param name="monoTs">The tap on the same clock.</param>
    private static Sample PickBestNear(Sample[] sameBase, double monoTs)
    {
        int firstAfter = CountUpTo(sameBase, monoTs);
        int from = Math.Max(0, firstAfter - SamplesPerSide);
        int to = Math.Min(sameBase.Length, firstAfter + SamplesPerSide);
        return sameBase[from..to]
            .OrderBy(s => s.RttMs)
            .ThenBy(s => Math.Abs(s.Event.MonoTs - monoTs))
            .First();
    }

    /// <summary>How many samples were taken at or before a moment. Halves the range in every step instead of looking at each one.</summary>
    /// <param name="sorted">The samples, the earliest first.</param>
    /// <param name="monoTs">The moment.</param>
    private static int CountUpTo(Sample[] sorted, double monoTs)
    {
        int low = 0;
        int high = sorted.Length;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (sorted[middle].Event.MonoTs <= monoTs)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    /// <summary>All ClockSample events that hold a usable payload; unusable ones are dropped silently. Samples of different
    /// stretches of the server clock are brought to the same one where that is possible.</summary>
    private static List<Sample> ParseSamples(IReadOnlyList<TimingEvent> events, Guid? current)
    {
        // OfType removes the nulls that TryParse returns for malformed samples.
        List<Sample> samples = events.Where(e => e.Type == TimingEventType.ClockSample).Select(TryParse).OfType<Sample>().ToList();
        Dictionary<Guid, double> shifts = ShiftsBetweenStretches(samples, current);
        bool hasJumped = shifts.Values.Any(s => Math.Abs(s) > UnknownStretchToleranceMs);
        return shifts.Count == 0 ? samples : samples.ConvertAll(s =>
            s.ServerBase is not { } stretch ? s with { IsDoubtful = hasJumped }
            : shifts.TryGetValue(stretch, out double shift) ? Shift(s, shift) : s);
    }

    /// <summary>Moves a sample to another stretch; one with values so large that this overflows stays, see <see cref="TryParse"/>.</summary>
    private static Sample Shift(Sample sample, double shift)
    {
        double offset = sample.OffsetMs + shift, wallOffset = sample.WallOffsetMs + shift;
        return double.IsFinite(offset) && double.IsFinite(wallOffset) ? sample with { OffsetMs = offset, WallOffsetMs = wallOffset } : sample;
    }

    /// <summary>What the times of each stretch of the server clock need to fit the last one they are linked to (ADR 0044).</summary>
    /// <remarks>
    /// The clock of a phone runs on while the one of the server jumps, or while another laptop takes over. So a phone that has
    /// measured before and after knows the difference. Stretches without such a phone, for example those of two race days, stay
    /// as they are. The last stretch counts because a clock is mostly changed to put it right. Only the running server knows for
    /// sure which one that is: the arrival times come from the clock that has jumped.
    /// </remarks>
    /// <returns>The shift in ms per stretch; those that need none may be missing.</returns>
    private static Dictionary<Guid, double> ShiftsBetweenStretches(List<Sample> samples, Guid? current)
    {
        List<Link> links = samples.Where(s => s.ServerBase is not null).GroupBy(s => (s.Event.DeviceId, s.Event.TimeBase))
            .SelectMany(LinksOfPhone).ToList();
        Dictionary<Guid, double> shifts = new();
        if (links.Count == 0)
        {
            return shifts;
        }

        Dictionary<Guid, double> lastSeen = samples.Where(s => s.ServerBase is not null).GroupBy(s => s.ServerBase!.Value)
            .ToDictionary(g => g.Key, g => g.Max(s => s.Event.ReceivedAt));
        // First the current stretch, then those nothing follows, the one heard of last before the others. So each group begins with
        // its last one.
        foreach (Guid last in lastSeen.Keys.OrderBy(b => b != current).ThenBy(b => links.Any(l => l.Earlier == b)).ThenByDescending(b => lastSeen[b]).ThenBy(b => b))
        {
            // Always goes on with the most exact way, so that a phone with bad Wi-Fi does not decide if there is a better one.
            PriorityQueue<(Guid Stretch, double ShiftMs), double> open = new([((last, 0), 0)]);
            while (open.TryDequeue(out (Guid Stretch, double ShiftMs) next, out double error))
            {
                if (!shifts.TryAdd(next.Stretch, next.ShiftMs))
                {
                    continue;
                }

                foreach (Link link in links)
                {
                    if (link.Later == next.Stretch)
                    {
                        open.Enqueue((link.Earlier, next.ShiftMs + link.ShiftMs), error + link.ErrorMs);
                    }
                    else if (link.Earlier == next.Stretch)
                    {
                        open.Enqueue((link.Later, next.ShiftMs - link.ShiftMs), error + link.ErrorMs);
                    }
                }
            }
        }

        return shifts;
    }

    /// <summary>The links between the stretches of the server clock that one phone has seen without its own clock stopping.</summary>
    private static IEnumerable<Link> LinksOfPhone(IEnumerable<Sample> sameBase)
    {
        // Not grouped by stretch: when a spare laptop hands back to the first one, that stretch goes on, and there are two changes.
        List<List<Sample>> runs = new();
        foreach (Sample sample in sameBase.OrderBy(s => s.Event.MonoTs).ThenBy(s => s.Event.Seq))
        {
            if (runs is [.., List<Sample> current] && current[0].ServerBase == sample.ServerBase)
            {
                current.Add(sample);
            }
            else
            {
                runs.Add([sample]);
            }
        }

        for (int i = 1; i < runs.Count; i++)
        {
            Link? link = runs[i - 1].TakeLast(SamplesPerSide)
                .SelectMany(_ => runs[i].Take(SamplesPerSide), ToLink)
                .Where(l => double.IsFinite(l.ShiftMs)).MinBy(l => l.ErrorMs);
            if (link is not null)
            {
                yield return link;
            }
        }
    }

    /// <summary>What two measurements of one phone tell about the change between them.</summary>
    /// <remarks>Between the two the phone relies on its own clock, which does not run exactly like the one of the server. A good
    /// measurement from hours before is therefore worse than a fair one from right before.</remarks>
    private static Link ToLink(Sample before, Sample after) => new(
        before.ServerBase!.Value, after.ServerBase!.Value, after.OffsetMs - before.OffsetMs,
        Math.Abs(before.RttMs) + Math.Abs(after.RttMs) + ((after.Event.MonoTs - before.Event.MonoTs) * Drift));

    /// <summary>
    /// Derives offset, round trip and wall-clock offset from the sample payload (formulas of Spec 6.5).
    /// </summary>
    /// <returns>The sample, or null if the payload does not hold finite numbers t0, t1, t2, t3, w0, w3.</returns>
    /// <remarks>
    /// Upload validation only checks that a payload exists, so a malformed one must be skipped here instead of
    /// breaking the whole list.
    /// </remarks>
    private static Sample? TryParse(TimingEvent e)
    {
        if (e.Payload is null)
        {
            return null;
        }

        try
        {
            // Payload is stored as received, so it can be anything the phone sent; parse defensively.
            using JsonDocument doc = JsonDocument.Parse(e.Payload);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !TryGet(root, "t0", out double t0) || !TryGet(root, "t1", out double t1)
                || !TryGet(root, "t2", out double t2) || !TryGet(root, "t3", out double t3)
                || !TryGet(root, "w0", out double w0) || !TryGet(root, "w3", out double w3))
            {
                return null;
            }

            // NTP: averaging both directions cancels a symmetric network delay.
            double offset = ((t1 - t0) + (t2 - t3)) / 2;
            // Round trip minus the time the server spent between receiving and answering.
            double rtt = (t3 - t0) - (t2 - t1);
            double wallOffset = ((t1 - w0) + (t2 - w3)) / 2;
            // WHY: finite inputs can still overflow in the sums above (e.g. -1e308 and 1e308). A non-finite value
            // would make JSON serialisation of the whole list fail and the append-only store keeps the event
            // forever, so such a sample counts as malformed.
            return double.IsFinite(offset) && double.IsFinite(rtt) && double.IsFinite(wallOffset)
                ? new Sample(e, offset, rtt, wallOffset, StretchOf(root))
                : null;
        }
        catch (JsonException)
        {
            // Not valid JSON: skip the sample, see the remarks above.
            return null;
        }
    }

    /// <summary>Reads the stretch of the server clock; null if the phone or the server did not know any yet.</summary>
    private static Guid? StretchOf(JsonElement root) =>
        root.TryGetProperty("serverBase", out JsonElement p) && p.ValueKind == JsonValueKind.String && p.TryGetGuid(out Guid stretch) ? stretch : null;

    /// <summary>Reads a finite number from a JSON property; false if it is missing, not a number or not finite.</summary>
    private static bool TryGet(JsonElement root, string name, out double value)
    {
        value = 0;
        return root.TryGetProperty(name, out JsonElement p)
            && p.ValueKind == JsonValueKind.Number
            && p.TryGetDouble(out value)
            && double.IsFinite(value);
    }
}

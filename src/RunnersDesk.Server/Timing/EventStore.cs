using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RunnersDesk.Server.Data;

namespace RunnersDesk.Server.Timing;

/// <summary>An event as sent by the phone. Fields are lenient so one malformed entry never fails the request.</summary>
/// <remarks>
/// Numbers are <see cref="JsonElement"/> so that a string or a fraction where a number is expected can be rejected
/// for that event alone instead of failing deserialisation of the whole upload. Spec 6.3 asks for per-event rejection.
/// </remarks>
/// <param name="Id">UUID v7 created on the phone.</param>
/// <param name="DeviceId">UUID of the phone.</param>
/// <param name="TimeBase">UUID of the page load; scopes <paramref name="MonoTs"/>.</param>
/// <param name="Seq">Per-device counter, an integer of at least 1.</param>
/// <param name="Type">Name of a <see cref="TimingEventType"/>.</param>
/// <param name="MonoTs">Monotonic phone time in milliseconds.</param>
/// <param name="WallTs">Phone wall-clock time in milliseconds.</param>
/// <param name="Payload">The clock sample for <c>ClockSample</c>, otherwise null.</param>
public sealed record TimingEventDto(
    string? Id,
    string? DeviceId,
    string? TimeBase,
    JsonElement? Seq,
    string? Type,
    JsonElement? MonoTs,
    JsonElement? WallTs,
    JsonElement? Payload);

/// <summary>An event the server did not store, with the reason the phone gets back.</summary>
/// <param name="Id">The id text exactly as the phone sent it, even if malformed; null only when the entry or its id is absent.</param>
/// <param name="Reason">Either <see cref="EventStore.Invalid"/> or <see cref="EventStore.Conflict"/>.</param>
/// <param name="NextSeq">Set if only the number of the event is taken: the lowest free one of this phone. The phone then sends
/// the event again with a new number.</param>
public sealed record Rejection(string? Id, string Reason, long? NextSeq = null);

/// <summary>Answer to an upload: which events are safely stored and which were refused.</summary>
/// <param name="Stored">Ids of events that are in the database, including ones that were already there.</param>
/// <param name="Rejected">Events that were refused, each with a reason.</param>
/// <param name="Added">
/// How many events this upload newly inserted. Resent events that were already stored are in
/// <paramref name="Stored"/> but not counted here; it drives the live-list notification (Spec 6.4) and is not
/// part of the HTTP answer.
/// </param>
public sealed record UploadResult(IReadOnlyList<string> Stored, IReadOnlyList<Rejection> Rejected, int Added);

/// <summary>Append-only event storage. Uploading the same event again is harmless.</summary>
/// <remarks>Spec 6.3. There is deliberately no method that changes or deletes an event.</remarks>
/// <param name="db">The database.</param>
/// <param name="time">Clock used for <see cref="TimingEvent.ReceivedAt"/>.</param>
/// <param name="logger">Receives a warning for every rejected event.</param>
internal sealed class EventStore(RunnersDeskDbContext db, TimeProvider time, ILogger<EventStore> logger)
{
    /// <summary>Reason for an event that is malformed (missing field, unknown type, seq below 1, ...).</summary>
    public const string Invalid = "invalid";

    /// <summary>
    /// Reason for an event whose id or (device, seq) is already taken by different content. Must not happen in
    /// normal operation (Spec 6.3).
    /// </summary>
    public const string Conflict = "conflict";

    // Check-then-insert must not interleave between two uploads; the unique indexes stay the last line of defence.
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    /// <summary>
    /// Stores the new events of an upload and decides per event: new, already stored, or rejected.
    /// </summary>
    /// <param name="dtos">The events as sent by the phone.</param>
    /// <param name="renumbers">Whether the phone gives refused events new numbers. An older app gives up every event that is
    /// refused, so nothing is held back for it.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// The ids that are stored and the rejected events. The result is returned only after the changes are saved,
    /// so a phone that sees an id in <see cref="UploadResult.Stored"/> may drop its local copy (Spec 6.3).
    /// <see cref="UploadResult.Added"/> counts only the events inserted by this call.
    /// </returns>
    public async Task<UploadResult> AppendAsync(IReadOnlyList<TimingEventDto> dtos, bool renumbers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dtos);
        List<string> stored = new();
        List<Rejection> rejected = new();
        List<TimingEvent> candidates = new();

        // Validate first, outside the lock: one malformed event must not affect the others in the batch.
        foreach (TimingEventDto dto in dtos)
        {
            TimingEvent? parsed = Parse(dto);
            if (parsed is null)
            {
                Reject(rejected, dto?.Id, Invalid);
                continue;
            }

            candidates.Add(parsed);
        }

        if (candidates.Count == 0)
        {
            return new UploadResult(stored, rejected, 0);
        }

        await WriteLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // One query for the whole batch instead of one per event. The (device, seq) filter may fetch a few
            // extra rows (a cross product of the two lists); that is harmless because lookups below are exact.
            List<Guid> ids = candidates.Select(c => c.Id).Distinct().ToList();
            List<Guid> devices = candidates.Select(c => c.DeviceId).Distinct().ToList();
            List<long> seqs = candidates.Select(c => c.Seq).Distinct().ToList();
            List<TimingEvent> existing = await db.Events.AsNoTracking()
                .Where(e => ids.Contains(e.Id) || (devices.Contains(e.DeviceId) && seqs.Contains(e.Seq)))
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            Dictionary<Guid, TimingEvent> byId = existing.ToDictionary(e => e.Id);
            Dictionary<(Guid DeviceId, long Seq), TimingEvent> byKey = existing.ToDictionary(e => (e.DeviceId, e.Seq));
            // One timestamp for the whole batch: it is the moment the server received this upload.
            double receivedAt = (double)time.GetUtcNow().ToUnixTimeMilliseconds();
            List<TimingEvent> added = new();
            List<TimingEvent> renumber = new();

            foreach (TimingEvent candidate in candidates)
            {
                string id = candidate.Id.ToString("D");
                if (byId.TryGetValue(candidate.Id, out TimingEvent? sameId))
                {
                    if (SameContent(sameId, candidate))
                    {
                        // Lost response: the phone resends, so an identical event counts as stored.
                        stored.Add(id);
                    }
                    else
                    {
                        // Same id, different content: an id was reused. The first version stays untouched.
                        Reject(rejected, id, Conflict);
                    }
                }
                else if (byKey.ContainsKey((candidate.DeviceId, candidate.Seq)) || (renumbers && renumber.Any(e => e.DeviceId == candidate.DeviceId)))
                {
                    // New id but the device already used this sequence number for another event. Its storage fell back to an
                    // earlier state, for example after a power cut, and the event is a time like any other. The later ones of this
                    // upload wait for a new number too, so that the numbers still tell which tap came first.
                    renumber.Add(candidate);
                    TimingLog.Rejected(logger, DeviceLog.Clean(id), Conflict);
                }
                else
                {
                    candidate.ReceivedAt = receivedAt;
                    // Also recorded in the lookups so a duplicate inside the same batch is caught as well.
                    byId[candidate.Id] = candidate;
                    byKey[(candidate.DeviceId, candidate.Seq)] = candidate;
                    added.Add(candidate);
                    stored.Add(id);
                }
            }

            if (added.Count > 0)
            {
                db.Events.AddRange(added);
                // Saved before the method returns, so "stored" in the answer always means "committed" (Spec 6.3).
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            foreach (IGrouping<Guid, TimingEvent> taken in renumber.GroupBy(e => e.DeviceId))
            {
                // After saving, so that the new events of this upload count as well.
                long highest = await db.Events.Where(e => e.DeviceId == taken.Key).MaxAsync(e => e.Seq, cancellationToken).ConfigureAwait(false);
                rejected.AddRange(taken.Select(e => new Rejection(e.Id.ToString("D"), Conflict, highest + 1)));
            }

            return new UploadResult(stored, rejected, added.Count);
        }
        finally
        {
            WriteLock.Release();
        }
    }

    /// <summary>Returns all events in a stable order for the live list.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Events ordered by arrival, then device and sequence; never by id (Spec 6.1).</returns>
    public async Task<IReadOnlyList<TimingEvent>> ListAsync(CancellationToken cancellationToken) =>
        await db.Events.AsNoTracking()
            .OrderBy(e => e.ReceivedAt).ThenBy(e => e.DeviceId).ThenBy(e => e.Seq)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    private void Reject(List<Rejection> rejected, string? id, string reason)
    {
        rejected.Add(new Rejection(id, reason));
        TimingLog.Rejected(logger, DeviceLog.Clean(id), reason);
    }

    // ReceivedAt is left out on purpose: it is set by the server and differs between the first upload and a resend.
    // So is Seq: a phone that got its storage back from its backup may only know the number from before a renumbering.
    // Doubles are compared with Equals so the check is exact; a resent event carries the identical numbers.
    private static bool SameContent(TimingEvent a, TimingEvent b) =>
        a.DeviceId == b.DeviceId && a.TimeBase == b.TimeBase && a.Type == b.Type
        && a.MonoTs.Equals(b.MonoTs) && a.WallTs.Equals(b.WallTs) && a.Payload == b.Payload;

    /// <summary>Checks one event of the upload and turns it into an entity.</summary>
    /// <returns>The entity, or null if any field is missing, malformed or inconsistent with the type.</returns>
    private static TimingEvent? Parse(TimingEventDto? dto)
    {
        if (dto is null
            || !TryGuid(dto.Id, out Guid id)
            || !TryGuid(dto.DeviceId, out Guid deviceId)
            || !TryGuid(dto.TimeBase, out Guid timeBase)
            || !TryInteger(dto.Seq, out long seq) || seq < 1
            // Enum.TryParse also accepts numbers such as "7"; IsDefined rules out values that name no event type.
            || !Enum.TryParse<TimingEventType>(dto.Type, out TimingEventType type)
            || !Enum.IsDefined(type)
            || !TryNumber(dto.MonoTs, out double monoTs)
            || !TryNumber(dto.WallTs, out double wallTs))
        {
            return null;
        }

        string? payload = dto.Payload is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) } p
            ? p.GetRawText()
            : null;
        // Only a clock sample has a payload. Its content is checked when the sample is used (ClockConversion).
        if ((type == TimingEventType.ClockSample) != (payload is not null))
        {
            return null;
        }

        return new TimingEvent
        {
            Id = id,
            DeviceId = deviceId,
            TimeBase = timeBase,
            Seq = seq,
            Type = type,
            MonoTs = monoTs,
            WallTs = wallTs,
            Payload = payload,
        };
    }

    // Whole numbers only: 1.5 or "1" for seq is invalid.
    private static bool TryInteger(JsonElement? element, out long value)
    {
        value = 0;
        return element is { ValueKind: JsonValueKind.Number } e && e.TryGetInt64(out value);
    }

    // Finite numbers only: a non-finite time would break JSON output of the list later.
    private static bool TryNumber(JsonElement? element, out double value)
    {
        value = 0;
        return element is { ValueKind: JsonValueKind.Number } e && e.TryGetDouble(out value) && double.IsFinite(value);
    }

    // The all-zero GUID is what an unset id looks like, so it counts as missing.
    private static bool TryGuid(string? text, out Guid value) =>
        Guid.TryParse(text, out value) && value != Guid.Empty;
}

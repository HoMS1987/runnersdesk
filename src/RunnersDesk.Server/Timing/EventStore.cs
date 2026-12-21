using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace RunnersDesk.Server.Timing;

/// <summary>An event as sent by the phone. Fields are lenient so one malformed entry never fails the request.</summary>
public sealed record TimingEventDto(
    string? Id,
    string? DeviceId,
    string? TimeBase,
    JsonElement? Seq,
    string? Type,
    JsonElement? MonoTs,
    JsonElement? WallTs,
    JsonElement? Payload);

public sealed record Rejection(string? Id, string Reason);

public sealed record UploadResult(IReadOnlyList<string> Stored, IReadOnlyList<Rejection> Rejected);

/// <summary>Append-only event storage. Uploading the same event again is harmless.</summary>
internal sealed class EventStore(TimingDbContext db, TimeProvider time, ILogger<EventStore> logger)
{
    public const string Invalid = "invalid";
    public const string Conflict = "conflict";

    // Check-then-insert must not interleave between two uploads; the unique indexes stay the last line of defence.
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    public async Task<UploadResult> AppendAsync(IReadOnlyList<TimingEventDto> dtos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dtos);
        var stored = new List<string>();
        var rejected = new List<Rejection>();
        var candidates = new List<TimingEvent>();

        foreach (var dto in dtos)
        {
            var parsed = Parse(dto);
            if (parsed is null)
            {
                Reject(rejected, dto?.Id, Invalid);
                continue;
            }

            candidates.Add(parsed);
        }

        if (candidates.Count == 0)
        {
            return new UploadResult(stored, rejected);
        }

        await WriteLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var ids = candidates.Select(c => c.Id).Distinct().ToList();
            var devices = candidates.Select(c => c.DeviceId).Distinct().ToList();
            var seqs = candidates.Select(c => c.Seq).Distinct().ToList();
            var existing = await db.Events.AsNoTracking()
                .Where(e => ids.Contains(e.Id) || (devices.Contains(e.DeviceId) && seqs.Contains(e.Seq)))
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            var byId = existing.ToDictionary(e => e.Id);
            var byKey = existing.ToDictionary(e => (e.DeviceId, e.Seq));
            var receivedAt = (double)time.GetUtcNow().ToUnixTimeMilliseconds();
            var added = new List<TimingEvent>();

            foreach (var candidate in candidates)
            {
                var id = candidate.Id.ToString("D");
                if (byId.TryGetValue(candidate.Id, out var sameId))
                {
                    if (SameContent(sameId, candidate))
                    {
                        stored.Add(id);
                    }
                    else
                    {
                        Reject(rejected, id, Conflict);
                    }
                }
                else if (byKey.ContainsKey((candidate.DeviceId, candidate.Seq)))
                {
                    Reject(rejected, id, Conflict);
                }
                else
                {
                    candidate.ReceivedAt = receivedAt;
                    byId[candidate.Id] = candidate;
                    byKey[(candidate.DeviceId, candidate.Seq)] = candidate;
                    added.Add(candidate);
                    stored.Add(id);
                }
            }

            if (added.Count > 0)
            {
                db.Events.AddRange(added);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            return new UploadResult(stored, rejected);
        }
        finally
        {
            WriteLock.Release();
        }
    }

    public async Task<IReadOnlyList<TimingEvent>> ListAsync(CancellationToken cancellationToken) =>
        await db.Events.AsNoTracking()
            .OrderBy(e => e.ReceivedAt).ThenBy(e => e.DeviceId).ThenBy(e => e.Seq)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

    private void Reject(List<Rejection> rejected, string? id, string reason)
    {
        rejected.Add(new Rejection(id, reason));
        TimingLog.Rejected(logger, id, reason);
    }

    private static bool SameContent(TimingEvent a, TimingEvent b) =>
        a.DeviceId == b.DeviceId && a.TimeBase == b.TimeBase && a.Seq == b.Seq && a.Type == b.Type
        && a.MonoTs.Equals(b.MonoTs) && a.WallTs.Equals(b.WallTs) && a.Payload == b.Payload;

    private static TimingEvent? Parse(TimingEventDto? dto)
    {
        if (dto is null
            || !TryGuid(dto.Id, out var id)
            || !TryGuid(dto.DeviceId, out var deviceId)
            || !TryGuid(dto.TimeBase, out var timeBase)
            || !TryInteger(dto.Seq, out var seq) || seq < 1
            || !Enum.TryParse<TimingEventType>(dto.Type, out var type)
            || !Enum.IsDefined(type)
            || !TryNumber(dto.MonoTs, out var monoTs)
            || !TryNumber(dto.WallTs, out var wallTs))
        {
            return null;
        }

        var payload = dto.Payload is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) } p
            ? p.GetRawText()
            : null;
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

    private static bool TryInteger(JsonElement? element, out long value)
    {
        value = 0;
        return element is { ValueKind: JsonValueKind.Number } e && e.TryGetInt64(out value);
    }

    private static bool TryNumber(JsonElement? element, out double value)
    {
        value = 0;
        return element is { ValueKind: JsonValueKind.Number } e && e.TryGetDouble(out value) && double.IsFinite(value);
    }

    private static bool TryGuid(string? text, out Guid value) =>
        Guid.TryParse(text, out value) && value != Guid.Empty;
}

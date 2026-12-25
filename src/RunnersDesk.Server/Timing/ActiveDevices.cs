using System.Collections.Concurrent;

namespace RunnersDesk.Server.Timing;

/// <summary>Counts the devices that are in touch right now. "Connected" on the pages means more: every device that may send times.</summary>
/// <param name="time">The clock.</param>
internal sealed class ActiveDevices(TimeProvider time)
{
    /// <summary>A device reports every 10 seconds; after a minute without a word it is away or switched off.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, long> _lastSeen = new(StringComparer.Ordinal);

    /// <summary>Number of devices that have reported during the last minute.</summary>
    public int Count
    {
        get
        {
            foreach ((string device, long seen) in _lastSeen)
            {
                if (time.GetElapsedTime(seen) >= Silence)
                {
                    // Only if it has not reported meanwhile.
                    _lastSeen.TryRemove(new(device, seen));
                }
            }

            return _lastSeen.Count;
        }
    }

    /// <summary>Notes that a device has reported.</summary>
    /// <param name="keyHash">Hash of the key of the device, as it is stored.</param>
    public void Note(string keyHash) => _lastSeen[keyHash] = time.GetTimestamp();
}

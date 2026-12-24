namespace RunnersDesk.Server.Scoring;

/// <summary>Distance of races over a fixed time, such as the hour run (A-13, A-45).</summary>
public static class HourRun
{
    /// <summary>
    /// The distance for the results, rounded down to whole metres (ADR 0037, IWR TR18.3). Always down, whatever the
    /// club chose for times.
    /// </summary>
    /// <param name="laps">Number of complete laps.</param>
    /// <param name="lapMillimeters">Length of a lap in millimetres, so a lap of 333.4 m stays exact.</param>
    /// <param name="restMillimeters">Distance in the last, incomplete lap. Pass 0 only if it is known to be 0: whether the
    /// club has entered it at all is up to the caller.</param>
    /// <exception cref="ArgumentOutOfRangeException">One of the values is negative.</exception>
    public static long WholeMeters(int laps, int lapMillimeters, int restMillimeters)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(laps);
        ArgumentOutOfRangeException.ThrowIfNegative(lapMillimeters);
        ArgumentOutOfRangeException.ThrowIfNegative(restMillimeters);
        // Rounded once at the total. As long, because many laps in millimetres do not fit into an int.
        return (((long)laps * lapMillimeters) + restMillimeters) / 1000;
    }
}

namespace RunnersDesk.Server.Start;

/// <summary>Why RunnersDesk could not start, as far as people can do something about it.</summary>
public enum StartFailure
{
    /// <summary>Another RunnersDesk uses the same data.</summary>
    AlreadyRunning,

    /// <summary>A RunnersDesk with other data uses the port.</summary>
    OtherData,

    /// <summary>Another program uses the port.</summary>
    PortInUse,

    /// <summary>The operating system does not let programs use the port.</summary>
    PortForbidden,

    /// <summary>A newer version of RunnersDesk has already changed the database.</summary>
    NewerDatabase,
}

/// <summary>RunnersDesk could not start for a reason that people can do something about.</summary>
/// <param name="reason">The reason.</param>
/// <param name="port">The port RunnersDesk wanted to use, or the one of the RunnersDesk that runs already; null if unknown.</param>
/// <param name="message">Message for the log.</param>
/// <param name="innerException">What happened.</param>
// It is an InvalidOperationException, because the state of the computer or of the data does not allow the start.
public sealed class StartFailedException(StartFailure reason, int? port, string message, Exception? innerException = null)
    : InvalidOperationException(message, innerException)
{
    /// <summary>The reason.</summary>
    public StartFailure Reason { get; } = reason;

    /// <summary>The port RunnersDesk wanted to use, or the one of the RunnersDesk that runs already; null if unknown.</summary>
    public int? Port { get; } = port;
}

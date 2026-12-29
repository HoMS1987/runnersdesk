namespace RunnersDesk.Server.Timing;

/// <summary>Version of the protocol between phone and server (ADR 0018). After an update of the laptop phones can still have the app
/// from before.</summary>
/// <remarks>Phones keep their times when they are refused, and tell the helper which side needs the update.</remarks>
internal static class TimingProtocol
{
    /// <summary>Version this server speaks. Raised, together with <c>PROTOCOL_VERSION</c> in <c>protocol.ts</c>, only when the other
    /// side would misunderstand the messages; a new optional field is no reason.</summary>
    public const int Protocol = 1;

    /// <summary>Version of apps and pages that name none, because they are from before this check. Never changes.</summary>
    public const int WhenMissing = 1;

    /// <summary>The answer to a phone with another version: 409 with the version of this server. Null if the versions fit.</summary>
    /// <param name="version">Version of the phone.</param>
    public static IResult? Refuse(int version) => version == Protocol ? null : Results.Conflict(new { Protocol });
}

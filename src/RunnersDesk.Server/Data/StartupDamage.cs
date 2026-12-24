namespace RunnersDesk.Server.Data;

/// <summary>Remembers that the database was too damaged to be brought up to date when the server started.</summary>
/// <remarks>Until a backup is restored the program and its tables may not fit together, whatever can still be read.</remarks>
internal sealed class StartupDamage
{
    private volatile bool _found;

    /// <summary>Whether a backup has to be restored first.</summary>
    public bool Found
    {
        get => _found;
        set => _found = value;
    }
}

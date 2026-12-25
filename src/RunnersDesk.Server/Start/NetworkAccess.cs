namespace RunnersDesk.Server.Start;

/// <summary>Whether other devices can reach RunnersDesk, and the way to allow it.</summary>
/// <remarks>
/// Without a permission RunnersDesk listens on this computer only. Listening in the network would make Windows ask, and for people
/// without administrator rights it then adds rules that lock all devices out, whatever they answer
/// (https://learn.microsoft.com/windows/security/operating-system-security/network-security/windows-firewall/rules).
/// </remarks>
/// <param name="isOpen">Whether other devices can reach RunnersDesk from the start.</param>
/// <param name="ask">Asks for the permission; true if it was given.</param>
public sealed class NetworkAccess(bool isOpen, Func<Task<bool>> ask) : IDisposable
{
    // One question at a time, however often somebody clicks.
    private readonly SemaphoreSlim _asking = new(1, 1);
    private volatile bool _isOpen = isOpen;

    /// <summary>Whether other devices can reach RunnersDesk.</summary>
    public bool IsOpen => _isOpen;

    /// <summary>Asks for the permission unless there is one. <see cref="Listen"/> puts it into effect.</summary>
    /// <param name="cancellationToken">Ends waiting for the answer. Not for a page that is closed: the answer counts anyway.</param>
    /// <returns>Whether other devices may reach RunnersDesk.</returns>
    public async Task<bool> AskAsync(CancellationToken cancellationToken)
    {
        await _asking.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return _isOpen || (_isOpen = await ask().WaitAsync(cancellationToken).ConfigureAwait(false));
        }
        finally
        {
            _asking.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose() => _asking.Dispose();

    /// <summary>Where the server listens; Kestrel follows when it changes.</summary>
    internal ListenAddress? Address { get; set; }

    /// <summary>Lets the server listen where <see cref="IsOpen"/> allows it.</summary>
    internal void Listen() => Address?.Update(IsOpen);
}

/// <summary>Hands the address to Kestrel as a setting, because Kestrel changes over by itself when that setting changes.</summary>
/// <param name="port">The port.</param>
/// <param name="isOpen">Whether to listen in the network.</param>
internal sealed class ListenAddress(int port, bool isOpen) : ConfigurationProvider, IConfigurationSource
{
    /// <summary>Kestrel reads the endpoints below this key, whatever their names are.</summary>
    private const string Key = "Kestrel:Endpoints:RunnersDesk:Url";

    /// <inheritdoc />
    public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

    /// <inheritdoc />
    public override void Load() => Data[Key] = UrlFor(isOpen);

    /// <summary>Changes the address.</summary>
    /// <param name="open">Whether to listen in the network.</param>
    public void Update(bool open)
    {
        if (Data[Key] == UrlFor(open))
        {
            return;
        }

        Data[Key] = UrlFor(open);
        OnReload();
    }

    private string UrlFor(bool open) => open ? $"http://*:{port}" : $"http://localhost:{port}";
}

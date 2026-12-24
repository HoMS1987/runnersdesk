using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace RunnersDesk.Server.Timing;

/// <summary>An address under which phones may reach this computer.</summary>
/// <param name="Network">Name of the network adapter as Windows shows it, for example "WLAN".</param>
/// <param name="Address">IPv4 address.</param>
/// <param name="HasGateway">Whether the network leads to a router.</param>
public sealed record LocalAddress(string Network, string Address, bool HasGateway);

/// <summary>Finds the addresses for the QR code when the page is open under <c>localhost</c>, which no phone can use.</summary>
internal static class LocalAddresses
{
    /// <summary>The addresses of this computer, the most likely one first.</summary>
    public static IReadOnlyList<LocalAddress> Find() => Order(
        from adapter in NetworkInterface.GetAllNetworkInterfaces()
        where adapter.OperationalStatus == OperationalStatus.Up
            && adapter.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
        let properties = adapter.GetIPProperties()
        let hasGateway = properties.GatewayAddresses.Any(g =>
            g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(System.Net.IPAddress.Any))
        from address in properties.UnicastAddresses
        where address.Address.AddressFamily == AddressFamily.InterNetwork
        select new LocalAddress(adapter.Name, address.Address.ToString(), hasGateway));

    /// <summary>Drops useless addresses and sorts the rest.</summary>
    /// <remarks>
    /// Networks with a router come first, because virtual adapters (Hyper-V, WSL) have none. They are not dropped: the
    /// Windows hotspot has none either. 169.254.x.x means that the adapter got no address at all.
    /// </remarks>
    public static IReadOnlyList<LocalAddress> Order(IEnumerable<LocalAddress> addresses) =>
        [.. addresses.Where(a => !a.Address.StartsWith("169.254.", StringComparison.Ordinal)).OrderByDescending(a => a.HasGateway)];
}

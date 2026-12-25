using System.ComponentModel;
using System.Diagnostics;

namespace RunnersDesk.Desktop.Firewall;

/// <summary>Asks the Windows firewall whether devices can reach RunnersDesk, and lets them in with the consent of an administrator.</summary>
/// <remarks>
/// Uses the interface INetFwPolicy2 of Windows (https://learn.microsoft.com/windows/win32/api/netfw/nn-netfw-inetfwpolicy2).
/// Reading needs no administrator, changing does.
/// </remarks>
internal static class WindowsFirewall
{
    /// <summary>Argument that makes this program only add the rule. Windows starts it a second time for that, as administrator.</summary>
    public const string AllowArgument = "--allow-in-firewall";

    private const string RuleName = "RunnersDesk";
    private const int DirectionIn = 1;
    private const int ActionBlock = 0;
    private const int ActionAllow = 1;
    private const int ProtocolTcp = 6;
    private const int ProtocolAny = 256;
    private const int AllProfiles = int.MaxValue;
    private static readonly int[] Profiles = [1, 2, 4];

    private static string Program => Environment.ProcessPath!;

    /// <summary>Whether devices can reach RunnersDesk in every kind of network. If the firewall cannot be asked, the answer is yes: then it is probably another one.</summary>
    public static bool LetsDevicesIn() => Decide((guarded, _, rules) => FirewallDecision.LetsIn(Program, guarded, rules));

    /// <summary>Whether devices can reach RunnersDesk at least in the network this computer is in now.</summary>
    public static bool LetsDevicesInNow() => Decide((guarded, current, rules) => FirewallDecision.LetsInNow(Program, guarded, current, rules));

    /// <summary>Reads the firewall and decides.</summary>
    /// <param name="decide">Gets the kinds of networks with a firewall, those this computer is in, and the rules.</param>
    private static bool Decide(Func<int, int, List<FirewallRule>, bool> decide)
    {
        try
        {
            dynamic policy = Open();
            int guarded = 0;
            foreach (int profile in Profiles)
            {
                if ((bool)policy.FirewallEnabled[profile])
                {
                    guarded |= profile;
                }
            }

            List<FirewallRule> rules = [];
            foreach (dynamic rule in policy.Rules)
            {
                if ((int)rule.Direction == DirectionIn && (bool)rule.Enabled)
                {
                    rules.Add(Read(rule));
                }
            }

            return decide(guarded, (int)policy.CurrentProfileTypes, rules);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>Lets Windows ask for an administrator and adds the rule.</summary>
    /// <returns>Whether devices can reach RunnersDesk now.</returns>
    public static async Task<bool> AskAsync()
    {
        try
        {
            using Process? helper = Process.Start(new ProcessStartInfo(Program, AllowArgument) { UseShellExecute = true, Verb = "runas" });
            if (helper is null)
            {
                return false;
            }

            await helper.WaitForExitAsync().ConfigureAwait(false);
            return helper.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            // Somebody said no, or the rules of an organisation do not even let Windows ask.
            return false;
        }
    }

    /// <summary>Adds the rule for this program. Needs an administrator.</summary>
    public static void Allow()
    {
        dynamic policy = Open();
        foreach (dynamic rule in policy.Rules)
        {
            // Windows adds blocking rules by itself when somebody has answered its question with no. Switched off and not
            // removed: rules can only be removed by their name, which another program may use as well.
            if ((int)rule.Direction == DirectionIn && (int)rule.Action == ActionBlock && FirewallDecision.IsFor(Read(rule), Program))
            {
                rule.Enabled = false;
            }
        }

        // The rule is there already and only another one was in its way.
        if (LetsDevicesIn())
        {
            return;
        }

        dynamic added = Create("HNetCfg.FWRule");
        added.Name = RuleName;
        added.Description = Text.Get("FirewallRule");
        added.ApplicationName = Program;
        added.Protocol = ProtocolTcp;
        added.Direction = DirectionIn;
        added.Action = ActionAllow;
        // Phones are in the same network as the laptop; nobody else needs to get in.
        added.RemoteAddresses = "LocalSubnet";
        // Windows counts most Wi-Fi networks as public, above all a hotspot.
        added.Profiles = AllProfiles;
        added.Enabled = true;
        policy.Rules.Add(added);
    }

    private static FirewallRule Read(dynamic rule)
    {
        string? program = rule.ApplicationName;
        int protocol = rule.Protocol;
        return new(
            program is null ? null : Environment.ExpandEnvironmentVariables(program), (int)rule.Action == ActionAllow,
            protocol is ProtocolTcp or ProtocolAny, (int)rule.Profiles);
    }

    private static dynamic Open() => Create("HNetCfg.FwPolicy2");

    private static dynamic Create(string name) => Activator.CreateInstance(
        Type.GetTypeFromProgID(name) ?? throw new InvalidOperationException($"This Windows does not know {name}."))!;
}

namespace RunnersDesk.Desktop.Firewall;

/// <summary>What counts here of a rule of the Windows firewall for connections from outside.</summary>
/// <param name="Program">Path of the program it is for; null if it is for all.</param>
/// <param name="Allows">Whether it lets connections in; otherwise it blocks them.</param>
/// <param name="CoversTcp">Whether it is for TCP.</param>
/// <param name="Profiles">The kinds of networks it is for, as bits: domain, private, public.</param>
internal sealed record FirewallRule(string? Program, bool Allows, bool CoversTcp, int Profiles);

/// <summary>Decides whether the firewall lets devices reach a program.</summary>
internal static class FirewallDecision
{
    /// <summary>Whether devices get through, so that Windows has no reason to ask.</summary>
    /// <param name="program">Path of the program.</param>
    /// <param name="activeProfiles">The kinds of networks this computer is in and whose firewall is switched on, as bits.</param>
    /// <param name="rules">The rules that are switched on.</param>
    public static bool LetsIn(string program, int activeProfiles, IEnumerable<FirewallRule> rules)
    {
        List<FirewallRule> own = rules.Where(r => r.CoversTcp && IsFor(r, program)).ToList();
        // One blocking rule beats all others.
        if (own.Any(r => !r.Allows && (r.Profiles & activeProfiles) != 0))
        {
            return false;
        }

        // Several rules can share the kinds of networks between them.
        int covered = own.Where(r => r.Allows).Aggregate(0, (bits, r) => bits | r.Profiles);
        return (activeProfiles & ~covered) == 0;
    }

    /// <summary>Whether a rule names exactly this program.</summary>
    /// <param name="rule">The rule.</param>
    /// <param name="program">Path of the program.</param>
    public static bool IsFor(FirewallRule rule, string program) => string.Equals(rule.Program, program, StringComparison.OrdinalIgnoreCase);
}

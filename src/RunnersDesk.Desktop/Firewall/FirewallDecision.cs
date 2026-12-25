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
    /// <param name="guardedProfiles">The kinds of networks whose firewall is switched on, as bits. Not only those this computer is in: at the
    /// finish line it may be in another one than at the start.</param>
    /// <param name="rules">The rules that are switched on.</param>
    public static bool LetsIn(string program, int guardedProfiles, IEnumerable<FirewallRule> rules)
    {
        List<FirewallRule> own = rules.Where(r => r.CoversTcp && IsFor(r, program)).ToList();
        // One blocking rule beats all others.
        if (own.Any(r => !r.Allows && (r.Profiles & guardedProfiles) != 0))
        {
            return false;
        }

        // Several rules can share the kinds of networks between them.
        int covered = own.Where(r => r.Allows).Aggregate(0, (bits, r) => bits | r.Profiles);
        return (guardedProfiles & ~covered) == 0;
    }

    /// <summary>Whether devices get through at least in the networks this computer is in right now.</summary>
    /// <param name="program">Path of the program.</param>
    /// <param name="guardedProfiles">The kinds of networks whose firewall is switched on, as bits.</param>
    /// <param name="currentProfiles">The kinds of networks this computer is in, as bits; 0 if it is in none, where nobody can get through.</param>
    /// <param name="rules">The rules that are switched on.</param>
    public static bool LetsInNow(string program, int guardedProfiles, int currentProfiles, IEnumerable<FirewallRule> rules) =>
        currentProfiles != 0 && LetsIn(program, guardedProfiles & currentProfiles, rules);

    /// <summary>Whether a rule names exactly this program.</summary>
    /// <param name="rule">The rule.</param>
    /// <param name="program">Path of the program.</param>
    public static bool IsFor(FirewallRule rule, string program) => string.Equals(rule.Program, program, StringComparison.OrdinalIgnoreCase);
}

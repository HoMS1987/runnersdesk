using RunnersDesk.Desktop.Firewall;

namespace RunnersDesk.Server.Tests.Desktop;

/// <summary>Checks when RunnersDesk for Windows has to ask for a permission of the firewall.</summary>
public sealed class FirewallDecisionTests
{
    private const string Program = @"C:\RunnersDesk\app\RunnersDesk.exe";
    private const int Domain = 1;
    private const int Private = 2;
    private const int Public = 4;
    private const int All = int.MaxValue;

    private static readonly FirewallRule Allow = new(Program, Allows: true, CoversTcp: true, All);
    private static readonly FirewallRule Block = Allow with { Allows = false };

    [Fact]
    public void LetsIn_WithoutRules_IsFalse() => FirewallDecision.LetsIn(Program, Public, []).Should().BeFalse();

    [Fact]
    public void LetsIn_WithOurRule_IsTrue() => FirewallDecision.LetsIn(Program, Private | Public, [Allow]).Should().BeTrue();

    /// <summary>Windows writes paths in different ways, but does not tell them apart by case.</summary>
    [Fact]
    public void LetsIn_PathInOtherCase_IsTrue() =>
        FirewallDecision.LetsIn(Program, Public, [Allow with { Program = Program.ToUpperInvariant() }]).Should().BeTrue();

    /// <summary>A copy in another folder has a permission of its own, and rules without a program say nothing about ours.</summary>
    [Theory]
    [InlineData(@"D:\RunnersDesk\app\RunnersDesk.exe")]
    [InlineData(null)]
    public void LetsIn_RuleForSomethingElse_IsFalse(string? program) =>
        FirewallDecision.LetsIn(Program, Public, [Allow with { Program = program }]).Should().BeFalse();

    [Fact]
    public void LetsIn_BlockedForSomethingElse_IsTrue() =>
        FirewallDecision.LetsIn(Program, Public, [Block with { Program = @"C:\other.exe" }, Allow]).Should().BeTrue();

    [Fact]
    public void LetsIn_BlockedAsWell_IsFalse() => FirewallDecision.LetsIn(Program, Public, [Allow, Block]).Should().BeFalse();

    [Fact]
    public void LetsIn_BlockedOnlyInOtherNetworks_IsTrue() =>
        FirewallDecision.LetsIn(Program, Private, [Allow, Block with { Profiles = Public }]).Should().BeTrue();

    [Fact]
    public void LetsIn_BlockedOnlyForUdp_IsTrue() =>
        FirewallDecision.LetsIn(Program, Public, [Allow, Block with { CoversTcp = false }]).Should().BeTrue();

    [Fact]
    public void LetsIn_AllowedOnlyForUdp_IsFalse() =>
        FirewallDecision.LetsIn(Program, Public, [Allow with { CoversTcp = false }]).Should().BeFalse();

    /// <summary>The laptop is in the home network by cable and opens a hotspot at the same time.</summary>
    [Fact]
    public void LetsIn_OnlyOneOfTwoNetworksAllowed_IsFalse() =>
        FirewallDecision.LetsIn(Program, Private | Public, [Allow with { Profiles = Private }]).Should().BeFalse();

    /// <summary>Nobody can agree as administrator, but the network the laptop is in lets devices through anyway.</summary>
    [Fact]
    public void LetsInNow_OnlyTheCurrentNetworkAllowed_IsTrue() =>
        FirewallDecision.LetsInNow(Program, Private | Public, Private, [Allow with { Profiles = Private }]).Should().BeTrue();

    [Fact]
    public void LetsInNow_FirewallOffInTheCurrentNetwork_IsTrue() => FirewallDecision.LetsInNow(Program, Public, Private, []).Should().BeTrue();

    [Fact]
    public void LetsInNow_OnlyAnotherNetworkAllowed_IsFalse() =>
        FirewallDecision.LetsInNow(Program, Private | Public, Public, [Allow with { Profiles = Private }]).Should().BeFalse();

    /// <summary>Without a network nothing says which rules will count in the next one.</summary>
    [Fact]
    public void LetsInNow_WithoutNetwork_IsFalse() => FirewallDecision.LetsInNow(Program, Private | Public, 0, []).Should().BeFalse();

    [Fact]
    public void LetsIn_TwoRulesShareTheNetworks_IsTrue() =>
        FirewallDecision.LetsIn(Program, Private | Public, [Allow with { Profiles = Private }, Allow with { Profiles = Public | Domain }])
            .Should().BeTrue();

    [Fact]
    public void LetsIn_FirewallSwitchedOff_IsTrue() => FirewallDecision.LetsIn(Program, 0, []).Should().BeTrue();
}

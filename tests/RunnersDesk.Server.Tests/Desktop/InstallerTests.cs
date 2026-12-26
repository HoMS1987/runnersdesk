using System.Text.RegularExpressions;
using RunnersDesk.Server.Settings;

namespace RunnersDesk.Server.Tests.Desktop;

/// <summary>What the installer and the program have to agree on. Installing itself is tried by hand, see docs/handtests/installer.md.</summary>
public sealed partial class InstallerTests
{
    private static readonly string Folder = Path.Combine(FindRepositoryRoot(), "build", "installer");

    /// <summary>With another name the program would not find the mark and start with an empty club.</summary>
    [Fact]
    public void ForAllUsers_InstallsTheMarkAndTheFolderOfTheProgram()
    {
        string script = File.ReadAllText(Path.Combine(Folder, "RunnersDesk.iss"));

        Assert.True(File.Exists(Path.Combine(Folder, DataDirectory.SharedMark)));
        Assert.Matches($@"(?m)^Source: ""{DataDirectory.SharedMark}""; DestDir: ""{{app}}"";.*Check: IsAdminInstallMode\r?$", script);
        Assert.Matches(@"(?m)^Name: ""\{commonappdata\}\\RunnersDesk""; Permissions: users-modify; .*Check: IsAdminInstallMode\r?$", script);
    }

    /// <summary>Removing RunnersDesk must never touch the data, neither as a folder of its own nor inside that of the program.</summary>
    [Fact]
    public void Uninstall_LeavesTheData()
    {
        string script = File.ReadAllText(Path.Combine(Folder, "RunnersDesk.iss"));

        Assert.DoesNotContain("[UninstallDelete]", script, StringComparison.OrdinalIgnoreCase);
        Assert.Matches(@"(?m)^Name: ""\{commonappdata\}\\RunnersDesk"";.*Flags: uninsneveruninstall;", script);
        // {autopf} is C:\Program Files or, for one user, %LocalAppData%\Programs; the data of one user is in %LocalAppData%\RunnersDesk.
        Assert.Contains(@"DefaultDirName={autopf}\{#AppName}", script, StringComparison.Ordinal);
    }

    /// <summary>
    /// Whoever keeps RunnersDesk running during an update must keep one that works: nothing brings deleted web pages back. The program
    /// comes first, so that Windows refuses before any other file has changed.
    /// </summary>
    [Fact]
    public void Update_WhileRunnersDeskRuns_ChangesNothing()
    {
        string script = File.ReadAllText(Path.Combine(Folder, "RunnersDesk.iss"));

        Assert.Matches(@"(?m)^Type: filesandordirs; Name: ""\{app\}\\wwwroot""; Check: IsClosed\r?$", script);
        Match firstFile = Regex.Match(script, @"(?m)^Source: ""([^""]+)""");
        Assert.Equal(@"{#Package}\app\RunnersDesk.exe", firstFile.Groups[1].Value);
    }

    /// <summary>A text that is missing in one language stops the installer only when somebody gets there.</summary>
    [Fact]
    public void Texts_AreThereInBothLanguages()
    {
        string[] german = ReadNames("texts.de.isl");

        Assert.NotEmpty(german);
        Assert.Equal(german, ReadNames("texts.en.isl"));
    }

    private static string[] ReadNames(string file) =>
        [.. Name().Matches(File.ReadAllText(Path.Combine(Folder, file))).Select(match => match.Groups[1].Value)];

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "RunnersDesk.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("RunnersDesk.slnx was not found above the test output folder.");
    }

    [GeneratedRegex(@"(?m)^(\w+)=")]
    private static partial Regex Name();
}

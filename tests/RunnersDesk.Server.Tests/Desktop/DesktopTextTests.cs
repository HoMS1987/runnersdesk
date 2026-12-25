using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RunnersDesk.Server.Tests.Desktop;

/// <summary>Checks that the windows of RunnersDesk for Windows have all their texts in German and English (A-95).</summary>
public sealed partial class DesktopTextTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Desktop");
    private static readonly Dictionary<string, string> English = Read("Texts.resx");
    private static readonly Dictionary<string, string> German = Read("Texts.de.resx");

    [Fact]
    public void Texts_BothLanguagesHaveTheSameKeys()
    {
        English.Should().NotBeEmpty();
        German.Keys.Should().BeEquivalentTo(English.Keys);
    }

    [Fact]
    public void Texts_BothLanguagesHaveTheSamePlaceholders()
    {
        foreach ((string key, string text) in English)
        {
            Placeholders(German[key]).Should().Equal(Placeholders(text), key);
        }
    }

    /// <summary>A missing text would only show when somebody needs that window.</summary>
    [Fact]
    public void Texts_AreTheOnesTheProgramAsksFor()
    {
        HashSet<string> used = [];
        foreach (string source in Directory.GetFiles(Path.Combine(Folder, "Source")).Select(File.ReadAllText))
        {
            used.UnionWith(SingleKey().Matches(source).Select(m => m.Groups[1].Value));
            used.UnionWith(CountKey().Matches(source).SelectMany(m => new[] { m.Groups[1].Value + "One", m.Groups[1].Value + "Many" }));
        }

        used.Should().BeEquivalentTo(English.Keys);
    }

    /// <summary>Windows cuts a longer text at the symbol, or refuses it.</summary>
    [Fact]
    public void Texts_AtTheSymbol_AreShort() => English.Concat(German)
        .Where(t => t.Key is "Starting" or "Stopping" or "RunningOne" or "RunningMany").Should().HaveCount(8)
        .And.OnlyContain(t => t.Value.Length <= 63);

    private static Dictionary<string, string> Read(string file) => XDocument.Load(Path.Combine(Folder, file)).Root!.Elements("data")
        .ToDictionary(d => d.Attribute("name")!.Value, d => d.Element("value")!.Value);

    private static List<string> Placeholders(string text) => Placeholder().Matches(text).Select(m => m.Value).Order().ToList();

    [GeneratedRegex(@"\{\d\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex("""(?:Text\.Get|AddItem|\bShow)\("(\w+)""")]
    private static partial Regex SingleKey();

    [GeneratedRegex("""Text\.Count\("(\w+)""")]
    private static partial Regex CountKey();
}

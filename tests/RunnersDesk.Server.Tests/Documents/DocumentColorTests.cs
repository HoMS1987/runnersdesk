using System.Xml.Linq;
using RunnersDesk.Server.Documents;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>Checks that documents stay readable in every club colour (A-67), and that their texts exist in both languages.</summary>
public sealed class DocumentColorTests
{
    // Yellow is the usual trap: white on it cannot be read.
    [Theory]
    [InlineData("#0B5D4E", "#FFFFFF", "#0B5D4E")]
    [InlineData("#FFE600", "#12151C", "#12151C")]
    [InlineData("#FFFFFF", "#12151C", "#12151C")]
    [InlineData("#000000", "#FFFFFF", "#000000")]
    public void Texts_InAnyColour_AreReadable(string color, string onIt, string asText)
    {
        DocumentColor parsed = DocumentColor.Parse(color);

        parsed.TextOnIt.Should().Be(DocumentColor.Parse(onIt));
        parsed.AsText.Should().Be(DocumentColor.Parse(asText));
    }

    [Theory]
    [InlineData("#777777", 4.48)]
    [InlineData("#767676", 4.54)]
    public void Contrast_MatchesTheKnownValuesOfTheWcag(string color, double expected) =>
        DocumentColor.Parse(color).Contrast(DocumentColor.White).Should().BeApproximately(expected, 0.01);

    [Theory]
    [InlineData("0B5D4E")]
    [InlineData("#0B5D4")]
    [InlineData("#0B5D4G")]
    [InlineData("#+B5D4E")]
    public void Parse_AnythingElse_IsRefused(string text) =>
        FluentActions.Invoking(() => DocumentColor.Parse(text)).Should().Throw<FormatException>();

    [Fact]
    public void Texts_AreThereInBothLanguages()
    {
        string[] english = Keys("DocumentTexts.resx"), german = Keys("DocumentTexts.de.resx");

        german.Should().Equal(english).And.NotBeEmpty();
    }

    private static string[] Keys(string file) =>
        [.. XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Documents", file)).Root!.Elements("data").Select(data => data.Attribute("name")!.Value)];
}

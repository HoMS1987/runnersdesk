using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;

namespace RunnersDesk.Server.Tests.Documents;

/// <summary>
/// Reads the text back from a finished PDF, the way a viewer does when somebody copies it. So the tests check what people get,
/// not what the code meant to write.
/// </summary>
internal static partial class PdfText
{
    /// <summary>The text of each page, one line for each piece that was drawn at once.</summary>
    internal static IReadOnlyList<string> Pages(byte[] file)
    {
        using MemoryStream stream = new(file);
        using PdfDocument document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        return [.. document.Pages.Cast<PdfPage>().Select(Read)];
    }

    /// <summary>How often an operator such as <c>l</c> (line) or <c>Do</c> (picture) is on the first page.</summary>
    internal static int Count(byte[] file, OpCodeName operation)
    {
        using MemoryStream stream = new(file);
        using PdfDocument document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        return ContentReader.ReadContent(document.Pages[0]).OfType<COperator>().Count(o => o.OpCode.OpCodeName == operation);
    }

    /// <summary>The sizes in which a page writes, in the order of the texts.</summary>
    internal static IReadOnlyList<double> FontSizes(byte[] file)
    {
        using MemoryStream stream = new(file);
        using PdfDocument document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        return [.. ContentReader.ReadContent(document.Pages[0]).OfType<COperator>().Where(o => o.OpCode.OpCodeName == OpCodeName.Tf)
            .Select(o => o.Operands[1] is CReal real ? real.Value : ((CInteger)o.Operands[1]).Value)];
    }

    /// <summary>How many pictures the file holds, however often they are drawn. What is transparent is a picture of its own.</summary>
    internal static int Images(byte[] file)
    {
        using MemoryStream stream = new(file);
        using PdfDocument document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        return document.Internals.GetAllObjects().OfType<PdfDictionary>().Count(o => o.Elements.GetName("/Subtype") == "/Image");
    }

    /// <summary>The colours the first page fills areas and letters with, such as <c>#14206B</c>.</summary>
    internal static IReadOnlyList<string> Colors(byte[] file)
    {
        using MemoryStream stream = new(file);
        using PdfDocument document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
        return [.. ContentReader.ReadContent(document.Pages[0]).OfType<COperator>()
            .Where(o => o.OpCode.OpCodeName == OpCodeName.rg)
            .Select(o => "#" + string.Concat(o.Operands.Select(part => ((int)Math.Round(Number(part) * 255)).ToString("X2", CultureInfo.InvariantCulture))))
            .Distinct()];
    }

    private static double Number(CObject part) => part is CReal real ? real.Value : ((CInteger)part).Value;

    private static string Read(PdfPage page)
    {
        PdfDictionary? fonts = page.Resources.Elements.GetDictionary("/Font");
        Dictionary<string, Dictionary<int, string>?> maps = fonts is null ? [] : fonts.Elements.Keys.ToDictionary(
            name => name, name => ReadMap(fonts.Elements.GetDictionary(name)!));
        StringBuilder text = new();
        Dictionary<int, string>? map = null;
        foreach (COperator operation in ContentReader.ReadContent(page).OfType<COperator>())
        {
            if (operation.OpCode.OpCodeName == OpCodeName.Tf) map = maps[((CName)operation.Operands[0]).Name];
            if (operation.OpCode.OpCodeName != OpCodeName.Tj) continue;
            string codes = ((CString)operation.Operands[0]).Value;
            // A font with only western letters holds them as they are, one byte each.
            if (map is null) text.Append(codes);
            // Otherwise each letter is the number of its picture in the font, in two bytes.
            else for (int i = 0; i + 1 < codes.Length; i += 2) text.Append(map[(codes[i] << 8) | codes[i + 1]]);
            text.Append('\n');
        }
        return text.ToString();
    }

    /// <summary>Which letter belongs to which number of the font; null if the text holds the letters themselves.</summary>
    private static Dictionary<int, string>? ReadMap(PdfDictionary font)
    {
        PdfDictionary? unicode = font.Elements.GetDictionary("/ToUnicode");
        if (unicode is null) return null;
        string table = Encoding.ASCII.GetString(unicode.Stream!.UnfilteredValue);
        Dictionary<int, string> map = [];
        foreach (Match range in Range().Matches(table))
        {
            int from = Hex(range.Groups[1].Value), to = Hex(range.Groups[2].Value), letter = Hex(range.Groups[3].Value);
            for (int i = from; i <= to; i++) map[i] = char.ConvertFromUtf32(letter + i - from);
        }
        return map;
    }

    private static int Hex(string digits) => int.Parse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

    [GeneratedRegex("<([0-9A-Fa-f]{4})>\\s*<([0-9A-Fa-f]{4})>\\s*<([0-9A-Fa-f]{4})>")]
    private static partial Regex Range();
}

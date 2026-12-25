using System.Globalization;
using System.Text.RegularExpressions;

namespace RunnersDesk.Server.Settings;

/// <summary>Changes single values in the text of a TOML file and leaves the rest as it is, comments included.</summary>
/// <remarks>
/// Knows only the usual spelling with a section in brackets. The caller has to read the result and check it
/// (<see cref="ResilientTomlConfigurationProvider.TrySave"/>).
/// </remarks>
internal static partial class TomlText
{
    /// <summary>Sets whole numbers in a section; what is missing is added.</summary>
    /// <param name="text">The file.</param>
    /// <param name="section">Name of the section.</param>
    /// <param name="values">The new values by key.</param>
    /// <returns>The changed text; null if the section is written in another way, for example <c>backup.keep_days = 30</c>.</returns>
    public static string? Set(string text, string section, IReadOnlyDictionary<string, int> values)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(values);
        string newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        List<string> lines = text.ReplaceLineEndings("\n").Split('\n').ToList();
        // Our parser would accept the section a second time, but TOML forbids it, and other programs would reject the file.
        if (lines.Any(l => l.TrimStart().StartsWith(section, StringComparison.Ordinal) && l.TrimStart()[section.Length..].TrimStart() is ['.' or '=', ..]))
        {
            return null;
        }

        int start = lines.FindIndex(l => Section().Match(l).Groups[1].Value == section);
        if (start < 0)
        {
            start = AppendSection(lines, section);
        }

        // From the last to the first, so that keys added below the heading end up in the given order.
        foreach ((string key, int value) in values.Reverse())
        {
            string number = value.ToString(CultureInfo.InvariantCulture);
            int next = lines.FindIndex(start + 1, l => l.TrimStart().StartsWith('['));
            int end = next < 0 ? lines.Count : next;
            int at = lines.FindIndex(start + 1, end - start - 1, l => Entry().Match(l).Groups["key"].Value == key);
            if (at < 0)
            {
                lines.Insert(start + 1, $"{key} = {number}");
            }
            else
            {
                lines[at] = Entry().Replace(lines[at], "${before}" + number + "${after}");
            }
        }

        return string.Join(newLine, lines);
    }

    /// <summary>Adds the heading at the end, after an empty line if there is something above it.</summary>
    /// <returns>Index of its line.</returns>
    private static int AppendSection(List<string> lines, string section)
    {
        while (lines is [.., ""])
        {
            lines.RemoveAt(lines.Count - 1);
        }

        if (lines.Count > 0)
        {
            lines.Add("");
        }

        lines.AddRange([$"[{section}]", ""]);
        return lines.Count - 2;
    }

    [GeneratedRegex(@"^\s*\[\s*([\w-]+)\s*\]\s*(?:#.*)?$")]
    private static partial Regex Section();

    // The braces keep "${before}7" from being read as group 17 or the like; the names do the same for the reader.
    [GeneratedRegex(@"^(?<before>\s*(?<key>[\w-]+)\s*=\s*)[^#]*?(?<after>\s*(?:#.*)?)$")]
    private static partial Regex Entry();
}

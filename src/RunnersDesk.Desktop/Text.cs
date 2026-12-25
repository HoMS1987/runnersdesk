using System.Globalization;
using System.Resources;

namespace RunnersDesk.Desktop;

/// <summary>The texts in the language of Windows: German, otherwise English (A-95).</summary>
internal static class Text
{
    private static readonly ResourceManager Texts = new("RunnersDesk.Desktop.Texts.Texts", typeof(Text).Assembly);

    /// <summary>A text.</summary>
    /// <param name="key">Its key in <c>Texts.resx</c>.</param>
    /// <param name="values">Values for its placeholders.</param>
    public static string Get(string key, params object[] values)
    {
        string text = Texts.GetString(key, CultureInfo.CurrentUICulture) ?? throw new InvalidOperationException($"There is no text '{key}'.");
        return values.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, values);
    }

    /// <summary>A text about a number of things, which has a key of its own for exactly one.</summary>
    /// <param name="key">Beginning of the key; <c>One</c> or <c>Many</c> follows.</param>
    /// <param name="count">The number.</param>
    public static string Count(string key, int count) => Get(key + (count == 1 ? "One" : "Many"), count);
}

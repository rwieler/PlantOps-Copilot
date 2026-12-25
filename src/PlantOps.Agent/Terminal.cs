using System.Globalization;

namespace PlantOps.Agent;

internal static class Terminal
{
    /// <summary>
    /// Makes text from a model or a database safe to print: control and formatting characters
    /// could move the cursor or hide part of a message.
    /// </summary>
    public static string Safe(string text) => string.Concat(text.Select(c => c switch
    {
        '\n' or '\t' or '\r' => ' ',
        _ when CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format => '?',
        _ => c,
    }));
}

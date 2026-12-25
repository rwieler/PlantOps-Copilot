using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PlantOps.Domain;

namespace PlantOps.Rag;

/// <summary>
/// Splits Markdown manuals into one chunk per <c>##</c> section, so every result can be cited by
/// its heading. Long sections are split further between paragraphs.
/// </summary>
public static partial class ManualChunker
{
    public const int MaxChunkLength = 1500;

    /// <summary>Reads every Markdown file of a directory.</summary>
    public static IReadOnlyList<ManualChunk> LoadDirectory(string directory)
    {
        var chunks = Directory.EnumerateFiles(directory, "*.md")
            .Order(StringComparer.Ordinal)
            .SelectMany(path => Split(Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();
        return chunks.Count > 0
            ? chunks
            : throw new InvalidDataException($"No manuals found in '{directory}'.");
    }

    public static IReadOnlyList<ManualChunk> Split(string document, string markdown)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(document);
        ArgumentNullException.ThrowIfNull(markdown);

        var title = document;
        var section = "Introduction";
        var body = new StringBuilder();
        var chunks = new List<ManualChunk>();
        foreach (var line in Clean(markdown).Split('\n'))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                section = line[3..].Trim();
            }
            else if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                title = line[2..].Trim();
            }
            else
            {
                body.Append(line.TrimEnd()).Append('\n');
            }
        }

        Flush();
        return chunks;

        void Flush()
        {
            chunks.AddRange(SplitLongText(body.ToString().Trim())
                .Select(text => new ManualChunk(document, title, section, text)));
            body.Clear();
        }
    }

    /// <summary>
    /// Removes what a person reviewing the rendered manual would not see but the model would:
    /// HTML comments and invisible characters.
    /// </summary>
    private static string Clean(string markdown)
    {
        var visible = HtmlComment().Replace(markdown.ReplaceLineEndings("\n"), string.Empty);
        return string.Concat(visible.Where(c => c is '\n' || CharUnicodeInfo.GetUnicodeCategory(c)
            is not (UnicodeCategory.Control or UnicodeCategory.Format)));
    }

    private static IEnumerable<string> SplitLongText(string text)
    {
        var current = new StringBuilder();
        foreach (var paragraph in text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            // A single paragraph over the limit is cut, since the model would silently ignore the excess.
            foreach (var part in paragraph.Chunk(MaxChunkLength).Select(c => new string(c)))
            {
                if (current.Length > 0 && current.Length + part.Length + 2 > MaxChunkLength)
                {
                    yield return current.ToString();
                    current.Clear();
                }

                current.Append(current.Length > 0 ? "\n\n" : string.Empty).Append(part);
            }
        }

        if (current.Length > 0)
        {
            yield return current.ToString();
        }
    }

    // An unclosed comment hides everything after it, so it is removed up to the end.
    [GeneratedRegex(@"<!--.*?(-->|\z)", RegexOptions.Singleline)]
    private static partial Regex HtmlComment();
}

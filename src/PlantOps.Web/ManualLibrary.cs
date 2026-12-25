using System.Text;
using PlantOps.Domain;

namespace PlantOps.Web;

/// <summary>The manuals, as the search sees them. Only loaded documents can be opened, so a name in an address is never used as a path.</summary>
public sealed class ManualLibrary(IReadOnlyList<ManualChunk> chunks)
{
    public IReadOnlyList<ManualChunk> Get(string document) => [.. chunks.Where(c => c.Document == document)];

    public static string Link(string document, string section) =>
        $"manuals/{Uri.EscapeDataString(document)}#{Anchor(section)}";

    /// <summary>An id with only letters, digits and hyphens.</summary>
    public static string Anchor(string section)
    {
        ArgumentNullException.ThrowIfNull(section);

        var anchor = new StringBuilder("s-");
        foreach (var c in section)
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                anchor.Append(char.ToLowerInvariant(c));
            }
            else if (anchor[^1] != '-')
            {
                anchor.Append('-');
            }
        }

        return anchor.ToString().TrimEnd('-');
    }
}

using System.Text.RegularExpressions;

namespace PlantOps.Tests.Shared;

/// <summary>
/// A stand-in for an embedding model: texts that share words get similar vectors. Deterministic,
/// unlike <see cref="string.GetHashCode()"/>, which changes in every process.
/// </summary>
internal static partial class BagOfWords
{
    public static float[] Embed(string text)
    {
        var vector = new float[1024];
        foreach (Match word in Word().Matches(Prefix().Replace(text, string.Empty).ToUpperInvariant()))
        {
            var hash = word.Value.Aggregate(17u, (h, c) => unchecked((h * 31) + c));
            vector[hash % vector.Length] += 1;
        }

        return vector;
    }

    [GeneratedRegex("^search_(document|query): ")]
    private static partial Regex Prefix();

    [GeneratedRegex("[A-Z0-9]{4,}")]
    private static partial Regex Word();
}

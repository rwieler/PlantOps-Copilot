using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace PlantOps.Domain;

/// <summary>
/// A validated equipment identifier such as <c>FILLER-03</c>. Input is trimmed and upper-cased,
/// so an instance always holds the canonical form.
/// </summary>
public sealed partial record EquipmentId
{
    private EquipmentId(string value) => Value = value;

    public string Value { get; }

    public static bool TryParse(string? input, [NotNullWhen(true)] out EquipmentId? id)
    {
        var candidate = input?.Trim().ToUpperInvariant();
        id = candidate is not null && Format().IsMatch(candidate) ? new EquipmentId(candidate) : null;
        return id is not null;
    }

    public static EquipmentId Parse(string input) =>
        TryParse(input, out var id)
            ? id
            : throw new FormatException("Equipment id must look like 'FILLER-03'.");

    public override string ToString() => Value;

    // \z instead of $: $ also matches before a trailing newline.
    [GeneratedRegex(@"\A[A-Z]{2,10}-[0-9]{2}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Format();
}

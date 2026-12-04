using System.Text;

namespace Coldstart.Application.Harvest;

// Treats spellings of one company as equal: "S&K Construction & Remodeling",
// "S&K Construction And Remodeling" and "s&k construction and remodeling, LLC" are the
// same prospect. A local run showed one roofer saved four times under such variants.
// Normalisation: case-insensitive, "&" reads as "and", punctuation is ignored, and a
// trailing legal form (LLC, Inc, Ltd, BV, ...) is dropped.
internal sealed class CompanyNameComparer : IEqualityComparer<string>
{
    public static CompanyNameComparer Instance { get; } = new();

    private static readonly HashSet<string> LegalForms = new(StringComparer.Ordinal)
    {
        "llc", "inc", "incorporated", "ltd", "limited", "corp", "corporation", "co",
        "company", "bv", "nv", "gmbh", "plc", "pllc", "lp", "llp",
    };

    public bool Equals(string? x, string? y) =>
        string.Equals(Normalize(x), Normalize(y), StringComparison.Ordinal);

    public int GetHashCode(string obj) => Normalize(obj).GetHashCode(StringComparison.Ordinal);

    internal static string Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";

        var sb = new StringBuilder(name.Length);
        foreach (var ch in name.ToLowerInvariant())
        {
            if (ch == '&') sb.Append(" and ");
            else if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (ch is '.' or '\'' or '’') continue;   // "B.V." → "bv", "Joe's" → "joes"
            else sb.Append(' ');
        }

        var words = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && LegalForms.Contains(words[^1])) words.RemoveAt(words.Count - 1);
        return string.Join(' ', words);
    }
}

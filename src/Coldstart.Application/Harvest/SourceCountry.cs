using System.Text.RegularExpressions;

namespace Coldstart.Application.Harvest;

// Turns a customer's free-text target geographies ("United States", "Texas", "UK") into
// the two-letter country the country-bound sources search in. Without it every customer
// searched the Netherlands, so a US roofing agency got Dutch job ads that triage then
// threw away for being in the wrong country. Only countries Adzuna serves are mapped.
// Australia is listed before the UK so "New South Wales" is not read as Wales.
// The first geography that maps wins; null means "keep the configured default".
internal static class SourceCountry
{
    private static readonly (string Code, string[] Names)[] Countries =
    [
        ("us", ["united states", "united states of america", "usa", "us", "u.s.", "u.s.a.", "america",
                "alabama", "alaska", "arizona", "arkansas", "california", "colorado", "connecticut",
                "delaware", "florida", "georgia", "hawaii", "idaho", "illinois", "indiana", "iowa",
                "kansas", "kentucky", "louisiana", "maine", "maryland", "massachusetts", "michigan",
                "minnesota", "mississippi", "missouri", "montana", "nebraska", "nevada",
                "new hampshire", "new jersey", "new mexico", "new york", "north carolina",
                "north dakota", "ohio", "oklahoma", "oregon", "pennsylvania", "rhode island",
                "south carolina", "south dakota", "tennessee", "texas", "utah", "vermont",
                "virginia", "washington", "west virginia", "wisconsin", "wyoming", "new england"]),
        ("au", ["australia", "new south wales", "queensland", "victoria", "tasmania"]),
        ("gb", ["united kingdom", "uk", "u.k.", "great britain", "britain", "england", "scotland", "wales", "northern ireland"]),
        ("nl", ["netherlands", "the netherlands", "nederland", "holland"]),
        ("be", ["belgium", "belgie", "belgië", "belgique"]),
        ("de", ["germany", "deutschland"]),
        ("fr", ["france"]),
        ("es", ["spain", "españa"]),
        ("it", ["italy", "italia"]),
        ("at", ["austria", "österreich"]),
        ("ch", ["switzerland", "schweiz", "suisse"]),
        ("pl", ["poland", "polska"]),
        ("ca", ["canada"]),
        ("nz", ["new zealand"]),
    ];

    public static string? From(IEnumerable<string> geographies)
    {
        foreach (var geography in geographies)
        {
            var g = geography.Trim().ToLowerInvariant();
            foreach (var (code, names) in Countries)
                if (names.Any(n => ContainsWord(g, n))) return code;
        }
        return null;
    }

    // Whole-word match, so "us" matches "Texas, US" but not "Russia" or "Australia".
    private static bool ContainsWord(string text, string word) =>
        Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(word)}(?![\p{{L}}\p{{N}}])");
}

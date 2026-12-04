namespace Coldstart.Application.Harvest;

// Directory, review and ad-listing pages say a business exists, not that anything is
// happening there. A local roofing run saved a third of its leads from such pages
// (Birdeye, Bark, Yahoo Local, adproceed ad titles posing as company names). Matched on
// the URL host and its subdomains, so "local.yahoo.com" is caught but "yahoo.com"
// articles are not.
internal static class ListingSiteDenylist
{
    private static readonly string[] Hosts =
    [
        "a-better-place.com", "adproceed.com", "angi.com", "angieslist.com", "bark.com",
        "bbb.org", "birdeye.com", "buildzoom.com", "chamberofcommerce.com", "expertise.com",
        "homeadvisor.com", "houzz.com", "local.yahoo.com", "manta.com", "mapquest.com",
        "neardirectory.com", "nextdoor.com", "porch.com", "threebestrated.com",
        "thumbtack.com", "yellowpages.com", "yelp.com", "trustpilot.com", "checkatrade.com",
        "mybuilder.com", "ratedpeople.com", "werkspot.nl", "telefoonboek.nl",
    ];

    public static bool IsListing(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        var host = uri.Host.ToLowerInvariant();
        // Directory sites keep appearing under new names (local-biz.directory, neardirectory.com).
        if (host.Contains("directory", StringComparison.Ordinal)) return true;
        return Hosts.Any(h => host == h || host.EndsWith("." + h, StringComparison.Ordinal));
    }
}

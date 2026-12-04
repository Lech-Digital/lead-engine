using Coldstart.Application.Harvest;
using FluentAssertions;
using Xunit;

namespace Coldstart.Application.Tests;

public class ListingSiteDenylistTests
{
    [Theory]
    // URLs a local roofing run saved as leads.
    [InlineData("https://reviews.birdeye.com/elite-roofing-166212416208633")]
    [InlineData("https://www.bark.com/en/gb/b/unitedfront-roofing/qq30B")]
    [InlineData("https://local.yahoo.com/info-31233605-los-gatos-roofing-san-jose-ca")]
    [InlineData("https://www.adproceed.com/ads/roof-replacement-zephyrhills-fl")]
    [InlineData("https://us.a-better-place.com/fisher-roofing-i142026.html")]
    [InlineData("https://www.yelp.com/biz/some-roofer")]
    [InlineData("https://local-biz.directory/listing/roof-replacement-fayetteville-ar")]
    public void IsListing_DirectoryOrAdListingUrl_IsTrue(string url)
    {
        var result = ListingSiteDenylist.IsListing(url);

        result.Should().BeTrue();
    }

    [Theory]
    [InlineData("https://www.yahoo.com/news/roofer-expands-123.html")]
    [InlineData("https://skroofingandconstruction.com/roof-repair-berea-oh")]
    [InlineData("https://notyelp.com/page")]
    [InlineData("")]
    [InlineData("not a url")]
    public void IsListing_CompanyNewsOrUnparseableUrl_IsFalse(string url)
    {
        var result = ListingSiteDenylist.IsListing(url);

        result.Should().BeFalse();
    }
}

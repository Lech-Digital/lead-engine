using Coldstart.Application.Harvest;
using FluentAssertions;
using Xunit;

namespace Coldstart.Application.Tests;

public class SourceCountryTests
{
    [Theory]
    [InlineData("United States", "us")]
    [InlineData("Texas", "us")]
    [InlineData("Dallas, TX, USA", "us")]
    [InlineData("New England", "us")]
    [InlineData("UK", "gb")]
    [InlineData("England", "gb")]
    [InlineData("New South Wales", "au")]
    [InlineData("Nederland", "nl")]
    [InlineData("Benelux, Belgium", "be")]
    public void From_KnownGeography_MapsToCountryCode(string geography, string expected)
    {
        var result = SourceCountry.From([geography]);

        result.Should().Be(expected);
    }

    [Fact]
    public void From_SeveralGeographies_FirstMappableOneWins()
    {
        var result = SourceCountry.From(["Europe", "Germany", "United States"]);

        result.Should().Be("de");
    }

    [Theory]
    [InlineData("Russia")]
    [InlineData("Europe")]
    [InlineData("")]
    public void From_UnmappableGeography_ReturnsNull(string geography)
    {
        var result = SourceCountry.From([geography]);

        result.Should().BeNull();
    }

    [Fact]
    public void From_NoGeographies_ReturnsNull()
    {
        var result = SourceCountry.From([]);

        result.Should().BeNull();
    }
}

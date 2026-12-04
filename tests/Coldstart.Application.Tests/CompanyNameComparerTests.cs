using Coldstart.Application.Harvest;
using FluentAssertions;
using Xunit;

namespace Coldstart.Application.Tests;

public class CompanyNameComparerTests
{
    [Theory]
    [InlineData("S&K Construction & Remodeling", "S&K Construction And Remodeling")]
    [InlineData("S&K Construction & Remodeling", "s&k construction & remodeling")]
    [InlineData("Northwest Quality Roofing LLC", "Northwest Quality Roofing")]
    [InlineData("Acme, Inc.", "ACME")]
    [InlineData("Fietsly B.V.", "Fietsly")]
    public void Equals_SpellingVariantsOfOneCompany_AreEqual(string a, string b)
    {
        var result = CompanyNameComparer.Instance.Equals(a, b);

        result.Should().BeTrue();
        CompanyNameComparer.Instance.GetHashCode(a).Should().Be(CompanyNameComparer.Instance.GetHashCode(b));
    }

    [Theory]
    [InlineData("Avatar Roofing", "Avatar Roofing Pros")]
    [InlineData("Elite Roofing", "Elite Roofing Texas")]
    public void Equals_DifferentCompanies_AreNotEqual(string a, string b)
    {
        var result = CompanyNameComparer.Instance.Equals(a, b);

        result.Should().BeFalse();
    }

    [Fact]
    public void Normalize_NameThatIsOnlyALegalForm_IsKept()
    {
        var result = CompanyNameComparer.Normalize("Company");

        result.Should().Be("company");
    }
}

using Coldstart.Application.Harvest;
using Coldstart.Application.Ports;
using Coldstart.Domain;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Coldstart.Application.Tests;

// The real company name of a web hit is only known after triage or enrichment (the item's
// Author is the site's host), so duplicates have to be caught there, including leads saved
// earlier in the same run. Also covers the customer's geography steering source country.
public class HarvestCompanyDedupTests
{
    private static readonly HarvestTargeting Targeting =
        new("offer", ["outbound"], ["hiring"], [], "Acme", "", 0.4, 10);

    private static ICustomerRepository CustomersReturning(Guid cid, Customer customer)
    {
        var customers = Substitute.For<ICustomerRepository>();
        customers.GetAsync(new CustomerId(cid), Arg.Any<CancellationToken>()).Returns(customer);
        return customers;
    }

    private static ILeadRepository LeadsHolding(params Lead[] existing)
    {
        var leads = Substitute.For<ILeadRepository>();
        leads.ExistsByFingerprintAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        leads.ForCustomerAsync(Arg.Any<CustomerId>(), Arg.Any<CancellationToken>()).Returns(existing);
        return leads;
    }

    private static ILeadEnricher EnricherNaming(Func<RawItem, string> company)
    {
        var enricher = Substitute.For<ILeadEnricher>();
        enricher.EnrichAsync(Arg.Any<RawItem>(), Arg.Any<NicheOptions>(), Arg.Any<SignalResult>(),
                Arg.Any<SenderContext>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(ci => new EnrichmentResult(Fit.Yes, "s", "subj", "draft", company(ci.Arg<RawItem>())));
        return enricher;
    }

    private static RawItem Item(string id) =>
        new("fake", id, "", "hiring outbound SDR", "example.com", $"https://example.com/{id}", "");

    [Fact]
    public async Task RunForCustomerAsync_TwoPagesAboutOneCompanyInOneRun_SavesItOnce()
    {
        var cid = Guid.NewGuid();
        var leads = LeadsHolding();
        var enricher = EnricherNaming(i => i.ExternalId == "a" ? "S&K Construction & Remodeling" : "S&K Construction And Remodeling");
        var sut = new HarvestLeads([new HarvestLeadsTests.FakeSource(Item("a"), Item("b"))], enricher,
            HarvestLeadsTests.AlwaysFitTriage(), HarvestLeadsTests.NoSecondaryContext(), leads,
            CustomersReturning(cid, Customer.Create("Acme")), HarvestLeadsTests.NoSuppressions(),
            HarvestLeadsTests.Niche(), Substitute.For<ITenantScope>());

        var report = await sut.RunForCustomerAsync(cid, Targeting, CancellationToken.None);

        report.Saved.Should().Be(1);
        report.DropReasons["duplicate-company-after-enrichment"].Should().Be(1);
        await leads.Received(1).AddAsync(Arg.Any<Lead>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RunForCustomerAsync_TriageNamesACompanyAlreadyHeld_SkipsEnrichment()
    {
        var cid = Guid.NewGuid();
        var held = Lead.Create(new CustomerId(cid), "Avatar Roofing", Fit.Yes, "s", "d", DateTimeOffset.UtcNow);
        var enricher = EnricherNaming(_ => "Avatar Roofing");
        var triage = Substitute.For<ILeadTriage>();
        triage.JudgeAsync(Arg.Any<RawItem>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new TriageVerdict(TriageDecision.Fit, "Avatar Roofing LLC", [], []));
        var sut = new HarvestLeads([new HarvestLeadsTests.FakeSource(Item("a"))], enricher, triage,
            HarvestLeadsTests.NoSecondaryContext(), LeadsHolding(held), CustomersReturning(cid, Customer.Create("Acme")),
            HarvestLeadsTests.NoSuppressions(), HarvestLeadsTests.Niche(), Substitute.For<ITenantScope>());

        var report = await sut.RunForCustomerAsync(cid, Targeting, CancellationToken.None);

        report.Saved.Should().Be(0);
        report.DropReasons["duplicate-company-after-triage"].Should().Be(1);
        await enricher.DidNotReceive().EnrichAsync(Arg.Any<RawItem>(), Arg.Any<NicheOptions>(), Arg.Any<SignalResult>(),
            Arg.Any<SenderContext>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RunForCustomerAsync_CompanyOnlyHeldAsLlmRejected_IsSavedAgain()
    {
        var cid = Guid.NewGuid();
        var rejected = Lead.Create(new CustomerId(cid), "Valiant Roofing", Fit.No, "-", "-", DateTimeOffset.UtcNow);
        rejected.Reject();
        var leads = LeadsHolding(rejected);
        var sut = new HarvestLeads([new HarvestLeadsTests.FakeSource(Item("a"))], EnricherNaming(_ => "Valiant Roofing"),
            HarvestLeadsTests.AlwaysFitTriage(), HarvestLeadsTests.NoSecondaryContext(), leads,
            CustomersReturning(cid, Customer.Create("Acme")), HarvestLeadsTests.NoSuppressions(),
            HarvestLeadsTests.Niche(), Substitute.For<ITenantScope>());

        var report = await sut.RunForCustomerAsync(cid, Targeting, CancellationToken.None);

        report.Saved.Should().Be(1);
        await leads.Received(1).AddAsync(Arg.Is<Lead>(l => l.Company == "Valiant Roofing"), Arg.Any<CancellationToken>());
    }

    private sealed class CapturingSource(string name = "fake") : ILeadSource
    {
        public NicheOptions? Seen { get; private set; }
        public string Name => name;
        public double BaseScore => 0;
        public double ScoreWeight => 1;
        public bool Enabled => true;

        public Task<IReadOnlyList<RawItem>> FetchAsync(NicheOptions runNiche, CancellationToken ct)
        {
            Seen = runNiche;
            return Task.FromResult<IReadOnlyList<RawItem>>([]);
        }
    }

    [Fact]
    public async Task RunForCustomerAsync_CustomerTargetsAUsState_SourcesSearchTheUsWithoutChangingSharedConfig()
    {
        var cid = Guid.NewGuid();
        var customer = Customer.Create("magnusads");
        customer.UpdateTargeting(Coldstart.Domain.Targeting.Create(["roofing"], ["Texas"], [], null, null, [], []));
        var niche = HarvestLeadsTests.Niche();
        var source = new CapturingSource();
        var sut = new HarvestLeads([source], EnricherNaming(_ => "x"), HarvestLeadsTests.AlwaysFitTriage(),
            HarvestLeadsTests.NoSecondaryContext(), LeadsHolding(), CustomersReturning(cid, customer),
            HarvestLeadsTests.NoSuppressions(), niche, Substitute.For<ITenantScope>());

        await sut.RunForCustomerAsync(cid, Targeting, CancellationToken.None);

        source.Seen!.Adzuna.Country.Should().Be("us");
        source.Seen.WebSearch.Country.Should().Be("us");
        niche.Adzuna.Country.Should().Be("nl");
        niche.WebSearch.Country.Should().Be("nl");
    }

    [Fact]
    public async Task RunForCustomerAsync_CustomerWithoutGeography_KeepsConfiguredCountry()
    {
        var cid = Guid.NewGuid();
        var source = new CapturingSource();
        var sut = new HarvestLeads([source], EnricherNaming(_ => "x"), HarvestLeadsTests.AlwaysFitTriage(),
            HarvestLeadsTests.NoSecondaryContext(), LeadsHolding(), CustomersReturning(cid, Customer.Create("Acme")),
            HarvestLeadsTests.NoSuppressions(), HarvestLeadsTests.Niche(), Substitute.For<ITenantScope>());

        await sut.RunForCustomerAsync(cid, Targeting, CancellationToken.None);

        source.Seen!.Adzuna.Country.Should().Be("nl");
    }

    [Theory]
    [InlineData("United States", false)]
    [InlineData("Netherlands", true)]
    public async Task RunForCustomerAsync_DutchFeed_RunsOnlyForDutchOrUnsetGeography(string geography, bool expectedToRun)
    {
        var cid = Guid.NewGuid();
        var customer = Customer.Create("Agency");
        customer.UpdateTargeting(Coldstart.Domain.Targeting.Create(["roofing"], [geography], [], null, null, [], []));
        var dutch = new CapturingSource("funding-nl");
        var other = new CapturingSource("adzuna");
        var sut = new HarvestLeads([dutch, other], EnricherNaming(_ => "x"), HarvestLeadsTests.AlwaysFitTriage(),
            HarvestLeadsTests.NoSecondaryContext(), LeadsHolding(), CustomersReturning(cid, customer),
            HarvestLeadsTests.NoSuppressions(), HarvestLeadsTests.Niche(), Substitute.For<ITenantScope>());

        await sut.RunForCustomerAsync(cid, Targeting, CancellationToken.None);

        (dutch.Seen is not null).Should().Be(expectedToRun);
        other.Seen.Should().NotBeNull();
    }

    [Fact]
    public async Task RunForCustomerAsync_UsCustomerWhoTurnedOffASource_StaysOff()
    {
        var cid = Guid.NewGuid();
        var customer = Customer.Create("Agency");
        customer.UpdateTargeting(Coldstart.Domain.Targeting.Create(["roofing"], ["Texas"], [], null, null, [], []));
        customer.ConfigureSources(["websearch"]);
        var adzuna = new CapturingSource("adzuna");
        var sut = new HarvestLeads([adzuna], EnricherNaming(_ => "x"), HarvestLeadsTests.AlwaysFitTriage(),
            HarvestLeadsTests.NoSecondaryContext(), LeadsHolding(), CustomersReturning(cid, customer),
            HarvestLeadsTests.NoSuppressions(), HarvestLeadsTests.Niche(), Substitute.For<ITenantScope>());

        await sut.RunForCustomerAsync(cid, Targeting, CancellationToken.None);

        adzuna.Seen.Should().BeNull();
    }
}

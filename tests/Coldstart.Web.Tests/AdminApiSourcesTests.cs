using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coldstart.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coldstart.Web.Tests;

public sealed class AdminApiSourcesTests(ColdstartWebFactory factory) : IClassFixture<ColdstartWebFactory>
{
    private HttpClient Client()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Admin-Key", ColdstartWebFactory.TestAdminKey);
        return client;
    }

    private async Task<Guid> InviteAsync(HttpClient client, string email, string company)
    {
        var invite = await client.PostAsJsonAsync("/api/admin/invites", new { email, company, niche = "roofing contractors" });
        return (await invite.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("customerId").GetGuid();
    }

    private async Task<string?> EnabledSourcesAsync(Guid customerId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ColdstartDbContext>();
        return (await db.Customers.IgnoreQueryFilters().ToListAsync()).Single(c => c.Id.Value == customerId).EnabledSourcesCsv;
    }

    [Fact]
    public async Task SetSources_KnownNames_SavesThemOnTheCustomer()
    {
        using var client = Client();
        var id = await InviteAsync(client, "sources-set@example.com", "Sources Set LLC");

        var response = await client.PostAsJsonAsync($"/api/admin/customers/{id}/sources", new { sources = new[] { "adzuna", "websearch" } });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await EnabledSourcesAsync(id)).Should().Be("adzuna,websearch");
    }

    [Fact]
    public async Task SetSources_EmptyList_SwitchesEverySourceBackOn()
    {
        using var client = Client();
        var id = await InviteAsync(client, "sources-all@example.com", "Sources All LLC");
        await client.PostAsJsonAsync($"/api/admin/customers/{id}/sources", new { sources = new[] { "adzuna" } });

        var response = await client.PostAsJsonAsync($"/api/admin/customers/{id}/sources", new { sources = Array.Empty<string>() });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await EnabledSourcesAsync(id)).Should().BeNull();
    }

    [Fact]
    public async Task SetSources_UnknownName_Returns400AndChangesNothing()
    {
        using var client = Client();
        var id = await InviteAsync(client, "sources-bad@example.com", "Sources Bad LLC");

        var response = await client.PostAsJsonAsync($"/api/admin/customers/{id}/sources", new { sources = new[] { "adzuna", "yelp" } });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("yelp");
        (await EnabledSourcesAsync(id)).Should().BeNull();
    }

    [Fact]
    public async Task SetSources_UnknownCustomer_Returns404()
    {
        using var client = Client();

        var response = await client.PostAsJsonAsync($"/api/admin/customers/{Guid.NewGuid()}/sources", new { sources = new[] { "adzuna" } });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Invite_BehindTheTlsProxy_SetPasswordLinkIsHttps()
    {
        using var client = Client();
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await client.PostAsJsonAsync("/api/admin/invites",
            new { email = "https-link@example.com", company = "Https Link LLC", niche = "roofing contractors" });

        var link = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("setPasswordLink").GetString();
        link.Should().StartWith("https://");
    }
}

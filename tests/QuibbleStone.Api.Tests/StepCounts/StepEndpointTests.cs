// ----------------------------------------------------------------------------
//  StepEndpointTests - what a browser may report, and who may read the totals
//  (analytics/02, AC-02, AC-04, AC-05).
// ----------------------------------------------------------------------------

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuibbleStone.Api.Admin;
using QuibbleStone.Api.StepCounts;

namespace QuibbleStone.Api.Tests.StepCounts;

public sealed class StepEndpointTests : IDisposable
{
    private const string Operator = "ops@quibblestone.com";
    private readonly WebApplicationFactory<Program> _app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        builder.UseEnvironment("Development").ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection([new("Operator:AllowedEmails:0", Operator)])));

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Only_invite_steps_are_accepted_from_a_browser()
    {
        var browser = _app.CreateClient();
        object?[] bodies =
        [
            new { step = StepNames.InviteOpened },
            new { step = StepNames.InviteOpened, code = "ABCD", name = "Maple" }, // extra fields go nowhere
            new { step = StepNames.RoomCreated }, // only the server may count this one
            new { step = "Maple in room ABCD" },
            new { },
        ];
        foreach (var body in bodies)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await browser.PostAsJsonAsync("/api/steps", body)).StatusCode);
        }

        var result = await OperatorClient().GetFromJsonAsync<StepTotalsResult>("/api/admin/step-totals?period=today");

        var (step, total) = Assert.Single(result!.Totals);
        Assert.Equal((StepNames.InviteOpened, 2L), (step, total));
    }

    [Fact]
    public async Task Only_an_operator_can_read_the_totals()
    {
        var response = await _app.CreateClient().GetAsync("/api/admin/step-totals?period=week");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_period_is_refused()
    {
        var response = await OperatorClient().GetAsync("/api/admin/step-totals?period=forever");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("today", "2026-03-01", "2026-03-01")]
    [InlineData("yesterday", "2026-02-28", "2026-02-28")]
    [InlineData("week", "2026-02-23", "2026-03-01")]
    [InlineData("month", "2026-01-31", "2026-03-01")]
    [InlineData("year", "2025-03-02", "2026-03-01")]
    public void A_period_covers_the_days_it_says(string period, string from, string to) =>
        Assert.Equal(
            (DateOnly.Parse(from), DateOnly.Parse(to)),
            StepTotalsController.RangeFor(period, new DateOnly(2026, 3, 1)));

    private HttpClient OperatorClient()
    {
        var protector = _app.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(OperatorSession.OperatorSessionPurpose).ToTimeLimitedDataProtector();
        var credential = protector.Protect(
            $"{Operator}|{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}", TimeSpan.FromHours(1));
        var client = _app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credential);
        return client;
    }
}

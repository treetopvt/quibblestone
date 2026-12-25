// ----------------------------------------------------------------------------
//  StoryPackTests - the authored packs hold up to the same bar as the free library, and
//  the shelf endpoint hands a pack's text only to a family that owns it.
//
//  The web's seedLibrary.test.ts guards the bundled stories. Pack stories never reach the
//  web bundle, so the same content rules are checked here.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Billing;
using QuibbleStone.Api.Content;
using QuibbleStone.Api.Controllers;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Safety;

namespace QuibbleStone.Api.Tests;

public class StoryPackTests
{
    private const string Buyer = "buyer@example.com";

    // The web's BlankCategory union (web/src/engine/template.ts).
    private static readonly HashSet<string> Categories =
        ["adjective", "noun", "plural-noun", "verb", "name", "place", "exclamation", "number"];

    public static TheoryData<string> StoryIds() => new(StoryPackLibrary.Packs.SelectMany(p => p.Stories).Select(s => s.Id));

    // ---- content ----------------------------------------------------------------

    [Theory]
    [InlineData("spooky")]
    [InlineData("road-trip")]
    public void Each_pack_holds_the_twelve_stories_the_shop_promises(string packId)
    {
        var pack = Assert.Single(StoryPackLibrary.Packs, p => p.PackId == packId);
        Assert.Equal(12, pack.Stories.Count);
        Assert.All(pack.Stories, story => Assert.StartsWith(packId + "-", story.Id));
        // Something for every room: short tales, tales for a 10-player room, and Word Bank.
        Assert.Contains(pack.Stories, story => story.Blanks.Count <= 6);
        Assert.Contains(pack.Stories, story => story.Blanks.Count >= 10);
        Assert.Contains(pack.Stories, story => story.WordBank is { Count: > 0 });
    }

    [Fact]
    public void Every_pack_on_sale_has_stories_and_every_pack_with_stories_is_on_sale()
    {
        var sold = new ProductCatalog().PaywallProducts(new StripeOptions().ForMode(StripeMode.Test))
            .SelectMany(p => p.CapabilityKeys)
            .Where(key => key.StartsWith(EntitlementCatalog.PackPrefix, StringComparison.Ordinal))
            .Order();

        Assert.Equal(StoryPackLibrary.Packs.Select(p => EntitlementCatalog.Pack(p.PackId)).Order(), sold);
    }

    [Fact]
    public void Story_ids_are_unique_across_the_whole_catalog()
    {
        var ids = new TemplateCatalog().Entries.Select(e => e.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(StoryIds))]
    public void Every_pack_story_is_complete_and_family_safe(string id)
    {
        var story = StoryPackLibrary.FindStory(id)!;
        var blanks = story.Blanks;

        Assert.True(story.Tags is { FamilySafe: true, AgeRating: "all-ages" });
        // Quick is 4-6 blanks and full is 8 or more; 7 is the borderline the guide avoids.
        Assert.True(blanks.Count is (>= 4 and <= 6) or (>= 8 and <= 12), $"{blanks.Count} blanks");
        Assert.Equal(blanks.Count, blanks.Select(b => b.Id).Distinct().Count());
        Assert.All(story.Body, segment => Assert.True(
            segment is { Type: "text", Text.Length: > 0, Blank: null } or { Type: "blank", Text: null, Blank: not null }));
        Assert.All(blanks, blank =>
        {
            Assert.Contains(blank.Category, Categories);
            Assert.Equal(3, blank.SparkWords.Count);
            Assert.All([blank.CategoryLabel, blank.Prompt, blank.SubHint, .. blank.SparkWords], copy => Assert.False(string.IsNullOrWhiteSpace(copy)));
        });
        // Word Bank mode shows only words of the blank's own type, so each type needs some.
        Assert.All(story.WordBank is null ? [] : blanks, blank => Assert.Contains(story.WordBank!, w => w.Category == blank.Category));
    }

    [Theory]
    [MemberData(nameof(StoryIds))]
    public async Task Every_word_a_pack_suggests_passes_the_games_own_safety_filter(string id)
    {
        var story = StoryPackLibrary.FindStory(id)!;
        var filter = new ContentSafetyFilter();

        foreach (var word in story.Blanks.SelectMany(b => b.SparkWords).Concat((story.WordBank ?? []).Select(w => w.Word)))
        {
            Assert.True((await filter.CheckAsync(word)).IsAllowed, word);
        }
    }

    [Fact]
    public void A_story_serializes_to_the_shape_the_web_engine_reads()
    {
        var json = JsonSerializer.SerializeToElement(StoryPackLibrary.FindStory("spooky-pumpkin-problem"), JsonSerializerOptions.Web);

        Assert.Equal(["id", "title", "body", "tags"], json.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["type", "text"], json.GetProperty("body")[0].EnumerateObject().Select(p => p.Name));
        Assert.Equal(["type", "blank"], json.GetProperty("body")[1].EnumerateObject().Select(p => p.Name));
    }

    // ---- GET /api/packs -----------------------------------------------------------

    private static async Task<PackView> SpookyFor(params EntitlementGrant[]? held) =>
        Assert.Single(await ShelfFor(held), p => p.PackId == "spooky");

    private static async Task<IReadOnlyList<PackView>> ShelfFor(params EntitlementGrant[]? held)
    {
        var accounts = new InMemoryAccountStore();
        var grants = new InMemoryEntitlementGrantStore();
        var credentials = new PurchaserCredentialService(new EphemeralDataProtectionProvider());
        var http = new DefaultHttpContext();
        if (held is not null)
        {
            var account = await accounts.CreateOrGetAsync(Buyer);
            foreach (var grant in held)
            {
                await grants.PutGrantAsync(account.Id, grant);
            }
            http.Request.Headers.Authorization = "Bearer " + credentials.Protect(Buyer);
        }

        var devices = new FamilyDeviceLinkService(new InMemoryFamilyLinkCodeStore(), new InMemoryFamilyDeviceTokenStore());
        var resolver = new FamilyCapabilityResolver(
            credentials,
            devices,
            accounts,
            new StoredValueEntitlementService(new DefaultUnlockedEntitlementService(), accounts, grants, TestSystemFlags.AllEnabled()),
            new AdultSignalResolutionService(credentials, devices));
        var controller = new PacksController(resolver) { ControllerContext = new ControllerContext { HttpContext = http } };

        var ok = Assert.IsType<OkObjectResult>((await controller.Get(CancellationToken.None)).Result);
        return Assert.IsAssignableFrom<IReadOnlyList<PackView>>(ok.Value);
    }

    [Fact]
    public async Task The_shelf_shows_a_locked_pack_without_its_text()
    {
        PackView[] locked =
        [
            await SpookyFor(null),                                                                         // anonymous
            await SpookyFor(),                                                                             // signed in, bought nothing
            await SpookyFor(new EntitlementGrant("pack.spooky", DateTimeOffset.UtcNow.AddSeconds(-1), GrantSource.OneTime)), // refunded
        ];

        Assert.All(locked, pack =>
        {
            Assert.False(pack.Owned);
            Assert.Null(pack.Stories);
            Assert.Equal(12, pack.StoryCount);
        });
    }

    [Theory]
    [InlineData("pack.spooky")]
    [InlineData(EntitlementCatalog.LibraryFull)]
    public async Task An_owner_gets_every_story(string capability)
    {
        var pack = await SpookyFor(new EntitlementGrant(capability, null, GrantSource.OneTime));

        Assert.True(pack.Owned);
        Assert.Equal(12, pack.Stories!.Count);
    }

    [Fact]
    public async Task The_family_plan_opens_every_pack_and_one_pack_opens_only_itself()
    {
        var plan = await ShelfFor(new EntitlementGrant(EntitlementCatalog.LibraryFull, null, GrantSource.Subscription));
        var roadTripOnly = await ShelfFor(new EntitlementGrant("pack.road-trip", null, GrantSource.OneTime));

        Assert.All(plan, pack => Assert.True(pack.Owned));
        Assert.Equal(["road-trip"], roadTripOnly.Where(pack => pack.Owned).Select(pack => pack.PackId));
        Assert.All(roadTripOnly.Where(pack => !pack.Owned), pack => Assert.Null(pack.Stories));
    }
}

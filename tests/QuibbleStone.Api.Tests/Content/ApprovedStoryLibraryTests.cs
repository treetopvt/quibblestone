// ----------------------------------------------------------------------------
//  ApprovedStoryLibraryTests - which approved stories players may be dealt, and what
//  happens when storage or the safety filter gets in the way (ai-content-factory/03).
//  StoryFactoryApiTests covers approve -> play -> withdraw over HTTP.
// ----------------------------------------------------------------------------

using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Ai;
using QuibbleStone.Api.Content;
using QuibbleStone.Api.Content.Factory;
using QuibbleStone.Api.Controllers;
using QuibbleStone.Api.Safety;
using QuibbleStone.Api.Settings;
using QuibbleStone.Api.Tests.Ai;

namespace QuibbleStone.Api.Tests.Content;

public class ApprovedStoryLibraryTests
{
    [Fact]
    public async Task Only_approved_stories_are_playable()
    {
        var store = new FlakyStore();
        await store.SaveAsync(Candidate("ai-yes"));
        await store.SaveAsync(Candidate("ai-waiting", StoryCandidateStatus.Pending));
        await store.SaveAsync(Candidate("ai-no", StoryCandidateStatus.Rejected));

        var library = Library(store);
        await library.RefreshAsync();

        Assert.Equal("ai-yes", Assert.Single(library.Stories).Id);
        Assert.Null(library.Find("ai-waiting"));
        Assert.Null(library.Find("ai-no"));
    }

    [Fact]
    public async Task A_storage_outage_keeps_the_last_good_copy()
    {
        var store = new FlakyStore();
        await store.SaveAsync(Candidate("ai-1"));
        var library = Library(store);
        await library.RefreshAsync();

        store.Down = true;
        await library.RefreshAsync();

        Assert.Single(library.Entries);
    }

    [Fact]
    public async Task A_story_the_filter_now_blocks_is_not_played_and_returns_if_the_filter_recovers()
    {
        var store = new FlakyStore();
        await store.SaveAsync(Candidate("ai-1"));
        var filter = new ToggleFilter { BlockEverything = true };
        var library = Library(store, filter);

        await library.RefreshAsync();
        Assert.Empty(library.Stories);

        filter.BlockEverything = false;
        await library.RefreshAsync();
        Assert.Single(library.Stories);
    }

    [Fact]
    public async Task Teen_plus_stories_reach_solo_play_only_with_the_adult_signal()
    {
        var store = new FlakyStore();
        await store.SaveAsync(Candidate("ai-family"));
        await store.SaveAsync(Candidate("ai-teen", familySafe: false));
        var library = Library(store);
        await library.RefreshAsync();

        async Task<string[]> IdsAsync(bool adult)
        {
            var controller = new StoriesController(library, new FixedAdultSignal(adult))
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            };
            var ok = Assert.IsType<OkObjectResult>((await controller.Get(CancellationToken.None)).Result);
            return Assert.IsAssignableFrom<IReadOnlyList<StoryTemplate>>(ok.Value).Select(story => story.Id).Order().ToArray();
        }

        Assert.Equal(["ai-family"], await IdsAsync(adult: false));
        Assert.Equal(["ai-family", "ai-teen"], await IdsAsync(adult: true));
        // Group play reads the same flag, through the same gate as every other story.
        Assert.False(Assert.Single(new TemplateCatalog(library).Entries, entry => entry.Id == "ai-teen").FamilySafe);
    }

    [Fact]
    public void Maps_to_the_shape_the_web_engine_reads()
    {
        var candidate = Candidate("ai-1");
        var story = ApprovedStoryLibrary.ToTemplate(candidate, StoryScript.Parse(candidate.Script).Draft!);
        var json = JsonSerializer.SerializeToElement(story, JsonSerializerOptions.Web);

        Assert.Equal(["id", "title", "body", "tags", "wordBank"], json.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["type", "text"], json.GetProperty("body")[0].EnumerateObject().Select(p => p.Name));
        Assert.Equal(["type", "blank"], json.GetProperty("body")[1].EnumerateObject().Select(p => p.Name));
        Assert.Equal(["b1", "b2", "b3", "b4"], story.Blanks.Select(blank => blank.Id));
        Assert.Equal(new StoryWord("adjective", "giant"), story.WordBank![0]);
        Assert.Equal(new TemplateCatalogEntry("ai-1", FamilySafe: true, BlankCount: 4, HasWordBank: true), TemplateCatalogEntry.For(story));
    }

    private static StoryCandidate Candidate(
        string id, StoryCandidateStatus status = StoryCandidateStatus.Approved, bool familySafe = true) =>
        new(id, "batch", StoryScriptTests.Valid, familySafe, status, "test-model", DateTimeOffset.UtcNow, null);

    private static ApprovedStoryLibrary Library(IStoryCandidateStore store, IContentSafetyFilter? filter = null) => new(
        store,
        AiFeatureTestKit.Switch(new SelfCheckedFilter(), SettingsCatalog.AiStoriesPlayEnabled),
        new AiOutputModerator(filter ?? new SelfCheckedFilter(), new NoOpAiContentSafetyScreen(), NullLogger<AiOutputModerator>.Instance),
        NullLogger<ApprovedStoryLibrary>.Instance);

    private sealed class FixedAdultSignal(bool adult) : IAdultSignalResolver
    {
        public Task<bool> ResolveAdultSignalAsync(string? credential, CancellationToken cancellationToken = default) =>
            Task.FromResult(adult);
    }

    private sealed class ToggleFilter : IContentSafetyFilter
    {
        public bool BlockEverything { get; set; }

        public ValueTask<ContentSafetyResult> CheckAsync(string? candidate, CancellationToken cancellationToken = default) =>
            new(BlockEverything ? ContentSafetyResult.Blocked("blocked") : ContentSafetyResult.Allowed);
    }

    /// <summary>The in-memory store with a switch that makes reads fail.</summary>
    private sealed class FlakyStore : IStoryCandidateStore
    {
        private readonly InMemoryStoryCandidateStore _inner = new();

        public bool Down { get; set; }

        public Task<IReadOnlyList<StoryCandidate>> ListAsync(StoryCandidateStatus status, CancellationToken cancellationToken = default) =>
            Down ? throw new InvalidOperationException("storage is down") : _inner.ListAsync(status, cancellationToken);

        public Task<StoryCandidate?> GetAsync(string id, CancellationToken cancellationToken = default) => _inner.GetAsync(id, cancellationToken);

        public Task SaveAsync(StoryCandidate candidate, CancellationToken cancellationToken = default) => _inner.SaveAsync(candidate, cancellationToken);

        public Task DeleteAsync(string id, CancellationToken cancellationToken = default) => _inner.DeleteAsync(id, cancellationToken);
    }
}

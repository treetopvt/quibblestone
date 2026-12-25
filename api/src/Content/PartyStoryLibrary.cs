// ----------------------------------------------------------------------------
//  PartyStoryLibrary - the adults-only party stories (game-modes/09).
//
//  WHERE THEY LIVE: src/Content/Party/*.json, embedded in the API. They are never in the
//  web bundle and no REST endpoint returns them. The one way out is the hub sending a
//  story to the players of an adults-only party room with their round.
//
//  WHY NOT A PACK (StoryPackLibrary): packs are listed in the shop, unlocked by the family
//  plan, and playable solo. None of that may happen to these. Keeping them in a separate
//  library means a change to packs cannot leak them.
//
//  A malformed file fails at startup, so the tests catch it before a deploy.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Text.Json;

namespace QuibbleStone.Api.Content;

/// <summary>Loads the embedded party stories once and serves them. Pure read-only data.</summary>
public static class PartyStoryLibrary
{
    private const string ResourcePrefix = "QuibbleStone.Api.Party.";

    private static readonly IReadOnlyDictionary<string, StoryTemplate> StoriesById;

    static PartyStoryLibrary()
    {
        Stories = Load();
        StoriesById = Stories.ToDictionary(story => story.Id, StringComparer.Ordinal);
        // FamilySafe is forced off here, not read from the file, so a wrong tag in a story
        // can never make it family content.
        CatalogEntries = Stories
            .Select(story => new TemplateCatalogEntry(
                story.Id,
                FamilySafe: false,
                story.Blanks.Count,
                HasWordBank: story.WordBank is { Count: > 0 },
                AdultsOnly: true))
            .ToList();
    }

    /// <summary>Every party story, in file order.</summary>
    public static IReadOnlyList<StoryTemplate> Stories { get; }

    /// <summary>The stories as selection-pipeline entries, all marked adults-only.</summary>
    public static IReadOnlyList<TemplateCatalogEntry> CatalogEntries { get; }

    /// <summary>A party story by id, or null.</summary>
    public static StoryTemplate? FindStory(string templateId) => StoriesById.GetValueOrDefault(templateId);

    private static List<StoryTemplate> Load()
    {
        var assembly = typeof(PartyStoryLibrary).Assembly;
        var stories = new List<StoryTemplate>();
        foreach (var name in assembly.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            {
                continue;
            }
            using var stream = assembly.GetManifestResourceStream(name)!;
            stories.AddRange(JsonSerializer.Deserialize<List<StoryTemplate>>(stream, JsonSerializerOptions.Web)
                ?? throw new InvalidOperationException($"Party story file {name} is empty."));
        }
        return stories;
    }
}

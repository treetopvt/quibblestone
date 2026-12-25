// ----------------------------------------------------------------------------
//  StoryPackLibrary - the paid story packs, and who may play them.
//
//  WHERE A PACK LIVES: one embedded JSON file per pack, src/Content/Packs/<packId>.json.
//  Adding a pack is adding a file, plus a product in Billing/ProductCatalog.cs and a price
//  id in config. The text stays on the server: it reaches a browser only through a round
//  the host unlocked, or GET /api/packs for a family that owns it.
//
//  WHO MAY PLAY A PACK (StoryPackAccess): a session holding "pack.<id>" (bought alone) or
//  "library.full" (the family plan). In a room, the HOST's session decides and everyone in
//  the room plays along for free.
//
//  A MALFORMED PACK FAILS AT STARTUP, not mid-game: the files ship inside the binary, so
//  the tests catch it before a deploy.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Text.Json;
using QuibbleStone.Api.Entitlements;

namespace QuibbleStone.Api.Content;

/// <summary>One paid pack: its shop copy and its stories.</summary>
/// <param name="PackId">Stable id. The capability key is "pack." plus this.</param>
/// <param name="Title">Display name, e.g. "Spooky Pack".</param>
/// <param name="Description">One plain sentence about what is inside.</param>
/// <param name="Stories">The pack's stories.</param>
public sealed record StoryPack(string PackId, string Title, string Description, IReadOnlyList<StoryTemplate> Stories);

/// <summary>Loads the embedded packs once and serves them. Pure read-only data.</summary>
public static class StoryPackLibrary
{
    private const string ResourcePrefix = "QuibbleStone.Api.Packs.";

    private static readonly IReadOnlyDictionary<string, StoryTemplate> StoriesById;

    static StoryPackLibrary()
    {
        Packs = Load();
        StoriesById = Packs.SelectMany(pack => pack.Stories).ToDictionary(story => story.Id, StringComparer.Ordinal);
        CatalogEntries = Packs
            .SelectMany(pack => pack.Stories.Select(story => new TemplateCatalogEntry(
                story.Id,
                story.Tags.FamilySafe,
                story.Blanks.Count,
                HasWordBank: story.WordBank is { Count: > 0 },
                PackId: pack.PackId)))
            .ToList();
    }

    /// <summary>Every pack, in pack-id order.</summary>
    public static IReadOnlyList<StoryPack> Packs { get; }

    /// <summary>The pack stories as selection-pipeline entries, derived from their text.</summary>
    public static IReadOnlyList<TemplateCatalogEntry> CatalogEntries { get; }

    /// <summary>A pack story by id, or null.</summary>
    public static StoryTemplate? FindStory(string templateId) => StoriesById.GetValueOrDefault(templateId);

    private static List<StoryPack> Load()
    {
        var assembly = typeof(StoryPackLibrary).Assembly;
        var packs = new List<StoryPack>();
        foreach (var name in assembly.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            {
                continue;
            }
            using var stream = assembly.GetManifestResourceStream(name)!;
            packs.Add(JsonSerializer.Deserialize<StoryPack>(stream, JsonSerializerOptions.Web)
                ?? throw new InvalidOperationException($"Story pack {name} is empty."));
        }
        return packs;
    }
}

/// <summary>The one rule for "may this session play that pack".</summary>
public static class StoryPackAccess
{
    /// <summary>True when <paramref name="session"/> holds the pack itself or the family plan.</summary>
    /// <param name="session">The session's captured capabilities; null reads as free.</param>
    /// <param name="packId">The pack id, or null for a free story (always allowed).</param>
    public static bool MayPlay(SessionEntitlements? session, string? packId) =>
        packId is null
        || (session is not null
            && (session.IsUnlocked(EntitlementCatalog.LibraryFull) || session.IsUnlocked(EntitlementCatalog.Pack(packId))));
}

// ----------------------------------------------------------------------------
//  PacksController - GET /api/packs: the story packs, for solo play and the shop.
//
//  Solo play runs entirely in the browser, so a family that owns a pack needs its stories
//  sent to the device. Everyone gets the shelf (title, description, story count); only a
//  caller whose credential unlocks a pack gets that pack's STORIES. The check runs here, so
//  a locked pack's text never leaves the server.
//
//  A bad or missing credential is simply "nothing owned", never an error: free play must
//  not depend on this call. Group play does not use it (the hub sends the story).
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Content;

namespace QuibbleStone.Api.Controllers;

/// <summary>A pack on the shelf.</summary>
/// <param name="PackId">Stable pack id.</param>
/// <param name="Title">Display name.</param>
/// <param name="Description">What is inside.</param>
/// <param name="StoryCount">How many stories it holds.</param>
/// <param name="Owned">True when this caller may play it.</param>
/// <param name="Stories">The stories, only when owned.</param>
public sealed record PackView(
    string PackId,
    string Title,
    string Description,
    int StoryCount,
    bool Owned,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<StoryTemplate>? Stories);

/// <summary>The story-pack shelf. See the file header.</summary>
[ApiController]
[Route("api/packs")]
public sealed class PacksController : ControllerBase
{
    private readonly FamilyCapabilityResolver _family;

    /// <summary>Constructs the controller over the shared credential-to-capabilities rule.</summary>
    public PacksController(FamilyCapabilityResolver family) => _family = family;

    /// <summary>GET /api/packs - every pack, with stories for the ones this caller owns.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PackView>>> Get(CancellationToken ct)
    {
        var family = await _family.ResolveAsync(RequestCredential.Read(Request), ct);
        // The answer depends on who asks, so no shared cache may keep it.
        Response.Headers.CacheControl = "no-store";
        return Ok(StoryPackLibrary.Packs.Select(pack =>
        {
            var owned = StoryPackAccess.MayPlay(family?.Capabilities, pack.PackId);
            return new PackView(pack.PackId, pack.Title, pack.Description, pack.Stories.Count, owned, owned ? pack.Stories : null);
        }).ToList());
    }
}

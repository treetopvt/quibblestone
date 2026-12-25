// ----------------------------------------------------------------------------
//  StoriesController - GET /api/stories: the free stories that are not in the web bundle,
//  for solo play (ai-content-factory/03). Today that means approved AI stories.
//
//  AGE GATE: teen-plus stories are sent only when the caller's credential carries the
//  adult signal, decided by the same IAdultSignalResolver group play and the solo gate
//  use. Everyone else gets the family-safe ones.
//
//  Group play does not use this (the hub sends the story with the round), and solo play
//  does not depend on it: with no answer the bundled library carries on.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Content;
using QuibbleStone.Api.Content.Factory;

namespace QuibbleStone.Api.Controllers;

/// <summary>The extra free stories for solo play. See the file header.</summary>
[ApiController]
[Route("api/stories")]
public sealed class StoriesController : ControllerBase
{
    private readonly ApprovedStoryLibrary _library;
    private readonly IAdultSignalResolver _adultSignal;

    /// <summary>Constructs the controller over the approved stories and the shared adult-signal rule.</summary>
    public StoriesController(ApprovedStoryLibrary library, IAdultSignalResolver adultSignal)
    {
        _library = library;
        _adultSignal = adultSignal;
    }

    /// <summary>GET /api/stories - the stories this caller's device may play solo.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StoryTemplate>>> Get(CancellationToken ct)
    {
        // The answer depends on who asks, so no shared cache may keep it.
        Response.Headers.CacheControl = "no-store";
        var stories = _library.Stories;
        if (stories.All(story => story.Tags.FamilySafe)
            || await _adultSignal.ResolveAdultSignalAsync(RequestCredential.Read(Request), ct))
        {
            return Ok(stories);
        }

        return Ok(stories.Where(story => story.Tags.FamilySafe).ToList());
    }
}

// ----------------------------------------------------------------------------
//  UnlocksController - GET /api/unlocks: "what would a game started on this device have
//  right now?" The shop asks it after a purchase, because Stripe confirms a payment to our
//  server separately from sending the buyer back.
//
//  Unlike GET /api/entitlements (a signed-in adult's purchase list, with dates and sources)
//  this accepts a linked device too, so it returns capability keys only and nothing about
//  the account. A missing or bad credential gets the free set, never an error.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.Accounts;

namespace QuibbleStone.Api.Controllers;

/// <summary>The capability keys a session started by this caller would hold (empty for a stranger).</summary>
/// <param name="Unlocked">Capability keys, e.g. "library.full" or "pack.spooky".</param>
public sealed record UnlocksResult(IReadOnlyCollection<string> Unlocked);

/// <summary>What this device has unlocked. See the file header.</summary>
[ApiController]
[Route("api/unlocks")]
public sealed class UnlocksController : ControllerBase
{
    private readonly FamilyCapabilityResolver _family;

    /// <summary>Constructs the controller over the shared credential-to-capabilities rule.</summary>
    public UnlocksController(FamilyCapabilityResolver family) => _family = family;

    /// <summary>GET /api/unlocks.</summary>
    [HttpGet]
    public async Task<ActionResult<UnlocksResult>> Get(CancellationToken ct)
    {
        var family = await _family.ResolveAsync(RequestCredential.Read(Request), ct);
        Response.Headers.CacheControl = "no-store";
        return Ok(new UnlocksResult([.. family?.Capabilities.UnlockedCapabilities ?? []]));
    }
}

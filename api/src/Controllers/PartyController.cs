// ----------------------------------------------------------------------------
//  PartyController - GET /api/party: should this device be offered an adults-only party
//  room? (child-safety/05)
//
//  A display hint for the host screen only. The hub asks PartyRoomPolicy again when a room
//  is created, so a tampered answer opens nothing. A bad or missing credential reads as
//  "nobody signed in", never an error.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Party;

namespace QuibbleStone.Api.Controllers;

/// <summary>What the host screen may offer.</summary>
/// <param name="Hosting">"unavailable", "needs-adult", "needs-plan" or "allowed".</param>
public sealed record PartyView(string Hosting);

/// <summary>The party-room offer. See the file header.</summary>
[ApiController]
[Route("api/party")]
public sealed class PartyController : ControllerBase
{
    private readonly FamilyCapabilityResolver _family;
    private readonly PartyRoomPolicy _policy;

    /// <summary>Constructs the controller over the shared credential rule and the party policy.</summary>
    public PartyController(FamilyCapabilityResolver family, PartyRoomPolicy policy)
    {
        _family = family;
        _policy = policy;
    }

    /// <summary>GET /api/party - whether this caller may open a party room.</summary>
    [HttpGet]
    public async Task<ActionResult<PartyView>> Get(CancellationToken ct)
    {
        var caller = await _family.ResolveAsync(RequestCredential.Read(Request), ct);
        // The answer depends on who asks, so no shared cache may keep it.
        Response.Headers.CacheControl = "no-store";
        return Ok(new PartyView(await _policy.EvaluateAsync(caller, ct) switch
        {
            PartyHosting.Allowed => "allowed",
            PartyHosting.NeedsPlan => "needs-plan",
            PartyHosting.NeedsAdult => "needs-adult",
            _ => "unavailable",
        }));
    }
}

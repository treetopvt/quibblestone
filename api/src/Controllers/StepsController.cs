// ----------------------------------------------------------------------------
//  StepsController - POST /api/steps, how a browser reports an invite step (analytics/02).
//
//  The body is one word from StepNames.FromBrowser and nothing else. An unknown word is
//  dropped. It always answers 202, so it reveals nothing and can never hold up a player.
//  Anyone can call it, so invite totals are a guide, not an audit.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.StepCounts;

namespace QuibbleStone.Api.Controllers;

/// <param name="Step">One of <see cref="StepNames.FromBrowser"/>.</param>
public sealed record StepRequest(string? Step);

[ApiController]
[Route("api/steps")]
public sealed class StepsController(StepCounter counter) : ControllerBase
{
    [HttpPost]
    public IActionResult Report([FromBody] StepRequest? request)
    {
        if (request?.Step is { } step && StepNames.FromBrowser.Contains(step))
        {
            counter.Count(step);
        }

        return Accepted();
    }
}

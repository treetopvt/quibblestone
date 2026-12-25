// ----------------------------------------------------------------------------
//  StepTotalsController - the operator's read of the step totals (analytics/02).
//
//    GET /api/admin/step-totals?period=today|yesterday|week|month|year
//
//  Read only, behind the same Operations scope as the other operator panels. Returns the
//  day range it covered and one number per step. An unknown period is a 400.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.StepCounts;

namespace QuibbleStone.Api.Admin;

/// <param name="From">First day covered (US Eastern).</param>
/// <param name="To">Last day covered.</param>
/// <param name="Totals">Step name to total. A step nobody reached is absent.</param>
public sealed record StepTotalsResult(DateOnly From, DateOnly To, IReadOnlyDictionary<string, long> Totals);

[ApiController]
[Route("api/admin/step-totals")]
[Authorize(Policy = OperatorScopePolicy.Ops)]
public sealed class StepTotalsController(StepCounter counter, IStepTotalsStore store) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? period, CancellationToken cancellationToken)
    {
        if (RangeFor(period, StepDay.Today()) is not { } range)
        {
            return BadRequest();
        }

        // Save what is still in memory first, so a game played a moment ago is included.
        await counter.FlushAsync(cancellationToken);
        var totals = await store.SumAsync(range.From, range.To, cancellationToken);
        return Ok(new StepTotalsResult(range.From, range.To, totals));
    }

    /// <summary>Turns a period name into an inclusive range of days ending today or yesterday.</summary>
    public static (DateOnly From, DateOnly To)? RangeFor(string? period, DateOnly today) => period switch
    {
        "today" => (today, today),
        "yesterday" => (today.AddDays(-1), today.AddDays(-1)),
        "week" => (today.AddDays(-6), today),
        "month" => (today.AddDays(-29), today),
        "year" => (today.AddDays(-364), today),
        _ => null,
    };
}

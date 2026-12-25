// ----------------------------------------------------------------------------
//  IStripePriceSource - "what does this price id cost?", read from Stripe.
//
//  The shop has to show the real price next to the button. Stripe is the only place the
//  price is defined, so the shop asks Stripe rather than repeating the number in code or
//  config, where the two could disagree and the shop would advertise the wrong price.
//
//  Answers are cached for a few minutes (prices change rarely, the shop is a public
//  page). A Stripe failure returns null and the shop simply omits the amount; Stripe's
//  own checkout page always shows it before anyone pays.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Collections.Concurrent;
using Stripe;

namespace QuibbleStone.Api.Billing;

/// <summary>A price as the shop shows it.</summary>
/// <param name="AmountMinor">The amount in the currency's smallest unit (499 = $4.99).</param>
/// <param name="Currency">The lowercase ISO currency code, e.g. "usd".</param>
/// <param name="Interval">"month" or "year" for a subscription; null for a one-time price.</param>
public sealed record ProductPrice(long AmountMinor, string Currency, string? Interval);

/// <summary>Looks up display prices by Stripe price id.</summary>
public interface IStripePriceSource
{
    /// <summary>The price for <paramref name="priceId"/>, or null when it cannot be read.</summary>
    /// <param name="priceId">The Stripe price id.</param>
    /// <param name="secretKey">The secret key of the mode the price id belongs to.</param>
    /// <param name="ct">Cancellation for the Stripe call.</param>
    Task<ProductPrice?> GetAsync(string priceId, string secretKey, CancellationToken ct = default);
}

/// <summary>The live, cached <see cref="IStripePriceSource"/>. A singleton.</summary>
public sealed class StripePriceSource : IStripePriceSource
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(10);

    // A failed lookup is remembered too, briefly, so a Stripe outage does not turn every
    // shop visit into another slow call.
    private static readonly TimeSpan CacheFailureFor = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, (ProductPrice? Price, DateTimeOffset Until)> _cache = new(StringComparer.Ordinal);
    private readonly ILogger<StripePriceSource> _logger;

    /// <summary>Constructs the source.</summary>
    public StripePriceSource(ILogger<StripePriceSource> logger) => _logger = logger;

    /// <inheritdoc />
    public async Task<ProductPrice?> GetAsync(string priceId, string secretKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(priceId) || string.IsNullOrWhiteSpace(secretKey))
        {
            return null;
        }
        if (_cache.TryGetValue(priceId, out var hit) && hit.Until > DateTimeOffset.UtcNow)
        {
            return hit.Price;
        }

        var price = await ReadAsync(priceId, secretKey, ct);
        _cache[priceId] = (price, DateTimeOffset.UtcNow + (price is null ? CacheFailureFor : CacheFor));
        return price;
    }

    private async Task<ProductPrice?> ReadAsync(string priceId, string secretKey, CancellationToken ct)
    {
        try
        {
            var price = await new PriceService(new StripeClient(secretKey)).GetAsync(priceId, cancellationToken: ct);
            return price.UnitAmount is { } amount
                ? new ProductPrice(amount, price.Currency, price.Recurring?.Interval)
                : null;
        }
        catch (Exception ex) when (ex is StripeException or HttpRequestException)
        {
            _logger.LogWarning(ex, "Could not read a price from Stripe; the shop will omit it.");
            return null;
        }
    }
}

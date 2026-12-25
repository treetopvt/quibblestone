// ----------------------------------------------------------------------------
//  IExpiringStore - "I hold rows that expire, and I can delete the ones that have"
//  (platform-devops/09, issue #150).
//
//  A store implements this ONLY when it really holds rows with a time limit. The
//  no-storage stand-ins (DisabledPublishedTaleStore, NoOpTelemetrySink) hold nothing,
//  so they do not implement it and the sweep simply skips them. Stores of purchases,
//  accounts, and anything belonging to an account must never implement it.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Retention;

/// <summary>How many rows of one kind a sweep deleted. The kind is a fixed label, never an id.</summary>
/// <param name="Kind">A short, constant label for the log (for example "public links").</param>
/// <param name="Count">How many rows were deleted.</param>
public sealed record DeletedCount(string Kind, int Count);

/// <summary>A store that can delete its own expired rows.</summary>
public interface IExpiringStore
{
    /// <summary>
    /// Deletes every row whose time limit has passed at <paramref name="now"/> and leaves
    /// every other row alone. Safe to run twice, or on two servers at once. A row that
    /// changes while the sweep runs (restored, extended, voted on again) is kept.
    /// Throws on a real storage failure; the next run picks up what was left.
    /// </summary>
    Task<IReadOnlyList<DeletedCount>> DeleteExpiredAsync(DateTimeOffset now, CancellationToken ct = default);
}

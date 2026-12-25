// ----------------------------------------------------------------------------
//  StoryCandidate + IStoryCandidateStore - generated stories and where they wait
//  (ai-content-factory/01-02).
//
//  THE GATE THIS ENFORCES: every generated story starts as Pending and only an
//  operator decision moves it. Code that wants stories for players must ask for
//  Approved ones; nothing in this feature reads Pending ones outside the console.
//
//  TWO STORES, ONE INTERFACE (the repo's config-presence idiom, wired in Program.cs):
//  a working in-memory store for local dev and tests, and Table Storage when a
//  connection string is configured.
//
//  NO PLAYER DATA: a candidate is generated content plus who generated it (a model
//  id) and when. Nothing here ever describes a player (README section 6).
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Collections.Concurrent;

namespace QuibbleStone.Api.Content.Factory;

/// <summary>Where a candidate sits in review.</summary>
public enum StoryCandidateStatus
{
    /// <summary>Generated, waiting for an operator. Never playable.</summary>
    Pending,

    /// <summary>An operator approved it. The only status players may ever be served.</summary>
    Approved,

    /// <summary>An operator turned it down. Kept so it is not shown again, never playable.</summary>
    Rejected,

    /// <summary>A player reported a story made on request. Kept for an operator to read, never playable.</summary>
    Reported,
}

/// <summary>One generated story plus its review state.</summary>
/// <param name="Id">Stable id, reused as the template id if the story is approved.</param>
/// <param name="BatchId">The batch that produced it.</param>
/// <param name="Script">The story in <see cref="StoryScript"/> form: always parses.</param>
/// <param name="FamilySafe">True for all-ages, false for teen-plus. Set by the batch, never by the model.</param>
/// <param name="Status">The review state.</param>
/// <param name="ModelId">The model that wrote it.</param>
/// <param name="CreatedUtc">When it was generated.</param>
/// <param name="ReviewedUtc">When an operator decided, or null while pending.</param>
public sealed record StoryCandidate(
    string Id,
    string BatchId,
    string Script,
    bool FamilySafe,
    StoryCandidateStatus Status,
    string ModelId,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? ReviewedUtc);

/// <summary>Durable home for generated stories.</summary>
public interface IStoryCandidateStore
{
    /// <summary>Every candidate in <paramref name="status"/>, newest first.</summary>
    Task<IReadOnlyList<StoryCandidate>> ListAsync(StoryCandidateStatus status, CancellationToken cancellationToken = default);

    /// <summary>One candidate, or null when the id is unknown.</summary>
    Task<StoryCandidate?> GetAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Creates or replaces a candidate by id.</summary>
    Task SaveAsync(StoryCandidate candidate, CancellationToken cancellationToken = default);

    /// <summary>Deletes a candidate for good. Does nothing when the id is unknown.</summary>
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}

/// <summary>The working store used when no storage account is configured. Lost on restart.</summary>
public sealed class InMemoryStoryCandidateStore : IStoryCandidateStore
{
    private readonly ConcurrentDictionary<string, StoryCandidate> _candidates = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<IReadOnlyList<StoryCandidate>> ListAsync(StoryCandidateStatus status, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoryCandidate>>(
            _candidates.Values.Where(c => c.Status == status).OrderByDescending(c => c.CreatedUtc).ToArray());

    /// <inheritdoc />
    public Task<StoryCandidate?> GetAsync(string id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_candidates.GetValueOrDefault(id));

    /// <inheritdoc />
    public Task SaveAsync(StoryCandidate candidate, CancellationToken cancellationToken = default)
    {
        _candidates[candidate.Id] = candidate;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        _candidates.TryRemove(id, out _);
        return Task.CompletedTask;
    }
}

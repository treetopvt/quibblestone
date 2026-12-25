// ----------------------------------------------------------------------------
//  TableStorageStoryCandidateStore - the durable IStoryCandidateStore
//  (ai-content-factory/01). One row per story in the "StoryCandidates" table of the
//  storage account the app already uses (no new Azure resource).
//
//  All rows share one partition: the queue is small (batches of ten, one operator) and
//  is always read as a whole, so a single-partition scan is the simplest right answer.
//  A row that cannot be read back is skipped with a warning, so one bad row never
//  hides the rest of the queue.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Azure;
using Azure.Data.Tables;

namespace QuibbleStone.Api.Content.Factory;

/// <summary>Table Storage implementation of <see cref="IStoryCandidateStore"/>.</summary>
public sealed class TableStorageStoryCandidateStore : IStoryCandidateStore
{
    /// <summary>The table the rows live in (created on first write if absent).</summary>
    public const string TableName = "StoryCandidates";

    private const string Partition = "candidate";

    private readonly TableClient _table;
    private readonly ILogger<TableStorageStoryCandidateStore> _logger;
    private volatile bool _tableEnsured;

    public TableStorageStoryCandidateStore(string connectionString, ILogger<TableStorageStoryCandidateStore> logger)
    {
        _table = new TableClient(connectionString, TableName);
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StoryCandidate>> ListAsync(StoryCandidateStatus status, CancellationToken cancellationToken = default)
    {
        var results = new List<StoryCandidate>();
        try
        {
            var filter = TableClient.CreateQueryFilter($"PartitionKey eq {Partition} and Status eq {status.ToString()}");
            await foreach (var entity in _table.QueryAsync<TableEntity>(filter, cancellationToken: cancellationToken))
            {
                if (FromEntity(entity) is { } candidate)
                {
                    results.Add(candidate);
                }
                else
                {
                    _logger.LogWarning("Story candidate row {Id} could not be read; skipping it.", entity.RowKey);
                }
            }
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            // The table does not exist until the first batch is written: an empty queue.
            _logger.LogDebug(ex, "Story candidate table does not exist yet.");
        }

        return results.OrderByDescending(c => c.CreatedUtc).ToArray();
    }

    /// <inheritdoc />
    public async Task<StoryCandidate?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        var response = await _table.GetEntityIfExistsAsync<TableEntity>(Partition, id, cancellationToken: cancellationToken);
        return response.HasValue ? FromEntity(response.Value!) : null;
    }

    /// <inheritdoc />
    public async Task SaveAsync(StoryCandidate candidate, CancellationToken cancellationToken = default)
    {
        if (!_tableEnsured)
        {
            await _table.CreateIfNotExistsAsync(cancellationToken);
            _tableEnsured = true;
        }

        await _table.UpsertEntityAsync(ToEntity(candidate), TableUpdateMode.Replace, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        await _table.DeleteEntityAsync(Partition, id, ETag.All, cancellationToken);

    /// <summary>Maps a candidate to its row. Public so the round trip is unit-testable without Azure.</summary>
    public static TableEntity ToEntity(StoryCandidate candidate) => new(Partition, candidate.Id)
    {
        [nameof(StoryCandidate.BatchId)] = candidate.BatchId,
        [nameof(StoryCandidate.Script)] = candidate.Script,
        [nameof(StoryCandidate.FamilySafe)] = candidate.FamilySafe,
        [nameof(StoryCandidate.Status)] = candidate.Status.ToString(),
        [nameof(StoryCandidate.ModelId)] = candidate.ModelId,
        [nameof(StoryCandidate.CreatedUtc)] = candidate.CreatedUtc,
        [nameof(StoryCandidate.ReviewedUtc)] = candidate.ReviewedUtc,
    };

    /// <summary>
    /// Maps a row back, or null when a required column is missing. FamilySafe is required
    /// rather than defaulted: guessing an age tier is not something this store may do.
    /// </summary>
    public static StoryCandidate? FromEntity(TableEntity entity)
    {
        if (entity.GetString(nameof(StoryCandidate.Script)) is not { } script
            || entity.GetBoolean(nameof(StoryCandidate.FamilySafe)) is not { } familySafe
            || !Enum.TryParse<StoryCandidateStatus>(entity.GetString(nameof(StoryCandidate.Status)), out var status))
        {
            return null;
        }

        return new StoryCandidate(
            entity.RowKey,
            entity.GetString(nameof(StoryCandidate.BatchId)) ?? string.Empty,
            script,
            familySafe,
            status,
            entity.GetString(nameof(StoryCandidate.ModelId)) ?? string.Empty,
            entity.GetDateTimeOffset(nameof(StoryCandidate.CreatedUtc)) ?? DateTimeOffset.MinValue,
            entity.GetDateTimeOffset(nameof(StoryCandidate.ReviewedUtc)));
    }
}

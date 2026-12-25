// ----------------------------------------------------------------------------
//  TableSweep - the Azure Table Storage half of deleting expired rows
//  (platform-devops/09): find rows by filter, then delete the ones nobody has
//  touched since.
//
//  Two details matter:
//    - Each delete is conditional on the row's ETag, so a row that was restored or
//      extended after we read it survives.
//    - Deletes go through a one-row transaction. A plain delete puts the row's keys in
//      the request URL, which dependency telemetry records; some of those keys are
//      private handles (a vault id). A transaction carries them in the body instead.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Runtime.CompilerServices;
using Azure;
using Azure.Data.Tables;

namespace QuibbleStone.Api.Retention;

/// <summary>Shared query and conditional-delete helpers for table-backed stores.</summary>
public static class TableSweep
{
    /// <summary>The identity of one row as it was read: enough to delete it only if unchanged.</summary>
    public sealed record RowRef(string PartitionKey, string RowKey, ETag ETag);

    /// <summary>Runs a query, treating a table that was never created as no rows.</summary>
    public static async IAsyncEnumerable<TableEntity> QueryOrEmptyAsync(
        TableClient table, string filter, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var rows = table.QueryAsync<TableEntity>(filter, cancellationToken: ct).GetAsyncEnumerator(ct);
        while (true)
        {
            try
            {
                if (!await rows.MoveNextAsync())
                {
                    yield break;
                }
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                yield break;
            }
            yield return rows.Current;
        }
    }

    /// <summary>Collects the rows matching <paramref name="filter"/>, keeping only their identity.</summary>
    public static async Task<List<RowRef>> FindAsync(TableClient table, string filter, CancellationToken ct)
    {
        var found = new List<RowRef>();
        await foreach (var row in QueryOrEmptyAsync(table, filter, ct))
        {
            found.Add(new RowRef(row.PartitionKey, row.RowKey, row.ETag));
        }
        return found;
    }

    /// <summary>Deletes each row that is still exactly as it was read; returns how many went.</summary>
    public static async Task<int> DeleteUnchangedAsync(TableClient table, IEnumerable<RowRef> rows, CancellationToken ct)
    {
        var deleted = 0;
        foreach (var row in rows)
        {
            var delete = new TableTransactionAction(
                TableTransactionActionType.Delete, new TableEntity(row.PartitionKey, row.RowKey), row.ETag);
            try
            {
                await table.SubmitTransactionAsync([delete], ct);
                deleted++;
            }
            catch (RequestFailedException ex) when (ex.Status is 404 or 412)
            {
                // 404: already gone (another run got here first). 412: changed since we
                // read it, so it may no longer be expired - leave it for the next run.
            }
        }
        return deleted;
    }
}

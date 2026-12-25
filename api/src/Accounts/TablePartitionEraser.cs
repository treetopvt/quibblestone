// ----------------------------------------------------------------------------
//  TablePartitionEraser - deletes every row of one Azure Table partition
//  (accounts-identity/11, account deletion).
//
//  The account-plane tables all use PartitionKey = AccountId, so "delete everything
//  this family has in this table" is one partition sweep. Shared so each store does
//  not carry its own copy of the same loop.
//
//  Already-gone rows, or a table that was never created, are fine. Any other failure
//  propagates: a deletion must never look finished while rows remain.
// ----------------------------------------------------------------------------

using Azure;
using Azure.Data.Tables;

namespace QuibbleStone.Api.Accounts;

/// <summary>Deletes all rows in a single table partition, idempotently.</summary>
public static class TablePartitionEraser
{
    /// <summary>Erases the partition <paramref name="partitionKey"/> from <paramref name="table"/>.</summary>
    public static async Task EraseAsync(TableClient table, string partitionKey, CancellationToken ct)
    {
        try
        {
            var rows = table.QueryAsync<TableEntity>(
                entity => entity.PartitionKey == partitionKey, select: ["RowKey"], cancellationToken: ct);
            await foreach (var row in rows)
            {
                await EraseRowAsync(table, partitionKey, row.RowKey, ct);
            }
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            // The table was never created: nothing to erase.
        }
    }

    /// <summary>Erases one row; a row that is already gone is a no-op.</summary>
    public static async Task EraseRowAsync(TableClient table, string partitionKey, string rowKey, CancellationToken ct)
    {
        try
        {
            await table.DeleteEntityAsync(partitionKey, rowKey, ETag.All, ct);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            // Idempotent.
        }
    }
}

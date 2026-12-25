// ----------------------------------------------------------------------------
//  TableStorageStepTotalsStore - step totals in the "StepTotals" table (analytics/02).
//
//  ONE ROW PER DAY PER STEP: PartitionKey = the day (yyyy-MM-dd), RowKey = the step name,
//  and a single Total column. At most 17 small rows a day, so a year is a quick read.
//
//  Adding is read, add, write back only if nobody else wrote in between (ETag), so two
//  servers counting at once never lose each other's numbers.
// ----------------------------------------------------------------------------

using System.Globalization;
using Azure;
using Azure.Data.Tables;

namespace QuibbleStone.Api.StepCounts;

public sealed class TableStorageStepTotalsStore : IStepTotalsStore
{
    public const string TableName = "StepTotals";
    private const string TotalColumn = "Total";
    private const int MaxAttempts = 10;

    private readonly TableClient _table;
    private volatile bool _tableEnsured;

    public TableStorageStepTotalsStore(string connectionString, string tableName = TableName) =>
        _table = new TableClient(connectionString, tableName);

    public async Task AddAsync(DateOnly day, string step, int amount, CancellationToken cancellationToken)
    {
        await EnsureTableAsync(cancellationToken);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await AddOnceAsync(Key(day), step, amount, cancellationToken);
                return;
            }
            // 409: another server created the row first. 412: it changed since we read it.
            catch (RequestFailedException ex) when (ex.Status is 409 or 412 && attempt < MaxAttempts)
            {
                // A short random pause, so servers that collided once do not keep colliding.
                await Task.Delay(Random.Shared.Next(5, 30 * attempt), cancellationToken);
            }
        }
    }

    public async Task<IReadOnlyDictionary<string, long>> SumAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        await EnsureTableAsync(cancellationToken);

        var filter = TableClient.CreateQueryFilter($"PartitionKey ge {Key(from)} and PartitionKey le {Key(to)}");
        var totals = new Dictionary<string, long>(StringComparer.Ordinal);
        await foreach (var row in _table.QueryAsync<TableEntity>(filter, cancellationToken: cancellationToken))
        {
            totals[row.RowKey] = totals.GetValueOrDefault(row.RowKey) + (row.GetInt64(TotalColumn) ?? 0);
        }

        return totals;
    }

    private async Task AddOnceAsync(string day, string step, int amount, CancellationToken cancellationToken)
    {
        var existing = await _table.GetEntityIfExistsAsync<TableEntity>(day, step, cancellationToken: cancellationToken);
        if (!existing.HasValue || existing.Value is not { } row)
        {
            await _table.AddEntityAsync(new TableEntity(day, step) { [TotalColumn] = (long)amount }, cancellationToken);
            return;
        }

        row[TotalColumn] = (row.GetInt64(TotalColumn) ?? 0) + amount;
        await _table.UpdateEntityAsync(row, row.ETag, TableUpdateMode.Replace, cancellationToken);
    }

    private async Task EnsureTableAsync(CancellationToken cancellationToken)
    {
        if (_tableEnsured)
        {
            return;
        }

        await _table.CreateIfNotExistsAsync(cancellationToken);
        _tableEnsured = true;
    }

    // Fixed-width, so days sort and compare correctly as text.
    private static string Key(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

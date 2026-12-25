// ----------------------------------------------------------------------------
//  StepTotalsStoreTests - the same rules for the in-memory and the table store
//  (analytics/02, AC-01, AC-04, AC-06). The table specs need Azurite.
// ----------------------------------------------------------------------------

using Azure.Data.Tables;
using QuibbleStone.Api.StepCounts;
using QuibbleStone.Api.Tests.Retention;

namespace QuibbleStone.Api.Tests.StepCounts;

public sealed class StepTotalsStoreTests
{
    private static readonly DateOnly Monday = new(2026, 1, 5);

    [Fact]
    public Task In_memory_totals_add_up_within_the_chosen_days() => AddsUpAsync(new InMemoryStepTotalsStore());

    [AzuriteFact]
    public Task Table_totals_add_up_within_the_chosen_days() =>
        WithTableAsync(name => AddsUpAsync(new TableStorageStepTotalsStore(AzuriteFactAttribute.ConnectionString, name)));

    [AzuriteFact]
    public Task Two_servers_counting_at_once_lose_nothing() => WithTableAsync(async name =>
    {
        IStepTotalsStore[] servers =
        [
            new TableStorageStepTotalsStore(AzuriteFactAttribute.ConnectionString, name),
            new TableStorageStepTotalsStore(AzuriteFactAttribute.ConnectionString, name),
        ];
        await Task.WhenAll(servers.Select(async server =>
        {
            for (var i = 0; i < 25; i++)
            {
                await server.AddAsync(Monday, StepNames.RoomCreated, 1, CancellationToken.None);
            }
        }));

        var totals = await servers[0].SumAsync(Monday, Monday, CancellationToken.None);
        Assert.Equal(50, totals[StepNames.RoomCreated]);
    });

    [AzuriteFact]
    public Task A_stored_row_is_a_day_a_step_and_a_number() => WithTableAsync(async name =>
    {
        await new TableStorageStepTotalsStore(AzuriteFactAttribute.ConnectionString, name)
            .AddAsync(Monday, StepNames.RoomCreated, 3, CancellationToken.None);

        var row = await new TableClient(AzuriteFactAttribute.ConnectionString, name).QueryAsync<TableEntity>().SingleAsync();
        Assert.Equal("2026-01-05", row.PartitionKey);
        Assert.Equal("room-created", row.RowKey);
        Assert.Equal(["Total"], row.Keys.Except(["odata.etag", "PartitionKey", "RowKey", "Timestamp"]));
    });

    private static async Task AddsUpAsync(IStepTotalsStore store)
    {
        await store.AddAsync(Monday.AddDays(-1), StepNames.RoomCreated, 100, CancellationToken.None);
        await store.AddAsync(Monday, StepNames.RoomCreated, 2, CancellationToken.None);
        await store.AddAsync(Monday, StepNames.RoomCreated, 3, CancellationToken.None);
        await store.AddAsync(Monday.AddDays(1), StepNames.RoomCreated, 4, CancellationToken.None);
        await store.AddAsync(Monday.AddDays(1), StepNames.CrewJoined, 1, CancellationToken.None);
        await store.AddAsync(Monday.AddDays(2), StepNames.RoomCreated, 100, CancellationToken.None);

        var totals = await store.SumAsync(Monday, Monday.AddDays(1), CancellationToken.None);

        Assert.Equal(9, totals[StepNames.RoomCreated]);
        Assert.Equal(1, totals[StepNames.CrewJoined]);
        Assert.Equal(2, totals.Count);
    }

    /// <summary>Gives a spec its own table and removes it afterwards.</summary>
    private static async Task WithTableAsync(Func<string, Task> spec)
    {
        var name = $"Steps{Guid.NewGuid():N}";
        try
        {
            await spec(name);
        }
        finally
        {
            await new TableClient(AzuriteFactAttribute.ConnectionString, name).DeleteAsync();
        }
    }
}

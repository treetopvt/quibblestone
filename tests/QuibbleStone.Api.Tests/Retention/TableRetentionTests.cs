// ----------------------------------------------------------------------------
//  TableRetentionTests - the expiry rules against real table storage (Azurite), where
//  the filters, ETags, and transactions actually run (platform-devops/09).
//
//  Every spec seeds rows on both sides of each limit and reads the raw tables, not the
//  stores: the stores hide expired rows, so only a raw read proves one was deleted.
//  Each spec sweeps once before seeding, so leftovers in a developer's emulator do not
//  affect the counts.
// ----------------------------------------------------------------------------

using Azure.Data.Tables;
using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.PublishedTales;
using QuibbleStone.Api.Retention;
using QuibbleStone.Api.Telemetry;
using QuibbleStone.Api.Vault;

namespace QuibbleStone.Api.Tests.Retention;

public class TableRetentionTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly string Connection = AzuriteFactAttribute.ConnectionString;

    private static string NewId() => Guid.NewGuid().ToString();
    private static TableClient Table(string name) => new(Connection, name);

    private static async Task<bool> Exists(string table, string partition, string row) =>
        (await Table(table).GetEntityIfExistsAsync<TableEntity>(partition, row)).HasValue;

    // Sweeps, then checks how many rows of each kind went (in the order the store reports).
    private static async Task AssertDeleted(IExpiringStore store, params int[] expected) =>
        Assert.Equal(expected, (await store.DeleteExpiredAsync(Now)).Select(deleted => deleted.Count));

    // ---- Saved stories ---------------------------------------------------------

    private static TableStorageVaultStore Vault() => new(Connection, NullLogger<TableStorageVaultStore>.Instance);

    private static Task<bool> VaultRow(string vaultId, string taleId) =>
        Exists(TableStorageVaultStore.TableName, vaultId, taleId);

    [AzuriteFact]
    public async Task Vault_deletes_only_unclaimed_stories_past_a_limit()
    {
        var store = Vault();
        await store.DeleteExpiredAsync(Now);
        var vault = NewId();
        async Task Save(string taleId, int ageDays, int? deletedDaysAgo = null) =>
            await store.SaveAsync(new VaultTale(vault, taleId, "A tale", [], "Sam", Now.AddDays(-ageDays),
                deletedDaysAgo is int days ? Now.AddDays(-days) : null));
        await Save("fresh", VaultTale.TtlDays - 1);
        await Save("expired", VaultTale.TtlDays);
        await Save("restorable", 40, VaultTale.RestoreWindowDays - 1);
        await Save("past-restore", 40, VaultTale.RestoreWindowDays);

        await AssertDeleted(store, 1, 1);
        await AssertDeleted(store, 0, 0);

        Assert.True(await VaultRow(vault, "fresh"));
        Assert.True(await VaultRow(vault, "restorable"));
        Assert.False(await VaultRow(vault, "expired"));
        Assert.False(await VaultRow(vault, "past-restore"));
    }

    [AzuriteFact]
    public async Task Vault_keeps_a_claimed_familys_old_stories_claim_code_and_linked_device()
    {
        var store = Vault();
        await store.DeleteExpiredAsync(Now);
        var (vault, device) = (NewId(), NewId());
        var claim = await store.ClaimAsync(vault, Guid.NewGuid());
        await store.RedeemClaimCodeAsync(claim.ClaimCode, device);
        await store.SaveAsync(new VaultTale(vault, "old", "A tale", [], "Sam", Now.AddDays(-1000)));
        await store.SaveAsync(new VaultTale(vault, "past-restore", "A tale", [], "Sam", Now.AddDays(-1000), Now.AddDays(-31)));

        await AssertDeleted(store, 0, 1);

        // Read through the linked device: the claim, the link, and the old story all survive.
        Assert.Equal("old", Assert.Single(await store.ListAsync(device)).TaleId);
        Assert.Equal(claim.ClaimCode, (await store.GetClaimAsync(vault))?.ClaimCode);
        Assert.True(await VaultRow(TableStorageVaultStore.ClaimCodeIndexPartition, claim.ClaimCode));
        Assert.False(await VaultRow(vault, "past-restore"));
    }

    [AzuriteFact]
    public async Task An_account_lists_the_live_stories_of_its_own_vaults_only()
    {
        var (store, account) = (Vault(), Guid.NewGuid());
        var (first, second, other) = (NewId(), NewId(), NewId());
        await store.ClaimAsync(first, account);
        await store.ClaimAsync(second, account);
        await store.ClaimAsync(other, Guid.NewGuid());
        foreach (var vault in new[] { first, second, other })
        {
            await store.SaveAsync(new VaultTale(vault, $"live-{vault}", "A tale", [], "Sam", Now));
        }
        await store.SaveAsync(new VaultTale(first, "deleted", "A tale", [], "Sam", Now, Now));

        var listed = (await store.ListForAccountAsync(account)).Select(tale => tale.TaleId).Order();

        Assert.Equal(new[] { $"live-{first}", $"live-{second}" }.Order(), listed);
    }

    [AzuriteFact]
    public async Task A_claimed_story_past_ninety_days_can_be_deleted_and_restored()
    {
        var (store, vault) = (Vault(), NewId());
        await store.ClaimAsync(vault, Guid.NewGuid());
        await store.SaveAsync(new VaultTale(vault, "old", "A tale", [], "Sam", Now.AddDays(-1000)));

        Assert.True(await store.SoftDeleteAsync(vault, "old"));
        Assert.Empty(await store.ListAsync(vault));
        Assert.Null((await store.RestoreAsync(vault, "old"))?.DeletedUtc);
        Assert.Equal("old", Assert.Single(await store.ListAsync(vault)).TaleId);
    }

    // ---- Public links ----------------------------------------------------------

    [AzuriteFact]
    public async Task Public_links_past_a_limit_go_with_their_report_counter_and_live_ones_stay()
    {
        var store = new TableStoragePublishedTaleStore(Connection, NullLogger<TableStoragePublishedTaleStore>.Instance);
        await store.DeleteExpiredAsync(Now);
        var (live, expired, takenDown, pastRestore) = (NewId(), NewId(), NewId(), NewId());
        async Task Publish(string slug, int expiresInDays, int? takenDownDaysAgo = null) =>
            await store.PublishAsync(new PublishedTale(slug, "A tale", [], "Sam", Now.AddDays(-60), Now.AddDays(expiresInDays),
                takenDownDaysAgo is int days ? Now.AddDays(-days) : null));
        await Publish(live, 5);
        await Publish(expired, 5);
        await Publish(takenDown, 5, PublishedTale.TakedownRestoreWindowDays - 1);
        await Publish(pastRestore, 5, PublishedTale.TakedownRestoreWindowDays);
        await store.ReportAsync(live, autoHideThreshold: 3);
        await store.ReportAsync(expired, autoHideThreshold: 3);
        var row = (await Table(TableStoragePublishedTaleStore.TableName).GetEntityAsync<TableEntity>(expired, expired)).Value;
        row["ExpiresUtc"] = Now;
        await Table(TableStoragePublishedTaleStore.TableName).UpdateEntityAsync(row, row.ETag);

        await AssertDeleted(store, 2, 1);
        await AssertDeleted(store, 0, 0);

        const string table = TableStoragePublishedTaleStore.TableName;
        Assert.True(await Exists(table, live, live));
        Assert.True(await Exists(table, takenDown, takenDown));
        Assert.False(await Exists(table, expired, expired));
        Assert.False(await Exists(table, pastRestore, pastRestore));
        Assert.Equal(1, (await store.GetModerationAsync(live)).ReportCount);
        Assert.Equal(0, (await store.GetModerationAsync(expired)).ReportCount);
    }

    // ---- Play and thumbs records -----------------------------------------------

    [AzuriteFact]
    public async Task Play_and_thumbs_records_go_after_twelve_months()
    {
        var sink = new TableStorageTelemetrySink(Connection, NullLogger<TableStorageTelemetrySink>.Instance);
        await sink.DeleteExpiredAsync(Now);
        var template = NewId();
        foreach (var age in new[] { TableStorageTelemetrySink.RetentionDays - 1, TableStorageTelemetrySink.RetentionDays })
        {
            await sink.RecordServeAsync(new ServeEvent(template, Now.AddDays(-age), "solo", "quick", 1, true, "s"));
            await sink.RecordFeedbackAsync(new FeedbackEvent(template, "up", Now.AddDays(-age), "solo", "s", $"vote-{age}"));
        }

        await AssertDeleted(sink, 1, 1);
        await AssertDeleted(sink, 0, 0);

        var plays = await Table(TableStorageTelemetrySink.TableName)
            .QueryAsync<TableEntity>(entity => entity.PartitionKey == template).ToListAsync();
        Assert.Equal(Now.AddDays(1 - TableStorageTelemetrySink.RetentionDays), Assert.Single(plays).GetDateTimeOffset("TimestampUtc"));
        Assert.True(await Exists(TableStorageTelemetrySink.FeedbackTableName, template, $"vote-{TableStorageTelemetrySink.RetentionDays - 1}"));
    }

    // ---- The shared delete -----------------------------------------------------

    [AzuriteFact]
    public async Task A_row_changed_after_it_was_read_survives_and_a_missing_row_is_not_an_error()
    {
        var table = Table("RetentionSweepTests");
        await table.CreateIfNotExistsAsync();
        var partition = NewId();
        foreach (var key in new[] { "changed", "gone", "same" })
        {
            await table.AddEntityAsync(new TableEntity(partition, key));
        }
        var read = await TableSweep.FindAsync(table, TableClient.CreateQueryFilter($"PartitionKey eq {partition}"), default);
        await table.UpsertEntityAsync(new TableEntity(partition, "changed") { ["Restored"] = true }, TableUpdateMode.Replace);
        await table.DeleteEntityAsync(partition, "gone");

        Assert.Equal(1, await TableSweep.DeleteUnchangedAsync(table, read, default));
        Assert.Equal("changed", Assert.Single(await TableSweep.FindAsync(
            table, TableClient.CreateQueryFilter($"PartitionKey eq {partition}"), default)).RowKey);
        await table.DeleteEntityAsync(partition, "changed");
    }

    [AzuriteFact]
    public async Task A_table_that_was_never_created_is_nothing_to_delete() =>
        Assert.Empty(await TableSweep.FindAsync(Table("NeverCreated"), "RowKey eq 'x'", default));
}

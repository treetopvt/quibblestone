// ----------------------------------------------------------------------------
//  InMemoryRetentionTests - the vault's expiry rules on the in-memory store
//  (platform-devops/09, AC-02 / AC-05 / AC-07). TableRetentionTests covers the same
//  rules on table storage.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Vault;

namespace QuibbleStone.Api.Tests.Retention;

public class InMemoryRetentionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    private readonly InMemoryVaultStore _store = new(new FixedClock(Now));

    private Task Save(string vaultId, string taleId, int ageDays, int? deletedDaysAgo = null) =>
        _store.SaveAsync(new VaultTale(vaultId, taleId, "A tale", [], "Sam", Now.AddDays(-ageDays),
            deletedDaysAgo is int days ? Now.AddDays(-days) : null));

    [Fact]
    public async Task Deletes_only_stories_past_a_limit_and_a_second_run_finds_nothing()
    {
        await Save("open", "fresh", VaultTale.TtlDays - 1);
        await Save("open", "expired", VaultTale.TtlDays);
        await Save("open", "restorable", 40, VaultTale.RestoreWindowDays - 1);
        await Save("open", "past-restore", 40, VaultTale.RestoreWindowDays);

        Assert.Equal([1, 1], (await _store.DeleteExpiredAsync(Now)).Select(d => d.Count));
        Assert.Equal([0, 0], (await _store.DeleteExpiredAsync(Now)).Select(d => d.Count));

        Assert.Equal("fresh", Assert.Single(await _store.ListAsync("open")).TaleId);
        Assert.NotNull(await _store.RestoreAsync("open", "restorable"));
    }

    [Fact]
    public async Task A_claimed_vault_loses_only_deleted_stories_past_their_restore_window()
    {
        await _store.ClaimAsync("claimed", Guid.NewGuid());
        await Save("claimed", "old", 1000);
        await Save("claimed", "past-restore", 1000, VaultTale.RestoreWindowDays);

        Assert.Equal([0, 1], (await _store.DeleteExpiredAsync(Now)).Select(d => d.Count));
        Assert.Equal("old", Assert.Single(await _store.ListAsync("claimed")).TaleId);
        Assert.NotNull(await _store.GetClaimAsync("claimed"));
    }

    [Fact]
    public async Task A_claimed_story_past_ninety_days_can_be_deleted_and_restored()
    {
        var (store, vault) = (_store, "claimed");
        await store.ClaimAsync(vault, Guid.NewGuid());
        await store.SaveAsync(new VaultTale(vault, "old", "A tale", [], "Sam", Now.AddDays(-1000)));

        Assert.True(await store.SoftDeleteAsync(vault, "old"));
        Assert.Empty(await store.ListAsync(vault));
        Assert.Null((await store.RestoreAsync(vault, "old"))?.DeletedUtc);
        Assert.Equal("old", Assert.Single(await store.ListAsync(vault)).TaleId);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

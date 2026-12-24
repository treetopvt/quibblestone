// ----------------------------------------------------------------------------
//  AccountDeletionTests - account deletion end to end over the in-memory stores
//  (accounts-identity/11): everything the account holds is erased, another family's
//  data is untouched, billing is stopped first, and only the signed-in holder who
//  types the right email can do it.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Billing;
using QuibbleStone.Api.CloudGallery;
using QuibbleStone.Api.Controllers;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Vault;

namespace QuibbleStone.Api.Tests.Accounts;

public class AccountDeletionTests
{
    private const string Email = "parent@example.com";
    private const string OtherEmail = "other@example.com";

    private readonly InMemoryAccountStore _accounts = new();
    private readonly InMemoryCloudGalleryStore _gallery = new();
    private readonly InMemoryVaultStore _vault = new();
    private readonly InMemorySeatPresetStore _presets = new();
    private readonly InMemoryFamilyDeviceTokenStore _devices = new();
    private readonly InMemoryEntitlementGrantStore _grants = new();
    private readonly PurchaserCredentialService _credential = new(new EphemeralDataProtectionProvider());
    private readonly FakeStripe _stripe = new();

    private AccountDeletionService Service => new(
        new SubscriptionCanceller(_grants, _stripe, _stripe),
        _gallery, _vault, _presets, _devices, _grants, _accounts, NullLogger<AccountDeletionService>.Instance);

    // Gives one family a row in every store. The vault id is what a device would hold.
    private async Task<Account> SeedFamilyAsync(string email, string vaultId, string subscriptionId)
    {
        var account = await _accounts.CreateOrGetAsync(email);
        var now = DateTimeOffset.UtcNow;
        await _gallery.SaveAsync(new CloudTale(account.Id.ToString(), "tale", "Title", [], "Maya", now));
        await _vault.SaveAsync(new VaultTale(vaultId, "tale", "Title", [], "Maya", now));
        await _vault.ClaimAsync(vaultId, account.Id);
        await _presets.CreateAsync(account.Id, "Maya", "gold");
        await _devices.AddAsync(new FamilyDeviceToken(
            account.Id, Guid.NewGuid(), "hash", "Tablet", now, null, now.AddDays(30), false, false));
        await _grants.PutGrantAsync(account.Id, new EntitlementGrant(
            "library.full", now.AddDays(30), GrantSource.Subscription, "family-plan", subscriptionId, StripeMode.Live));
        return account;
    }

    private async Task<int> CountHeldAsync(Account account, string vaultId) =>
        (await _gallery.ListByOwnerAsync(account.Id.ToString())).Count
        + (await _vault.ListAsync(vaultId)).Count
        + (await _presets.ListAsync(account.Id)).Count
        + (await _devices.ListByAccountAsync(account.Id)).Count
        + (await _grants.GetGrantsAsync(account.Id)).Count;

    private AccountDeletionController Controller(string? credential)
    {
        var http = new DefaultHttpContext();
        if (credential is not null)
        {
            http.Request.Headers.Authorization = $"Bearer {credential}";
        }
        return new AccountDeletionController(
            _credential, _accounts, Service, NullLogger<AccountDeletionController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    [Fact]
    public async Task Deletes_everything_for_the_account_and_nothing_for_another_family()
    {
        var mine = await SeedFamilyAsync(Email, "vault-mine", "sub_mine");
        var other = await SeedFamilyAsync(OtherEmail, "vault-other", "sub_other");

        await Service.DeleteAsync(mine);

        Assert.Equal(0, await CountHeldAsync(mine, "vault-mine"));
        Assert.Null(await _vault.GetClaimAsync("vault-mine"));
        Assert.Null(await _accounts.GetByIdentityAsync(Email));
        Assert.Null(await _accounts.GetByIdAsync(mine.Id));
        Assert.Equal(["sub_mine"], _stripe.Canceled);

        Assert.Equal(5, await CountHeldAsync(other, "vault-other"));
        Assert.NotNull(await _accounts.GetByIdentityAsync(OtherEmail));
    }

    [Fact]
    public async Task A_claim_code_and_a_recovered_device_no_longer_reach_a_deleted_vault()
    {
        var account = await SeedFamilyAsync(Email, "vault-mine", "sub_mine");
        var code = (await _vault.GetClaimAsync("vault-mine"))!.ClaimCode;
        await _vault.RedeemClaimCodeAsync(code, "vault-recovered");
        Assert.Single(await _vault.ListAsync("vault-recovered"));

        await Service.DeleteAsync(account);

        Assert.Empty(await _vault.ListAsync("vault-recovered"));
        Assert.Equal(VaultRedeemOutcome.InvalidOrExpired, await _vault.RedeemClaimCodeAsync(code, "vault-new"));
    }

    [Fact]
    public async Task The_same_email_can_sign_up_again_and_starts_empty()
    {
        var old = await SeedFamilyAsync(Email, "vault-mine", "sub_mine");
        await Service.DeleteAsync(old);

        var fresh = await _accounts.CreateOrGetAsync(Email);

        Assert.NotEqual(old.Id, fresh.Id);
        Assert.Empty(await _grants.GetGrantsAsync(fresh.Id));
    }

    [Fact]
    public async Task Nothing_is_deleted_when_the_subscription_cannot_be_ended()
    {
        var account = await SeedFamilyAsync(Email, "vault-mine", "sub_mine");
        _stripe.Fail = true;

        var result = await Controller(_credential.Protect(Email)).Delete(new DeleteAccountBody(Email), default);

        Assert.Equal(503, Assert.IsType<StatusCodeResult>(result).StatusCode);
        Assert.Equal(5, await CountHeldAsync(account, "vault-mine"));
        Assert.NotNull(await _accounts.GetByIdentityAsync(Email));
    }

    [Fact]
    public async Task Ends_stamped_subscriptions_with_no_grant_but_never_a_bare_email_match()
    {
        var account = await SeedFamilyAsync(Email, "vault-mine", "sub_mine");
        _stripe.Candidates.AddRange(
        [
            Candidate("sub_unrecorded", " Parent@Example.com ", "active"),
            Candidate("sub_finished", Email, "canceled"),
            Candidate("sub_unstamped", null, "active"),
            Candidate("sub_someone_else", OtherEmail, "active"),
        ]);

        await Service.DeleteAsync(account);

        Assert.Equal(["sub_mine", "sub_unrecorded"], _stripe.Canceled.Order());
    }

    [Fact]
    public async Task Without_a_sign_in_it_is_refused()
    {
        var account = await SeedFamilyAsync(Email, "vault-mine", "sub_mine");

        Assert.IsType<UnauthorizedResult>(await Controller(null).Delete(new DeleteAccountBody(Email), default));
        Assert.IsType<UnauthorizedResult>(await Controller("forged").Delete(new DeleteAccountBody(Email), default));
        Assert.Equal(5, await CountHeldAsync(account, "vault-mine"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(OtherEmail)]
    public async Task A_wrong_confirmation_email_deletes_nothing(string? typed)
    {
        var account = await SeedFamilyAsync(Email, "vault-mine", "sub_mine");
        await SeedFamilyAsync(OtherEmail, "vault-other", "sub_other");

        var result = await Controller(_credential.Protect(Email)).Delete(new DeleteAccountBody(typed), default);

        Assert.IsType<BadRequestResult>(result);
        Assert.Equal(5, await CountHeldAsync(account, "vault-mine"));
        Assert.Empty(_stripe.Canceled);
    }

    [Fact]
    public async Task The_holder_deletes_their_account_and_the_old_sign_in_stops_working()
    {
        await SeedFamilyAsync(Email, "vault-mine", "sub_mine");
        var credential = _credential.Protect(Email);

        Assert.IsType<NoContentResult>(await Controller(credential).Delete(new DeleteAccountBody(" PARENT@example.com "), default));
        Assert.IsType<UnauthorizedResult>(await Controller(credential).Delete(new DeleteAccountBody(Email), default));
    }

    private static ReconciliationCandidate Candidate(string id, string? purchaser, string status) =>
        new(id, purchaser, ["library.full"], "family-plan", status, null);

    // Stands in for both Stripe seams: the subscription list (live mode only) and the cancel call.
    private sealed class FakeStripe : IStripeSubscriptionSource, IStripeSubscriptionTerminator
    {
        public List<ReconciliationCandidate> Candidates { get; } = [];
        public List<string> Canceled { get; } = [];
        public bool Fail { get; set; }
        public bool IsEnabled => true;

        public Task<IReadOnlyList<ReconciliationCandidate>> ListCandidatesAsync(string email, StripeMode mode, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ReconciliationCandidate>>(mode == StripeMode.Live ? Candidates : []);

        public Task CancelAsync(string subscriptionId, StripeMode mode, CancellationToken ct = default)
        {
            if (Fail)
            {
                throw new InvalidOperationException("Stripe is unavailable.");
            }
            Canceled.Add(subscriptionId);
            return Task.CompletedTask;
        }
    }
}

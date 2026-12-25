// ----------------------------------------------------------------------------
//  AccountDeletionController - POST /api/accounts/delete (accounts-identity/11).
//
//  The signed-in account holder permanently deletes their OWN account. Two checks:
//    - The purchaser credential (accounts-identity/03) says WHICH account. No request
//      field can name a different one.
//    - The typed email must match that account, so a stray tap, or a child holding a
//      signed-in phone, does not erase a family's keepsakes.
//
//  Its own controller, so AccountsController does not grow a dependency on every store.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using QuibbleStone.Api.Accounts;

namespace QuibbleStone.Api.Controllers;

/// <summary>Request to delete the signed-in account.</summary>
/// <param name="ConfirmEmail">The account's email, typed by the holder as confirmation.</param>
public sealed record DeleteAccountBody(string? ConfirmEmail);

/// <summary>Lets an account holder permanently delete their own account.</summary>
[ApiController]
[Route("api/accounts/delete")]
public sealed class AccountDeletionController : ControllerBase
{
    private readonly PurchaserCredentialService _credential;
    private readonly IAccountStore _accounts;
    private readonly AccountDeletionService _deletion;
    private readonly ILogger<AccountDeletionController> _logger;

    /// <summary>Constructs the controller over the credential check and the deletion service.</summary>
    public AccountDeletionController(
        PurchaserCredentialService credential,
        IAccountStore accounts,
        AccountDeletionService deletion,
        ILogger<AccountDeletionController> logger)
    {
        _credential = credential;
        _accounts = accounts;
        _deletion = deletion;
        _logger = logger;
    }

    /// <summary>
    /// 204 when everything is gone, 401 without a valid sign-in, 400 when the typed email
    /// does not match, 503 when something could not be deleted (safe to retry).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Delete([FromBody] DeleteAccountBody? request, CancellationToken ct)
    {
        var email = _credential.ResolvePurchaserEmail(ReadCredential());
        var account = string.IsNullOrEmpty(email) ? null : await _accounts.GetByIdentityAsync(email, ct);
        if (account is null)
        {
            return Unauthorized();
        }

        if (AccountIdentity.Normalize(request?.ConfirmEmail ?? string.Empty) != AccountIdentity.Normalize(email!))
        {
            return BadRequest();
        }

        try
        {
            // Once started, a closed tab must not stop it halfway, so the request's own
            // cancellation is deliberately not passed on. The email comes from the
            // credential, because a retry may find the stored copy already blanked.
            await _deletion.DeleteAsync(account with { Email = AccountIdentity.Normalize(email!) }, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An account deletion did not finish; the holder was asked to try again.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        Response.Cookies.Delete(PurchaserCredentialService.CookieName);
        return NoContent();
    }

    // Bearer header first, then the HttpOnly cookie: the shape every account endpoint uses.
    private string? ReadCredential()
    {
        const string bearerPrefix = "Bearer ";
        var authorization = Request.Headers.Authorization.ToString();
        if (authorization.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase)
            && authorization[bearerPrefix.Length..].Trim() is { Length: > 0 } bearer)
        {
            return bearer;
        }
        return Request.Cookies.TryGetValue(PurchaserCredentialService.CookieName, out var cookie) ? cookie : null;
    }
}

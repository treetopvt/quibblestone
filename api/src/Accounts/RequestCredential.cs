// ----------------------------------------------------------------------------
//  RequestCredential - the ONE way a REST endpoint reads the credential a browser
//  presented. Endpoints used to each carry a private copy of these few lines.
//
//  It only READS the raw value. Deciding what the value is worth (a signed-in
//  purchaser, a linked family device, or nothing) belongs to the caller:
//  PurchaserCredentialService for purchaser-only endpoints, FamilyCapabilityResolver
//  where a kid's linked device counts too.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Accounts;

/// <summary>Reads the raw purchaser / family-device credential off a request.</summary>
public static class RequestCredential
{
    private const string BearerPrefix = "Bearer ";

    /// <summary>
    /// The Authorization: Bearer value when present (the cross-origin path the web app
    /// uses), else the HttpOnly purchaser cookie (a same-site deployment), else null.
    /// </summary>
    public static string? Read(HttpRequest request)
    {
        var authorization = request.Headers.Authorization.ToString();
        if (authorization.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var value = authorization[BearerPrefix.Length..].Trim();
            if (value.Length > 0)
            {
                return value;
            }
        }
        return request.Cookies.TryGetValue(PurchaserCredentialService.CookieName, out var cookie) ? cookie : null;
    }
}

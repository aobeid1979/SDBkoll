using System.Security.Claims;

namespace SDBkoll.Infrastructure.Accounts;

/// <summary>
/// The facts about the company that are stored in the sign-in cookie, so every request knows
/// the user's company without asking the database.
/// </summary>
public static class AccountClaims
{
    /// <summary>The claim with the id of the user's company.</summary>
    public const string CompanyId = "sdbkoll:company_id";

    /// <summary>The claim with the company name, shown in the top bar.</summary>
    public const string CompanyName = "sdbkoll:company_name";

    /// <summary>Reads the company id from a signed-in user.</summary>
    /// <param name="user">The user from the cookie.</param>
    /// <returns>The company id, or <see langword="null"/> when the user is not signed in or the claim is missing or invalid.</returns>
    public static Guid? CompanyIdOf(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true
        && Guid.TryParse(user.FindFirst(CompanyId)?.Value, out var id)
        && id != Guid.Empty
            ? id
            : null;
}

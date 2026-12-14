using System.Security.Claims;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

using SDBkoll.Infrastructure.Persistence;

namespace SDBkoll.Infrastructure.Accounts;

/// <summary>
/// Builds the signed-in user (the contents of the sign-in cookie): Identity's usual claims,
/// plus the user's company id and company name (<see cref="AccountClaims"/>).
/// </summary>
/// <remarks>
/// The company name is read at sign-in. If the company is renamed, the top bar shows the new
/// name after the next sign-in.
/// </remarks>
/// <param name="userManager">Identity's user manager.</param>
/// <param name="optionsAccessor">Identity's options.</param>
/// <param name="context">Reads the company name.</param>
public sealed class CompanyClaimsPrincipalFactory(
    UserManager<AppUser> userManager,
    IOptions<IdentityOptions> optionsAccessor,
    SDBkollDbContext context)
    : UserClaimsPrincipalFactory<AppUser>(userManager, optionsAccessor)
{
    /// <inheritdoc/>
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var identity = await base.GenerateClaimsAsync(user).ConfigureAwait(false);
        identity.AddClaim(new Claim(AccountClaims.CompanyId, user.CompanyId.ToString()));

        var company = await context.Companies.FindAsync(user.CompanyId).ConfigureAwait(false);
        if (company is not null)
        {
            identity.AddClaim(new Claim(AccountClaims.CompanyName, company.Name));
        }

        return identity;
    }
}

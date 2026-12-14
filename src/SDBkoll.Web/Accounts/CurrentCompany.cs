using Microsoft.AspNetCore.Components.Authorization;

using SDBkoll.Application.Companies;
using SDBkoll.Infrastructure.Accounts;

namespace SDBkoll.Web.Accounts;

/// <summary>
/// The signed-in user's company, read from the sign-in cookie (claim <see cref="AccountClaims.CompanyId"/>).
/// </summary>
/// <remarks>
/// Works for every kind of request: normal page requests and downloads (the HTTP request's user)
/// and interactive pages, which run in a Blazor circuit after the request (the circuit's
/// authentication state). Registered per scope, so it is per request or per circuit.
/// </remarks>
/// <param name="httpContextAccessor">The current HTTP request, when there is one.</param>
/// <param name="authenticationStateProvider">The user of an interactive page.</param>
internal sealed class CurrentCompany(
    IHttpContextAccessor httpContextAccessor,
    AuthenticationStateProvider authenticationStateProvider) : ICurrentCompany
{
    /// <inheritdoc/>
    public Guid? Id =>
        AccountClaims.CompanyIdOf(httpContextAccessor.HttpContext?.User)
        ?? AccountClaims.CompanyIdOf(InteractiveUser());

    // In an interactive page the authentication state is already known (a completed task).
    // Outside a page (a download endpoint) there is no state; the request's user is used above.
    private System.Security.Claims.ClaimsPrincipal? InteractiveUser()
    {
        try
        {
            var state = authenticationStateProvider.GetAuthenticationStateAsync();
            return state.IsCompletedSuccessfully ? state.Result.User : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}

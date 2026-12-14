using System.Security.Claims;

using SDBkoll.Infrastructure.Accounts;

namespace SDBkoll.Infrastructure.Tests.Accounts;

public class AccountClaimsTests
{
    private static readonly Guid Company = Guid.NewGuid();

    private static ClaimsPrincipal SignedIn(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, authenticationType: "Test"));

    [Fact]
    public void CompanyIdOf_SignedInUserWithCompany() =>
        Assert.Equal(Company, AccountClaims.CompanyIdOf(SignedIn(new Claim(AccountClaims.CompanyId, Company.ToString()))));

    [Fact]
    public void CompanyIdOf_Nobody_IsNull()
    {
        Assert.Null(AccountClaims.CompanyIdOf(null));
        Assert.Null(AccountClaims.CompanyIdOf(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    [Fact]
    public void CompanyIdOf_NotSignedIn_IsNull_EvenWithTheClaim()
    {
        // No authentication type: the identity is not authenticated.
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AccountClaims.CompanyId, Company.ToString())]));

        Assert.Null(AccountClaims.CompanyIdOf(anonymous));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not a guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void CompanyIdOf_MissingOrInvalidClaim_IsNull(string? value)
    {
        var user = value is null ? SignedIn() : SignedIn(new Claim(AccountClaims.CompanyId, value));

        Assert.Null(AccountClaims.CompanyIdOf(user));
    }
}

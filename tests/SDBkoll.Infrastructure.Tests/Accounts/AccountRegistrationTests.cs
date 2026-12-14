using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SDBkoll.Infrastructure.Accounts;
using SDBkoll.Infrastructure.Persistence;
using SDBkoll.Infrastructure.Tests.Repositories;

namespace SDBkoll.Infrastructure.Tests.Accounts;

/// <summary>
/// Registers companies and users with the real Identity user manager in a real PostgreSQL database.
/// </summary>
[Collection(PostgreSqlTestGroup.Name)]
public sealed class AccountRegistrationTests(PostgreSqlFixture database) : IAsyncLifetime
{
    private const string GoodPassword = "Kemikalier2026";

    private ServiceProvider? _services;

    public async Task InitializeAsync()
    {
        await database.ResetAsync(addDefaultCompany: false);

        // The same Identity setup as the app (Program.cs), without the web parts.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SDBkollDbContext>(options => options.UseNpgsql(database.ConnectionString));
        services.AddIdentityCore<AppUser>(options =>
            {
                options.Password.RequiredLength = 10;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<SDBkollDbContext>()
            .AddClaimsPrincipalFactory<CompanyClaimsPrincipalFactory>();
        services.AddScoped<AccountRegistration>();
        _services = services.BuildServiceProvider();
    }

    public async Task DisposeAsync()
    {
        if (_services is not null)
        {
            await _services.DisposeAsync();
        }
    }

    // A new scope per registration, like one web request.
    private async Task<RegistrationResult> RegisterAsync(RegistrationRequest request)
    {
        await using var scope = _services!.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AccountRegistration>().RegisterAsync(request);
    }

    private static RegistrationRequest Request(
        string company = "Bilverkstad i Jönköping AB",
        string? organizationNumber = null,
        string email = "ammar@example.se",
        string password = GoodPassword) =>
        new(company, organizationNumber, email, password);

    [Fact]
    public async Task Register_CreatesTheCompanyAndItsFirstUser()
    {
        var result = await RegisterAsync(Request(organizationNumber: "5560360793"));

        Assert.True(result.Succeeded);
        await using var context = database.CreateContext();
        var company = Assert.Single(await context.Companies.ToListAsync());
        Assert.Equal("Bilverkstad i Jönköping AB", company.Name);
        Assert.Equal("556036-0793", company.OrganizationNumber!.Value);
        Assert.Equal(3, company.ReviewPolicy.MaxAgeInYears);

        var user = Assert.Single(await context.Users.ToListAsync());
        Assert.Equal("ammar@example.se", user.Email);
        Assert.Equal(company.Id, user.CompanyId);
        Assert.NotNull(user.PasswordHash);
        Assert.DoesNotContain(GoodPassword, user.PasswordHash, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Register_WithoutOrganizationNumber_IsAllowed()
    {
        Assert.True((await RegisterAsync(Request())).Succeeded);

        await using var context = database.CreateContext();
        Assert.Null(Assert.Single(await context.Companies.ToListAsync()).OrganizationNumber);
    }

    [Fact]
    public async Task Register_WeakPassword_LeavesNothingBehind()
    {
        var result = await RegisterAsync(Request(password: "short"));

        Assert.False(result.Succeeded);
        Assert.NotEmpty(result.Errors);
        await using var context = database.CreateContext();
        Assert.Empty(await context.Companies.ToListAsync());
        Assert.Empty(await context.Users.ToListAsync());
    }

    [Fact]
    public async Task Register_EmailAlreadyUsed_IsRefused_AndOnlyTheFirstCompanyExists()
    {
        await RegisterAsync(Request());

        var second = await RegisterAsync(Request(company: "Annan Verkstad AB", email: "AMMAR@example.se"));

        Assert.False(second.Succeeded);
        await using var context = database.CreateContext();
        Assert.Equal("Bilverkstad i Jönköping AB", Assert.Single(await context.Companies.ToListAsync()).Name);
    }

    [Fact]
    public async Task Register_InvalidOrganizationNumber_IsRefusedWithAClearMessage()
    {
        var result = await RegisterAsync(Request(organizationNumber: "556036-0794"));

        Assert.Equal("The organisation number is not valid. Write it as NNNNNN-NNNN, or leave it empty.", Assert.Single(result.Errors));
        await using var context = database.CreateContext();
        Assert.Empty(await context.Companies.ToListAsync());
    }

    [Fact]
    public async Task Register_NoCompanyName_IsRefused()
    {
        var result = await RegisterAsync(Request(company: "  "));

        Assert.False(result.Succeeded);
        Assert.Contains("company name", Assert.Single(result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignedInUser_CarriesTheCompanyIdAndName()
    {
        var registered = await RegisterAsync(Request());

        await using var scope = _services!.CreateAsyncScope();
        var factory = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<AppUser>>();
        var principal = await factory.CreateAsync(registered.User!);

        Assert.Equal(registered.User!.CompanyId, AccountClaims.CompanyIdOf(principal));
        Assert.Equal("Bilverkstad i Jönköping AB", principal.FindFirst(AccountClaims.CompanyName)?.Value);
        Assert.Equal("ammar@example.se", principal.Identity?.Name);
    }
}

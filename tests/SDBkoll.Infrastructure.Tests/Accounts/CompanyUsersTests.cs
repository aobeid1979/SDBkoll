using SDBkoll.Infrastructure.Accounts;
using SDBkoll.Infrastructure.Tests.Repositories;

namespace SDBkoll.Infrastructure.Tests.Accounts;

/// <summary>The users page lists only the users of the signed-in user's company.</summary>
[Collection(PostgreSqlTestGroup.Name)]
public sealed class CompanyUsersTests(PostgreSqlFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync(addDefaultCompany: false);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task List_ShowsOnlyTheCompanysUsers_SortedByEmail()
    {
        var ours = await database.AddCompanyAsync("Bilverkstad i Jönköping AB");
        var theirs = await database.AddCompanyAsync("Lackeriet i Huskvarna AB");
        await using (var context = database.CreateContext())
        {
            context.Users.AddRange(
                NewUser("stina@example.se", ours),
                NewUser("anders@example.se", ours),
                NewUser("other@example.se", theirs));
            await context.SaveChangesAsync();
        }

        await using var listContext = database.CreateContext();
        var users = await new CompanyUsers(listContext).ListAsync(ours);

        Assert.Equal([new CompanyUser("anders@example.se"), new CompanyUser("stina@example.se")], users);
    }

    [Fact]
    public async Task List_CompanyWithoutUsers_IsEmpty()
    {
        var company = await database.AddCompanyAsync("Ny verkstad AB");

        await using var context = database.CreateContext();

        Assert.Empty(await new CompanyUsers(context).ListAsync(company));
    }

    private static AppUser NewUser(string email, Guid companyId) => new()
    {
        Id = Guid.CreateVersion7(),
        UserName = email,
        NormalizedUserName = email.ToUpperInvariant(),
        Email = email,
        NormalizedEmail = email.ToUpperInvariant(),
        CompanyId = companyId,
    };
}

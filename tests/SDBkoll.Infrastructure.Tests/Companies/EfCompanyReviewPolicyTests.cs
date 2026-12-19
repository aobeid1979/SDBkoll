using SDBkoll.Application.Companies;
using SDBkoll.Domain.SafetyDataSheets;
using SDBkoll.Infrastructure.Accounts;
using SDBkoll.Infrastructure.Companies;
using SDBkoll.Infrastructure.Tests.Repositories;

namespace SDBkoll.Infrastructure.Tests.Companies;

/// <summary>The product list uses the review age that the signed-in user's company chose.</summary>
[Collection(PostgreSqlTestGroup.Name)]
public sealed class EfCompanyReviewPolicyTests(PostgreSqlFixture database) : IAsyncLifetime
{
    public Task InitializeAsync() => database.ResetAsync(addDefaultCompany: false);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task NewCompany_UsesThreeYears()
    {
        var company = await database.AddCompanyAsync("Bilverkstad i Jönköping AB");

        Assert.Equal(ReviewPolicy.Default, await PolicyOf(company));
    }

    [Fact]
    public async Task UsesTheCompanysOwnChoice_NotAnotherCompanys()
    {
        var ours = await database.AddCompanyAsync("Bilverkstad i Jönköping AB");
        var theirs = await database.AddCompanyAsync("Lackeriet i Huskvarna AB");
        await using (var context = database.CreateContext())
        {
            await new CompanySettings(context).SaveAsync(ours, new CompanySettingsValues("Bilverkstad i Jönköping AB", null, 5));
        }

        Assert.Equal(5, (await PolicyOf(ours)).MaxAgeInYears);
        Assert.Equal(3, (await PolicyOf(theirs)).MaxAgeInYears);
    }

    [Fact]
    public async Task NoSignedInCompany_UsesThreeYears()
    {
        var policy = new EfCompanyReviewPolicy(database.ContextFactory, currentCompany: null);

        Assert.Equal(ReviewPolicy.Default, await policy.GetAsync());
    }

    [Fact]
    public async Task UnknownCompany_UsesThreeYears()
    {
        Assert.Equal(ReviewPolicy.Default, await PolicyOf(Guid.CreateVersion7()));
    }

    private Task<ReviewPolicy> PolicyOf(Guid companyId) =>
        new EfCompanyReviewPolicy(database.ContextFactoryFor(companyId), new SignedInCompany(companyId)).GetAsync();

    private sealed class SignedInCompany(Guid companyId) : ICurrentCompany
    {
        public Guid? Id => companyId;
    }
}

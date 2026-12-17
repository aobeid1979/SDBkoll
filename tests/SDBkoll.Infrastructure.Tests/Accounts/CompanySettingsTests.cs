using SDBkoll.Infrastructure.Accounts;
using SDBkoll.Infrastructure.Tests.Repositories;

namespace SDBkoll.Infrastructure.Tests.Accounts;

/// <summary>Company settings in a real PostgreSQL database.</summary>
[Collection(PostgreSqlTestGroup.Name)]
public sealed class CompanySettingsTests(PostgreSqlFixture database) : IAsyncLifetime
{
    private Guid _company;

    public async Task InitializeAsync()
    {
        await database.ResetAsync(addDefaultCompany: false);
        _company = await database.AddCompanyAsync("Bilverkstad i Jönköping AB");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task NewCompany_HasNoNumber_AndThreeYears()
    {
        Assert.Equal(new CompanySettingsValues("Bilverkstad i Jönköping AB", null, 3), await GetAsync(_company));
    }

    [Fact]
    public async Task Save_StoresAllThreeValues()
    {
        var errors = await SaveAsync(_company, new CompanySettingsValues("  Bilverkstaden AB ", "556036-0793", 5));

        Assert.Empty(errors);
        Assert.Equal(new CompanySettingsValues("Bilverkstaden AB", "556036-0793", 5), await GetAsync(_company));
    }

    [Fact]
    public async Task Save_EmptyNumber_RemovesIt()
    {
        await SaveAsync(_company, new CompanySettingsValues("Bilverkstaden AB", "556036-0793", 3));

        Assert.Empty(await SaveAsync(_company, new CompanySettingsValues("Bilverkstaden AB", " ", 3)));
        Assert.Null((await GetAsync(_company))!.OrganizationNumber);
    }

    [Fact]
    public async Task Save_WrongValues_ListsEveryMistake_AndSavesNothing()
    {
        var errors = await SaveAsync(_company, new CompanySettingsValues(" ", "123", 0));

        Assert.Equal(3, errors.Count);
        Assert.Equal(new CompanySettingsValues("Bilverkstad i Jönköping AB", null, 3), await GetAsync(_company));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public async Task Save_ReviewYearsAtTheLimits_IsAllowed(int years)
    {
        Assert.Empty(await SaveAsync(_company, new CompanySettingsValues("Bilverkstad i Jönköping AB", null, years)));
        Assert.Equal(years, (await GetAsync(_company))!.ReviewYears);
    }

    [Fact]
    public async Task Save_OnlyChangesTheGivenCompany()
    {
        var other = await database.AddCompanyAsync("Lackeriet i Huskvarna AB");

        await SaveAsync(_company, new CompanySettingsValues("Bilverkstaden AB", null, 2));

        Assert.Equal(new CompanySettingsValues("Lackeriet i Huskvarna AB", null, 3), await GetAsync(other));
    }

    [Fact]
    public async Task UnknownCompany_IsNull_AndCannotBeSaved()
    {
        var unknown = Guid.CreateVersion7();

        Assert.Null(await GetAsync(unknown));
        Assert.NotEmpty(await SaveAsync(unknown, new CompanySettingsValues("X AB", null, 3)));
    }

    // A new context per call, like one web request.
    private async Task<CompanySettingsValues?> GetAsync(Guid companyId)
    {
        await using var context = database.CreateContext();
        return await new CompanySettings(context).GetAsync(companyId);
    }

    private async Task<IReadOnlyList<string>> SaveAsync(Guid companyId, CompanySettingsValues values)
    {
        await using var context = database.CreateContext();
        return await new CompanySettings(context).SaveAsync(companyId, values);
    }
}

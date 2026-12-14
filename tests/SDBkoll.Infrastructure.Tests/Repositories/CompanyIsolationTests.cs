using Microsoft.EntityFrameworkCore;

using SDBkoll.Domain.Products;
using SDBkoll.Domain.SafetyDataSheets;
using SDBkoll.Infrastructure.Persistence;
using SDBkoll.Infrastructure.Products;
using SDBkoll.Infrastructure.SafetyDataSheets;

namespace SDBkoll.Infrastructure.Tests.Repositories;

/// <summary>
/// Each company sees and changes only its own data (decision 0009). Two companies, A and B,
/// in a real PostgreSQL database; every test checks that B cannot reach A's data.
/// </summary>
[Collection(PostgreSqlTestGroup.Name)]
public sealed class CompanyIsolationTests(PostgreSqlFixture database) : IAsyncLifetime
{
    private static readonly byte[] Pdf = "%PDF-1.7\nA's data sheet"u8.ToArray();

    private Guid _companyA;
    private Guid _companyB;

    public async Task InitializeAsync()
    {
        await database.ResetAsync(addDefaultCompany: false);
        _companyA = await database.AddCompanyAsync("Verkstad A");
        _companyB = await database.AddCompanyAsync("Verkstad B");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private EfProductRepository Products(Guid company) => new(database.ContextFactoryFor(company));

    private EfSafetyDataSheetRepository Sheets(Guid company) => new(database.ContextFactoryFor(company));

    private EfDataSheetFileStore Files(Guid company) => new(database.ContextFactoryFor(company), TimeProvider.System);

    // A's product with a data sheet and its PDF file.
    private async Task<(ChemicalProduct Product, SafetyDataSheet Sheet)> AddProductOfAAsync()
    {
        var product = ChemicalProduct.Create("Aceton", "Kemetyl AB", location: "Paint room");
        await Products(_companyA).AddAsync(product);
        var sheet = SafetyDataSheet.Create(product.Id, new DateOnly(2025, 3, 10), "sv", "aceton.pdf");
        await Sheets(_companyA).AddAsync(sheet);
        await Files(_companyA).SaveAsync(sheet.Id, Pdf);
        return (product, sheet);
    }

    [Fact]
    public async Task NewProduct_GetsTheCompanyOfTheSignedInUser()
    {
        var (product, _) = await AddProductOfAAsync();

        await using var context = database.CreateContext();
        var companyId = await context.Products
            .Where(p => p.Id == product.Id)
            .Select(p => EF.Property<Guid>(p, SDBkollDbContext.CompanyIdProperty))
            .SingleAsync();
        Assert.Equal(_companyA, companyId);
    }

    [Fact]
    public async Task EachCompany_SeesOnlyItsOwnProducts()
    {
        var (productOfA, _) = await AddProductOfAAsync();
        var productOfB = ChemicalProduct.Create("Bensin", "Aspen AB");
        await Products(_companyB).AddAsync(productOfB);

        Assert.Equal(productOfA.Id, Assert.Single(await Products(_companyA).ListAsync()).Id);
        Assert.Equal(productOfB.Id, Assert.Single(await Products(_companyB).ListAsync()).Id);
        Assert.Null(await Products(_companyB).GetAsync(productOfA.Id));
    }

    [Fact]
    public async Task OtherCompany_CannotSeeTheDataSheetsOrFiles()
    {
        var (product, sheet) = await AddProductOfAAsync();

        Assert.Empty(await Sheets(_companyB).ListAsync());
        Assert.Empty(await Sheets(_companyB).ListForProductAsync(product.Id));
        Assert.Null(await Sheets(_companyB).GetAsync(sheet.Id));
        Assert.Null(await Files(_companyB).GetAsync(sheet.Id));
        Assert.Empty(await Files(_companyB).WhichHaveFilesAsync([sheet.Id]));

        // A still sees everything.
        Assert.Single(await Sheets(_companyA).ListAsync());
        Assert.Equal(Pdf, await Files(_companyA).GetAsync(sheet.Id));
    }

    [Fact]
    public async Task OtherCompany_CannotChangeOrDeleteTheProduct()
    {
        var (product, _) = await AddProductOfAAsync();

        // B tries with A's product id (as if the id were guessed).
        var changed = await Products(_companyA).GetAsync(product.Id);
        changed!.Rename("Changed by B");
        Assert.False(await Products(_companyB).UpdateAsync(changed));
        Assert.False(await Products(_companyB).DeleteAsync(product.Id));

        var stillThere = await Products(_companyA).GetAsync(product.Id);
        Assert.Equal("Aceton", stillThere!.Name);
    }

    [Fact]
    public async Task OtherCompany_CannotChangeOrDeleteTheDataSheetsOrFiles()
    {
        var (product, sheet) = await AddProductOfAAsync();

        var corrected = await Sheets(_companyA).GetAsync(sheet.Id);
        corrected!.Correct(new DateOnly(2020, 1, 1), "en");
        Assert.False(await Sheets(_companyB).UpdateAsync(corrected));
        Assert.False(await Sheets(_companyB).DeleteAsync(sheet.Id));
        await Sheets(_companyB).DeleteForProductAsync(product.Id);
        await Files(_companyB).DeleteAsync(sheet.Id);

        var stillThere = await Sheets(_companyA).GetAsync(sheet.Id);
        Assert.Equal(new DateOnly(2025, 3, 10), stillThere!.RevisionDate);
        Assert.Equal(Pdf, await Files(_companyA).GetAsync(sheet.Id));
    }

    [Fact]
    public async Task OtherCompany_CannotAddADataSheetOrFileToTheProduct()
    {
        var (product, sheet) = await AddProductOfAAsync();

        await Assert.ThrowsAnyAsync<DbUpdateException>(() =>
            Sheets(_companyB).AddAsync(SafetyDataSheet.Create(product.Id, new DateOnly(2026, 1, 1), "sv", "b.pdf")));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Files(_companyB).SaveAsync(sheet.Id, "%PDF-1.7 B"u8.ToArray()));

        Assert.Single(await Sheets(_companyA).ListAsync());
        Assert.Equal(Pdf, await Files(_companyA).GetAsync(sheet.Id));
    }

    [Fact]
    public async Task Update_KeepsTheProductInItsCompany()
    {
        var (product, _) = await AddProductOfAAsync();

        var loaded = await Products(_companyA).GetAsync(product.Id);
        loaded!.Rename("Aceton teknisk");
        Assert.True(await Products(_companyA).UpdateAsync(loaded));

        Assert.Equal("Aceton teknisk", Assert.Single(await Products(_companyA).ListAsync()).Name);
        Assert.Empty(await Products(_companyB).ListAsync());
    }

    [Fact]
    public async Task NobodySignedIn_SeesNothing_AndCannotAddProducts()
    {
        await AddProductOfAAsync();

        Assert.Empty(await Products(Guid.Empty).ListAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Products(Guid.Empty).AddAsync(ChemicalProduct.Create("Ingen", "Ingen AB")));
    }

    [Fact]
    public async Task DeletingTheCompany_DeletesItsProducts()
    {
        await AddProductOfAAsync();

        await using (var context = database.CreateContext())
        {
            await context.Companies.Where(company => company.Id == _companyA).ExecuteDeleteAsync();
        }

        await using var check = database.CreateContext();
        Assert.Empty(await check.Products.ToListAsync());
        Assert.Empty(await check.DataSheetFiles.ToListAsync());
    }
}

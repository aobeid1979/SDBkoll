using SDBkoll.Application.Companies;
using SDBkoll.Application.Products;
using SDBkoll.Application.Tests.TestDoubles;
using SDBkoll.Domain.Hazards;
using SDBkoll.Domain.Products;
using SDBkoll.Domain.SafetyDataSheets;

namespace SDBkoll.Application.Tests.Products;

public class ListProductsTests
{
    // Default review policy is 3 years, so with this "today" a data sheet revised
    // on or before 2023-06-01 is due for review.
    private static readonly DateOnly Today = new(2026, 6, 1);

    private readonly FakeProductRepository _products = new();
    private readonly FakeSafetyDataSheetRepository _sheets = new();
    private readonly ListProducts _listProducts;

    public ListProductsTests() =>
        _listProducts = new ListProducts(_products, _sheets, new FixedTimeProvider(Today));

    private ChemicalProduct AddHazardousProduct(string name = "Acetone")
    {
        var product = ChemicalProduct.Create(name, "Supplier", [HazardStatement.Parse("H225")]);
        _products.Products.Add(product);
        return product;
    }

    private void AddSheet(ChemicalProduct product, DateOnly revisionDate) =>
        _sheets.Sheets.Add(SafetyDataSheet.Create(product.Id, revisionDate, "sv", "sheet.pdf"));

    [Fact]
    public async Task ExecuteAsync_NoProducts_ReturnsEmptyList()
    {
        Assert.Empty(await _listProducts.ExecuteAsync());
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsProductsSortedByNameIgnoringCase()
    {
        _products.Products.Add(ChemicalProduct.Create("cutting fluid", "Supplier"));
        _products.Products.Add(ChemicalProduct.Create("Acetone", "Supplier"));
        _products.Products.Add(ChemicalProduct.Create("Brake cleaner", "Supplier"));

        var result = await _listProducts.ExecuteAsync();

        string[] expected = ["Acetone", "Brake cleaner", "cutting fluid"];
        Assert.Equal(expected, result.Select(p => p.Name));
    }

    [Fact]
    public async Task ExecuteAsync_MapsAllFields()
    {
        var product = ChemicalProduct.Create("Acetone", "ACME Kemi AB", [HazardStatement.Parse("H225")]);
        product.AddPictogram(Pictogram.Flame);
        _products.Products.Add(product);
        AddSheet(product, new DateOnly(2025, 3, 10));

        var summary = Assert.Single(await _listProducts.ExecuteAsync());

        Assert.Equal(product.Id, summary.Id);
        Assert.Equal("Acetone", summary.Name);
        Assert.Equal("ACME Kemi AB", summary.Supplier);
        Assert.Equal("H225", Assert.Single(summary.HazardCodes));
        Assert.Equal("GHS02", Assert.Single(summary.PictogramCodes));
        Assert.True(summary.IsHazardous);
        Assert.Equal(new DateOnly(2025, 3, 10), summary.DataSheetRevisionDate);
    }

    [Fact]
    public async Task ExecuteAsync_NonHazardousWithoutSheet_IsNotRequired()
    {
        _products.Products.Add(ChemicalProduct.Create("Hand cleaner", "Supplier"));

        var summary = Assert.Single(await _listProducts.ExecuteAsync());

        Assert.Equal(DataSheetStatus.NotRequired, summary.DataSheetStatus);
        Assert.Null(summary.DataSheetRevisionDate);
    }

    [Fact]
    public async Task ExecuteAsync_HazardousWithoutSheet_IsMissing()
    {
        AddHazardousProduct();

        var summary = Assert.Single(await _listProducts.ExecuteAsync());

        Assert.Equal(DataSheetStatus.Missing, summary.DataSheetStatus);
    }

    [Theory]
    [InlineData(2023, 6, 2, DataSheetStatus.UpToDate)]     // due tomorrow
    [InlineData(2023, 6, 1, DataSheetStatus.DueForReview)] // due today
    [InlineData(2020, 1, 1, DataSheetStatus.DueForReview)] // long overdue
    [InlineData(2026, 1, 15, DataSheetStatus.UpToDate)]    // recent
    public async Task ExecuteAsync_WithSheet_UsesDefaultReviewAge(int year, int month, int day, DataSheetStatus expected)
    {
        AddSheet(AddHazardousProduct(), new DateOnly(year, month, day));

        var summary = Assert.Single(await _listProducts.ExecuteAsync());

        Assert.Equal(expected, summary.DataSheetStatus);
    }

    [Theory]
    [InlineData(5, 2022, 6, 1, DataSheetStatus.UpToDate)]     // 4 years old: fine with 5 years (default 3 would say due)
    [InlineData(5, 2021, 6, 1, DataSheetStatus.DueForReview)] // 5 years old: due
    [InlineData(1, 2025, 6, 1, DataSheetStatus.DueForReview)] // 1 year old with 1 year: due (default 3 would say fine)
    public async Task ExecuteAsync_WithSheet_UsesTheCompanysReviewAge(int years, int year, int month, int day, DataSheetStatus expected)
    {
        var list = new ListProducts(_products, _sheets, new FixedTimeProvider(Today), new FixedReviewPolicy(ReviewPolicy.Create(years)));
        AddSheet(AddHazardousProduct(), new DateOnly(year, month, day));

        var summary = Assert.Single(await list.ExecuteAsync());

        Assert.Equal(expected, summary.DataSheetStatus);
    }

    [Fact]
    public async Task ExecuteAsync_SeveralRevisions_UsesNewest()
    {
        var product = AddHazardousProduct();
        AddSheet(product, new DateOnly(2019, 1, 1));
        AddSheet(product, new DateOnly(2025, 9, 1));
        AddSheet(product, new DateOnly(2021, 1, 1));

        var summary = Assert.Single(await _listProducts.ExecuteAsync());

        Assert.Equal(DataSheetStatus.UpToDate, summary.DataSheetStatus);
        Assert.Equal(new DateOnly(2025, 9, 1), summary.DataSheetRevisionDate);
    }

    [Fact]
    public async Task ExecuteAsync_SheetOfAnotherProduct_IsNotUsed()
    {
        var acetone = AddHazardousProduct("Acetone");
        var brakeCleaner = AddHazardousProduct("Brake cleaner");
        AddSheet(acetone, new DateOnly(2025, 1, 1));

        var result = await _listProducts.ExecuteAsync();

        Assert.Equal(DataSheetStatus.UpToDate, result.Single(p => p.Id == acetone.Id).DataSheetStatus);
        Assert.Equal(DataSheetStatus.Missing, result.Single(p => p.Id == brakeCleaner.Id).DataSheetStatus);
    }

    [Fact]
    public async Task ExecuteAsync_WrongPictogram_IsReported()
    {
        // H225 requires GHS02 (flame); GHS03 (flame over circle) is for oxidisers.
        var product = AddHazardousProduct("Ethanol");
        product.AddPictogram(Pictogram.FlameOverCircle);

        var summary = Assert.Single(await _listProducts.ExecuteAsync());

        Assert.Equal("GHS02", Assert.Single(summary.MissingPictogramCodes));
        Assert.Equal("GHS03", Assert.Single(summary.UnexpectedPictogramCodes));
    }

    [Fact]
    public async Task ExecuteAsync_MatchingPictograms_ReportNothing()
    {
        var product = AddHazardousProduct("Acetone");
        product.AddPictogram(Pictogram.Flame);

        var summary = Assert.Single(await _listProducts.ExecuteAsync());

        Assert.Empty(summary.MissingPictogramCodes);
        Assert.Empty(summary.UnexpectedPictogramCodes);
    }

    [Fact]
    public async Task ExecuteAsync_DatesAreLocalCalendarDays()
    {
        // 23:30 UTC on 22 Nov is 00:30 on 23 Nov in Swedish winter time (UTC+1).
        var addedAt = new DateTimeOffset(2026, 11, 22, 23, 30, 0, TimeSpan.Zero);
        var product = ChemicalProduct.Create("Acetone", "Supplier", addedAt: addedAt);
        product.Update("Acetone", "Other AB", null, [], [], addedAt.AddDays(2));
        _products.Products.Add(product);
        var list = new ListProducts(_products, _sheets, new SwedishWinterTime());

        var summary = Assert.Single(await list.ExecuteAsync());

        Assert.Equal(new DateOnly(2026, 11, 23), summary.AddedOn);
        Assert.Equal(new DateOnly(2026, 11, 25), summary.LastChangedOn);
    }

    private sealed class SwedishWinterTime : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone { get; } =
            TimeZoneInfo.CreateCustomTimeZone("UTC+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1");
    }

    [Fact]
    public async Task ExecuteAsync_IncludesLocation()
    {
        _products.Products.Add(ChemicalProduct.Create("Acetone", "Supplier", location: "Storage"));

        Assert.Equal("Storage", Assert.Single(await _listProducts.ExecuteAsync()).Location);
    }

    // The company's review age, as chosen on the Settings page.
    private sealed class FixedReviewPolicy(ReviewPolicy policy) : ICompanyReviewPolicy
    {
        public Task<ReviewPolicy> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(policy);
    }
}

using SDBkoll.Application.Companies;
using SDBkoll.Application.Products;
using SDBkoll.Application.Tests.TestDoubles;
using SDBkoll.Domain.Hazards;
using SDBkoll.Domain.Products;
using SDBkoll.Domain.SafetyDataSheets;

namespace SDBkoll.Application.Tests.Products;

public class InventoryOverviewTests
{
    // With the default 3 years, a data sheet revised on or before 2023-06-01 is due for review.
    private static readonly DateOnly Today = new(2026, 6, 1);

    private readonly FakeProductRepository _products = new();
    private readonly FakeSafetyDataSheetRepository _sheets = new();

    private InventoryOverview Overview(ICompanyReviewPolicy? policy = null) =>
        new(new ListProducts(_products, _sheets, new FixedTimeProvider(Today), policy), policy);

    private ChemicalProduct AddProduct(string name, bool hazardous = true)
    {
        var product = hazardous
            ? ChemicalProduct.Create(name, "Supplier", [HazardStatement.Parse("H225")])
            : ChemicalProduct.Create(name, "Supplier", []);
        if (hazardous)
        {
            // H225 requires the flame pictogram (CLP), so the pictograms are correct.
            product.AddPictogram(Pictogram.Flame);
        }

        _products.Products.Add(product);
        return product;
    }

    private void AddSheet(ChemicalProduct product, DateOnly revisionDate) =>
        _sheets.Sheets.Add(SafetyDataSheet.Create(product.Id, revisionDate, "sv", "sheet.pdf"));

    [Fact]
    public async Task NoProducts_AllZero()
    {
        var overview = await Overview().ExecuteAsync();

        Assert.Equal(0, overview.TotalProducts);
        Assert.Equal(0, overview.NeedsAttentionCount);
        Assert.Empty(overview.NeedsAttention);
        Assert.Equal(3, overview.ReviewYears);
    }

    [Fact]
    public async Task CountsEachStatus()
    {
        AddProduct("Missing sheet");
        AddSheet(AddProduct("Old sheet"), new DateOnly(2020, 1, 1));
        AddSheet(AddProduct("New sheet"), new DateOnly(2025, 1, 1));
        AddProduct("Water", hazardous: false);

        var overview = await Overview().ExecuteAsync();

        Assert.Equal(4, overview.TotalProducts);
        Assert.Equal(3, overview.HazardousProducts);
        Assert.Equal(1, overview.MissingDataSheets);
        Assert.Equal(1, overview.DueForReview);
        Assert.Equal(1, overview.UpToDate);
        Assert.Equal(2, overview.NeedsAttentionCount);
    }

    [Fact]
    public async Task NeedsAttention_MissingFirst_ThenOldestSheet()
    {
        AddSheet(AddProduct("B old"), new DateOnly(2022, 1, 1));
        AddSheet(AddProduct("A oldest"), new DateOnly(2019, 1, 1));
        AddProduct("Z missing");
        AddSheet(AddProduct("Fine"), new DateOnly(2025, 1, 1));

        var overview = await Overview().ExecuteAsync();

        Assert.Equal(["Z missing", "A oldest", "B old"], overview.NeedsAttention.Select(p => p.Name));
    }

    [Fact]
    public async Task NeedsAttention_ListsAtMostTen_ButCountsAll()
    {
        for (var i = 0; i < 12; i++)
        {
            AddProduct($"Product {i:00}");
        }

        var overview = await Overview().ExecuteAsync();

        Assert.Equal(InventoryOverview.MaxListed, overview.NeedsAttention.Count);
        Assert.Equal(12, overview.NeedsAttentionCount);
    }

    [Fact]
    public async Task CountsPictogramProblems()
    {
        // H225 requires GHS02 (flame); this product has none.
        _products.Products.Add(ChemicalProduct.Create("No flame", "Supplier", [HazardStatement.Parse("H225")]));
        AddProduct("Correct");

        Assert.Equal(1, (await Overview().ExecuteAsync()).PictogramProblems);
    }

    [Fact]
    public async Task UsesTheCompanysReviewAge()
    {
        AddSheet(AddProduct("Four years old"), new DateOnly(2022, 6, 1));

        var overview = await Overview(new FixedReviewPolicy(ReviewPolicy.Create(5))).ExecuteAsync();

        Assert.Equal(5, overview.ReviewYears);
        Assert.Equal(0, overview.DueForReview);
        Assert.Equal(1, overview.UpToDate);
    }

    private sealed class FixedReviewPolicy(ReviewPolicy policy) : ICompanyReviewPolicy
    {
        public Task<ReviewPolicy> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(policy);
    }
}

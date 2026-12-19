using SDBkoll.Application.Companies;
using SDBkoll.Domain.SafetyDataSheets;

namespace SDBkoll.Application.Products;

/// <summary>The numbers and the to-do list on the home page.</summary>
/// <param name="TotalProducts">All products of the company.</param>
/// <param name="HazardousProducts">Products with at least one hazard statement or pictogram.</param>
/// <param name="MissingDataSheets">Hazardous products without a safety data sheet.</param>
/// <param name="DueForReview">Products whose latest data sheet is older than the review age.</param>
/// <param name="UpToDate">Products whose latest data sheet is younger than the review age.</param>
/// <param name="PictogramProblems">Products whose pictograms do not match their hazard statements (CLP).</param>
/// <param name="ReviewYears">The company's review age in years.</param>
/// <param name="NeedsAttention">
/// The first products to act on: missing data sheets first, then the oldest data sheets.
/// At most <see cref="InventoryOverview.MaxListed"/>.
/// </param>
public sealed record OverviewResult(
    int TotalProducts,
    int HazardousProducts,
    int MissingDataSheets,
    int DueForReview,
    int UpToDate,
    int PictogramProblems,
    int ReviewYears,
    IReadOnlyList<ProductSummary> NeedsAttention)
{
    /// <summary>How many products need action: a missing data sheet or one due for review.</summary>
    public int NeedsAttentionCount => MissingDataSheets + DueForReview;
}

/// <summary>
/// Use case: the overview on the home page. Shows at a glance what needs to be done,
/// the first step towards reminders (v0.8.0).
/// </summary>
/// <param name="listProducts">The product list, with the data sheet status of each product.</param>
/// <param name="reviewPolicy">The company's review age; without one, <see cref="ReviewPolicy.Default"/>.</param>
public sealed class InventoryOverview(ListProducts listProducts, ICompanyReviewPolicy? reviewPolicy = null)
{
    /// <summary>The most products listed under "Needs attention"; the product list shows all of them.</summary>
    public const int MaxListed = 10;

    /// <summary>Counts the products and picks the ones to act on first.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The overview.</returns>
    public async Task<OverviewResult> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var products = await listProducts.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        var policy = reviewPolicy is null
            ? ReviewPolicy.Default
            : await reviewPolicy.GetAsync(cancellationToken).ConfigureAwait(false);

        // Missing first (no data sheet at all is the bigger problem), then the oldest data sheet first.
        var toDo = products
            .Where(ProductSearch.NeedsAttention)
            .OrderBy(product => product.DataSheetStatus == DataSheetStatus.Missing ? 0 : 1)
            .ThenBy(product => product.DataSheetRevisionDate)
            .ThenBy(product => product.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MaxListed)
            .ToList();

        return new OverviewResult(
            TotalProducts: products.Count,
            HazardousProducts: products.Count(product => product.IsHazardous),
            MissingDataSheets: products.Count(product => product.DataSheetStatus == DataSheetStatus.Missing),
            DueForReview: products.Count(product => product.DataSheetStatus == DataSheetStatus.DueForReview),
            UpToDate: products.Count(product => product.DataSheetStatus == DataSheetStatus.UpToDate),
            PictogramProblems: products.Count(product =>
                product.MissingPictogramCodes.Count > 0 || product.UnexpectedPictogramCodes.Count > 0),
            ReviewYears: policy.MaxAgeInYears,
            NeedsAttention: toDo);
    }
}

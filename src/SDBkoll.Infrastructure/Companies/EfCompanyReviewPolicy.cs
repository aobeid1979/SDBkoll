using Microsoft.EntityFrameworkCore;

using SDBkoll.Application.Companies;
using SDBkoll.Domain.SafetyDataSheets;
using SDBkoll.Infrastructure.Persistence;

namespace SDBkoll.Infrastructure.Companies;

/// <summary>
/// Reads the signed-in user's company's review age from the <c>companies</c> table
/// (column <c>review_policy_years</c>).
/// </summary>
/// <param name="contextFactory">Creates database contexts.</param>
/// <param name="currentCompany">The signed-in user's company; none outside a signed-in request.</param>
public sealed class EfCompanyReviewPolicy(
    IDbContextFactory<SDBkollDbContext> contextFactory,
    ICurrentCompany? currentCompany = null) : ICompanyReviewPolicy
{
    /// <inheritdoc />
    public async Task<ReviewPolicy> GetAsync(CancellationToken cancellationToken = default)
    {
        if (currentCompany?.Id is not { } companyId)
        {
            return ReviewPolicy.Default;
        }

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var policy = await context.Companies.AsNoTracking()
            .Where(company => company.Id == companyId)
            .Select(company => company.ReviewPolicy)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return policy ?? ReviewPolicy.Default;
    }
}

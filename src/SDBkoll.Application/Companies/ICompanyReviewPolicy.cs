using SDBkoll.Domain.SafetyDataSheets;

namespace SDBkoll.Application.Companies;

/// <summary>
/// The review age chosen by the signed-in user's company (Settings page): how old a safety data
/// sheet may be before it is due for review.
/// </summary>
public interface ICompanyReviewPolicy
{
    /// <summary>The current company's review policy.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The company's policy, or <see cref="ReviewPolicy.Default"/> when there is no company.</returns>
    Task<ReviewPolicy> GetAsync(CancellationToken cancellationToken = default);
}

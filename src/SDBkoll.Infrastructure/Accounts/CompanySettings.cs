using Microsoft.EntityFrameworkCore;

using SDBkoll.Domain.Companies;
using SDBkoll.Domain.SafetyDataSheets;
using SDBkoll.Infrastructure.Persistence;

namespace SDBkoll.Infrastructure.Accounts;

/// <summary>A company's settings, as text and numbers for the settings form.</summary>
/// <param name="Name">The company name.</param>
/// <param name="OrganizationNumber">The organisation number, or empty when not given.</param>
/// <param name="ReviewYears">How many years a safety data sheet may be old before it is due for review.</param>
public sealed record CompanySettingsValues(string Name, string? OrganizationNumber, int ReviewYears);

/// <summary>
/// Reads and changes a company's settings (decision 0009): name, organisation number and the
/// review age for safety data sheets.
/// </summary>
/// <param name="context">The database context.</param>
public sealed class CompanySettings(SDBkollDbContext context)
{
    /// <summary>The settings of a company.</summary>
    /// <param name="companyId">The company.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The settings, or <see langword="null"/> when the company does not exist.</returns>
    public async Task<CompanySettingsValues?> GetAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var company = await context.Companies.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            .ConfigureAwait(false);
        return company is null
            ? null
            : new CompanySettingsValues(company.Name, company.OrganizationNumber?.Value, company.ReviewPolicy.MaxAgeInYears);
    }

    /// <summary>Checks and saves new settings. Nothing is saved when any value is wrong.</summary>
    /// <param name="companyId">The company.</param>
    /// <param name="values">The new settings.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>What to fix; empty when the settings were saved.</returns>
    public async Task<IReadOnlyList<string>> SaveAsync(Guid companyId, CompanySettingsValues values, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);

        var company = await context.Companies
            .SingleOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            .ConfigureAwait(false);
        if (company is null)
        {
            return ["The company no longer exists."];
        }

        // Check every value first, so the user sees all mistakes at once.
        var errors = new List<string>();
        try
        {
            company.Rename(values.Name);
        }
        catch (ArgumentException)
        {
            errors.Add($"Enter the company name (at most {Company.MaxNameLength} characters).");
        }

        if (string.IsNullOrWhiteSpace(values.OrganizationNumber))
        {
            company.ChangeOrganizationNumber(null);
        }
        else if (OrganizationNumber.TryParse(values.OrganizationNumber, out var number))
        {
            company.ChangeOrganizationNumber(number);
        }
        else
        {
            errors.Add("The organisation number is not valid. Write it as NNNNNN-NNNN, or leave it empty.");
        }

        if (values.ReviewYears is < ReviewPolicy.MinYears or > ReviewPolicy.MaxYears)
        {
            errors.Add($"The review age must be from {ReviewPolicy.MinYears} to {ReviewPolicy.MaxYears} years.");
        }
        else
        {
            company.ChangeReviewPolicy(ReviewPolicy.Create(values.ReviewYears));
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return [];
    }
}

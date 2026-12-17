using Microsoft.EntityFrameworkCore;

using SDBkoll.Infrastructure.Persistence;

namespace SDBkoll.Infrastructure.Accounts;

/// <summary>A user of a company, for the company's users page.</summary>
/// <param name="Email">The user's email (also the user name).</param>
public sealed record CompanyUser(string Email);

/// <summary>Lists the people who can sign in to a company (decision 0009).</summary>
/// <param name="context">The database context.</param>
public sealed class CompanyUsers(SDBkollDbContext context)
{
    /// <summary>The users of a company, sorted by email.</summary>
    /// <param name="companyId">The company.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The company's users; never users of another company.</returns>
    public async Task<IReadOnlyList<CompanyUser>> ListAsync(Guid companyId, CancellationToken cancellationToken = default) =>
        await context.Users.AsNoTracking()
            .Where(user => user.CompanyId == companyId)
            .OrderBy(user => user.Email)
            .Select(user => new CompanyUser(user.Email ?? user.UserName ?? string.Empty))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}

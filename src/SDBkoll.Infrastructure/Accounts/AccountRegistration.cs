using Microsoft.AspNetCore.Identity;

using SDBkoll.Domain.Companies;
using SDBkoll.Infrastructure.Persistence;

namespace SDBkoll.Infrastructure.Accounts;

/// <summary>What a person fills in to start using SDBkoll.</summary>
/// <param name="CompanyName">The company name, for example "Bilverkstad i Jönköping AB".</param>
/// <param name="OrganizationNumber">The organisation number as typed, or empty.</param>
/// <param name="Email">The email address; it is also the user name.</param>
/// <param name="Password">The password, checked by Identity's rules.</param>
public sealed record RegistrationRequest(string CompanyName, string? OrganizationNumber, string Email, string Password);

/// <summary>The outcome of a registration: the new user, or messages the person can fix.</summary>
/// <param name="User">The new user, or <see langword="null"/> when registration failed.</param>
/// <param name="Errors">What to fix; empty when it succeeded.</param>
public sealed record RegistrationResult(AppUser? User, IReadOnlyList<string> Errors)
{
    /// <summary><see langword="true"/> if the company and the user were created.</summary>
    public bool Succeeded => User is not null;
}

/// <summary>
/// Registers a new company together with its first user (decision 0009).
/// </summary>
/// <remarks>
/// The company is saved first, because the user row refers to it. If Identity then refuses the user
/// (password too weak, email already taken, …), the company is removed again, so a failed
/// registration leaves nothing behind.
/// </remarks>
/// <param name="userManager">Identity's user manager: creates the user and checks the password rules.</param>
/// <param name="context">The database context that stores the company.</param>
public sealed class AccountRegistration(UserManager<AppUser> userManager, SDBkollDbContext context)
{
    /// <summary>Creates the company and its first user.</summary>
    /// <param name="request">What the person filled in.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new user, or the messages to show.</returns>
    public async Task<RegistrationResult> RegisterAsync(RegistrationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Company company;
        try
        {
            company = Company.Create(request.CompanyName, ParseOrganizationNumber(request.OrganizationNumber));
        }
        catch (ArgumentException)
        {
            return Failure($"Enter the company name (at most {Company.MaxNameLength} characters).");
        }
        catch (FormatException)
        {
            return Failure("The organisation number is not valid. Write it as NNNNNN-NNNN, or leave it empty.");
        }

        context.Companies.Add(company);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var email = request.Email.Trim();
        var user = new AppUser { UserName = email, Email = email, CompanyId = company.Id };
        var created = await userManager.CreateAsync(user, request.Password).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            context.Companies.Remove(company);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new RegistrationResult(null, created.Errors.Select(error => error.Description).ToList());
        }

        return new RegistrationResult(user, []);
    }

    // Empty means "not given"; anything else must be a valid number.
    private static OrganizationNumber? ParseOrganizationNumber(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : OrganizationNumber.Parse(text);

    private static RegistrationResult Failure(string message) => new(null, [message]);
}

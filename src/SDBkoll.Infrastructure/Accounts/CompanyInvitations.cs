using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using SDBkoll.Infrastructure.Persistence;

namespace SDBkoll.Infrastructure.Accounts;

/// <summary>A new invitation: the code for the link (shown once) and when it expires.</summary>
/// <param name="Token">The random code to put in the link. It is not stored and cannot be shown again.</param>
/// <param name="ExpiresAt">When the link stops working (UTC).</param>
public sealed record CreatedInvitation(string Token, DateTimeOffset ExpiresAt);

/// <summary>What the join page shows about a valid invitation.</summary>
/// <param name="CompanyName">The company the colleague joins.</param>
/// <param name="InvitedBy">The email of the user who created the invitation.</param>
/// <param name="ExpiresAt">When the link stops working (UTC).</param>
public sealed record InvitationInfo(string CompanyName, string InvitedBy, DateTimeOffset ExpiresAt);

/// <summary>An invitation that has not been used yet, for the company's users page.</summary>
/// <param name="Id">The invitation's id.</param>
/// <param name="CreatedByEmail">Who created it.</param>
/// <param name="CreatedAt">When it was created (UTC).</param>
/// <param name="ExpiresAt">When it stops working (UTC).</param>
public sealed record OpenInvitation(Guid Id, string CreatedByEmail, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

/// <summary>
/// Invites colleagues into a company with a link (decision 0009): a user of the company creates a
/// link, sends it to the colleague, and the colleague chooses a password and joins the company.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>The link holds 32 random bytes; only their SHA-256 fingerprint is stored.</item>
/// <item>A link works once, and for <see cref="ValidFor"/> after it is created.</item>
/// <item>The same messages are used for an unknown, used and expired link, so a link cannot be tested.</item>
/// </list>
/// </remarks>
/// <param name="context">The database context.</param>
/// <param name="userManager">Identity's user manager: creates the colleague's user with the password rules.</param>
/// <param name="timeProvider">The clock (a fixed one in tests).</param>
public sealed class CompanyInvitations(SDBkollDbContext context, UserManager<AppUser> userManager, TimeProvider timeProvider)
{
    /// <summary>How long a link works.</summary>
    public static readonly TimeSpan ValidFor = TimeSpan.FromDays(7);

    /// <summary>The message for a link that is unknown, already used or expired.</summary>
    public const string InvalidLinkMessage = "This invitation link is not valid. It may have been used already or expired; ask for a new one.";

    /// <summary>Creates an invitation into a company.</summary>
    /// <param name="companyId">The company to join.</param>
    /// <param name="createdByEmail">The email of the user who creates it.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The code for the link, shown once, and when it expires.</returns>
    public async Task<CreatedInvitation> CreateAsync(Guid companyId, string createdByEmail, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(createdByEmail);

        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = timeProvider.GetUtcNow();
        var invitation = new Invitation
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            TokenHash = Fingerprint(token),
            CreatedByEmail = createdByEmail,
            CreatedAt = now,
            ExpiresAt = now + ValidFor,
        };

        context.Invitations.Add(invitation);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new CreatedInvitation(token, invitation.ExpiresAt);
    }

    /// <summary>Looks up a link for the join page.</summary>
    /// <param name="token">The code from the link.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The company and inviter, or <see langword="null"/> when the link is unknown, used or expired.</returns>
    public async Task<InvitationInfo?> FindAsync(string? token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var hash = Fingerprint(token);
        var now = timeProvider.GetUtcNow();
        return await context.Invitations
            .Where(invitation => invitation.TokenHash == hash && invitation.AcceptedAt == null && invitation.ExpiresAt > now)
            .Join(context.Companies, invitation => invitation.CompanyId, company => company.Id,
                (invitation, company) => new InvitationInfo(company.Name, invitation.CreatedByEmail, invitation.ExpiresAt))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Uses a link: creates the colleague's user in the invitation's company. Afterwards the link no longer works.
    /// </summary>
    /// <param name="token">The code from the link.</param>
    /// <param name="email">The colleague's email; it is also the user name.</param>
    /// <param name="password">The colleague's password, checked by Identity's rules.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new user, or the messages to show. A refused password or email leaves the link usable.</returns>
    public async Task<RegistrationResult> AcceptAsync(string? token, string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return new RegistrationResult(null, [InvalidLinkMessage]);
        }

        var hash = Fingerprint(token);
        var now = timeProvider.GetUtcNow();
        var invitation = await context.Invitations.AsNoTracking()
            .SingleOrDefaultAsync(i => i.TokenHash == hash && i.AcceptedAt == null && i.ExpiresAt > now, cancellationToken)
            .ConfigureAwait(false);
        if (invitation is null)
        {
            return new RegistrationResult(null, [InvalidLinkMessage]);
        }

        // Claim the link first, in one database statement, so two people cannot use it at the same time.
        var claimed = await context.Invitations
            .Where(i => i.Id == invitation.Id && i.AcceptedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.AcceptedAt, now), cancellationToken)
            .ConfigureAwait(false);
        if (claimed == 0)
        {
            return new RegistrationResult(null, [InvalidLinkMessage]);
        }

        var trimmed = email.Trim();
        var user = new AppUser { UserName = trimmed, Email = trimmed, CompanyId = invitation.CompanyId };
        var created = await userManager.CreateAsync(user, password).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            // Release the link again, so the colleague can fix the password or email and try once more.
            await context.Invitations
                .Where(i => i.Id == invitation.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(i => i.AcceptedAt, (DateTimeOffset?)null), cancellationToken)
                .ConfigureAwait(false);
            return new RegistrationResult(null, created.Errors.Select(error => error.Description).ToList());
        }

        await context.Invitations
            .Where(i => i.Id == invitation.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.AcceptedUserId, user.Id), cancellationToken)
            .ConfigureAwait(false);
        return new RegistrationResult(user, []);
    }

    /// <summary>The invitations of a company that can still be used, newest first.</summary>
    /// <param name="companyId">The company.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The open invitations.</returns>
    public async Task<IReadOnlyList<OpenInvitation>> ListOpenAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        return await context.Invitations.AsNoTracking()
            .Where(invitation => invitation.CompanyId == companyId && invitation.AcceptedAt == null && invitation.ExpiresAt > now)
            .OrderByDescending(invitation => invitation.CreatedAt)
            .Select(invitation => new OpenInvitation(invitation.Id, invitation.CreatedByEmail, invitation.CreatedAt, invitation.ExpiresAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Cancels an open invitation of a company, so its link stops working.</summary>
    /// <param name="companyId">The company the invitation must belong to.</param>
    /// <param name="invitationId">The invitation.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns><see langword="true"/> if an open invitation was cancelled.</returns>
    public async Task<bool> CancelAsync(Guid companyId, Guid invitationId, CancellationToken cancellationToken = default)
    {
        var deleted = await context.Invitations
            .Where(invitation => invitation.Id == invitationId && invitation.CompanyId == companyId && invitation.AcceptedAt == null)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        return deleted == 1;
    }

    // The SHA-256 fingerprint of the code, as lower-case hexadecimal.
    private static string Fingerprint(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

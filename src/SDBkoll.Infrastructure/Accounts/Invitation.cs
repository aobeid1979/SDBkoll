namespace SDBkoll.Infrastructure.Accounts;

/// <summary>
/// An invitation to join a company: a row in table <c>invitations</c>.
/// </summary>
/// <remarks>
/// The link holds a long random code; only its SHA-256 fingerprint (<see cref="TokenHash"/>) is
/// stored, so someone who can read the database cannot use the links. An invitation works once
/// and only until <see cref="ExpiresAt"/>.
/// </remarks>
public sealed class Invitation
{
    /// <summary>The invitation's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The company the colleague joins.</summary>
    public Guid CompanyId { get; set; }

    /// <summary>The SHA-256 fingerprint of the code in the link, as 64 hexadecimal characters.</summary>
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>The email of the user who created the invitation, to show who invited whom.</summary>
    public string CreatedByEmail { get; set; } = string.Empty;

    /// <summary>When the invitation was created (UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>After this moment the link no longer works (UTC).</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>When the link was used, or <see langword="null"/> while it is still open.</summary>
    public DateTimeOffset? AcceptedAt { get; set; }

    /// <summary>The user created with the link, or <see langword="null"/> while it is still open.</summary>
    public Guid? AcceptedUserId { get; set; }
}

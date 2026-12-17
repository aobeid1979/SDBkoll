using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SDBkoll.Domain.Companies;
using SDBkoll.Infrastructure.Accounts;

namespace SDBkoll.Infrastructure.Persistence.Configurations;

/// <summary>How an <see cref="Invitation"/> is stored: table <c>invitations</c>.</summary>
internal sealed class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("invitations");

        builder.HasKey(invitation => invitation.Id);
        builder.Property(invitation => invitation.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(invitation => invitation.CompanyId).HasColumnName("company_id");
        builder.Property(invitation => invitation.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsRequired();
        builder.Property(invitation => invitation.CreatedByEmail).HasColumnName("created_by_email").HasMaxLength(256).IsRequired();
        builder.Property(invitation => invitation.CreatedAt).HasColumnName("created_at");
        builder.Property(invitation => invitation.ExpiresAt).HasColumnName("expires_at");
        builder.Property(invitation => invitation.AcceptedAt).HasColumnName("accepted_at");
        builder.Property(invitation => invitation.AcceptedUserId).HasColumnName("accepted_user_id");

        // A link is looked up by its fingerprint, which is unique.
        builder.HasIndex(invitation => invitation.TokenHash).IsUnique();

        // Deleting a company deletes its invitations.
        builder.HasOne<Company>()
            .WithMany()
            .HasForeignKey(invitation => invitation.CompanyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

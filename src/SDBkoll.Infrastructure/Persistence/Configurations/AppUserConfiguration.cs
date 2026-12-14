using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SDBkoll.Domain.Companies;
using SDBkoll.Infrastructure.Accounts;

namespace SDBkoll.Infrastructure.Persistence.Configurations;

/// <summary>
/// SDBkoll's additions to Identity's <c>AspNetUsers</c> table: the link to the user's company.
/// </summary>
internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // A company cannot be deleted while it still has users.
        builder.HasOne<Company>()
            .WithMany()
            .HasForeignKey(user => user.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

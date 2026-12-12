using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using SDBkoll.Domain.Companies;
using SDBkoll.Domain.SafetyDataSheets;

namespace SDBkoll.Infrastructure.Persistence.Configurations;

/// <summary>
/// How a <see cref="Company"/> is stored: table <c>companies</c> (decision 0009).
/// </summary>
/// <remarks>
/// The company's workplaces are not stored yet: products have a free-text location for now
/// (v0.6.0). They can become real workplaces of the company later.
/// </remarks>
internal sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("companies");

        builder.HasKey(company => company.Id);

        builder.Property(company => company.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(company => company.Name)
            .HasColumnName("name")
            .HasMaxLength(Company.MaxNameLength)
            .IsRequired();

        // Stored in the standard format, for example "556036-0793"; NULL when not given
        // (EF Core does not pass NULL to the conversion).
        builder.Property(company => company.OrganizationNumber)
            .HasColumnName("organization_number")
            .HasMaxLength(11)
            .HasConversion(number => number!.Value, value => OrganizationNumber.Parse(value));

        // Stored as the number of years, for example 3.
        builder.Property(company => company.ReviewPolicy)
            .HasColumnName("review_policy_years")
            .HasConversion(policy => policy.MaxAgeInYears, years => ReviewPolicy.Create(years));

        builder.Ignore(company => company.Workplaces);
    }
}

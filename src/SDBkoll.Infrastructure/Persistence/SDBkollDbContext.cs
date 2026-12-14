using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

using SDBkoll.Domain.Companies;
using SDBkoll.Domain.Products;
using SDBkoll.Domain.SafetyDataSheets;
using SDBkoll.Infrastructure.Accounts;

namespace SDBkoll.Infrastructure.Persistence;

/// <summary>
/// The EF Core database context: the connection between the domain model and the PostgreSQL tables.
/// </summary>
/// <remarks>
/// The domain classes contain no database code. How each class is stored is described
/// in the configuration classes in the <c>Configurations</c> folder, which are found automatically.
/// The base class <see cref="IdentityDbContext{TUser, TRole, TKey}"/> adds the user account tables
/// of ASP.NET Core Identity (<c>AspNetUsers</c>, <c>AspNetRoles</c>, …; decision 0009). They keep
/// Identity's standard names, so Microsoft's documentation and tools apply to them unchanged.
/// </remarks>
/// <param name="options">Database provider and connection string, set up in <c>Program.cs</c>.</param>
public sealed class SDBkollDbContext(DbContextOptions<SDBkollDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    /// <summary>The chemical products (table <c>products</c>).</summary>
    public DbSet<ChemicalProduct> Products => Set<ChemicalProduct>();

    /// <summary>The safety data sheets (table <c>safety_data_sheets</c>).</summary>
    public DbSet<SafetyDataSheet> SafetyDataSheets => Set<SafetyDataSheet>();

    /// <summary>The customer companies (table <c>companies</c>).</summary>
    public DbSet<Company> Companies => Set<Company>();

    /// <summary>The PDF files of the safety data sheets (table <c>safety_data_sheet_files</c>).</summary>
    public DbSet<StoredDataSheetFile> DataSheetFiles => Set<StoredDataSheetFile>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // The Identity tables first; then SDBkoll's own tables.
        base.OnModelCreating(builder);

        // Applies every IEntityTypeConfiguration in this assembly.
        builder.ApplyConfigurationsFromAssembly(typeof(SDBkollDbContext).Assembly);
    }
}

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

using SDBkoll.Application.Companies;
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
///
/// <para><b>Each company sees only its own data (decision 0009).</b> Every product row has a
/// <c>company_id</c> (a hidden "shadow" property, so the domain class does not need it). With a
/// current company, every query only returns that company's products, their data sheets and
/// their files (query filters), new products get the company automatically, and changing or
/// deleting another company's product or data sheet fails. The rule lives here, in one place,
/// so no use case or page can forget it.</para>
///
/// <para>Without an <see cref="ICurrentCompany"/> (migrations, design-time tools, tests of the
/// data layer itself) the context is not limited to one company.</para>
/// </remarks>
/// <param name="options">Database provider and connection string, set up in <c>Program.cs</c>.</param>
/// <param name="currentCompany">
/// The signed-in user's company. When given but empty (nobody signed in), no product is visible
/// and none can be added.
/// </param>
public sealed class SDBkollDbContext(DbContextOptions<SDBkollDbContext> options, ICurrentCompany? currentCompany = null)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    /// <summary>The name of the hidden property (and column <c>company_id</c>) that links a product to its company.</summary>
    public const string CompanyIdProperty = "CompanyId";

    // Read by the query filters each time a query runs (EF Core uses the values of this context).
    private bool LimitedToOneCompany => currentCompany is not null;

    private Guid CurrentCompanyId => currentCompany?.Id ?? Guid.Empty;

    /// <summary>The chemical products (table <c>products</c>).</summary>
    public DbSet<ChemicalProduct> Products => Set<ChemicalProduct>();

    /// <summary>The safety data sheets (table <c>safety_data_sheets</c>).</summary>
    public DbSet<SafetyDataSheet> SafetyDataSheets => Set<SafetyDataSheet>();

    /// <summary>The customer companies (table <c>companies</c>).</summary>
    public DbSet<Company> Companies => Set<Company>();

    /// <summary>Invitations to join a company (table <c>invitations</c>).</summary>
    public DbSet<Invitation> Invitations => Set<Invitation>();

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

        // Each company sees only its own products; data sheets follow their product, files their data sheet.
        builder.Entity<ChemicalProduct>().HasQueryFilter(product =>
            !LimitedToOneCompany || EF.Property<Guid>(product, CompanyIdProperty) == CurrentCompanyId);
        builder.Entity<SafetyDataSheet>().HasQueryFilter(sheet =>
            Products.Any(product => product.Id == sheet.ProductId));
        builder.Entity<StoredDataSheetFile>().HasQueryFilter(file =>
            SafetyDataSheets.Any(sheet => sheet.Id == file.SheetId));
    }

    /// <inheritdoc />
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyCompanyRules();
        CheckChangedRowsBelongToTheCompany(useAsync: false, CancellationToken.None).GetAwaiter().GetResult();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc />
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyCompanyRules();
        await CheckChangedRowsBelongToTheCompany(useAsync: true, cancellationToken).ConfigureAwait(false);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken).ConfigureAwait(false);
    }

    // New products get the current company; the company of an existing product is never changed.
    private void ApplyCompanyRules()
    {
        foreach (var entry in ChangeTracker.Entries<ChemicalProduct>())
        {
            var company = entry.Property<Guid>(CompanyIdProperty);
            if (entry.State == EntityState.Added && LimitedToOneCompany)
            {
                if (CurrentCompanyId == Guid.Empty)
                {
                    throw new InvalidOperationException("A product can only be added by a signed-in user of a company.");
                }

                company.CurrentValue = CurrentCompanyId;
            }
            else if (entry.State == EntityState.Modified)
            {
                // A product attached with Update() does not know its company: never write it.
                company.IsModified = false;
            }
        }
    }

    // Defence in depth: the use cases load a product or data sheet (filtered) before changing it,
    // but if another company's product or data sheet were changed directly, or a data sheet added
    // to another company's product, stop here as if it did not exist.
    private async Task CheckChangedRowsBelongToTheCompany(bool useAsync, CancellationToken cancellationToken)
    {
        if (!LimitedToOneCompany)
        {
            return;
        }

        // Changed or deleted products, and the products that new data sheets are added to.
        var productIds = ChangedIds<ChemicalProduct>(product => product.Id)
            .Concat(ChangeTracker.Entries<SafetyDataSheet>()
                .Where(entry => entry.State == EntityState.Added)
                .Select(entry => entry.Entity.ProductId))
            .Distinct()
            .ToList();
        var sheetIds = ChangedIds<SafetyDataSheet>(sheet => sheet.Id);
        if (productIds.Count == 0 && sheetIds.Count == 0)
        {
            return;
        }

        var visibleProducts = productIds.Count == 0 ? 0 : useAsync
            ? await Products.CountAsync(product => productIds.Contains(product.Id), cancellationToken).ConfigureAwait(false)
            : Products.Count(product => productIds.Contains(product.Id));
        var visibleSheets = sheetIds.Count == 0 ? 0 : useAsync
            ? await SafetyDataSheets.CountAsync(sheet => sheetIds.Contains(sheet.Id), cancellationToken).ConfigureAwait(false)
            : SafetyDataSheets.Count(sheet => sheetIds.Contains(sheet.Id));

        if (visibleProducts != productIds.Count || visibleSheets != sheetIds.Count)
        {
            // The repositories treat this as "not found".
            throw new DbUpdateConcurrencyException("The row does not exist, or belongs to another company.");
        }
    }

    private List<Guid> ChangedIds<TEntity>(Func<TEntity, Guid> id)
        where TEntity : class =>
        ChangeTracker.Entries<TEntity>()
            .Where(entry => entry.State is EntityState.Modified or EntityState.Deleted)
            .Select(entry => id(entry.Entity))
            .Distinct()
            .ToList();
}

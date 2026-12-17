using Microsoft.EntityFrameworkCore;

using SDBkoll.Application.Companies;
using SDBkoll.Domain.Companies;
using SDBkoll.Infrastructure.Persistence;

using Testcontainers.PostgreSql;

namespace SDBkoll.Infrastructure.Tests.Repositories;

/// <summary>
/// Starts one temporary PostgreSQL container (same version as docker-compose.yml) for all
/// repository tests, and creates the tables with the real migrations.
/// Requires Docker: Docker Desktop locally, built in on GitHub Actions.
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    /// <summary>The connection string of the test database (with a random password from Testcontainers).</summary>
    public string ConnectionString => _container.GetConnectionString();

    /// <summary>Creates a new context connected to the test database.</summary>
    public SDBkollDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SDBkollDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options);

    /// <summary>
    /// Creates a context limited to one company, as in the app after sign-in (decision 0009).
    /// </summary>
    public SDBkollDbContext CreateContext(Guid companyId) =>
        new(new DbContextOptionsBuilder<SDBkollDbContext>()
                .UseNpgsql(_container.GetConnectionString())
                .Options,
            new TestCurrentCompany(companyId));

    /// <summary>The company created by <see cref="ResetAsync"/>; the repositories of most tests work in it.</summary>
    public Guid DefaultCompanyId { get; private set; }

    /// <summary>A context factory limited to one company.</summary>
    public IDbContextFactory<SDBkollDbContext> ContextFactoryFor(Guid companyId) => new TestContextFactory(this, companyId);

    /// <summary>Adds a company directly in the database (for tests with several companies).</summary>
    public async Task<Guid> AddCompanyAsync(string name)
    {
        await using var context = CreateContext();
        var company = Company.Create(name);
        context.Companies.Add(company);
        await context.SaveChangesAsync();
        return company.Id;
    }

    /// <summary>A factory for the repositories, connected to the test database.</summary>
    // The company is read when a context is created, because test classes create their repositories
    // before ResetAsync has made the company.
    public IDbContextFactory<SDBkollDbContext> ContextFactory => new TestContextFactory(this, companyId: null);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // Apply the real migrations: this also tests that they run on PostgreSQL.
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();

    /// <summary>Removes all rows, so every test starts with an empty database.</summary>
    public async Task ResetAsync(bool addDefaultCompany = true)
    {
        await using (var context = CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("TRUNCATE products, safety_data_sheets, safety_data_sheet_files, invitations, companies, \"AspNetUsers\" CASCADE");
        }

        DefaultCompanyId = addDefaultCompany ? await AddCompanyAsync("Test company") : Guid.Empty;
    }

    // companyId null = the fixture's DefaultCompanyId at the moment the context is created.
    private sealed class TestContextFactory(PostgreSqlFixture fixture, Guid? companyId) : IDbContextFactory<SDBkollDbContext>
    {
        public SDBkollDbContext CreateDbContext() => fixture.CreateContext(companyId ?? fixture.DefaultCompanyId);
    }

    private sealed class TestCurrentCompany(Guid companyId) : ICurrentCompany
    {
        public Guid? Id => companyId;
    }
}

/// <summary>Lets all repository test classes share one PostgreSQL container.</summary>
[CollectionDefinition(Name)]
public sealed class PostgreSqlTestGroup : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSQL";
}

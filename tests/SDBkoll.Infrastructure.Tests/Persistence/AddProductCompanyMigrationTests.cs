using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using SDBkoll.Infrastructure.Persistence;
using SDBkoll.Infrastructure.Tests.Repositories;

namespace SDBkoll.Infrastructure.Tests.Persistence;

/// <summary>
/// The AddProductCompany migration has a hand-written step that moves the products from before
/// companies into a company. These tests run it on fresh databases with different starting points.
/// </summary>
[Collection(PostgreSqlTestGroup.Name)]
public sealed class AddProductCompanyMigrationTests(PostgreSqlFixture database)
{
    private const string BeforeProductCompany = "20261212184646_AddCompanies";

    [Fact]
    public async Task Products_MoveIntoMyCompany_WhenItExists()
    {
        await using var context = await MigrateToBeforeAsync();
        var first = await InsertCompanyAsync(context, Guid.CreateVersion7(), "Ammar AB");
        var myCompany = await InsertCompanyAsync(context, Guid.CreateVersion7(), "My company");
        await InsertProductAsync(context, "Aceton");

        await context.GetService<IMigrator>().MigrateAsync();

        Assert.Equal(myCompany, await CompanyOfProductAsync(context, "Aceton"));
        Assert.NotEqual(first, myCompany);
    }

    [Fact]
    public async Task Products_MoveIntoTheCompanyRegisteredFirst_WithoutMyCompany()
    {
        await using var context = await MigrateToBeforeAsync();
        var first = await InsertCompanyAsync(context, Guid.CreateVersion7(), "Ammar AB");
        await Task.Delay(5); // a later version 7 id
        await InsertCompanyAsync(context, Guid.CreateVersion7(), "Test AB");
        await InsertProductAsync(context, "Aceton");
        await InsertProductAsync(context, "Bensin");

        await context.GetService<IMigrator>().MigrateAsync();

        Assert.Equal(first, await CompanyOfProductAsync(context, "Aceton"));
        Assert.Equal(first, await CompanyOfProductAsync(context, "Bensin"));
    }

    [Fact]
    public async Task Products_GetANewMyCompany_WhenThereIsNoCompany()
    {
        await using var context = await MigrateToBeforeAsync();
        await InsertProductAsync(context, "Aceton");

        await context.GetService<IMigrator>().MigrateAsync();

        var company = Assert.Single(await context.Companies.ToListAsync());
        Assert.Equal("My company", company.Name);
        Assert.Equal(company.Id, await CompanyOfProductAsync(context, "Aceton"));
    }

    [Fact]
    public async Task NoProducts_NoNewCompany()
    {
        await using var context = await MigrateToBeforeAsync();

        await context.GetService<IMigrator>().MigrateAsync();

        Assert.Empty(await context.Companies.ToListAsync());
    }

    // A new, empty database migrated up to just before AddProductCompany.
    private async Task<SDBkollDbContext> MigrateToBeforeAsync()
    {
        var name = "sdbkoll_migration_" + Guid.NewGuid().ToString("N")[..8];
        await using (var admin = database.CreateContext())
        {
#pragma warning disable EF1002 // The name is generated above, not user input.
            await admin.Database.ExecuteSqlRawAsync($"CREATE DATABASE {name}");
#pragma warning restore EF1002
        }

        var connectionString = new NpgsqlConnectionStringBuilder(database.ConnectionString) { Database = name }.ConnectionString;
        var context = new SDBkollDbContext(new DbContextOptionsBuilder<SDBkollDbContext>().UseNpgsql(connectionString).Options);
        await context.GetService<IMigrator>().MigrateAsync(BeforeProductCompany);
        return context;
    }

    private static async Task<Guid> InsertCompanyAsync(SDBkollDbContext context, Guid id, string name)
    {
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO companies (id, name, organization_number, review_policy_years) VALUES ({id}, {name}, NULL, 3)");
        return id;
    }

    // Only the columns that existed before AddProductCompany (no company_id yet).
    private static Task<int> InsertProductAsync(SDBkollDbContext context, string name) =>
        context.Database.ExecuteSqlAsync($"""
            INSERT INTO products (id, name, supplier, hazard_statements, pictograms, added_at, last_changed_at, location)
            VALUES ({Guid.CreateVersion7()}, {name}, {"Kemetyl AB"}, ARRAY[]::text[], ARRAY[]::text[], now(), now(), NULL)
            """);

    private static Task<Guid> CompanyOfProductAsync(SDBkollDbContext context, string name) =>
        context.Database
            .SqlQuery<Guid>($"SELECT company_id AS \"Value\" FROM products WHERE name = {name}")
            .SingleAsync();
}

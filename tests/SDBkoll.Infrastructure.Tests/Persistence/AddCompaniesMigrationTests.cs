using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using SDBkoll.Infrastructure.Persistence;
using SDBkoll.Infrastructure.Tests.Repositories;

namespace SDBkoll.Infrastructure.Tests.Persistence;

/// <summary>
/// The AddCompanies migration has a hand-written step for users who registered before companies
/// existed. This test runs the migrations on a fresh database, with such a user in between.
/// </summary>
[Collection(PostgreSqlTestGroup.Name)]
public sealed class AddCompaniesMigrationTests(PostgreSqlFixture database)
{
    private const string BeforeCompanies = "20261210112541_AddUserAccounts";

    [Fact]
    public async Task ExistingUsers_AreMovedIntoOneCompanyCalledMyCompany()
    {
        await using var context = await CreateEmptyDatabaseAsync();
        var migrator = context.GetService<IMigrator>();

        // The database as it was in v0.7.0 step 1c: accounts, but no companies.
        await migrator.MigrateAsync(BeforeCompanies);
        await InsertUserAsync(context, "first@example.se");
        await InsertUserAsync(context, "second@example.se");

        await migrator.MigrateAsync();

        var company = Assert.Single(await context.Companies.ToListAsync());
        Assert.Equal("My company", company.Name);
        Assert.Null(company.OrganizationNumber);
        Assert.Equal(3, company.ReviewPolicy.MaxAgeInYears);
        Assert.All(await context.Users.ToListAsync(), user => Assert.Equal(company.Id, user.CompanyId));
    }

    [Fact]
    public async Task DatabaseWithoutUsers_GetsNoCompany()
    {
        await using var context = await CreateEmptyDatabaseAsync();

        await context.GetService<IMigrator>().MigrateAsync();

        Assert.Empty(await context.Companies.ToListAsync());
    }

    // A new, empty database on the test server, so these migrations start from nothing.
    private async Task<SDBkollDbContext> CreateEmptyDatabaseAsync()
    {
        var name = "sdbkoll_migration_" + Guid.NewGuid().ToString("N")[..8];
        await using (var admin = database.CreateContext())
        {
#pragma warning disable EF1002 // The name is generated above, not user input.
            await admin.Database.ExecuteSqlRawAsync($"CREATE DATABASE {name}");
#pragma warning restore EF1002
        }

        var connectionString = new NpgsqlConnectionStringBuilder(database.ConnectionString) { Database = name }.ConnectionString;
        return new SDBkollDbContext(new DbContextOptionsBuilder<SDBkollDbContext>().UseNpgsql(connectionString).Options);
    }

    // Only the columns that existed before AddCompanies (no CompanyId yet).
    private static Task<int> InsertUserAsync(SDBkollDbContext context, string email) =>
        context.Database.ExecuteSqlAsync($"""
            INSERT INTO "AspNetUsers" ("Id", "UserName", "NormalizedUserName", "Email", "NormalizedEmail",
                "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            VALUES ({Guid.NewGuid()}, {email}, {email.ToUpperInvariant()}, {email}, {email.ToUpperInvariant()},
                false, false, false, true, 0)
            """);
}

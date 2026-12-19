using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using SDBkoll.Infrastructure.Persistence;

using Testcontainers.PostgreSql;

namespace SDBkoll.Web.Tests;

/// <summary>
/// Runs the real SDBkoll web app in memory, with a temporary PostgreSQL database in Docker
/// (the same version as docker-compose.yml). Shared by all page tests; each test registers its
/// own company, so the tests do not see each other's data.
/// </summary>
public sealed class WebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17").Build();

    /// <summary>Starts the database and creates the tables with the real migrations.</summary>
    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        await using var context = new SDBkollDbContext(new DbContextOptionsBuilder<SDBkollDbContext>()
            .UseNpgsql(_database.GetConnectionString())
            .Options);
        await context.Database.MigrateAsync();
    }

    /// <summary>A client like a browser: it keeps cookies, but does not follow redirects by itself.</summary>
    public HttpClient CreateBrowser() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not "Development": no User Secrets and no developer error page, like a real server.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:SDBkoll", _database.GetConnectionString());
    }
}

/// <summary>Lets all page test classes share one web app and one database.</summary>
[CollectionDefinition(Name)]
public sealed class WebAppTestGroup : ICollectionFixture<WebAppFactory>
{
    public const string Name = "Web app";
}

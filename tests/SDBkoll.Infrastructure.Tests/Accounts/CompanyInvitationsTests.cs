using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SDBkoll.Infrastructure.Accounts;
using SDBkoll.Infrastructure.Persistence;
using SDBkoll.Infrastructure.Tests.Repositories;

namespace SDBkoll.Infrastructure.Tests.Accounts;

/// <summary>
/// Invitation links with the real Identity user manager in a real PostgreSQL database.
/// </summary>
[Collection(PostgreSqlTestGroup.Name)]
public sealed class CompanyInvitationsTests(PostgreSqlFixture database) : IAsyncLifetime
{
    private const string GoodPassword = "Kemikalier2026";

    private readonly MovableClock _clock = new(new DateTimeOffset(2026, 12, 17, 18, 0, 0, TimeSpan.Zero));
    private ServiceProvider? _services;
    private Guid _company;

    public async Task InitializeAsync()
    {
        await database.ResetAsync(addDefaultCompany: false);
        _company = await database.AddCompanyAsync("Bilverkstad i Jönköping AB");

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddDbContext<SDBkollDbContext>(options => options.UseNpgsql(database.ConnectionString));
        services.AddIdentityCore<AppUser>(options =>
            {
                options.Password.RequiredLength = 10;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<SDBkollDbContext>();
        services.AddScoped<CompanyInvitations>();
        _services = services.BuildServiceProvider();
    }

    public async Task DisposeAsync()
    {
        if (_services is not null)
        {
            await _services.DisposeAsync();
        }
    }

    // A new scope per call, like one web request.
    private async Task<T> UseAsync<T>(Func<CompanyInvitations, Task<T>> action)
    {
        await using var scope = _services!.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<CompanyInvitations>());
    }

    private Task<CreatedInvitation> CreateAsync() => UseAsync(i => i.CreateAsync(_company, "owner@example.se"));

    private Task<RegistrationResult> AcceptAsync(string token, string email = "colleague@example.se", string password = GoodPassword) =>
        UseAsync(i => i.AcceptAsync(token, email, password));

    [Fact]
    public async Task Create_GivesALongRandomCode_ValidForSevenDays()
    {
        var first = await CreateAsync();
        var second = await CreateAsync();

        Assert.True(first.Token.Length >= 40);
        Assert.NotEqual(first.Token, second.Token);
        Assert.Equal(_clock.GetUtcNow() + TimeSpan.FromDays(7), first.ExpiresAt);
    }

    [Fact]
    public async Task OnlyTheFingerprintIsStored_NotTheCode()
    {
        var created = await CreateAsync();

        await using var context = database.CreateContext();
        var stored = Assert.Single(await context.Invitations.ToListAsync());
        Assert.NotEqual(created.Token, stored.TokenHash);
        Assert.Equal(64, stored.TokenHash.Length);
    }

    [Fact]
    public async Task Find_ShowsTheCompanyAndWhoInvited()
    {
        var created = await CreateAsync();

        var info = await UseAsync(i => i.FindAsync(created.Token));

        Assert.Equal(new InvitationInfo("Bilverkstad i Jönköping AB", "owner@example.se", created.ExpiresAt), info);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-real-code")]
    public async Task Find_UnknownCode_IsNull(string? token)
    {
        await CreateAsync();

        Assert.Null(await UseAsync(i => i.FindAsync(token)));
    }

    [Fact]
    public async Task Accept_CreatesTheColleagueInTheCompany_AndTheLinkStopsWorking()
    {
        var created = await CreateAsync();

        var result = await AcceptAsync(created.Token);

        Assert.True(result.Succeeded);
        Assert.Equal(_company, result.User!.CompanyId);
        Assert.Null(await UseAsync(i => i.FindAsync(created.Token)));

        await using var context = database.CreateContext();
        var invitation = Assert.Single(await context.Invitations.ToListAsync());
        Assert.Equal(_clock.GetUtcNow(), invitation.AcceptedAt);
        Assert.Equal(result.User.Id, invitation.AcceptedUserId);
    }

    [Fact]
    public async Task Accept_Twice_TheSecondTimeIsRefused()
    {
        var created = await CreateAsync();
        await AcceptAsync(created.Token);

        var second = await AcceptAsync(created.Token, email: "someone.else@example.se");

        Assert.Equal(CompanyInvitations.InvalidLinkMessage, Assert.Single(second.Errors));
        await using var context = database.CreateContext();
        Assert.Single(await context.Users.ToListAsync());
    }

    [Fact]
    public async Task Accept_AfterSevenDays_IsRefused()
    {
        var created = await CreateAsync();
        _clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));

        var result = await AcceptAsync(created.Token);

        Assert.Equal(CompanyInvitations.InvalidLinkMessage, Assert.Single(result.Errors));
        Assert.Null(await UseAsync(i => i.FindAsync(created.Token)));
    }

    [Fact]
    public async Task Accept_WeakPassword_IsRefused_ButTheLinkStillWorks()
    {
        var created = await CreateAsync();

        var weak = await AcceptAsync(created.Token, password: "short");
        Assert.False(weak.Succeeded);
        Assert.NotEqual(CompanyInvitations.InvalidLinkMessage, weak.Errors[0]);

        Assert.True((await AcceptAsync(created.Token)).Succeeded);
    }

    [Fact]
    public async Task Accept_EmailAlreadyUsed_IsRefused_ButTheLinkStillWorks()
    {
        var first = await CreateAsync();
        await AcceptAsync(first.Token, email: "taken@example.se");
        var second = await CreateAsync();

        Assert.False((await AcceptAsync(second.Token, email: "TAKEN@example.se")).Succeeded);
        Assert.NotNull(await UseAsync(i => i.FindAsync(second.Token)));
    }

    [Fact]
    public async Task ListOpen_ShowsOnlyUnusedAndUnexpiredInvitationsOfTheCompany()
    {
        var used = await CreateAsync();
        await AcceptAsync(used.Token);
        await CreateAsync();
        var otherCompany = await database.AddCompanyAsync("Annan Verkstad AB");
        await UseAsync(i => i.CreateAsync(otherCompany, "other@example.se"));

        var open = await UseAsync(i => i.ListOpenAsync(_company));

        Assert.Equal("owner@example.se", Assert.Single(open).CreatedByEmail);

        _clock.Advance(TimeSpan.FromDays(8));
        Assert.Empty(await UseAsync(i => i.ListOpenAsync(_company)));
    }

    [Fact]
    public async Task Cancel_StopsTheLink_OnlyForTheOwnCompany()
    {
        var created = await CreateAsync();
        var id = Assert.Single(await UseAsync(i => i.ListOpenAsync(_company))).Id;
        var otherCompany = await database.AddCompanyAsync("Annan Verkstad AB");

        Assert.False(await UseAsync(i => i.CancelAsync(otherCompany, id)));
        Assert.NotNull(await UseAsync(i => i.FindAsync(created.Token)));

        Assert.True(await UseAsync(i => i.CancelAsync(_company, id)));
        Assert.Null(await UseAsync(i => i.FindAsync(created.Token)));
    }

    // A clock the test can move forward.
    private sealed class MovableClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}

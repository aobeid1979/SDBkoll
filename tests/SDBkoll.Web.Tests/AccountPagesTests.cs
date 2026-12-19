using System.Net;

using Microsoft.Extensions.DependencyInjection;

using SDBkoll.Infrastructure.Accounts;

namespace SDBkoll.Web.Tests;

/// <summary>
/// The account pages as a browser sees them: sign-in required, registering, company settings and
/// joining with an invitation link (decision 0009).
/// </summary>
[Collection(WebAppTestGroup.Name)]
public sealed class AccountPagesTests(WebAppFactory app)
{
    private const string GoodPassword = "Kemikalier2026";

    [Theory]
    [InlineData("/")]
    [InlineData("/products")]
    [InlineData("/users")]
    [InlineData("/settings")]
    public async Task Pages_NotSignedIn_GoToTheSignInPage(string path)
    {
        using var browser = app.CreateBrowser();

        using var response = await browser.GetAsync(new Uri(path, UriKind.Relative));

        Assert.StartsWith("/account/login", response.RedirectPath(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/account/login")]
    [InlineData("/account/register")]
    public async Task AccountPages_AreOpen(string path)
    {
        using var browser = app.CreateBrowser();

        Assert.Contains("<form", await browser.GetPageAsync(path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Register_SignsIn_AndTheTopBarShowsTheCompany()
    {
        using var browser = app.CreateBrowser();

        await RegisterAsync(browser, "Bilverkstad i Jönköping AB", NewEmail());

        Assert.Contains("Bilverkstad i Jönköping AB", await browser.GetPageAsync("/"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SettingsPage_ShowsTheCompanysSettings()
    {
        // The page failed to open before #60 ("EditForm requires either a Model parameter…").
        using var browser = app.CreateBrowser();
        await RegisterAsync(browser, "Lackeriet i Huskvarna AB", NewEmail());

        var page = await browser.GetPageAsync("/settings");

        Assert.Contains("Company settings", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Lackeriet i Huskvarna AB\"", page, StringComparison.Ordinal);
        Assert.Contains("value=\"3\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SettingsPage_Save_StoresTheValues_AndRenewsTheCompanyName()
    {
        using var browser = app.CreateBrowser();
        await RegisterAsync(browser, "Gamla namnet AB", NewEmail());

        using var response = await browser.SubmitFormAsync("/settings", "company-settings", new Dictionary<string, string>
        {
            ["Input.Name"] = "Nya namnet AB",
            ["Input.OrganizationNumber"] = "556036-0793",
            ["Input.ReviewYears"] = "5",
        });

        Assert.Equal("/settings?saved=true", response.RedirectPath());
        var page = await browser.GetPageAsync("/settings?saved=true");
        Assert.Contains("The settings are saved.", page, StringComparison.Ordinal);
        // The old name is gone everywhere, also from the top bar (the sign-in cookie was renewed).
        Assert.DoesNotContain("Gamla namnet AB", page, StringComparison.Ordinal);
        Assert.Contains("value=\"Nya namnet AB\"", page, StringComparison.Ordinal);
        Assert.Contains("value=\"556036-0793\"", page, StringComparison.Ordinal);
        Assert.Contains("value=\"5\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SettingsPage_WrongValues_ShowsTheMistakes()
    {
        using var browser = app.CreateBrowser();
        await RegisterAsync(browser, "Plåtslageriet AB", NewEmail());

        using var response = await browser.SubmitFormAsync("/settings", "company-settings", new Dictionary<string, string>
        {
            ["Input.Name"] = "Plåtslageriet AB",
            ["Input.OrganizationNumber"] = "123",
            ["Input.ReviewYears"] = "3",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The organisation number is not valid", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()), StringComparison.Ordinal);
    }

    [Fact]
    public async Task JoinPage_UnknownLink_SaysItIsNotValid()
    {
        using var browser = app.CreateBrowser();

        var page = await browser.GetPageAsync("/account/join?token=not-a-real-code");

        Assert.Contains(CompanyInvitations.InvalidLinkMessage, page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task JoinPage_ValidLink_TheColleagueJoinsTheCompany()
    {
        using var owner = app.CreateBrowser();
        var ownerEmail = NewEmail();
        await RegisterAsync(owner, "Cykelverkstaden AB", ownerEmail);
        var token = await CreateInvitationAsync(ownerEmail);
        var joinPath = "/account/join?token=" + Uri.EscapeDataString(token);

        using var colleague = app.CreateBrowser();
        Assert.Contains("Join Cykelverkstaden AB", await colleague.GetPageAsync(joinPath), StringComparison.Ordinal);
        var colleagueEmail = NewEmail();
        using var response = await colleague.SubmitFormAsync(joinPath, "join", new Dictionary<string, string>
        {
            ["Input.Token"] = token,
            ["Input.Email"] = colleagueEmail,
            ["Input.Password"] = GoodPassword,
            ["Input.ConfirmPassword"] = GoodPassword,
        });

        Assert.Equal("/", response.RedirectPath());
        var users = await colleague.GetPageAsync("/users");
        Assert.Contains("Cykelverkstaden AB", users, StringComparison.Ordinal);
        Assert.Contains(ownerEmail, users, StringComparison.Ordinal);
        Assert.Contains(colleagueEmail, users, StringComparison.Ordinal);

        // The link works only once.
        using var again = app.CreateBrowser();
        Assert.Contains(CompanyInvitations.InvalidLinkMessage, await again.GetPageAsync(joinPath), StringComparison.Ordinal);
    }

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.se";

    private static async Task RegisterAsync(HttpClient browser, string companyName, string email)
    {
        using var response = await browser.SubmitFormAsync("/account/register", "register", new Dictionary<string, string>
        {
            ["Input.CompanyName"] = companyName,
            ["Input.OrganizationNumber"] = string.Empty,
            ["Input.Email"] = email,
            ["Input.Password"] = GoodPassword,
            ["Input.ConfirmPassword"] = GoodPassword,
        });

        // After registering, the app opens the product list.
        Assert.Equal("/products", response.RedirectPath());
    }

    // What the "Create invitation link" button does (the Users page is interactive, so it is called directly).
    private async Task<string> CreateInvitationAsync(string ownerEmail)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<AppUser>>().FindByEmailAsync(ownerEmail);
        var invitations = scope.ServiceProvider.GetRequiredService<CompanyInvitations>();
        return (await invitations.CreateAsync(user!.CompanyId, ownerEmail)).Token;
    }
}

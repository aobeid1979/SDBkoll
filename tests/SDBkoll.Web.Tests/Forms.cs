using System.Net;
using System.Text.RegularExpressions;

namespace SDBkoll.Web.Tests;

/// <summary>
/// Sends Blazor forms like a browser: open the page, take its antiforgery token, post the fields.
/// </summary>
internal static partial class Forms
{
    /// <summary>A password that meets the app's rules.</summary>
    public const string GoodPassword = "Kemikalier2026";

    /// <summary>A new, unique email, so every test has its own user and company.</summary>
    public static string NewEmail() => $"user-{Guid.NewGuid():N}@example.se";

    /// <summary>Registers a new company and its first user; afterwards the browser is signed in.</summary>
    public static async Task RegisterAsync(this HttpClient browser, string companyName, string? email = null)
    {
        using var response = await browser.SubmitFormAsync("/account/register", "register", new Dictionary<string, string>
        {
            ["Input.CompanyName"] = companyName,
            ["Input.OrganizationNumber"] = string.Empty,
            ["Input.Email"] = email ?? NewEmail(),
            ["Input.Password"] = GoodPassword,
            ["Input.ConfirmPassword"] = GoodPassword,
        });

        // After registering, the app opens the product list.
        Assert.Equal("/products", response.RedirectPath());
    }

    /// <summary>Opens a page and returns its HTML, with HTML entities decoded (so "ö" can be compared).</summary>
    public static async Task<string> GetPageAsync(this HttpClient browser, string path)
    {
        using var response = await browser.GetAsync(new Uri(path, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Opens the page at <paramref name="path"/>, fills in the Blazor form <paramref name="formName"/>
    /// and sends it to the same address.
    /// </summary>
    /// <returns>The response; a redirect when the page navigates after saving.</returns>
    public static async Task<HttpResponseMessage> SubmitFormAsync(
        this HttpClient browser, string path, string formName, IReadOnlyDictionary<string, string> fields)
    {
        var page = await browser.GetPageAsync(path);
        var token = AntiforgeryToken().Match(page);
        Assert.True(token.Success, $"No antiforgery token on {path}.");

        var values = new Dictionary<string, string>(fields)
        {
            ["_handler"] = formName,
            ["__RequestVerificationToken"] = token.Groups["value"].Value,
        };
        using var content = new FormUrlEncodedContent(values);
        return await browser.PostAsync(new Uri(path, UriKind.Relative), content);
    }

    /// <summary>The path a redirect points to, for example "/settings?saved=true".</summary>
    public static string RedirectPath(this HttpResponseMessage response)
    {
        Assert.True(
            response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found or HttpStatusCode.SeeOther,
            $"Expected a redirect but got {(int)response.StatusCode}.");
        var location = response.Headers.Location!;
        return location.IsAbsoluteUri ? location.PathAndQuery : "/" + location.OriginalString.TrimStart('/');
    }

    [GeneratedRegex("""<input[^>]*name="__RequestVerificationToken"[^>]*value="(?<value>[^"]*)""")]
    private static partial Regex AntiforgeryToken();
}

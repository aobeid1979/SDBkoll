using SDBkoll.Application.Products;

namespace SDBkoll.Web.Tests;

/// <summary>The home page (overview) and the product list's filter link, as a browser sees them.</summary>
[Collection(WebAppTestGroup.Name)]
public sealed class OverviewPageTests(WebAppFactory app)
{
    [Fact]
    public async Task NewCompany_SeesTheWelcome_AndAnAddLink()
    {
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("Tom verkstad AB");

        var page = await browser.GetPageAsync("/");

        Assert.Contains("Your chemical inventory is empty", page, StringComparison.Ordinal);
        Assert.Contains("href=\"products/new\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProductList_OpensWithTheFilterFromTheLink()
    {
        using var browser = app.CreateBrowser();
        await browser.RegisterAsync("Filter verkstad AB");

        var page = await browser.GetPageAsync("/products?filter=" + ProductFilter.NeedsAttention);

        Assert.Contains("Chemical products", page, StringComparison.Ordinal);
    }
}

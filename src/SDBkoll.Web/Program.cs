using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Net.Http.Headers;

using SDBkoll.Application.Companies;
using SDBkoll.Application.Documents;
using SDBkoll.Application.Exports;
using SDBkoll.Application.Products;
using SDBkoll.Application.SafetyDataSheets;
using SDBkoll.Infrastructure;
using SDBkoll.Infrastructure.Accounts;
using SDBkoll.Infrastructure.Persistence;
using SDBkoll.Web;
using SDBkoll.Web.Accounts;
using SDBkoll.Web.Components;
using SDBkoll.Web.Exports;

var builder = WebApplication.CreateBuilder(args);

// Blazor with interactive server rendering.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Composition root: this is the only place that connects interfaces to implementations.
// Storage: PostgreSQL, from the connection string "SDBkoll" (in Development: User Secrets).
// The database is required (decision 0009): without it the app stops at startup with a clear message.
// The app was called KemiKoll before; a connection string saved under the old name still works,
// so an existing setup keeps its database after the rename (a warning at startup says how to update it).
var connectionString = builder.Configuration.GetConnectionString("SDBkoll");
var usesOldConnectionStringName = string.IsNullOrWhiteSpace(connectionString)
    && !string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("KemiKoll"));
if (usesOldConnectionStringName)
{
    connectionString = builder.Configuration.GetConnectionString("KemiKoll");
}

builder.Services.AddInfrastructure(connectionString);

// Sign-in (decision 0009): ASP.NET Core Identity with email + password and a cookie.
// The user tables are in the same PostgreSQL database (SDBkollDbContext).
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.AddIdentityCore<AppUser>(options =>
    {
        // Long passwords matter more than special characters.
        options.Password.RequiredLength = 10;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;

        // After 5 wrong passwords, the account is locked for 5 minutes.
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<SDBkollDbContext>()
    .AddClaimsPrincipalFactory<CompanyClaimsPrincipalFactory>()
    .AddSignInManager()
    .AddDefaultTokenProviders();
builder.Services.AddScoped<AccountRegistration>();
// The company's users page (invitation links, list of users) and settings page.
builder.Services.AddScoped<CompanyInvitations>();
builder.Services.AddScoped<CompanyUsers>();
builder.Services.AddScoped<CompanySettings>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    options.AccessDeniedPath = "/account/login";
    options.Cookie.Name = "SDBkoll.SignIn";
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;

    // A cookie from before companies existed has no company: ask the user to sign in again,
    // so the new cookie carries the company. Identity's own check runs after it as before.
    var identityCheck = options.Events.OnValidatePrincipal;
    options.Events.OnValidatePrincipal = async context =>
    {
        if (AccountClaims.CompanyIdOf(context.Principal) is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }

        await identityCheck(context);
    };
});

// The signed-in user's company, for keeping each company's data apart.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentCompany, CurrentCompany>();

// Every page and download needs a signed-in user, unless it says [AllowAnonymous]
// (the sign-in and registration pages, the error pages and the static files).
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// The real system clock. Use cases ask TimeProvider for "today" so tests can use a fixed date.
builder.Services.AddSingleton(TimeProvider.System);

// Use cases: a new instance per request.
builder.Services.AddScoped<AddProduct>();
builder.Services.AddScoped<ListProducts>();
builder.Services.AddScoped<InventoryOverview>();
builder.Services.AddScoped<ListLocations>();
builder.Services.AddScoped<EditProduct>();
builder.Services.AddScoped<AddSafetyDataSheet>();
builder.Services.AddScoped<ManageDataSheets>();
builder.Services.AddScoped<ReadSafetyDataSheet>();
builder.Services.AddScoped<ExportInventory>();

var app = builder.Build();

if (string.IsNullOrWhiteSpace(connectionString))
{
    StartupLog.NoDatabaseConfigured(app.Logger);
    Environment.ExitCode = 1;
    return;
}

StartupLog.Storage(app.Logger, "PostgreSQL");
if (usesOldConnectionStringName)
{
    StartupLog.OldConnectionStringName(app.Logger);
}

// Check the database once at startup. If it cannot be used, stop with one clear message
// instead of failing later with a long technical error on the first page.
var database = await app.Services.CheckDatabaseAsync();
switch (database.State)
{
    case DatabaseState.Unreachable:
        StartupLog.DatabaseUnreachable(app.Logger, database.Server);
        Environment.ExitCode = 1;
        return;
    case DatabaseState.PendingMigrations:
        var missing = string.Join(", ", database.PendingMigrations);
        StartupLog.PendingMigrations(app.Logger, missing);
        Environment.ExitCode = 1;
        return;
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

// CSS, scripts and images are needed by the sign-in page too.
app.MapStaticAssets().AllowAnonymous();

// Sign out. A POST with the antiforgery token from the form in the top bar, so another site
// cannot sign the user out with a link.
app.MapPost("/account/logout", async (SignInManager<AppUser> signInManager) =>
{
    await signInManager.SignOutAsync();
    return Results.LocalRedirect("~/account/login");
}).WithMetadata(new RequireAntiforgeryTokenAttribute());

// Download the inventory as an Excel or PDF file. The export page (/products/export) is a form that
// sends its options here; see ExportQuery for the parameter names.
app.MapGet("/products/export.xlsx", async (ExportInventory export, [AsParameters] ExportQuery query, CancellationToken cancellationToken) =>
{
    var file = await export.ToExcelAsync(query.ToSelection(), query.ToColumns(), cancellationToken);
    return Results.File(file.Content, file.ContentType, file.FileName);
});

app.MapGet("/products/export.pdf", async (ExportInventory export, [AsParameters] ExportQuery query, CancellationToken cancellationToken) =>
{
    var file = await export.ToPdfAsync(query.ToSelection(), query.ToColumns(), cancellationToken);
    return Results.File(file.Content, file.ContentType, file.FileName);
});

// Open a stored data sheet PDF (the file link on the edit page). "inline" shows it in the browser;
// the original file name is used when the user saves it.
app.MapGet("/datasheets/{id:guid}/file", async (Guid id, ManageDataSheets dataSheets, HttpContext http, CancellationToken cancellationToken) =>
{
    var file = await dataSheets.GetFileAsync(id, cancellationToken);
    if (file is null)
    {
        return Results.NotFound();
    }

    var disposition = new ContentDispositionHeaderValue("inline");
    disposition.SetHttpFileName(file.FileName);
    http.Response.Headers.ContentDisposition = disposition.ToString();
    return Results.File(file.Content, "application/pdf");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

await app.RunAsync();

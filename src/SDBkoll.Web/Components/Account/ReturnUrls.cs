namespace SDBkoll.Web.Components.Account;

/// <summary>
/// Where to go after signing in. Only addresses inside SDBkoll are accepted, so a link like
/// <c>/account/login?returnUrl=https://evil.example</c> cannot send the user to another site.
/// </summary>
internal static class ReturnUrls
{
    /// <summary>The page shown after signing in when there is no (safe) return address.</summary>
    public const string Default = "products";

    /// <summary>Returns <paramref name="returnUrl"/> when it is a local path, otherwise <see cref="Default"/>.</summary>
    public static string Safe(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl)
        && returnUrl.StartsWith('/')
        && !returnUrl.StartsWith("//", StringComparison.Ordinal)
        && !returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            ? returnUrl
            : Default;
}

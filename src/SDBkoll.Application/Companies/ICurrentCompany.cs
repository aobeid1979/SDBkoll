namespace SDBkoll.Application.Companies;

/// <summary>
/// The company of the signed-in user: the company whose data the app shows (decision 0009).
/// </summary>
/// <remarks>
/// Implemented by the web layer from the sign-in cookie. The data layer uses it to keep each
/// company's products apart, so use cases never have to pass the company around themselves.
/// </remarks>
public interface ICurrentCompany
{
    /// <summary>
    /// The id of the signed-in user's company, or <see langword="null"/> when nobody is signed in
    /// (for example on the sign-in page).
    /// </summary>
    Guid? Id { get; }
}

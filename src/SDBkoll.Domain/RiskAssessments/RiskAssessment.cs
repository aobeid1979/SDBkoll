namespace SDBkoll.Domain.RiskAssessments;

/// <summary>What the user fills in for a risk assessment (decision 0010).</summary>
/// <param name="Use">What the product is used for, and how.</param>
/// <param name="Amount">How much is used at a time.</param>
/// <param name="Frequency">How often it is used.</param>
/// <param name="Routes">How the product can get into the body.</param>
/// <param name="Level">The risk level.</param>
/// <param name="Measures">Protective measures from the checklist.</param>
/// <param name="OtherMeasures">Other protective measures, in the user's words; may be empty.</param>
/// <param name="Situations">Situations where measures are needed; may be empty.</param>
/// <param name="Accidents">What to do in an accident, and first aid; may be empty.</param>
/// <param name="FurtherActions">Further actions decided, for example replacing the product; may be empty.</param>
/// <param name="Result">The outcome of the assessment.</param>
/// <param name="NextAssessmentOn">When the next assessment is planned.</param>
public sealed record RiskAssessmentDetails(
    string Use,
    AmountUsed Amount,
    UseFrequency Frequency,
    ExposureRoutes Routes,
    RiskLevel Level,
    ProtectiveMeasures Measures,
    string? OtherMeasures,
    string? Situations,
    string? Accidents,
    string? FurtherActions,
    AssessmentResult Result,
    DateOnly NextAssessmentOn);

/// <summary>
/// The risk assessment of one chemical product: how it is used, how risky that is, and which
/// measures were decided (AFS 2023:10, decision 0010). One current assessment per product,
/// changed in place.
/// </summary>
/// <remarks>
/// SDBkoll suggests the routes, level and measures (<see cref="RiskRules"/>); this entity stores
/// what the user decided. The employer is responsible for the assessment.
/// </remarks>
public sealed class RiskAssessment
{
    /// <summary>The maximum length of <see cref="Use"/>.</summary>
    public const int MaxUseLength = 1000;

    /// <summary>The maximum length of each of the other free-text fields.</summary>
    public const int MaxTextLength = 2000;

    /// <summary>The maximum length of <see cref="AssessedBy"/> (an email address).</summary>
    public const int MaxAssessedByLength = 256;

    private RiskAssessment(Guid id, Guid productId)
    {
        Id = id;
        ProductId = productId;
    }

    /// <summary>The unique identity of the assessment.</summary>
    public Guid Id { get; }

    /// <summary>The id of the assessed product.</summary>
    public Guid ProductId { get; }

    /// <summary>What the product is used for, and how.</summary>
    public string Use { get; private set; } = string.Empty;

    /// <summary>How much is used at a time.</summary>
    public AmountUsed Amount { get; private set; }

    /// <summary>How often it is used.</summary>
    public UseFrequency Frequency { get; private set; }

    /// <summary>How the product can get into the body.</summary>
    public ExposureRoutes Routes { get; private set; }

    /// <summary>The risk level decided by the user.</summary>
    public RiskLevel Level { get; private set; }

    /// <summary>Protective measures from the checklist.</summary>
    public ProtectiveMeasures Measures { get; private set; }

    /// <summary>Other protective measures, or <see langword="null"/>.</summary>
    public string? OtherMeasures { get; private set; }

    /// <summary>Situations where measures are needed, or <see langword="null"/>.</summary>
    public string? Situations { get; private set; }

    /// <summary>What to do in an accident, and first aid, or <see langword="null"/>.</summary>
    public string? Accidents { get; private set; }

    /// <summary>Further actions decided, or <see langword="null"/>.</summary>
    public string? FurtherActions { get; private set; }

    /// <summary>The outcome of the assessment.</summary>
    public AssessmentResult Result { get; private set; }

    /// <summary>When the next assessment is planned.</summary>
    public DateOnly NextAssessmentOn { get; private set; }

    /// <summary>Who made or last changed the assessment (the user's email).</summary>
    public string AssessedBy { get; private set; } = string.Empty;

    /// <summary>When the assessment was made or last changed (UTC).</summary>
    public DateTimeOffset AssessedAt { get; private set; }

    /// <summary>Creates the assessment of a product.</summary>
    /// <param name="productId">The assessed product.</param>
    /// <param name="details">What the user filled in.</param>
    /// <param name="assessedBy">The user's email.</param>
    /// <param name="assessedAt">When it was made.</param>
    /// <param name="today">Today's local date, to check that the next assessment is in the future.</param>
    /// <returns>The new assessment.</returns>
    /// <exception cref="ArgumentException">A value is missing, too long, unknown, or the next date is not in the future.</exception>
    public static RiskAssessment Create(Guid productId, RiskAssessmentDetails details, string assessedBy, DateTimeOffset assessedAt, DateOnly today)
    {
        if (productId == Guid.Empty)
        {
            throw new ArgumentException("A product id is required.", nameof(productId));
        }

        var assessment = new RiskAssessment(Guid.CreateVersion7(), productId);
        assessment.Update(details, assessedBy, assessedAt, today);
        return assessment;
    }

    /// <summary>Changes the assessment; it now counts as made by <paramref name="assessedBy"/> at <paramref name="assessedAt"/>.</summary>
    /// <param name="details">What the user filled in.</param>
    /// <param name="assessedBy">The user's email.</param>
    /// <param name="assessedAt">When it was changed.</param>
    /// <param name="today">Today's local date, to check that the next assessment is in the future.</param>
    /// <exception cref="ArgumentException">A value is missing, too long, unknown, or the next date is not in the future.</exception>
    public void Update(RiskAssessmentDetails details, string assessedBy, DateTimeOffset assessedAt, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentException.ThrowIfNullOrWhiteSpace(details.Use, nameof(details.Use));
        ArgumentException.ThrowIfNullOrWhiteSpace(assessedBy);

        // Check everything first, so a failed update changes nothing.
        var use = Text(details.Use, MaxUseLength, nameof(details.Use))!;
        var otherMeasures = Text(details.OtherMeasures, MaxTextLength, nameof(details.OtherMeasures));
        var situations = Text(details.Situations, MaxTextLength, nameof(details.Situations));
        var accidents = Text(details.Accidents, MaxTextLength, nameof(details.Accidents));
        var furtherActions = Text(details.FurtherActions, MaxTextLength, nameof(details.FurtherActions));
        var by = Text(assessedBy, MaxAssessedByLength, nameof(assessedBy))!;
        Known(details.Amount, nameof(details.Amount));
        Known(details.Frequency, nameof(details.Frequency));
        Known(details.Level, nameof(details.Level));
        Known(details.Result, nameof(details.Result));
        if (((int)details.Routes & ~7) != 0)
        {
            throw Invalid("Unknown exposure route.", nameof(details.Routes));
        }

        if (((int)details.Measures & ~127) != 0)
        {
            throw Invalid("Unknown protective measure.", nameof(details.Measures));
        }

        if (details.NextAssessmentOn <= today)
        {
            throw Invalid("The next assessment must be after today.", nameof(details.NextAssessmentOn));
        }

        Use = use;
        Amount = details.Amount;
        Frequency = details.Frequency;
        Routes = details.Routes;
        Level = details.Level;
        Measures = details.Measures;
        OtherMeasures = otherMeasures;
        Situations = situations;
        Accidents = accidents;
        FurtherActions = furtherActions;
        Result = details.Result;
        NextAssessmentOn = details.NextAssessmentOn;
        AssessedBy = by;
        AssessedAt = assessedAt;
    }

    /// <summary><see langword="true"/> when the planned date of the next assessment has come.</summary>
    /// <param name="today">Today's local date.</param>
    /// <returns>Whether the assessment should be done again.</returns>
    public bool IsDue(DateOnly today) => NextAssessmentOn <= today;

    // Trims the text; blank becomes null. Throws when it is too long.
    private static string? Text(string? value, int maxLength, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"Must be at most {maxLength} characters.", parameterName);
        }

        return trimmed;
    }

    // The field name (for example "NextAssessmentOn") tells the page which value to correct.
    private static ArgumentException Invalid(string message, string parameterName) => new(message, parameterName);

    private static void Known<T>(T value, string parameterName)
        where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentException($"Unknown value {value}.", parameterName);
        }
    }
}

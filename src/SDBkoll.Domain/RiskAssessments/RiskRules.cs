using SDBkoll.Domain.Hazards;

namespace SDBkoll.Domain.RiskAssessments;

/// <summary>What SDBkoll suggests for a product's risk assessment; the user checks and changes it.</summary>
/// <param name="Severity">How severe the hazards are.</param>
/// <param name="Routes">How the product can get into the body.</param>
/// <param name="Level">The suggested risk level.</param>
/// <param name="Measures">The suggested protective measures.</param>
/// <param name="Rules">Special rules to warn about.</param>
public sealed record RiskSuggestion(
    SeverityGroup Severity,
    ExposureRoutes Routes,
    RiskLevel Level,
    ProtectiveMeasures Measures,
    SpecialRules Rules);

/// <summary>
/// The fixed rules that suggest a risk assessment from the H-codes (decision 0010).
/// </summary>
/// <remarks>
/// The rules are deliberately simple and visible, so a user can see why a level was suggested.
/// Only H-codes count: EUH codes are supplementary information. Environmental codes (H4xx)
/// do not affect the risk for the people who use the product.
/// </remarks>
public static class RiskRules
{
    // Severity groups. The most severe code of a product decides its group.
    private static readonly HashSet<int> High = [300, 310, 314, 330, 334, 340, 341, 350, 351, 360, 361, 372];
    private static readonly HashSet<int> Medium = [220, 222, 224, 225, 301, 304, 311, 317, 318, 331, 370, 371, 373];

    private static readonly HashSet<int> Cmr = [340, 341, 350, 351, 360, 361];
    private static readonly HashSet<int> Allergenic = [317, 334];
    private static readonly HashSet<int> EyeDamage = [314, 318, 319];

    /// <summary>Suggests the whole assessment from the H-codes, the amount and how often the product is used.</summary>
    /// <param name="statements">The product's hazard statements.</param>
    /// <param name="amount">How much is used at a time.</param>
    /// <param name="frequency">How often it is used.</param>
    /// <returns>The suggestion.</returns>
    public static RiskSuggestion Suggest(IEnumerable<HazardStatement> statements, AmountUsed amount, UseFrequency frequency)
    {
        var numbers = Numbers(statements);
        var severity = SeverityOf(numbers);
        var routes = RoutesOf(numbers);
        var rules = RulesOf(numbers);
        var level = LevelOf(severity, amount, frequency, rules.HasFlag(SpecialRules.Cmr));
        return new RiskSuggestion(severity, routes, level, MeasuresOf(numbers, routes, level), rules);
    }

    /// <summary>The severity group: the most severe H-code decides.</summary>
    /// <param name="statements">The product's hazard statements.</param>
    /// <returns>The group; <see cref="SeverityGroup.None"/> without health or physical codes.</returns>
    public static SeverityGroup Severity(IEnumerable<HazardStatement> statements) => SeverityOf(Numbers(statements));

    /// <summary>
    /// The risk level: the severity group, one step higher for a large amount or daily use, one step
    /// lower when the amount is small and the use occasional. Never below low; CMR at least medium;
    /// always low without hazard statements.
    /// </summary>
    /// <param name="severity">The severity group.</param>
    /// <param name="amount">How much is used at a time.</param>
    /// <param name="frequency">How often it is used.</param>
    /// <param name="isCmr">Whether the product is carcinogenic, mutagenic or toxic for reproduction.</param>
    /// <returns>The suggested level.</returns>
    public static RiskLevel Level(SeverityGroup severity, AmountUsed amount, UseFrequency frequency, bool isCmr = false) =>
        LevelOf(severity, amount, frequency, isCmr);

    /// <summary>The suggested date of the next assessment: one year after this one.</summary>
    /// <param name="assessedOn">The date of this assessment.</param>
    /// <returns>The suggested date.</returns>
    public static DateOnly SuggestedNextAssessment(DateOnly assessedOn) => assessedOn.AddYears(1);

    private static RiskLevel LevelOf(SeverityGroup severity, AmountUsed amount, UseFrequency frequency, bool isCmr)
    {
        // Without hazard statements there is nothing to raise: low.
        if (severity == SeverityGroup.None)
        {
            return RiskLevel.Low;
        }

        var step = severity switch
        {
            SeverityGroup.High => 2,
            SeverityGroup.Medium => 1,
            _ => 0,
        };

        if (amount == AmountUsed.Large || frequency == UseFrequency.Daily)
        {
            step++;
        }
        else if (amount == AmountUsed.Small && frequency == UseFrequency.Occasionally)
        {
            step--;
        }

        if (isCmr)
        {
            step = Math.Max(step, 1);
        }

        return (RiskLevel)Math.Clamp(step, 0, 2);
    }

    private static SeverityGroup SeverityOf(IReadOnlyCollection<int> numbers)
    {
        if (numbers.Any(High.Contains))
        {
            return SeverityGroup.High;
        }

        if (numbers.Any(Medium.Contains))
        {
            return SeverityGroup.Medium;
        }

        // Every other health or physical code (harmful, irritant, flammable, gas under pressure, …).
        return numbers.Any(number => number < 400) ? SeverityGroup.Low : SeverityGroup.None;
    }

    private static ExposureRoutes RoutesOf(IReadOnlyCollection<int> numbers)
    {
        var routes = ExposureRoutes.None;
        if (numbers.Any(number => number is >= 330 and <= 336))
        {
            routes |= ExposureRoutes.Inhalation;
        }

        if (numbers.Any(number => number is >= 310 and <= 319))
        {
            routes |= ExposureRoutes.SkinOrEyes;
        }

        if (numbers.Any(number => number is >= 300 and <= 304))
        {
            routes |= ExposureRoutes.Swallowing;
        }

        return routes;
    }

    private static SpecialRules RulesOf(IReadOnlyCollection<int> numbers)
    {
        var rules = SpecialRules.None;
        if (numbers.Any(Cmr.Contains))
        {
            rules |= SpecialRules.Cmr;
        }

        if (numbers.Any(Allergenic.Contains))
        {
            rules |= SpecialRules.Allergenic;
        }

        if (numbers.Any(IsFlammableGoods))
        {
            rules |= SpecialRules.Flammable;
        }

        return rules;
    }

    private static ProtectiveMeasures MeasuresOf(IReadOnlyCollection<int> numbers, ExposureRoutes routes, RiskLevel level)
    {
        var measures = ProtectiveMeasures.None;
        if (routes.HasFlag(ExposureRoutes.Inhalation))
        {
            measures |= ProtectiveMeasures.Ventilation;
            if (level == RiskLevel.High)
            {
                measures |= ProtectiveMeasures.RespiratoryProtection;
            }
        }

        if (routes.HasFlag(ExposureRoutes.SkinOrEyes))
        {
            measures |= ProtectiveMeasures.Gloves;
        }

        if (numbers.Any(EyeDamage.Contains))
        {
            measures |= ProtectiveMeasures.EyeProtection;
        }

        if (numbers.Any(number => number is >= 220 and <= 228))
        {
            measures |= ProtectiveMeasures.NoIgnitionSources | ProtectiveMeasures.FireCabinet;
        }

        if (numbers.Any(Cmr.Contains))
        {
            measures |= ProtectiveMeasures.ConsiderSubstitution;
        }

        return measures;
    }

    // Flammable gases, aerosols and liquids (H220–H226): covered by the law on flammable and explosive goods.
    private static bool IsFlammableGoods(int number) => number is >= 220 and <= 226;

    // The three digits of each H-code (H360FD → 360). EUH codes are left out.
    private static List<int> Numbers(IEnumerable<HazardStatement> statements)
    {
        ArgumentNullException.ThrowIfNull(statements);
        return statements
            .Where(statement => statement.Category != HazardCategory.SupplementalEu)
            .Select(statement => int.Parse(statement.Code.AsSpan(1, 3), System.Globalization.CultureInfo.InvariantCulture))
            .Distinct()
            .ToList();
    }
}

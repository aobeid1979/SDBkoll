using SDBkoll.Domain.Hazards;
using SDBkoll.Domain.RiskAssessments;

namespace SDBkoll.Domain.Tests.RiskAssessments;

/// <summary>The suggestion rules of decision 0010.</summary>
public class RiskRulesTests
{
    private static HazardStatement[] Codes(params string[] codes) => [.. codes.Select(HazardStatement.Parse)];

    [Theory]
    [InlineData(SeverityGroup.None)]
    [InlineData(SeverityGroup.None, "EUH066")]
    [InlineData(SeverityGroup.None, "H410")]
    [InlineData(SeverityGroup.Low, "H315", "H319")]
    [InlineData(SeverityGroup.Low, "H226")]
    [InlineData(SeverityGroup.Low, "H290")]
    [InlineData(SeverityGroup.Medium, "H225", "H319")]
    [InlineData(SeverityGroup.Medium, "H222", "H229")]
    [InlineData(SeverityGroup.Medium, "H317")]
    [InlineData(SeverityGroup.High, "H314")]
    [InlineData(SeverityGroup.High, "H350i")]
    [InlineData(SeverityGroup.High, "H361d", "H302")]
    [InlineData(SeverityGroup.High, "H360FD")]
    public void Severity_TheMostSevereCodeDecides(SeverityGroup expected, params string[] codes)
    {
        Assert.Equal(expected, RiskRules.Severity(Codes(codes)));
    }

    [Theory]
    // Low hazards.
    [InlineData(SeverityGroup.Low, AmountUsed.Small, UseFrequency.Occasionally, RiskLevel.Low)]
    [InlineData(SeverityGroup.Low, AmountUsed.Medium, UseFrequency.Weekly, RiskLevel.Low)]
    [InlineData(SeverityGroup.Low, AmountUsed.Large, UseFrequency.Weekly, RiskLevel.Medium)]
    [InlineData(SeverityGroup.Low, AmountUsed.Small, UseFrequency.Daily, RiskLevel.Medium)]
    // Medium hazards.
    [InlineData(SeverityGroup.Medium, AmountUsed.Small, UseFrequency.Occasionally, RiskLevel.Low)]
    [InlineData(SeverityGroup.Medium, AmountUsed.Medium, UseFrequency.Weekly, RiskLevel.Medium)]
    [InlineData(SeverityGroup.Medium, AmountUsed.Large, UseFrequency.Daily, RiskLevel.High)]
    // High hazards: never above high.
    [InlineData(SeverityGroup.High, AmountUsed.Small, UseFrequency.Occasionally, RiskLevel.Medium)]
    [InlineData(SeverityGroup.High, AmountUsed.Medium, UseFrequency.Weekly, RiskLevel.High)]
    [InlineData(SeverityGroup.High, AmountUsed.Large, UseFrequency.Daily, RiskLevel.High)]
    // No hazard statements: always low.
    [InlineData(SeverityGroup.None, AmountUsed.Large, UseFrequency.Daily, RiskLevel.Low)]
    [InlineData(SeverityGroup.None, AmountUsed.Small, UseFrequency.Occasionally, RiskLevel.Low)]
    public void Level_SeverityRaisedOrLoweredByUse(SeverityGroup severity, AmountUsed amount, UseFrequency frequency, RiskLevel expected)
    {
        Assert.Equal(expected, RiskRules.Level(severity, amount, frequency));
    }

    [Fact]
    public void Level_Cmr_IsAtLeastMedium()
    {
        Assert.Equal(RiskLevel.Medium, RiskRules.Level(SeverityGroup.Low, AmountUsed.Small, UseFrequency.Occasionally, isCmr: true));
    }

    [Fact]
    public void Suggest_Cmr_AtLeastMediumEvenForASmallOccasionalUse()
    {
        var suggestion = RiskRules.Suggest(Codes("H351"), AmountUsed.Small, UseFrequency.Occasionally);

        Assert.Equal(RiskLevel.Medium, suggestion.Level);
        Assert.True(suggestion.Rules.HasFlag(SpecialRules.Cmr));
        Assert.True(suggestion.Measures.HasFlag(ProtectiveMeasures.ConsiderSubstitution));
    }

    [Fact]
    public void Suggest_BrakeCleanerSpray()
    {
        // A typical brake cleaner aerosol: extremely flammable, irritant, drowsiness, harmful to water life.
        var suggestion = RiskRules.Suggest(Codes("H222", "H229", "H315", "H336", "H411"), AmountUsed.Large, UseFrequency.Daily);

        Assert.Equal(SeverityGroup.Medium, suggestion.Severity);
        Assert.Equal(RiskLevel.High, suggestion.Level);
        Assert.Equal(ExposureRoutes.Inhalation | ExposureRoutes.SkinOrEyes, suggestion.Routes);
        Assert.Equal(
            ProtectiveMeasures.Ventilation | ProtectiveMeasures.RespiratoryProtection | ProtectiveMeasures.Gloves
                | ProtectiveMeasures.NoIgnitionSources | ProtectiveMeasures.FireCabinet,
            suggestion.Measures);
        Assert.Equal(SpecialRules.Flammable, suggestion.Rules);
    }

    [Fact]
    public void Suggest_CorrosiveCleaner_EyeProtectionAndGloves_NoMask()
    {
        var suggestion = RiskRules.Suggest(Codes("H314", "H290"), AmountUsed.Medium, UseFrequency.Weekly);

        Assert.Equal(RiskLevel.High, suggestion.Level);
        Assert.Equal(ExposureRoutes.SkinOrEyes, suggestion.Routes);
        Assert.Equal(ProtectiveMeasures.Gloves | ProtectiveMeasures.EyeProtection, suggestion.Measures);
        Assert.Equal(SpecialRules.None, suggestion.Rules);
    }

    [Theory]
    [InlineData("H300", ExposureRoutes.Swallowing)]
    [InlineData("H304", ExposureRoutes.Swallowing)]
    [InlineData("H312", ExposureRoutes.SkinOrEyes)]
    [InlineData("H319", ExposureRoutes.SkinOrEyes)]
    [InlineData("H332", ExposureRoutes.Inhalation)]
    [InlineData("H335", ExposureRoutes.Inhalation)]
    [InlineData("H373", ExposureRoutes.None)]
    [InlineData("H225", ExposureRoutes.None)]
    public void Suggest_RoutesFromTheCodes(string code, ExposureRoutes expected)
    {
        Assert.Equal(expected, RiskRules.Suggest(Codes(code), AmountUsed.Medium, UseFrequency.Weekly).Routes);
    }

    [Theory]
    [InlineData("H317", SpecialRules.Allergenic)]
    [InlineData("H334", SpecialRules.Allergenic)]
    [InlineData("H220", SpecialRules.Flammable)]
    [InlineData("H226", SpecialRules.Flammable)]
    [InlineData("H228", SpecialRules.None)]
    [InlineData("H340", SpecialRules.Cmr)]
    [InlineData("H360Fd", SpecialRules.Cmr)]
    [InlineData("H315", SpecialRules.None)]
    public void Suggest_SpecialRules(string code, SpecialRules expected)
    {
        Assert.Equal(expected, RiskRules.Suggest(Codes(code), AmountUsed.Medium, UseFrequency.Weekly).Rules);
    }

    [Fact]
    public void Suggest_InhalationWithoutHighLevel_VentilationButNoMask()
    {
        var suggestion = RiskRules.Suggest(Codes("H332"), AmountUsed.Medium, UseFrequency.Weekly);

        Assert.Equal(ProtectiveMeasures.Ventilation, suggestion.Measures);
    }

    [Fact]
    public void SuggestedNextAssessment_IsOneYearLater()
    {
        Assert.Equal(new DateOnly(2027, 12, 19), RiskRules.SuggestedNextAssessment(new DateOnly(2026, 12, 19)));
    }
}

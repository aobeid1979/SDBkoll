using SDBkoll.Domain.RiskAssessments;

namespace SDBkoll.Domain.Tests.RiskAssessments;

public class RiskAssessmentTests
{
    private static readonly DateOnly Today = new(2026, 12, 19);
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ProductId = Guid.CreateVersion7();

    private static RiskAssessmentDetails Details(
        string use = "Spraying brake parts, about 10 minutes per car",
        DateOnly? next = null,
        string? situations = "  Spraying in the wash bay  ",
        ExposureRoutes routes = ExposureRoutes.Inhalation | ExposureRoutes.SkinOrEyes,
        ProtectiveMeasures measures = ProtectiveMeasures.Ventilation | ProtectiveMeasures.Gloves) =>
        new(
            use,
            AmountUsed.Large,
            UseFrequency.Daily,
            routes,
            RiskLevel.High,
            measures,
            OtherMeasures: " ",
            Situations: situations,
            Accidents: "Rinse eyes with water, see section 4 of the data sheet",
            FurtherActions: null,
            AssessmentResult.FurtherActionNeeded,
            next ?? new DateOnly(2027, 12, 19));

    [Fact]
    public void Create_StoresTheValues_TrimmedAndBlankAsNull()
    {
        var assessment = RiskAssessment.Create(ProductId, Details(), "owner@example.se", Now, Today);

        Assert.NotEqual(Guid.Empty, assessment.Id);
        Assert.Equal(ProductId, assessment.ProductId);
        Assert.Equal("Spraying brake parts, about 10 minutes per car", assessment.Use);
        Assert.Equal("Spraying in the wash bay", assessment.Situations);
        Assert.Null(assessment.OtherMeasures);
        Assert.Null(assessment.FurtherActions);
        Assert.Equal(RiskLevel.High, assessment.Level);
        Assert.Equal(ExposureRoutes.Inhalation | ExposureRoutes.SkinOrEyes, assessment.Routes);
        Assert.Equal(AssessmentResult.FurtherActionNeeded, assessment.Result);
        Assert.Equal("owner@example.se", assessment.AssessedBy);
        Assert.Equal(Now, assessment.AssessedAt);
    }

    [Fact]
    public void Create_EmptyProductId_Throws()
    {
        Assert.Throws<ArgumentException>(() => RiskAssessment.Create(Guid.Empty, Details(), "owner@example.se", Now, Today));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_NoUse_Throws(string use)
    {
        Assert.ThrowsAny<ArgumentException>(() => RiskAssessment.Create(ProductId, Details(use: use), "owner@example.se", Now, Today));
    }

    [Fact]
    public void Create_TooLongText_Throws()
    {
        var tooLong = new string('x', RiskAssessment.MaxTextLength + 1);

        var error = Assert.Throws<ArgumentException>(
            () => RiskAssessment.Create(ProductId, Details(situations: tooLong), "owner@example.se", Now, Today));
        Assert.Equal("Situations", error.ParamName);
    }

    [Theory]
    [InlineData(2026, 12, 19)] // today
    [InlineData(2026, 1, 1)]   // in the past
    public void Create_NextAssessmentNotInTheFuture_Throws(int year, int month, int day)
    {
        var error = Assert.Throws<ArgumentException>(
            () => RiskAssessment.Create(ProductId, Details(next: new DateOnly(year, month, day)), "owner@example.se", Now, Today));
        Assert.Equal("NextAssessmentOn", error.ParamName);
    }

    [Fact]
    public void Create_UnknownFlags_Throw()
    {
        Assert.Throws<ArgumentException>(
            () => RiskAssessment.Create(ProductId, Details(routes: (ExposureRoutes)8), "owner@example.se", Now, Today));
        Assert.Throws<ArgumentException>(
            () => RiskAssessment.Create(ProductId, Details(measures: (ProtectiveMeasures)128), "owner@example.se", Now, Today));
    }

    [Fact]
    public void Update_ChangesTheValues_AndWhoAndWhen()
    {
        var assessment = RiskAssessment.Create(ProductId, Details(), "owner@example.se", Now, Today);
        var later = Now.AddDays(30);

        assessment.Update(Details(use: "Wiping only", situations: null), "colleague@example.se", later, Today.AddDays(30));

        Assert.Equal("Wiping only", assessment.Use);
        Assert.Null(assessment.Situations);
        Assert.Equal("colleague@example.se", assessment.AssessedBy);
        Assert.Equal(later, assessment.AssessedAt);
    }

    [Fact]
    public void Update_Invalid_ChangesNothing()
    {
        var assessment = RiskAssessment.Create(ProductId, Details(), "owner@example.se", Now, Today);

        Assert.Throws<ArgumentException>(
            () => assessment.Update(Details(use: "Changed", next: Today), "colleague@example.se", Now.AddDays(1), Today));

        Assert.Equal("Spraying brake parts, about 10 minutes per car", assessment.Use);
        Assert.Equal("owner@example.se", assessment.AssessedBy);
    }

    [Fact]
    public void IsDue_FromThePlannedDate()
    {
        var assessment = RiskAssessment.Create(ProductId, Details(), "owner@example.se", Now, Today);

        Assert.False(assessment.IsDue(new DateOnly(2027, 12, 18)));
        Assert.True(assessment.IsDue(new DateOnly(2027, 12, 19)));
    }
}

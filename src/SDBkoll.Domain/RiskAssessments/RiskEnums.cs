namespace SDBkoll.Domain.RiskAssessments;

/// <summary>How much of the product is used at a time (decision 0010).</summary>
public enum AmountUsed
{
    /// <summary>Millilitres, a few times.</summary>
    Small,

    /// <summary>Litres.</summary>
    Medium,

    /// <summary>Many litres, or sprayed.</summary>
    Large,
}

/// <summary>How often the product is used (decision 0010).</summary>
public enum UseFrequency
{
    /// <summary>Now and then, less than weekly.</summary>
    Occasionally,

    /// <summary>About every week.</summary>
    Weekly,

    /// <summary>Every working day.</summary>
    Daily,
}

/// <summary>The risk level of using a product, decided by the user (SDBkoll suggests one).</summary>
public enum RiskLevel
{
    /// <summary>Low risk.</summary>
    Low,

    /// <summary>Medium risk.</summary>
    Medium,

    /// <summary>High risk.</summary>
    High,
}

/// <summary>How severe the product's hazards are, from its H-codes (decision 0010).</summary>
public enum SeverityGroup
{
    /// <summary>No health or physical hazard statement.</summary>
    None,

    /// <summary>Harmful, irritant, flammable.</summary>
    Low,

    /// <summary>Toxic, skin allergy, serious eye damage, very flammable.</summary>
    Medium,

    /// <summary>CMR, very toxic, corrosive, respiratory allergy, organ damage.</summary>
    High,
}

/// <summary>How the product can get into the body. Several can apply.</summary>
[Flags]
public enum ExposureRoutes
{
    /// <summary>No route.</summary>
    None = 0,

    /// <summary>Breathing in vapour, spray, dust or fumes.</summary>
    Inhalation = 1,

    /// <summary>Contact with skin or eyes.</summary>
    SkinOrEyes = 2,

    /// <summary>Swallowing.</summary>
    Swallowing = 4,
}

/// <summary>Protective measures from the checklist. Several can apply.</summary>
[Flags]
public enum ProtectiveMeasures
{
    /// <summary>No measure.</summary>
    None = 0,

    /// <summary>Good general ventilation or local exhaust.</summary>
    Ventilation = 1,

    /// <summary>Respiratory protection (mask with the right filter).</summary>
    RespiratoryProtection = 2,

    /// <summary>Protective gloves suited to the product (section 8 of the data sheet).</summary>
    Gloves = 4,

    /// <summary>Eye protection or visor.</summary>
    EyeProtection = 8,

    /// <summary>No sparks, flames or other ignition sources nearby.</summary>
    NoIgnitionSources = 16,

    /// <summary>Stored in a fire cabinet.</summary>
    FireCabinet = 32,

    /// <summary>Consider replacing the product with a less hazardous one (substitution).</summary>
    ConsiderSubstitution = 64,
}

/// <summary>Special rules that apply because of the product's hazards. Shown as warnings.</summary>
[Flags]
public enum SpecialRules
{
    /// <summary>No special rule.</summary>
    None = 0,

    /// <summary>Carcinogenic, mutagenic or toxic for reproduction: AFS 2023:10 chapter 8.</summary>
    Cmr = 1,

    /// <summary>May cause allergy (H317, H334): rules on training and, for some work, medical checks.</summary>
    Allergenic = 2,

    /// <summary>Flammable: the law on flammable and explosive goods (LBE) and MSBFS 2023:2.</summary>
    Flammable = 4,
}

/// <summary>The outcome of the assessment.</summary>
public enum AssessmentResult
{
    /// <summary>The risk is acceptable with the measures listed.</summary>
    Acceptable,

    /// <summary>Further action is needed before the risk is acceptable.</summary>
    FurtherActionNeeded,
}

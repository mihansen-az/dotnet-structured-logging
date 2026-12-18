namespace Strata.Logging.Redaction;

/// <summary>Marks a property as protected health information.</summary>
public sealed class PhiAttribute() : SensitiveAttribute(DataClassification.Phi);

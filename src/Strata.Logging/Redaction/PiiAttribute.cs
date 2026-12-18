namespace Strata.Logging.Redaction;

/// <summary>Marks a property as personally identifiable information.</summary>
public sealed class PiiAttribute() : SensitiveAttribute(DataClassification.Pii);

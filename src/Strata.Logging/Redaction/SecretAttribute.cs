namespace Strata.Logging.Redaction;

/// <summary>Marks a property as a secret, such as a password or token.</summary>
public sealed class SecretAttribute() : SensitiveAttribute(DataClassification.Secret);

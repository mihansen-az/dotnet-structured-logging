namespace Strata.Logging.Redaction;

/// <summary>A log-safe copy of an object or dictionary: member names mapped to redacted values. <see cref="ToString"/> renders it as JSON.</summary>
public sealed class RedactedObject : Dictionary<string, object?>
{
  /// <summary>Renders the object as compact JSON.</summary>
  public override string ToString() => LogJson.Serialize(this);
}

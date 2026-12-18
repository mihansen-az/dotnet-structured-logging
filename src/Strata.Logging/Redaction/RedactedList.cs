namespace Strata.Logging.Redaction;

/// <summary>A log-safe copy of a collection. <see cref="ToString"/> renders it as JSON.</summary>
public sealed class RedactedList : List<object?>
{
  /// <summary>Renders the list as compact JSON.</summary>
  public override string ToString() => LogJson.Serialize(this);
}

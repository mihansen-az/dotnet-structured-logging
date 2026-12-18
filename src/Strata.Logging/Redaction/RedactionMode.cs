namespace Strata.Logging.Redaction;

/// <summary>How a sensitive value is written to the log.</summary>
public enum RedactionMode
{
  /// <summary>Replace the value with a marker such as <c>[REDACTED:PHI]</c>. The default.</summary>
  Mask,

  /// <summary>Keep only the last few characters, for example <c>***6789</c>, so support staff can match a record without seeing the whole value. Values too short to shorten safely are masked instead.</summary>
  Partial,

  /// <summary>Replace the value with a keyed hash (HMAC-SHA256), so the same value can be correlated across log entries without being readable. Masks instead when no <see cref="RedactionOptions.HashKey"/> is set.</summary>
  Hash,

  /// <summary>Leave the member out of the log entirely.</summary>
  Omit
}

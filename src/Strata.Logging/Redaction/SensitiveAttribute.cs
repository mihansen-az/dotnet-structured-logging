namespace Strata.Logging.Redaction;

/// <summary>Marks a property as sensitive, so it's redacted whenever an object containing it is logged. On a positional record, the attribute can go directly on the constructor parameter.</summary>
/// <example><code>public sealed record Patient(int PatientId, [Pii] string Name, [Phi(Mode = RedactionMode.Partial)] string MemberId, [Secret(Mode = RedactionMode.Omit)] string PortalPassword);</code></example>
/// <param name="classification">The kind of sensitive data the member holds.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter, Inherited = true, AllowMultiple = false)]
public class SensitiveAttribute(DataClassification classification) : Attribute
{
  /// <summary>The kind of sensitive data the member holds.</summary>
  public DataClassification Classification { get; } = classification;

  /// <summary>How the value is written to the log. Defaults to <see cref="RedactionMode.Mask"/>.</summary>
  public RedactionMode Mode { get; set; } = RedactionMode.Mask;

  /// <summary>For <see cref="RedactionMode.Partial"/>: how many trailing characters to keep. A value is only shortened when it's more than twice this long; otherwise it's masked. Defaults to 4.</summary>
  public int VisibleCharacters { get; set; } = 4;
}

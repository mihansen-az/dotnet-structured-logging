namespace Strata.Logging.Redaction;

/// <summary>The kind of sensitive data a member holds. It appears in the redaction marker, so a reader of the log can see what kind of value was removed.</summary>
public enum DataClassification
{
  /// <summary>Personally identifiable information, such as a name, address or Social Security number.</summary>
  Pii,

  /// <summary>Protected health information, such as a diagnosis, member ID or claim detail.</summary>
  Phi,

  /// <summary>Credentials and keys, such as passwords, access tokens and connection strings.</summary>
  Secret
}

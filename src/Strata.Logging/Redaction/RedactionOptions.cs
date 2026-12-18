namespace Strata.Logging.Redaction;

/// <summary>Settings for <see cref="SensitiveDataRedactor"/>.</summary>
public sealed class RedactionOptions
{
  /// <summary>The key for <see cref="RedactionMode.Hash"/>. Keep it out of source control. Without a key, hashing would be open to a dictionary attack on short values such as Social Security numbers, so values marked for hashing are masked instead.</summary>
  public byte[]? HashKey { get; set; }

  /// <summary>The marker written in place of a masked value. <c>{0}</c> is replaced with the classification in upper case. Defaults to <c>[REDACTED:{0}]</c>.</summary>
  public string MaskFormat { get; set; } = "[REDACTED:{0}]";

  /// <summary>How many items of a collection to log before writing <c>[Truncated]</c>. Defaults to 100.</summary>
  public int MaxCollectionItems { get; set; } = 100;

  /// <summary>How deep to walk nested objects before writing <c>[MaxDepth]</c>. Defaults to 8.</summary>
  public int MaxDepth { get; set; } = 8;

  /// <summary>Names that are always treated as sensitive, whether they're properties without an attribute, dictionary keys or message-template placeholders such as <c>{Ssn}</c>. Matching ignores case, underscores, hyphens and a leading <c>@</c> or <c>$</c>, so <c>access_token</c> matches <c>AccessToken</c>.</summary>
  public IDictionary<string, DataClassification> SensitiveNames { get; } = new Dictionary<string, DataClassification>(StringComparer.OrdinalIgnoreCase)
  {
    ["AccessToken"] = DataClassification.Secret,
    ["ApiKey"] = DataClassification.Secret,
    ["Authorization"] = DataClassification.Secret,
    ["ClientSecret"] = DataClassification.Secret,
    ["ConnectionString"] = DataClassification.Secret,
    ["Password"] = DataClassification.Secret,
    ["RefreshToken"] = DataClassification.Secret,
    ["Secret"] = DataClassification.Secret,
    ["Token"] = DataClassification.Secret,

    ["DateOfBirth"] = DataClassification.Pii,
    ["Dob"] = DataClassification.Pii,
    ["SocialSecurityNumber"] = DataClassification.Pii,
    ["Ssn"] = DataClassification.Pii
  };
}

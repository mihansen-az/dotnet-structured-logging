using Strata.Logging.Redaction;

namespace Strata.Logging.Tests.Models;

public sealed class Claim
{
  public int ClaimId { get; set; }

  [Phi]
  public string? Diagnosis { get; set; }

  [Pii]
  public Address? HomeAddress { get; set; }

  [Phi(Mode = RedactionMode.Hash)]
  public string? MemberId { get; set; }

  public List<string> Notes { get; set; } = [];

  public string? Ssn { get; set; }
}

using Strata.Logging.Redaction;

namespace Strata.Logging.Tests.Models;

public sealed class Card
{
  [Pii(Mode = RedactionMode.Partial, VisibleCharacters = 2)]
  public string? Number { get; set; }
}

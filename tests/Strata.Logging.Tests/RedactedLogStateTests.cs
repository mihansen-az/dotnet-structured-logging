using System.Collections;

using Strata.Logging.Logging;
using Strata.Logging.Redaction;

namespace Strata.Logging.Tests;

public sealed class RedactedLogStateTests
{
  private readonly SensitiveDataRedactor _redactor = new();

  [Fact]
  public void Create_RedactsValuesAndFormatsTheMessage()
  {
    KeyValuePair<string, object?>[] source = [new("Ssn", "123-45-6789"), new("Count", 3), new(RedactedLogState.OriginalFormatKey, "Member {Ssn} has {Count} claims")];

    var state = RedactedLogState.Create(source, _redactor);

    Assert.Equal(3, state.Count);
    Assert.Equal("[REDACTED:PII]", state[0].Value);
    Assert.Equal("Member {Ssn} has {Count} claims", state[2].Value);
    Assert.Equal("Member [REDACTED:PII] has 3 claims", state.ToString());
    Assert.Same(state.ToString(), RedactedLogState.Format(state, null));
    Assert.Equal(source.Select(x => x.Key), state.Select(x => x.Key));
    Assert.Equal(3, ((IEnumerable)state).Cast<object>().Count());
  }

  [Fact]
  public void ToString_ListsPairs_WhenThereIsNoTemplate()
  {
    KeyValuePair<string, object?>[] source = [new("Plan", "Gold"), new("Password", "hunter2"), new("Note", null), new(RedactedLogState.OriginalFormatKey, 42)];

    var state = RedactedLogState.Create(source, _redactor);

    Assert.Equal("Plan:Gold, Password:[REDACTED:SECRET], Note:(null)", state.ToString());
  }
}

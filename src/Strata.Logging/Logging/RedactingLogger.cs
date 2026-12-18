using Microsoft.Extensions.Logging;

using Strata.Logging.Redaction;

namespace Strata.Logging.Logging;

/// <summary>Wraps a logger and redacts structured state, for log entries and scopes alike, before the wrapped logger (and so every provider behind it) can see it.</summary>
internal sealed class RedactingLogger(ILogger inner, SensitiveDataRedactor redactor) : ILogger
{
  public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    => state is IEnumerable<KeyValuePair<string, object?>> values ? inner.BeginScope(RedactedLogState.Create(values, redactor)) : inner.BeginScope(state);

  public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

  public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
  {
    if (!inner.IsEnabled(logLevel)) { return; } // Skip the redaction work for entries nobody will write

    if (state is IEnumerable<KeyValuePair<string, object?>> values)
    {
      inner.Log(logLevel, eventId, RedactedLogState.Create(values, redactor), exception, RedactedLogState.Format);
    }
    else
    {
      inner.Log(logLevel, eventId, state, exception, formatter); // Unstructured state has nothing to redact by name, so pass it through unchanged
    }
  }
}

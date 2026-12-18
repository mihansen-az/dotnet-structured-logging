using Microsoft.Extensions.Logging;

namespace Strata.Logging.Tests.Support;

/// <summary>A logger provider that records every entry, after redaction, for assertions.</summary>
public sealed class CapturingLoggerProvider : ILoggerProvider, ISupportExternalScope
{
  private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

  public List<CapturedEntry> Entries { get; } = [];

  public ILogger CreateLogger(string categoryName) => new CapturingLogger(this, categoryName);

  public void Dispose() { }

  public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

  private sealed class CapturingLogger(CapturingLoggerProvider owner, string category) : ILogger
  {
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => owner._scopes.Push(state);

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Debug;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
      var scopes = new List<object?>();

      owner._scopes.ForEachScope((x, list) => list.Add(x), scopes);

      var values = state as IReadOnlyList<KeyValuePair<string, object?>> ?? [];

      owner.Entries.Add(new CapturedEntry(logLevel, category, formatter(state, exception), values, scopes, exception));
    }
  }
}

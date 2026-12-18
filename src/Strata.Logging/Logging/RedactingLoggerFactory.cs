using Microsoft.Extensions.Logging;

using Strata.Logging.Redaction;

namespace Strata.Logging.Logging;

/// <summary>An <see cref="ILoggerFactory"/> that wraps another factory so every logger it creates redacts sensitive data first. With dependency injection, use <see cref="RedactionLoggingBuilderExtensions.AddRedaction"/> instead of creating this directly.</summary>
/// <example><code>using var factory = new RedactingLoggerFactory(LoggerFactory.Create(x => x.AddConsole()), new SensitiveDataRedactor());</code></example>
public sealed class RedactingLoggerFactory : ILoggerFactory
{
  private readonly ILoggerFactory _inner;
  private readonly bool _ownsInner;
  private readonly SensitiveDataRedactor _redactor;

  /// <summary>Wraps <paramref name="inner"/>, which this factory then owns and disposes.</summary>
  /// <param name="inner">The factory whose loggers do the actual writing.</param>
  /// <param name="redactor">The redactor to apply to every log entry.</param>
  public RedactingLoggerFactory(ILoggerFactory inner, SensitiveDataRedactor redactor) : this(inner, redactor, ownsInner: true) { }

  internal RedactingLoggerFactory(ILoggerFactory inner, SensitiveDataRedactor redactor, bool ownsInner)
  {
    ArgumentNullException.ThrowIfNull(inner);
    ArgumentNullException.ThrowIfNull(redactor);

    _inner = inner;
    _redactor = redactor;
    _ownsInner = ownsInner;
  }

  /// <inheritdoc />
  public void AddProvider(ILoggerProvider provider) => _inner.AddProvider(provider);

  /// <inheritdoc />
  public ILogger CreateLogger(string categoryName) => new RedactingLogger(_inner.CreateLogger(categoryName), _redactor);

  /// <inheritdoc />
  public void Dispose()
  {
    if (_ownsInner) { _inner.Dispose(); }
  }
}

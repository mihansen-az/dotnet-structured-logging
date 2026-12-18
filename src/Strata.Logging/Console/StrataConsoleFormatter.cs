using System.Globalization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

using Strata.Logging.Logging;
using Strata.Logging.Redaction;

namespace Strata.Logging.Console;

/// <summary>
/// A single-line console format with the severity color-coded, followed by the entry's structured values as JSON. Register it
/// with <see cref="StrataConsoleLoggingBuilderExtensions.AddStrataConsole"/>.
/// </summary>
/// <example><code>14:02:11.284 WARN  Claims.ClaimService  Claim 8812 for {"MemberId":"***6789"} is past due {"ClaimId":8812}</code></example>
public sealed class StrataConsoleFormatter : ConsoleFormatter, IDisposable
{
  /// <summary>The name this formatter is registered under.</summary>
  public const string FormatterName = "strata";

  private const string Dim = "\e[2m";
  private const string Reset = "\e[0m";

  private readonly Func<bool> _isOutputRedirected;
  private readonly IDisposable? _optionsReload;
  private readonly TimeProvider _timeProvider;
  private StrataConsoleFormatterOptions _options;

  /// <summary>Creates the formatter.</summary>
  /// <param name="options">The formatter options; changes are picked up while running.</param>
  /// <param name="timeProvider">The clock for timestamps. Defaults to the system clock.</param>
  public StrataConsoleFormatter(IOptionsMonitor<StrataConsoleFormatterOptions> options, TimeProvider? timeProvider = null)
    : this(options, timeProvider ?? TimeProvider.System, () => System.Console.IsOutputRedirected) { }

  internal StrataConsoleFormatter(IOptionsMonitor<StrataConsoleFormatterOptions> options, TimeProvider timeProvider, Func<bool> isOutputRedirected) : base(FormatterName)
  {
    ArgumentNullException.ThrowIfNull(options);

    _options = options.CurrentValue;
    _optionsReload = options.OnChange(x => _options = x);
    _timeProvider = timeProvider;
    _isOutputRedirected = isOutputRedirected;
  }

  /// <summary>Stops listening for option changes.</summary>
  public void Dispose() => _optionsReload?.Dispose();

  /// <inheritdoc />
  public override void Write<TState>(in LogEntry<TState> logEntry, IExternalScopeProvider? scopeProvider, TextWriter textWriter)
  {
    var options = _options;
    var useColor = options.ColorBehavior == LoggerColorBehavior.Enabled || (options.ColorBehavior == LoggerColorBehavior.Default && !_isOutputRedirected());

    if (options.TimestampFormat is { } timestampFormat)
    {
      var now = options.UseUtcTimestamp ? _timeProvider.GetUtcNow() : _timeProvider.GetLocalNow();

      textWriter.Write(now.ToString(timestampFormat, CultureInfo.InvariantCulture));
      textWriter.Write(' ');
    }

    var (label, color) = Severity(logEntry.LogLevel);

    WriteColored(textWriter, label, color, useColor);

    textWriter.Write(' ');
    textWriter.Write(logEntry.Category);
    textWriter.Write("  ");
    textWriter.Write(logEntry.Formatter(logEntry.State, logEntry.Exception));

    if (options.IncludeProperties && Properties(logEntry.State) is { Count: > 0 } properties)
    {
      textWriter.Write(' ');

      WriteColored(textWriter, LogJson.Serialize(properties), Dim, useColor);
    }

    if (options.IncludeScopes && scopeProvider is not null) { scopeProvider.ForEachScope((scope, writer) => writer.Write($" => {scope}"), textWriter); }

    textWriter.WriteLine();

    if (logEntry.Exception is { } exception)
    {
      WriteColored(textWriter, exception.ToString(), color, useColor);

      textWriter.WriteLine();
    }
  }

  internal static (string Label, string Color) Severity(LogLevel level) => level switch
  {
    LogLevel.Trace => ("TRACE", "\e[90m"),
    LogLevel.Debug => ("DEBUG", "\e[37m"),
    LogLevel.Information => ("INFO ", "\e[32m"),
    LogLevel.Warning => ("WARN ", "\e[33m"),
    LogLevel.Error => ("ERROR", "\e[31m"),
    LogLevel.Critical => ("CRIT ", "\e[1;37;41m"),

    _ => ("NONE ", string.Empty)
  };

  private static Dictionary<string, object?>? Properties<TState>(TState state)
  {
    if (state is not IEnumerable<KeyValuePair<string, object?>> values) { return null; }

    var properties = new Dictionary<string, object?>(StringComparer.Ordinal);

    foreach (var (key, value) in values)
    {
      if (key == RedactedLogState.OriginalFormatKey) { continue; }

      // Redacted copies and scalars serialize cleanly; anything else (only possible when redaction isn't registered) is written as text rather than serialized in full
      properties[key] = value is null or RedactedObject or RedactedList || SensitiveDataRedactor.IsScalar(value) ? value : value.ToString();
    }

    return properties;
  }

  private static void WriteColored(TextWriter writer, string text, string color, bool useColor)
  {
    if (useColor && color.Length > 0)
    {
      writer.Write(color);
      writer.Write(text);
      writer.Write(Reset);
    }
    else
    {
      writer.Write(text);
    }
  }
}

using Microsoft.Extensions.Logging.Console;

namespace Strata.Logging.Console;

/// <summary>Settings for <see cref="StrataConsoleFormatter"/>.</summary>
public sealed class StrataConsoleFormatterOptions : ConsoleFormatterOptions
{
  /// <summary>Creates the options with a time-of-day timestamp.</summary>
  public StrataConsoleFormatterOptions() => TimestampFormat = "HH:mm:ss.fff";

  /// <summary>Whether to color the output. <see cref="LoggerColorBehavior.Default"/> colors it unless the output is redirected to a file or pipe, where color codes would only be noise.</summary>
  public LoggerColorBehavior ColorBehavior { get; set; } = LoggerColorBehavior.Default;

  /// <summary>Whether to append the entry's structured values as JSON after the message. Defaults to <see langword="true"/>.</summary>
  public bool IncludeProperties { get; set; } = true;
}

using Microsoft.Extensions.Logging;

namespace Strata.Logging.Console;

/// <summary>Registers <see cref="StrataConsoleFormatter"/>.</summary>
public static class StrataConsoleLoggingBuilderExtensions
{
  /// <summary>Adds a console logger that uses <see cref="StrataConsoleFormatter"/>.</summary>
  /// <param name="builder">The logging builder.</param>
  /// <param name="configure">Optional changes to the default <see cref="StrataConsoleFormatterOptions"/>.</param>
  /// <returns>The same builder, for chaining.</returns>
  public static ILoggingBuilder AddStrataConsole(this ILoggingBuilder builder, Action<StrataConsoleFormatterOptions>? configure = null)
  {
    ArgumentNullException.ThrowIfNull(builder);

    builder.AddConsole(x => x.FormatterName = StrataConsoleFormatter.FormatterName);
    builder.AddConsoleFormatter<StrataConsoleFormatter, StrataConsoleFormatterOptions>(configure ?? (_ => { }));

    return builder;
  }
}

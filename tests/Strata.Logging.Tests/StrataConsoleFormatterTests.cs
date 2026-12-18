using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;

using Strata.Logging.Console;
using Strata.Logging.Logging;
using Strata.Logging.Redaction;
using Strata.Logging.Tests.Models;
using Strata.Logging.Tests.Support;

namespace Strata.Logging.Tests;

public sealed class StrataConsoleFormatterTests
{
  private static readonly DateTimeOffset Now = new(2026, 12, 17, 14, 2, 11, 284, TimeSpan.Zero);

  [Fact]
  public void AddStrataConsole_RegistersTheFormatter_WithOrWithoutConfiguration()
  {
    using var configured = new ServiceCollection().AddLogging(x => x.AddStrataConsole(o => o.IncludeProperties = false)).BuildServiceProvider();
    using var defaults = new ServiceCollection().AddLogging(x => x.AddStrataConsole()).BuildServiceProvider();

    var formatter = Assert.Single(configured.GetServices<ConsoleFormatter>().OfType<StrataConsoleFormatter>());

    Assert.Single(defaults.GetServices<ConsoleFormatter>().OfType<StrataConsoleFormatter>());
    Assert.False(configured.GetRequiredService<IOptionsMonitor<StrataConsoleFormatterOptions>>().CurrentValue.IncludeProperties);
    Assert.Equal(StrataConsoleFormatter.FormatterName, configured.GetRequiredService<IOptionsMonitor<ConsoleLoggerOptions>>().CurrentValue.FormatterName);
    Assert.Contains("INFO", Write(formatter, LogLevel.Information, "x"), StringComparison.Ordinal); // The system clock and console are used when nothing is injected
  }

  [Fact]
  public void AddStrataConsole_RejectsNullBuilder() => Assert.Throws<ArgumentNullException>(() => ((ILoggingBuilder)null!).AddStrataConsole());

  [Fact]
  public void Constructor_RejectsNullOptions() => Assert.Throws<ArgumentNullException>(() => new StrataConsoleFormatter(null!));

  [Fact]
  public void Formatter_FollowsOptionChanges_UntilDisposed()
  {
    var monitor = new TestOptionsMonitor<StrataConsoleFormatterOptions>(new() { ColorBehavior = LoggerColorBehavior.Disabled, TimestampFormat = null });
    var formatter = new StrataConsoleFormatter(monitor, new FixedTimeProvider(Now), () => true);

    monitor.Set(new() { ColorBehavior = LoggerColorBehavior.Disabled, TimestampFormat = "HH" });

    Assert.StartsWith("14 INFO ", Write(formatter, LogLevel.Information, "x"), StringComparison.Ordinal);

    formatter.Dispose();

    Assert.False(monitor.HasListener);

    new StrataConsoleFormatter(new TestOptionsMonitor<StrataConsoleFormatterOptions>(new(), supportsChange: false)).Dispose();
  }

  [Theory]
  [InlineData(LogLevel.Trace, "TRACE", "\e[90m")]
  [InlineData(LogLevel.Debug, "DEBUG", "\e[37m")]
  [InlineData(LogLevel.Information, "INFO ", "\e[32m")]
  [InlineData(LogLevel.Warning, "WARN ", "\e[33m")]
  [InlineData(LogLevel.Error, "ERROR", "\e[31m")]
  [InlineData(LogLevel.Critical, "CRIT ", "\e[1;37;41m")]
  [InlineData(LogLevel.None, "NONE ", "")]
  public void Severity_HasALabelAndColorForEveryLevel(LogLevel level, string label, string color)
  {
    Assert.Equal((label, color), StrataConsoleFormatter.Severity(level));

    var output = Write(CreateFormatter(new StrataConsoleFormatterOptions { ColorBehavior = LoggerColorBehavior.Enabled, TimestampFormat = null }), level, "x");

    Assert.StartsWith(color.Length > 0 ? color + label + "\e[0m" : label, output, StringComparison.Ordinal);
  }

  [Fact]
  public void Write_AppendsScopes_AndWritesExceptionsOnTheFollowingLines()
  {
    var formatter = CreateFormatter(new StrataConsoleFormatterOptions { ColorBehavior = LoggerColorBehavior.Disabled, TimestampFormat = null, IncludeScopes = true });
    var scopes = new LoggerExternalScopeProvider();
    var error = new InvalidOperationException("Claim service unavailable");

    using (scopes.Push("Batch 7"))
    using (scopes.Push("Member 12"))
    {
      var withScopes = Write(formatter, LogLevel.Error, "Failed", scopeProvider: scopes, exception: error);
      var withoutProvider = Write(formatter, LogLevel.Error, "Failed");

      Assert.Equal("ERROR Claims.ClaimService  Failed => Batch 7 => Member 12" + Environment.NewLine + error + Environment.NewLine, withScopes);
      Assert.Equal("ERROR Claims.ClaimService  Failed" + Environment.NewLine, withoutProvider);
    }
  }

  [Theory]
  [InlineData(LoggerColorBehavior.Default, true, false)]
  [InlineData(LoggerColorBehavior.Default, false, true)]
  [InlineData(LoggerColorBehavior.Disabled, false, false)]
  [InlineData(LoggerColorBehavior.Enabled, true, true)]
  public void Write_ColorsOnlyWhenAppropriate(LoggerColorBehavior behavior, bool redirected, bool expectColor)
  {
    var formatter = CreateFormatter(new StrataConsoleFormatterOptions { ColorBehavior = behavior }, redirected);

    Assert.Equal(expectColor, Write(formatter, LogLevel.Error, "text").Contains('\e', StringComparison.Ordinal));
  }

  [Fact]
  public void Write_ConvertsUnredactedObjectsToText_AndKeepsNullsAndLists()
  {
    var formatter = CreateFormatter(new StrataConsoleFormatterOptions { ColorBehavior = LoggerColorBehavior.Disabled, TimestampFormat = null });

    KeyValuePair<string, object?>[] state
      = [new("Address", new Address { Street = "1 Main St" }), new("Missing", null), new("Tags", new RedactedList { "a" }), new(RedactedLogState.OriginalFormatKey, "Unredacted")];

    var output = Write(formatter, LogLevel.Information, state, (_, _) => "Unredacted");

    Assert.Equal("""INFO  Claims.ClaimService  Unredacted {"Address":"Strata.Logging.Tests.Models.Address","Missing":null,"Tags":["a"]}""" + Environment.NewLine, output);
  }

  [Fact]
  public void Write_OmitsPropertiesWhenDisabledOrEmpty()
  {
    var withValues = new KeyValuePair<string, object?>[] { new("Count", 1), new(RedactedLogState.OriginalFormatKey, "msg") };
    var templateOnly = new KeyValuePair<string, object?>[] { new(RedactedLogState.OriginalFormatKey, "msg") };

    var enabled = CreateFormatter(new StrataConsoleFormatterOptions { ColorBehavior = LoggerColorBehavior.Disabled, TimestampFormat = null });
    var disabled = CreateFormatter(new StrataConsoleFormatterOptions { ColorBehavior = LoggerColorBehavior.Disabled, TimestampFormat = null, IncludeProperties = false });

    Assert.Equal("INFO  Claims.ClaimService  msg" + Environment.NewLine, Write(enabled, LogLevel.Information, templateOnly, (_, _) => "msg"));
    Assert.Equal("INFO  Claims.ClaimService  msg" + Environment.NewLine, Write(disabled, LogLevel.Information, withValues, (_, _) => "msg"));
  }

  [Fact]
  public void Write_ProducesOneColoredLineWithRedactedProperties()
  {
    const string Patient = """{"PatientId":5,"Name":"[REDACTED:PII]","MemberId":"***6789","Plan":"Gold"}""";

    var formatter = CreateFormatter(new StrataConsoleFormatterOptions { ColorBehavior = LoggerColorBehavior.Enabled });
    var state = RedactedLogState.Create(
      [new("ClaimId", 8812), new("@Patient", new Patient(5, "Ann", "MBR-000123456789", "pw", "Gold")), new(RedactedLogState.OriginalFormatKey, "Claim {ClaimId} for {@Patient}")],
      new SensitiveDataRedactor()
    );

    var output = Write(formatter, LogLevel.Warning, state);

    var expected = $"14:02:11.284 \e[33mWARN \e[0m Claims.ClaimService  Claim 8812 for {Patient} \e[2m{{\"ClaimId\":8812,\"@Patient\":{Patient}}}\e[0m{Environment.NewLine}";

    Assert.Equal(expected, output);
  }

  [Theory, InlineData(false, "14:02:11"), InlineData(true, "14:02:11")]
  public void Write_UsesLocalOrUtcTime(bool useUtc, string expected)
  {
    var formatter = CreateFormatter(new StrataConsoleFormatterOptions { ColorBehavior = LoggerColorBehavior.Disabled, TimestampFormat = "HH:mm:ss", UseUtcTimestamp = useUtc });

    Assert.StartsWith(expected + " INFO ", Write(formatter, LogLevel.Information, "text"), StringComparison.Ordinal);
  }

  private static StrataConsoleFormatter CreateFormatter(StrataConsoleFormatterOptions options, bool outputRedirected = true)
    => new(new TestOptionsMonitor<StrataConsoleFormatterOptions>(options), new FixedTimeProvider(Now), () => outputRedirected);

  private static string Write<TState>(
    StrataConsoleFormatter formatter,
    LogLevel level,
    TState state,
    Func<TState, Exception?, string>? messageFormatter = null,
    IExternalScopeProvider? scopeProvider = null,
    Exception? exception = null
  )
  {
    using var writer = new StringWriter();

    var entry = new LogEntry<TState>(level, "Claims.ClaimService", new EventId(1), state, exception, messageFormatter ?? ((x, _) => x!.ToString()!));

    formatter.Write(in entry, scopeProvider, writer);

    return writer.ToString();
  }

  private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
  {
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => now;
  }
}

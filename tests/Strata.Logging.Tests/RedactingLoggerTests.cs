using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Strata.Logging.Logging;
using Strata.Logging.Redaction;
using Strata.Logging.Tests.Models;
using Strata.Logging.Tests.Support;

using AutoFixture.Xunit2;

namespace Strata.Logging.Tests;

public sealed class RedactingLoggerTests
{
  private readonly CapturingLoggerProvider _capture = new();

  [Fact]
  public void BeginScope_RedactsTemplateAndDictionaryScopes_AndPassesOtherStateThrough()
  {
    var logger = CreateLogger();

    using (logger.BeginScope("Order {OrderId} token {Token}", 5, "abc"))
    using (logger.BeginScope(new Dictionary<string, object?> { ["Ssn"] = "123-45-6789", ["Region"] = "West" }))
    using (logger.BeginScope("Batch 7"))
    {
      logger.LogInformation("Inside scopes");
    }

    var scopes = Assert.Single(_capture.Entries).Scopes.Select(x => x?.ToString());

    Assert.Equal(["Order 5 token [REDACTED:SECRET]", "Ssn:[REDACTED:PII], Region:West", "Batch 7"], scopes);
  }

  [Fact]
  public void Log_PassesUnstructuredStateThrough()
  {
    var logger = CreateLogger();
    var error = new InvalidOperationException("failed");

    logger.Log(LogLevel.Warning, new EventId(9), "plain state", error, (x, _) => x.ToUpperInvariant());

    var entry = Assert.Single(_capture.Entries);

    Assert.Equal("PLAIN STATE", entry.Message);
    Assert.Same(error, entry.Exception);
  }

  [Theory, AutoData]
  public void Log_RedactsDestructuredObjectsAndSensitivePlaceholders(int claimId, string password)
  {
    var logger = CreateLogger();
    var patient = new Patient(5, "Ann Lee", "MBR-000123456789", password, "Gold");

    logger.LogInformation("Claim {ClaimId} for {@Patient}, ssn {Ssn}", claimId, patient, "123-45-6789");

    var entry = Assert.Single(_capture.Entries);

    Assert.Equal($$"""Claim {{claimId}} for {"PatientId":5,"Name":"[REDACTED:PII]","MemberId":"***6789","Plan":"Gold"}, ssn [REDACTED:PII]""", entry.Message);
    Assert.DoesNotContain(password, entry.Message, StringComparison.Ordinal);
    Assert.IsType<RedactedObject>(entry.Values.Single(x => x.Key == "@Patient").Value);
    Assert.Equal(claimId, entry.Values.Single(x => x.Key == "ClaimId").Value);
  }

  [Fact]
  public void Log_SkipsDisabledLevels()
  {
    var logger = CreateLogger();

    logger.LogTrace("Never written {Ssn}", "123-45-6789");

    Assert.Empty(_capture.Entries);
    Assert.False(logger.IsEnabled(LogLevel.Trace));
    Assert.True(logger.IsEnabled(LogLevel.Debug));
  }

  private ILogger<RedactingLoggerTests> CreateLogger() => new ServiceCollection().AddLogging(x => x.SetMinimumLevel(LogLevel.Trace).AddProvider(_capture).AddRedaction()).BuildServiceProvider().GetRequiredService<ILogger<RedactingLoggerTests>>();
}

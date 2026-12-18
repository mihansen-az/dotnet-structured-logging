using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Strata.Logging.Console;
using Strata.Logging.Logging;
using Strata.Logging.Redaction;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders().AddStrataConsole(x => x.IncludeScopes = true).AddRedaction(x =>
{
  x.HashKey = "sample-key-not-for-production"u8.ToArray(); // In a real application, load the key from a secret store such as Azure Key Vault
  x.SensitiveNames["member_id"] = DataClassification.Phi;
});

using var host = builder.Build();

var logger = host.Services.GetRequiredService<ILogger<Program>>();
var claim = new Claim(ClaimId: 8812, Patient: new Patient("Ann Lee", "MBR-000123456789", new DateOnly(1980, 4, 2)), DiagnosisCodes: ["J45.909"], Amount: 182.40m);

logger.LogInformation("Received claim {ClaimId} for {@Claim}", claim.ClaimId, claim);

using (logger.BeginScope(new Dictionary<string, object?> { ["member_id"] = "MBR-000123456789", ["Region"] = "West" }))
{
  logger.LogWarning("Eligibility check slow for {Ssn}, retrying with token {AccessToken}", "123-45-6789", "eyJhbGciOiJIUzI1NiJ9");
}

logger.LogError(new TimeoutException("Clearinghouse did not respond"), "Claim {ClaimId} submission failed", claim.ClaimId);

internal sealed record Claim(int ClaimId, Patient Patient, [Phi] string[] DiagnosisCodes, decimal Amount);

internal sealed record Patient([Pii] string Name, [Phi(Mode = RedactionMode.Partial)] string MemberId, [Pii(Mode = RedactionMode.Hash)] DateOnly DateOfBirth);

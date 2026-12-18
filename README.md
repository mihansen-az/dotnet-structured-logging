# Strata.Logging: structured logging with PHI and PII redaction

A small .NET 10 library for `Microsoft.Extensions.Logging`. It **redacts sensitive data before any log provider sees it**: console, files, Application Insights, OpenTelemetry or anything else. You mark what's sensitive once, on the model:

```csharp
public sealed record Patient([Pii] string Name, [Phi(Mode = RedactionMode.Partial)] string MemberId, [Pii(Mode = RedactionMode.Hash)] DateOnly DateOfBirth);
```

Then log the way you normally would:

```csharp
logger.LogInformation("Received claim {ClaimId} for {@Claim}", claim.ClaimId, claim);
logger.LogWarning("Eligibility check slow for {Ssn}, retrying with token {AccessToken}", ssn, token);
```

```text
17:39:32.337 INFO  Program  Received claim 8812 for {"ClaimId":8812,"Patient":{"Name":"[REDACTED:PII]","MemberId":"***6789","DateOfBirth":"hash:742b2b39f2ec4836"},"DiagnosisCodes":"[REDACTED:PHI]","Amount":182.40} …
17:39:32.397 WARN  Program  Eligibility check slow for [REDACTED:PII], retrying with token [REDACTED:SECRET] {"Ssn":"[REDACTED:PII]","AccessToken":"[REDACTED:SECRET]"} => member_id:[REDACTED:PHI], Region:West
```

It's a from-scratch 2026 rewrite of a design I used in a regulated healthcare environment. No code from that work is included.

> **Not published to NuGet.** This is reference code: clone the repo, or copy the source into your own solution and adapt it.

## Why

In healthcare and other regulated systems, a single `logger.LogInformation("{@Member}", member)` can copy a Social Security number or a diagnosis into a log store that dozens of people can read and that is kept for years. Reviewing every log call doesn't scale. This library makes the safe behavior the default instead:

- **Declare it once:** sensitivity lives on the model, next to the data, not at each of hundreds of log calls.
- **Every provider is covered:** redaction happens by wrapping `ILoggerFactory`, so providers added later are protected too.
- **Structured values stay structured:** sinks that read the values (Application Insights, OpenTelemetry) get the redacted values, not just a redacted message string.

## Usage

```csharp
// AddStrataConsole is optional: it's the color-coded console format below
builder.Logging.AddStrataConsole().AddRedaction(x =>
{
  x.HashKey = secrets.LogHashKey; // Enables RedactionMode.Hash
  x.SensitiveNames["member_id"] = DataClassification.Phi; // Add names of your own
});
```

Without dependency injection:

```csharp
using var factory = new RedactingLoggerFactory(LoggerFactory.Create(x => x.AddConsole()), new SensitiveDataRedactor(new RedactionOptions()));
```

### Marking data

| Attribute | Marker |
|---|---|
| `[Pii]` | personally identifiable information: `[REDACTED:PII]` |
| `[Phi]` | protected health information: `[REDACTED:PHI]` |
| `[Secret]` | passwords, tokens, keys: `[REDACTED:SECRET]` |
| `[Sensitive(DataClassification.X)]` | the base attribute, for your own subclasses |

Each attribute takes a `Mode`:

| Mode | Output | Use it for |
|---|---|---|
| `Mask` (default) | `[REDACTED:PHI]` | most things |
| `Partial` | `***6789` | IDs that support staff need to match a record. Short values are masked instead, so most of a value is never shown. |
| `Hash` | `hash:742b2b39f2ec4836` | correlating the same value across entries without revealing it. HMAC-SHA256 with your key; masked if no key is set, because an unkeyed hash of an SSN can be reversed by brute force. |
| `Omit` | *(left out)* | values that shouldn't appear at all |

On positional records, the attribute can go straight on the constructor parameter, as in the examples above. A plain `[Phi]` there would normally apply only to the parameter and be lost; the library looks for it there too.

### Names that are always redacted

Values are also redacted by **name**, even without an attribute, so the common cases are covered in models you don't own, in dictionaries and in message templates. The defaults are `Password`, `Secret`, `ClientSecret`, `Token`, `AccessToken`, `RefreshToken`, `ApiKey`, `Authorization`, `ConnectionString`, `Ssn`, `SocialSecurityNumber`, `DateOfBirth` and `Dob`. Matching ignores case, underscores, hyphens and the `@`/`$` prefixes, so `{@AccessToken}`, `access_token` and `refresh-token` all match.

### What gets walked

Objects, records, anonymous types, dictionaries and collections are copied into log-safe `RedactedObject` / `RedactedList` values, which render as JSON. The walk is defensive, because a logging call must never take the application down:

- Circular references become `[Circular]`. Nesting deeper than `MaxDepth` (default 8) becomes `[MaxDepth]`.
- Collections stop after `MaxCollectionItems` (default 100) with `[Truncated]`.
- A property getter that throws is recorded as `[Error: ExceptionType]`.
- Type metadata is reflected once per type and cached.

Scopes are redacted the same way as log entries, including the common `BeginScope(new Dictionary<string, object?> { ... })` form.

## Console formatter

`AddStrataConsole()` writes one line per entry, with the severity color-coded and the structured values appended as JSON:

| Level | Label | Color |
|---|---|---|
| Trace / Debug | `TRACE` / `DEBUG` | gray |
| Information | `INFO ` | green |
| Warning | `WARN ` | yellow |
| Error | `ERROR` | red |
| Critical | `CRIT ` | white on red |

By default, colors are turned off when output is redirected to a file or pipe, such as container logs. Timestamps, UTC, scopes and the JSON properties can each be switched on or off. Option changes are picked up while the application runs.

## Limitations

- **Exception messages aren't redacted.** If an exception message can contain PHI, that has to be handled where it's thrown.
- **String interpolation can't be redacted.** `logger.LogInformation($"Member {ssn}")` arrives as finished text. Use message templates, which is also the standard guidance for structured logging.
- **It uses reflection**, so it isn't trimming or Native AOT friendly.
- Microsoft's [`Microsoft.Extensions.Compliance.Redaction`](https://learn.microsoft.com/dotnet/core/extensions/data-redaction) covers similar ground through source-generated `[LoggerMessage]` methods and `[LogProperties]`. It's the better choice for AOT. This library is for the very common case of ordinary `ILogger` calls and `{@Object}` destructuring of existing models.

## Building and testing

```
dotnet test
dotnet run --project samples/Strata.Logging.Sample
```

The tests use xUnit and AutoFixture and cover **100% of lines and branches**:

```
dotnet test --collect:"XPlat Code Coverage"
```

```
src/Strata.Logging/
  Redaction/   attributes, options, SensitiveDataRedactor (the object walker)
  Logging/     RedactingLoggerFactory, RedactingLogger, message-template formatting, AddRedaction()
  Console/     StrataConsoleFormatter, AddStrataConsole()
tests/Strata.Logging.Tests/
samples/Strata.Logging.Sample/
```

## License

[MIT](LICENSE)

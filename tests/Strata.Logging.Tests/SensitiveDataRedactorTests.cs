using Strata.Logging.Redaction;
using Strata.Logging.Tests.Models;

using AutoFixture.Xunit2;

namespace Strata.Logging.Tests;

public sealed class SensitiveDataRedactorTests
{
  private readonly SensitiveDataRedactor _redactor = new();

  public static TheoryData<object?> Scalars => [null, 42, true, "plain text", new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc), new Uri("https://example.com/claims")];

  [Fact]
  public void Constructor_RejectsNullOptions() => Assert.Throws<ArgumentNullException>(() => new SensitiveDataRedactor(null!));

  [Theory, AutoData]
  public void Redact_AppliesAttributesOnRecordConstructorParameters(int patientId, string name, string password)
  {
    var patient = new Patient(patientId, name, "MBR-000123456789", password, "Gold");

    var result = Assert.IsType<RedactedObject>(_redactor.Redact(patient));

    Assert.Equal(patientId, result["PatientId"]);
    Assert.Equal("[REDACTED:PII]", result["Name"]);
    Assert.Equal("***6789", result["MemberId"]);
    Assert.Equal("Gold", result["Plan"]);
    Assert.False(result.ContainsKey("PortalPassword"));
  }

  [Theory, AutoData]
  public void Redact_HashesWithKey_SoEqualValuesCorrelate(string memberId, string otherMemberId)
  {
    var redactor = new SensitiveDataRedactor(new RedactionOptions { HashKey = [1, 2, 3, 4] });

    var first = (RedactedObject)redactor.Redact(new Claim { MemberId = memberId })!;
    var again = (RedactedObject)redactor.Redact(new Claim { MemberId = memberId })!;
    var other = (RedactedObject)redactor.Redact(new Claim { MemberId = otherMemberId })!;

    var hash = Assert.IsType<string>(first["MemberId"]);

    Assert.Matches("^hash:[0-9a-f]{16}$", hash);
    Assert.Equal(hash, again["MemberId"]);
    Assert.NotEqual(hash, other["MemberId"]);
  }

  [Fact]
  public void Redact_MarksCircularReferences_ButNotRepeatedSiblings()
  {
    var loop = new Node { Name = "loop" };
    var shared = new Node { Name = "shared" };

    loop.Next = loop;

    var circular = (RedactedObject)_redactor.Redact(loop)!;
    var siblings = (RedactedList)_redactor.Redact(new[] { shared, shared })!;

    Assert.Equal("[Circular]", circular["Next"]);
    Assert.All(siblings, x => Assert.Equal("shared", ((RedactedObject)x!)["Name"]));
  }

  [Theory, InlineData(null), InlineData(new byte[0])]
  public void Redact_MasksHashModeWithoutKey(byte[]? key)
  {
    var redactor = new SensitiveDataRedactor(new RedactionOptions { HashKey = key });

    var result = (RedactedObject)redactor.Redact(new Claim { MemberId = "M-123456789" })!;

    Assert.Equal("[REDACTED:PHI]", result["MemberId"]);
  }

  [Theory, InlineData("12345678"), InlineData("1234")]
  public void Redact_MasksPartialValuesTooShortToShorten(string memberId)
  {
    var result = (RedactedObject)_redactor.Redact(new Patient(1, "n", memberId, "p", "Gold"))!;

    Assert.Equal("[REDACTED:PHI]", result["MemberId"]);
  }

  [Fact]
  public void Redact_MasksSensitiveNamesWithoutAttributes_AndCopiesCollections()
  {
    var claim = new Claim { ClaimId = 7, Diagnosis = "J45.909", Ssn = "123-45-6789", Notes = ["called member", "resubmitted"] };

    var result = (RedactedObject)_redactor.Redact(claim)!;

    Assert.Equal(7, result["ClaimId"]);
    Assert.Equal("[REDACTED:PHI]", result["Diagnosis"]);
    Assert.Equal("[REDACTED:PII]", result["Ssn"]);
    Assert.Equal(new object?[] { "called member", "resubmitted" }, Assert.IsType<RedactedList>(result["Notes"]));
  }

  [Fact]
  public void Redact_MasksWholeObjectsAndKeepsNulls()
  {
    var withAddress = (RedactedObject)_redactor.Redact(new Claim { HomeAddress = new Address { Street = "1 Main St" } })!;
    var withoutAddress = (RedactedObject)_redactor.Redact(new Claim())!;

    Assert.Equal("[REDACTED:PII]", withAddress["HomeAddress"]);
    Assert.Null(withoutAddress["HomeAddress"]);
    Assert.Null(withoutAddress["Diagnosis"]);
  }

  [Fact]
  public void Redact_MatchesDictionaryKeysByNormalizedName()
  {
    var headers = new Dictionary<string, object?> { ["access_token"] = "eyJhbGciOi...", ["X-Request-Id"] = "abc-123", ["nested"] = new Dictionary<string, string> { ["refresh-token"] = "r1" } };

    var result = (RedactedObject)_redactor.Redact(headers)!;

    Assert.Equal("[REDACTED:SECRET]", result["access_token"]);
    Assert.Equal("abc-123", result["X-Request-Id"]);
    Assert.Equal("[REDACTED:SECRET]", ((RedactedObject)result["nested"]!)["refresh-token"]);
  }

  [Fact]
  public void Redact_RendersCopiesAsJson()
  {
    var result = _redactor.Redact(new { Name = "O'Brien", Tags = new[] { "a", "b" } })!;

    Assert.Equal("""{"Name":"O'Brien","Tags":["a","b"]}""", result.ToString());
    Assert.Equal("""["a"]""", _redactor.Redact(new[] { "a" })!.ToString());
  }

  [Theory, MemberData(nameof(Scalars))]
  public void Redact_ReturnsScalarsUnchanged(object? value) => Assert.Equal(value, _redactor.Redact(value));

  [Fact]
  public void Redact_SkipsUnreadableMembers_AndReportsThrowingGetters()
  {
    var result = (RedactedObject)_redactor.Redact(new OddMembers())!;

    Assert.Equal(["Throws", "Visible"], result.Keys.Order());
    Assert.Equal("[Error: InvalidOperationException]", result["Throws"]);
  }

  [Theory, InlineData("4111111111111111", "***11"), InlineData("12345", "***45"), InlineData("1234", "[REDACTED:PII]")]
  public void Redact_KeepsTheConfiguredNumberOfCharacters(string number, string expected)
  {
    var result = (RedactedObject)_redactor.Redact(new Card { Number = number })!;

    Assert.Equal(expected, result["Number"]);
  }

  [Fact]
  public void Redact_StopsAtMaxDepth()
  {
    var redactor = new SensitiveDataRedactor(new RedactionOptions { MaxDepth = 2 });
    var chain = new Node { Name = "a", Next = new Node { Name = "b", Next = new Node { Name = "c" } } };

    var top = (RedactedObject)redactor.Redact(chain)!;
    var second = (RedactedObject)top["Next"]!;

    Assert.Equal("b", second["Name"]);
    Assert.Equal("[MaxDepth]", second["Next"]);
  }

  [Fact]
  public void Redact_TruncatesLongCollections()
  {
    var redactor = new SensitiveDataRedactor(new RedactionOptions { MaxCollectionItems = 2 });

    var list = Assert.IsType<RedactedList>(redactor.Redact(new[] { 1, 2, 3 }));
    var dictionary = Assert.IsType<RedactedObject>(redactor.Redact(new Dictionary<int, int> { [1] = 1, [2] = 2, [3] = 3 }));

    Assert.Equal(new object?[] { 1, 2, "[Truncated]" }, list);
    Assert.Equal(true, dictionary["[Truncated]"]);
    Assert.Equal(3, dictionary.Count);
  }

  [Fact]
  public void Redact_UsesConfiguredNamesAndMaskFormat()
  {
    var options = new RedactionOptions { MaskFormat = "<{0}>", SensitiveNames = { ["member_id"] = DataClassification.Phi } };

    var redactor = new SensitiveDataRedactor(options);

    Assert.Equal("<PHI>", redactor.RedactNamed("MemberId", "M-1"));
    Assert.Equal("<PII>", redactor.RedactNamed("@Ssn", "123-45-6789"));
    Assert.Null(redactor.RedactNamed("Ssn", null));
    Assert.Equal("Gold", redactor.RedactNamed("Plan", "Gold"));
  }
}

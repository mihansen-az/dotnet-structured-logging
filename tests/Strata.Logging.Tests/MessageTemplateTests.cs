using Strata.Logging.Logging;

namespace Strata.Logging.Tests;

public sealed class MessageTemplateTests
{
  [Fact]
  public void Format_AppliesFormatsAndPrintsMissingOrNullValuesAsNull()
  {
    Assert.Equal("Paid 12.50 to [   Ann]", MessageTemplate.Parse("Paid {Amount:F2} to [{Name,6}]").Format([12.5m, "Ann"]));
    Assert.Equal("{literal} (null) (null)", MessageTemplate.Parse("{{literal}} {X} {Y}").Format([null]));
  }

  [Fact]
  public void Get_CachesTemplates_UpToALimit()
  {
    MessageTemplate.ClearCache();

    try
    {
      Assert.Same(MessageTemplate.Get("Cached {Value}"), MessageTemplate.Get("Cached {Value}"));

      for (var i = 0; MessageTemplate.CachedCount < MessageTemplate.MaxCachedTemplates; i++)
      {
        MessageTemplate.Get($"Filler {i} {{Value}}");
      }

      var overflow = MessageTemplate.Get("One too many {Value}");

      Assert.True(MessageTemplate.CachedCount >= MessageTemplate.MaxCachedTemplates);
      Assert.NotSame(overflow, MessageTemplate.Get("One too many {Value}"));
    }
    finally
    {
      MessageTemplate.ClearCache();
    }
  }

  [Theory]
  [InlineData("Loaded {Count} claims for {@Member}", "Loaded {0} claims for {1}", 2)]
  [InlineData("{{literal}} {X}", "{{literal}} {0}", 1)]
  [InlineData("Paid {Amount:F2} to [{Name,6}]", "Paid {0:F2} to [{1,6}]", 2)]
  [InlineData("open { only", "open {{ only", 0)]
  [InlineData("close } and }} here", "close }} and }} here", 0)]
  [InlineData("", "", 0)]
  public void Parse_RewritesPlaceholdersByPosition(string template, string expectedFormat, int expectedCount)
  {
    var parsed = MessageTemplate.Parse(template);

    Assert.Equal(expectedFormat, parsed.CompositeFormat);
    Assert.Equal(expectedCount, parsed.PlaceholderCount);
  }
}

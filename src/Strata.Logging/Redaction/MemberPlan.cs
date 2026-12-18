using System.Reflection;

namespace Strata.Logging.Redaction;

/// <summary>A readable property of a type, with the redaction rule that applies to it, if any.</summary>
internal sealed class MemberPlan(string name, PropertyInfo property, SensitiveAttribute? rule)
{
  public string Name { get; } = name;

  public PropertyInfo Property { get; } = property;

  public SensitiveAttribute? Rule { get; } = rule;
}

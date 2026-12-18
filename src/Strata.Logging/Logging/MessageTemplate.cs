using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace Strata.Logging.Logging;

/// <summary>A parsed message template such as <c>"Loaded {Count} claims for {@Member}"</c>, rewritten as a .NET composite format string (<c>"Loaded {0} claims for {1}"</c>).
/// Placeholders are filled by position, the same way Microsoft.Extensions.Logging does it, and keep any alignment or format.</summary>
internal sealed class MessageTemplate
{
  internal const int MaxCachedTemplates = 1024;

  private static readonly ConcurrentDictionary<string, MessageTemplate> Cache = new(StringComparer.Ordinal);

  private MessageTemplate(string compositeFormat, int placeholderCount)
  {
    CompositeFormat = compositeFormat;
    PlaceholderCount = placeholderCount;
  }

  public string CompositeFormat { get; }

  public int PlaceholderCount { get; }

  internal static int CachedCount => Cache.Count;

  public string Format(IReadOnlyList<object?> values)
  {
    var args = new object?[PlaceholderCount];

    for (var i = 0; i < args.Length; i++)
    {
      args[i] = i < values.Count ? values[i] ?? "(null)" : "(null)"; // Match the framework: a missing or null value prints as (null)
    }

    return string.Format(CultureInfo.InvariantCulture, CompositeFormat, args);
  }

  public static MessageTemplate Get(string template)
  {
    if (Cache.TryGetValue(template, out var cached)) { return cached; }

    var parsed = Parse(template);

    // Bounded, like the framework's own cache, so templates built at run time can't grow it forever
    if (Cache.Count < MaxCachedTemplates) { Cache.TryAdd(template, parsed); }

    return parsed;
  }

  public static MessageTemplate Parse(string template)
  {
    var format = new StringBuilder(template.Length);
    var count = 0;
    var i = 0;

    while (i < template.Length)
    {
      var c = template[i];
      var next = i + 1 < template.Length ? template[i + 1] : '\0';

      if (c == '{' && next == '{')
      {
        format.Append("{{");

        i += 2;
      }
      else if (c == '{' && template.IndexOf('}', i + 1) is var close and > 0)
      {
        var body = template.AsSpan(i + 1, close - i - 1);
        var spec = body.IndexOfAny(',', ':');

        format.Append('{').Append(count++.ToString(CultureInfo.InvariantCulture));

        if (spec >= 0) { format.Append(body[spec..]); }

        format.Append('}');

        i = close + 1;
      }
      else if (c is '{' or '}')
      {
        format.Append(c, 2); // A lone brace is literal text, so escape it for string.Format

        i += c == '}' && next == '}' ? 2 : 1;
      }
      else
      {
        format.Append(c);

        i++;
      }
    }

    return new MessageTemplate(format.ToString(), count);
  }

  internal static void ClearCache() => Cache.Clear();
}

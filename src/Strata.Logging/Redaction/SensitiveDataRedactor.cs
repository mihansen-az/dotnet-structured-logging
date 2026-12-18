using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Strata.Logging.Redaction;

/// <summary>Turns any value into a log-safe copy. Objects become <see cref="RedactedObject"/>, collections become <see cref="RedactedList"/>, and members marked with <see cref="SensitiveAttribute"/>, or whose names are listed in <see cref="RedactionOptions.SensitiveNames"/>, are masked, shortened, hashed or left out. The original object is never modified. Instances are thread-safe and should be shared.</summary>
public sealed class SensitiveDataRedactor
{
  private const string Circular = "[Circular]";
  private const string MaxDepthReached = "[MaxDepth]";
  private const string Truncated = "[Truncated]";

  private readonly Dictionary<DataClassification, string> _masks;
  private readonly Dictionary<string, SensitiveAttribute> _nameRules = new(StringComparer.OrdinalIgnoreCase);
  private readonly RedactionOptions _options;
  private readonly ConcurrentDictionary<Type, MemberPlan[]> _plans = new();

  /// <summary>Creates a redactor with the default options.</summary>
  public SensitiveDataRedactor() : this(new RedactionOptions()) { }

  /// <summary>Creates a redactor with the given options. The options are read once, here.</summary>
  /// <param name="options">The redaction settings.</param>
  public SensitiveDataRedactor(RedactionOptions options)
  {
    ArgumentNullException.ThrowIfNull(options);

    _options = options;

    foreach (var (name, classification) in options.SensitiveNames)
    {
      _nameRules[NormalizeName(name)] = new SensitiveAttribute(classification);
    }

    _masks = Enum.GetValues<DataClassification>().ToDictionary(x => x, x => string.Format(CultureInfo.InvariantCulture, options.MaskFormat, x.ToString().ToUpperInvariant()));
  }

  /// <summary>Returns a log-safe copy of <paramref name="value"/>: scalars (numbers, strings, dates, enums and so on) unchanged, objects and dictionaries as <see cref="RedactedObject"/>, and other collections as <see cref="RedactedList"/>.</summary>
  /// <param name="value">Any value: a scalar, an object, a dictionary or a collection.</param>
  /// <returns>The log-safe value.</returns>
  public object? Redact(object? value) => Scrub(value, depth: 0, NewVisitSet());

  /// <summary>Returns a log-safe copy of a value that's logged under a name, such as a message-template placeholder or a dictionary key. If the name is listed in <see cref="RedactionOptions.SensitiveNames"/>, the whole value is masked.</summary>
  /// <param name="name">The name the value is logged under.</param>
  /// <param name="value">The value.</param>
  /// <returns>The log-safe value.</returns>
  public object? RedactNamed(string name, object? value) => ScrubNamed(name, value, depth: 0, NewVisitSet());

  internal static bool IsScalar(object value) => value.GetType().IsPrimitive || value is string or IFormattable or Uri;

  internal static string NormalizeName(string name) => name.TrimStart('@', '$').Replace("_", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);

  internal bool TryGetNameRule(string name, [NotNullWhen(true)] out SensitiveAttribute? rule) => _nameRules.TryGetValue(NormalizeName(name), out rule);

  private string? Apply(SensitiveAttribute rule, object? value)
  {
    if (value is null) { return null; }

    var mask = _masks[rule.Classification];

    if (!IsScalar(value)) { return mask; } // Only a scalar can be shortened or hashed; a whole object is masked

    var text = Convert.ToString(value, CultureInfo.InvariantCulture)!;
    var visible = Math.Max(0, rule.VisibleCharacters);

    return rule.Mode switch
    {
      RedactionMode.Partial when text.Length > visible * 2 => "***" + text[^visible..],
      RedactionMode.Hash when _options.HashKey is { Length: > 0 } key => Hash(key, text),

      _ => mask
    };
  }

  private static MemberPlan[] BuildPlan(Type type)
  {
    // On a positional record, [Phi] string MemberId applies to the constructor parameter, not the generated property, so look there as well
    var parameterRules = new Dictionary<string, SensitiveAttribute>(StringComparer.Ordinal);

    foreach (var parameter in type.GetConstructors().SelectMany(x => x.GetParameters()))
    {
      if (parameter.GetCustomAttribute<SensitiveAttribute>() is { } rule) { parameterRules.TryAdd(parameter.Name!, rule); }
    }

    return [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(x => x.GetMethod is { IsPublic: true } && x.GetIndexParameters().Length == 0).Select(x => new MemberPlan(x.Name, x, x.GetCustomAttribute<SensitiveAttribute>(inherit: true) ?? parameterRules.GetValueOrDefault(x.Name)))];
  }

  private static string Hash(byte[] key, string text) => "hash:" + Convert.ToHexStringLower(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(text)))[..16];

  private static HashSet<object> NewVisitSet() => new(ReferenceEqualityComparer.Instance);

  private object? Scrub(object? value, int depth, HashSet<object> visiting)
  {
    if (value is null || IsScalar(value)) { return value; }

    if (depth >= _options.MaxDepth) { return MaxDepthReached; }

    if (!visiting.Add(value)) { return Circular; }

    try
    {
      return value switch
      {
        IDictionary dictionary => ScrubDictionary(dictionary, depth, visiting),
        IEnumerable sequence => ScrubSequence(sequence, depth, visiting),

        _ => ScrubObject(value, depth, visiting)
      };
    }
    finally
    {
      visiting.Remove(value);
    }
  }

  private RedactedObject ScrubDictionary(IDictionary dictionary, int depth, HashSet<object> visiting)
  {
    var result = new RedactedObject();

    foreach (DictionaryEntry entry in dictionary)
    {
      if (result.Count == _options.MaxCollectionItems)
      {
        result[Truncated] = true;

        break;
      }

      var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture)!;

      result[key] = ScrubNamed(key, entry.Value, depth + 1, visiting);
    }

    return result;
  }

  private object? ScrubNamed(string name, object? value, int depth, HashSet<object> visiting) => TryGetNameRule(name, out var rule) ? Apply(rule, value) : Scrub(value, depth, visiting);

  private RedactedObject ScrubObject(object value, int depth, HashSet<object> visiting)
  {
    var result = new RedactedObject();

    foreach (var member in _plans.GetOrAdd(value.GetType(), BuildPlan))
    {
      if (member.Rule?.Mode == RedactionMode.Omit) { continue; }

      object? raw;

      try
      {
        raw = member.Property.GetValue(value);
      }
      catch (TargetInvocationException ex)
      {
        result[member.Name] = $"[Error: {ex.InnerException!.GetType().Name}]"; // A getter that throws mustn't break logging, so record which exception it was

        continue;
      }

      result[member.Name] = member.Rule is { } rule ? Apply(rule, raw) : ScrubNamed(member.Name, raw, depth + 1, visiting);
    }

    return result;
  }

  private RedactedList ScrubSequence(IEnumerable sequence, int depth, HashSet<object> visiting)
  {
    var result = new RedactedList();

    foreach (var item in sequence)
    {
      if (result.Count == _options.MaxCollectionItems)
      {
        result.Add(Truncated);

        break;
      }

      result.Add(Scrub(item, depth + 1, visiting));
    }

    return result;
  }
}

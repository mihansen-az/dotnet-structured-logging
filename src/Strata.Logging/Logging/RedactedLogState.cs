using System.Collections;

using Strata.Logging.Redaction;

namespace Strata.Logging.Logging;

/// <summary>The structured state of a log entry or scope after redaction. It keeps the original message template and replaces every value with its log-safe copy,
/// so providers that read the values (structured sinks) and providers that read the formatted message both see only redacted data.</summary>
internal sealed class RedactedLogState : IReadOnlyList<KeyValuePair<string, object?>>
{
  internal const string OriginalFormatKey = "{OriginalFormat}";

  private readonly string? _template;
  private readonly KeyValuePair<string, object?>[] _values;
  private string? _message;

  private RedactedLogState(KeyValuePair<string, object?>[] values, string? template)
  {
    _values = values;
    _template = template;
  }

  public int Count => _values.Length;

  public KeyValuePair<string, object?> this[int index] => _values[index];

  public static RedactedLogState Create(IEnumerable<KeyValuePair<string, object?>> source, SensitiveDataRedactor redactor)
  {
    string? template = null;

    var values = new List<KeyValuePair<string, object?>>();

    foreach (var (key, value) in source)
    {
      if (key == OriginalFormatKey)
      {
        template = value as string;

        values.Add(new(key, value));
      }
      else
      {
        values.Add(new(key, redactor.RedactNamed(key, value)));
      }
    }

    return new RedactedLogState([.. values], template);
  }

  public static string Format(RedactedLogState state, Exception? exception) => state.ToString();

  public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => ((IEnumerable<KeyValuePair<string, object?>>)_values).GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

  public override string ToString() => _message ??= BuildMessage();

  private string BuildMessage()
  {
    var arguments = _values.Where(x => x.Key != OriginalFormatKey).ToArray();

    // Scope state such as a dictionary has no template, so list its pairs instead
    return _template is null ? string.Join(", ", arguments.Select(x => $"{x.Key}:{x.Value ?? "(null)"}")) : MessageTemplate.Get(_template).Format([.. arguments.Select(x => x.Value)]);
  }
}

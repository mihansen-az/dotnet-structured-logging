using System.Text.Encodings.Web;
using System.Text.Json;

namespace Strata.Logging;

internal static class LogJson
{
  // Relaxed escaping keeps log text readable (O'Brien rather than O\u0027Brien); it's only unsafe when the output is embedded in HTML, which log output isn't
  private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

  public static string Serialize(object? value) => JsonSerializer.Serialize(value, Options);
}

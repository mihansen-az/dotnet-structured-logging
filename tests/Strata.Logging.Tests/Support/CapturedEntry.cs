using Microsoft.Extensions.Logging;

namespace Strata.Logging.Tests.Support;

public sealed record CapturedEntry(LogLevel Level, string Category, string Message, IReadOnlyList<KeyValuePair<string, object?>> Values, IReadOnlyList<object?> Scopes, Exception? Exception);

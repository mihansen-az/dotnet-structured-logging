using Microsoft.Extensions.Options;

namespace Strata.Logging.Tests.Support;

/// <summary>An options monitor whose value the test can change.</summary>
public sealed class TestOptionsMonitor<T>(T value, bool supportsChange = true) : IOptionsMonitor<T>
{
  private Action<T, string?>? _listener;

  public T CurrentValue { get; private set; } = value;

  public bool HasListener => _listener is not null;

  public T Get(string? name) => CurrentValue;

  public IDisposable? OnChange(Action<T, string?> listener)
  {
    if (!supportsChange) { return null; }

    _listener = listener;

    return new Subscription(this);
  }

  public void Set(T value)
  {
    CurrentValue = value;

    _listener?.Invoke(value, null);
  }

  private sealed class Subscription(TestOptionsMonitor<T> owner) : IDisposable
  {
    public void Dispose() => owner._listener = null;
  }
}

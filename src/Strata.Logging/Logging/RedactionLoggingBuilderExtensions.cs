using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Strata.Logging.Redaction;

namespace Strata.Logging.Logging;

/// <summary>Registers redaction with <see cref="ILoggingBuilder"/>.</summary>
public static class RedactionLoggingBuilderExtensions
{
  /// <summary>Redacts sensitive data in every log entry and scope, for every provider (console, files, Application Insights, OpenTelemetry and so on), by wrapping the registered <see cref="ILoggerFactory"/>. Safe to call more than once; later calls only add configuration.</summary>
  /// <param name="builder">The logging builder.</param>
  /// <param name="configure">Optional changes to the default <see cref="RedactionOptions"/>.</param>
  /// <returns>The same builder, for chaining.</returns>
  public static ILoggingBuilder AddRedaction(this ILoggingBuilder builder, Action<RedactionOptions>? configure = null)
  {
    ArgumentNullException.ThrowIfNull(builder);

    var services = builder.Services;

    services.AddOptions<RedactionOptions>();

    if (configure is not null) { services.Configure(configure); }

    if (services.Any(x => x.ServiceType == typeof(RedactionRegistration))) { return builder; }

    var original = services.LastOrDefault(x => x.ServiceType == typeof(ILoggerFactory) && !x.IsKeyedService) ?? throw new InvalidOperationException("No ILoggerFactory is registered. Call AddLogging() before AddRedaction().");

    services.AddSingleton<RedactionRegistration>();
    services.TryAddSingleton(x => new SensitiveDataRedactor(x.GetRequiredService<IOptions<RedactionOptions>>().Value));
    services.Remove(original);
    services.AddSingleton<ILoggerFactory>(x => new RedactingLoggerFactory(CreateOriginal(x, original), x.GetRequiredService<SensitiveDataRedactor>(), ownsInner: original.ImplementationInstance is null));

    return builder;
  }

  private static ILoggerFactory CreateOriginal(IServiceProvider provider, ServiceDescriptor original) => original switch
  {
    { ImplementationInstance: ILoggerFactory instance } => instance,
    { ImplementationFactory: { } factory } => (ILoggerFactory)factory(provider),

    _ => (ILoggerFactory)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!)
  };

  private sealed class RedactionRegistration; // Marks the service collection as already wrapped
}

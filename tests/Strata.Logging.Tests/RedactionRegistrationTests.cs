using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Strata.Logging.Logging;
using Strata.Logging.Redaction;
using Strata.Logging.Tests.Support;

namespace Strata.Logging.Tests;

public sealed class RedactionRegistrationTests
{
  [Fact]
  public void AddRedaction_RejectsNullBuilder() => Assert.Throws<ArgumentNullException>(() => ((ILoggingBuilder)null!).AddRedaction());

  [Fact]
  public void AddRedaction_RequiresARegisteredFactory()
  {
    var builder = new TestLoggingBuilder(new ServiceCollection());

    var error = Assert.Throws<InvalidOperationException>(() => builder.AddRedaction());

    Assert.Contains("AddLogging", error.Message, StringComparison.Ordinal);
  }

  [Fact]
  public void AddRedaction_WrapsAFactoryRegisteredAsAnInstance_WithoutDisposingIt()
  {
    var original = new TrackingLoggerFactory();
    var services = new ServiceCollection();

    services.AddSingleton<ILoggerFactory>(original);

    new TestLoggingBuilder(services).AddRedaction();

    using (var provider = services.BuildServiceProvider())
    {
      provider.GetRequiredService<ILoggerFactory>().CreateLogger("Category");
    }

    Assert.Equal(["Category"], original.CreatedCategories);
    Assert.False(original.Disposed);
  }

  [Fact]
  public void AddRedaction_WrapsAFactoryRegisteredWithADelegate_AndIgnoresKeyedFactories()
  {
    var original = new TrackingLoggerFactory();
    var keyed = new TrackingLoggerFactory();
    var services = new ServiceCollection();

    services.AddSingleton<ILoggerFactory>(_ => original);
    services.AddKeyedSingleton<ILoggerFactory>("other", keyed);

    new TestLoggingBuilder(services).AddRedaction();

    using (var provider = services.BuildServiceProvider())
    {
      provider.GetRequiredService<ILoggerFactory>().CreateLogger("Category");

      Assert.Same(keyed, provider.GetRequiredKeyedService<ILoggerFactory>("other"));
    }

    Assert.Single(original.CreatedCategories);
    Assert.Empty(keyed.CreatedCategories);
    Assert.True(original.Disposed);
  }

  [Fact]
  public void AddRedaction_WrapsTheFactoryOnce_AndCombinesConfiguration()
  {
    var capture = new CapturingLoggerProvider();
    var services = new ServiceCollection().AddLogging(x => x.AddProvider(capture).AddRedaction(o => o.SensitiveNames["PlanCode"] = DataClassification.Phi).AddRedaction(o => o.MaskFormat = "#{0}#").AddRedaction());

    using var provider = services.BuildServiceProvider();

    provider.GetRequiredService<ILogger<RedactionRegistrationTests>>().LogInformation("Plan {PlanCode}", "G-1");

    Assert.Single(services, x => x.ServiceType == typeof(ILoggerFactory));
    Assert.IsType<RedactingLoggerFactory>(provider.GetRequiredService<ILoggerFactory>());
    Assert.Equal("Plan #PHI#", Assert.Single(capture.Entries).Message);
  }

  [Fact]
  public void RedactingLoggerFactory_DisposesTheFactoryItOwns()
  {
    var owned = new TrackingLoggerFactory();
    var borrowed = new TrackingLoggerFactory();

    new RedactingLoggerFactory(owned, new SensitiveDataRedactor()).Dispose();
    new RedactingLoggerFactory(borrowed, new SensitiveDataRedactor(), ownsInner: false).Dispose();

    Assert.True(owned.Disposed);
    Assert.False(borrowed.Disposed);
  }

  [Fact]
  public void RedactingLoggerFactory_RejectsNullArguments()
  {
    Assert.Throws<ArgumentNullException>(() => new RedactingLoggerFactory(null!, new SensitiveDataRedactor()));
    Assert.Throws<ArgumentNullException>(() => new RedactingLoggerFactory(new TrackingLoggerFactory(), null!));
  }

  [Fact]
  public void RedactingLoggerFactory_WorksWithoutDependencyInjection()
  {
    var first = new CapturingLoggerProvider();
    var second = new CapturingLoggerProvider();

    using var factory = new RedactingLoggerFactory(LoggerFactory.Create(x => x.AddProvider(first)), new SensitiveDataRedactor());

    factory.AddProvider(second);
    factory.CreateLogger("Billing").LogWarning("Token {Token}", "abc");

    Assert.Equal("Token [REDACTED:SECRET]", Assert.Single(first.Entries).Message);
    Assert.Equal("Token [REDACTED:SECRET]", Assert.Single(second.Entries).Message);
  }

  private sealed class TestLoggingBuilder(IServiceCollection services) : ILoggingBuilder
  {
    public IServiceCollection Services { get; } = services;
  }

  private sealed class TrackingLoggerFactory : ILoggerFactory
  {
    public List<string> CreatedCategories { get; } = [];

    public bool Disposed { get; private set; }

    public void AddProvider(ILoggerProvider provider) { }

    public ILogger CreateLogger(string categoryName)
    {
      CreatedCategories.Add(categoryName);

      return NullLogger.Instance;
    }

    public void Dispose() => Disposed = true;
  }
}

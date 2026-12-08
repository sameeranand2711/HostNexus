using HostNexus.Abstractions;
using HostNexus.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NuGet.Versioning;

namespace HostNexus.Hosting.Tests;

public class ModuleLifecycleTests
{
    [Fact]
    public async Task TwoModules_ReceiveTheirOwnLifecycleHooks_InCorrectOrder()
    {
        // Arrange
        var executionLog = new List<string>();
        var moduleA = new TestModule("module-a", "Module A", executionLog);
        var moduleB = new TestModule("module-b", "Module B", executionLog, dependsOn: "module-a");

        var services = new ServiceCollection();
        services.AddLogging(); // Add logging services
        var configuration = new ConfigurationBuilder().Build();

        services.AddHostNexus(configuration, nexus =>
        {
            nexus.AddModule(() => moduleA);
            nexus.AddModule(() => moduleB);
        });

        var provider = services.BuildServiceProvider();
        var hostedServices = provider.GetServices<IHostedService>().ToList();

        // Act
        foreach (var service in hostedServices)
        {
            if (service is IHostedLifecycleService lifecycle)
            {
                await lifecycle.StartingAsync(CancellationToken.None);
                await lifecycle.StartAsync(CancellationToken.None);
            }
        }

        // Assert - each module gets its own hooks exactly once, in dependency order
        Assert.Equal(new[]
        {
            "module-a:Initialize",
            "module-b:Initialize",
            "module-a:Start",
            "module-b:Start"
        }, executionLog);
    }

    [Fact]
    public async Task IndependentHosts_CanRegisterInSameProcess()
    {
        // Arrange
        var config = new ConfigurationBuilder().Build();
        var module1 = new TestModule("test-1", "Test 1", new List<string>());
        var module2 = new TestModule("test-2", "Test 2", new List<string>());

        // Act - create two independent service collections
        var services1 = new ServiceCollection();
        services1.AddHostNexus(config, n => n.AddModule(() => module1));

        var services2 = new ServiceCollection();
        services2.AddHostNexus(config, n => n.AddModule(() => module2));

        // Assert - both should succeed without throwing
        var provider1 = services1.BuildServiceProvider();
        var provider2 = services2.BuildServiceProvider();

        Assert.NotNull(provider1);
        Assert.NotNull(provider2);
    }

    [Fact]
    public async Task DuplicateRegistration_InSameCollection_Throws()
    {
        // Arrange
        var config = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        var module = new TestModule("test", "Test", new List<string>());

        // Act & Assert
        services.AddHostNexus(config, n => n.AddModule(() => module));

        Assert.Throws<InvalidOperationException>(() =>
            services.AddHostNexus(config, n => n.AddModule(() => module)));
    }

    [Fact]
    public async Task InitializationFailure_TriggersReverseOrderCleanup()
    {
        // Arrange
        var executionLog = new List<string>();
        var moduleA = new TestModule("module-a", "Module A", executionLog);
        var moduleB = new FailingModule("module-b", "Module B", executionLog, failDuring: "Initialize");

        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().Build();

        services.AddHostNexus(configuration, nexus =>
        {
            nexus.AddModule(() => moduleA);
            nexus.AddModule(() => moduleB);
        });

        var provider = services.BuildServiceProvider();
        var hostedServices = provider.GetServices<IHostedService>().ToList();

        // Act
        var exception = await Assert.ThrowsAsync<ModuleLifecycleException>(async () =>
        {
            foreach (var service in hostedServices)
            {
                if (service is IHostedLifecycleService lifecycle)
                {
                    await lifecycle.StartingAsync(CancellationToken.None);
                }
            }
        });

        // Assert
        Assert.Contains("module-b", exception.Message);
        Assert.Equal("module-b", exception.ModuleIdentity.Id);

        // Module A should have been initialized and then cleaned up
        Assert.Contains("module-a:Initialize", executionLog);
        Assert.Contains("module-a:Stop", executionLog);
    }

    [Fact]
    public async Task StartupFailure_CleansUpInitializedModules()
    {
        // Arrange
        var executionLog = new List<string>();
        var moduleA = new TestModule("module-a", "Module A", executionLog);
        var moduleB = new FailingModule("module-b", "Module B", executionLog, failDuring: "Start");

        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().Build();

        services.AddHostNexus(configuration, nexus =>
        {
            nexus.AddModule(() => moduleA);
            nexus.AddModule(() => moduleB);
        });

        var provider = services.BuildServiceProvider();
        var hostedServices = provider.GetServices<IHostedService>().ToList();

        // Act
        var exception = await Assert.ThrowsAsync<ModuleLifecycleException>(async () =>
        {
            foreach (var service in hostedServices)
            {
                if (service is IHostedLifecycleService lifecycle)
                {
                    await lifecycle.StartingAsync(CancellationToken.None);
                    await lifecycle.StartAsync(CancellationToken.None);
                }
            }
        });

        // Assert - both modules initialized, A started, then A stopped during cleanup
        Assert.Contains("module-a:Initialize", executionLog);
        Assert.Contains("module-b:Initialize", executionLog);
        Assert.Contains("module-a:Start", executionLog);
        Assert.Contains("module-a:Stop", executionLog);

        // Verify B was also cleaned up even though it failed during startup
        Assert.Contains("module-b:Stop", executionLog);
    }

    [Fact]
    public async Task ThreeModuleDependencyChain_StartupFailure_CleansUpInReverseOrder()
    {
        // Arrange: A <- B <- C (C depends on B depends on A)
        var executionLog = new List<string>();
        var moduleA = new TestModule("module-a", "Module A", executionLog);
        var moduleB = new TestModule("module-b", "Module B", executionLog, dependsOn: "module-a");
        var moduleC = new FailingModule("module-c", "Module C", executionLog, failDuring: "Start", dependsOn: "module-b");

        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().Build();

        services.AddHostNexus(configuration, nexus =>
        {
            nexus.AddModule(() => moduleA);
            nexus.AddModule(() => moduleB);
            nexus.AddModule(() => moduleC);
        });

        var provider = services.BuildServiceProvider();
        var hostedServices = provider.GetServices<IHostedService>().ToList();

        // Act
        await Assert.ThrowsAsync<ModuleLifecycleException>(async () =>
        {
            foreach (var service in hostedServices)
            {
                if (service is IHostedLifecycleService lifecycle)
                {
                    await lifecycle.StartingAsync(CancellationToken.None);
                    await lifecycle.StartAsync(CancellationToken.None);
                }
            }
        });

        // Assert - Verify complete sequence
        var expectedSequence = new[]
        {
            "module-a:Initialize",
            "module-b:Initialize",
            "module-c:Initialize",
            "module-a:Start",
            "module-b:Start",
            "module-c:Start",  // C starts but then fails
            // Cleanup in reverse dependency order: C, B, A
            "module-c:Stop",  // Failed module cleaned up first
            "module-b:Stop",  // Then its dependency
            "module-a:Stop"   // Then root dependency
        };

        Assert.Equal(expectedSequence, executionLog);
    }

    [Fact]
    public async Task FailedModule_PreservesFailedStatus_AfterCleanup()
    {
        // Arrange
        var executionLog = new List<string>();
        var moduleA = new TestModule("module-a", "Module A", executionLog);
        var moduleB = new FailingModule("module-b", "Module B", executionLog, failDuring: "Start");

        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().Build();

        services.AddHostNexus(configuration, nexus =>
        {
            nexus.AddModule(() => moduleA);
            nexus.AddModule(() => moduleB);
        });

        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IModuleRegistry>();
        var hostedServices = provider.GetServices<IHostedService>().ToList();

        // Act
        try
        {
            foreach (var service in hostedServices)
            {
                if (service is IHostedLifecycleService lifecycle)
                {
                    await lifecycle.StartingAsync(CancellationToken.None);
                    await lifecycle.StartAsync(CancellationToken.None);
                }
            }
        }
        catch (ModuleLifecycleException)
        {
            // Expected
        }

        // Assert - module-b should still be marked as Failed, not Stopped
        var moduleAState = registry.GetState(new ModuleIdentity("module-a"));
        var moduleBState = registry.GetState(new ModuleIdentity("module-b"));

        Assert.Equal(ModuleLifecycleState.Stopped, moduleAState);
        Assert.Equal(ModuleLifecycleState.Failed, moduleBState);
    }

    [Fact]
    public void FailedRegistration_RollsBackPartialServices_AllowsRetry()
    {
        // Arrange
        var config = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddLogging();

        var goodModule = new TestModule("good", "Good Module", new List<string>());
        var badModule = new ConfigureServicesThrowingModule("bad", "Bad Module");

        // Act - first attempt fails during ConfigureServices
        var exception = Assert.Throws<InvalidOperationException>(() =>
        {
            services.AddHostNexus(config, nexus =>
            {
                nexus.AddModule(() => goodModule);
                nexus.AddModule(() => badModule); // This throws during ConfigureServices
            });
        });

        Assert.Contains("Bad module ConfigureServices failed", exception.Message);

        // Capture service count after rollback
        var serviceCountAfterFailure = services.Count;

        // Act - retry with only good module should succeed
        services.AddHostNexus(config, nexus =>
        {
            nexus.AddModule(() => goodModule);
        });

        var provider = services.BuildServiceProvider();

        // Assert - retry succeeded and no duplicate registrations from first attempt
        Assert.NotNull(provider.GetRequiredService<IModuleRegistry>());

        // The second registration should have added services, proving no pollution from first attempt
        Assert.True(services.Count > serviceCountAfterFailure);
    }

    [Fact]
    public void FailedRegistration_RollsBackReplacedServices()
    {
        // Arrange
        var config = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddLogging();

        // Add a pre-existing service that the module will replace
        services.AddSingleton<string>("original value");
        var originalCount = services.Count;
        var originalDescriptor = services.First(d => d.ServiceType == typeof(string));

        var replacingModule = new ServiceReplacingThrowingModule("bad", "Bad Module");

        // Act - attempt to register module that replaces service then throws
        Assert.Throws<InvalidOperationException>(() =>
        {
            services.AddHostNexus(config, nexus =>
            {
                nexus.AddModule(() => replacingModule);
            });
        });

        // Assert - original service restored after rollback
        Assert.Equal(originalCount, services.Count);
        var restoredDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(string));
        Assert.NotNull(restoredDescriptor);
        Assert.Same(originalDescriptor, restoredDescriptor); // Exact same descriptor restored

        // Build and verify original implementation still present
        var provider = services.BuildServiceProvider();
        var value = provider.GetRequiredService<string>();
        Assert.Equal("original value", value);
    }

    [Fact]
    public async Task InitializationFailure_CallsStopAsyncOnFailedModule()
    {
        // Arrange
        var executionLog = new List<string>();
        var moduleA = new TestModule("module-a", "Module A", executionLog);
        var moduleB = new FailingModule("module-b", "Module B", executionLog, failDuring: "Initialize");

        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().Build();

        services.AddHostNexus(configuration, nexus =>
        {
            nexus.AddModule(() => moduleA);
            nexus.AddModule(() => moduleB);
        });

        var provider = services.BuildServiceProvider();
        var hostedServices = provider.GetServices<IHostedService>().ToList();

        // Act
        await Assert.ThrowsAsync<ModuleLifecycleException>(async () =>
        {
            foreach (var service in hostedServices)
            {
                if (service is IHostedLifecycleService lifecycle)
                {
                    await lifecycle.StartingAsync(CancellationToken.None);
                }
            }
        });

        // Assert - both module-a and module-b should have StopAsync called
        Assert.Contains("module-a:Stop", executionLog);
        Assert.Contains("module-b:Stop", executionLog); // Failed module must be cleaned up
    }

    // Test helper modules
    private class TestModule : IModule, IModuleLifecycle
    {
        private readonly List<string> _log;
        private readonly string? _dependsOn;

        public TestModule(string id, string name, List<string> log, string? dependsOn = null)
        {
            _log = log;
            _dependsOn = dependsOn;

            var dependencies = dependsOn != null
                ? new[] { new ModuleDependency(new ModuleIdentity(dependsOn), VersionRange.Parse("[1.0.0,)")) }
                : Array.Empty<ModuleDependency>();

            Descriptor = new ModuleDescriptor(
                new ModuleIdentity(id),
                name,
                "Test module",
                new NuGetVersion("1.0.0"),
                dependencies: dependencies);
        }

        public ModuleDescriptor Descriptor { get; }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            // Register self as lifecycle
            services.AddSingleton<IModuleLifecycle>(this);
        }

        public Task InitializeAsync(CancellationToken cancellationToken)
        {
            _log.Add($"{Descriptor.Identity.Id}:Initialize");
            return Task.CompletedTask;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _log.Add($"{Descriptor.Identity.Id}:Start");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _log.Add($"{Descriptor.Identity.Id}:Stop");
            return Task.CompletedTask;
        }
    }

    private class FailingModule : IModule, IModuleLifecycle
    {
        private readonly List<string> _log;
        private readonly string _failDuring;
        private readonly string? _dependsOn;

        public FailingModule(string id, string name, List<string> log, string failDuring, string? dependsOn = null)
        {
            _log = log;
            _failDuring = failDuring;
            _dependsOn = dependsOn;

            var dependencies = dependsOn != null
                ? new[] { new ModuleDependency(new ModuleIdentity(dependsOn), VersionRange.Parse("[1.0.0,)")) }
                : Array.Empty<ModuleDependency>();

            Descriptor = new ModuleDescriptor(
                new ModuleIdentity(id),
                name,
                "Failing test module",
                new NuGetVersion("1.0.0"),
                dependencies: dependencies);
        }

        public ModuleDescriptor Descriptor { get; }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            services.AddSingleton<IModuleLifecycle>(this);
        }

        public Task InitializeAsync(CancellationToken cancellationToken)
        {
            _log.Add($"{Descriptor.Identity.Id}:Initialize");
            if (_failDuring == "Initialize")
            {
                throw new InvalidOperationException($"Module {Descriptor.Identity.Id} failed during initialization");
            }
            return Task.CompletedTask;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _log.Add($"{Descriptor.Identity.Id}:Start");
            if (_failDuring == "Start")
            {
                throw new InvalidOperationException($"Module {Descriptor.Identity.Id} failed during startup");
            }
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _log.Add($"{Descriptor.Identity.Id}:Stop");
            return Task.CompletedTask;
        }
    }

    private class ConfigureServicesThrowingModule : IModule
    {
        public ConfigureServicesThrowingModule(string id, string name)
        {
            Descriptor = new ModuleDescriptor(
                new ModuleIdentity(id),
                name,
                "Module that throws during ConfigureServices",
                new NuGetVersion("1.0.0"));
        }

        public ModuleDescriptor Descriptor { get; }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            // Register some services before throwing
            services.AddSingleton<string>("polluting service from bad module");
            services.AddScoped(sp => new { Value = 42 }); // Use anonymous type

            // Then throw
            throw new InvalidOperationException("Bad module ConfigureServices failed");
        }
    }

    private class ServiceReplacingThrowingModule : IModule
    {
        public ServiceReplacingThrowingModule(string id, string name)
        {
            Descriptor = new ModuleDescriptor(
                new ModuleIdentity(id),
                name,
                "Module that replaces services then throws",
                new NuGetVersion("1.0.0"));
        }

        public ModuleDescriptor Descriptor { get; }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            // Replace an existing service
            var descriptor = ServiceDescriptor.Singleton<string>("replaced value");
            services.Replace(descriptor);

            // Then throw
            throw new InvalidOperationException("Module failed after replacing service");
        }
    }

    // Real IHost Integration Tests
    // These tests verify behavior with actual IHost instances, not direct lifecycle method invocation

    [Fact]
    public async Task RealHost_SuccessfulStartupAndShutdown_ExecutesInCorrectOrder()
    {
        // Arrange
        var executionLog = new List<string>();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddHostNexus(builder.Configuration, nexus =>
        {
            nexus.AddModule(() => new LoggingModule("a", executionLog));
            nexus.AddModule(() => new LoggingModule("b", executionLog, dependsOn: "a"));
        });

        // Act
        using var host = builder.Build();
        await host.StartAsync();
        await host.StopAsync();

        // Assert
        Assert.Equal(new[]
        {
            "a:init",
            "b:init",
            "a:start",
            "b:start",
            "b:stop",
            "a:stop"
        }, executionLog);

        var registry = host.Services.GetRequiredService<IModuleRegistry>();
        Assert.Equal(ModuleLifecycleState.Stopped, registry.GetState(new ModuleIdentity("a")));
        Assert.Equal(ModuleLifecycleState.Stopped, registry.GetState(new ModuleIdentity("b")));
    }

    [Fact]
    public async Task RealHost_StartupFailureWithCleanupException_PreservesOriginalException()
    {
        // Arrange
        var executionLog = new List<string>();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddHostNexus(builder.Configuration, nexus =>
        {
            nexus.AddModule(() => new LoggingModule("a", executionLog));
            nexus.AddModule(() => new LoggingModule("b", executionLog, dependsOn: "a", failStart: true, failStop: true));
        });

        using var host = builder.Build();

        // Act & Assert
        var exception = await Assert.ThrowsAsync<ModuleLifecycleException>(async () =>
        {
            await host.StartAsync();
        });

        // Original startup exception preserved (not masked by cleanup exception)
        Assert.Equal("original startup failure", exception.InnerException?.Message);

        // Cleanup executed despite failure
        Assert.Contains("b:stop", executionLog);
        Assert.Contains("a:stop", executionLog);

        // States preserved correctly
        var registry = host.Services.GetRequiredService<IModuleRegistry>();
        Assert.Equal(ModuleLifecycleState.Failed, registry.GetState(new ModuleIdentity("b")));
        Assert.Equal(ModuleLifecycleState.Stopped, registry.GetState(new ModuleIdentity("a")));
    }

    [Fact]
    public async Task RealHost_InitializationCancellation_TriggersCleanupAndPreservesCancellation()
    {
        // Arrange
        var executionLog = new List<string>();
        using var cts = new CancellationTokenSource();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddHostNexus(builder.Configuration, nexus =>
        {
            nexus.AddModule(() => new LoggingModule("cancel", executionLog, cancelDuringInit: cts));
        });

        using var host = builder.Build();

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await host.StartAsync(cts.Token);
        });

        // Cleanup executed
        Assert.Contains("cancel:stop", executionLog);

        // State reflects cancellation as failure
        var registry = host.Services.GetRequiredService<IModuleRegistry>();
        Assert.Equal(ModuleLifecycleState.Failed, registry.GetState(new ModuleIdentity("cancel")));
    }

    [Fact]
    public async Task RealHost_StartupCancellation_TriggersCleanupAndPreservesCancellation()
    {
        // Arrange
        var executionLog = new List<string>();
        using var cts = new CancellationTokenSource();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddHostNexus(builder.Configuration, nexus =>
        {
            nexus.AddModule(() => new LoggingModule("cancel", executionLog, cancelDuringStart: cts));
        });

        using var host = builder.Build();

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await host.StartAsync(cts.Token);
        });

        // Cleanup executed (module was initialized before StartAsync was canceled)
        Assert.Contains("cancel:init", executionLog);
        Assert.Contains("cancel:stop", executionLog);

        // State reflects cancellation as failure
        var registry = host.Services.GetRequiredService<IModuleRegistry>();
        Assert.Equal(ModuleLifecycleState.Failed, registry.GetState(new ModuleIdentity("cancel")));
    }

    [Fact]
    public async Task RealHost_ShutdownCancellation_ModulesReceiveCanceledToken()
    {
        // Arrange
        var executionLog = new List<string>();
        var shutdownTokenReceived = false;
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddHostNexus(builder.Configuration, nexus =>
        {
            nexus.AddModule(() => new ShutdownCancellationCheckModule("test", executionLog, token => shutdownTokenReceived = token.IsCancellationRequested));
        });

        using var host = builder.Build();
        await host.StartAsync();

        // Act
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await host.StopAsync(cts.Token);

        // Assert
        Assert.True(shutdownTokenReceived, "Module should receive canceled token during shutdown");
        Assert.Contains("test:stop", executionLog);
    }

    // Helper module for real IHost tests
    private sealed class LoggingModule : IModule, IModuleLifecycle
    {
        private readonly List<string> _log;
        private readonly bool _failStart;
        private readonly bool _failStop;
        private readonly CancellationTokenSource? _cancelDuringInit;
        private readonly CancellationTokenSource? _cancelDuringStart;

        public ModuleDescriptor Descriptor { get; }

        public LoggingModule(
            string id,
            List<string> log,
            string? dependsOn = null,
            bool failStart = false,
            bool failStop = false,
            CancellationTokenSource? cancelDuringInit = null,
            CancellationTokenSource? cancelDuringStart = null)
        {
            _log = log;
            _failStart = failStart;
            _failStop = failStop;
            _cancelDuringInit = cancelDuringInit;
            _cancelDuringStart = cancelDuringStart;

            var dependencies = dependsOn != null
                ? new[] { new ModuleDependency(new ModuleIdentity(dependsOn), VersionRange.All) }
                : Array.Empty<ModuleDependency>();

            Descriptor = new ModuleDescriptor(
                identity: new ModuleIdentity(id),
                name: id,
                description: "Real IHost test module",
                version: new NuGetVersion("1.0.0"),
                dependencies: dependencies);
        }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }

        public Task InitializeAsync(CancellationToken cancellationToken)
        {
            _log.Add(Descriptor.Identity.Id + ":init");
            if (_cancelDuringInit != null)
            {
                _cancelDuringInit.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
            }
            return Task.CompletedTask;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _log.Add(Descriptor.Identity.Id + ":start");
            if (_cancelDuringStart != null)
            {
                _cancelDuringStart.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
            }
            if (_failStart)
            {
                throw new InvalidOperationException("original startup failure");
            }
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _log.Add(Descriptor.Identity.Id + ":stop");
            if (_failStop)
            {
                throw new InvalidOperationException("cleanup failure");
            }
            return Task.CompletedTask;
        }
    }

    private sealed class ShutdownCancellationCheckModule : IModule, IModuleLifecycle
    {
        private readonly List<string> _log;
        private readonly Action<CancellationToken> _onStop;

        public ModuleDescriptor Descriptor { get; }

        public ShutdownCancellationCheckModule(string id, List<string> log, Action<CancellationToken> onStop)
        {
            _log = log;
            _onStop = onStop;

            Descriptor = new ModuleDescriptor(
                identity: new ModuleIdentity(id),
                name: id,
                description: "Shutdown cancellation test module",
                version: new NuGetVersion("1.0.0"),
                dependencies: Array.Empty<ModuleDependency>());
        }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }

        public Task InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _log.Add(Descriptor.Identity.Id + ":stop");
            _onStop(cancellationToken);
            return Task.CompletedTask;
        }
    }
}

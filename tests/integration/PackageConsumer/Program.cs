using HostNexus.Abstractions;
using HostNexus.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NuGet.Versioning;

namespace PackageConsumer;

class Program
{
    static async Task<int> Main(string[] args)
    {
        try
        {
            Console.WriteLine("HostNexus Package Consumer Test");
            Console.WriteLine("================================\n");

            // Test 1: Normal startup and shutdown
            Console.WriteLine("Test 1: Normal startup and shutdown");
            await TestNormalStartupShutdown();
            Console.WriteLine("✓ Test 1 passed\n");

            // Test 2: Failed startup with cleanup
            Console.WriteLine("Test 2: Failed startup with cleanup");
            await TestFailedStartupCleanup();
            Console.WriteLine("✓ Test 2 passed\n");

            Console.WriteLine("All tests passed!");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Test failed: {ex.Message}");
            Console.Error.WriteLine(ex.StackTrace);
            return 1;
        }
    }

    static async Task TestNormalStartupShutdown()
    {
        GlobalCounter.Reset();
        ModuleA.Reset();
        ModuleB.Reset();

        var builder = Host.CreateApplicationBuilder();

        // Register B before A to verify dependency ordering works
        builder.Services.AddHostNexus(builder.Configuration, nexus =>
        {
            nexus.AddModule(() => new ModuleB());
            nexus.AddModule(() => new ModuleA());
        });

        var host = builder.Build();

        // Start host
        await host.StartAsync();

        // Verify initialization order: A before B
        Assert(ModuleA.InitOrder < ModuleB.InitOrder, "Module A should initialize before B");
        Assert(ModuleA.StartOrder < ModuleB.StartOrder, "Module A should start before B");

        // Verify running states
        var registry = host.Services.GetRequiredService<IModuleRegistry>();
        Assert(registry.GetState(new ModuleIdentity("module-a")) == ModuleLifecycleState.Running, "Module A should be Running");
        Assert(registry.GetState(new ModuleIdentity("module-b")) == ModuleLifecycleState.Running, "Module B should be Running");

        // Stop host
        await host.StopAsync();

        // Verify shutdown order: B before A (reverse)
        Assert(ModuleB.StopOrder < ModuleA.StopOrder, "Module B should stop before A");

        // Verify stopped states
        Assert(registry.GetState(new ModuleIdentity("module-a")) == ModuleLifecycleState.Stopped, "Module A should be Stopped");
        Assert(registry.GetState(new ModuleIdentity("module-b")) == ModuleLifecycleState.Stopped, "Module B should be Stopped");
    }

    static async Task TestFailedStartupCleanup()
    {
        // Reset counters
        GlobalCounter.Reset();
        ModuleA.Reset();
        ModuleB.Reset();
        FailingModule.Reset();

        var builder = Host.CreateApplicationBuilder();

        builder.Services.AddHostNexus(builder.Configuration, nexus =>
        {
            nexus.AddModule(() => new ModuleA());
            nexus.AddModule(() => new FailingModule());
        });

        var host = builder.Build();

        try
        {
            await host.StartAsync();
            throw new Exception("Expected StartAsync to fail");
        }
        catch (Exception ex) when (ex is not Exception expectedException || expectedException.Message == "Expected StartAsync to fail")
        {
            throw;
        }
        catch (Exception ex)
        {
            // Verify original exception is preserved in the message or inner exception
            var message = ex.Message;
            var innerMessage = ex.InnerException?.Message ?? "";
            Assert(message.Contains("Simulated startup failure") || innerMessage.Contains("Simulated startup failure"),
                   "Should preserve original exception message");
        }

        // Verify cleanup happened in reverse order
        Assert(FailingModule.StopCalled, "Failed module should have Stop called for cleanup");
        Assert(ModuleA.StopCalled, "Module A should have Stop called for cleanup");
        Assert(FailingModule.StopOrder < ModuleA.StopOrder, "Failed module should stop before A");

        // Verify final states
        var registry = host.Services.GetRequiredService<IModuleRegistry>();
        Assert(registry.GetState(new ModuleIdentity("module-a")) == ModuleLifecycleState.Stopped, "Module A should be Stopped after cleanup");
        Assert(registry.GetState(new ModuleIdentity("failing")) == ModuleLifecycleState.Failed, "Failing module should be Failed");
    }

    static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception($"Assertion failed: {message}");
        }
    }
}

// Shared global counter for all modules
static class GlobalCounter
{
    private static int _value;
    public static int Next() => Interlocked.Increment(ref _value);
    public static void Reset() => _value = 0;
}

// Test modules

class ModuleA : IModule, IModuleLifecycle
{
    public static int InitOrder;
    public static int StartOrder;
    public static int StopOrder;
    public static bool StopCalled;

    public ModuleDescriptor Descriptor { get; }

    public ModuleA()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("module-a"),
            "Module A",
            "Provider module",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] { new ProvidedCapability("service-a") });
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ServiceA>();
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        InitOrder = GlobalCounter.Next();
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        StartOrder = GlobalCounter.Next();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        StopCalled = true;
        StopOrder = GlobalCounter.Next();
        return Task.CompletedTask;
    }

    public static void Reset()
    {
        InitOrder = 0;
        StartOrder = 0;
        StopOrder = 0;
        StopCalled = false;
    }
}

class ModuleB : IModule, IModuleLifecycle
{
    public static int InitOrder;
    public static int StartOrder;
    public static int StopOrder;

    public ModuleDescriptor Descriptor { get; }

    public ModuleB()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("module-b"),
            "Module B",
            "Consumer module",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(new ModuleIdentity("module-a"), VersionRange.All) },
            requiredCapabilities: new[] { new RequiredCapability("service-a") });
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        InitOrder = GlobalCounter.Next();
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        StartOrder = GlobalCounter.Next();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        StopOrder = GlobalCounter.Next();
        return Task.CompletedTask;
    }

    public static void Reset()
    {
        InitOrder = 0;
        StartOrder = 0;
        StopOrder = 0;
    }
}

class FailingModule : IModule, IModuleLifecycle
{
    public static int StopOrder;
    public static bool StopCalled;

    public ModuleDescriptor Descriptor { get; }

    public FailingModule()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("failing"),
            "Failing Module",
            "Fails at startup",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(new ModuleIdentity("module-a"), VersionRange.All) });
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        throw new InvalidOperationException("Simulated startup failure");
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        StopCalled = true;
        StopOrder = GlobalCounter.Next();
        return Task.CompletedTask;
    }

    public static void Reset()
    {
        StopOrder = 0;
        StopCalled = false;
    }
}

class ServiceA { }

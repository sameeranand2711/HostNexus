# Testing

This guide explains how to test modules, composition, and lifecycle behavior.

---

## Unit Testing Modules

Modules are plain classes - easy to unit test without HostNexus infrastructure.

### Testing Service Registration

```csharp
using Xunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

public class CatalogModuleTests
{
    [Fact]
    public void ConfigureServices_RegistersCatalogService()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        var module = new CatalogModule();
        
        // Act
        module.ConfigureServices(services, configuration);
        var provider = services.BuildServiceProvider();
        
        // Assert
        var service = provider.GetService<ICatalogService>();
        Assert.NotNull(service);
        Assert.IsType<CatalogService>(service);
    }
}
```

---

### Testing Lifecycle Hooks

```csharp
public class DatabaseModuleTests
{
    [Fact]
    public async Task InitializeAsync_OpensConnection()
    {
        // Arrange
        var module = new DatabaseModule("Server=localhost;...");
        
        // Act
        await module.InitializeAsync(CancellationToken.None);
        
        // Assert
        Assert.True(module.IsConnected);
    }
    
    [Fact]
    public async Task StopAsync_ClosesConnection()
    {
        // Arrange
        var module = new DatabaseModule("Server=localhost;...");
        await module.InitializeAsync(CancellationToken.None);
        
        // Act
        await module.StopAsync(CancellationToken.None);
        
        // Assert
        Assert.False(module.IsConnected);
    }
    
    [Fact]
    public async Task StopAsync_HandlesPartialInitialization()
    {
        // Arrange
        var module = new DatabaseModule("Server=localhost;...");
        // Don't initialize - simulate failure during init
        
        // Act & Assert - should not throw
        await module.StopAsync(CancellationToken.None);
    }
}
```

---

### Testing Configuration Binding

```csharp
public class PaymentsModuleTests
{
    [Fact]
    public void ConfigureServices_BindsSettings()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Payments:ApiKey"] = "sk_test_123",
                ["Payments:Timeout"] = "00:00:30"
            })
            .Build();
        
        var services = new ServiceCollection();
        var module = new PaymentsModule();
        
        // Act
        module.ConfigureServices(services, config);
        var provider = services.BuildServiceProvider();
        
        // Assert
        var settings = provider.GetRequiredService<PaymentSettings>();
        Assert.Equal("sk_test_123", settings.ApiKey);
        Assert.Equal(TimeSpan.FromSeconds(30), settings.Timeout);
    }
    
    [Fact]
    public void ConfigureServices_ThrowsWhenApiKeyMissing()
    {
        // Arrange
        var config = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        var module = new PaymentsModule();
        
        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() =>
            module.ConfigureServices(services, config)
        );
        Assert.Contains("ApiKey is required", ex.Message);
    }
}
```

---

## Integration Testing with IHost

Test full module composition and lifecycle coordination.

### Basic Composition Test

```csharp
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using HostNexus.Hosting;

public class ModuleCompositionTests
{
    [Fact]
    public async Task Composition_ResolvesDependencies()
    {
        // Arrange
        var host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                services.AddHostNexus(context.Configuration, nexus =>
                {
                    nexus.AddModule(() => new CatalogModule());
                    nexus.AddModule(() => new OrdersModule());
                });
            })
            .Build();
        
        // Act
        await host.StartAsync();
        var registry = host.Services.GetRequiredService<IModuleRegistry>();
        
        // Assert
        var catalogState = registry.GetState(new ModuleIdentity("catalog"));
        var ordersState = registry.GetState(new ModuleIdentity("orders"));
        
        Assert.Equal(ModuleLifecycleState.Running, catalogState);
        Assert.Equal(ModuleLifecycleState.Running, ordersState);
        
        // Cleanup
        await host.StopAsync();
    }
}
```

---

### Testing Dependency Order

```csharp
public class DependencyOrderTests
{
    [Fact]
    public async Task Modules_InitializeInDependencyOrder()
    {
        // Arrange
        var initOrder = new List<string>();
        
        var catalogModule = new TrackingModule("catalog", initOrder);
        var ordersModule = new TrackingModule("orders", initOrder, 
            dependencies: new[] { new ModuleDependency(new ModuleIdentity("catalog"), VersionRange.All) }
        );
        
        var host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                services.AddHostNexus(context.Configuration, nexus =>
                {
                    nexus.AddModule(() => ordersModule);  // Register out of order
                    nexus.AddModule(() => catalogModule);
                });
            })
            .Build();
        
        // Act
        await host.StartAsync();
        
        // Assert - catalog should initialize before orders
        Assert.Equal(new[] { "catalog", "orders" }, initOrder);
        
        await host.StopAsync();
    }
    
    private class TrackingModule : IModule, IModuleLifecycle
    {
        private readonly List<string> _tracker;
        
        public ModuleDescriptor Descriptor { get; }
        
        public TrackingModule(string id, List<string> tracker, ModuleDependency[]? dependencies = null)
        {
            _tracker = tracker;
            Descriptor = new ModuleDescriptor(
                new ModuleIdentity(id),
                id,
                id,
                new NuGetVersion("1.0.0"),
                dependencies: dependencies ?? Array.Empty<ModuleDependency>()
            );
        }
        
        public void ConfigureServices(IServiceCollection services, IConfiguration config) { }
        
        public Task InitializeAsync(CancellationToken ct)
        {
            _tracker.Add(Descriptor.Identity.Id);
            return Task.CompletedTask;
        }
        
        public Task StartAsync(CancellationToken ct) => Task.CompletedTask;
        public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
```

---

### Testing Cleanup After Failure

```csharp
public class CleanupTests
{
    [Fact]
    public async Task FailedModule_TriggersReverseCleanup()
    {
        // Arrange
        var cleanupOrder = new List<string>();
        
        var moduleA = new CleanupTrackingModule("a", cleanupOrder, failDuringStart: false);
        var moduleB = new CleanupTrackingModule("b", cleanupOrder, failDuringStart: true);
        
        var host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                services.AddHostNexus(context.Configuration, nexus =>
                {
                    nexus.AddModule(() => moduleA);
                    nexus.AddModule(() => moduleB);
                });
            })
            .Build();
        
        // Act
        await Assert.ThrowsAsync<ModuleLifecycleException>(() => host.StartAsync());
        
        // Assert - cleanup in reverse order
        Assert.Equal(new[] { "b", "a" }, cleanupOrder);
        Assert.True(moduleA.StopWasCalled);
        Assert.True(moduleB.StopWasCalled);
    }
    
    private class CleanupTrackingModule : IModule, IModuleLifecycle
    {
        private readonly List<string> _tracker;
        private readonly bool _failDuringStart;
        
        public ModuleDescriptor Descriptor { get; }
        public bool StopWasCalled { get; private set; }
        
        public CleanupTrackingModule(string id, List<string> tracker, bool failDuringStart)
        {
            _tracker = tracker;
            _failDuringStart = failDuringStart;
            Descriptor = new ModuleDescriptor(
                new ModuleIdentity(id),
                id,
                id,
                new NuGetVersion("1.0.0")
            );
        }
        
        public void ConfigureServices(IServiceCollection services, IConfiguration config) { }
        public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
        
        public Task StartAsync(CancellationToken ct)
        {
            if (_failDuringStart)
                throw new InvalidOperationException($"Module {Descriptor.Identity.Id} failed");
            return Task.CompletedTask;
        }
        
        public Task StopAsync(CancellationToken ct)
        {
            _tracker.Add(Descriptor.Identity.Id);
            StopWasCalled = true;
            return Task.CompletedTask;
        }
    }
}
```

---

## Testing Configuration

### Test with In-Memory Configuration

```csharp
public class ConfigurationTests
{
    [Fact]
    public async Task DisabledModule_DoesNotInitialize()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:disabled-module:Enabled"] = "false"
            })
            .Build();
        
        var host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration(builder => builder.AddConfiguration(config))
            .ConfigureServices((context, services) =>
            {
                services.AddHostNexus(context.Configuration, nexus =>
                {
                    nexus.AddModule(() => new DisabledModule());
                });
            })
            .Build();
        
        // Act
        await host.StartAsync();
        var registry = host.Services.GetRequiredService<IModuleRegistry>();
        
        // Assert
        var modules = registry.GetModules();
        Assert.Empty(modules);  // Disabled module not in execution plan
        
        await host.StopAsync();
    }
}
```

---

## Testing ASP.NET Core Endpoints

Use `WebApplicationFactory` to test module endpoints.

### Setup Test Fixture

```csharp
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using HostNexus.Hosting;
using HostNexus.AspNetCore;

public class ModuleEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    
    public ModuleEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices((context, services) =>
            {
                services.AddHostNexus(context.Configuration, nexus =>
                {
                    nexus.AddModule(() => new CatalogModule());
                });
            });
        });
    }
    
    [Fact]
    public async Task CatalogEndpoint_ReturnsProducts()
    {
        // Arrange
        var client = _factory.CreateClient();
        
        // Act
        var response = await client.GetAsync("/catalog");
        
        // Assert
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("products", json);
    }
    
    [Fact]
    public async Task DiagnosticsEndpoint_ReturnsModuleStatus()
    {
        // Arrange
        var client = _factory.CreateClient();
        
        // Act
        var response = await client.GetAsync("/hostnexus/status");
        
        // Assert
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"id\":\"catalog\"", json);
        Assert.Contains("\"state\":\"Running\"", json);
    }
}
```

---

## Testing Composition Errors

### Missing Dependency

```csharp
[Fact]
public void Composition_ThrowsWhenDependencyMissing()
{
    // Arrange & Act & Assert
    var ex = Assert.Throws<ModuleCompositionException>(() =>
    {
        var host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                services.AddHostNexus(context.Configuration, nexus =>
                {
                    // OrdersModule requires CatalogModule, but it's not registered
                    nexus.AddModule(() => new OrdersModule());
                });
            })
            .Build();
    });
    
    Assert.Contains("requires 'catalog'", ex.Message);
}
```

---

### Version Conflict

```csharp
[Fact]
public void Composition_ThrowsWhenVersionMismatch()
{
    // Arrange & Act & Assert
    var ex = Assert.Throws<ModuleCompositionException>(() =>
    {
        var host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                services.AddHostNexus(context.Configuration, nexus =>
                {
                    nexus.AddModule(() => new CatalogModule(version: "2.0.0"));
                    nexus.AddModule(() => new OrdersModule(
                        requiredCatalogVersion: "[1.0.0, 2.0.0)"  // <2.0.0
                    ));
                });
            })
            .Build();
    });
    
    Assert.Contains("version constraint", ex.Message);
}
```

---

### Circular Dependency

```csharp
[Fact]
public void Composition_ThrowsOnCircularDependency()
{
    // Arrange & Act & Assert
    var ex = Assert.Throws<ModuleCompositionException>(() =>
    {
        var host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                services.AddHostNexus(context.Configuration, nexus =>
                {
                    nexus.AddModule(() => new ModuleA(dependsOn: "b"));
                    nexus.AddModule(() => new ModuleB(dependsOn: "a"));
                });
            })
            .Build();
    });
    
    Assert.Contains("Circular dependency", ex.Message);
}
```

---

## Mock Dependencies

For testing modules in isolation, mock their dependencies.

### Using Moq

```csharp
using Moq;

public class OrderServiceTests
{
    [Fact]
    public async Task CreateOrder_ValidatesProduct()
    {
        // Arrange
        var mockCatalog = new Mock<ICatalogService>();
        mockCatalog.Setup(c => c.GetProduct("prod-1"))
            .Returns(new Product("prod-1", "Laptop", 999.99m));
        
        var orderService = new OrderService(mockCatalog.Object);
        
        // Act
        var order = await orderService.CreateOrderAsync("prod-1", quantity: 2);
        
        // Assert
        Assert.NotNull(order);
        Assert.Equal("prod-1", order.ProductId);
        Assert.Equal("Laptop", order.ProductName);
        mockCatalog.Verify(c => c.GetProduct("prod-1"), Times.Once);
    }
}
```

---

## Test Helpers

Create reusable helpers for common test scenarios.

### Host Builder Helper

```csharp
public static class TestHostBuilder
{
    public static IHost CreateHostWithModules(params IModule[] modules)
    {
        return Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                services.AddHostNexus(context.Configuration, nexus =>
                {
                    foreach (var module in modules)
                    {
                        nexus.AddModule(() => module);
                    }
                });
            })
            .Build();
    }
    
    public static async Task<IHost> StartHostWithModules(params IModule[] modules)
    {
        var host = CreateHostWithModules(modules);
        await host.StartAsync();
        return host;
    }
}

// Usage
[Fact]
public async Task TestWithHelper()
{
    var host = await TestHostBuilder.StartHostWithModules(
        new CatalogModule(),
        new OrdersModule()
    );
    
    // Test...
    
    await host.StopAsync();
}
```

---

## Performance Testing

### Measure Startup Time

```csharp
[Fact]
public async Task Startup_CompletesWithinTimeout()
{
    // Arrange
    var stopwatch = Stopwatch.StartNew();
    var host = Host.CreateDefaultBuilder()
        .ConfigureServices((context, services) =>
        {
            services.AddHostNexus(context.Configuration, nexus =>
            {
                nexus.AddModule(() => new CatalogModule());
                nexus.AddModule(() => new OrdersModule());
            });
        })
        .Build();
    
    // Act
    await host.StartAsync();
    stopwatch.Stop();
    
    // Assert
    Assert.True(stopwatch.ElapsedMilliseconds < 5000, 
        $"Startup took {stopwatch.ElapsedMilliseconds}ms, expected <5000ms");
    
    await host.StopAsync();
}
```

---

## Best Practices

### ✅ DO

- Test modules in isolation first (unit tests)
- Test composition with IHost (integration tests)
- Test cleanup after failures
- Test configuration binding
- Mock external dependencies
- Verify dependency order
- Test disabled modules
- Test endpoint responses

### ❌ DON'T

- Rely on global state between tests
- Skip cleanup (always call `host.StopAsync()`)
- Hardcode delays (use proper synchronization)
- Test multiple concerns in one test
- Ignore exception types (assert specific exceptions)

---

## Example Test Project Structure

```
MyApp.Tests/
├── Unit/
│   ├── Modules/
│   │   ├── CatalogModuleTests.cs
│   │   ├── OrdersModuleTests.cs
│   │   └── PaymentsModuleTests.cs
│   └── Services/
│       ├── CatalogServiceTests.cs
│       └── OrderServiceTests.cs
├── Integration/
│   ├── CompositionTests.cs
│   ├── DependencyOrderTests.cs
│   ├── CleanupTests.cs
│   └── ConfigurationTests.cs
├── Endpoints/
│   ├── CatalogEndpointTests.cs
│   └── DiagnosticsEndpointTests.cs
└── Helpers/
    └── TestHostBuilder.cs
```

---

## Next Steps

- **[Error Handling](ERROR_HANDLING.md)** - Test error scenarios
- **[Module Contract](MODULE_CONTRACT.md)** - Understand contract requirements
- **[Known Limitations](KNOWN_LIMITATIONS.md)** - Current limitations

---

**Back to:** [Error Handling](ERROR_HANDLING.md) | [README](../README.md)

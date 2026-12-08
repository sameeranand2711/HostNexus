# HostNexus

**A modular composition framework for .NET applications with dependency-ordered initialization, lifecycle management, and graceful cleanup.**

[![.NET](https://img.shields.io/badge/.NET-10.0-blue.svg)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)
[![Status](https://img.shields.io/badge/status-RC2-yellow.svg)](https://github.com/yourusername/hostnexus)

---

## What is HostNexus?

HostNexus helps you build **maintainable, modular .NET applications** by providing:

✅ **Automatic dependency resolution** - Modules declare dependencies using semantic versioning; HostNexus resolves and orders them  
✅ **Lifecycle coordination** - Initialize, start, and stop modules in the correct order with automatic cleanup  
✅ **Graceful error handling** - Failed modules trigger reverse-order cleanup of initialized dependencies  
✅ **ASP.NET Core integration** - Modules contribute endpoints, services, and configuration seamlessly  
✅ **Testability** - Clear module boundaries make unit and integration testing straightforward  

**Perfect for:** Modular monoliths, microservices, plugin architectures, and applications with complex startup/shutdown requirements.

---

## Quick Start

### Installation

```bash
dotnet add package HostNexus.Hosting
dotnet add package HostNexus.AspNetCore  # For ASP.NET Core applications
```

### Your First Module

```csharp
using HostNexus.Abstractions;
using HostNexus.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using NuGet.Versioning;

public class CatalogModule : IModule, IModuleLifecycle, IEndpointContributor
{
    public ModuleDescriptor Descriptor { get; }

    public CatalogModule()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("catalog"),
            "Catalog Module",
            "Manages product catalog",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] { new ProvidedCapability("catalog-service") }
        );
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ICatalogService, CatalogService>();
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Catalog] Initializing...");
        // Allocate resources (database connections, caches, etc.)
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Catalog] Starting...");
        // Start background workers, listeners, etc.
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Catalog] Stopping...");
        // Release resources, stop workers
        return Task.CompletedTask;
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/catalog", (ICatalogService catalog) =>
        {
            return Results.Ok(catalog.GetProducts());
        });
    }
}
```

### Register and Run

```csharp
using HostNexus.Hosting;
using HostNexus.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Register modules
builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    nexus.AddModule(() => new CatalogModule());
    nexus.AddModule(() => new OrdersModule()); // Depends on CatalogModule
});

var app = builder.Build();

// Map module endpoints
app.MapHostNexusModules();
app.MapHostNexusDiagnostics(); // /hostnexus/status

app.Run();
```

**Output:**
```
[Catalog] Initializing...
[Catalog] Starting...
[Orders] Initializing...
[Orders] Starting...
info: Now listening on: http://localhost:5000
```

When you press Ctrl+C:
```
[Orders] Stopping...
[Catalog] Stopping...
```

Notice the **reverse cleanup order** - dependent modules stop before their dependencies.

---

## Core Concepts

### Modules

A **module** is a cohesive unit of functionality that:
- Declares its identity, version, and dependencies
- Registers services in the DI container
- Implements lifecycle hooks (Initialize → Start → Stop)
- Optionally contributes HTTP endpoints

```csharp
public class PaymentsModule : IModule, IModuleLifecycle
{
    public ModuleDescriptor Descriptor { get; }
    
    public PaymentsModule()
    {
        Descriptor = new ModuleDescriptor(
            identity: new ModuleIdentity("payments"),
            name: "Payments Module",
            description: "Payment processing",
            version: new NuGetVersion("2.1.0"),
            dependencies: new[] {
                new ModuleDependency(
                    new ModuleIdentity("database"),
                    VersionRange.Parse("[1.0.0, 2.0.0)") // SemVer range
                )
            },
            requiredCapabilities: new[] {
                new RequiredCapability("persistent-storage")
            }
        );
    }
    
    // ... ConfigureServices, lifecycle hooks ...
}
```

### Lifecycle Phases

HostNexus orchestrates modules through three phases:

1. **Initialize** - Allocate resources (connections, caches, etc.)
2. **Start** - Begin active work (background tasks, listeners)
3. **Stop** - Release resources and stop work

**Key guarantees:**
- Dependencies initialize before dependents
- Cleanup happens in **reverse order**
- Failed modules trigger automatic cleanup
- Each module's `StopAsync` is always called after `InitializeAsync`, even on failure

### Dependencies

Modules declare dependencies using **semantic versioning**:

```csharp
dependencies: new[] {
    new ModuleDependency(
        new ModuleIdentity("auth"),
        VersionRange.Parse("[1.0.0, 2.0.0)") // ≥1.0.0, <2.0.0
    )
}
```

HostNexus resolves the dependency graph and ensures:
- All dependencies are present
- Version constraints are satisfied
- No circular dependencies
- Initialization order respects dependencies

### Capabilities

Modules can **provide** and **require** capabilities for loose coupling:

```csharp
// Provider
providedCapabilities: new[] {
    new ProvidedCapability("storage")
}

// Consumer
requiredCapabilities: new[] {
    new RequiredCapability("storage")
}
```

The consumer doesn't need to know *which* module provides storage, only that *some* module does.

---

## Library Components

HostNexus is split into focused packages:

### 1. **HostNexus.Abstractions**
Core interfaces and types that define the module contract.

**Key Types:**
- `IModule` - Module registration interface
- `IModuleLifecycle` - Lifecycle hooks (Initialize/Start/Stop)
- `ModuleDescriptor` - Module identity, version, dependencies, capabilities
- `ModuleIdentity` - Unique module identifier
- `ModuleDependency` - Dependency with version range
- `ProvidedCapability` / `RequiredCapability` - Capability contracts

**When to use:** Reference this package when building reusable module libraries that don't need hosting logic.

---

### 2. **HostNexus.Core**
Composition planning and dependency resolution engine.

**Key Components:**
- `CompositionPlanner` - Resolves dependencies and determines execution order
- `CompositionPlan` - Topologically sorted module initialization order
- `ModuleCompositionException` - Thrown when dependencies cannot be satisfied

**What it does:**
- Validates all dependencies are present
- Checks semantic version constraints
- Detects circular dependencies
- Produces a safe execution order

**When to use:** Automatically included via HostNexus.Hosting; rarely referenced directly.

---

### 3. **HostNexus.Hosting**
Lifecycle coordination and .NET Generic Host integration.

**Key Components:**
- `HostNexusBuilder` - Fluent API for module registration
- `ModuleLifecycleCoordinator` - Orchestrates Initialize/Start/Stop
- `IModuleRegistry` - Query module state at runtime
- `IModuleInstanceProvider` - Access module instances (internal)

**What it does:**
- Registers modules with the DI container
- Coordinates lifecycle phases in dependency order
- Handles errors and triggers cleanup
- Integrates with `IHostedLifecycleService`

**How to use:**
```csharp
builder.Services.AddHostNexus(config, nexus =>
{
    nexus.AddModule<MyModule>();
    nexus.AddModule(() => new ConfiguredModule(settings));
});
```

**When to use:** This is the core package for any HostNexus application.

---

### 4. **HostNexus.AspNetCore**
ASP.NET Core integration for endpoint contribution.

**Key Components:**
- `IEndpointContributor` - Interface for modules that expose HTTP endpoints
- `MapHostNexusModules()` - Maps all module endpoints
- `MapHostNexusDiagnostics()` - Exposes module health/status endpoint

**What it does:**
- Allows modules to contribute routes without touching `Program.cs`
- Provides built-in diagnostics endpoint showing module states
- Ensures only enabled modules expose endpoints

**How to use:**
```csharp
public class ApiModule : IModule, IEndpointContributor
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/health", () => Results.Ok("Healthy"));
    }
}

// In Program.cs
app.MapHostNexusModules();
app.MapHostNexusDiagnostics("/hostnexus/status");
```

**When to use:** For web applications where modules need to expose HTTP endpoints.

---

## Configuration

### Enabling/Disabling Modules

Control which modules run via `appsettings.json`:

```json
{
  "HostNexus": {
    "Modules": {
      "payments": {
        "Enabled": true,
        "Mode": "Embedded"
      },
      "analytics": {
        "Enabled": false
      }
    }
  }
}
```

**Disabled modules:**
- Are not initialized
- Do not expose endpoints
- Do not appear in the execution plan

---

### Module-Specific Configuration

Modules can read their own configuration:

```csharp
public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    var settings = configuration
        .GetSection("Payments")
        .Get<PaymentSettings>();
    
    services.AddSingleton(settings);
}
```

```json
{
  "Payments": {
    "ApiKey": "sk_test_...",
    "Timeout": "00:00:30"
  }
}
```

---

## Runtime Diagnostics

Query module state at runtime:

```csharp
public class HealthCheckModule : IModule, IEndpointContributor
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health", (IModuleRegistry registry) =>
        {
            var modules = registry.GetModules()
                .Select(id => new {
                    Id = id.Id,
                    State = registry.GetState(id).ToString(),
                    Version = registry.GetDescriptor(id)?.Version.ToString()
                });
            
            return Results.Ok(modules);
        });
    }
}
```

**Module States:**
- `Registered` - Added to composition, not yet initialized
- `Initialized` - InitializeAsync completed
- `Running` - StartAsync completed
- `Stopping` - StopAsync in progress
- `Stopped` - StopAsync completed or cleanup finished
- `Failed` - Lifecycle method threw an exception

---

## Error Handling

### Automatic Cleanup

If a module fails during initialization or startup:

1. HostNexus catches the exception
2. All **already-initialized** modules receive `StopAsync` in **reverse order**
3. Original exception is wrapped in `ModuleLifecycleException` with module identity

```csharp
try
{
    await host.StartAsync();
}
catch (ModuleLifecycleException ex)
{
    Console.WriteLine($"Module {ex.ModuleIdentity.Id} failed during {ex.Phase}");
    Console.WriteLine($"Reason: {ex.InnerException?.Message}");
}
```

### Cleanup Guarantees

**HostNexus guarantees:**
- Every module that reached `InitializeAsync` will receive `StopAsync`
- Cleanup continues even if one module's `StopAsync` throws
- Failed modules are marked `Failed`, not `Stopped`
- Original exception is preserved, not masked by cleanup errors

**Module contract:**
Modules must handle `StopAsync` after **partial initialization**:

```csharp
private DbConnection? _connection;
private BackgroundWorker? _worker;

public async Task InitializeAsync(CancellationToken ct)
{
    _connection = new DbConnection();
    await _connection.OpenAsync(ct);
    
    // If this throws, StopAsync still called with _connection open
    await RunMigrationsAsync(ct);
}

public async Task StopAsync(CancellationToken ct)
{
    // Handle partial state
    if (_worker != null)
    {
        await _worker.StopAsync(ct);
        _worker = null;
    }
    
    if (_connection != null)
    {
        await _connection.DisposeAsync();
        _connection = null;
    }
}
```

---

## Testing

### Unit Testing Modules

Modules are plain classes - easy to unit test:

```csharp
[Fact]
public async Task CatalogModule_Initialize_LoadsProducts()
{
    // Arrange
    var module = new CatalogModule();
    
    // Act
    await module.InitializeAsync(CancellationToken.None);
    
    // Assert
    var products = module.GetProducts();
    Assert.NotEmpty(products);
}
```

### Integration Testing

Test module composition with `IHost`:

```csharp
[Fact]
public async Task ModuleComposition_ResolvesDependencies()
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
    Assert.Equal(ModuleLifecycleState.Running, 
        registry.GetState(new ModuleIdentity("catalog")));
    Assert.Equal(ModuleLifecycleState.Running, 
        registry.GetState(new ModuleIdentity("orders")));
    
    await host.StopAsync();
}
```

### Testing Cleanup

Verify modules clean up correctly on failure:

```csharp
[Fact]
public async Task FailedModule_TriggersCleanup()
{
    var module = new TestModule(failDuringStart: true);
    var host = CreateHostWithModule(module);
    
    await Assert.ThrowsAsync<ModuleLifecycleException>(
        () => host.StartAsync()
    );
    
    Assert.True(module.StopAsyncWasCalled);
}
```

---

## Known Limitations (v1.0)

### 1. Module Lifecycle Pattern

**Supported:** Lifecycle hooks on the module instance itself.

```csharp
public class MyModule : IModule, IModuleLifecycle
{
    // Lifecycle hooks called on THIS instance ✅
    public Task InitializeAsync(CancellationToken ct) { }
}
```

**Not supported:** DI-registered `IModuleLifecycle` implementations.

```csharp
// This does NOT work ❌
services.AddScoped<IModuleLifecycle, MyModuleLifecycle>();
```

**Workaround:** Inject dependencies into module constructor and implement lifecycle on the module.

---

### 2. Remote Availability Probing

**Status:** API defined, but not implemented in v1.0.

```csharp
// Defined but not functional in v1.0 ❌
"AvailabilityPolicy": "RequiredAtStartup"
"ProbeTimeoutMs": 5000
"Endpoint": "http://remote-module:5000"
```

**What happens:** Setting these values throws `ModuleCompositionException` telling you to use `RegistrationOnly` or wait for v1.1.0.

**Workaround:** Implement external health checks before starting the host.

**Planned for:** v1.1.0

---

### 3. Capability Filtering

**Status:** Basic capability matching works; filters are not supported.

```csharp
// Works ✅
requiredCapabilities: new[] {
    new RequiredCapability("storage")
}

// Defined but throws exception in v1.0 ❌
requiredCapabilities: new[] {
    new RequiredCapability("storage", filters: new Dictionary<string, string> {
        { "region", "us-east-1" }
    })
}
```

**Workaround:** Use unique capability IDs per variant (e.g., `"storage-s3"`, `"storage-azure"`).

**Planned for:** v1.1.0

---

### 4. Standalone Service Hosting

**Status:** Only `Embedded` and `RemoteConsumer` modes are implemented.

```csharp
// Works ✅
"Mode": "Embedded"
"Mode": "RemoteConsumer"

// Defined but throws exception in v1.0 ❌
"Mode": "StandaloneService"
```

**Workaround:** Run modules in separate processes manually.

**Planned for:** v1.2.0

---

## Module Contract Summary

**Module authors must:**

✅ Implement `IModuleLifecycle` on the module instance (not via DI)  
✅ Handle `StopAsync` after partial initialization or failed startup  
✅ Cooperate with cancellation by checking `CancellationToken`  
✅ Avoid calling dependencies during shutdown (may already be stopped)  
✅ Not throw from `ConfigureServices` after mutating services  

**HostNexus guarantees:**

✅ Initialization in dependency order  
✅ Cleanup in reverse dependency order  
✅ All touched modules receive `StopAsync` during cleanup  
✅ Cleanup continues even if individual modules fail  
✅ Cancellation preserved as `OperationCanceledException`  
✅ Original exception preserved after cleanup failures  
✅ Failed module state not overwritten by successful cleanup  

📖 **Full details:** See [MODULE_CONTRACT.md](MODULE_CONTRACT.md) and [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md)

---

## Examples

Explore the working sample application in [`samples/HostNexus.Example/`](samples/HostNexus.Example/):

- **CatalogModule** - Product catalog with GET endpoints
- **OrdersModule** - Order management depending on CatalogModule
- **Lifecycle demonstration** - Resource allocation, cleanup, and error handling
- **README with curl examples** - How to test endpoints and failure scenarios

```bash
cd samples/HostNexus.Example
dotnet run
curl http://localhost:5150/catalog
curl -X POST http://localhost:5150/orders \
  -H "Content-Type: application/json" \
  -d '{"productId":"prod-1","quantity":2}'
```

---

## Comparison to Alternatives

| Feature | HostNexus | MediatR | Autofac Modules | .NET Generic Host |
|---------|-----------|---------|-----------------|-------------------|
| Dependency resolution | ✅ Semantic versioning | ❌ | ❌ | ❌ |
| Lifecycle coordination | ✅ Ordered | ❌ | ❌ | ✅ Unordered |
| Automatic cleanup | ✅ Reverse order | ❌ | ❌ | ✅ Best-effort |
| Capability discovery | ✅ | ❌ | ❌ | ❌ |
| Partial-state cleanup | ✅ Guaranteed | ❌ | ❌ | ⚠️ Manual |
| Configuration binding | ✅ | ❌ | ✅ | ✅ |
| ASP.NET Core integration | ✅ | ❌ | ❌ | ✅ |
| Module versioning | ✅ SemVer | ❌ | ❌ | ❌ |

**Key differentiator:** HostNexus provides **guaranteed cleanup order** and **automatic error recovery** that other frameworks don't offer.

---

## Roadmap

### v1.1.0 (Planned)
- [ ] Remote availability probing
- [ ] Capability filtering
- [ ] Health checks integration

### v1.2.0 (Planned)
- [ ] Standalone service hosting
- [ ] Remote module communication patterns
- [ ] Metrics and telemetry

### Future
- [ ] Dynamic module loading (hot-reload)
- [ ] Module versioning and upgrades
- [ ] Visual composition graph

---

## Contributing

Contributions are welcome! Please:

1. Open an issue to discuss your idea
2. Fork the repository
3. Create a feature branch
4. Write tests for your changes
5. Submit a pull request

---

## License

MIT License - see [LICENSE](LICENSE) for details.

---

## Support

- **Documentation:** [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md) | [MODULE_CONTRACT.md](MODULE_CONTRACT.md)
- **Issues:** [GitHub Issues](https://github.com/yourusername/hostnexus/issues)
- **Samples:** [`samples/HostNexus.Example/`](samples/HostNexus.Example/)

---

**Built with ❤️ for modular .NET applications**

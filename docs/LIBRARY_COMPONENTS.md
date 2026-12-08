# Library Components

HostNexus is split into four focused NuGet packages. This guide explains what each package does and when to use it.

---

## Package Overview

| Package | Purpose | When to Use |
|---------|---------|-------------|
| **HostNexus.Abstractions** | Core interfaces and contracts | Building reusable module libraries |
| **HostNexus.Core** | Composition planning and dependency resolution | Automatically included via Hosting |
| **HostNexus.Hosting** | Lifecycle coordination and .NET Generic Host integration | Every HostNexus application |
| **HostNexus.AspNetCore** | ASP.NET Core integration for HTTP endpoints | Web applications |

---

## 1. HostNexus.Abstractions

**Core interfaces and types that define the module contract.**

### Installation

```bash
dotnet add package HostNexus.Abstractions
```

### Key Types

#### `IModule`
Marks a class as a HostNexus module and provides its descriptor.

```csharp
public interface IModule
{
    ModuleDescriptor Descriptor { get; }
    void ConfigureServices(IServiceCollection services, IConfiguration configuration);
}
```

#### `IModuleLifecycle`
Optional interface for modules that need lifecycle hooks.

```csharp
public interface IModuleLifecycle
{
    Task InitializeAsync(CancellationToken cancellationToken);
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}
```

#### `ModuleDescriptor`
Describes a module's identity, version, dependencies, and capabilities.

```csharp
public class ModuleDescriptor
{
    public ModuleIdentity Identity { get; }
    public string Name { get; }
    public string Description { get; }
    public NuGetVersion Version { get; }
    public IReadOnlyList<ModuleDependency> Dependencies { get; }
    public IReadOnlyList<RequiredCapability> RequiredCapabilities { get; }
    public IReadOnlyList<ProvidedCapability> ProvidedCapabilities { get; }
}
```

#### `ModuleIdentity`
Unique identifier for a module.

```csharp
public class ModuleIdentity
{
    public string Id { get; }
    
    public ModuleIdentity(string id)
    {
        // Must be lowercase alphanumeric with hyphens
        Id = id;
    }
}
```

#### `ModuleDependency`
Declares a dependency on another module with version constraints.

```csharp
public class ModuleDependency
{
    public ModuleIdentity TargetModule { get; }
    public VersionRange VersionConstraint { get; }
    
    public ModuleDependency(ModuleIdentity target, VersionRange constraint)
    {
        TargetModule = target;
        VersionConstraint = constraint;
    }
}
```

#### `ProvidedCapability` / `RequiredCapability`
Capability contracts for loose coupling.

```csharp
public class ProvidedCapability
{
    public string CapabilityId { get; }
    
    public ProvidedCapability(string capabilityId)
    {
        CapabilityId = capabilityId;
    }
}

public class RequiredCapability
{
    public string CapabilityId { get; }
    
    public RequiredCapability(string capabilityId)
    {
        CapabilityId = capabilityId;
    }
}
```

### When to Use

✅ **Building reusable module libraries** that don't need hosting logic  
✅ **Defining shared interfaces** for cross-module communication  
✅ **Creating test modules** without pulling in hosting infrastructure

### Example: Reusable Module Library

```csharp
// MyCompany.Modules.Payments.csproj
// Only references HostNexus.Abstractions

using HostNexus.Abstractions;
using NuGet.Versioning;

namespace MyCompany.Modules.Payments;

public class PaymentsModule : IModule, IModuleLifecycle
{
    public ModuleDescriptor Descriptor { get; }
    
    public PaymentsModule()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("payments"),
            "Payments Module",
            "Payment processing",
            new NuGetVersion("1.0.0")
        );
    }
    
    public void ConfigureServices(IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<IPaymentService, StripePaymentService>();
    }
    
    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
    public Task StartAsync(CancellationToken ct) => Task.CompletedTask;
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
```

---

## 2. HostNexus.Core

**Composition planning and dependency resolution engine.**

### Installation

```bash
dotnet add package HostNexus.Core
```

**Note:** Automatically included when you install `HostNexus.Hosting`. Rarely referenced directly.

### Key Components

#### `CompositionPlanner`
Resolves dependencies and determines safe execution order.

```csharp
public class CompositionPlanner
{
    public CompositionPlan CreatePlan(IEnumerable<ModuleRegistration> registrations);
}
```

#### `CompositionPlan`
Contains the validated, topologically-sorted module execution order.

```csharp
public class CompositionPlan
{
    public IReadOnlyList<ModuleIdentity> ExecutionOrder { get; }
    public IReadOnlyDictionary<ModuleIdentity, ModuleDescriptor> Descriptors { get; }
}
```

#### `ModuleCompositionException`
Thrown when composition fails (missing dependencies, version conflicts, circular dependencies).

```csharp
public class ModuleCompositionException : Exception
{
    public string? ModuleId { get; }
    public CompositionFailureReason Reason { get; }
}
```

### What It Does

1. **Validates dependencies are present**
   ```
   Error: Module 'orders' requires 'catalog' but it is not registered
   ```

2. **Checks semantic version constraints**
   ```
   Error: Module 'orders' requires catalog [1.0.0, 2.0.0) but found 2.1.0
   ```

3. **Detects circular dependencies**
   ```
   Error: Circular dependency detected: auth → user → audit → auth
   ```

4. **Produces topological order**
   ```
   Execution order: [database, auth, catalog, orders]
   ```

### When to Use

⚠️ **Rarely used directly** - HostNexus.Hosting calls this automatically.

✅ **Custom hosting scenarios** where you're not using `IHost`  
✅ **Build-time validation** of module composition  
✅ **Tooling** that analyzes module graphs

### Example: Direct Usage

```csharp
using HostNexus.Core;

var registrations = new List<ModuleRegistration>
{
    new(new CatalogModule(), enabled: true),
    new(new OrdersModule(), enabled: true)
};

var planner = new CompositionPlanner();
var plan = planner.CreatePlan(registrations);

Console.WriteLine("Execution order:");
foreach (var identity in plan.ExecutionOrder)
{
    Console.WriteLine($"  - {identity.Id}");
}
```

---

## 3. HostNexus.Hosting

**Lifecycle coordination and .NET Generic Host integration.**

### Installation

```bash
dotnet add package HostNexus.Hosting
```

### Key Components

#### `HostNexusBuilder`
Fluent API for registering modules.

```csharp
public sealed class HostNexusBuilder
{
    public HostNexusBuilder AddModule<TModule>() where TModule : IModule, new();
    public HostNexusBuilder AddModule(Func<IModule> moduleFactory);
}
```

#### `ModuleLifecycleCoordinator`
Orchestrates Initialize/Start/Stop phases in dependency order.

```csharp
// Internal - runs as IHostedLifecycleService
internal class ModuleLifecycleCoordinator : IHostedLifecycleService
{
    public Task StartAsync(CancellationToken cancellationToken);
    public Task StopAsync(CancellationToken cancellationToken);
}
```

#### `IModuleRegistry`
Query module state at runtime.

```csharp
public interface IModuleRegistry
{
    IReadOnlyList<ModuleIdentity> GetModules();
    ModuleLifecycleState GetState(ModuleIdentity identity);
    ModuleDescriptor? GetDescriptor(ModuleIdentity identity);
    HostingMode GetHostingMode(ModuleIdentity identity);
}
```

#### `ModuleLifecycleState`
Enum representing module states.

```csharp
public enum ModuleLifecycleState
{
    Registered,
    Initialized,
    Running,
    Stopping,
    Stopped,
    Failed
}
```

### What It Does

✅ Registers modules with the DI container  
✅ Coordinates lifecycle phases in dependency order  
✅ Handles errors and triggers automatic cleanup  
✅ Integrates with `IHostedLifecycleService` for .NET Generic Host  
✅ Provides runtime introspection via `IModuleRegistry`

### How to Use

```csharp
using HostNexus.Hosting;

var builder = WebApplication.CreateBuilder(args);

// Register HostNexus and modules
builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    // Register module by type
    nexus.AddModule<CatalogModule>();
    
    // Register module with factory
    nexus.AddModule(() => new ConfiguredModule(settings));
});

var app = builder.Build();
app.Run();
```

### Configuration Support

Control modules via `appsettings.json`:

```json
{
  "HostNexus": {
    "Modules": {
      "catalog": {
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

### Runtime Introspection

```csharp
app.MapGet("/health", (IModuleRegistry registry) =>
{
    var modules = registry.GetModules()
        .Select(id => new {
            Id = id.Id,
            State = registry.GetState(id).ToString(),
            Version = registry.GetDescriptor(id)?.Version.ToString()
        });
    
    return Results.Ok(modules);
});
```

### When to Use

✅ **Every HostNexus application** - this is the core hosting package  
✅ **Console applications** with `Host.CreateDefaultBuilder()`  
✅ **Worker services** with `BackgroundService`  
✅ **ASP.NET Core applications** (combine with HostNexus.AspNetCore)

---

## 4. HostNexus.AspNetCore

**ASP.NET Core integration for HTTP endpoint contribution.**

### Installation

```bash
dotnet add package HostNexus.AspNetCore
```

### Key Components

#### `IEndpointContributor`
Interface for modules that expose HTTP endpoints.

```csharp
public interface IEndpointContributor
{
    void MapEndpoints(IEndpointRouteBuilder endpoints);
}
```

#### `MapHostNexusModules()`
Extension method that maps all module endpoints.

```csharp
public static IEndpointRouteBuilder MapHostNexusModules(
    this IEndpointRouteBuilder endpoints)
```

#### `MapHostNexusDiagnostics()`
Exposes built-in module health/status endpoint.

```csharp
public static IEndpointRouteBuilder MapHostNexusDiagnostics(
    this IEndpointRouteBuilder endpoints, 
    string pattern = "/hostnexus/status")
```

### What It Does

✅ Allows modules to contribute routes without touching `Program.cs`  
✅ Provides built-in diagnostics endpoint showing module states  
✅ Ensures only enabled modules expose endpoints  
✅ Integrates with minimal APIs and MVC

### How to Use

#### Module with Endpoints

```csharp
using HostNexus.AspNetCore;

public class ApiModule : IModule, IEndpointContributor
{
    public ModuleDescriptor Descriptor { get; }
    
    public ApiModule()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("api"),
            "API Module",
            "REST API endpoints",
            new NuGetVersion("1.0.0")
        );
    }
    
    public void ConfigureServices(IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<IProductService, ProductService>();
    }
    
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/products", (IProductService products) =>
        {
            return Results.Ok(products.GetAll());
        });
        
        endpoints.MapPost("/api/products", (Product product, IProductService products) =>
        {
            var created = products.Create(product);
            return Results.Created($"/api/products/{created.Id}", created);
        });
        
        endpoints.MapDelete("/api/products/{id}", (string id, IProductService products) =>
        {
            products.Delete(id);
            return Results.NoContent();
        });
    }
}
```

#### Program.cs

```csharp
using HostNexus.Hosting;
using HostNexus.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    nexus.AddModule(() => new ApiModule());
});

var app = builder.Build();

// Map all module endpoints
app.MapHostNexusModules();

// Optional: diagnostics endpoint
app.MapHostNexusDiagnostics("/hostnexus/status");

app.Run();
```

#### Test Endpoints

```bash
curl http://localhost:5000/api/products
curl http://localhost:5000/hostnexus/status
```

**Diagnostics response:**
```json
{
  "modules": [
    {
      "id": "api",
      "state": "Running",
      "mode": "Embedded",
      "version": "1.0.0"
    }
  ]
}
```

### When to Use

✅ **Web applications** where modules need to expose HTTP endpoints  
✅ **REST APIs** built with minimal APIs  
✅ **MVC applications** that want modular route registration  
✅ **Microservices** with health check requirements

### Benefits

✅ **Separation of concerns** - modules own their routes  
✅ **No Program.cs changes** - add new modules without touching startup code  
✅ **Automatic discovery** - all enabled modules' endpoints are mapped  
✅ **Built-in diagnostics** - health check endpoint included

---

## Package Dependencies

```
HostNexus.AspNetCore
  └─ HostNexus.Hosting
       └─ HostNexus.Core
            └─ HostNexus.Abstractions
```

**When you install:**
- `HostNexus.Abstractions` → Only abstractions
- `HostNexus.Core` → Abstractions + Core
- `HostNexus.Hosting` → Abstractions + Core + Hosting
- `HostNexus.AspNetCore` → All packages

---

## Choosing the Right Package

| Scenario | Package(s) Needed |
|----------|------------------|
| Building a reusable module library | `HostNexus.Abstractions` |
| Console application with modules | `HostNexus.Hosting` |
| Worker service with modules | `HostNexus.Hosting` |
| ASP.NET Core web application | `HostNexus.Hosting` + `HostNexus.AspNetCore` |
| REST API with modular endpoints | `HostNexus.Hosting` + `HostNexus.AspNetCore` |
| Custom composition validation | `HostNexus.Core` |

---

## Next Steps

- **[Configuration](CONFIGURATION.md)** - Configure modules
- **[Error Handling](ERROR_HANDLING.md)** - Handle failures
- **[Testing](TESTING.md)** - Test your modules

---

**Back to:** [Core Concepts](CORE_CONCEPTS.md) | [README](../README.md)

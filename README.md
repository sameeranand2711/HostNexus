# HostNexus

HostNexus is a lightweight framework for composing modular .NET applications with dependency-aware lifecycle management and flexible hosting modes.

**Status:** Release Candidate 2 (v1.0.0-rc.2) - Core functionality verified with real IHost integration tests. See [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md) and [MODULE_CONTRACT.md](MODULE_CONTRACT.md) for details.

## Overview

HostNexus helps you build modular monoliths and microservices by providing:

- **Dependency-aware composition**: Modules declare dependencies using semantic versioning ranges, and HostNexus resolves and orders them automatically
- **Lifecycle coordination**: Initialize, start, and stop modules in dependency order with proper error handling and cleanup
- **Capability-based discovery**: Modules can provide and consume capabilities (basic support; filtering planned for v1.1.0)
- **Flexible hosting**: Support for embedded and remote consumer modes (standalone service hosting planned for v1.2.0)
- **ASP.NET Core integration**: First-class support for endpoint mapping and diagnostics

**⚠️ Important:** Remote availability probing and capability filtering are defined in the API but not yet functional. See [Known Limitations](KNOWN_LIMITATIONS.md) for workarounds.

## Installation

Install the main package:

```bash
dotnet add package HostNexus
```

Or install individual packages:

```bash
dotnet add package HostNexus.Abstractions
dotnet add package HostNexus.Core
dotnet add package HostNexus.Hosting
dotnet add package HostNexus.AspNetCore
```

## Quick Start

### 1. Define a Module

```csharp
using HostNexus.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NuGet.Versioning;

public class PaymentsModule : IModule
{
    public ModuleDescriptor Descriptor => new ModuleDescriptor(
        identity: new ModuleIdentity("payments"),
        name: "Payments Module",
        description: "Handles payment processing",
        version: new NuGetVersion("1.0.0"),
        dependencies: new[]
        {
            new ModuleDependency(
                new ModuleIdentity("identity"),
                VersionRange.Parse("[1.0.0,2.0.0)"))
        },
        providedCapabilities: new[]
        {
            new ProvidedCapability("payment-processing")
        });

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPaymentService, PaymentService>();
    }
}
```

### 2. Register Modules with HostNexus

```csharp
using HostNexus.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    nexus.AddModule<IdentityModule>();
    nexus.AddModule<PaymentsModule>();
    nexus.AddModule<WalletModule>();
});

var app = builder.Build();
```

### 3. Map Module Endpoints (ASP.NET Core)

```csharp
using HostNexus.AspNetCore;

app.MapHostNexusModules();
app.MapHostNexusDiagnostics("/status");

app.Run();
```

## Core Concepts

### Module Descriptor

A `ModuleDescriptor` defines a module's identity, version, dependencies, and capabilities:

```csharp
var descriptor = new ModuleDescriptor(
    identity: new ModuleIdentity("my-module"),
    name: "My Module",
    description: "Description of the module",
    version: new NuGetVersion("1.0.0"),
    dependencies: new[]
    {
        new ModuleDependency(
            new ModuleIdentity("dependency-module"),
            VersionRange.Parse("[1.0.0,2.0.0)"),
            isOptional: false)
    },
    providedCapabilities: new[]
    {
        new ProvidedCapability("my-capability")
    },
    requiredCapabilities: new[]
    {
        new RequiredCapability("other-capability", isOptional: false)
    },
    supportedHostingModes: new HashSet<HostingMode>
    {
        HostingMode.Embedded,
        HostingMode.StandaloneService
    });
```

### Dependencies

Modules can declare dependencies on other modules with semantic versioning constraints:

```csharp
new ModuleDependency(
    dependsOn: new ModuleIdentity("auth-module"),
    versionRange: VersionRange.Parse("[1.0.0,2.0.0)"),  // 1.x compatible
    isOptional: false)
```

HostNexus validates dependencies at startup and ensures modules are initialized in the correct order.

### Capabilities

Capabilities enable loose coupling between modules:

**Provider:**
```csharp
providedCapabilities: new[]
{
    new ProvidedCapability("payment-processing", new Dictionary<string, string>
    {
        { "provider", "stripe" },
        { "version", "2023-10" }
    })
}
```

**Consumer:**
```csharp
requiredCapabilities: new[]
{
    new RequiredCapability("payment-processing", isOptional: false)
}
```

### Hosting Modes

HostNexus supports three hosting modes:

1. **Embedded**: Module runs in-process (default)
2. **StandaloneService**: Module runs in its own host
3. **RemoteConsumer**: Client for a remotely hosted module

```csharp
supportedHostingModes: new HashSet<HostingMode>
{
    HostingMode.Embedded,
    HostingMode.StandaloneService
}
```

### Lifecycle Management

Modules can implement `IModuleLifecycle` for custom startup/shutdown logic:

```csharp
public class MyModule : IModule, IModuleLifecycle
{
    public ModuleDescriptor Descriptor { get; }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IModuleLifecycle>(this);
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        // Run initialization logic
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Start the module
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        // Stop the module gracefully
        return Task.CompletedTask;
    }
}
```

Lifecycle phases execute in dependency order:
- **Initialize**: Prepare resources, validate configuration
- **Start**: Bring module to ready state
- **Stop**: Graceful shutdown (reverse dependency order)

### ASP.NET Core Integration

Modules can contribute endpoints by implementing `IEndpointContributor`:

```csharp
public class PaymentsModule : IModule, IEndpointContributor
{
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IEndpointContributor>(this);
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/payments/charge", async (ChargeRequest request) =>
        {
            // Handle payment
            return Results.Ok();
        });
    }
}
```

Then map all module endpoints:

```csharp
app.MapHostNexusModules();
```

### Configuration

Configure modules via `appsettings.json`:

```json
{
  "HostNexus": {
    "Modules": {
      "payments": {
        "Enabled": true,
        "Mode": "Embedded"
      },
      "notifications": {
        "Enabled": false
      },
      "analytics": {
        "Enabled": true,
        "Mode": "Remote",
        "Endpoint": "https://analytics.example.com",
        "AvailabilityPolicy": "RequiredAtStartup",
        "ProbeTimeoutMs": 5000
      }
    }
  }
}
```

**Configuration Options:**
- `Enabled`: Enable/disable the module
- `Mode`: Hosting mode (`Embedded`, `StandaloneService`, `Remote`)
- `Endpoint`: Remote endpoint URL (for remote consumers)
- `AvailabilityPolicy`: Remote availability check (`RegistrationOnly`, `RequiredAtStartup`, `MonitorOnly`)
- `ProbeTimeoutMs`: Availability probe timeout

### Diagnostics

HostNexus provides a diagnostics endpoint showing module status:

```csharp
app.MapHostNexusDiagnostics("/hostnexus/status");
```

**GET /hostnexus/status** returns:

```json
{
  "modules": [
    {
      "id": "identity",
      "state": "Running",
      "mode": "Embedded",
      "version": "1.0.0"
    },
    {
      "id": "payments",
      "state": "Running",
      "mode": "Embedded",
      "version": "1.0.0"
    }
  ]
}
```

### Module Registry

Access module runtime information via `IModuleRegistry`:

```csharp
public class MyService
{
    private readonly IModuleRegistry _registry;

    public MyService(IModuleRegistry registry)
    {
        _registry = registry;
    }

    public void CheckModuleStatus()
    {
        var identity = new ModuleIdentity("payments");
        var state = _registry.GetState(identity);
        var descriptor = _registry.GetDescriptor(identity);
        var mode = _registry.GetHostingMode(identity);
    }
}
```

## Architecture

HostNexus is organized into four packages:

### HostNexus.Abstractions

Public contracts and descriptors:
- `IModule`: Module registration contract
- `IModuleLifecycle`: Lifecycle hooks
- `ModuleDescriptor`: Module metadata
- `ModuleIdentity`: Unique module identifier
- `ModuleDependency`: Dependency declaration
- `ProvidedCapability` / `RequiredCapability`: Capability contracts
- Exception types

### HostNexus.Core

Composition planning and validation:
- `CompositionPlanner`: Dependency resolution and topological sorting
- `CompositionPlan`: Immutable execution plan
- Dependency validation
- Capability resolution
- Cycle detection

### HostNexus.Hosting

Runtime coordination and DI integration:
- `HostNexusBuilder`: Fluent module registration
- `ModuleLifecycleCoordinator`: Lifecycle orchestration
- `ModuleRegistry`: Runtime module state
- Configuration binding
- Error handling and cleanup

### HostNexus.AspNetCore

Web integration:
- `IEndpointContributor`: Endpoint mapping contract
- `MapHostNexusModules()`: Automatic endpoint registration
- `MapHostNexusDiagnostics()`: Status endpoint

## Error Handling

HostNexus provides structured error handling:

**ModuleCompositionException**: Thrown during composition planning for:
- Duplicate module identities
- Missing required dependencies
- Version conflicts
- Circular dependencies
- Unsupported hosting modes
- Missing required capabilities

**ModuleLifecycleException**: Thrown during lifecycle transitions for:
- Initialization failures
- Startup failures
- Module-specific errors

Failed module startup triggers automatic cleanup:
1. Already-started modules are stopped in reverse order
2. The host terminates to prevent partial startup

## Best Practices

### Module Design

1. **Keep modules focused**: Each module should have a single responsibility
2. **Use capabilities for cross-cutting concerns**: Authentication, logging, caching
3. **Version carefully**: Use semantic versioning and test compatibility
4. **Fail fast**: Validate configuration and dependencies during initialization
5. **Clean shutdown**: Release resources in `StopAsync`

### Dependency Management

1. **Minimize dependencies**: Prefer capabilities over direct module dependencies
2. **Use version ranges**: Allow compatible updates (`[1.0.0,2.0.0)`)
3. **Mark optional dependencies**: Use `isOptional: true` for non-critical dependencies
4. **Avoid cycles**: Design modules to prevent circular dependencies

### Configuration

1. **Use strongly-typed options**: Bind configuration to POCOs
2. **Validate early**: Check configuration during `InitializeAsync`
3. **Provide defaults**: Make modules work out-of-the-box
4. **Document settings**: Include configuration examples in module docs

### Testing

1. **Unit test modules in isolation**: Mock dependencies
2. **Integration test composition**: Verify module interactions
3. **Test failure scenarios**: Missing dependencies, version conflicts
4. **Test lifecycle**: Verify initialization and shutdown

## Comparison to Alternatives

| Feature | HostNexus | MediatR | Autofac Modules | .NET Generic Host |
|---------|-----------|---------|-----------------|-------------------|
| Dependency resolution | ✓ Semantic versioning | ✗ | ✗ | ✗ |
| Lifecycle coordination | ✓ Ordered | ✗ | ✗ | ✓ Unordered |
| Capability discovery | ✓ | ✗ | ✗ | ✗ |
| Flexible hosting | ✓ | ✗ | ✗ | ✗ |
| Configuration binding | ✓ | ✗ | ✓ | ✓ |
| ASP.NET Core integration | ✓ | ✗ | ✗ | ✓ |

## Roadmap

- [ ] Health checks integration
- [ ] Metrics and telemetry
- [ ] Dynamic module loading
- [ ] Remote module communication patterns
- [ ] Module versioning and hot-reload
- [ ] Visual composition graph

## License

MIT

## Contributing

Contributions are welcome! Please open an issue or pull request.

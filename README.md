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

## Quick Example

```csharp
// 1. Define a module
public class CatalogModule : IModule, IModuleLifecycle, IEndpointContributor
{
    public ModuleDescriptor Descriptor { get; }

    public CatalogModule()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("catalog"),
            "Catalog Module",
            "Product catalog management",
            new NuGetVersion("1.0.0")
        );
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<ICatalogService, CatalogService>();
    }

    public Task InitializeAsync(CancellationToken ct)
    {
        Console.WriteLine("[Catalog] Initializing...");
        // Allocate resources
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken ct)
    {
        Console.WriteLine("[Catalog] Starting...");
        // Begin active work
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        Console.WriteLine("[Catalog] Stopping...");
        // Release resources
        return Task.CompletedTask;
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/catalog", (ICatalogService catalog) =>
            Results.Ok(catalog.GetProducts())
        );
    }
}

// 2. Register and run
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    nexus.AddModule(() => new CatalogModule());
    nexus.AddModule(() => new OrdersModule()); // Depends on CatalogModule
});

var app = builder.Build();

app.MapHostNexusModules();
app.MapHostNexusDiagnostics(); // /hostnexus/status

app.Run();
```

**Console output:**
```
[Catalog] Initializing...
[Catalog] Starting...
[Orders] Initializing...
[Orders] Starting...
info: Now listening on: http://localhost:5000
```

**On shutdown (Ctrl+C) - automatic reverse cleanup:**
```
[Orders] Stopping...
[Catalog] Stopping...
```

---

## Installation

```bash
dotnet add package HostNexus.Hosting
dotnet add package HostNexus.AspNetCore  # For ASP.NET Core applications
```

---

## Documentation

📖 **[Getting Started](docs/GETTING_STARTED.md)** - Your first module in 5 minutes  
📖 **[Core Concepts](docs/CORE_CONCEPTS.md)** - Modules, lifecycle, dependencies, and capabilities  
📖 **[Library Components](docs/LIBRARY_COMPONENTS.md)** - Understanding each package  
📖 **[Configuration](docs/CONFIGURATION.md)** - Configure modules via appsettings.json  
📖 **[Error Handling](docs/ERROR_HANDLING.md)** - Automatic cleanup and error recovery  
📖 **[Testing](docs/TESTING.md)** - Unit and integration testing guide  

**Reference:**
- [Known Limitations](docs/KNOWN_LIMITATIONS.md) - Current v1.0 limitations
- [Module Contract](docs/MODULE_CONTRACT.md) - Detailed contract specification

---

## Key Features

### Dependency-Aware Composition

Modules declare dependencies with semantic versioning:

```csharp
dependencies: new[] {
    new ModuleDependency(
        new ModuleIdentity("database"),
        VersionRange.Parse("[1.0.0, 2.0.0)")  // ≥1.0.0, <2.0.0
    )
}
```

HostNexus automatically:
- ✅ Validates all dependencies are present
- ✅ Checks version constraints
- ✅ Detects circular dependencies
- ✅ Produces safe execution order

---

### Lifecycle Coordination

Three distinct phases with guaranteed ordering:

**1. Initialize** - Allocate resources (connections, caches)  
**2. Start** - Begin active work (background tasks, listeners)  
**3. Stop** - Release resources in **reverse dependency order**

```csharp
public class DatabaseModule : IModule, IModuleLifecycle
{
    private DbConnection? _connection;
    
    public async Task InitializeAsync(CancellationToken ct)
    {
        _connection = new DbConnection();
        await _connection.OpenAsync(ct);
    }
    
    public Task StartAsync(CancellationToken ct)
    {
        // Dependencies are initialized; safe to use them
        return Task.CompletedTask;
    }
    
    public async Task StopAsync(CancellationToken ct)
    {
        // Always called, even if StartAsync failed
        if (_connection != null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
}
```

---

### Automatic Error Recovery

If a module fails, HostNexus automatically:
1. Catches the exception
2. Calls `StopAsync` on all initialized modules in reverse order
3. Wraps the original exception with module context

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

---

### Capability-Based Discovery

Loose coupling through capabilities:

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

Switch implementations without changing consumers:
- S3StorageModule → AzureStorageModule
- TestStorageModule for testing

---

### ASP.NET Core Integration

Modules contribute endpoints without touching `Program.cs`:

```csharp
public class ApiModule : IModule, IEndpointContributor
{
    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/products", (IProductService products) =>
            Results.Ok(products.GetAll())
        );
    }
}

// In Program.cs - discovers all module endpoints
app.MapHostNexusModules();
app.MapHostNexusDiagnostics("/hostnexus/status");
```

---

## Package Overview

| Package | Purpose |
|---------|---------|
| **HostNexus.Abstractions** | Core interfaces and contracts |
| **HostNexus.Core** | Composition planning and dependency resolution |
| **HostNexus.Hosting** | Lifecycle coordination and .NET Generic Host integration |
| **HostNexus.AspNetCore** | ASP.NET Core endpoint contribution |

[📖 Detailed component guide](docs/LIBRARY_COMPONENTS.md)

---

## Configuration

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

[📖 Full configuration guide](docs/CONFIGURATION.md)

---

## Examples

Explore the working sample in [`samples/HostNexus.Example/`](samples/HostNexus.Example/):

- **CatalogModule** - Product catalog with GET endpoints
- **OrdersModule** - Order management depending on CatalogModule
- **Lifecycle demonstration** - Resource allocation and cleanup
- **README with curl examples** - Test endpoints and failure scenarios

```bash
cd samples/HostNexus.Example
dotnet run
curl http://localhost:5150/catalog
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
| ASP.NET Core integration | ✅ | ❌ | ❌ | ✅ |
| Module versioning | ✅ SemVer | ❌ | ❌ | ❌ |

**Key differentiator:** HostNexus provides **guaranteed cleanup order** and **automatic error recovery** that other frameworks don't offer.

---

## Known Limitations (v1.0)

HostNexus v1.0 has three planned limitations:

1. **Module lifecycle pattern** - Lifecycle hooks must be on the module instance (not via DI)
2. **Remote availability probing** - API defined but not implemented (planned v1.1)
3. **Capability filtering** - Basic matching works; filters not supported (planned v1.1)
4. **Standalone service hosting** - Only Embedded and RemoteConsumer modes (planned v1.2)

Each limitation has documented workarounds. [📖 Full details](docs/KNOWN_LIMITATIONS.md)

---

## Roadmap

### v1.1.0 (Planned)
- Remote availability probing
- Capability filtering
- Health checks integration

### v1.2.0 (Planned)
- Standalone service hosting
- Remote module communication patterns
- Metrics and telemetry

### Future
- Dynamic module loading (hot-reload)
- Module versioning and upgrades
- Visual composition graph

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

- **Documentation:** [docs/](docs/)
- **Issues:** [GitHub Issues](https://github.com/yourusername/hostnexus/issues)
- **Samples:** [samples/HostNexus.Example/](samples/HostNexus.Example/)

---

**Built with ❤️ for modular .NET applications**

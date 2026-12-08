# Core Concepts

This guide explains the fundamental concepts of HostNexus: modules, lifecycle phases, dependencies, and capabilities.

---

## Modules

A **module** is a cohesive unit of functionality that encapsulates:
- Identity and version information
- Service registrations
- Lifecycle hooks (initialization, startup, cleanup)
- Dependencies on other modules
- Capabilities it provides or requires

### Module Structure

```csharp
public class PaymentsModule : IModule, IModuleLifecycle
{
    public ModuleDescriptor Descriptor { get; }
    
    public PaymentsModule()
    {
        // Define module identity and metadata
        Descriptor = new ModuleDescriptor(
            identity: new ModuleIdentity("payments"),
            name: "Payments Module",
            description: "Payment processing",
            version: new NuGetVersion("2.1.0"),
            dependencies: new[] {
                new ModuleDependency(
                    new ModuleIdentity("database"),
                    VersionRange.Parse("[1.0.0, 2.0.0)")
                )
            },
            requiredCapabilities: new[] {
                new RequiredCapability("persistent-storage")
            },
            providedCapabilities: new[] {
                new ProvidedCapability("payment-processing")
            }
        );
    }
    
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // Register services in DI container
        services.AddScoped<IPaymentService, PaymentService>();
    }
    
    // Lifecycle hooks
    public Task InitializeAsync(CancellationToken cancellationToken) { }
    public Task StartAsync(CancellationToken cancellationToken) { }
    public Task StopAsync(CancellationToken cancellationToken) { }
}
```

---

## Lifecycle Phases

HostNexus orchestrates modules through three distinct phases:

### 1. Initialize Phase

**Purpose:** Allocate resources needed for the module to function.

**Examples:**
- Open database connections
- Load configuration from files
- Initialize caches
- Allocate memory buffers

**Guarantees:**
- Runs in dependency order (dependencies first)
- Receives cancellation token for cooperative shutdown
- Runs before any module's `StartAsync`

```csharp
public async Task InitializeAsync(CancellationToken cancellationToken)
{
    Console.WriteLine("[Database] Opening connection...");
    
    _connection = new DbConnection(_connectionString);
    await _connection.OpenAsync(cancellationToken);
    
    await _connection.RunMigrationsAsync(cancellationToken);
}
```

---

### 2. Start Phase

**Purpose:** Begin active work (background tasks, listeners, workers).

**Examples:**
- Start background processing workers
- Begin listening on network ports
- Subscribe to message queues
- Start scheduled jobs

**Guarantees:**
- Runs after all modules have initialized
- Runs in dependency order
- Module can safely use services from dependencies

```csharp
public Task StartAsync(CancellationToken cancellationToken)
{
    Console.WriteLine("[Processor] Starting background worker...");
    
    _worker = new BackgroundWorker(_connection);
    _worker.Start();
    
    return Task.CompletedTask;
}
```

---

### 3. Stop Phase

**Purpose:** Release resources and stop active work.

**Examples:**
- Stop background workers
- Close network connections
- Dispose database connections
- Flush caches to disk

**Guarantees:**
- Runs in **reverse dependency order** (dependents stop first)
- Always called after `InitializeAsync`, even if startup failed
- Must handle partial initialization state
- Must not throw (or cleanup continues anyway)

```csharp
public async Task StopAsync(CancellationToken cancellationToken)
{
    Console.WriteLine("[Processor] Stopping...");
    
    // Handle partial state - worker may be null
    if (_worker != null)
    {
        await _worker.StopAsync(cancellationToken);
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

## Dependencies

Modules declare dependencies on other modules using **semantic versioning**.

### Declaring Dependencies

```csharp
dependencies: new[] {
    new ModuleDependency(
        new ModuleIdentity("auth"),
        VersionRange.Parse("[1.0.0, 2.0.0)")  // ≥1.0.0, <2.0.0
    ),
    new ModuleDependency(
        new ModuleIdentity("database"),
        VersionRange.Parse("1.5.*")           // 1.5.0 to 1.5.∞
    )
}
```

### Semantic Versioning Ranges

| Range Pattern | Meaning | Example Matches |
|--------------|---------|-----------------|
| `[1.0.0, 2.0.0)` | ≥1.0.0, <2.0.0 | 1.0.0, 1.5.3, 1.9.9 |
| `[1.5.0, )` | ≥1.5.0 | 1.5.0, 2.0.0, 10.0.0 |
| `1.5.*` | 1.5.x | 1.5.0, 1.5.1, 1.5.99 |
| `*` or omitted | Any version | All versions |

### Dependency Resolution

HostNexus automatically:

✅ **Validates all dependencies are present**
```
Error: Module 'orders' requires 'catalog' but it is not registered
```

✅ **Checks version constraints**
```
Error: Module 'orders' requires catalog [1.0.0, 2.0.0) but found 2.1.0
```

✅ **Detects circular dependencies**
```
Error: Circular dependency detected: A → B → C → A
```

✅ **Produces safe execution order**
```
Execution order: [database, auth, catalog, orders]
```

---

## Capabilities

Capabilities enable **loose coupling** - modules can require functionality without knowing which specific module provides it.

### Providing Capabilities

A module declares what it provides:

```csharp
providedCapabilities: new[] {
    new ProvidedCapability("storage"),
    new ProvidedCapability("caching")
}
```

### Requiring Capabilities

A module declares what it needs:

```csharp
requiredCapabilities: new[] {
    new RequiredCapability("storage"),
    new RequiredCapability("messaging")
}
```

### Why Use Capabilities?

**Without capabilities (tight coupling):**
```csharp
// OrdersModule explicitly depends on S3StorageModule
dependencies: new[] {
    new ModuleDependency(new ModuleIdentity("s3-storage"), VersionRange.All)
}
```

❌ Switching from S3 to Azure requires changing OrdersModule code  
❌ Testing requires the real S3StorageModule

**With capabilities (loose coupling):**
```csharp
// OrdersModule just needs "storage", doesn't care which
requiredCapabilities: new[] {
    new RequiredCapability("storage")
}
```

✅ Switch from S3StorageModule to AzureStorageModule without changing OrdersModule  
✅ Test with TestStorageModule that provides "storage"  
✅ Run multiple storage modules simultaneously

### Example: Storage Abstraction

```csharp
// S3 Storage Module
public class S3StorageModule : IModule
{
    public S3StorageModule()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("s3-storage"),
            "S3 Storage",
            "AWS S3 storage provider",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] {
                new ProvidedCapability("storage")
            }
        );
    }
    
    public void ConfigureServices(IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<IStorageService, S3StorageService>();
    }
}

// Azure Storage Module (alternative implementation)
public class AzureStorageModule : IModule
{
    public AzureStorageModule()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("azure-storage"),
            "Azure Storage",
            "Azure Blob storage provider",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] {
                new ProvidedCapability("storage")
            }
        );
    }
    
    public void ConfigureServices(IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<IStorageService, AzureBlobStorageService>();
    }
}

// Consumer Module (doesn't care which storage is used)
public class ReportsModule : IModule
{
    public ReportsModule()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("reports"),
            "Reports",
            "Report generation",
            new NuGetVersion("1.0.0"),
            requiredCapabilities: new[] {
                new RequiredCapability("storage")
            }
        );
    }
    
    public void ConfigureServices(IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<IReportService, ReportService>();
    }
}
```

**Switch storage providers by registration:**

```csharp
// Development: use S3
nexus.AddModule(() => new S3StorageModule());
nexus.AddModule(() => new ReportsModule());

// Production: use Azure
nexus.AddModule(() => new AzureStorageModule());
nexus.AddModule(() => new ReportsModule()); // Same code, different provider
```

---

## Module States

Modules transition through these states during their lifecycle:

| State | Description |
|-------|-------------|
| `Registered` | Module added to composition, not yet initialized |
| `Initialized` | `InitializeAsync()` completed successfully |
| `Running` | `StartAsync()` completed successfully |
| `Stopping` | `StopAsync()` in progress |
| `Stopped` | `StopAsync()` completed or cleanup finished |
| `Failed` | Lifecycle method threw an exception |

**Query state at runtime:**

```csharp
var registry = serviceProvider.GetRequiredService<IModuleRegistry>();
var state = registry.GetState(new ModuleIdentity("payments"));

if (state == ModuleLifecycleState.Running)
{
    // Module is healthy and active
}
```

---

## Best Practices

### ✅ DO

- Keep modules focused on a single domain
- Declare all dependencies explicitly
- Use capabilities for plugin architectures
- Handle partial state in `StopAsync`
- Check cancellation tokens
- Make lifecycle methods idempotent

### ❌ DON'T

- Call dependency services during `StopAsync` (they may be stopped)
- Throw from `StopAsync` (prevents other cleanup)
- Perform long-running work in `ConfigureServices`
- Mutate shared state during initialization
- Rely on initialization order within the same phase

---

## Next Steps

- **[Library Components](LIBRARY_COMPONENTS.md)** - Understand each package
- **[Configuration](CONFIGURATION.md)** - Configure modules
- **[Error Handling](ERROR_HANDLING.md)** - Handle failures gracefully
- **[Testing](TESTING.md)** - Test your modules

---

**Back to:** [Getting Started](GETTING_STARTED.md) | [README](../README.md)

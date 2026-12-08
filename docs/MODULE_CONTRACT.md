# HostNexus Module Contract

This document defines the contract that modules must honor when implementing `IModule` and `IModuleLifecycle`.

## Module Lifecycle Pattern

**Supported in v1.0:** Lifecycle hooks execute on the module instance itself.

```csharp
public class PaymentsModule : IModule, IModuleLifecycle
{
    public ModuleDescriptor Descriptor { get; }
    
    public void ConfigureServices(IServiceCollection services, IConfiguration config) { }
    
    // Lifecycle hooks called on THIS instance
    public Task InitializeAsync(CancellationToken cancellationToken) { }
    public Task StartAsync(CancellationToken cancellationToken) { }
    public Task StopAsync(CancellationToken cancellationToken) { }
}
```

**Not supported:** DI-registered `IModuleLifecycle` implementations are silently ignored. See [KNOWN_LIMITATIONS.md](KNOWN_LIMITATIONS.md).

---

## Partial-State Cleanup Contract

### StopAsync Must Handle Incomplete Initialization

`StopAsync` may be called in these scenarios:

1. **After successful startup** - Clean shutdown
2. **After partial initialization** - `InitializeAsync` threw before completing
3. **After failed startup** - `StartAsync` threw after `InitializeAsync` succeeded

**Contract:** Modules must safely clean up resources even when initialization or startup was incomplete.

**Example:**

```csharp
public class DatabaseModule : IModule, IModuleLifecycle
{
    private DbConnection? _connection;
    private bool _migrationRan;

    public async Task InitializeAsync(CancellationToken ct)
    {
        _connection = new DbConnection(connectionString);
        await _connection.OpenAsync(ct);
        
        // If migration throws, _connection is open but _migrationRan is false
        await RunMigrationsAsync(ct);
        _migrationRan = true;
    }

    public async Task StopAsync(CancellationToken ct)
    {
        // Must handle: connection open but migrations not run
        if (_connection != null)
        {
            if (_migrationRan)
            {
                // Maybe rollback or checkpoint
            }
            
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
}
```

**When cleanup runs:**
- After any `InitializeAsync` or `StartAsync` exception
- Module receives `StopAsync` even if it threw
- Other modules cleaned up in reverse dependency order

---

## Cancellation Semantics

### Supplied Cancellation Token

HostNexus respects the cancellation token passed to `IHostedLifecycleService.StartingAsync(CancellationToken)`.

**When cancellation is requested:**
1. Module receives `OperationCanceledException` 
2. HostNexus performs cleanup (all modules receive `StopAsync`)
3. **Original `OperationCanceledException` is preserved** (not wrapped in `ModuleLifecycleException`)

**Contract:** Callers can distinguish cancellation from application faults:

```csharp
try
{
    await host.StartAsync(cts.Token);
}
catch (OperationCanceledException)
{
    // Startup was canceled - expected
}
catch (ModuleLifecycleException ex)
{
    // Startup failed due to application fault
}
```

### Module Cooperation Required

Cancellation requires module cooperation:

```csharp
public async Task InitializeAsync(CancellationToken cancellationToken)
{
    // Check cancellation periodically
    cancellationToken.ThrowIfCancellationRequested();
    
    await LongRunningOperation(cancellationToken); // Pass token through
    
    cancellationToken.ThrowIfCancellationRequested();
}
```

**What HostNexus does NOT do:**
- Forcibly terminate non-cooperative modules
- Implement timeouts (use `CancellationTokenSource` with timeout)
- Guarantee immediate cancellation

**What modules must do:**
- Check `cancellationToken.IsCancellationRequested` regularly
- Pass token to async operations
- Throw `OperationCanceledException` when canceled

---

## Dependency Order Guarantees

### Initialization

Modules initialize in dependency order:
- Dependencies initialize before dependents
- Topologically sorted (A ← B ← C means A, then B, then C)

### Startup

Modules start in the same order as initialization.

### Cleanup

Modules stop in **reverse** dependency order:
- Dependents stop before dependencies
- C stops, then B stops, then A stops
- Ensures dependents don't call dependencies during shutdown

**Contract:** Modules can safely access their dependencies during initialization and startup. During shutdown, avoid calling dependencies (they may already be stopped).

---

## Error Handling

### Module Exceptions

**During InitializeAsync/StartAsync:**
- Exception wrapped in `ModuleLifecycleException` with module identity and phase
- Inner exception contains original error
- Cleanup triggered for all touched modules

**During StopAsync:**
- Exception logged but does not stop other modules' cleanup
- Module state set to `Failed`
- Other modules still receive `StopAsync` in reverse order

### Cleanup Exceptions

If a module's `StopAsync` throws during cleanup:
- Error logged
- Module marked `Failed`
- **Other modules still cleaned up** (failure does not cascade)
- Original startup exception preserved

**Contract:** Cleanup continues even if individual modules fail. Original failure cause is not masked by cleanup errors.

---

## Configuration

### ConfigureServices

Called once during registration, before lifecycle hooks.

**Contract:**
- Register services needed by this module
- **Do not start background work** (use `InitializeAsync`)
- **Do not access other modules** (dependencies not initialized yet)
- If this throws, registration rolls back completely

### Configuration Object

Modules receive `IConfiguration` in `ConfigureServices`:

```csharp
public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    var settings = configuration.GetSection("Payments").Get<PaymentSettings>();
    services.AddSingleton(settings);
}
```

**Contract:**
- Configuration is read-only
- Changes after registration are not reflected
- Modules should use `IOptions<T>` pattern for reloadable config

---

## Module State

Modules do not control their own state. HostNexus tracks state in `IModuleRegistry`:

```csharp
public enum ModuleLifecycleState
{
    Registered,    // After AddModule, before InitializeAsync
    Initialized,   // After InitializeAsync succeeds
    Starting,      // During StartAsync
    Running,       // After StartAsync succeeds
    Stopping,      // During StopAsync
    Stopped,       // After StopAsync succeeds or after cleanup
    Failed         // After any lifecycle method throws
}
```

**Contract:**
- Modules query state via `IModuleRegistry.GetState(identity)`
- Modules do not set their own state
- `Failed` state preserved after cleanup (not overwritten to `Stopped`)

---

## Summary

**Module authors must:**

1. ✅ Implement `IModuleLifecycle` on the module instance (not via DI)
2. ✅ Handle `StopAsync` after partial initialization or failed startup
3. ✅ Cooperate with cancellation by checking token and passing it through
4. ✅ Avoid calling dependencies during shutdown (may already be stopped)
5. ✅ Not throw from `ConfigureServices` after mutating services (rollback is by descriptor, not by effect)

**HostNexus guarantees:**

1. ✅ Initialization in dependency order
2. ✅ Cleanup in reverse dependency order
3. ✅ All touched modules receive `StopAsync` during cleanup
4. ✅ Cleanup continues even if individual modules fail
5. ✅ Cancellation preserved as `OperationCanceledException`
6. ✅ Original exception preserved after cleanup failures
7. ✅ Failed module state not overwritten by successful cleanup

---

## Example: Complete Module

```csharp
public class CompleteExampleModule : IModule, IModuleLifecycle
{
    private readonly ILogger<CompleteExampleModule> _logger;
    private DbConnection? _connection;
    private BackgroundWorker? _worker;
    
    public ModuleDescriptor Descriptor { get; } = new ModuleDescriptor(
        new ModuleIdentity("example"),
        "Example Module",
        "Demonstrates complete contract",
        new NuGetVersion("1.0.0"),
        dependencies: new[] {
            new ModuleDependency(new ModuleIdentity("database"), VersionRange.Parse("[1.0.0,)"))
        }
    );
    
    public CompleteExampleModule(ILogger<CompleteExampleModule> logger)
    {
        _logger = logger;
    }
    
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // Register services - do NOT start background work here
        services.AddScoped<IExampleService, ExampleService>();
    }
    
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        // Check cancellation before long operations
        cancellationToken.ThrowIfCancellationRequested();
        
        // Allocate resources
        _connection = new DbConnection();
        await _connection.OpenAsync(cancellationToken);
        
        // If this throws, StopAsync still called with _connection open
        await _connection.InitializeSchemaAsync(cancellationToken);
    }
    
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        // Start background work
        _worker = new BackgroundWorker(_connection);
        await _worker.StartAsync(cancellationToken);
    }
    
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        // Handle partial state - worker may be null, connection may be open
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
        
        // Do NOT throw - would prevent other modules from cleaning up
    }
}
```

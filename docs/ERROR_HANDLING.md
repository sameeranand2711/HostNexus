# Error Handling and Cleanup

This guide explains how HostNexus handles errors during module initialization, startup, and shutdown, plus how to write robust cleanup code.

---

## Automatic Cleanup

HostNexus guarantees that **every module that reached `InitializeAsync` will receive `StopAsync`**, even if:
- Initialization fails partway through
- Startup fails
- Another module fails
- The application is shutting down due to cancellation

### Cleanup Flow Example

```csharp
// Registration order
nexus.AddModule(() => new DatabaseModule());   // 1
nexus.AddModule(() => new AuthModule());       // 2
nexus.AddModule(() => new ApiModule());        // 3 - Fails here
nexus.AddModule(() => new AnalyticsModule());  // 4 - Never started
```

**What happens if ApiModule fails during `StartAsync`:**

1. DatabaseModule: `InitializeAsync()` ✅ → `StartAsync()` ✅
2. AuthModule: `InitializeAsync()` ✅ → `StartAsync()` ✅
3. ApiModule: `InitializeAsync()` ✅ → `StartAsync()` ❌ **FAILS**
4. AnalyticsModule: Never reached

**Cleanup order (reverse):**
1. ApiModule: `StopAsync()` ✅ (even though StartAsync failed)
2. AuthModule: `StopAsync()` ✅
3. DatabaseModule: `StopAsync()` ✅

---

## Error Propagation

When a module fails, HostNexus wraps the exception and provides context:

```csharp
try
{
    await host.StartAsync();
}
catch (ModuleLifecycleException ex)
{
    Console.WriteLine($"Module: {ex.ModuleIdentity.Id}");
    Console.WriteLine($"Phase: {ex.Phase}");
    Console.WriteLine($"Reason: {ex.InnerException?.Message}");
}
```

**Example output:**
```
Module: api
Phase: Start
Reason: Failed to connect to database: Connection refused
```

---

## Partial State Cleanup

Modules **must** handle cleanup after partial initialization.

### ❌ Bad: Assumes Full Initialization

```csharp
public class BadModule : IModule, IModuleLifecycle
{
    private DbConnection _connection;
    private BackgroundWorker _worker;
    
    public async Task InitializeAsync(CancellationToken ct)
    {
        _connection = new DbConnection();
        await _connection.OpenAsync(ct);
        
        // If this throws, StopAsync still gets called
        await RunMigrationsAsync(ct);
        
        _worker = new BackgroundWorker(_connection);
    }
    
    public async Task StopAsync(CancellationToken ct)
    {
        // ❌ WRONG: Assumes both _connection and _worker are set
        await _worker.StopAsync(ct);
        await _connection.DisposeAsync();
    }
}
```

**Problem:** If `RunMigrationsAsync` throws, `_worker` is never created, but `StopAsync` tries to use it → `NullReferenceException`.

---

### ✅ Good: Handles Partial State

```csharp
public class GoodModule : IModule, IModuleLifecycle
{
    private DbConnection? _connection;
    private BackgroundWorker? _worker;
    
    public async Task InitializeAsync(CancellationToken ct)
    {
        _connection = new DbConnection();
        await _connection.OpenAsync(ct);
        
        await RunMigrationsAsync(ct);
        
        _worker = new BackgroundWorker(_connection);
    }
    
    public async Task StopAsync(CancellationToken ct)
    {
        // ✅ CORRECT: Checks each resource before cleanup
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
}
```

---

## Cleanup Order Guarantees

HostNexus guarantees cleanup in **reverse dependency order**:

```csharp
// Startup order: A → B → C
// Cleanup order: C → B → A
```

**Why this matters:**

```csharp
public class OrdersModule : IModule, IModuleLifecycle
{
    private readonly ICatalogService _catalog;
    
    public OrdersModule(ICatalogService catalog)
    {
        _catalog = catalog;
    }
    
    public async Task StopAsync(CancellationToken ct)
    {
        // ❌ WRONG: Don't call dependencies during cleanup
        // CatalogModule may already be stopped!
        var products = _catalog.GetProducts();
        
        // ✅ CORRECT: Only clean up your own resources
        if (_orderCache != null)
        {
            await _orderCache.FlushAsync(ct);
            _orderCache = null;
        }
    }
}
```

**Rule:** During `StopAsync`, assume dependencies are already stopped or stopping.

---

## Cancellation Handling

HostNexus respects cancellation tokens throughout the lifecycle.

### Cooperative Cancellation

```csharp
public async Task InitializeAsync(CancellationToken cancellationToken)
{
    // Check before long-running work
    cancellationToken.ThrowIfCancellationRequested();
    
    _connection = new DbConnection();
    await _connection.OpenAsync(cancellationToken);
    
    // Pass token to async operations
    await LoadCacheAsync(cancellationToken);
}
```

### Cleanup with Cancellation

```csharp
public async Task StopAsync(CancellationToken cancellationToken)
{
    if (_worker != null)
    {
        try
        {
            // Try to stop gracefully within timeout
            await _worker.StopAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Timeout expired - force stop
            _worker.Abort();
        }
        
        _worker = null;
    }
}
```

---

## Exception Handling Patterns

### Pattern 1: Fail Fast

Throw immediately if the module cannot function:

```csharp
public async Task InitializeAsync(CancellationToken ct)
{
    _connection = new DbConnection(_connectionString);
    
    try
    {
        await _connection.OpenAsync(ct);
    }
    catch (DbException ex)
    {
        // Let it bubble up - module cannot work without database
        throw new InvalidOperationException(
            "Failed to connect to database. Check connection string.", ex);
    }
}
```

---

### Pattern 2: Degraded Mode

Continue with reduced functionality:

```csharp
private ICache? _cache;

public async Task InitializeAsync(CancellationToken ct)
{
    // Try to connect to cache, but continue without it
    try
    {
        _cache = new RedisCache(_redisConnection);
        await _cache.ConnectAsync(ct);
        Console.WriteLine("[Module] Cache connected");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Module] Cache unavailable, continuing without it: {ex.Message}");
        _cache = null;
    }
}

public async Task<Product> GetProduct(string id)
{
    // Use cache if available, otherwise query directly
    if (_cache != null)
    {
        var cached = await _cache.GetAsync<Product>(id);
        if (cached != null) return cached;
    }
    
    return await _database.GetProductAsync(id);
}
```

---

### Pattern 3: Retry with Backoff

Retry transient failures:

```csharp
public async Task InitializeAsync(CancellationToken ct)
{
    const int maxRetries = 3;
    
    for (int attempt = 1; attempt <= maxRetries; attempt++)
    {
        try
        {
            await _connection.OpenAsync(ct);
            Console.WriteLine("[Module] Connected successfully");
            return;
        }
        catch (DbException ex) when (attempt < maxRetries)
        {
            var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt));
            Console.WriteLine($"[Module] Connection failed (attempt {attempt}/{maxRetries}), retrying in {delay.TotalSeconds}s...");
            await Task.Delay(delay, ct);
        }
    }
    
    throw new InvalidOperationException($"Failed to connect after {maxRetries} attempts");
}
```

---

## Cleanup Best Practices

### ✅ DO

**Check for null before cleanup:**
```csharp
if (_resource != null)
{
    await _resource.DisposeAsync();
    _resource = null;
}
```

**Set to null after disposal:**
```csharp
await _connection.DisposeAsync();
_connection = null;  // Prevent double-disposal
```

**Handle exceptions in StopAsync:**
```csharp
public async Task StopAsync(CancellationToken ct)
{
    try
    {
        if (_worker != null)
        {
            await _worker.StopAsync(ct);
        }
    }
    catch (Exception ex)
    {
        // Log but don't throw - allow other cleanup to continue
        Console.WriteLine($"[Module] Error stopping worker: {ex.Message}");
    }
}
```

**Clean up in reverse order of allocation:**
```csharp
public async Task InitializeAsync(CancellationToken ct)
{
    _connection = new DbConnection();      // 1
    await _connection.OpenAsync(ct);       // 2
    _worker = new Worker(_connection);     // 3
}

public async Task StopAsync(CancellationToken ct)
{
    if (_worker != null)                   // 3 - Stop worker first
    {
        await _worker.StopAsync(ct);
        _worker = null;
    }
    
    if (_connection != null)               // 1 - Then close connection
    {
        await _connection.DisposeAsync();
        _connection = null;
    }
}
```

---

### ❌ DON'T

**Don't throw from StopAsync:**
```csharp
// ❌ WRONG
public async Task StopAsync(CancellationToken ct)
{
    await _connection.DisposeAsync();  // If this throws, other modules won't clean up
}

// ✅ CORRECT
public async Task StopAsync(CancellationToken ct)
{
    try
    {
        if (_connection != null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Cleanup error: {ex.Message}");
        // Don't rethrow
    }
}
```

**Don't call dependencies during StopAsync:**
```csharp
// ❌ WRONG - dependency may already be stopped
public async Task StopAsync(CancellationToken ct)
{
    var data = await _dependencyService.GetDataAsync();
    await SaveDataAsync(data);
}

// ✅ CORRECT - cache data during operation
private List<Data> _pendingData = new();

public async Task StopAsync(CancellationToken ct)
{
    if (_pendingData.Count > 0)
    {
        await FlushToFileAsync(_pendingData);
    }
}
```

**Don't assume InitializeAsync completed:**
```csharp
// ❌ WRONG
public async Task StopAsync(CancellationToken ct)
{
    await _worker.StopAsync(ct);  // _worker might be null
}

// ✅ CORRECT
public async Task StopAsync(CancellationToken ct)
{
    if (_worker != null)
    {
        await _worker.StopAsync(ct);
    }
}
```

---

## Module State After Errors

When a module fails, its state reflects the failure:

```csharp
var registry = serviceProvider.GetRequiredService<IModuleRegistry>();
var state = registry.GetState(new ModuleIdentity("failed-module"));

if (state == ModuleLifecycleState.Failed)
{
    Console.WriteLine("Module failed to start");
}
```

**States after failure:**
- `Failed` - Module threw during Initialize/Start
- `Stopped` - Module's StopAsync completed successfully

---

## Testing Cleanup

Verify cleanup happens correctly:

```csharp
[Fact]
public async Task ModuleCleanup_AfterFailedStart_CallsStopAsync()
{
    // Arrange
    var module = new TestModule(failDuringStart: true);
    var host = CreateHostWithModule(module);
    
    // Act
    await Assert.ThrowsAsync<ModuleLifecycleException>(
        () => host.StartAsync()
    );
    
    // Assert
    Assert.True(module.InitializeWasCalled);
    Assert.True(module.StartWasCalled);
    Assert.True(module.StopWasCalled);  // Cleanup happened
}
```

---

## Common Patterns

### Pattern: Resource Holder

```csharp
public class ResourceModule : IModule, IModuleLifecycle, IAsyncDisposable
{
    private readonly List<IAsyncDisposable> _resources = new();
    
    public async Task InitializeAsync(CancellationToken ct)
    {
        var connection = new DbConnection();
        await connection.OpenAsync(ct);
        _resources.Add(connection);
        
        var cache = new RedisCache();
        await cache.ConnectAsync(ct);
        _resources.Add(cache);
    }
    
    public async Task StopAsync(CancellationToken ct)
    {
        await DisposeAsync();
    }
    
    public async ValueTask DisposeAsync()
    {
        // Dispose in reverse order
        for (int i = _resources.Count - 1; i >= 0; i--)
        {
            try
            {
                await _resources[i].DisposeAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Disposal error: {ex.Message}");
            }
        }
        
        _resources.Clear();
    }
}
```

---

### Pattern: Idempotent Cleanup

```csharp
private bool _disposed;

public async Task StopAsync(CancellationToken ct)
{
    if (_disposed) return;  // Already cleaned up
    
    if (_worker != null)
    {
        await _worker.StopAsync(ct);
        _worker = null;
    }
    
    _disposed = true;
}
```

---

## Next Steps

- **[Testing](TESTING.md)** - Write tests for error scenarios
- **[Module Contract](MODULE_CONTRACT.md)** - Full contract details
- **[Known Limitations](KNOWN_LIMITATIONS.md)** - Current limitations

---

**Back to:** [Configuration](CONFIGURATION.md) | [README](../README.md)

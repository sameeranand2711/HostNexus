# HostNexus Example Application

A simple Catalog/Orders application demonstrating HostNexus module composition, lifecycle management, and dependency resolution.

## Architecture

- **CatalogModule**: Provides product catalog services and `/catalog` endpoints
- **OrdersModule**: Provides order management and `/orders` endpoints, depends on CatalogModule

Both modules:
- Implement `IModuleLifecycle` with initialization and cleanup hooks
- Allocate disposable resources (simulated database connections) during initialization
- Release resources during shutdown
- Contribute REST endpoints via `IEndpointContributor`

## Running the Application

### Normal Operation

```bash
dotnet run --project examples/HostNexus.Example
```

The application starts on `https://localhost:5001` (or the port shown in console output).

### Available Endpoints

#### Catalog Endpoints

**Get all products:**
```bash
curl https://localhost:5001/catalog
```

Expected response:
```json
{
  "products": [
    {"id": "prod-1", "name": "Laptop", "price": 999.99},
    {"id": "prod-2", "name": "Mouse", "price": 29.99},
    {"id": "prod-3", "name": "Keyboard", "price": 79.99},
    {"id": "prod-4", "name": "Monitor", "price": 299.99}
  ]
}
```

**Get single product:**
```bash
curl https://localhost:5001/catalog/prod-1
```

#### Orders Endpoints

**Get all orders:**
```bash
curl https://localhost:5001/orders
```

**Create an order:**
```bash
curl -X POST https://localhost:5001/orders \
  -H "Content-Type: application/json" \
  -d '{"productId": "prod-1", "quantity": 2}'
```

Expected response:
```json
{
  "id": "order-1",
  "productId": "prod-1",
  "productName": "Laptop",
  "quantity": 2,
  "createdAt": "2025-01-07T12:34:56Z"
}
```

#### Diagnostics Endpoints

**Module status:**
```bash
curl https://localhost:5001/hostnexus/diagnostics
```

Shows module states, dependencies, and execution order.

### Normal Shutdown

Press `Ctrl+C` in the terminal where the application is running.

Expected console output:
```
info: Microsoft.Hosting.Lifetime[0]
      Application is shutting down...
[Orders] Stopping - releasing database connection
[OrderDatabase] Connection closed
[Catalog] Stopping - releasing database connection
[CatalogDatabase] Connection closed
```

Notice:
- Orders stops before Catalog (reverse dependency order)
- Database connections are properly released

## Testing Failure Scenarios

### Simulating Startup Failure

To simulate a failed module startup, modify `Program.cs`:

```csharp
builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    nexus.AddModule(() => new CatalogModule());
    nexus.AddModule(() => new OrdersModule(failStartup: true)); // Fail during startup
});
```

Run the application:
```bash
dotnet run --project examples/HostNexus.Example
```

Expected behavior:
1. CatalogModule initializes and starts successfully
2. OrdersModule initializes successfully
3. OrdersModule fails during startup
4. **Automatic cleanup occurs in reverse order:**
   - OrdersModule.StopAsync() is called (releases OrderDatabase)
   - CatalogModule.StopAsync() is called (releases CatalogDatabase)
5. Application exits with error

Expected console output:
```
[Catalog] Initializing - allocating database connection
[CatalogDatabase] Connection opened
[Catalog] Starting
[Orders] Initializing - allocating database connection
[OrderDatabase] Connection opened
[Orders] Startup FAILED
info: HostNexus.Hosting.ModuleLifecycleCoordinator[0]
      Module orders: Startup failed
[Orders] Stopping - releasing database connection
[OrderDatabase] Connection closed
[Catalog] Stopping - releasing database connection
[CatalogDatabase] Connection closed
fail: Microsoft.Extensions.Hosting.Internal.Host[11]
      Hosting failed to start
```

### Simulating Initialization Failure

Modify `Program.cs`:

```csharp
nexus.AddModule(() => new OrdersModule(failInitialization: true));
```

Expected behavior:
1. CatalogModule initializes and starts
2. OrdersModule fails during initialization (before allocating resources)
3. CatalogModule is cleaned up
4. Application exits with error

## Module Lifecycle Verification

The example demonstrates:

✓ **Dependency-ordered initialization**: Catalog initializes before Orders  
✓ **Dependency-ordered startup**: Catalog starts before Orders  
✓ **Reverse cleanup order**: Orders stops before Catalog  
✓ **Resource allocation/release**: Database connections opened during init, closed during stop  
✓ **Partial initialization cleanup**: Failed module and its initialized dependencies are cleaned up  
✓ **Service dependency**: Orders uses ICatalogService to validate products  
✓ **Endpoint contribution**: Both modules contribute REST endpoints  

## Configuration

To configure modules via `appsettings.json`:

```json
{
  "HostNexus": {
    "Modules": {
      "catalog": {
        "Enabled": true,
        "Mode": "Embedded"
      },
      "orders": {
        "Enabled": true,
        "Mode": "Embedded"
      }
    }
  }
}
```

## Next Steps

This example uses project references for rapid development. To test the final packaged experience:
1. Pack the HostNexus packages: `dotnet pack`
2. Run the package-consumer integration test: `bash integration/run-package-test.sh`

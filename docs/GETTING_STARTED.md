# Getting Started with HostNexus

This guide walks you through installing HostNexus and creating your first module.

---

## Installation

Install the core packages via NuGet:

```bash
dotnet add package HostNexus.Hosting
dotnet add package HostNexus.AspNetCore  # For ASP.NET Core applications
```

---

## Your First Module

Let's create a simple catalog module that manages products.

### Step 1: Create the Module

```csharp
using HostNexus.Abstractions;
using HostNexus.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using NuGet.Versioning;

public class CatalogModule : IModule, IModuleLifecycle, IEndpointContributor
{
    private List<Product> _products = new();

    public ModuleDescriptor Descriptor { get; }

    public CatalogModule()
    {
        Descriptor = new ModuleDescriptor(
            identity: new ModuleIdentity("catalog"),
            name: "Catalog Module",
            description: "Manages product catalog",
            version: new NuGetVersion("1.0.0"),
            providedCapabilities: new[] { 
                new ProvidedCapability("catalog-service") 
            }
        );
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // Register services in DI
        services.AddSingleton<ICatalogService, CatalogService>();
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Catalog] Initializing - loading products...");
        
        // Allocate resources (database connections, caches, etc.)
        _products = new List<Product>
        {
            new("prod-1", "Laptop", 999.99m),
            new("prod-2", "Mouse", 29.99m),
            new("prod-3", "Keyboard", 79.99m)
        };
        
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Catalog] Starting - ready to serve requests");
        // Start background workers, listeners, etc.
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Catalog] Stopping - cleaning up resources");
        // Release resources, stop workers
        _products.Clear();
        return Task.CompletedTask;
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/catalog", () => 
            Results.Ok(new { products = _products })
        );
        
        endpoints.MapGet("/catalog/{id}", (string id) =>
        {
            var product = _products.FirstOrDefault(p => p.Id == id);
            return product != null 
                ? Results.Ok(product) 
                : Results.NotFound();
        });
    }
}

public record Product(string Id, string Name, decimal Price);

public interface ICatalogService
{
    IEnumerable<Product> GetProducts();
    Product? GetProduct(string id);
}

public class CatalogService : ICatalogService
{
    private readonly List<Product> _products = new()
    {
        new("prod-1", "Laptop", 999.99m),
        new("prod-2", "Mouse", 29.99m),
        new("prod-3", "Keyboard", 79.99m)
    };

    public IEnumerable<Product> GetProducts() => _products;
    public Product? GetProduct(string id) => _products.FirstOrDefault(p => p.Id == id);
}
```

---

### Step 2: Register the Module

In your `Program.cs`:

```csharp
using HostNexus.Hosting;
using HostNexus.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Register HostNexus and modules
builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    nexus.AddModule(() => new CatalogModule());
});

var app = builder.Build();

// Map module endpoints
app.MapHostNexusModules();
app.MapHostNexusDiagnostics(); // Optional: /hostnexus/status

app.Run();
```

---

### Step 3: Run and Test

Start the application:

```bash
dotnet run
```

**Expected console output:**
```
[Catalog] Initializing - loading products...
[Catalog] Starting - ready to serve requests
info: Now listening on: http://localhost:5000
```

Test the endpoints:

```bash
# Get all products
curl http://localhost:5000/catalog

# Get single product
curl http://localhost:5000/catalog/prod-1

# Check module status
curl http://localhost:5000/hostnexus/status
```

**Stop the application (Ctrl+C):**
```
[Catalog] Stopping - cleaning up resources
```

---

## Adding a Dependent Module

Let's create an orders module that depends on the catalog.

```csharp
public class OrdersModule : IModule, IModuleLifecycle, IEndpointContributor
{
    public ModuleDescriptor Descriptor { get; }

    public OrdersModule()
    {
        Descriptor = new ModuleDescriptor(
            identity: new ModuleIdentity("orders"),
            name: "Orders Module",
            description: "Order management",
            version: new NuGetVersion("1.0.0"),
            dependencies: new[] {
                new ModuleDependency(
                    new ModuleIdentity("catalog"),
                    VersionRange.All  // Any version of catalog
                )
            },
            requiredCapabilities: new[] {
                new RequiredCapability("catalog-service")
            }
        );
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IOrderService, OrderService>();
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Orders] Initializing...");
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Orders] Starting...");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Orders] Stopping...");
        return Task.CompletedTask;
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/orders", (CreateOrderRequest request, 
            IOrderService orders, ICatalogService catalog) =>
        {
            var product = catalog.GetProduct(request.ProductId);
            if (product == null)
                return Results.BadRequest("Product not found");

            var order = orders.CreateOrder(request.ProductId, 
                product.Name, request.Quantity);
            return Results.Created($"/orders/{order.Id}", order);
        });
    }
}
```

**Register both modules:**

```csharp
builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    nexus.AddModule(() => new CatalogModule());
    nexus.AddModule(() => new OrdersModule());
});
```

**Console output shows dependency order:**
```
[Catalog] Initializing - loading products...
[Catalog] Starting - ready to serve requests
[Orders] Initializing...
[Orders] Starting...
info: Now listening on: http://localhost:5000
```

**On shutdown (reverse order):**
```
[Orders] Stopping...
[Catalog] Stopping - cleaning up resources
```

---

## Next Steps

- **[Core Concepts](CORE_CONCEPTS.md)** - Understand modules, lifecycle, dependencies, and capabilities
- **[Configuration](CONFIGURATION.md)** - Configure modules via appsettings.json
- **[Error Handling](ERROR_HANDLING.md)** - Learn about automatic cleanup and error recovery
- **[Testing](TESTING.md)** - Write tests for your modules
- **[Library Components](LIBRARY_COMPONENTS.md)** - Deep dive into each package

---

## Common Patterns

### Module with Configuration

```csharp
public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    var settings = configuration
        .GetSection("Payments")
        .Get<PaymentSettings>();
    
    services.AddSingleton(settings);
    services.AddScoped<IPaymentService, PaymentService>();
}
```

### Module with External Resources

```csharp
private DbConnection? _connection;

public async Task InitializeAsync(CancellationToken cancellationToken)
{
    _connection = new DbConnection(connectionString);
    await _connection.OpenAsync(cancellationToken);
}

public async Task StopAsync(CancellationToken cancellationToken)
{
    if (_connection != null)
    {
        await _connection.DisposeAsync();
        _connection = null;
    }
}
```

### Module with Background Worker

```csharp
private BackgroundWorker? _worker;

public Task StartAsync(CancellationToken cancellationToken)
{
    _worker = new BackgroundWorker();
    _worker.Start();
    return Task.CompletedTask;
}

public async Task StopAsync(CancellationToken cancellationToken)
{
    if (_worker != null)
    {
        await _worker.StopAsync(cancellationToken);
        _worker = null;
    }
}
```

---

**Ready to learn more?** Continue with [Core Concepts](CORE_CONCEPTS.md).

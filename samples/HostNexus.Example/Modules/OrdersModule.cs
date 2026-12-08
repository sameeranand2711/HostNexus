using HostNexus.Abstractions;
using HostNexus.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NuGet.Versioning;

namespace HostNexus.Example.Modules;

/// <summary>
/// Provides order management services and endpoints.
/// Depends on CatalogModule to validate products.
/// </summary>
public sealed class OrdersModule : IModule, IModuleLifecycle, IEndpointContributor
{
    private OrderDatabase? _database;
    private readonly bool _failInitialization;
    private readonly bool _failStartup;

    public ModuleDescriptor Descriptor { get; }

    public OrdersModule(bool failInitialization = false, bool failStartup = false)
    {
        _failInitialization = failInitialization;
        _failStartup = failStartup;

        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("orders"),
            "Orders Module",
            "Provides order management services",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(new ModuleIdentity("catalog"), VersionRange.All) },
            requiredCapabilities: new[] { new RequiredCapability("catalog-service") });
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IOrderService, OrderService>();
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (_failInitialization)
        {
            Console.WriteLine("[Orders] Initialization FAILED");
            throw new InvalidOperationException("Orders initialization failed (simulated failure)");
        }

        Console.WriteLine("[Orders] Initializing - allocating database connection");
        _database = new OrderDatabase();
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_failStartup)
        {
            Console.WriteLine("[Orders] Startup FAILED");
            throw new InvalidOperationException("Orders startup failed (simulated failure)");
        }

        Console.WriteLine("[Orders] Starting");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Orders] Stopping - releasing database connection");
        _database?.Dispose();
        _database = null;
        return Task.CompletedTask;
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/orders", (IOrderService orders) =>
        {
            var allOrders = orders.GetOrders();
            return Results.Ok(new { orders = allOrders });
        })
        .WithName("GetOrders")
        .WithTags("Orders");

        endpoints.MapPost("/orders", (CreateOrderRequest request, IOrderService orders, ICatalogService catalog) =>
        {
            // Validate product exists using catalog service
            var product = catalog.GetProduct(request.ProductId);
            if (product == null)
            {
                return Results.BadRequest(new { error = "Product not found" });
            }

            var order = orders.CreateOrder(request.ProductId, product.Name, request.Quantity);
            return Results.Created($"/orders/{order.Id}", order);
        })
        .WithName("CreateOrder")
        .WithTags("Orders");
    }
}

/// <summary>
/// Simulates a database connection that must be disposed.
/// </summary>
internal sealed class OrderDatabase : IDisposable
{
    private bool _disposed;

    public OrderDatabase()
    {
        Console.WriteLine("[OrderDatabase] Connection opened");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            Console.WriteLine("[OrderDatabase] Connection closed");
            _disposed = true;
        }
    }
}

public interface IOrderService
{
    IEnumerable<Order> GetOrders();
    Order CreateOrder(string productId, string productName, int quantity);
}

internal sealed class OrderService : IOrderService
{
    private readonly List<Order> _orders = new();
    private int _nextId = 1;

    public IEnumerable<Order> GetOrders() => _orders;

    public Order CreateOrder(string productId, string productName, int quantity)
    {
        var order = new Order(
            $"order-{_nextId++}",
            productId,
            productName,
            quantity,
            DateTime.UtcNow);

        _orders.Add(order);
        return order;
    }
}

public record CreateOrderRequest(string ProductId, int Quantity);
public record Order(string Id, string ProductId, string ProductName, int Quantity, DateTime CreatedAt);

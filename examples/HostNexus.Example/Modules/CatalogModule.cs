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
/// Provides product catalog services and endpoints.
/// </summary>
public sealed class CatalogModule : IModule, IModuleLifecycle, IEndpointContributor
{
    private CatalogDatabase? _database;

    public ModuleDescriptor Descriptor { get; }

    public CatalogModule()
    {
        Descriptor = new ModuleDescriptor(
            new ModuleIdentity("catalog"),
            "Catalog Module",
            "Provides product catalog services",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] { new ProvidedCapability("catalog-service") });
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ICatalogService, CatalogService>();
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Catalog] Initializing - allocating database connection");
        _database = new CatalogDatabase();
        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Catalog] Starting");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("[Catalog] Stopping - releasing database connection");
        _database?.Dispose();
        _database = null;
        return Task.CompletedTask;
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/catalog", (ICatalogService catalog) =>
        {
            var products = catalog.GetProducts();
            return Results.Ok(new { products });
        })
        .WithName("GetCatalog")
        .WithTags("Catalog");

        endpoints.MapGet("/catalog/{id}", (string id, ICatalogService catalog) =>
        {
            var product = catalog.GetProduct(id);
            return product != null ? Results.Ok(product) : Results.NotFound();
        })
        .WithName("GetProduct")
        .WithTags("Catalog");
    }
}

/// <summary>
/// Simulates a database connection that must be disposed.
/// </summary>
internal sealed class CatalogDatabase : IDisposable
{
    private bool _disposed;

    public CatalogDatabase()
    {
        Console.WriteLine("[CatalogDatabase] Connection opened");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            Console.WriteLine("[CatalogDatabase] Connection closed");
            _disposed = true;
        }
    }
}

public interface ICatalogService
{
    IEnumerable<Product> GetProducts();
    Product? GetProduct(string id);
}

internal sealed class CatalogService : ICatalogService
{
    private readonly List<Product> _products = new()
    {
        new Product("prod-1", "Laptop", 999.99m),
        new Product("prod-2", "Mouse", 29.99m),
        new Product("prod-3", "Keyboard", 79.99m),
        new Product("prod-4", "Monitor", 299.99m)
    };

    public IEnumerable<Product> GetProducts() => _products;

    public Product? GetProduct(string id) => _products.FirstOrDefault(p => p.Id == id);
}

public record Product(string Id, string Name, decimal Price);

using HostNexus.Hosting;
using HostNexus.AspNetCore;
using HostNexus.Example.Modules;

var builder = WebApplication.CreateBuilder(args);

// Add HostNexus module composition
builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    nexus.AddModule(() => new CatalogModule());
    nexus.AddModule(() => new OrdersModule());
});

var app = builder.Build();

app.UseHttpsRedirection();

// Map HostNexus module endpoints
app.MapHostNexusModules();

// Map HostNexus diagnostics
app.MapHostNexusDiagnostics();

app.Run();

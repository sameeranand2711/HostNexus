using HostNexus.Hosting;
using HostNexus.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add HostNexus module composition
builder.Services.AddHostNexus(builder.Configuration, nexus =>
{
    // Module registration will be added here
});

var app = builder.Build();

app.UseHttpsRedirection();

// Map HostNexus module endpoints
app.MapHostNexusModules();

// Map HostNexus diagnostics
app.MapHostNexusDiagnostics();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

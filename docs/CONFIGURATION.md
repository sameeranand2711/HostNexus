# Configuration

This guide explains how to configure HostNexus modules using `appsettings.json` and other configuration sources.

---

## Module Configuration

### Enabling/Disabling Modules

Control which modules run via `appsettings.json`:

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
      },
      "analytics": {
        "Enabled": false
      }
    }
  }
}
```

**Disabled modules:**
- Are not initialized or started
- Do not expose endpoints
- Do not appear in the execution plan
- Dependencies are still validated (composition fails if a required module is disabled)

---

### Environment-Specific Configuration

Use environment-specific files to control modules per environment:

**appsettings.Development.json:**
```json
{
  "HostNexus": {
    "Modules": {
      "analytics": {
        "Enabled": false
      },
      "debug-tools": {
        "Enabled": true
      }
    }
  }
}
```

**appsettings.Production.json:**
```json
{
  "HostNexus": {
    "Modules": {
      "analytics": {
        "Enabled": true
      },
      "debug-tools": {
        "Enabled": false
      }
    }
  }
}
```

---

### Hosting Modes

**v1.0 supports:**

```json
{
  "HostNexus": {
    "Modules": {
      "catalog": {
        "Mode": "Embedded"
      },
      "inventory": {
        "Mode": "RemoteConsumer"
      }
    }
  }
}
```

| Mode | Description | Status |
|------|-------------|--------|
| `Embedded` | Module runs in-process | ✅ Supported |
| `RemoteConsumer` | Module is a client to a remote service | ✅ Supported |
| `StandaloneService` | Module runs as a separate service | ❌ Planned for v1.2 |

---

## Module-Specific Configuration

Modules can read their own configuration sections:

### In appsettings.json

```json
{
  "Payments": {
    "ApiKey": "sk_test_...",
    "Timeout": "00:00:30",
    "RetryCount": 3,
    "Webhook": {
      "Enabled": true,
      "Secret": "whsec_..."
    }
  }
}
```

### In Module Code

```csharp
public class PaymentsModule : IModule
{
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // Bind configuration to settings class
        var settings = configuration
            .GetSection("Payments")
            .Get<PaymentSettings>();
        
        // Validate settings
        if (string.IsNullOrEmpty(settings?.ApiKey))
            throw new InvalidOperationException("Payments:ApiKey is required");
        
        // Register settings
        services.AddSingleton(settings);
        
        // Use settings for service configuration
        services.AddHttpClient<IPaymentService, StripePaymentService>(client =>
        {
            client.BaseAddress = new Uri("https://api.stripe.com");
            client.Timeout = settings.Timeout;
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {settings.ApiKey}");
        });
    }
}

public class PaymentSettings
{
    public string ApiKey { get; set; } = string.Empty;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
    public int RetryCount { get; set; } = 3;
    public WebhookSettings Webhook { get; set; } = new();
}

public class WebhookSettings
{
    public bool Enabled { get; set; }
    public string Secret { get; set; } = string.Empty;
}
```

---

## Configuration Validation

### Option 1: Validate in ConfigureServices

```csharp
public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    var settings = configuration
        .GetSection("Database")
        .Get<DatabaseSettings>();
    
    // Fail fast if configuration is invalid
    if (string.IsNullOrEmpty(settings?.ConnectionString))
        throw new InvalidOperationException(
            "Database:ConnectionString is required. Add it to appsettings.json");
    
    services.AddSingleton(settings);
}
```

### Option 2: Validate in InitializeAsync

```csharp
private DatabaseSettings _settings = null!;

public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    _settings = configuration.GetSection("Database").Get<DatabaseSettings>()
        ?? throw new InvalidOperationException("Database configuration missing");
    
    services.AddSingleton(_settings);
}

public Task InitializeAsync(CancellationToken cancellationToken)
{
    // Validate at initialization time
    if (!File.Exists(_settings.MigrationPath))
        throw new FileNotFoundException($"Migration file not found: {_settings.MigrationPath}");
    
    return Task.CompletedTask;
}
```

---

## Connection Strings

### Standard Pattern

```json
{
  "ConnectionStrings": {
    "DefaultDatabase": "Server=localhost;Database=mydb;User=sa;Password=..."
  },
  "Database": {
    "ConnectionStringName": "DefaultDatabase",
    "MaxPoolSize": 100
  }
}
```

### Module Code

```csharp
public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    var settings = configuration.GetSection("Database").Get<DatabaseSettings>();
    var connectionString = configuration.GetConnectionString(settings.ConnectionStringName);
    
    services.AddDbContext<AppDbContext>(options =>
        options.UseSqlServer(connectionString, sql =>
        {
            sql.MaxBatchSize(settings.MaxPoolSize);
            sql.EnableRetryOnFailure();
        })
    );
}
```

---

## Secrets Management

### User Secrets (Development)

```bash
dotnet user-secrets init
dotnet user-secrets set "Payments:ApiKey" "sk_test_..."
```

### Environment Variables (Production)

```bash
export HostNexus__Modules__analytics__Enabled=true
export Payments__ApiKey=sk_live_...
```

**Note:** Use double underscores `__` to represent nested JSON keys.

### Azure Key Vault (Production)

```csharp
builder.Configuration.AddAzureKeyVault(
    new Uri("https://myvault.vault.azure.net/"),
    new DefaultAzureCredential()
);
```

Then reference secrets in appsettings:

```json
{
  "Payments": {
    "ApiKey": "@Microsoft.KeyVault(SecretUri=https://myvault.vault.azure.net/secrets/StripeApiKey/)"
  }
}
```

---

## Feature Flags

Combine with feature management libraries:

```json
{
  "FeatureManagement": {
    "BetaFeatures": true,
    "NewCheckout": false
  },
  "HostNexus": {
    "Modules": {
      "legacy-checkout": {
        "Enabled": true
      },
      "new-checkout": {
        "Enabled": false
      }
    }
  }
}
```

**Toggle modules dynamically:**

```csharp
// In Program.cs
builder.Services.AddFeatureManagement();

// In module registration
var config = builder.Configuration;
var newCheckoutEnabled = config.GetValue<bool>("FeatureManagement:NewCheckout");

builder.Services.AddHostNexus(config, nexus =>
{
    if (newCheckoutEnabled)
        nexus.AddModule(() => new NewCheckoutModule());
    else
        nexus.AddModule(() => new LegacyCheckoutModule());
});
```

---

## Configuration Patterns

### Pattern 1: Simple Settings

For modules with 1-3 configuration values:

```json
{
  "Cache": {
    "ExpirationMinutes": 60
  }
}
```

```csharp
public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    var expirationMinutes = configuration.GetValue<int>("Cache:ExpirationMinutes", 60);
    
    services.AddMemoryCache(options =>
    {
        options.ExpirationScanFrequency = TimeSpan.FromMinutes(expirationMinutes);
    });
}
```

---

### Pattern 2: Strongly-Typed Settings

For modules with complex configuration:

```json
{
  "Email": {
    "SmtpHost": "smtp.gmail.com",
    "SmtpPort": 587,
    "UseSsl": true,
    "From": "noreply@example.com",
    "Templates": {
      "Welcome": "templates/welcome.html",
      "PasswordReset": "templates/reset.html"
    }
  }
}
```

```csharp
public class EmailSettings
{
    public string SmtpHost { get; set; } = "localhost";
    public int SmtpPort { get; set; } = 25;
    public bool UseSsl { get; set; }
    public string From { get; set; } = string.Empty;
    public Dictionary<string, string> Templates { get; set; } = new();
}

public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    services.Configure<EmailSettings>(configuration.GetSection("Email"));
    services.AddScoped<IEmailService, EmailService>();
}

public class EmailService : IEmailService
{
    private readonly EmailSettings _settings;
    
    public EmailService(IOptions<EmailSettings> options)
    {
        _settings = options.Value;
    }
}
```

---

### Pattern 3: Options Pattern with Validation

```csharp
public class CacheSettings
{
    public int ExpirationMinutes { get; set; } = 60;
    public int MaxSize { get; set; } = 1000;
}

public class CacheSettingsValidator : IValidateOptions<CacheSettings>
{
    public ValidateOptionsResult Validate(string name, CacheSettings options)
    {
        if (options.ExpirationMinutes <= 0)
            return ValidateOptionsResult.Fail("ExpirationMinutes must be positive");
        
        if (options.MaxSize <= 0)
            return ValidateOptionsResult.Fail("MaxSize must be positive");
        
        return ValidateOptionsResult.Success;
    }
}

public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
{
    services.AddOptions<CacheSettings>()
        .Bind(configuration.GetSection("Cache"))
        .ValidateDataAnnotations()
        .ValidateOnStart();
    
    services.AddSingleton<IValidateOptions<CacheSettings>, CacheSettingsValidator>();
}
```

---

## Configuration Reload

**Default behavior:** Configuration reloads automatically when files change.

**To reload module configuration at runtime:**

```csharp
public class DynamicConfigModule : IModule
{
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // Use IOptionsMonitor for dynamic configuration
        services.AddScoped<IDynamicService, DynamicService>();
    }
}

public class DynamicService : IDynamicService
{
    private readonly IOptionsMonitor<DynamicSettings> _settings;
    
    public DynamicService(IOptionsMonitor<DynamicSettings> settings)
    {
        _settings = settings;
        
        // React to configuration changes
        _settings.OnChange(newSettings =>
        {
            Console.WriteLine($"Configuration changed: {newSettings.Value}");
        });
    }
    
    public void DoWork()
    {
        // Always gets current configuration
        var current = _settings.CurrentValue;
    }
}
```

---

## Best Practices

### ✅ DO

- Use strongly-typed settings classes
- Validate configuration early (in `ConfigureServices` or `InitializeAsync`)
- Provide sensible defaults
- Use environment-specific configuration files
- Keep secrets out of source control
- Document required configuration in module README

### ❌ DON'T

- Store secrets in appsettings.json
- Throw from `ConfigureServices` after mutating services
- Access configuration in constructors (use `ConfigureServices`)
- Hardcode environment-specific values
- Use magic strings (use constants or nameof)

---

## Troubleshooting

### Module Not Starting

Check configuration:

```bash
dotnet run --environment Development

# Check if module is disabled
grep -A 5 "HostNexus:Modules:mymodule" appsettings.json
```

### Configuration Not Loading

Verify section name matches:

```csharp
// Wrong
configuration.GetSection("Payment").Get<PaymentSettings>();

// Correct
configuration.GetSection("Payments").Get<PaymentSettings>();
```

### Secrets Not Found

Check user secrets are initialized:

```bash
dotnet user-secrets list
```

---

## Next Steps

- **[Error Handling](ERROR_HANDLING.md)** - Handle failures gracefully
- **[Testing](TESTING.md)** - Test configured modules
- **[Known Limitations](KNOWN_LIMITATIONS.md)** - Configuration limitations

---

**Back to:** [Library Components](LIBRARY_COMPONENTS.md) | [README](../README.md)

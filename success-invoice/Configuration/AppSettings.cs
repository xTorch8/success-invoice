namespace SuccessInvoice.Configuration;

public sealed class JwtSettings
{
    public const string SectionName = "JwtSettings";

    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int AccessTokenExpiryMinutes { get; set; } = 15;
    public int RefreshTokenExpiryDays { get; set; } = 7;
    public string RefreshTokenCookieName { get; set; } = "si_refresh_token";
}

public sealed class StorageSettings
{
    public const string SectionName = "StorageSettings";

    /// <summary>
    /// Supported values: "Local" (development mirror) or "AzureBlob" (production).
    /// </summary>
    public string Provider { get; set; } = "Local";
    public string LocalRootPath { get; set; } = ".local-storage";
    public string? ConnectionString { get; set; }
    public string? AccountUri { get; set; }
    public bool UseManagedIdentity { get; set; }
    public string TemplateAssetsContainer { get; set; } = "template-assets";
    public string InvoicePdfsContainer { get; set; } = "invoice-pdfs";
    public long MaxUploadSizeBytes { get; set; } = 2 * 1024 * 1024; // 2 MB
}

public sealed class EmailSettings
{
    public const string SectionName = "EmailSettings";

    /// <summary>
    /// Supported values: "DevConsole" or "Smtp".
    /// </summary>
    public string Provider { get; set; } = "DevConsole";
    public string FromName { get; set; } = "Success Invoice";
    public string FromEmail { get; set; } = "no-reply@successinvoice.local";
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FrontendBaseUrl { get; set; } = "http://localhost:5173";
}

public sealed class QuotaSettings
{
    public const string SectionName = "QuotaSettings";

    public string DefaultPlanCode { get; set; } = "FREE";
    public string DefaultPlanName { get; set; } = "Free Plan";
    public int DefaultMaxInvoiceTemplates { get; set; } = 2;
    public int? DefaultMaxMonthlyInvoices { get; set; } = null;
}

public sealed class CorsSettings
{
    public const string SectionName = "CorsSettings";

    public string[] AllowedOrigins { get; set; } = [];
}

public sealed class SeedAdminSettings
{
    public const string SectionName = "SeedAdminSettings";

    public bool Enabled { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FullName { get; set; } = "System Administrator";
    public string JobTitle { get; set; } = "Administrator";
}

public sealed class ObservabilitySettings
{
    public const string SectionName = "ObservabilitySettings";

    public string ServiceName { get; set; } = "SuccessInvoice.Api";
    public string ServiceVersion { get; set; } = "1.0.0";
    public string? OtlpEndpoint { get; set; }
}

public sealed class ExchangeRateSettings
{
    public const string SectionName = "ExchangeRateSettings";

    /// <summary>
    /// Base URL template for live FX rates. Use {base} placeholder for base currency code.
    /// Default uses open.er-api.com (keyless, supports 160+ currencies including IDR, USD, EUR, SGD, MYR, JPY).
    /// </summary>
    public string ProviderUrl { get; set; } = "https://open.er-api.com/v6/latest/{base}";
    public string? ApiKey { get; set; }
    public string BaseCurrency { get; set; } = "USD";
    public int CacheDurationMinutes { get; set; } = 10;
    public int TimeoutSeconds { get; set; } = 5;
}


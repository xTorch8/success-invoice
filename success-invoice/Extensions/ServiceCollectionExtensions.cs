using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.Infrastructure.Data;
using SuccessInvoice.Infrastructure.Email;
using SuccessInvoice.Infrastructure.Identity;
using SuccessInvoice.Infrastructure.Middleware;
using SuccessInvoice.Infrastructure.Storage;
using SuccessInvoice.Repositories.Interfaces;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        // 1. Strongly-typed configuration options (zero hardcoded secrets)
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<StorageSettings>(configuration.GetSection(StorageSettings.SectionName));
        services.Configure<EmailSettings>(configuration.GetSection(EmailSettings.SectionName));
        services.Configure<QuotaSettings>(configuration.GetSection(QuotaSettings.SectionName));
        services.Configure<CorsSettings>(configuration.GetSection(CorsSettings.SectionName));
        services.Configure<SeedAdminSettings>(configuration.GetSection(SeedAdminSettings.SectionName));
        services.Configure<ObservabilitySettings>(configuration.GetSection(ObservabilitySettings.SectionName));
        services.Configure<ExchangeRateSettings>(configuration.GetSection(ExchangeRateSettings.SectionName));

        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<AuditingSaveChangesInterceptor>();

        // 2. Database (Microsoft SQL Server)
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
            });
            options.AddInterceptors(sp.GetRequiredService<AuditingSaveChangesInterceptor>());
        });

        // 3. ASP.NET Core Identity
        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
        {
            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireNonAlphanumeric = true;
            options.User.RequireUniqueEmail = true;
            options.SignIn.RequireConfirmedEmail = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.Lockout.AllowedForNewUsers = true;
        })
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();

        // 4. JWT Bearer Authentication
        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
            ?? throw new InvalidOperationException("JwtSettings configuration section is missing.");
        if (string.IsNullOrWhiteSpace(jwtSettings.SecretKey) || jwtSettings.SecretKey.Length < 32)
        {
            throw new InvalidOperationException("JwtSettings:SecretKey must be configured and at least 32 characters long (use dotnet user-secrets or environment variables).");
        }

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidAudience = jwtSettings.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
                ClockSkew = TimeSpan.FromSeconds(30)
            };

            var camelJsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            options.Events = new JwtBearerEvents
            {
                OnChallenge = async ctx =>
                {
                    ctx.HandleResponse();
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    ctx.Response.ContentType = "application/json";
                    var traceId = ctx.HttpContext.Items["CorrelationId"] as string ?? ctx.HttpContext.TraceIdentifier;
                    var resp = ApiResponse<object>.Fail(401, "Authentication is required.", "UNAUTHORIZED", traceId: traceId);
                    await ctx.Response.WriteAsync(JsonSerializer.Serialize(resp, camelJsonOptions));
                },
                OnForbidden = async ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    ctx.Response.ContentType = "application/json";
                    var traceId = ctx.HttpContext.Items["CorrelationId"] as string ?? ctx.HttpContext.TraceIdentifier;
                    var resp = ApiResponse<object>.Fail(403, "You do not have permission to perform this action.", "FORBIDDEN", traceId: traceId);
                    await ctx.Response.WriteAsync(JsonSerializer.Serialize(resp, camelJsonOptions));
                }
            };
        });

        services.AddAuthorization();

        // 5. CORS
        var corsOrigins = configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>()?.AllowedOrigins ?? [];
        services.AddCors(options =>
        {
            options.AddPolicy("FrontendPolicy", policy =>
            {
                if (corsOrigins.Length > 0)
                {
                    policy.WithOrigins(corsOrigins)
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials();
                }
            });
        });

        // 6. Rate Limiting
        var rateLimitJsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, token) =>
            {
                context.HttpContext.Response.ContentType = "application/json";
                var traceId = context.HttpContext.Items["CorrelationId"] as string ?? context.HttpContext.TraceIdentifier;
                var resp = ApiResponse<object>.Fail(429, "Too many requests. Please slow down and try again.", "RATE_LIMIT_EXCEEDED", traceId: traceId);
                await context.HttpContext.Response.WriteAsync(JsonSerializer.Serialize(resp, rateLimitJsonOptions), token);
            };

            options.AddPolicy("auth", httpContext =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = 15,
                        Window = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 3,
                        QueueLimit = 0
                    }));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 180,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));
        });

        // 7. Storage Provider (AzureBlob vs Local dev mirror)
        var storageProvider = configuration.GetValue<string>($"{StorageSettings.SectionName}:Provider") ?? "Local";
        if (string.Equals(storageProvider, "AzureBlob", StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IBlobStorageService, AzureBlobStorageService>();
        else
            services.AddSingleton<IBlobStorageService, LocalBlobStorageService>();

        // 8. Email Provider (Smtp vs DevConsole)
        var emailProvider = configuration.GetValue<string>($"{EmailSettings.SectionName}:Provider") ?? "DevConsole";
        if (string.Equals(emailProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<IEmailService, SmtpEmailService>();
        else
            services.AddScoped<IEmailService, DevConsoleEmailService>();

        // 9. Repositories
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IInvoiceTemplateRepository, InvoiceTemplateRepository>();
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();

        // 10. Domain & Application Services
        services.AddHttpClient<IExchangeRateService, ExchangeRateService>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddSingleton<INumberingRuleEngine, NumberingRuleEngine>();
        services.AddSingleton<IPdfGeneratorService, PdfGeneratorService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IQuotaService, QuotaService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IInvoiceTemplateService, InvoiceTemplateService>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAdminService, AdminService>();

        // 11. Validators & Unified ModelState Error Formatting
        services.AddValidatorsFromAssemblyContaining<Program>();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        services.AddControllers()
            .AddJsonOptions(opts =>
            {
                opts.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                opts.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            })
            .ConfigureApiBehaviorOptions(opts =>
            {
                opts.InvalidModelStateResponseFactory = context =>
                {
                    var errors = context.ModelState
                        .Where(x => x.Value?.Errors.Count > 0)
                        .ToDictionary(
                            kv => kv.Key,
                            kv => kv.Value!.Errors.Select(e => e.ErrorMessage).ToArray());

                    var response = ApiResponse<object>.Fail(
                        StatusCodes.Status400BadRequest,
                        "One or more validation errors occurred.",
                        "VALIDATION_ERROR",
                        errors,
                        context.HttpContext.TraceIdentifier);

                    return new BadRequestObjectResult(response);
                };
            });

        // 12. Health Checks & OpenTelemetry
        services.AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>("sqlserver");

        var obs = configuration.GetSection(ObservabilitySettings.SectionName).Get<ObservabilitySettings>() ?? new ObservabilitySettings();
        services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(obs.ServiceName, serviceVersion: obs.ServiceVersion))
            .WithTracing(t => t.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation())
            .WithMetrics(m => m.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation());

        services.AddOpenApi();

        return services;
    }
}


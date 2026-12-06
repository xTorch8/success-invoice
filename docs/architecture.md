# Success Invoice — System Architecture & Azure Deployment Guide

## 1. Layered Backend Architecture (Controller → Service → Repository)

```text
Controllers/           -> Thin HTTP boundary, route versioning (/api/v1), FluentValidation trigger, ApiResponse<T>
Services/              -> Business workflows, quota checks, custom numbering engine, invoice math, snapshotting, PDF & audit logs
Repositories/          -> Composable EF Core 10 queries, strict column sort allowlists, pagination, persistence
Infrastructure/
  ├── Data/            -> ApplicationDbContext, AuditingSaveChangesInterceptor, DbSeeder
  ├── Identity/        -> ICurrentUserService (claims, IP, correlation ID)
  ├── Storage/         -> IBlobStorageService (AzureBlobStorageService / LocalBlobStorageService)
  ├── Email/           -> IEmailService (SmtpEmailService / DevConsoleEmailService)
  └── Middleware/      -> CorrelationId, SecurityHeaders, GlobalExceptionHandler, ActiveUserMiddleware
```

## 2. Multi-Tenant Isolation & Audit Trail

- Every tenant-owned entity (`Customer`, `Product`, `InvoiceTemplate`, `Invoice`, `UserSubscription`) implements `ITenantEntity` (`UserId`) and `IAuditableEntity` (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `IsActive`).
- `ApplicationDbContext` applies Global Query Filters: `x => x.IsActive && (!CurrentUserId.HasValue || x.UserId == CurrentUserId.Value)`.
- `AuditingSaveChangesInterceptor` intercepts `SavingChanges` / `SavingChangesAsync` to stamp UTC timestamps and actor IDs automatically, protecting `CreatedAt` and `CreatedBy` from accidental mutation on updates.

## 3. Azure Blob Storage Hierarchy

Both containers are provisioned with `PublicAccessType.None` (strictly private):

```text
template-assets/
  └── users/{userId}/templates/{templateId}/
      ├── logos/{assetId}.{png|jpg|webp}
      └── images/{assetId}.{png|jpg|webp}

invoice-pdfs/
  └── users/{userId}/invoices/{yyyy}/{MM}/{invoiceId}_v{revision}.pdf
```

### Switching from Local Mirror to Azure Blob Storage
No code changes are required. Configure the following environment variables in Azure App Service (or `dotnet user-secrets` locally):

```json
{
  "StorageSettings": {
    "Provider": "AzureBlob",
    "UseManagedIdentity": true,
    "AccountUri": "https://<your-storage-account>.blob.core.windows.net",
    "TemplateAssetsContainer": "template-assets",
    "InvoicePdfsContainer": "invoice-pdfs"
  }
}
```
*(Alternatively, set `UseManagedIdentity: false` and provide `StorageSettings:ConnectionString` via Azure Key Vault.)*

## 4. Production Azure Deployment Checklist

1. **Azure Key Vault / App Service Configuration**: Set `ConnectionStrings__DefaultConnection`, `JwtSettings__SecretKey`, `CorsSettings__AllowedOrigins__0`, `EmailSettings__*`, and `StorageSettings__*`.
2. **Managed Identity**: Enable System-Assigned Managed Identity on Azure App Service and grant `Storage Blob Data Contributor` on the Storage Account.
3. **Health Probes**: Point Azure App Service Health Check to `/health/ready` (verifies SQL Server connectivity) and liveness probes to `/health/live`.
4. **HTTPS & HSTS**: Enforce HTTPS-only in Azure App Service; HSTS headers are automatically active outside `Development`.


# Success Invoice: A Multi-Tenant SaaS Platform for Customizable Invoice Design, Governance, and Lifecycle Management

---

Success Invoice | v1.0.0 | Production-Oriented SaaS Architecture

### I. Executive Summary

Small and mid-sized businesses, freelancers, and finance operations teams routinely struggle with fragmented invoicing workflows. Organizations often juggle rigid spreadsheet templates, disconnected customer and product lists, inconsistent invoice numbering schemes, and non-standard paper formats (ranging from A4 corporate billing sheets to A5 service bills and 80 mm thermal receipts). Manual reconciliation across these disconnected tools introduces numbering collisions, calculation errors, inconsistent tax enforcement, and weak audit traceability.

**Success Invoice** addresses these operational challenges through a production-ready, multi-tenant Software-as-a-Service (SaaS) platform engineered on **ASP.NET Core (.NET 10)**, **Microsoft SQL Server**, **Microsoft Azure Blob Storage**, and **React with TypeScript and Tailwind CSS**. The architecture strictly enforces separation of concerns through a **Controller–Service–Repository** backend design paired with a **Freeform 2D Millimeter-Accurate Template Studio** on the frontend.

Every tenant's data is strictly isolated at the database query layer using EF Core Global Query Filters, while universal audit columns (`created_at`, `created_by`, `updated_at`, `updated_by`, `is_active`) are automatically populated on every entity via an EF Core `SaveChangesInterceptor`. Version 1.0.0 establishes a subscription-ready quota engine limiting each user to **2 Master Invoice Templates** out of the box—enabling seamless introduction of tiered paid plans and monthly invoice caps in v2.0.0 without schema refactoring.

### II. Business Context

Modern invoicing platforms must balance two competing imperatives: **visual flexibility** for brand identity and paper sizing, and **transactional determinism** for financial accuracy and compliance. Businesses frequently require bespoke invoice layouts (positioning customer billing blocks, logos, signatures, and custom fields at exact coordinates on A4, A5, A6, Letter, or thermal stationery) alongside strict user-authored numbering conventions (such as `INV/{YYYY}/{MM}/{CUST_CODE}-{SEQ:4}` with monthly resets).

At the same time, historical invoices must remain immutable financial records. Updating a customer's address, changing a product's base price, or editing a template layout must never retroactively alter previously generated invoices. Success Invoice solves this by combining a flexible JSON-backed template schema with **server-side deterministic financial calculation** and **immutable entity snapshotting**.

### III. Problem Statement

Conventional invoicing tools suffer from four core limitations:

- **Layout Rigidity** — Most SaaS invoicing tools lock users into fixed A4/Letter templates where blocks such as customer information or totals cannot be freely repositioned or sized for compact paper formats.
- **Numbering & Rule Inconsistency** — Teams are forced into vendor-dictated numbering prefixes rather than defining their own token patterns, reset frequencies, and required custom fields.
- **Data Isolation & Audit Gaps** — Multi-user applications without enforced tenant scoping and automatic audit metadata risk cross-tenant leakage and lack administrative accountability.
- **Fragile Financial State** — Client-side arithmetic and mutable live references to master data can silently distort past invoices whenever product prices or customer details change.

### IV. Project Objectives

The platform is engineered to:

1. Deliver secure authentication using **ASP.NET Core Identity** with mandatory email confirmation, password reset, selectable job profiles, JWT access tokens, and rotated `HttpOnly` refresh cookies.
2. Provide tenant-isolated CRUD management for **Master Customers**, **Master Products** (including dynamic `OtherInformation` key-value attributes), **Master Invoice Templates**, and **Invoices**.
3. Empower users with a **Freeform 2D Drag-and-Drop Template Studio** supporting flexible paper sizes (A4, A5, A6, Letter, Half-Letter, Thermal 80 mm / 58 mm, and custom W×H mm) and user-authored invoice numbering rules.
4. Enforce template rules deterministically on the server during invoice creation/updates and render matching PDFs via **QuestPDF** cached in **Azure Blob Storage** (with a mirrored local development storage provider).
5. Enforce a **2-template quota in v1.0.0** backed by an extensible `SubscriptionPlans` / `UserSubscriptions` model ready for v2.0.0 monetization.
6. Provide actionable **User Dashboard** analytics (revenue, outstanding, overdue, estimated gross profit) and a role-protected **Admin Dashboard** (monitoring, user activation/deactivation, quota overrides, and audit trail).
7. Standardize all tables with search, filters, ascending/descending sorting across every column, and selectable pagination (`10`, `25`, `50`, `100` — default `10`).

### V. Requirements

#### A. Functional Requirements

| ID    | Requirement               | Description                                                                                                                                                                                   |
| ----- | ------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| FR-01 | Authentication & Identity | Register (Full Name, selectable Job dropdown, Company, Email, Password, Confirm Password), Login, Email Confirmation, Resend Confirmation, Forgot/Reset Password via ASP.NET Core Identity.   |
| FR-02 | User Dashboard            | Displays KPI cards (paid revenue, outstanding, overdue, gross profit estimate, quota usage), monthly revenue trends, and top customers/products.                                              |
| FR-03 | Master Customer           | Tenant-isolated CRUD with Customer ID, Full Name, Email, Phone, Address, Tax ID, and dynamic `OtherInformation` key-value pairs.                                                              |
| FR-04 | Master Product            | Tenant-isolated CRUD with Product ID, Name, Description, Unit of Measurement, Production Cost, Base Price, Tax Rate, Currency, and dynamic `OtherInformation`.                                |
| FR-05 | Master Invoice Template   | Drag-and-drop 2D canvas with arbitrary element placement, custom paper sizes (A4/A5/A6/Letter/Thermal/Custom mm), logo upload, user-defined numbering rules, and v1.0.0 max-2 template quota. |
| FR-06 | Invoices                  | Template-rule-validated CRUD with auto-generated numbers, server-side calculations, immutable snapshots, status lifecycle (`Draft`, `Sent`, `Paid`, `Overdue`, `Cancelled`), and PDF export.  |
| FR-07 | Admin Dashboard           | Role-restricted platform overview, user directory, instant user activation/deactivation, per-user quota overrides, system health probes, and audit log viewer.                                |
| FR-08 | Universal Table Controls  | All data tables provide debounced search, contextual filters, per-column ascending/descending sorting, and pagination (`10`, `25`, `50`, `100`; default `10`).                                |

#### B. Non-Functional Requirements

| Category      | Requirement                                                                                                                                                                                                                                |
| ------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Security      | Strong Identity password & lockout policies, short-lived JWT + rotated `HttpOnly` refresh cookies, instant active-user revocation middleware, sliding-window rate limiting, magic-byte file upload validation, and zero hardcoded secrets. |
| Multi-Tenancy | Strict row-level isolation enforced automatically via EF Core Global Query Filters on `UserId` and `IsActive`.                                                                                                                             |
| Traceability  | Universal audit columns (`created_at`, `created_by`, `updated_at`, `updated_by`, `is_active`) on every table plus structured Serilog logs, Correlation IDs, OpenTelemetry instrumentation, and persistent `AuditLogs`.                     |
| Extensibility | Clean Controller–Service–Repository layering, pluggable `IBlobStorageService` (`Local` / `AzureBlob`) and `IEmailService` (`DevConsole` / `Smtp`), and v2.0.0-ready subscription tables.                                                   |
| Usability     | Consistent Baby Blue design system (`#EEF6FF`–`#172554`) with AAA typography contrast, responsive mobile drawer navigation, and clear loading, empty, error, and success states.                                                           |

### VI. System Design

```mermaid
flowchart TB
    subgraph Client["Frontend SPA (SuccessInvoice.Client.esproj)"]
        SPA["React 19 + TypeScript + Vite + Tailwind CSS<br/>Baby Blue Theme • Freeform 2D Canvas • Recharts"]
    end

    subgraph Edge["Ingress & Security Pipeline"]
        MW["HTTPS • CORS • Security Headers • Correlation ID<br/>Rate Limiting • GlobalExceptionHandler • JWT & ActiveUser Check"]
    end

    subgraph Backend["ASP.NET Core (.NET 10) Web API (SuccessInvoice.csproj)"]
        CTRL["Controllers (/api/v1/*)<br/>Unified Envelope: is_success, status_code, payload, error, message"]
        SVC["Services Layer<br/>Auth • Quota • NumberingRuleEngine • Customer • Product<br/>Template • Invoice • PdfGenerator • Dashboard • Admin"]
        REPO["Repositories & Infrastructure<br/>EF Core 10 + AuditingInterceptor + Tenant Filters<br/>IBlobStorageService • IEmailService • AuditLogService"]
        CTRL --> SVC --> REPO
    end

    subgraph Cloud["Persistence & Azure Services"]
        SQL[("Microsoft SQL Server<br/>(Local SQL / Azure SQL)")]
        BLOB[("Azure Blob Storage / Local Mirror<br/>template-assets & invoice-pdfs")]
        SMTP["SMTP / DevConsole Email"]
        OBS["Serilog • OpenTelemetry • /health"]
    end

    SPA -->|HTTPS REST + HttpOnly Cookie| MW --> CTRL
    REPO --> SQL
    REPO --> BLOB
    SVC --> SMTP
    MW -.-> OBS
```

Detailed technical documentation is maintained in:

- [Architecture & Azure Deployment Guide](docs/architecture.md)
- [REST API Reference](docs/api-reference.md)
- [Business Rules & Template Engine Specification](docs/business-rules.md)

### VII. Data Architecture

Every entity table implements universal audit columns (`created_at`, `created_by`, `updated_at`, `updated_by`, `is_active`), populated automatically by `AuditingSaveChangesInterceptor`.

```mermaid
erDiagram
    ASP_NET_USERS {
        UNIQUEIDENTIFIER id PK
        NVARCHAR email UK
        NVARCHAR full_name
        NVARCHAR job_title
        NVARCHAR company_name
        BIT email_confirmed
        DATETIME2 last_login_at
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    REFRESH_TOKENS {
        UNIQUEIDENTIFIER id PK
        UNIQUEIDENTIFIER user_id FK
        NVARCHAR token_hash UK
        DATETIME2 expires_at
        DATETIME2 revoked_at
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    SUBSCRIPTION_PLANS {
        UNIQUEIDENTIFIER id PK
        NVARCHAR code UK
        NVARCHAR name
        INT max_invoice_templates
        INT max_monthly_invoices
        DECIMAL monthly_price
        NVARCHAR currency
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    USER_SUBSCRIPTIONS {
        UNIQUEIDENTIFIER id PK
        UNIQUEIDENTIFIER user_id FK
        UNIQUEIDENTIFIER plan_id FK
        NVARCHAR status
        INT template_limit_override
        INT monthly_invoice_limit_override
        DATETIME2 starts_at
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    CUSTOMERS {
        UNIQUEIDENTIFIER id PK
        UNIQUEIDENTIFIER user_id FK
        NVARCHAR customer_code
        NVARCHAR full_name
        NVARCHAR email
        NVARCHAR phone_number
        NVARCHAR address
        NVARCHAR tax_id
        NVARCHAR other_information_json
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    PRODUCTS {
        UNIQUEIDENTIFIER id PK
        UNIQUEIDENTIFIER user_id FK
        NVARCHAR product_code
        NVARCHAR name
        NVARCHAR description
        NVARCHAR unit_of_measurement
        DECIMAL production_cost
        DECIMAL base_price
        DECIMAL default_tax_rate
        NVARCHAR currency
        NVARCHAR other_information_json
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    INVOICE_TEMPLATES {
        UNIQUEIDENTIFIER id PK
        UNIQUEIDENTIFIER user_id FK
        NVARCHAR name
        NVARCHAR page_size_preset
        DECIMAL page_width_mm
        DECIMAL page_height_mm
        NVARCHAR orientation
        NVARCHAR logo_blob_path
        NVARCHAR layout_schema_json
        NVARCHAR rules_json
        INT next_sequence_number
        NVARCHAR last_sequence_reset_key
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    INVOICES {
        UNIQUEIDENTIFIER id PK
        UNIQUEIDENTIFIER user_id FK
        UNIQUEIDENTIFIER template_id FK
        UNIQUEIDENTIFIER customer_id FK
        NVARCHAR invoice_number
        NVARCHAR status
        DATE issue_date
        DATE due_date
        NVARCHAR currency
        DECIMAL subtotal
        DECIMAL discount_amount
        DECIMAL tax_amount
        DECIMAL total_amount
        DECIMAL paid_amount
        NVARCHAR custom_fields_json
        NVARCHAR customer_snapshot_json
        NVARCHAR template_snapshot_json
        NVARCHAR pdf_blob_path
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    INVOICE_ITEMS {
        UNIQUEIDENTIFIER id PK
        UNIQUEIDENTIFIER invoice_id FK
        UNIQUEIDENTIFIER product_id FK
        INT sort_order
        NVARCHAR product_code_snapshot
        NVARCHAR product_name_snapshot
        NVARCHAR unit_of_measurement_snapshot
        DECIMAL quantity
        DECIMAL unit_price
        DECIMAL production_cost_snapshot
        DECIMAL discount_amount
        DECIMAL tax_rate
        DECIMAL line_total
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    AUDIT_LOGS {
        UNIQUEIDENTIFIER id PK
        UNIQUEIDENTIFIER actor_user_id FK
        NVARCHAR actor_email
        NVARCHAR action
        NVARCHAR entity_type
        NVARCHAR entity_id
        NVARCHAR metadata_json
        NVARCHAR ip_address
        NVARCHAR correlation_id
        BIT is_active
        DATETIME2 created_at
        UNIQUEIDENTIFIER created_by
        DATETIME2 updated_at
        UNIQUEIDENTIFIER updated_by
    }

    ASP_NET_USERS ||--o{ REFRESH_TOKENS : holds
    ASP_NET_USERS ||--o{ USER_SUBSCRIPTIONS : subscribes
    SUBSCRIPTION_PLANS ||--o{ USER_SUBSCRIPTIONS : defines
    ASP_NET_USERS ||--o{ CUSTOMERS : owns
    ASP_NET_USERS ||--o{ PRODUCTS : owns
    ASP_NET_USERS ||--o{ INVOICE_TEMPLATES : designs
    ASP_NET_USERS ||--o{ INVOICES : issues
    INVOICE_TEMPLATES ||--o{ INVOICES : governs
    CUSTOMERS ||--o{ INVOICES : billed_to
    INVOICES ||--o{ INVOICE_ITEMS : contains
    PRODUCTS ||--o{ INVOICE_ITEMS : referenced_by
    ASP_NET_USERS ||--o{ AUDIT_LOGS : triggers
```

### VIII. Implementation

#### A. Unified Solution Structure

Backend, Frontend, and Automated Tests reside inside one Visual Studio solution ([`success-invoice.slnx`](success-invoice.slnx)):

- `success-invoice/` — ASP.NET Core (.NET 10) Web API (`SuccessInvoice.csproj`)
- `success-invoice-client/` — React + TypeScript + Vite SPA (`SuccessInvoice.Client.esproj`)
- `success-invoice-tests/` — Backend xUnit test suite (`SuccessInvoice.Tests.csproj`)

#### B. Database & Azure Blob Storage

- **Microsoft SQL Server**: Accessed via Entity Framework Core 10 with retry-on-failure resilience, filtered unique indexes (`WHERE IsActive = 1`), optimistic concurrency (`RowVersion` on templates), and automatic audit tracking.
- **Azure Blob Storage (`IBlobStorageService`)**:
  - `template-assets` (private container): `users/{userId}/templates/{templateId}/logos/{assetId}.{ext}` and `.../images/{assetId}.{ext}`
  - `invoice-pdfs` (private container): `users/{userId}/invoices/{yyyy}/{MM}/{invoiceId}_v{revision}.pdf`
  - **Seamless Dev/Prod Parity**: Set `StorageSettings:Provider` to `"Local"` in Development (writes to `.local-storage/` with the exact same virtual folder layout) and switch to `"AzureBlob"` in Azure with zero code changes.

#### C. Backend API (.NET 10)

Structured cleanly around **Controller → Service → Repository**:

- **Uniform API Envelope**: Every endpoint and error handler emits `{ is_success, status_code, payload, error, message }`.
- **Customizable Numbering Engine**: `NumberingRuleEngine` validates and evaluates user-defined patterns (`{YYYY}`, `{YY}`, `{MM}`, `{DD}`, `{CUST_CODE}`, `{SEQ:n}`, `{RAND:n}`) with `Never` / `Yearly` / `Monthly` / `Daily` sequence resets.
- **PDF Rendering**: `PdfGeneratorService` (QuestPDF) dynamically sizes pages to exact millimeter dimensions (`PageWidthMm × PageHeightMm`), supporting everything from A4 corporate layouts down to 58 mm thermal receipts.
- **Observability & Security**: Serilog structured logging with Correlation IDs, OpenTelemetry tracing/metrics, `/health/live` & `/health/ready` endpoints, sliding-window rate limiting, strict CORS, and `ActiveUserMiddleware` for immediate account deactivation enforcement.

#### D. Frontend SPA (React + TypeScript + Tailwind CSS)

- **Baby Blue Design System**: Built directly from the `#EEF6FF` (`50`) through `#172554` (`900`) Baby Blue scale with AAA contrast headings (`12.9:1`), responsive collapsible sidebar/drawer, and clean loading/empty/error states.
- **Reusable `<DataTable />`**: Consistent across all data modules with debounced search, contextual filters, clickable ascending/descending sorting on every column, and `10 / 25 / 50 / 100` pagination.
- **Freeform 2D Template Studio**: Interactive millimeter-grid canvas where users drag and resize any block (Customer Info, Logo, Invoice Meta, Line Items Table, Totals, Notes, Signature, Custom Text, Dynamic Tokens) freely across any paper size.

### IX. Local Setup & Verification

#### Prerequisites

- `.NET 10 SDK`
- `Node.js 20+` and `npm`
- Local **Microsoft SQL Server** (LocalDB, SQL Server Express, or Developer Edition)

#### 1. Configure Secrets (No Hardcoded Credentials)

```powershell
cd success-invoice
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\mssqllocaldb;Database=SuccessInvoiceDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
dotnet user-secrets set "JwtSettings:SecretKey" "YOUR-STRONG-RANDOM-SECRET-KEY-AT-LEAST-32-CHARACTERS"
# Optional: Seed an initial Admin account
dotnet user-secrets set "SeedAdminSettings:Enabled" "true"
dotnet user-secrets set "SeedAdminSettings:Email" "admin@yourdomain.com"
dotnet user-secrets set "SeedAdminSettings:Password" "StrongAdminPass1!"
```

#### 2. Apply Database Migrations & Run Backend / Frontend

```powershell
# Apply EF Core migrations manually to Local SQL Server
dotnet ef database update --project success-invoice/SuccessInvoice.csproj

# Terminal 1 — Backend API (seeds roles & FREE plan after migrations are applied)
dotnet run --project success-invoice/SuccessInvoice.csproj

# Terminal 2 — Frontend SPA (http://localhost:5173, proxies /api to backend)
npm --prefix success-invoice-client install
npm --prefix success-invoice-client run dev
```

_(In Development mode with `EmailSettings:Provider = "DevConsole"`, email confirmation and password reset links are logged cleanly to the backend console.)_

#### 3. Run Automated Unit Tests

```powershell
# Backend xUnit tests (15 tests)
dotnet test success-invoice-tests/SuccessInvoice.Tests.csproj

# Frontend Vitest + React Testing Library tests (8 tests)
npm --prefix success-invoice-client run test
npm --prefix success-invoice-client run build
npm --prefix success-invoice-client run lint
```

### X. Azure Cost Analysis (Estimated Baseline)

For an early-stage production deployment serving ~500 active SMB users generating ~5,000 invoices/month:

| Azure Resource                         | Tier / Configuration                        | Estimated Monthly Cost |
| -------------------------------------- | ------------------------------------------- | ---------------------- |
| Azure App Service (Backend API)        | B1 Linux Plan (1 vCPU, 1.75 GB RAM)         | ~\$13/month            |
| Azure Static Web Apps (Frontend SPA)   | Free / Standard Tier                        | \$0–\$9/month          |
| Azure SQL Database                     | Basic / Serverless GP_S_Gen5_1 (auto-pause) | \$5–\$25/month         |
| Azure Blob Storage (Hot LRS)           | ~5 GB logos & cached PDFs                   | < \$1/month            |
| Azure Application Insights & Key Vault | Pay-as-you-go (< 5 GB logs/month)           | \$0–\$5/month          |
| **Total Infrastructure Footprint**     | **Production-ready multi-tenant SaaS**      | **~\$19–\$53/month**   |

### XI. Conclusion

Success Invoice delivers a complete, production-oriented SaaS foundation that balances high visual customizability with deterministic accounting integrity. By uniting ASP.NET Core (.NET 10), SQL Server, Azure Blob Storage, QuestPDF, and a Baby Blue React + TypeScript SPA inside a single maintainable solution—and backing it with automated unit tests across both tiers—the platform is ready for immediate local operation, Azure cloud deployment, and frictionless evolution into subscription-tiered v2.0.0 capabilities.

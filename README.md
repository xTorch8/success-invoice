# Success Invoice: A Multi-Tenant Web Platform for Precision Invoice Design, Multi-Currency Billing, and Financial Governance

---

Evan Santosa | 2026 | Portfolio Project

### I. Executive Summary

Managing invoices sounds simple until a business grows beyond a handful of clients. Freelancers, small businesses, and finance teams often end up juggling fragile spreadsheets, disconnected customer and product lists, inconsistent invoice numbers, mixed currencies, and different paper formats—from standard A4 billing sheets to 58 mm thermal receipts. Over time, that manual patchwork leads to numbering mistakes, calculation errors, currency mismatches, and poor auditability.

**Success Invoice** solves this by bringing **visual design freedom** and **strict financial reliability** together in one multi-tenant web platform. Built with **ASP.NET Core (.NET 10)**, **Microsoft SQL Server (EF Core 10)**, **Azure Blob Storage**, **QuestPDF**, and **React 19 with TypeScript and Tailwind CSS v4**, it lets users design custom invoice layouts down to the millimeter while keeping every calculation, exchange rate, and historical record locked and verified on the server.

Under the hood, the platform is built with production discipline: automatic tenant isolation at the database layer, tamper-resistant audit trails, a resilient 18-currency exchange-rate engine, customizable invoice numbering rules, a role-protected Admin Console, and **42 automated tests** across backend and frontend.

### II. Business Context

Invoicing tools usually force an awkward compromise. Design-focused tools let you make invoices look great, but they rarely enforce strict accounting rules, custom numbering sequences, or reliable multi-currency tracking. Accounting-focused tools get the numbers right, but lock you into rigid A4 or Letter templates that do not fit every brand or receipt printer.

On top of that, an invoice is a legal and financial record—once issued, it should never silently change. Updating a customer's address, raising a product's price, editing a template layout, or seeing exchange rates shift the next day must never alter past invoices. Success Invoice is built around this exact principle: flexible templates on the surface, immutable and server-verified data underneath.

### III. Problem Statement

Everyday invoicing workflows commonly break down in four places:

- **Rigid Layouts** — Most invoicing tools trap users in fixed A4 or Letter layouts, making it difficult to freely place logos, billing blocks, custom fields, or design for A5, A6, or thermal receipt paper.
- **Inconsistent Numbering** — Businesses are often stuck with rigid numbering formats instead of defining their own patterns (like `INV/2026/05/ACME-0001`), reset schedules, and required custom fields.
- **Multi-Currency Headaches** — Billing international clients or combining products priced in different currencies usually means manual math, inconsistent rounding, and messy revenue dashboards.
- **Weak Isolation & Fragile Records** — Without strict per-user data boundaries, audit trails, and frozen invoice snapshots, multi-user systems risk data leaks and accidental changes to historical bills.

Success Invoice tackles all four issues by enforcing tenant separation and audit tracking at the database level, running all financial and FX math on the server, and rendering 1:1 millimeter-accurate PDFs directly from frozen invoice snapshots.

### IV. Project Objectives

This project was built to:

1. Provide secure account management with **ASP.NET Core Identity**, email confirmation, lockout protection, JWT access tokens, rotated `HttpOnly` refresh cookies, and instant account deactivation.
2. Give each user an isolated workspace to manage **Customers**, **Products** (with custom key-value attributes), **Company Profile Settings**, **Invoice Templates**, and **Invoices**.
3. Offer a **Freeform 2D Template Studio** where users can drag, resize, rotate, and style elements on A4, A5, A6, Letter, Half-Letter, 80 mm / 58 mm thermal, or custom-sized paper—complete with custom invoice numbering rules.
4. Handle **18 currencies** cleanly—including zero-decimal currencies like IDR, JPY, VND, and KRW—using live exchange rates with automatic fallback and real-time dashboard conversion.
5. Keep all financial math on the server and export matching PDFs via **QuestPDF**, cached in private **Azure Blob Storage** containers.
6. Include a **quota-ready plan system** (defaulting to 2 templates per user in v1.0.0) and a role-protected **Admin Console** for user management, quota overrides, health monitoring, and audit logs.
7. Maintain reliability through **42 automated tests** across backend and frontend, structured logging, OpenTelemetry tracing, and health checks.

### V. Requirements

#### A. Functional Requirements

| ID    | Requirement               | Description                                                                                                                                                                    |
| ----- | ------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| FR-01 | Authentication & Identity | Sign up (with selectable job role and company info), sign in, email confirmation, resend confirmation, and forgot/reset password via ASP.NET Core Identity.                    |
| FR-02 | Company Profile           | Save company name, address, phone, email, tax ID, logo, and default currency so they automatically populate across templates and PDFs.                                         |
| FR-03 | User Dashboard            | Track total billed, paid revenue, outstanding, overdue, estimated gross profit, template quota, monthly trends, and top customers/products—converted to any chosen currency.   |
| FR-04 | Master Customers          | Manage per-user customer records with code, contact details, tax ID, and flexible custom key-value fields.                                                                     |
| FR-05 | Master Products           | Manage per-user products with code, unit of measurement, production cost, base price, default tax rate, currency, and custom key-value fields.                                 |
| FR-06 | 2D Template Studio        | Design custom invoice layouts on a millimeter-accurate 2D canvas with flexible paper sizes, 12 vector shapes, logo/image uploads, custom numbering rules, and template quotas. |
| FR-07 | Multi-Currency & FX       | Support 18 currencies with live exchange rates, on-demand conversion, cross-currency invoice line items, and saved per-line FX snapshots.                                      |
| FR-08 | Invoices & PDF Export     | Create and manage invoices (`Draft`, `Sent`, `Paid`, `Overdue`, `Cancelled`) with auto-numbering, server-side totals, frozen snapshots, and downloadable QuestPDF files.       |
| FR-09 | Admin Console             | Role-restricted admin area for platform metrics, user activation/deactivation, per-user quota overrides, live health status, and searchable audit logs.                        |
| FR-10 | Consistent Tables         | Every data table supports debounced search, filters, ascending/descending sorting on every column, and pagination (`10`, `25`, `50`, `100`; default `10`).                     |

#### B. Non-Functional Requirements

| Category           | Requirement                                                                                                                                                                        |
| ------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Security           | Strong password/lockout rules, short-lived JWT + rotated `HttpOnly` refresh cookies, instant deactivation middleware, rate limiting, magic-byte file checks, no hardcoded secrets. |
| Multi-Tenancy      | Automatic row-level isolation enforced by EF Core Global Query Filters on `UserId` and `IsActive`, backed by filtered unique indexes (`WHERE IsActive = 1`).                       |
| Financial Accuracy | All financial math runs on the server with currency-aware rounding (`AwayFromZero`), optimistic concurrency (`RowVersion`), and immutable JSON snapshots on invoices.              |
| Resilience         | SQL Server retry-on-failure and a 3-tier FX fallback chain so temporary network or third-party API outages never interrupt invoicing.                                              |
| Traceability       | Automatic audit columns on every table plus structured Serilog logs, Correlation IDs, OpenTelemetry instrumentation, and persistent `AuditLogs`.                                   |
| Maintainability    | Clean Controller–Service–Repository layering with swappable storage (`Local` / `AzureBlob`) and email (`DevConsole` / `Smtp`) providers.                                           |
| Usability          | Clean Baby Blue visual system (`#EEF6FF`–`#172554`) with high-contrast typography, responsive mobile navigation, and clear loading, empty, and error states.                       |
| Testability        | Automated unit and component test suites covering core backend engines, multi-tenancy, PDF rendering, FX math, and frontend workflows.                                             |

### VI. System Design

```mermaid
flowchart TB
    subgraph Client["Frontend SPA (SuccessInvoice.Client.esproj)"]
        SPA["React 19 + TypeScript 5.8 + Vite 6 + Tailwind CSS v4<br/>Baby Blue Theme • 1:1 Millimeter 2D Studio • Recharts • Multi-Currency UI"]
    end

    subgraph Edge["Ingress, Security & Observability Pipeline"]
        MW["ForwardedHeaders • CorrelationId • SecurityHeaders • Serilog<br/>CORS • GlobalExceptionHandler • Rate Limiting (15/min Auth, 180/min Global)<br/>JWT Bearer + ActiveUserMiddleware • OpenTelemetry • /health/live & /health/ready"]
    end

    subgraph Backend["ASP.NET Core (.NET 10) Web API (SuccessInvoice.csproj)"]
        CTRL["Versioned Controllers (/api/v1/*)<br/>Auth • Currencies • Customers • Products • Templates • Invoices • Dashboard • Admin<br/>Unified Envelope: { is_success, status_code, payload, error, message }"]
        SVC["Services Layer<br/>Auth & Token Rotation • Quota • NumberingRuleEngine • ExchangeRateService (3-Tier FX)<br/>Customer • Product • Template • Invoice • PdfGenerator (QuestPDF) • Dashboard • Admin"]
        REPO["Repositories & Infrastructure<br/>EF Core 10 + AuditingSaveChangesInterceptor + Global Tenant Filters<br/>FluentValidation • IBlobStorageService • IEmailService • AuditLogService"]
        CTRL --> SVC --> REPO
    end

    subgraph External["Persistence & Cloud Integrations"]
        SQL[("Microsoft SQL Server<br/>(LocalDB / Azure SQL)")]
        BLOB[("Azure Blob Storage / Local Mirror<br/>template-assets & invoice-pdfs")]
        FX["Live FX Provider API<br/>(Cached + 3-Tier Fallback)"]
        SMTP["SMTP (MailKit) / DevConsole Email"]
    end

    SPA -->|HTTPS REST + HttpOnly Cookie| MW --> CTRL
    REPO --> SQL
    REPO --> BLOB
    SVC --> FX
    SVC --> SMTP
```

Detailed technical documentation is maintained in:

- [System Architecture & Azure Deployment Guide](docs/architecture.md)
- [REST API Reference (`/api/v1`)](docs/api-reference.md)
- [Business Rules & Template Engine Specification](docs/business-rules.md)

### VII. Data Architecture

Every entity table implements universal audit columns (`created_at`, `created_by`, `updated_at`, `updated_by`, `is_active`), populated automatically by `AuditingSaveChangesInterceptor` while protecting `created_at` and `created_by` from accidental mutation on updates.

```mermaid
erDiagram
    ASP_NET_USERS {
        UNIQUEIDENTIFIER id PK
        NVARCHAR email UK
        NVARCHAR full_name
        NVARCHAR job_title
        NVARCHAR company_name
        NVARCHAR company_address
        NVARCHAR company_phone
        NVARCHAR company_email
        NVARCHAR company_tax_id
        NVARCHAR company_logo_blob_path
        NVARCHAR default_currency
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
        NVARCHAR replaced_by_token_hash
        NVARCHAR created_by_ip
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
        DATETIME2 ends_at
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
        NVARCHAR margins_json
        NVARCHAR logo_blob_path
        NVARCHAR layout_schema_json
        NVARCHAR rules_json
        INT next_sequence_number
        NVARCHAR last_sequence_reset_key
        ROWVERSION row_version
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
        DATETIME2 exchange_rate_timestamp_utc
        DECIMAL subtotal
        DECIMAL discount_amount
        DECIMAL tax_amount
        DECIMAL total_amount
        DECIMAL paid_amount
        DATETIME2 paid_at
        NVARCHAR custom_fields_json
        NVARCHAR customer_snapshot_json
        NVARCHAR template_snapshot_json
        NVARCHAR pdf_blob_path
        INT pdf_revision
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
        NVARCHAR source_currency
        DECIMAL source_unit_price
        DECIMAL exchange_rate_applied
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

Core EF Core configuration and seeding files:

- [`ApplicationDbContext.cs`](success-invoice/Infrastructure/Data/ApplicationDbContext.cs) — Schema configuration, filtered unique indexes, and Global Query Filters
- [`AuditingSaveChangesInterceptor.cs`](success-invoice/Infrastructure/Data/AuditingSaveChangesInterceptor.cs) — Automatic audit metadata stamping and creation-field immutability
- [`DbSeeder.cs`](success-invoice/Infrastructure/Data/DbSeeder.cs) — Startup role and baseline subscription plan seeding

### VIII. Implementation

#### A. Persistence, Multi-Tenancy, and Storage

- **SQL Server & EF Core 10**: Configured with retry-on-failure resilience, filtered unique indexes (`WHERE [IsActive] = 1`) for soft-delete code reuse, optimistic concurrency (`RowVersion`) on `InvoiceTemplates` to guard sequence increments, and centralized Global Query Filters (`x => x.IsActive && (!CurrentUserId.HasValue || x.UserId == CurrentUserId.Value)`) to enforce tenant isolation across every query.
- **Private Blob Storage Abstraction**: `IBlobStorageService` stores assets and revisioned PDFs in private containers (`PublicAccessType.None`) under `users/{userId}/templates/...` and `users/{userId}/invoices/{yyyy}/{MM}/{invoiceId}_v{revision}.pdf`. Switching `StorageSettings:Provider` between `"Local"` (filesystem mirror) and `"AzureBlob"` (Managed Identity or Key Vault) requires zero code changes.

#### B. Backend API, Domain Engines, and Production Hardening

Built on **ASP.NET Core (.NET 10)** inside a unified solution ([`success-invoice.slnx`](success-invoice.slnx)) using a strict **Controller → Service → Repository** architecture with FluentValidation, server-side sort allowlists, and a uniform API envelope (`{ is_success, status_code, payload, error, message }`):

- **3-Tier Resilient FX Engine**: [`CurrencyCatalog`](success-invoice/Domain/Constants/CurrencyCatalog.cs) and [`ExchangeRateService`](success-invoice/Services/Implementations/ExchangeRateService.cs) support 18 ISO currencies (including zero-decimal IDR, JPY, VND, KRW with `MidpointRounding.AwayFromZero`). Live FX rates are cached in `IMemoryCache`, degrade to a thread-safe last-known-good snapshot on upstream errors, and fall back to baseline rates on cold-start outages. Invoices persist per-line `SourceCurrency`, `SourceUnitPrice`, `ExchangeRateApplied`, and `ExchangeRateTimestampUtc`.
- **Numbering, Billing & QuestPDF Engine**: [`NumberingRuleEngine`](success-invoice/Services/Implementations/NumberingRuleEngine.cs) evaluates compiled-regex tokens (`{YYYY}`, `{YY}`, `{MM}`, `{DD}`, `{CUST_CODE}`, `{SEQ:n}`, cryptographic `{RAND:n}`) with `Never` / `Yearly` / `Monthly` / `Daily` resets. [`InvoiceService`](success-invoice/Services/Implementations/InvoiceService.cs) computes all totals server-side and freezes customer/template/item snapshots. [`PdfGeneratorService`](success-invoice/Services/Implementations/PdfGeneratorService.cs) renders exact millimeter coordinates, 12 SVG vector shapes, gradients, logos, and custom fields to cached PDFs.
- **Security & Observability**: Hardened in [`Program.cs`](success-invoice/Program.cs) and [`ServiceCollectionExtensions.cs`](success-invoice/Extensions/ServiceCollectionExtensions.cs) with ASP.NET Core Identity, short-lived JWT + SHA-256 rotated `HttpOnly` refresh cookies, `ActiveUserMiddleware` for immediate deactivation revocation, IP-partitioned rate limiting (`15 req/min` auth, `180 req/min` global), magic-byte upload checks, security headers, Correlation IDs, Serilog structured logging, OpenTelemetry tracing/metrics, and `/health/live` + `/health/ready` probes.

#### C. Frontend SPA and 2D Template Studio

Engineered with **React 19**, **TypeScript 5.8**, **Vite 6**, **Tailwind CSS v4**, **React Router v7**, and **Recharts**:

- **1:1 Millimeter 2D Studio**: [`FreeformCanvas.tsx`](success-invoice-client/src/components/invoices/FreeformCanvas.tsx), [`StudioLeftPanel.tsx`](success-invoice-client/src/components/invoices/StudioLeftPanel.tsx), and [`StudioRightInspector.tsx`](success-invoice-client/src/components/invoices/StudioRightInspector.tsx) provide drag-and-drop placement, 8-way resizing, free rotation, snap-to-grid, magnetic alignment guides, rulers, zoom, lock/unlock, multi-select, z-index layering, undo/redo, 12 vector shapes, angled gradients, and live invoice preview.
- **Standardized UI & Governance**: Shared [`DataTable.tsx`](success-invoice-client/src/components/ui/DataTable.tsx) (debounced search, filters, per-column sorting, `10/25/50/100` pagination), [`DynamicKeyValueEditor.tsx`](success-invoice-client/src/components/ui/DynamicKeyValueEditor.tsx), multi-currency analytics ([`DashboardPage.tsx`](success-invoice-client/src/pages/dashboard/DashboardPage.tsx)), company branding ([`SettingsPage.tsx`](success-invoice-client/src/pages/settings/SettingsPage.tsx)), and role-guarded administration ([`AdminDashboardPage.tsx`](success-invoice-client/src/pages/admin/AdminDashboardPage.tsx)).

#### D. Automated Quality Assurance

Verified by **42 automated tests** across 12 focused suites:

- **Backend (22 xUnit tests)**: `AuditingAndPdfTests` (6), `NumberingRuleEngineTests` (5), `DynamicMultiCurrencyTests` (4), `InvoiceCalculationAndRulesTests` (3), `QuotaServiceTests` (2), `TenantIsolationAndSortingTests` (2).
- **Frontend (20 Vitest + RTL tests)**: `CurrencyAndMultiCurrency` (6), `TemplateDefaultsAndCanvas` (6), `DataTable` (2), `DynamicKeyValueEditor` (2), `InvoicesStatusAndDashboard` (2), `RegisterPage` (2).

### IX. Cost Analysis

#### A. Baseline Assumptions

To estimate what it would cost to host Success Invoice on **Microsoft Azure**, the numbers below model an early-stage deployment:

- **Active Users**: ~500 small businesses and freelancers.
- **Monthly Invoices**: ~5,000 generated and cached PDF invoices per month (~100 KB each).
- **Storage**: ~5 GB of hot blob storage for logos, template images, and cached PDFs.
- **FX Rates**: Open exchange-rate endpoint cached in memory, keeping outbound API calls under ~50/day (\$0/month).

#### B. Infrastructure and Storage Cost Breakdown

| Azure Resource                         | Tier / Configuration                                          | Estimated Monthly Cost |
| -------------------------------------- | ------------------------------------------------------------- | ---------------------- |
| Azure App Service (Backend API)        | B1 Linux Plan (1 vCPU, 1.75 GB RAM) + Managed Identity        | ~\$13/month            |
| Azure Static Web Apps (Frontend SPA)   | Free / Standard Tier                                          | \$0–\$9/month          |
| Azure SQL Database                     | Basic / Serverless `GP_S_Gen5_1` (auto-pause)                 | \$5–\$25/month         |
| Azure Blob Storage (Hot LRS)           | Private `template-assets` & `invoice-pdfs` containers (~5 GB) | < \$1/month            |
| Azure Application Insights & Key Vault | Pay-as-you-go (< 5 GB logs/month)                             | \$0–\$5/month          |
| **Total Infrastructure Footprint**     | **Production-oriented multi-tenant web platform**             | **~\$19–\$53/month**   |

#### C. Practical Cost & Operational Efficiency

- **Cached PDFs Save Compute**: Saving rendered PDFs by revision in Azure Blob Storage means repeat downloads never re-run PDF generation, keeping CPU usage low on an entry-level App Service plan.
- **Zero-Cost Local Parity**: Local filesystem blob mirroring and console email logging let developers build and test the full workflow without paying for cloud resources during development.
- **Fewer Billing Mistakes**: Automated numbering, server-side tax/discount math, and live currency conversion cut out repetitive spreadsheet work and prevent costly billing errors.

### X. Conclusion

Success Invoice shows that an invoicing platform does not have to choose between design freedom and reliable accounting. By pairing a millimeter-accurate 2D Template Studio in React and TypeScript with an ASP.NET Core (.NET 10) backend, QuestPDF rendering, a resilient 18-currency FX engine, strict tenant isolation, and immutable invoice snapshots, it handles real-world billing needs cleanly and predictably.

Just as importantly, the project is engineered to be maintainable and ready to grow: clean layered boundaries, automatic audit trails, strong authentication and rate limiting, OpenTelemetry and Serilog observability, and 42 automated tests across the stack. With swappable storage/email providers and a quota-ready subscription schema already in place, future additions like tiered billing plans, payment gateway webhooks, or recurring invoices fit in naturally without rewriting the core architecture.

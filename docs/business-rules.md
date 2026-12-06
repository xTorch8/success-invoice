# Success Invoice — Business Rules & Template Specification

## 1. Subscription & Quota Governance (v1.0.0 → v2.0.0)

- **v1.0.0 Default (`FREE` Plan)**: Each registered user is automatically assigned the active `FREE` plan seeded from `QuotaSettings` (`MaxInvoiceTemplates = 2`, `MaxMonthlyInvoices = null`).
- **Template Creation Check**: `IQuotaService.EnsureCanCreateTemplateAsync(userId)` counts active templates (`IsActive = true`). Attempting to create a 3rd template throws `QuotaExceededException` (`403 Forbidden`, `code: "QUOTA_EXCEEDED"`).
- **Slot Reclamation**: Soft-deleting a template (`IsActive = false`) immediately frees the quota slot while preserving immutable snapshots on all historical invoices.
- **v2.0.0 Extensibility**: Adding paid plans (Pro/Enterprise) and monthly invoice generation caps requires only inserting rows into `SubscriptionPlans` and wiring payment webhooks to `UserSubscriptions`. Admin quota overrides (`TemplateLimitOverride`, `MonthlyInvoiceLimitOverride`) are already supported.

## 2. User-Customizable Invoice Numbering Rules

Users define their own numbering pattern on each Master Invoice Template using composable tokens:

| Token | Output Example | Description |
| --- | --- | --- |
| `{YYYY}` | `2026` | 4-digit issue year |
| `{YY}` | `26` | 2-digit issue year |
| `{MM}` | `12` | 2-digit issue month |
| `{DD}` | `01` | 2-digit issue day |
| `{CUST_CODE}` | `CUST001` | Sanitized uppercase customer code |
| `{SEQ:n}` | `0001` | Zero-padded sequential counter (`n` between 1 and 10) |
| `{RAND:n}` | `A7K9` | Cryptographically random uppercase alphanumeric suffix (`n` between 2 and 12) |

### Sequence Reset Frequencies
- `Never`: Monotonically increments across all time.
- `Yearly`: Resets to `sequenceStart` when `{YYYY}` changes.
- `Monthly`: Resets to `sequenceStart` when `{YYYY}-{MM}` changes.
- `Daily`: Resets to `sequenceStart` when `{YYYY}-{MM}-{DD}` changes.

## 3. Deterministic Financial Calculations

All invoice totals are computed authoritatively on the server (`InvoiceService.ComputeFinancials`):

- **Line Gross**: $\text{gross}_i = \text{round}(\text{qty}_i \times \text{unitPrice}_i, 2)$
- **Line Net**: $\text{net}_i = \max(0, \text{gross}_i - \text{itemDiscount}_i)$ *(only when `allowItemDiscount = true`)*
- **Exclusive Tax**: $\text{tax}_i = \text{round}(\text{net}_i \times \frac{\text{rate}_i}{100}, 2)$, $\text{total} = \max(0, \sum \text{net}_i - \text{invoiceDiscount} + \sum \text{tax}_i)$
- **Inclusive Tax**: $\text{tax}_i = \text{round}(\text{net}_i - \frac{\text{net}_i}{1 + \text{rate}_i/100}, 2)$, $\text{total} = \max(0, \sum \text{net}_i - \text{invoiceDiscount})$

## 4. Immutable Invoice Snapshotting

When an invoice is created or updated, the backend snapshots `CustomerSnapshotJson`, `TemplateSnapshotJson`, and per-item product fields (`ProductCodeSnapshot`, `ProductNameSnapshot`, `UnitOfMeasurementSnapshot`, `ProductionCostSnapshot`). Subsequent modifications or soft deletions to Master Customers, Master Products, or Master Invoice Templates never corrupt issued invoices or profit analytics.


# Success Invoice — REST API Reference (`/api/v1`)

## 1. Unified Response Envelope

Every API response (success and error) conforms strictly to:

```json
{
  "is_success": true,
  "status_code": 200,
  "payload": {},
  "error": null,
  "message": "Operation completed successfully."
}
```

### Error Envelope
```json
{
  "is_success": false,
  "status_code": 400,
  "payload": null,
  "error": {
    "code": "VALIDATION_ERROR",
    "details": { "customerCode": ["Customer ID is required."] },
    "trace_id": "0HN1..."
  },
  "message": "One or more validation errors occurred."
}
```

## 2. Standard Pagination, Search & Per-Column Sorting

All list endpoints support:
- `pageNumber` (default `1`)
- `pageSize` (allowed: `10`, `25`, `50`, `100`; default `10`)
- `search` (case-insensitive substring search)
- `sortBy` (validated against per-entity column allowlists)
- `sortDirection` (`asc` | `desc`, default `desc`)

## 3. Endpoint Summary

### Auth (`/api/v1/auth`)
- `GET /job-options` — Selectable job titles for registration UI
- `POST /register` — Register new user & trigger email confirmation
- `POST /confirm-email` — Confirm email using signed Identity token
- `POST /resend-confirmation` — Resend confirmation link
- `POST /login` — Authenticate, issue JWT + `HttpOnly` refresh cookie
- `POST /refresh` — Rotate refresh token
- `POST /logout` — Revoke refresh token
- `POST /forgot-password` — Trigger password reset email
- `POST /reset-password` — Complete password reset
- `GET /me`, `PUT /me` — Current user profile & quota summary

### Dashboard (`/api/v1/dashboard`)
- `GET /summary?fromDate=&toDate=` — KPI metrics & template quota
- `GET /revenue-trend?months=6` — Monthly billed vs. paid time series
- `GET /top-entities` — Top 5 customers and top 5 products

### Master Customer (`/api/v1/customers`)
- `GET /` — Sortable columns: `customerCode`, `fullName`, `email`, `phoneNumber`, `address`, `taxId`, `createdAt`, `updatedAt`
- `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}`

### Master Product (`/api/v1/products`)
- `GET /` — Sortable columns: `productCode`, `name`, `unitOfMeasurement`, `productionCost`, `basePrice`, `defaultTaxRate`, `createdAt`, `updatedAt`
- `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}`

### Master Invoice Template (`/api/v1/templates`)
- `GET /paper-sizes` — Paper presets & mm dimensions
- `GET /` — Sortable columns: `name`, `pageSizePreset`, `orientation`, `isDefault`, `createdAt`, `updatedAt`
- `GET /{id}`, `POST /` *(enforces v1.0.0 max-2 quota)*, `PUT /{id}`, `DELETE /{id}`
- `POST /preview-number` — Preview a user-authored numbering rule
- `POST /{id}/assets?kind=logo|image` & `GET /{id}/assets/{kind}/{fileName}`

### Invoices (`/api/v1/invoices`)
- `GET /` — Sortable columns: `invoiceNumber`, `customerName`, `templateName`, `issueDate`, `dueDate`, `status`, `subtotal`, `taxAmount`, `totalAmount`, `paidAmount`, `createdAt`, `updatedAt`
- `GET /{id}`, `POST /`, `PUT /{id}`, `PATCH /{id}/status`, `DELETE /{id}`
- `GET /{id}/pdf` — Download server-rendered QuestPDF invoice

### Admin Dashboard (`/api/v1/admin` — `Admin` Role Required)
- `GET /overview` — Platform metrics
- `GET /users` — Sortable columns: `fullName`, `email`, `jobTitle`, `isActive`, `emailConfirmed`, `planName`, `templatesUsed`, `invoicesCount`, `lastLoginAt`, `createdAt`, `updatedAt`
- `GET /users/{id}`, `PATCH /users/{id}/status`, `PATCH /users/{id}/quota`
- `GET /audit-logs` — Sortable columns: `createdAt`, `actorEmail`, `action`, `entityType`, `entityId`, `ipAddress`
- `GET /system-health` — Live SQL Server & Storage health probes


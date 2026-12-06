using SuccessInvoice.Domain.Enums;
using SuccessInvoice.Domain.Interfaces;

namespace SuccessInvoice.Domain.Entities;

public sealed class SubscriptionPlan : BaseAuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int MaxInvoiceTemplates { get; set; } = 2;
    public int? MaxMonthlyInvoices { get; set; }
    public decimal MonthlyPrice { get; set; }
    public string Currency { get; set; } = "USD";

    public ICollection<UserSubscription> UserSubscriptions { get; set; } = [];
}

public sealed class UserSubscription : BaseAuditableEntity, ITenantEntity
{
    public Guid UserId { get; set; }
    public Guid PlanId { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public int? TemplateLimitOverride { get; set; }
    public int? MonthlyInvoiceLimitOverride { get; set; }
    public DateTime StartsAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndsAt { get; set; }

    public ApplicationUser User { get; set; } = null!;
    public SubscriptionPlan Plan { get; set; } = null!;

    public int EffectiveTemplateLimit => TemplateLimitOverride ?? Plan.MaxInvoiceTemplates;
    public int? EffectiveMonthlyInvoiceLimit => MonthlyInvoiceLimitOverride ?? Plan.MaxMonthlyInvoices;
}

public sealed class Customer : BaseAuditableEntity, ITenantEntity
{
    public Guid UserId { get; set; }
    public string CustomerCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public string? TaxId { get; set; }
    public string OtherInformationJson { get; set; } = "{}";

    public ApplicationUser User { get; set; } = null!;
    public ICollection<Invoice> Invoices { get; set; } = [];
}

public sealed class Product : BaseAuditableEntity, ITenantEntity
{
    public Guid UserId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string UnitOfMeasurement { get; set; } = "pcs";
    public decimal? ProductionCost { get; set; }
    public decimal BasePrice { get; set; }
    public decimal? DefaultTaxRate { get; set; }
    public string Currency { get; set; } = "USD";
    public string OtherInformationJson { get; set; } = "{}";

    public ApplicationUser User { get; set; } = null!;
}

public sealed class InvoiceTemplate : BaseAuditableEntity, ITenantEntity
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsDefault { get; set; }

    public PageSizePreset PageSizePreset { get; set; } = PageSizePreset.A4;
    public decimal PageWidthMm { get; set; } = 210m;
    public decimal PageHeightMm { get; set; } = 297m;
    public PageOrientation Orientation { get; set; } = PageOrientation.Portrait;
    public string MarginsJson { get; set; } = "{\"top\":12,\"right\":12,\"bottom\":12,\"left\":12}";

    public string? LogoBlobPath { get; set; }
    public string LayoutSchemaJson { get; set; } = "{}";
    public string RulesJson { get; set; } = "{}";

    public int NextSequenceNumber { get; set; } = 1;
    public string? LastSequenceResetKey { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ApplicationUser User { get; set; } = null!;
    public ICollection<Invoice> Invoices { get; set; } = [];
}

public sealed class Invoice : BaseAuditableEntity, ITenantEntity
{
    public Guid UserId { get; set; }
    public Guid TemplateId { get; set; }
    public Guid CustomerId { get; set; }

    public string InvoiceNumber { get; set; } = string.Empty;
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public string Currency { get; set; } = "USD";
    public DateTime? ExchangeRateTimestampUtc { get; set; }

    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public DateTime? PaidAt { get; set; }

    public string? Notes { get; set; }
    public string? Terms { get; set; }
    public string CustomFieldsJson { get; set; } = "{}";
    public string CustomerSnapshotJson { get; set; } = "{}";
    public string TemplateSnapshotJson { get; set; } = "{}";

    public string? PdfBlobPath { get; set; }
    public int PdfRevision { get; set; } = 1;

    public ApplicationUser User { get; set; } = null!;
    public InvoiceTemplate Template { get; set; } = null!;
    public Customer Customer { get; set; } = null!;
    public ICollection<InvoiceItem> Items { get; set; } = [];
}

public sealed class InvoiceItem : BaseAuditableEntity
{
    public Guid InvoiceId { get; set; }
    public Guid? ProductId { get; set; }
    public int SortOrder { get; set; }

    public string ProductCodeSnapshot { get; set; } = string.Empty;
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string? DescriptionSnapshot { get; set; }
    public string UnitOfMeasurementSnapshot { get; set; } = "pcs";

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? SourceCurrency { get; set; }
    public decimal? SourceUnitPrice { get; set; }
    public decimal? ExchangeRateApplied { get; set; }
    public decimal? ProductionCostSnapshot { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal LineTotal { get; set; }

    public Invoice Invoice { get; set; } = null!;
    public Product? Product { get; set; }
}

public sealed class AuditLog : BaseAuditableEntity
{
    public Guid? ActorUserId { get; set; }
    public string? ActorEmail { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string MetadataJson { get; set; } = "{}";
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }

    public ApplicationUser? ActorUser { get; set; }
}


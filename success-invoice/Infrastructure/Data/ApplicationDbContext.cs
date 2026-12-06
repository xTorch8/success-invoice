using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Infrastructure.Identity;

namespace SuccessInvoice.Infrastructure.Data;

public sealed class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options,
    ICurrentUserService? currentUser = null)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options)
{
    private Guid? CurrentUserId => currentUser?.UserId;

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<UserSubscription> UserSubscriptions => Set<UserSubscription>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<InvoiceTemplate> InvoiceTemplates => Set<InvoiceTemplate>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        ConfigureIdentityTables(builder);
        ConfigureSubscriptionTables(builder);
        ConfigureCustomerTable(builder);
        ConfigureProductTable(builder);
        ConfigureInvoiceTemplateTable(builder);
        ConfigureInvoiceTables(builder);
        ConfigureAuditLogTable(builder);
    }

    private static void ConfigureIdentityTables(ModelBuilder builder)
    {
        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.JobTitle).HasMaxLength(150).IsRequired();
            e.Property(x => x.CompanyName).HasMaxLength(200);
            e.Property(x => x.CompanyAddress).HasMaxLength(500);
            e.Property(x => x.CompanyPhone).HasMaxLength(50);
            e.Property(x => x.CompanyEmail).HasMaxLength(256);
            e.Property(x => x.CompanyTaxId).HasMaxLength(100);
            e.Property(x => x.CompanyLogoBlobPath).HasMaxLength(500);
            e.Property(x => x.DefaultCurrency).HasMaxLength(10).HasDefaultValue("USD").IsRequired();
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => new { x.IsActive, x.CreatedAt });
        });

        builder.Entity<ApplicationRole>(e =>
        {
            e.Property(x => x.IsActive).HasDefaultValue(true);
        });

        builder.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshTokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.ReplacedByTokenHash).HasMaxLength(128);
            e.Property(x => x.CreatedByIp).HasMaxLength(64);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAt });
            e.HasOne(x => x.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private void ConfigureSubscriptionTables(ModelBuilder builder)
    {
        builder.Entity<SubscriptionPlan>(e =>
        {
            e.ToTable("SubscriptionPlans");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.MonthlyPrice).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(10).IsRequired();
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => x.Code).IsUnique();
        });

        builder.Entity<UserSubscription>(e =>
        {
            e.ToTable("UserSubscriptions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => new { x.UserId, x.IsActive });
            e.HasOne(x => x.User)
                .WithMany(u => u.Subscriptions)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Plan)
                .WithMany(p => p.UserSubscriptions)
                .HasForeignKey(x => x.PlanId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private void ConfigureCustomerTable(ModelBuilder builder)
    {
        builder.Entity<Customer>(e =>
        {
            e.ToTable("Customers");
            e.HasKey(x => x.Id);
            e.Property(x => x.CustomerCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.PhoneNumber).HasMaxLength(50);
            e.Property(x => x.Address).HasMaxLength(500);
            e.Property(x => x.TaxId).HasMaxLength(100);
            e.Property(x => x.OtherInformationJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.IsActive).HasDefaultValue(true);

            e.HasIndex(x => new { x.UserId, x.CustomerCode })
                .IsUnique()
                .HasFilter("[IsActive] = 1");
            e.HasIndex(x => new { x.UserId, x.IsActive, x.FullName });

            e.HasOne(x => x.User)
                .WithMany(u => u.Customers)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(x => x.IsActive && (!CurrentUserId.HasValue || x.UserId == CurrentUserId.Value));
        });
    }

    private void ConfigureProductTable(ModelBuilder builder)
    {
        builder.Entity<Product>(e =>
        {
            e.ToTable("Products");
            e.HasKey(x => x.Id);
            e.Property(x => x.ProductCode).HasMaxLength(64).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.UnitOfMeasurement).HasMaxLength(50).IsRequired();
            e.Property(x => x.ProductionCost).HasPrecision(18, 2);
            e.Property(x => x.BasePrice).HasPrecision(18, 2);
            e.Property(x => x.DefaultTaxRate).HasPrecision(5, 2);
            e.Property(x => x.Currency).HasMaxLength(10).IsRequired();
            e.Property(x => x.OtherInformationJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.IsActive).HasDefaultValue(true);

            e.HasIndex(x => new { x.UserId, x.ProductCode })
                .IsUnique()
                .HasFilter("[IsActive] = 1");
            e.HasIndex(x => new { x.UserId, x.IsActive, x.Name });

            e.HasOne(x => x.User)
                .WithMany(u => u.Products)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(x => x.IsActive && (!CurrentUserId.HasValue || x.UserId == CurrentUserId.Value));
        });
    }

    private void ConfigureInvoiceTemplateTable(ModelBuilder builder)
    {
        builder.Entity<InvoiceTemplate>(e =>
        {
            e.ToTable("InvoiceTemplates");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.PageSizePreset).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.PageWidthMm).HasPrecision(6, 2);
            e.Property(x => x.PageHeightMm).HasPrecision(6, 2);
            e.Property(x => x.Orientation).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.MarginsJson).HasMaxLength(500).IsRequired();
            e.Property(x => x.LogoBlobPath).HasMaxLength(500);
            e.Property(x => x.LayoutSchemaJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.RulesJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.LastSequenceResetKey).HasMaxLength(32);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Property(x => x.IsActive).HasDefaultValue(true);

            e.HasIndex(x => new { x.UserId, x.IsActive });

            e.HasOne(x => x.User)
                .WithMany(u => u.InvoiceTemplates)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(x => x.IsActive && (!CurrentUserId.HasValue || x.UserId == CurrentUserId.Value));
        });
    }

    private void ConfigureInvoiceTables(ModelBuilder builder)
    {
        builder.Entity<Invoice>(e =>
        {
            e.ToTable("Invoices");
            e.HasKey(x => x.Id);
            e.Property(x => x.InvoiceNumber).HasMaxLength(100).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Currency).HasMaxLength(10).IsRequired();
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Property(x => x.PaidAmount).HasPrecision(18, 2);
            e.Property(x => x.Notes).HasMaxLength(2000);
            e.Property(x => x.Terms).HasMaxLength(2000);
            e.Property(x => x.CustomFieldsJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.CustomerSnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.TemplateSnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.PdfBlobPath).HasMaxLength(500);
            e.Property(x => x.IsActive).HasDefaultValue(true);

            e.HasIndex(x => new { x.UserId, x.InvoiceNumber })
                .IsUnique()
                .HasFilter("[IsActive] = 1");
            e.HasIndex(x => new { x.UserId, x.IsActive, x.Status, x.IssueDate });

            e.HasOne(x => x.User)
                .WithMany(u => u.Invoices)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Template)
                .WithMany(t => t.Invoices)
                .HasForeignKey(x => x.TemplateId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Customer)
                .WithMany(c => c.Invoices)
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(x => x.IsActive && (!CurrentUserId.HasValue || x.UserId == CurrentUserId.Value));
        });

        builder.Entity<InvoiceItem>(e =>
        {
            e.ToTable("InvoiceItems");
            e.HasKey(x => x.Id);
            e.Property(x => x.ProductCodeSnapshot).HasMaxLength(64).IsRequired();
            e.Property(x => x.ProductNameSnapshot).HasMaxLength(200).IsRequired();
            e.Property(x => x.DescriptionSnapshot).HasMaxLength(1000);
            e.Property(x => x.UnitOfMeasurementSnapshot).HasMaxLength(50).IsRequired();
            e.Property(x => x.Quantity).HasPrecision(18, 4);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.SourceCurrency).HasMaxLength(10);
            e.Property(x => x.SourceUnitPrice).HasPrecision(18, 2);
            e.Property(x => x.ExchangeRateApplied).HasPrecision(18, 6);
            e.Property(x => x.ProductionCostSnapshot).HasPrecision(18, 2);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            e.Property(x => x.TaxRate).HasPrecision(5, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);
            e.Property(x => x.IsActive).HasDefaultValue(true);

            e.HasIndex(x => new { x.InvoiceId, x.SortOrder });

            e.HasOne(x => x.Invoice)
                .WithMany(i => i.Items)
                .HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasQueryFilter(x => x.IsActive && (!CurrentUserId.HasValue || x.Invoice.UserId == CurrentUserId.Value));
        });
    }

    private static void ConfigureAuditLogTable(ModelBuilder builder)
    {
        builder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.ActorEmail).HasMaxLength(256);
            e.Property(x => x.Action).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(100);
            e.Property(x => x.MetadataJson).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.IpAddress).HasMaxLength(64);
            e.Property(x => x.CorrelationId).HasMaxLength(100);
            e.Property(x => x.IsActive).HasDefaultValue(true);

            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.ActorUserId, x.CreatedAt });
            e.HasIndex(x => new { x.EntityType, x.Action });

            e.HasOne(x => x.ActorUser)
                .WithMany()
                .HasForeignKey(x => x.ActorUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}

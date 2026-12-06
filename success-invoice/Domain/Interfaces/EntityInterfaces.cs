namespace SuccessInvoice.Domain.Interfaces;

public interface IAuditableEntity
{
    DateTime CreatedAt { get; set; }
    Guid? CreatedBy { get; set; }
    DateTime UpdatedAt { get; set; }
    Guid? UpdatedBy { get; set; }
    bool IsActive { get; set; }
}

public interface ITenantEntity
{
    Guid UserId { get; set; }
}


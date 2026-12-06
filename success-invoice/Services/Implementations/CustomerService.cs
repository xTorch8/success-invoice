using System.Text.Json;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Customers;
using SuccessInvoice.Repositories.Interfaces;

namespace SuccessInvoice.Services.Interfaces;

public interface ICustomerService
{
    Task<PagedResult<CustomerDto>> GetPagedAsync(Guid userId, CustomerQueryRequest query, CancellationToken cancellationToken = default);
    Task<CustomerDto> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<CustomerDto> CreateAsync(Guid userId, CustomerRequest request, CancellationToken cancellationToken = default);
    Task<CustomerDto> UpdateAsync(Guid userId, Guid id, CustomerRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}

public sealed class CustomerService(
    ICustomerRepository customerRepo,
    IAuditLogService auditLogService) : ICustomerService
{
    public async Task<PagedResult<CustomerDto>> GetPagedAsync(Guid userId, CustomerQueryRequest query, CancellationToken cancellationToken = default)
    {
        var paged = await customerRepo.GetPagedAsync(userId, query, cancellationToken);
        return new PagedResult<CustomerDto>
        {
            Items = paged.Items.Select(MapToDto).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            SortBy = paged.SortBy,
            SortDirection = paged.SortDirection
        };
    }

    public async Task<CustomerDto> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var customer = await customerRepo.GetByIdAsync(userId, id, cancellationToken)
                       ?? throw new NotFoundException("Customer not found.", "CUSTOMER_NOT_FOUND");
        return MapToDto(customer);
    }

    public async Task<CustomerDto> CreateAsync(Guid userId, CustomerRequest request, CancellationToken cancellationToken = default)
    {
        var code = request.CustomerCode.Trim();
        if (await customerRepo.ExistsByCodeAsync(userId, code, null, cancellationToken))
        {
            throw new ConflictException($"Customer ID '{code}' already exists.", "CUSTOMER_CODE_EXISTS");
        }

        var customer = new Customer
        {
            UserId = userId,
            CustomerCode = code,
            FullName = request.FullName.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
            TaxId = string.IsNullOrWhiteSpace(request.TaxId) ? null : request.TaxId.Trim(),
            OtherInformationJson = SerializeOtherInfo(request.OtherInformation),
            IsActive = true
        };

        await customerRepo.AddAsync(customer, cancellationToken);
        await customerRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("CUSTOMER_CREATED", "Customer", customer.Id.ToString(),
            new { customer.CustomerCode, customer.FullName }, cancellationToken: cancellationToken);

        return MapToDto(customer);
    }

    public async Task<CustomerDto> UpdateAsync(Guid userId, Guid id, CustomerRequest request, CancellationToken cancellationToken = default)
    {
        var customer = await customerRepo.GetByIdAsync(userId, id, cancellationToken)
                       ?? throw new NotFoundException("Customer not found.", "CUSTOMER_NOT_FOUND");

        var code = request.CustomerCode.Trim();
        if (await customerRepo.ExistsByCodeAsync(userId, code, id, cancellationToken))
        {
            throw new ConflictException($"Customer ID '{code}' already exists.", "CUSTOMER_CODE_EXISTS");
        }

        customer.CustomerCode = code;
        customer.FullName = request.FullName.Trim();
        customer.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        customer.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        customer.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        customer.TaxId = string.IsNullOrWhiteSpace(request.TaxId) ? null : request.TaxId.Trim();
        customer.OtherInformationJson = SerializeOtherInfo(request.OtherInformation);

        await customerRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("CUSTOMER_UPDATED", "Customer", customer.Id.ToString(),
            new { customer.CustomerCode, customer.FullName }, cancellationToken: cancellationToken);

        return MapToDto(customer);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var customer = await customerRepo.GetByIdAsync(userId, id, cancellationToken)
                       ?? throw new NotFoundException("Customer not found.", "CUSTOMER_NOT_FOUND");

        customer.IsActive = false;
        await customerRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("CUSTOMER_DELETED", "Customer", customer.Id.ToString(),
            new { customer.CustomerCode }, cancellationToken: cancellationToken);
    }

    private static string SerializeOtherInfo(Dictionary<string, string>? dict)
    {
        if (dict is null || dict.Count == 0) return "{}";
        var cleaned = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in dict)
        {
            var key = kv.Key?.Trim();
            if (string.IsNullOrWhiteSpace(key)) continue;
            cleaned[key] = (kv.Value ?? string.Empty).Trim();
        }
        return JsonSerializer.Serialize(cleaned);
    }

    private static Dictionary<string, string> DeserializeOtherInfo(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static CustomerDto MapToDto(Customer c) => new(
        c.Id,
        c.CustomerCode,
        c.FullName,
        c.Email,
        c.PhoneNumber,
        c.Address,
        c.TaxId,
        DeserializeOtherInfo(c.OtherInformationJson),
        c.IsActive,
        c.CreatedAt,
        c.CreatedBy,
        c.UpdatedAt,
        c.UpdatedBy);
}


using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Customers;
using SuccessInvoice.Infrastructure.Identity;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/customers")]
public sealed class CustomersController(
    ICustomerService customerService,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<CustomerDto>>>> GetAll(
        [FromQuery] CustomerQueryRequest query,
        CancellationToken cancellationToken)
    {
        var result = await customerService.GetPagedAsync(currentUser.UserId!.Value, query, cancellationToken);
        return Ok(ApiResponse<PagedResult<CustomerDto>>.Ok(result, "Customers retrieved successfully."));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await customerService.GetByIdAsync(currentUser.UserId!.Value, id, cancellationToken);
        return Ok(ApiResponse<CustomerDto>.Ok(result, "Customer retrieved successfully."));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> Create(
        [FromBody] CustomerRequest request,
        [FromServices] IValidator<CustomerRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await customerService.CreateAsync(currentUser.UserId!.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<CustomerDto>.Created(result, "Customer created successfully."));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<CustomerDto>>> Update(
        Guid id,
        [FromBody] CustomerRequest request,
        [FromServices] IValidator<CustomerRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await customerService.UpdateAsync(currentUser.UserId!.Value, id, request, cancellationToken);
        return Ok(ApiResponse<CustomerDto>.Ok(result, "Customer updated successfully."));
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
    {
        await customerService.DeleteAsync(currentUser.UserId!.Value, id, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { id }, "Customer deleted successfully."));
    }
}


using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Invoices;
using SuccessInvoice.Infrastructure.Identity;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/invoices")]
public sealed class InvoicesController(
    IInvoiceService invoiceService,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<InvoiceSummaryDto>>>> GetAll(
        [FromQuery] InvoiceQueryRequest query,
        CancellationToken cancellationToken)
    {
        var result = await invoiceService.GetPagedAsync(currentUser.UserId!.Value, query, cancellationToken);
        return Ok(ApiResponse<PagedResult<InvoiceSummaryDto>>.Ok(result, "Invoices retrieved successfully."));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<InvoiceDetailDto>>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await invoiceService.GetByIdAsync(currentUser.UserId!.Value, id, cancellationToken);
        return Ok(ApiResponse<InvoiceDetailDto>.Ok(result, "Invoice retrieved successfully."));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<InvoiceDetailDto>>> Create(
        [FromBody] InvoiceRequest request,
        [FromServices] IValidator<InvoiceRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await invoiceService.CreateAsync(currentUser.UserId!.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<InvoiceDetailDto>.Created(result, "Invoice created successfully."));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<InvoiceDetailDto>>> Update(
        Guid id,
        [FromBody] InvoiceRequest request,
        [FromServices] IValidator<InvoiceRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await invoiceService.UpdateAsync(currentUser.UserId!.Value, id, request, cancellationToken);
        return Ok(ApiResponse<InvoiceDetailDto>.Ok(result, "Invoice updated successfully."));
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<InvoiceDetailDto>>> UpdateStatus(
        Guid id,
        [FromBody] UpdateInvoiceStatusRequest request,
        [FromServices] IValidator<UpdateInvoiceStatusRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await invoiceService.UpdateStatusAsync(currentUser.UserId!.Value, id, request, cancellationToken);
        return Ok(ApiResponse<InvoiceDetailDto>.Ok(result, "Invoice status updated successfully."));
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
    {
        await invoiceService.DeleteAsync(currentUser.UserId!.Value, id, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { id }, "Invoice deleted successfully."));
    }

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> DownloadPdf(Guid id, CancellationToken cancellationToken)
    {
        var (bytes, fileName) = await invoiceService.GetOrGeneratePdfAsync(currentUser.UserId!.Value, id, cancellationToken);
        return File(bytes, "application/pdf", fileName);
    }
}


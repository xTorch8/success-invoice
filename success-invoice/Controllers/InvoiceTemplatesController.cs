using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Templates;
using SuccessInvoice.Infrastructure.Identity;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/templates")]
public sealed class InvoiceTemplatesController(
    IInvoiceTemplateService templateService,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet("paper-sizes")]
    public ActionResult<ApiResponse<object>> GetPaperSizes()
    {
        var sizes = PaperSizeCatalog.Presets.Select(kv => new
        {
            preset = kv.Key.ToString(),
            widthMm = kv.Value.WidthMm,
            heightMm = kv.Value.HeightMm,
            label = kv.Value.Label
        });
        return Ok(ApiResponse<object>.Ok(sizes, "Paper size presets retrieved."));
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<TemplateListResponse>>> GetAll(
        [FromQuery] TemplateQueryRequest query,
        CancellationToken cancellationToken)
    {
        var result = await templateService.GetPagedAsync(currentUser.UserId!.Value, query, cancellationToken);
        return Ok(ApiResponse<TemplateListResponse>.Ok(result, "Invoice templates retrieved successfully."));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<InvoiceTemplateDto>>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await templateService.GetByIdAsync(currentUser.UserId!.Value, id, cancellationToken);
        return Ok(ApiResponse<InvoiceTemplateDto>.Ok(result, "Invoice template retrieved successfully."));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<InvoiceTemplateDto>>> Create(
        [FromBody] InvoiceTemplateRequest request,
        [FromServices] IValidator<InvoiceTemplateRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await templateService.CreateAsync(currentUser.UserId!.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<InvoiceTemplateDto>.Created(result, "Invoice template created successfully."));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<InvoiceTemplateDto>>> Update(
        Guid id,
        [FromBody] InvoiceTemplateRequest request,
        [FromServices] IValidator<InvoiceTemplateRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await templateService.UpdateAsync(currentUser.UserId!.Value, id, request, cancellationToken);
        return Ok(ApiResponse<InvoiceTemplateDto>.Ok(result, "Invoice template updated successfully."));
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
    {
        await templateService.DeleteAsync(currentUser.UserId!.Value, id, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { id }, "Invoice template deleted successfully."));
    }

    [HttpPost("preview-number")]
    public ActionResult<ApiResponse<PreviewNumberResponse>> PreviewNumber([FromBody] PreviewNumberRequest request)
    {
        var preview = templateService.PreviewNumber(request);
        return Ok(ApiResponse<PreviewNumberResponse>.Ok(preview, "Numbering preview generated."));
    }

    [HttpPost("{id:guid}/assets")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<TemplateAssetUploadResponse>>> UploadAsset(
        Guid id,
        [FromQuery] string kind,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var result = await templateService.UploadAssetAsync(currentUser.UserId!.Value, id, kind ?? "logo", file, cancellationToken);
        return Ok(ApiResponse<TemplateAssetUploadResponse>.Ok(result, "Template asset uploaded successfully."));
    }

    [HttpGet("{id:guid}/assets/{kind}/{fileName}")]
    public async Task<IActionResult> DownloadAsset(
        Guid id,
        string kind,
        string fileName,
        CancellationToken cancellationToken)
    {
        var asset = await templateService.DownloadAssetAsync(currentUser.UserId!.Value, id, kind, fileName, cancellationToken);
        return File(asset.Content, asset.ContentType);
    }
}


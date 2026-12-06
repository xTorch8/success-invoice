using System.Text.Json;
using Microsoft.Extensions.Options;
using SuccessInvoice.Configuration;
using SuccessInvoice.Domain.Constants;
using SuccessInvoice.Domain.Entities;
using SuccessInvoice.Domain.Exceptions;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Templates;
using SuccessInvoice.Infrastructure.Storage;
using SuccessInvoice.Repositories.Interfaces;

namespace SuccessInvoice.Services.Interfaces;

public interface IInvoiceTemplateService
{
    Task<TemplateListResponse> GetPagedAsync(Guid userId, TemplateQueryRequest query, CancellationToken cancellationToken = default);
    Task<InvoiceTemplateDto> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<InvoiceTemplateDto> CreateAsync(Guid userId, InvoiceTemplateRequest request, CancellationToken cancellationToken = default);
    Task<InvoiceTemplateDto> UpdateAsync(Guid userId, Guid id, InvoiceTemplateRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    PreviewNumberResponse PreviewNumber(PreviewNumberRequest request);
    Task<TemplateAssetUploadResponse> UploadAssetAsync(Guid userId, Guid templateId, string assetKind, IFormFile file, CancellationToken cancellationToken = default);
    Task<DownloadedBlobResult> DownloadAssetAsync(Guid userId, Guid templateId, string assetKind, string fileName, CancellationToken cancellationToken = default);
}

public sealed class InvoiceTemplateService(
    IInvoiceTemplateRepository templateRepo,
    IQuotaService quotaService,
    INumberingRuleEngine numberingRuleEngine,
    IBlobStorageService blobStorage,
    IAuditLogService auditLogService,
    IOptions<StorageSettings> storageOptions) : IInvoiceTemplateService
{
    private readonly StorageSettings _storageSettings = storageOptions.Value;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp"
    };

    public async Task<TemplateListResponse> GetPagedAsync(Guid userId, TemplateQueryRequest query, CancellationToken cancellationToken = default)
    {
        var paged = await templateRepo.GetPagedAsync(userId, query, cancellationToken);
        var quota = await quotaService.GetQuotaUsageAsync(userId, cancellationToken);

        var mapped = new PagedResult<InvoiceTemplateDto>
        {
            Items = paged.Items.Select(MapToDto).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            SortBy = paged.SortBy,
            SortDirection = paged.SortDirection
        };

        return new TemplateListResponse(mapped, quota.TemplatesUsed, quota.MaxTemplates);
    }

    public async Task<InvoiceTemplateDto> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var template = await templateRepo.GetByIdAsync(userId, id, cancellationToken)
                       ?? throw new NotFoundException("Invoice template not found.", "TEMPLATE_NOT_FOUND");
        return MapToDto(template);
    }

    public async Task<InvoiceTemplateDto> CreateAsync(Guid userId, InvoiceTemplateRequest request, CancellationToken cancellationToken = default)
    {
        // Enforce v1.0.0 max-2 template limit (and future subscription plans)
        await quotaService.EnsureCanCreateTemplateAsync(userId, cancellationToken);

        ValidateRulesAndDimensions(request);
        var (widthMm, heightMm) = PaperSizeCatalog.Resolve(
            request.PageSizePreset, request.PageWidthMm, request.PageHeightMm, request.Orientation);

        if (request.IsDefault)
        {
            await templateRepo.ClearDefaultFlagsAsync(userId, null, cancellationToken);
        }

        var margins = request.Margins ?? new PageMarginsDto();
        var template = new InvoiceTemplate
        {
            UserId = userId,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsDefault = request.IsDefault,
            PageSizePreset = request.PageSizePreset,
            PageWidthMm = widthMm,
            PageHeightMm = heightMm,
            Orientation = request.Orientation,
            MarginsJson = JsonSerializer.Serialize(margins, JsonOpts),
            LayoutSchemaJson = request.LayoutSchema.GetRawText(),
            RulesJson = JsonSerializer.Serialize(request.Rules, JsonOpts),
            NextSequenceNumber = Math.Max(1, request.Rules.Numbering.SequenceStart),
            IsActive = true
        };

        await templateRepo.AddAsync(template, cancellationToken);
        await templateRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("TEMPLATE_CREATED", "InvoiceTemplate", template.Id.ToString(),
            new { template.Name, template.PageSizePreset, template.PageWidthMm, template.PageHeightMm },
            cancellationToken: cancellationToken);

        return MapToDto(template);
    }

    public async Task<InvoiceTemplateDto> UpdateAsync(Guid userId, Guid id, InvoiceTemplateRequest request, CancellationToken cancellationToken = default)
    {
        var template = await templateRepo.GetByIdAsync(userId, id, cancellationToken)
                       ?? throw new NotFoundException("Invoice template not found.", "TEMPLATE_NOT_FOUND");

        ValidateRulesAndDimensions(request);
        var (widthMm, heightMm) = PaperSizeCatalog.Resolve(
            request.PageSizePreset, request.PageWidthMm, request.PageHeightMm, request.Orientation);

        if (request.IsDefault && !template.IsDefault)
        {
            await templateRepo.ClearDefaultFlagsAsync(userId, id, cancellationToken);
        }

        var margins = request.Margins ?? new PageMarginsDto();
        template.Name = request.Name.Trim();
        template.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        template.IsDefault = request.IsDefault;
        template.PageSizePreset = request.PageSizePreset;
        template.PageWidthMm = widthMm;
        template.PageHeightMm = heightMm;
        template.Orientation = request.Orientation;
        template.MarginsJson = JsonSerializer.Serialize(margins, JsonOpts);
        template.LayoutSchemaJson = request.LayoutSchema.GetRawText();
        template.RulesJson = JsonSerializer.Serialize(request.Rules, JsonOpts);
        if (template.NextSequenceNumber < request.Rules.Numbering.SequenceStart)
        {
            template.NextSequenceNumber = request.Rules.Numbering.SequenceStart;
        }

        await templateRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("TEMPLATE_UPDATED", "InvoiceTemplate", template.Id.ToString(),
            new { template.Name, template.PageSizePreset }, cancellationToken: cancellationToken);

        return MapToDto(template);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var template = await templateRepo.GetByIdAsync(userId, id, cancellationToken)
                       ?? throw new NotFoundException("Invoice template not found.", "TEMPLATE_NOT_FOUND");

        template.IsActive = false;
        template.IsDefault = false;
        await templateRepo.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync("TEMPLATE_DELETED", "InvoiceTemplate", template.Id.ToString(),
            new { template.Name }, cancellationToken: cancellationToken);
    }

    public PreviewNumberResponse PreviewNumber(PreviewNumberRequest request)
    {
        var (isValid, error) = numberingRuleEngine.ValidatePattern(request.Numbering);
        if (!isValid)
        {
            return new PreviewNumberResponse(string.Empty, false, error);
        }

        var preview = numberingRuleEngine.Preview(
            request.Numbering,
            request.SampleSequence,
            request.SampleCustomerCode,
            request.SampleDate);

        return new PreviewNumberResponse(preview, true, null);
    }

    public async Task<TemplateAssetUploadResponse> UploadAssetAsync(
        Guid userId,
        Guid templateId,
        string assetKind,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        var template = await templateRepo.GetByIdAsync(userId, templateId, cancellationToken)
                       ?? throw new NotFoundException("Invoice template not found.", "TEMPLATE_NOT_FOUND");

        if (file is null || file.Length == 0)
            throw new BadRequestException("Please select an image file to upload.", "EMPTY_FILE");

        if (file.Length > _storageSettings.MaxUploadSizeBytes)
            throw new BadRequestException($"File exceeds maximum allowed size of {_storageSettings.MaxUploadSizeBytes / (1024 * 1024)} MB.", "FILE_TOO_LARGE");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            throw new BadRequestException("Unsupported file type. Allowed formats: PNG, JPG, JPEG, WEBP.", "UNSUPPORTED_FILE_TYPE");

        var kindFolder = string.Equals(assetKind, "logo", StringComparison.OrdinalIgnoreCase) ? "logos" : "images";

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, cancellationToken);
        var bytes = ms.ToArray();

        if (!HasValidImageMagicBytes(bytes, ext))
            throw new BadRequestException("Uploaded file content does not match a valid image signature.", "INVALID_IMAGE_SIGNATURE");

        ms.Position = 0;
        var assetId = Guid.NewGuid().ToString("N");
        var fileName = $"{assetId}{ext}";
        var blobPath = $"users/{userId}/templates/{templateId}/{kindFolder}/{fileName}";

        var contentType = ext switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        var stored = await blobStorage.UploadAsync(
            _storageSettings.TemplateAssetsContainer,
            blobPath,
            ms,
            contentType,
            new Dictionary<string, string>
            {
                ["userId"] = userId.ToString(),
                ["templateId"] = templateId.ToString(),
                ["kind"] = kindFolder
            },
            cancellationToken);

        if (kindFolder == "logos")
        {
            template.LogoBlobPath = stored.BlobPath;
            await templateRepo.SaveChangesAsync(cancellationToken);
        }

        var assetUrl = $"/api/v1/templates/{templateId}/assets/{kindFolder}/{fileName}";
        await auditLogService.LogAsync("TEMPLATE_ASSET_UPLOADED", "InvoiceTemplate", templateId.ToString(),
            new { kind = kindFolder, blobPath = stored.BlobPath, stored.SizeBytes }, cancellationToken: cancellationToken);

        return new TemplateAssetUploadResponse(assetId, stored.BlobPath, assetUrl, contentType, stored.SizeBytes);
    }

    public async Task<DownloadedBlobResult> DownloadAssetAsync(
        Guid userId,
        Guid templateId,
        string assetKind,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var template = await templateRepo.GetByIdAsync(userId, templateId, cancellationToken)
                       ?? throw new NotFoundException("Invoice template not found.", "TEMPLATE_NOT_FOUND");

        var kindFolder = string.Equals(assetKind, "logos", StringComparison.OrdinalIgnoreCase) ? "logos" : "images";
        var safeFileName = Path.GetFileName(fileName);
        var blobPath = $"users/{template.UserId}/templates/{template.Id}/{kindFolder}/{safeFileName}";

        var downloaded = await blobStorage.DownloadAsync(_storageSettings.TemplateAssetsContainer, blobPath, cancellationToken)
                         ?? throw new NotFoundException("Template asset not found.", "ASSET_NOT_FOUND");

        return downloaded;
    }

    private void ValidateRulesAndDimensions(InvoiceTemplateRequest request)
    {
        var (isValidPattern, patternError) = numberingRuleEngine.ValidatePattern(request.Rules.Numbering);
        if (!isValidPattern)
        {
            throw new BadRequestException(patternError ?? "Invalid numbering rule pattern.", "INVALID_NUMBERING_PATTERN");
        }

        if (request.PageSizePreset == Domain.Enums.PageSizePreset.Custom)
        {
            if (!request.PageWidthMm.HasValue || !request.PageHeightMm.HasValue ||
                request.PageWidthMm.Value < 50m || request.PageWidthMm.Value > 420m ||
                request.PageHeightMm.Value < 50m || request.PageHeightMm.Value > 600m)
            {
                throw new BadRequestException(
                    "Custom paper dimensions must be between 50–420 mm width and 50–600 mm height.",
                    "INVALID_PAPER_DIMENSIONS");
            }
        }
    }

    private static bool HasValidImageMagicBytes(byte[] bytes, string ext)
    {
        if (bytes.Length < 12) return false;
        return ext switch
        {
            ".png" => bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
            ".jpg" or ".jpeg" => bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            ".webp" => bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
                       bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50,
            _ => false
        };
    }

    public static TemplateRulesDto DeserializeRules(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<TemplateRulesDto>(json, JsonOpts) ?? CreateDefaultRules();
        }
        catch
        {
            return CreateDefaultRules();
        }
    }

    public static TemplateRulesDto CreateDefaultRules() => new(
        new NumberingRuleDto(),
        new FinancialRuleDto(),
        new ValidationRuleDto(),
        [],
        new TemplateDefaultsDto());

    private static PageMarginsDto DeserializeMargins(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<PageMarginsDto>(json, JsonOpts) ?? new PageMarginsDto();
        }
        catch
        {
            return new PageMarginsDto();
        }
    }

    private static JsonElement ParseJsonElement(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            return doc.RootElement.Clone();
        }
        catch
        {
            using var doc = JsonDocument.Parse("{}");
            return doc.RootElement.Clone();
        }
    }

    private static InvoiceTemplateDto MapToDto(InvoiceTemplate t)
    {
        string? logoUrl = null;
        if (!string.IsNullOrWhiteSpace(t.LogoBlobPath))
        {
            var fileName = Path.GetFileName(t.LogoBlobPath);
            logoUrl = $"/api/v1/templates/{t.Id}/assets/logos/{fileName}";
        }

        return new InvoiceTemplateDto(
            t.Id,
            t.Name,
            t.Description,
            t.IsDefault,
            t.PageSizePreset,
            t.PageWidthMm,
            t.PageHeightMm,
            t.Orientation,
            DeserializeMargins(t.MarginsJson),
            logoUrl,
            ParseJsonElement(t.LayoutSchemaJson),
            DeserializeRules(t.RulesJson),
            t.NextSequenceNumber,
            t.IsActive,
            t.CreatedAt,
            t.CreatedBy,
            t.UpdatedAt,
            t.UpdatedBy);
    }
}


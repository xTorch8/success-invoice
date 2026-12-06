using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SuccessInvoice.DTOs.Common;
using SuccessInvoice.DTOs.Products;
using SuccessInvoice.Infrastructure.Identity;
using SuccessInvoice.Services.Interfaces;

namespace SuccessInvoice.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/products")]
public sealed class ProductsController(
    IProductService productService,
    ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<ProductDto>>>> GetAll(
        [FromQuery] ProductQueryRequest query,
        CancellationToken cancellationToken)
    {
        var result = await productService.GetPagedAsync(currentUser.UserId!.Value, query, cancellationToken);
        return Ok(ApiResponse<PagedResult<ProductDto>>.Ok(result, "Products retrieved successfully."));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await productService.GetByIdAsync(currentUser.UserId!.Value, id, cancellationToken);
        return Ok(ApiResponse<ProductDto>.Ok(result, "Product retrieved successfully."));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ProductDto>>> Create(
        [FromBody] ProductRequest request,
        [FromServices] IValidator<ProductRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await productService.CreateAsync(currentUser.UserId!.Value, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<ProductDto>.Created(result, "Product created successfully."));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> Update(
        Guid id,
        [FromBody] ProductRequest request,
        [FromServices] IValidator<ProductRequest> validator,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var result = await productService.UpdateAsync(currentUser.UserId!.Value, id, request, cancellationToken);
        return Ok(ApiResponse<ProductDto>.Ok(result, "Product updated successfully."));
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(Guid id, CancellationToken cancellationToken)
    {
        await productService.DeleteAsync(currentUser.UserId!.Value, id, cancellationToken);
        return Ok(ApiResponse<object>.Ok(new { id }, "Product deleted successfully."));
    }
}


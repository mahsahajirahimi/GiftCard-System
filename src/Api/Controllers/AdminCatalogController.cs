using GiftCard.Storefront.Application.Catalog.Contracts;
using GiftCard.Storefront.Application.Catalog.UseCases;
using GiftCard.Storefront.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GiftCard.Api.Controllers;

public sealed record CreateProductRequest(
    string Name,
    decimal PriceUsd,
    decimal FaceValueUsd);

public sealed record ChangePriceRequest(
    decimal PriceUsd);

public sealed record ChangeNameRequest(
    string Name);

public sealed record ChangeStatusRequest(
    bool IsActive);

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/catalog/products")]
public sealed class AdminCatalogController : ControllerBase
{
    private readonly CatalogProductManagementUseCase _catalog;

    public AdminCatalogController(
        CatalogProductManagementUseCase catalog)
    {
        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));
    }

    [HttpPost]
    public async Task<ActionResult<CatalogProductDetails>> Create(
        CreateProductRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var product = await _catalog.CreateAsync(
                request.Name,
                request.PriceUsd,
                request.FaceValueUsd,
                cancellationToken);

            return Created(
                $"/api/catalog/products/{product.ProductId}",
                product);
        }
        catch (DomainException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }

    [HttpPatch("{productId:guid}/price")]
    public Task<ActionResult<CatalogProductDetails>> ChangePrice(
        Guid productId,
        ChangePriceRequest request,
        CancellationToken cancellationToken)
    {
        return UpdateAsync(() => _catalog.ChangePriceAsync(
            productId,
            request.PriceUsd,
            cancellationToken));
    }

    [HttpPatch("{productId:guid}/name")]
    public Task<ActionResult<CatalogProductDetails>> ChangeName(
        Guid productId,
        ChangeNameRequest request,
        CancellationToken cancellationToken)
    {
        return UpdateAsync(() => _catalog.RenameAsync(
            productId,
            request.Name,
            cancellationToken));
    }

    [HttpPatch("{productId:guid}/status")]
    public Task<ActionResult<CatalogProductDetails>> ChangeStatus(
        Guid productId,
        ChangeStatusRequest request,
        CancellationToken cancellationToken)
    {
        return UpdateAsync(() => _catalog.SetActiveAsync(
            productId,
            request.IsActive,
            cancellationToken));
    }

    private async Task<ActionResult<CatalogProductDetails>>
        UpdateAsync(Func<Task<CatalogProductDetails>> action)
    {
        try
        {
            return Ok(await action());
        }
        catch (DomainException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }
}
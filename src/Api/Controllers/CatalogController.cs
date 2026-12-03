using GiftCard.Storefront.Application.Catalog.Contracts;
using GiftCard.Storefront.Application.Catalog.UseCases;
using Microsoft.AspNetCore.Mvc;

namespace GiftCard.Api.Controllers;

[ApiController]
[Route("api/catalog/products")]
public sealed class CatalogController : ControllerBase
{
    private readonly GetCatalogProductsUseCase _catalog;

    public CatalogController(
        GetCatalogProductsUseCase catalog)
    {
        _catalog = catalog
            ?? throw new ArgumentNullException(nameof(catalog));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CatalogProductDetails>>>
        GetAll(CancellationToken cancellationToken)
    {
        var products = await _catalog.GetActiveAsync(
            cancellationToken);

        return Ok(products);
    }

    [HttpGet("{productId:guid}")]
    public async Task<ActionResult<CatalogProductDetails>>
        GetById(
            Guid productId,
            CancellationToken cancellationToken)
    {
        var product = await _catalog.GetByIdAsync(
            productId,
            cancellationToken);

        if (product is null)
            return NotFound();

        return Ok(product);
    }
}
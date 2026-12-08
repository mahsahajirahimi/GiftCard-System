using System.IdentityModel.Tokens.Jwt;
using GiftCard.Checkout.Application.Cart.UseCases;
using GiftCard.Checkout.Domain.Cart.Aggregates;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using GiftCard.Rewards.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GiftCard.Api.Controllers;

public sealed record AddCartItemRequest(
    Guid ProductId,
    int Quantity);

public sealed record UpdateCartItemRequest(
    int Quantity);

public sealed record CheckoutWithLoyaltyRequest(
    int Points);

public sealed record CartItemResponse(
    Guid ProductId,
    int Quantity);

public sealed record ShoppingCartResponse(
    Guid CustomerId,
    IReadOnlyList<CartItemResponse> Items);

[ApiController]
[Authorize(Roles = "Customer")]
[Route("api/cart")]
public sealed class CartController : ControllerBase
{
    private readonly ShoppingCartManagementUseCase _cart;
    private readonly CheckoutCartUseCase _checkout;

    public CartController(
        ShoppingCartManagementUseCase cart,
        CheckoutCartUseCase checkout)
    {
        _cart = cart
            ?? throw new ArgumentNullException(nameof(cart));

        _checkout = checkout
            ?? throw new ArgumentNullException(nameof(checkout));
    }

    [HttpGet]
    public async Task<ActionResult<ShoppingCartResponse>> Get(
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        var cart = await _cart.GetAsync(
            customerId,
            cancellationToken);

        return Ok(ToResponse(customerId, cart));
    }

    [HttpPost("items")]
    public async Task<ActionResult<ShoppingCartResponse>> AddItem(
        [FromBody] AddCartItemRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        try
        {
            var cart = await _cart.AddItemAsync(
                customerId,
                request.ProductId,
                request.Quantity,
                cancellationToken);

            return Ok(ToResponse(customerId, cart));
        }
        catch (DomainException ex)
        {
            return BadRequest(new
            {
                Error = ex.Message
            });
        }
    }

    [HttpPut("items/{productId:guid}")]
    public async Task<ActionResult<ShoppingCartResponse>> UpdateItem(
        Guid productId,
        [FromBody] UpdateCartItemRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        try
        {
            var cart = await _cart.UpdateQuantityAsync(
                customerId,
                productId,
                request.Quantity,
                cancellationToken);

            return Ok(ToResponse(customerId, cart));
        }
        catch (DomainException ex)
        {
            return BadRequest(new
            {
                Error = ex.Message
            });
        }
    }

    [HttpDelete("items/{productId:guid}")]
    public async Task<IActionResult> RemoveItem(
        Guid productId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        try
        {
            var removed = await _cart.RemoveItemAsync(
                customerId,
                productId,
                cancellationToken);

            if (!removed)
            {
                return NotFound(new
                {
                    Error = "Product is not in the cart."
                });
            }

            return NoContent();
        }
        catch (DomainException ex)
        {
            return BadRequest(new
            {
                Error = ex.Message
            });
        }
    }

    [HttpPost("checkout")]
    public Task<ActionResult<OrderDetailsResponse>> Checkout(
        CancellationToken cancellationToken)
    {
        return CheckoutCoreAsync(
            0,
            cancellationToken);
    }

    [HttpPost("checkout/loyalty")]
    public Task<ActionResult<OrderDetailsResponse>> CheckoutWithLoyalty(
        [FromBody] CheckoutWithLoyaltyRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Points <= 0)
        {
            return Task.FromResult<ActionResult<OrderDetailsResponse>>(
                BadRequest(new
                {
                    Error = "Points must be positive."
                }));
        }

        return CheckoutCoreAsync(
            request.Points,
            cancellationToken);
    }

    private async Task<ActionResult<OrderDetailsResponse>>
        CheckoutCoreAsync(
            int requestedPoints,
            CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        try
        {
            var order = requestedPoints == 0
                ? await _checkout.ExecuteAsync(
                    customerId,
                    cancellationToken)
                : await _checkout.ExecuteAsync(
                    customerId,
                    requestedPoints,
                    cancellationToken);

            var items = order.Items
                .Select(item => new OrderItemResponse(
                    item.Id,
                    item.ProductId,
                    item.ProductName,
                    item.Quantity,
                    item.UnitPriceUsd,
                    item.FaceValueUsd,
                    item.LineTotalUsd))
                .ToArray();

            var response = new OrderDetailsResponse(
                order.Id,
                order.CustomerId,
                order.Status.ToString(),
                order.SubtotalUsd,
                order.DiscountUsd,
                order.TotalUsd,
                items,
                order.LoyaltyPointsUsed,
                order.LoyaltyDiscountUsd);

            return Created(
                $"/api/orders/{order.Id}",
                response);
        }
        catch (DomainException ex)
        {
            return BadRequest(new
            {
                Error = ex.Message
            });
        }
        catch (RewardsDomainException ex)
        {
            return BadRequest(new
            {
                Error = ex.Message
            });
        }
    }

    private bool TryGetCustomerId(out Guid customerId)
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        return Guid.TryParse(subject, out customerId)
            && customerId != Guid.Empty;
    }

    private static ShoppingCartResponse ToResponse(
        Guid customerId,
        ShoppingCart? cart)
    {
        var items = cart?.Items
            .Select(item => new CartItemResponse(
                item.ProductId,
                item.Quantity))
            .ToArray() ?? Array.Empty<CartItemResponse>();

        return new ShoppingCartResponse(
            customerId,
            items);
    }
}
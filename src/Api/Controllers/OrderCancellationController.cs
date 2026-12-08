using System.IdentityModel.Tokens.Jwt;
using GiftCard.Checkout.Application.Ordering.Abstractions;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GiftCard.Api.Controllers;

[ApiController]
[Authorize(Roles = "Customer")]
[Route("api/orders")]
public sealed class OrderCancellationController : ControllerBase
{
    private readonly ICancelOrderStore _orders;

    public OrderCancellationController(ICancelOrderStore orders)
    {
        _orders = orders
            ?? throw new ArgumentNullException(nameof(orders));
    }

    [HttpPost("{orderId:guid}/cancel")]
    public async Task<ActionResult<OrderDetailsResponse>> Cancel(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var customerId) ||
            customerId == Guid.Empty)
        {
            return Unauthorized();
        }

        try
        {
            var order = await _orders.CancelAsync(
                orderId,
                customerId,
                cancellationToken);

            if (order is null)
            {
                return NotFound();
            }

            return Ok(ToResponse(order));
        }
        catch (DomainException ex)
        {
            return BadRequest(new
            {
                Error = ex.Message
            });
        }
    }

    private static OrderDetailsResponse ToResponse(Order order)
    {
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

        return new OrderDetailsResponse(
            order.Id,
            order.CustomerId,
            order.Status.ToString(),
            order.SubtotalUsd,
            order.DiscountUsd,
            order.TotalUsd,
            items,
            order.LoyaltyPointsUsed,
            order.LoyaltyDiscountUsd);
    }
}
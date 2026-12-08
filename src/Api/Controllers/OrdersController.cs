using System.IdentityModel.Tokens.Jwt;
using GiftCard.Checkout.Application.Ordering.Models;
using GiftCard.Checkout.Application.Ordering.UseCases;
using GiftCard.Checkout.Domain.Exceptions;
using GiftCard.Checkout.Domain.Ordering.Aggregates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GiftCard.Api.Controllers;

public sealed record PlaceOrderItemRequest(
    Guid ProductId,
    int Quantity);

public sealed record PlaceOrderRequest(
    IReadOnlyList<PlaceOrderItemRequest>? Items);

public sealed record OrderItemResponse(
    Guid Id,
    Guid ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPriceUsd,
    decimal FaceValueUsd,
    decimal LineTotalUsd);

public sealed record OrderDetailsResponse(
    Guid OrderId,
    Guid CustomerId,
    string Status,
    decimal SubtotalUsd,
    decimal DiscountUsd,
    decimal TotalUsd,
    IReadOnlyList<OrderItemResponse> Items,
    int LoyaltyPointsUsed = 0,
    decimal LoyaltyDiscountUsd = 0m);

[ApiController]
[Authorize(Roles = "Customer")]
[Route("api/orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly PlaceOrderUseCase _placeOrder;
    private readonly GetCustomerOrderUseCase _getOrder;

    public OrdersController(
        PlaceOrderUseCase placeOrder,
        GetCustomerOrderUseCase getOrder)
    {
        _placeOrder = placeOrder
            ?? throw new ArgumentNullException(nameof(placeOrder));

        _getOrder = getOrder
            ?? throw new ArgumentNullException(nameof(getOrder));
    }

    [HttpPost]
    public async Task<ActionResult<OrderDetailsResponse>> Create(
        [FromBody] PlaceOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        if (request.Items is null ||
            request.Items.Count == 0)
        {
            return BadRequest(new
            {
                Error = "An order must contain at least one item."
            });
        }

        var lines = request.Items
            .Select(item => new PlaceOrderLine(
                item.ProductId,
                item.Quantity))
            .ToArray();

        var command = new PlaceOrderCommand(
            customerId,
            lines);

        try
        {
            var order = await _placeOrder.ExecuteAsync(
                command,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new { orderId = order.Id },
                ToResponse(order));
        }
        catch (DomainException ex)
        {
            return BadRequest(new
            {
                Error = ex.Message
            });
        }
    }

    [HttpGet("{orderId:guid}")]
    public async Task<ActionResult<OrderDetailsResponse>> GetById(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        var order = await _getOrder.ExecuteAsync(
            orderId,
            customerId,
            cancellationToken);

        if (order is null)
        {
            return NotFound();
        }

        return Ok(ToResponse(order));
    }

    private bool TryGetCustomerId(out Guid customerId)
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        return Guid.TryParse(subject, out customerId)
            && customerId != Guid.Empty;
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
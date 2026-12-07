using System.IdentityModel.Tokens.Jwt;
using GiftCard.Checkout.Application.GiftCards.Models;
using GiftCard.Checkout.Application.GiftCards.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GiftCard.Api.Controllers;

public sealed record CustomerGiftCardResponse(
    Guid Id,
    Guid OrderId,
    Guid OrderItemId,
    int UnitNumber,
    decimal FaceValueUsd,
    string Status,
    DateTimeOffset IssuedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? DeliveredAtUtc);

public sealed record RevealedGiftCardResponse(
    CustomerGiftCardResponse GiftCard,
    string Code);

[ApiController]
[Authorize(Roles = "Customer")]
[Route("api/gift-cards")]
public sealed class GiftCardsController : ControllerBase
{
    private readonly CustomerGiftCardsUseCase _giftCards;

    public GiftCardsController(
        CustomerGiftCardsUseCase giftCards)
    {
        _giftCards = giftCards
            ?? throw new ArgumentNullException(
                nameof(giftCards));
    }

    [HttpGet]
    public async Task<
        ActionResult<IReadOnlyList<CustomerGiftCardResponse>>> Get(
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        var cards = await _giftCards.ListAsync(
            customerId,
            cancellationToken);

        return Ok(cards.Select(ToResponse).ToArray());
    }

    [HttpPost("{giftCardId:guid}/reveal")]
    public async Task<ActionResult<RevealedGiftCardResponse>> Reveal(
        Guid giftCardId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        if (giftCardId == Guid.Empty)
        {
            return BadRequest(new
            {
                Error = "Gift card ID is required."
            });
        }

        var result = await _giftCards.RevealAsync(
            customerId,
            giftCardId,
            cancellationToken);

        if (result is null)
        {
            return NotFound(new
            {
                Error = "Gift card not found."
            });
        }

        if (result.Code is null)
        {
            return StatusCode(
                StatusCodes.Status410Gone,
                new
                {
                    Error = "Gift card has expired."
                });
        }

        return Ok(new RevealedGiftCardResponse(
            ToResponse(result.GiftCard),
            result.Code));
    }

    private bool TryGetCustomerId(
        out Guid customerId)
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        return Guid.TryParse(
            subject,
            out customerId)
            && customerId != Guid.Empty;
    }

    private static CustomerGiftCardResponse ToResponse(
        CustomerGiftCardView card)
    {
        return new CustomerGiftCardResponse(
            card.Id,
            card.OrderId,
            card.OrderItemId,
            card.UnitNumber,
            card.FaceValueUsd,
            card.Status.ToString(),
            card.IssuedAtUtc,
            card.ExpiresAtUtc,
            card.DeliveredAtUtc);
    }
}
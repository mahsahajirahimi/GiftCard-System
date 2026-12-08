using System.IdentityModel.Tokens.Jwt;
using GiftCard.Rewards.Application.Loyalty.Abstractions;
using GiftCard.Rewards.Application.Loyalty.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GiftCard.Api.Controllers;

[ApiController]
[Authorize(Roles = "Customer")]
[Route("api/loyalty")]
public sealed class LoyaltyController : ControllerBase
{
    private readonly ILoyaltyReadService _loyalty;

    public LoyaltyController(ILoyaltyReadService loyalty)
    {
        _loyalty = loyalty
            ?? throw new ArgumentNullException(nameof(loyalty));
    }

    [HttpGet("balance")]
    public async Task<ActionResult<LoyaltyBalance>> GetBalance(
        CancellationToken cancellationToken)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        var balance = await _loyalty.GetBalanceAsync(
            customerId,
            cancellationToken);

        return Ok(balance);
    }

    [HttpGet("history")]
    public async Task<ActionResult<LoyaltyHistoryPage>> GetHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetCustomerId(out var customerId))
        {
            return Unauthorized();
        }

        if (page < 1 || page > 1_000_000 ||
            pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new
            {
                Error = "Invalid pagination parameters."
            });
        }

        var history = await _loyalty.GetHistoryAsync(
            customerId,
            page,
            pageSize,
            cancellationToken);

        return Ok(history);
    }

    private bool TryGetCustomerId(out Guid customerId)
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        return Guid.TryParse(subject, out customerId)
            && customerId != Guid.Empty;
    }
}
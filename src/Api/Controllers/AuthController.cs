using System.IdentityModel.Tokens.Jwt;
using GiftCard.Storefront.Application.Identity.Contracts;
using GiftCard.Storefront.Application.Identity.UseCases;
using GiftCard.Storefront.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GiftCard.Api.Controllers;

public sealed record RegisterRequest(
    string Email,
    string Password);

public sealed record LoginRequest(
    string Email,
    string Password);

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthenticationUseCase _auth;

    public AuthController(AuthenticationUseCase auth)
    {
        _auth = auth
            ?? throw new ArgumentNullException(nameof(auth));
    }

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        RegisterRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var userId = await _auth.RegisterAsync(
                request.Email,
                request.Password,
                cancellationToken);

            return StatusCode(201, new
            {
                UserId = userId
            });
        }
        catch (DomainException ex)
        {
            return BadRequest(new
            {
                Error = ex.Message
            });
        }
        catch (InvalidOperationException)
        {
            return Conflict(new
            {
                Error = "Email already registered."
            });
        }
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<AccessToken>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var token = await _auth.LoginAsync(
            request.Email,
            request.Password,
            cancellationToken);

        if (token is null)
        {
            return Unauthorized(new
            {
                Error = "Invalid email or password."
            });
        }

        return Ok(token);
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(new
        {
            UserId = User.FindFirst(
                JwtRegisteredClaimNames.Sub)?.Value,

            Email = User.FindFirst(
                JwtRegisteredClaimNames.Email)?.Value,

            Role = User.FindFirst("role")?.Value
        });
    }
}
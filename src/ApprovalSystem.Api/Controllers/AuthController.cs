using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ApprovalSystem.Application.Auth;
using ApprovalSystem.Application.Auth.Dtos;
using ApprovalSystem.Domain.Enums;
using ApprovalSystem.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApprovalSystem.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthProvider _authProvider;
    private readonly ITokenService _tokenService;
    private readonly IRefreshTokenService _refreshTokenService;

    public AuthController(
        IAuthProvider authProvider,
        ITokenService tokenService,
        IRefreshTokenService refreshTokenService)
    {
        _authProvider = authProvider;
        _tokenService = tokenService;
        _refreshTokenService = refreshTokenService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            return BadRequest(new { error = new { code = "VALIDATION_ERROR", message = "Email and password are required." } });
        }

        var result = await _authProvider.AuthenticateAsync(request.TenantCode, request.Email, request.Password, ct);
        if (!result.IsSuccess || result.Principal is null)
        {
            return result.FailureReason switch
            {
                AuthFailureReason.TenantInactive => StatusCode(StatusCodes.Status403Forbidden,
                    new { error = new { code = "TENANT_INACTIVE", message = "Tenant is inactive." } }),
                _ => Unauthorized(new { error = new { code = "INVALID_CREDENTIALS", message = "Invalid credentials." } }),
            };
        }

        var token = _tokenService.IssueAccessToken(result.Principal);
        var refreshToken = await _refreshTokenService.IssueAsync(result.Principal, ct);
        var roleNames = JwtTokenService.FormatRoles(result.Principal.Roles)
            .Split(',', StringSplitOptions.RemoveEmptyEntries);

        var response = new LoginResponse(
            AccessToken: token.Token,
            ExpiresInSeconds: token.ExpiresInSeconds,
            RefreshToken: refreshToken,
            User: new LoginUserSummary(
                Id: result.Principal.Id,
                DisplayName: result.Principal.DisplayName,
                Email: result.Principal.Email,
                TenantId: result.Principal.TenantId,
                Roles: roleNames,
                IsSystemAdmin: result.Principal.IsSystemAdmin));

        return Ok(new { data = response });
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return BadRequest(new { error = new { code = "VALIDATION_ERROR", message = "refreshToken is required." } });
        }

        var result = await _refreshTokenService.RefreshAsync(request.RefreshToken, ct);
        if (result is null)
        {
            return Unauthorized(new { error = new { code = "INVALID_REFRESH_TOKEN", message = "Refresh token is invalid or expired." } });
        }

        var (accessToken, newRefreshToken) = result.Value;
        return Ok(new
        {
            data = new
            {
                accessToken = accessToken.Token,
                expiresInSeconds = accessToken.ExpiresInSeconds,
                refreshToken = newRefreshToken,
            }
        });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken ct)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return BadRequest(new { error = new { code = "VALIDATION_ERROR", message = "refreshToken is required." } });
        }

        var jti = User.FindFirstValue(JwtRegisteredClaimNames.Jti) ?? string.Empty;
        await _refreshTokenService.RevokeAsync(request.RefreshToken, jti, ct);

        return NoContent();
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ReliefHub.Application.DTOs;
using ReliefHub.Application.Services;

namespace ReliefHub.Api.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IPasswordResetService _passwordReset;

    public AuthController(IAuthService auth, IPasswordResetService passwordReset)
    {
        _auth = auth;
        _passwordReset = passwordReset;
    }

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Public citizen self-registration (always Citizen role).</summary>
    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponse), 201)]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest req, CancellationToken ct)
        => StatusCode(201, await _auth.RegisterCitizenAsync(req, Ip, ct));

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req, CancellationToken ct)
        => Ok(await _auth.LoginAsync(req, Ip, ct));

    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest req, CancellationToken ct)
        => Ok(await _auth.RefreshAsync(req.RefreshToken, Ip, ct));

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshRequest req, CancellationToken ct)
    {
        await _auth.LogoutAsync(req.RefreshToken, ct);
        return NoContent();
    }

    /// <summary>
    /// Starts a password reset. Always returns the same generic message, whether or not the email has an account.
    /// Stricter per-IP limit than the other auth endpoints, plus per-account throttling in the service.
    /// </summary>
    [HttpPost("forgot-password")]
    [EnableRateLimiting("password-reset")]
    [ProducesResponseType(typeof(ForgotPasswordResponse), 200)]
    public async Task<ActionResult<ForgotPasswordResponse>> ForgotPassword(ForgotPasswordRequest req, CancellationToken ct)
        => Ok(await _passwordReset.RequestResetAsync(req, Ip, ct));

    /// <summary>Checks whether a reset link (email + token) is still usable, without consuming it.</summary>
    [HttpPost("reset-password/validate")]
    [ProducesResponseType(typeof(ValidateResetTokenResponse), 200)]
    public async Task<ActionResult<ValidateResetTokenResponse>> ValidateResetToken(ValidateResetTokenRequest req, CancellationToken ct)
        => Ok(await _passwordReset.ValidateAsync(req, ct));

    /// <summary>Sets a new password using a valid, unexpired, single-use reset token. Signs out all sessions.</summary>
    [HttpPost("reset-password")]
    [ProducesResponseType(typeof(ResetPasswordResponse), 200)]
    [ProducesResponseType(typeof(ProblemDetails), 400)]
    public async Task<ActionResult<ResetPasswordResponse>> ResetPassword(ResetPasswordRequest req, CancellationToken ct)
        => Ok(await _passwordReset.ResetAsync(req, Ip, ct));

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        var id = Guid.Parse(User.FindFirst("sub")!.Value);
        return Ok(await _auth.GetProfileAsync(id, ct));
    }
}

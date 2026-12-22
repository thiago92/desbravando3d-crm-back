using Desbravando3dCRM.Application.Auth;
using Desbravando3dCRM.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Desbravando3dCRM.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService authService, AccountLinksService accountLinksService,
    ILogger<AuthController> logger) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        return result is null ? Unauthorized(new { message = "Credenciais inválidas." }) : Ok(result);
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserResponse>> Me(CancellationToken cancellationToken)
    {
        var id = CurrentUserId();
        if (id is null) return Unauthorized();
        var result = await authService.GetCurrentUserAsync(id.Value, cancellationToken);
        return result is null ? Unauthorized() : Ok(result);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var id = CurrentUserId();
        if (id is null) return Unauthorized();
        await authService.LogoutAllSessionsAsync(id.Value, cancellationToken);
        return NoContent();
    }

    [AllowAnonymous]
    [EnableRateLimiting("account-link")]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (!accountLinksService.IsConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable);

        try
        {
            await accountLinksService.RequestPasswordResetAsync(request.Email, cancellationToken);
        }
        catch (EmailDeliveryException ex)
        {
            logger.LogError(ex, "Falha ao enviar recuperação de senha.");
        }

        return Ok(new { message = "Se o e-mail estiver cadastrado, enviaremos um link de recuperação." });
    }

    [AllowAnonymous]
    [EnableRateLimiting("account-link")]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] SetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var changed = await accountLinksService.SetPasswordAsync(request, cancellationToken);
        return changed ? Ok(new { message = "Senha definida com sucesso." })
            : BadRequest(new { message = "Link inválido ou expirado, ou senha com menos de 12 caracteres." });
    }

    private Guid? CurrentUserId() =>
        Guid.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;
}

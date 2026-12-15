using Desbravando3dCRM.Application.Auth;
using Desbravando3dCRM.Application.Services;
using Desbravando3dCRM.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Desbravando3dCRM.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = "users:manage")]
public sealed class UsersController(UsersService users, AccountLinksService accountLinks,
    ILogger<UsersController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> List(CancellationToken cancellationToken)
        => Ok(await users.ListAsync(cancellationToken));

    [HttpPost]
    public async Task<ActionResult<UserResponse>> Invite([FromBody] InviteUserRequest request,
        CancellationToken cancellationToken)
    {
        if (!accountLinks.IsConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable);

        try
        {
            var user = await accountLinks.InviteAsync(request, cancellationToken);
            return Created($"/api/users/{user.Id}", user);
        }
        catch (EmailDeliveryException ex)
        {
            logger.LogError(ex, "Usuário criado, mas o convite não foi enviado.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { userId = ex.UserId, message = "Usuário criado; reenvie o convite." });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/resend-invite")]
    public async Task<IActionResult> ResendInvite(Guid id, CancellationToken cancellationToken)
    {
        if (!accountLinks.IsConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable);

        try
        {
            var sent = await accountLinks.ResendInviteAsync(id, cancellationToken);
            return sent ? NoContent() : NotFound();
        }
        catch (EmailDeliveryException ex)
        {
            logger.LogError(ex, "Falha ao reenviar convite.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UserResponse>> Update(Guid id, [FromBody] UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await users.UpdateAsync(id, request, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}

using Desbravando3dCRM.Api.Auth;
using Desbravando3dCRM.Application.Services;
using Desbravando3dCRM.Domain.History;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Desbravando3dCRM.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/history")]
public sealed class HistoryController(HistoryService historyService, CurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<HistoryPage>> List([FromQuery] string area, CancellationToken cancellationToken,
        [FromQuery] string? type = null, [FromQuery] string? id = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        // Um filtro de registro incompleto nunca deve ampliar a consulta para a tela inteira.
        if ((type is null && Request.Query.ContainsKey("type")) || (id is null && Request.Query.ContainsKey("id")))
            return BadRequest(new { message = "Tipo e ID não podem ser vazios." });

        try
        {
            return Ok(await historyService.ListAsync(currentUser.Value, area, type, id, page, pageSize, cancellationToken));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}

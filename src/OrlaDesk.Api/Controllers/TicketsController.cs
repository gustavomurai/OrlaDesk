using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrlaDesk.Api.Security;
using OrlaDesk.Application.Tickets;

namespace OrlaDesk.Api.Controllers;

[ApiController]
[Route("api/tickets")]
[Authorize(Policy = OrlaDeskIdentityExtensions.TicketReadPolicy)]
// Set cache headers before automatic model validation can return a 400 response.
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true, Order = int.MinValue)]
public sealed class TicketsController(TicketQueries queries) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<TicketPage>> List(
        CancellationToken cancellationToken,
        [FromQuery] int page = TicketPageRequest.DefaultPage,
        [FromQuery] int pageSize = TicketPageRequest.DefaultPageSize)
    {
        var pagination = TicketPageRequest.TryCreate(page, pageSize);
        if (pagination is null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid pagination.",
                detail: $"Page must be positive, pageSize must be between 1 and {TicketPageRequest.MaxPageSize}, "
                    + "and the offset must fit in a 32-bit signed integer.");
        }

        var result = await queries.ListAsync(pagination, cancellationToken);
        return result.IsAuthorized ? Ok(result.Value) : Forbid();
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<TicketDetails>> Get([FromRoute] Guid id, CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "A non-empty ticket ID is required.");
        }

        var result = await queries.FindAsync(id, cancellationToken);
        if (!result.IsAuthorized)
        {
            return Forbid();
        }

        return result.Value is { } ticket ? Ok(ticket) : NotFound();
    }
}

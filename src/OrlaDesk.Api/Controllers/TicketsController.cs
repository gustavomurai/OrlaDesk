using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrlaDesk.Api.Security;
using OrlaDesk.Application.Tickets;

namespace OrlaDesk.Api.Controllers;

[ApiController]
[Route("api/tickets")]
// Set cache headers before automatic model validation can return a 400 response.
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true, Order = int.MinValue)]
public sealed class TicketsController(TicketQueries queries, TicketCreation creation) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketReadPolicy)]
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
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketReadPolicy)]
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

    [HttpPost]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketCreatePolicy)]
    [ProducesResponseType<TicketDetails>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TicketDetails>> Create(
        [FromBody] CreateTicketRequest request, CancellationToken cancellationToken)
    {
        var result = await creation.CreateAsync(request.Title, request.Description, cancellationToken);
        if (!result.IsAuthorized)
        {
            return Forbid();
        }

        if (result.InvalidField is { } field)
        {
            ModelState.AddModelError(field, "The value is required and must be within the allowed length.");
            return ValidationProblem(ModelState);
        }

        var ticket = result.Ticket!;
        return CreatedAtAction(nameof(Get), new { id = ticket.Id }, ticket);
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using OrlaDesk.Api.Security;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Api.Controllers;

[ApiController]
[Route("api/tickets")]
// Set cache headers before automatic model validation can return a 400 response.
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true, Order = int.MinValue)]
[TicketsController.QueryCapacity]
public sealed class TicketsController(TicketQueries queries, TicketCreation creation) : ControllerBase
{
    internal sealed class QueryCapacityAttribute : ExceptionFilterAttribute
    {
        public override void OnException(ExceptionContext context)
        {
            if (context.Exception is not TicketQueryCapacityException) return;
            var result = new ObjectResult(new ProblemDetails
            {
                Status = 503, Title = "The query is too large. Narrow the filters and try again."
            }) { StatusCode = 503 };
            result.ContentTypes.Add("application/problem+json");
            context.Result = result;
            context.ExceptionHandled = true;
            context.HttpContext.Response.Headers.CacheControl = "no-store";
        }
    }

    [HttpGet]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketReadPolicy)]
    public async Task<ActionResult<TicketPage>> List(
        CancellationToken cancellationToken,
        [FromQuery] int page = TicketPageRequest.DefaultPage,
        [FromQuery] int pageSize = TicketPageRequest.DefaultPageSize,
        [FromQuery] string? search = null, [FromQuery] TicketStatus? status = null,
        [FromQuery] TicketPriority? priority = null, [FromQuery] TicketAssignmentFilter assignment = TicketAssignmentFilter.Any)
    {
        var pagination = TicketPageRequest.TryCreate(page, pageSize);
        if (pagination is null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid pagination.",
                detail: $"Page must be positive, pageSize must be between 1 and {TicketPageRequest.MaxPageSize}, "
                    + "and the offset must fit in a 32-bit signed integer.");
        }

        var filters = TicketSearch.TryCreate(search, status, priority, assignment);
        if (filters is null) return Problem(statusCode: 400, title: "Invalid search or filters.");
        var result = await queries.ListAsync(pagination, cancellationToken, filters);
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

    [HttpGet("indicators")]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketReadPolicy)]
    public async Task<ActionResult<TicketIndicators>> Indicators(CancellationToken cancellationToken,
        [FromQuery] string? search = null, [FromQuery] TicketStatus? status = null,
        [FromQuery] TicketPriority? priority = null, [FromQuery] TicketAssignmentFilter assignment = TicketAssignmentFilter.Any)
    {
        var filters = TicketSearch.TryCreate(search, status, priority, assignment);
        if (filters is null) return Problem(statusCode: 400, title: "Invalid search or filters.");
        var result = await queries.IndicatorsAsync(filters, cancellationToken);
        return result.IsAuthorized ? Ok(result.Value) : Forbid();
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

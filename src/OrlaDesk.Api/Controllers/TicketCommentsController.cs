using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using OrlaDesk.Api.Security;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Api.Controllers;

[ApiController]
[Route("api/tickets/{ticketId}/comments")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true, Order = int.MinValue)]
[TicketCommentsController.NoStoreOnShortCircuit]
public sealed class TicketCommentsController(TicketComments comments) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketReadPolicy)]
    public async Task<ActionResult<TicketCommentPage>> List(
        [FromRoute] Guid ticketId,
        CancellationToken cancellationToken,
        [FromQuery] int page = TicketPageRequest.DefaultPage,
        [FromQuery] int pageSize = TicketPageRequest.DefaultPageSize)
    {
        if (ticketId == Guid.Empty)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "A non-empty ticket ID is required.");
        }

        var pagination = TicketPageRequest.TryCreate(page, pageSize);
        if (pagination is null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid pagination.");
        }

        var result = await comments.ListAsync(ticketId, pagination, cancellationToken);
        if (!result.IsAuthorized)
        {
            return Forbid();
        }

        return result.Value is { } value ? Ok(value) : NotFound();
    }

    [HttpGet("{commentId}")]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketReadPolicy)]
    public async Task<ActionResult<TicketCommentDetails>> Get(
        [FromRoute] Guid ticketId, [FromRoute] Guid commentId, CancellationToken cancellationToken)
    {
        if (ticketId == Guid.Empty || commentId == Guid.Empty)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Non-empty ticket and comment IDs are required.");
        }

        var result = await comments.FindAsync(ticketId, commentId, cancellationToken);
        if (!result.IsAuthorized)
        {
            return Forbid();
        }

        return result.Value is { } comment ? Ok(comment) : NotFound();
    }

    [HttpPost]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketCommentPolicy)]
    [ProducesResponseType<TicketCommentDetails>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TicketCommentDetails>> Create(
        [FromRoute] Guid ticketId, [FromBody] CreateTicketCommentRequest request, CancellationToken cancellationToken)
    {
        if (ticketId == Guid.Empty)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "A non-empty ticket ID is required.");
        }

        var result = await comments.CreateAsync(ticketId, request.Body, cancellationToken);
        switch (result.Status)
        {
            case TicketCommentCreationStatus.Forbidden:
                return Forbid();
            case TicketCommentCreationStatus.InvalidBody:
                ModelState.AddModelError("body", $"The body must contain text and be at most {TicketComment.BodyMaxLength} characters.");
                return ValidationProblem(ModelState);
            case TicketCommentCreationStatus.NotFound:
                return NotFound();
            case TicketCommentCreationStatus.Resolved:
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "Resolved tickets cannot receive comments.");
            case TicketCommentCreationStatus.Created when result.Comment is { } comment:
                return CreatedAtAction(nameof(Get), new { ticketId, commentId = comment.Id }, comment);
            default:
                throw new InvalidOperationException("The comment creation result is invalid.");
        }
    }

    // MVC can reject an antiforgery token before the response-cache action filter runs.
    internal sealed class NoStoreOnShortCircuitAttribute : Attribute, IAlwaysRunResultFilter
    {
        public void OnResultExecuting(ResultExecutingContext context) =>
            context.HttpContext.Response.Headers.CacheControl = "no-store";

        public void OnResultExecuted(ResultExecutedContext context) { }
    }
}

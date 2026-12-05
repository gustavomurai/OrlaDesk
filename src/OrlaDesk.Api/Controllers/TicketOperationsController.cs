using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrlaDesk.Api.Security;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Domain.Tickets;

namespace OrlaDesk.Api.Controllers;

[ApiController]
[Route("api/tickets")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true, Order = int.MinValue)]
[TicketCommentsController.NoStoreOnShortCircuit]
public sealed class TicketOperationsController(TicketOperations operations) : ControllerBase
{
    [HttpGet("assignees")]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketManagePolicy)]
    public async Task<IActionResult> Assignees(CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var pagination = TicketPageRequest.TryCreate(page, pageSize);
        if (pagination is null) return Problem(statusCode: 400, title: "Invalid pagination.");
        var result = await operations.ListAssigneesAsync(pagination, cancellationToken);
        return result.IsAuthorized ? Ok(result.Value) : Forbid();
    }

    [HttpGet("{id}/history")]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketReadPolicy)]
    public async Task<IActionResult> History(Guid id, CancellationToken cancellationToken, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var pagination = TicketPageRequest.TryCreate(page, pageSize);
        if (id == Guid.Empty || pagination is null) return Problem(statusCode: 400, title: "Invalid ticket ID or pagination.");
        var result = await operations.HistoryAsync(id, pagination, cancellationToken);
        if (!result.IsAuthorized) return Forbid();
        return result.Value is { } history ? Ok(history) : NotFound();
    }

    [HttpPut("{id}/assignee")]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketManagePolicy)]
    public Task<IActionResult> Assignee(Guid id, ChangeAssigneeRequest request, CancellationToken cancellationToken) =>
        Update(id, new(TicketOperationKind.Assignee, AssigneeId: request.AssigneeId), cancellationToken);

    [HttpPut("{id}/priority")]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketManagePolicy)]
    public Task<IActionResult> Priority(Guid id, ChangePriorityRequest request, CancellationToken cancellationToken) =>
        Update(id, new(TicketOperationKind.Priority, Priority: request.Priority), cancellationToken);

    [HttpPost("{id}/transitions")]
    [Authorize(Policy = OrlaDeskIdentityExtensions.TicketManagePolicy)]
    public Task<IActionResult> Transition(Guid id, ChangeStatusRequest request, CancellationToken cancellationToken) =>
        Update(id, new(TicketOperationKind.Status, Status: request.Status), cancellationToken);

    private async Task<IActionResult> Update(Guid id, TicketOperation operation, CancellationToken cancellationToken) =>
        await operations.UpdateAsync(id, operation, cancellationToken) switch
        {
            TicketOperationStatus.Updated => NoContent(),
            TicketOperationStatus.Forbidden => Forbid(),
            TicketOperationStatus.NotFound => NotFound(),
            TicketOperationStatus.Invalid => Problem(statusCode: 400, title: "Invalid ticket operation or ineligible assignee."),
            TicketOperationStatus.InvalidTransition => Problem(statusCode: 409, title: "The status transition is not allowed."),
            TicketOperationStatus.Conflict => Problem(statusCode: 409, title: "The ticket was changed concurrently. Reload before retrying."),
            _ => throw new InvalidOperationException("Invalid ticket operation result.")
        };
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ChangeAssigneeRequest { public required Guid? AssigneeId { get; init; } }
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ChangePriorityRequest { public required TicketPriority Priority { get; init; } }
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ChangeStatusRequest { public required TicketStatus Status { get; init; } }

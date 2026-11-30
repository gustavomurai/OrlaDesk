using System.Text.Json.Serialization;

namespace OrlaDesk.Api.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateTicketCommentRequest
{
    public required string Body { get; init; }
}

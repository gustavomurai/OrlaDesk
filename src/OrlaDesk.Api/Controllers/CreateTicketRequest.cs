using System.Text.Json.Serialization;

namespace OrlaDesk.Api.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateTicketRequest
{
    public required string Title { get; init; }
    public required string Description { get; init; }
}

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace OrlaDesk.Api.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class RegisterRequest
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; init; } = "";

    [Required, StringLength(256, MinimumLength = 15)]
    public string Password { get; init; } = "";
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class LoginRequest
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; init; } = "";

    [Required, StringLength(256)]
    public string Password { get; init; } = "";
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ConfirmEmailRequest
{
    public Guid UserId { get; init; }

    [Required, StringLength(2048)]
    public string Token { get; init; } = "";

    [Required, StringLength(256)]
    public string Password { get; init; } = "";
}

public sealed record AntiforgeryResponse(string RequestToken);
public sealed record SessionResponse(Guid Id, string Email, IReadOnlyList<string> Roles);
